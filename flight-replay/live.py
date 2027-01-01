"""Follows a real Starship flight on SpaceX's own public tracker, saves it, and shows it on the replay page.

    python live.py          then open http://localhost:8016 and leave the window open during the flight

Needs only Python. SpaceX's tracker page (spacex.com/vehicle-tracker) reads a small public file with the ship's position; this asks for the same
file every 5 seconds and keeps each new reading in real-flights/. SpaceX may leave that file empty: then there is nothing to record, and the page
shows the webcast readings of past flights only. The file isn't documented, so its columns are what other trackers found in it.
The recordings are SpaceX's numbers without a stated licence: keep them on your computer, don't put them in the repository (.gitignore leaves them out)."""

import argparse
import csv
import datetime
import functools
import http.server
import json
import math
import pathlib
import re
import threading
import time
import urllib.request

HERE = pathlib.Path(__file__).resolve().parent
# Two public addresses of the same file. Other trackers used the first during Flights 14 to 16; on 1 January 2027 it didn't answer us. The second
# was empty then, and unchanged since 26 July 2026, just after Flight 13. The storage behind them is closed to the public, so it isn't used.
FILE = "cms-assets/starship_tracker_public.json"
FEEDS = tuple(f"https://{host}/{FILE}" for host in ("sxcontent9668.azureedge.us", "content.spacex.com"))
COLUMNS = ("t_s", "gps_s", "altitude_m", "lat", "lon", "speed_ms", "speed_raw")
GPS0 = 315964800 - 18  # GPS time 0 in Unix time, with today's 18 leap seconds
EARTH, FLAT = 6378137.0, 6.69437999014e-3  # WGS84
SPLIT = 145  # Flights 13, 15 and 16 separated within 1 s of this. The tracker doesn't say when the ships let go
SPEEDS = {1: 1.0, 2: 1 / 3.6}  # the tracker's speed may be in m/s or km/h


def number(x):
    return float(x) if isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x) else None


def point(lat, lon, h):
    """a place on the turning Earth as x, y, z in metres"""
    a, o = math.radians(lat), math.radians(lon)
    n = EARTH / math.sqrt(1 - FLAT * math.sin(a) ** 2)
    return ((n + h) * math.cos(a) * math.cos(o), (n + h) * math.cos(a) * math.sin(o), (n * (1 - FLAT) + h) * math.sin(a))


def readings(feed):
    """vehicle -> its reading. Only 'current' counts: 'trajectory' is where SpaceX expects the ship to go, not where it was."""
    out = {}
    for name, v in feed.items() if isinstance(feed, dict) else ():
        c = v.get("current") if isinstance(v, dict) else None
        if not isinstance(c, dict):
            continue
        t, gps, h, lat, lon, speed = (number(c.get(k)) for k in ("mission_time", "gps_time", "altitude", "latitude", "longitude", "speed"))
        if t is not None and gps is not None and h is not None and -500 < h < 2e6 and t > -60:
            out[re.sub(r"\W+", "", str(name)).lower()[:20]] = dict(t_s=t, gps_s=gps, altitude_m=h, lat=lat, lon=lon, speed_raw=speed)
    return out


def measured(a, b):
    """speed over the ground between two readings, from the places themselves, m/s. Cuts the corner a little: 0.1 % over 30 s in orbit"""
    if None in (a["lat"], a["lon"], b["lat"], b["lon"]) or not 0 < b["t_s"] - a["t_s"] <= 60:
        return None
    return math.dist(point(a["lat"], a["lon"], a["altitude_m"]), point(b["lat"], b["lon"], b["altitude_m"])) / (b["t_s"] - a["t_s"])


def speed(a, b):
    """the tracker's own speed, in the unit that fits the distance flown; the distance alone when neither fits"""
    m, raw = measured(a, b) if a else None, b["speed_raw"]
    if m is None or m < 200:
        return m
    fits = [raw * k for k in SPEEDS.values() if raw is not None and abs(raw * k - m) < 0.15 * m]
    return fits[0] if fits else m


class Keeper:
    """keeps each new reading, one file per vehicle and flight"""

    def __init__(self, folder):
        self.folder, self.last = folder, {}
        folder.mkdir(exist_ok=True)

    def take(self, feed):
        new = 0
        for name, r in readings(feed).items():
            # the clock's zero tells the flights apart, also after a restart of this program
            day = datetime.datetime.fromtimestamp(GPS0 + r["gps_s"] - r["t_s"], datetime.timezone.utc).strftime("%Y-%m-%d")
            path = self.folder / f"{day}_{name}.csv"
            old = self.last.get(path) or (load(path) or [None])[-1]
            if old and r["t_s"] <= old["t_s"]:
                continue
            r["speed_ms"] = speed(old, r)
            with open(path, "a", newline="") as f:
                w = csv.DictWriter(f, COLUMNS, lineterminator="\n")
                if f.tell() == 0:
                    w.writeheader()
                w.writerow({k: "" if r[k] is None else round(r[k], 6) for k in COLUMNS})
            self.last[path] = r
            new += 1
        return new


def load(path):
    if not path.exists():
        return []
    return [{k: float(r[k]) if r.get(k) else None for k in COLUMNS} for r in csv.DictReader(open(path)) if r.get("t_s") and r.get("altitude_m")]


def flights(folder):
    """the recordings in the form the page uses, newest first"""
    days = {}
    for p in sorted(folder.glob("????-??-??_*.csv")):
        day, name = p.stem.split("_", 1)
        days.setdefault(day, {})[name] = [[r["t_s"], r["speed_ms"], round(r["altitude_m"]), 0] for r in load(p) if r["t_s"] >= 0]
    out = []
    for day, V in sorted(days.items(), reverse=True):
        f = dict(id="live-" + day, kind="real", live=True, name=f"Starship, {day}", when=" and ".join(V), world="Earth", split=SPLIT, booster=[], ship=[], marks=[], ends={})
        for name, T in V.items():
            f["booster" if re.match(r"b\d|booster|superheavy", name) else "ship"] = T
        T = f["ship"]
        if T and T[-1][0] > 3000 and T[-1][2] < 300:
            hit = next(r for r in reversed(T) if r[2] >= 300 or r is T[0])
            end = T[T.index(hit) + 1]
            f["ends"]["ship"] = [end[0], "down", "Down, last place in the tracker"]
        if T or f["booster"]:
            out.append(f)
    return out


def ask(url):
    """the file as it is now: the changing end of the address keeps an old stored copy from being sent"""
    with urllib.request.urlopen(urllib.request.Request(f"{url}?t={int(time.time())}", headers={"User-Agent": "flight-replay"}), timeout=10) as r:
        return json.loads(r.read(20_000_000))


def newest(urls):
    """the first address with something in it; an error only when none of them answers"""
    wrong, answered = None, False
    for url in urls:
        try:
            feed = ask(url)
            answered = True
            if readings(feed):
                return feed
        except (OSError, ValueError) as e:
            wrong = e
    if not answered:
        raise wrong
    return {}


def follow(keeper, urls, every, stop):
    told = None
    while not stop.is_set():
        try:
            n = keeper.take(newest(urls))
            say = "Recording." if n else told if told == "Recording." and keeper.last else "SpaceX's tracker is empty now. Still checking."
        except (OSError, ValueError) as e:
            say = f"Can't read SpaceX's tracker ({type(e).__name__}). Trying again."
        if say != told:
            print(time.strftime("%H:%M:%S"), say, flush=True)
            told = say
        stop.wait(every)


class Page(http.server.SimpleHTTPRequestHandler):
    keeper = None

    def do_GET(self):
        if self.path.split("?")[0] != "/live.json":
            return super().do_GET()
        body = json.dumps(flights(self.keeper.folder)).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *a):
        pass


def serve(folder, urls=FEEDS, port=8016, every=5):
    """starts both halves; returns the server and the switch that stops the recording"""
    keeper, stop = Keeper(folder), threading.Event()
    handler = functools.partial(type("Here", (Page,), {"keeper": keeper}), directory=str(HERE))
    server = http.server.ThreadingHTTPServer(("127.0.0.1", port), handler)
    threading.Thread(target=follow, args=(keeper, urls, every, stop), daemon=True).start()
    return server, stop


if __name__ == "__main__":
    a = argparse.ArgumentParser()
    a.add_argument("--port", type=int, default=8016)
    a.add_argument("--feed", nargs="+", default=FEEDS, help="another address, for testing")
    a = a.parse_args()
    server, stop = serve(HERE / "real-flights", a.feed, a.port)
    print(f"Open http://localhost:{a.port} in your browser. Ctrl+C stops.")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        stop.set()
