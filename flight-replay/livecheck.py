"""Tests live.py without SpaceX: a made-up tracker plays a made-up flight on this computer.   python livecheck.py"""
import http.server, json, math, pathlib, tempfile, threading, time, urllib.request
import live

NOW = {"feed": {}}
class Fake(http.server.BaseHTTPRequestHandler):
    def do_GET(self): b = json.dumps(NOW["feed"]).encode(); self.send_response(200); self.send_header("Content-Length", str(len(b))); self.end_headers(); self.wfile.write(b)
    def log_message(self, *a): pass

def fix(t, h, lon, speed=None, zero=1.45e9): return {"current": dict(mission_time=t, gps_time=zero + t, altitude=h, latitude=0.0, longitude=lon, speed=speed), "trajectory": [{"time": 1, "altitude": -17624}]}
# one degree along the equator at height h, m
deg = lambda h: math.radians(1) * (live.EARTH + h)
with tempfile.TemporaryDirectory() as T:
    F = pathlib.Path(T) / "real-flights"; K = live.Keeper(F)
    assert K.take({}) == 0 and K.take([]) == 0 and K.take({"ship44": {"current": None}, "x": 3}) == 0 and live.flights(F) == []
    v = 7000.0; lon = lambda t: v * t / deg(200e3)
    assert K.take({"ship44": fix(0, 90, 0.0, 0.0), "booster24": fix(0, 20, 0.0)}) == 2
    assert K.take({"ship44": fix(600, 200e3, lon(600), v)}) == 1 and K.take({"ship44": fix(600, 200e3, lon(600), v)}) == 0, "the same reading twice"
    K.take({"ship44": fix(630, 200e3, lon(630), v)}); K.take({"ship44": fix(660, 200e3, lon(660), v * 3.6)}); K.take({"ship44": fix(690, 200e3, lon(690), None)})
    K = live.Keeper(F); assert K.take({"ship44": fix(690, 200e3, lon(690))}) == 0, "after a restart"
    K.take({"ship44": fix(80000, 250, 1.0)}); K.take({"ship44": fix(80030, 95, 1.0)})
    f, = live.flights(F); R = {r[0]: r for r in f["ship"]}
    assert R[600][1] is None and all(abs(R[t][1] - v) < 10 for t in (630, 660, 690)), R        # no speed over a long gap; m/s, km/h and none at all
    assert len(f["booster"]) == 1 and f["ends"]["ship"][:2] == [80000, "down"] and f["name"].startswith("Starship, 20"), f
    K.take({"ship44": fix(5, 90, 0.0, zero=1.46e9)}); assert len(live.flights(F)) == 2, "another day is another flight"
    # the whole chain: tracker (its first address is dead), recorder, page
    fake = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Fake); threading.Thread(target=fake.serve_forever, daemon=True).start()
    server, stop = live.serve(pathlib.Path(T) / "two", ("http://127.0.0.1:9/", f"http://127.0.0.1:{fake.server_port}/"), 0, .05); threading.Thread(target=server.serve_forever, daemon=True).start()
    get = lambda p: urllib.request.urlopen(f"http://127.0.0.1:{server.server_port}{p}").read()
    assert get("/live.json") == b"[]" and b"Starship telemetry" in get("/index.html"); NOW["feed"] = {"ship44": fix(10, 500, 0.0, 50)}; end = time.time() + 5
    while get("/live.json") == b"[]": assert time.time() < end, "the reading never reached the page"; time.sleep(.05)
    stop.set(); server.shutdown(); fake.shutdown()
print("ALL AS EXPECTED")
