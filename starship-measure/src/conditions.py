"""The conditions of every flight, one row each, with the same columns for real, KSP and simulated flights: ../library/conditions.csv
python conditions.py            fills in what can be known and writes the description of every column, ../library/columns.csv
python conditions.py test       tries it on made-up flights
"unknown" means it happened but nobody noted it. "n/a" means it doesn't apply. Nothing is guessed.
It only fills in unknowns. A value that is there is never changed or removed: a mistake is corrected by hand, with a note."""

import csv
import functools
import json
import pathlib
import shutil
import sys

H = pathlib.Path(__file__).resolve().parent.parent
L = H / "library"
UNKNOWN, NA = "unknown", "n/a"
NUMBER, TEXT = "number", "text"
# name: (kind, unit, what it is)
COLUMNS = dict(
    id=(TEXT, "", "the flight, same as in flights.csv"),
    when=(TEXT, "local time", "when it was flown on the owner's computer"),
    liftoff_utc=(TEXT, "UTC", "real flights: date and time of liftoff"),
    kind=(TEXT, "", "real, KSP or simulator"),
    world=(TEXT, "", "Earth or Kerbin"),
    gravity=(TEXT, "", "how gravity works there: real, one world at a time (plain KSP, our simulator) or all worlds at once (KSP with the mod Principia)"),
    part=(TEXT, "", "what was recorded: climb, booster flight, ship flight, jet flight, whole flight"),
    craft=(TEXT, "", "Starship, Super Heavy, F-104 or other"),
    version=(TEXT, "", "V2, V3 or V4"),
    variant=(TEXT, "", "standard, refuelable, tanker, crewed, moon lander, depot, station test"),
    booster_no=(TEXT, "", "real flights: booster number"),
    ship_no=(TEXT, "", "real flights: ship number"),
    cargo_t=(NUMBER, "t", "cargo at liftoff. KSP: weight at liftoff minus fuel minus the design's empty weight"),
    cargo=(TEXT, "", "what the cargo was"),
    crew=(NUMBER, "people", "people aboard"),
    start_mass_t=(NUMBER, "t", "weight of everything when the recording starts"),
    start_fuel_t=(NUMBER, "t", "main engine fuel aboard when the recording starts"),
    booster_fuel_t=(NUMBER, "t", "of that, in the booster"),
    ship_fuel_t=(NUMBER, "t", "of that, in the ship"),
    site=(TEXT, "", "where it lifted off"),
    pad=(TEXT, "", "which pad"),
    start_s=(NUMBER, "s", "seconds since liftoff when the recording starts"),
    start_lat=(NUMBER, "degrees", "latitude when the recording starts, north is plus"),
    start_lon=(NUMBER, "degrees", "longitude when the recording starts, east is plus"),
    start_height_m=(NUMBER, "m", "height above sea level when the recording starts"),
    game_time_s=(NUMBER, "s", "KSP's own clock when the recording starts; gives the time of day"),
    started_from=(TEXT, "", "launch, same flight, tracking station, or the kind of save it was loaded from"),
    orbit_aim=(TEXT, "", "the planned path"),
    orbit_aim_km=(NUMBER, "km", "height of the orbit the autopilot aims for"),
    other_ship=(TEXT, "", "yes when another ship was set as the target"),
    pilot=(TEXT, "", "autopilot, hand or mixed, while engines burn; for a flight from the pad, until it is in space. Autopilot from 95 % up, hand up to 5 %"),
    autopilot_share_pct=(NUMBER, "%", "share of that time that the autopilot flew"),
    throttle_limit_pct=(NUMBER, "%", "the most push allowed on the climb"),
    engine_limit_pct=(NUMBER, "%", "lowest thrust limit set on an engine in the editor or in flight, 100 is none"),
    throttle_max_pct=(NUMBER, "%", "the most push used"),
    warp_max=(NUMBER, "times", "fastest time warp used"),
    failures=(TEXT, "", "failures switched on with failure practice, or none. Real flights: see note"),
    wind_ms=(NUMBER, "m/s", "wind. KSP has none"),
    cheats=(TEXT, "", "KSP's cheats that were on, or none"),
    reentry_heat=(NUMBER, "times", "KSP's heating setting, 1 is normal"),
    drag_setting=(NUMBER, "times", "KSP's drag setting, 8 is normal"),
    game_mode=(TEXT, "", "sandbox, science or career"),
    ksp_version=(TEXT, "", "version of KSP"),
    other_mods=(TEXT, "", "mods that are not ours"),
    autopilot=(TEXT, "", "build of the autopilot, or its fingerprint if it isn't one we kept"),
    ship_build=(TEXT, "", "build of the ship's plugin"),
    docking=(TEXT, "", "build of the docking and refueling plugin"),
    gauge=(TEXT, "", "build of the fuel gauge"),
    failure_build=(TEXT, "", "build of failure practice"),
    recorder=(TEXT, "", "fingerprint of the flight recorder"),
    seconds=(NUMBER, "s", "length of the recording"),
    separation_s=(NUMBER, "s", "seconds from liftoff to separation"),
    height_max_km=(NUMBER, "km", "greatest height"),
    speed_max_ms=(NUMBER, "m/s", "greatest speed over the ground"),
    g_max=(NUMBER, "g", "greatest load"),
    air_max_kpa=(NUMBER, "kPa", "greatest air pressure from speed"),
    hottest_pct=(NUMBER, "%", "hottest part, as a share of what it can take"),
    over_3g_s=(NUMBER, "s", "time above 3 g. Recordings from before the recorder counted it: from the load twice a second"),
    over_4g_s=(NUMBER, "s", "time above 4 g, the same way"),
    margin_least_t=(NUMBER, "t", "smallest fuel margin: fuel there will be minus fuel the way home needs, as the autopilot saw it. Below 0: short"),
    margin_least_ms=(NUMBER, "m/s", "that margin as a change of speed"),
    engines_bad=(NUMBER, "engines", "most engines at once that gave less than 90 % of what they should"),
    push_least_pct=(NUMBER, "%", "smallest push of all burning engines together, of what they should give at that throttle and air pressure"),
    leak_max_ts=(NUMBER, "t/s", "most fuel lost without being burnt"),
    off_aim_rms_deg=(NUMBER, "degrees", "typical angle between the nose and where the autopilot wanted it, root mean square"),
    off_aim_max_deg=(NUMBER, "degrees", "greatest such angle"),
    turn_max_degs=(NUMBER, "degrees/s", "fastest turning"),
    drift_up_m=(NUMBER, "m", "climb: greatest distance from the planned path, above is plus"),
    drift_right_m=(NUMBER, "m", "the same to the side, right is plus"),
    drift_ahead_m=(NUMBER, "m", "the same along the path, ahead is plus"),
    end=(TEXT, "", "how it ended for the recorded craft: caught, landed, landed on the water, lost, in orbit, in space, still flying"),
    booster_end=(TEXT, "", "how it ended for the booster of a climb"),
    end_fuel_t=(NUMBER, "t", "main engine fuel aboard when the recording stops"),
    orbit_high_km=(NUMBER, "km", "highest point of the orbit it reached"),
    orbit_low_km=(NUMBER, "km", "lowest point of the orbit it reached"),
    miss_m=(NUMBER, "m", "distance from the landing target"),
    down_ms=(NUMBER, "m/s", "speed downwards at touchdown"),
    parts_lost=(NUMBER, "", "parts lost in the landing"),
    recording=(TEXT, "", "full recording: recordings/<id>.csv, or n/a"),
    source=(TEXT, "", "where this row comes from"),
    note=(TEXT, "", "anything else"),
)
REAL_ONLY = ("liftoff_utc", "booster_no", "ship_no")
GAME_ONLY = ("game_time_s", "started_from", "other_ship", "warp_max", "cheats", "reentry_heat", "drag_setting", "game_mode", "ksp_version", "other_mods")
GAME_ONLY += ("engine_limit_pct", "autopilot", "ship_build", "docking", "gauge", "failure_build", "recorder", "parts_lost", "recording")
NOT_SIMULATED = ("when", "crew", "pad", "start_lat", "start_lon", "start_height_m", "orbit_aim", "hottest_pct", "miss_m", "down_ms")
WATCHED = ("over_3g_s", "over_4g_s", "margin_least_t", "margin_least_ms", "engines_bad", "push_least_pct", "leak_max_ts", "off_aim_rms_deg")
WATCHED += ("off_aim_max_deg", "turn_max_degs", "drift_up_m", "drift_right_m", "drift_ahead_m")
NOT_SIMULATED += WATCHED
VARIANT = {"Refuelable": "refuelable", "Tanker": "tanker", "Crewed": "crewed", "Moon Lander": "moon lander", "Depot": "depot", "Wheel Station": "station test"}
WIKI = "Wikipedia, List of Starship launches, read 2027-01-01 (page of 2026-12-28)"
SITES = {(-5.2325, -79.5410): ("Starbase", "first tower")}
SITES |= {(25.9966, -97.1542): ("Starbase", "first tower"), (-0.0972, -74.5577): ("KSC", "launch pad")}
AIR_TOP = dict(Kerbin=70000, Earth=140000)
NO_WIND = ("KerbalWind", "KerbalWeatherProject")


def table(p):
    return list(csv.DictReader(open(p))) if p.exists() else []


def save(p, cols, rows):
    with open(p, "w", newline="") as f:
        w = csv.DictWriter(f, cols, lineterminator="\n")
        w.writeheader()
        w.writerows(rows)


def merge(old, new):
    """fill in the unknowns of a row; what is there stays"""
    return {k: old[k] if old.get(k, UNKNOWN) not in (UNKNOWN, "") else str(new.get(k, UNKNOWN)) for k in COLUMNS}


def blank(kind):
    """a row where everything is unknown, except what can't apply to this kind of flight"""
    row = dict.fromkeys(COLUMNS, UNKNOWN)
    row.update(note="", kind=kind)
    row.update(dict.fromkeys(REAL_ONLY if kind != "real" else GAME_ONLY, NA))
    if kind == "simulator":
        row.update(dict.fromkeys(GAME_ONLY + NOT_SIMULATED, NA))
    return row


# ---- what a recording tells


@functools.cache
def empty_weight(world, version):
    """the design's empty weight of ship and booster together, t"""
    sys.path[:0] = [str(H.parent / "starship-v4/src"), str(H.parent / "starship-mod/src")]
    import stats
    import v4

    t = stats.TUNE[world.lower()]
    return sum(v4.dry(world.lower())) if version == "V4" else t["ship_dry"] + t["boost_dry"]


def name_says(name):
    """version and variant from the name of one of our own craft"""
    if name.startswith("F-104"):
        return dict(version=NA, variant=NA)
    kind = next((v for k, v in VARIANT.items() if k in name), "standard" if name.startswith("Starship") else UNKNOWN)
    return dict(version="V4" if name.startswith("Starship V4") else "V3", variant=kind)


def numbers(rows, key):
    return [float(r[key]) for r in rows if r.get(key) not in (None, "")]


def climbing(rows):
    """a recording from the pad: only up to the first time its engines are off above the air. Any other recording: all of it."""
    top = AIR_TOP[rows[0]["world"]]
    off = (i for i, r in enumerate(rows) if r["role"] == "ship" and float(r["throttle"]) == 0 and float(r["altitude_m"]) > top)
    return rows[: next(off, len(rows))] if rows[0]["role"] == "stack" else rows


def flown_by(rows):
    """how much of the time with engines burning the autopilot flew"""
    rows = climbing(rows)
    on = auto = 0.0
    for a, b in zip(rows, rows[1:]):
        if float(a["throttle"]) > 0 and a["pilot"]:
            dt = float(b["t_s"]) - float(a["t_s"])
            on += dt
            auto += dt if a["pilot"] == "autopilot" else 0
    if not on:  # the recorder doesn't say who flew a booster
        return {} if rows[0]["role"] == "booster" else dict(pilot=NA, autopilot_share_pct=NA)
    share = 100 * auto / on
    return dict(pilot="autopilot" if share >= 95 else "hand" if share <= 5 else "mixed", autopilot_share_pct=f"{share:.0f}")


def over(rows, level):
    """seconds above a load: counted by the recorder at every step, or from the rows of an older recording"""
    told = numbers(rows, f"over_{level}g_s")
    if told:
        return max(told)
    steps = [(float(b["t_s"]) - float(a["t_s"]), float(a["g"] or 0)) for a, b in zip(rows, rows[1:])]
    return sum(dt for dt, g in steps if g > level and dt < 2)


def watched(rows):
    """the worst of what an agency also watches: fuel margin, engines, pointing, load on the crew, drift from the plan"""
    o = {f"over_{level}g_s": f"{over(rows, level):.1f}" for level in (3, 4)}
    pick = dict(margin_least_t=("margin_t", min, 1), margin_least_ms=("margin_ms", min, 0), engines_bad=("engines_bad", max, 0))
    pick.update(push_least_pct=("push_pct", min, 1), leak_max_ts=("leak_ts", max, 2), off_aim_max_deg=("off_aim_deg", max, 2))
    pick.update(turn_max_degs=("turn_degs", max, 2), off_aim_rms_deg=("off_aim_deg", rms, 2))
    pick.update({k: (k, furthest, 0) for k in ("drift_up_m", "drift_right_m", "drift_ahead_m")})
    for k, (key, which, digits) in pick.items():
        x = numbers(rows, key)
        o[k] = f"{which(x):.{digits}f}" if x else UNKNOWN
    return o


def rms(x):
    return (sum(a * a for a in x) / len(x)) ** 0.5


def furthest(x):
    return max(x, key=abs)


def from_recording(rows, name):
    """everything the recording itself shows. The weight is 0 for a moment after loading, so the first real one counts."""
    a, z = rows[0], rows[-1]
    top = lambda k, scale=1, d=1: f"{max(numbers(rows, k)) * scale:.{d}f}"
    mass = next((m for m in numbers(rows, "mass_t") if m > 0), None)
    o = {**(name_says(name) if name else {}), **flown_by(rows)}
    o.update(start_mass_t=mass if mass else UNKNOWN, start_fuel_t=a["fuel_t"], start_s=a["t_s"], start_lat=a["lat"], start_lon=a["lon"])
    o.update(start_height_m=a["altitude_m"], game_time_s=a["ut"], throttle_max_pct=top("throttle", 100, 0), end_fuel_t=z["fuel_t"])
    o.update(seconds=f"{float(z['t_s']) - float(a['t_s']):.1f}", height_max_km=top("altitude_m", 1e-3, 2), speed_max_ms=top("speed_ms"))
    o.update(g_max=top("g", 1, 2), air_max_kpa=top("air_kpa"), hottest_pct=top("hottest_pct", 1, 0), wind_ms=0, end=resting(z))
    o.update(liftoff(rows, o))
    o.update(watched(rows))
    return o


def liftoff(rows, o):
    """what only a recording from the pad can tell"""
    a = rows[0]
    if a["role"] != "stack":
        return dict(booster_end=NA, separation_s=NA, throttle_limit_pct=NA, orbit_aim_km=NA)
    split = next((r["t_s"] for before, r in zip(rows, rows[1:]) if before["role"] == "stack" and r["role"] == "ship"), None)
    o = dict(started_from="launch", separation_s=split or NA, orbit_aim_km=NA if o["pilot"] == "hand" else AIR_TOP[a["world"]] * 1.45e-3)
    if not split:
        o["booster_end"] = NA
    for (lat, lon), (site, pad) in SITES.items():
        if abs(float(a["lat"]) - lat) < 0.002 and abs(float(a["lon"]) - lon) < 0.002:
            o.update(site=site, pad=pad)
    return o


def resting(z):
    """how it stands when the recording stops, if no landing was counted"""
    if z["world"] not in AIR_TOP:  # a moon without air
        return "in space"
    fast = dict(Kerbin=1900, Earth=7000)[z["world"]]
    return "in orbit" if float(z["altitude_m"]) > AIR_TOP[z["world"]] and float(z["speed_ms"]) > fast else "still flying"


def cargo(row):
    """what is left of the liftoff weight after fuel and the design's empty weight. Under 2 t is rounding, so none."""
    if row["part"] != "climb" or row["variant"] in (UNKNOWN, NA, "moon lander", "depot") or row["start_mass_t"] == UNKNOWN:
        return UNKNOWN
    left = float(row["start_mass_t"]) - float(row["start_fuel_t"]) - empty_weight(row["world"], row["version"])
    return f"{left:.0f}" if left >= 2 else "0"


def from_track(name):
    """the little that seconds, speed and height tell, for a flight without a full recording"""
    rows = table(L / f"tracks/{name}.csv")
    if not rows:
        return {}
    t = numbers(rows, "t_s")
    high, fast = max(numbers(rows, "altitude_m")) / 1e3, max(numbers(rows, "speed_ms"))
    return dict(start_s=f"{t[0]:g}", seconds=f"{t[-1] - t[0]:.1f}", height_max_km=f"{high:.2f}", speed_max_ms=f"{fast:.1f}")


# ---- what the recorder noted beside the recording

BUILD = {"StarshipAutopilot.dll": "autopilot", "StarshipV3.dll": "ship_build", "StarshipRefuel.dll": "docking", "StarshipGauge.dll": "gauge"}
BUILD.update({"StarshipFailures.dll": "failure_build", "StarshipMeasure.dll": "recorder"})
SAVES = ("quicksave", "persistent")


def save_kind(name):
    """a save's own title can hold anything the player typed, so only its kind is kept"""
    return f"save: {name}" if name in SAVES else "save: automatic" if name.startswith("Auto before") else "save: named"


def from_notes(notes, known):
    """the recorder's notes: lines of seconds, game time, what, value. The last value of a condition counts, the largest of a warp."""
    o, warp, broken = {}, [1.0], []
    for n in notes:
        what, value = n["what"], n["value"]
        if what in ("warp", "physics warp"):
            warp.append(float(value))
        elif what == "broke":
            broken.append(value)
        elif what.startswith("build ") and what[6:] in BUILD:
            o[BUILD[what[6:]]] = known.get(value, value)
        elif what == "save":
            o["started_from"] = value if value.startswith("save: ") else save_kind(value)
        elif what in COLUMNS:
            o[what] = value
    return {**o, "warp_max": f"{max(warp):g}", "failures": "; ".join(broken) or "none"} if notes else {}


def keep(recording, name):
    """copy a recording and its notes into the library. The title of a save and the craft's name stay out."""
    for d in ("recordings", "notes"):
        (L / d).mkdir(parents=True, exist_ok=True)
    shutil.copyfile(recording, L / f"recordings/{name}.csv")
    notes = table(recording.parent.parent / "notes" / recording.name)
    for n in notes:
        n["value"] = save_kind(n["value"]) if n["what"] == "save" else n["value"]
    if notes:
        save(L / f"notes/{name}.csv", ("t_s", "ut", "what", "value"), notes)


PLAIN, PRINCIPIA = "one world at a time", "all worlds at once (Principia)"


def gravity(row):
    """the recorder names the other mods. Recordings without that are older than our Principia game."""
    return PRINCIPIA if "principia" in row.get("other_mods", "").lower() else PLAIN


def wind(row):
    """plain KSP has no wind; a wind mod would"""
    return UNKNOWN if any(m in row["other_mods"] for m in NO_WIND) else "0"


# ---- putting rows together


def still_up(r):
    """a ship counted as lost with every part still on it, and hardly sinking, hadn't come down yet: its place is no landing miss"""
    return r["end"] == "lost" and r["parts_lost"] == "0" and abs(float(r["down_ms"])) < 5


def landing(flight, rows, landings):
    """the landing of this recording: same craft, planet and day, at the same second and place as one of its rows"""
    for r in landings:
        if r["craft"] == flight["craft"] and r["world"] == flight["world"] and r["when"] >= flight["when"] and r["t_s"]:
            if r["when"][:10] == flight["when"][:10] and same_place(r, min(rows, key=lambda x: abs(float(x["t_s"]) - float(r["t_s"])))):
                if still_up(r):
                    return dict(end=r["end"], miss_m=NA, down_ms=NA)
                return dict(end=r["end"], miss_m=r["miss_m"] or NA, down_ms=r["down_ms"], parts_lost=r["parts_lost"])
    return dict(miss_m=NA, down_ms=NA, parts_lost=NA)


def same_place(land, row):
    """two ships can fly on one day, and a recording can go on for minutes after the landing"""
    near = all(abs(float(land[k]) - float(row[k])) < 0.05 for k in ("lat", "lon") if land.get(k) and row.get(k))
    return near and abs(float(land["t_s"]) - float(row["t_s"])) < 20


def real_rows():
    for r in table(H / "data/real_conditions.csv"):
        fixed = dict(when=NA, crew="0", world="Earth", part="climb", craft="Starship", variant="standard")
        fixed.update(gravity="real", failures="see note", pilot="autopilot", autopilot_share_pct="100")
        yield merge(blank("real"), {**fixed, **from_track(r["id"]), **r, "source": WIKI})


def sim_runs(flights):
    """our simulator's runs: loaded as the design says, no wind, nothing broken"""
    runs = []
    for f in flights:
        same = {k: f[k] for k in ("id", "world", "part", "cargo_t", "note")}
        runs.append(dict(**same, version="V3", throttle_limit_pct="100", **from_track(f["id"])))
    path = L / "simulated/flights.json"
    for name, r in (json.loads(path.read_text()) if path.exists() else {}).items():
        ends = {k: "caught" if r[v] else "lost" for k, v in (("end", "ship_caught"), ("booster_end", "booster_caught"))}
        more = dict(separation_s=r["separation_s"], note=f"ship fuel left after the climb: {r['fuel_left_t']} t")
        more["throttle_limit_pct"] = "95" if r["world"] == "earth" else "100"
        more.update(world=r["world"].title(), part="whole flight", cargo_t=r["cargo_t"], version="V4" if r["v4"] else "V3")
        runs.append(dict(id=f"sim-{name}", **ends, **more))
    return runs


def sim_rows(flights):
    """the same runs as rows, with the load the design says"""
    sys.path[:0] = [str(H.parent / "starship-v4/src"), str(H.parent / "starship-mod/src")]
    import stats
    import v4

    for r in sim_runs(flights):
        t = v4.NEW[r["world"].lower()] if r["version"] == "V4" else stats.TUNE[r["world"].lower()]
        b, s = t["boost_prop"], t["ship_prop"]
        weight = b + s + float(r["cargo_t"]) + empty_weight(r["world"], r["version"])
        load = dict(booster_fuel_t=b, ship_fuel_t=s, start_fuel_t=b + s, start_mass_t=f"{weight:.0f}", start_s=0)
        fixed = dict(craft="Starship", variant="standard", pilot="autopilot", autopilot_share_pct="100", failures="none", wind_ms="0")
        fixed.update(gravity=PLAIN, site="Starbase", cargo="none" if float(r["cargo_t"]) == 0 else UNKNOWN)
        fixed.update(orbit_aim_km=AIR_TOP[r["world"]] * 1.45e-3, source="our simulator's settings")
        yield merge(blank("simulator"), {**fixed, **load, **r})


BEFORE_PRACTICE = "2026-12-31 14:26"  # failure practice went into the game then


def game_row(f, old, landings, name="", known=None):
    """one flight in KSP, from its recording, the recorder's notes and its line in flights.csv"""
    say = {k: f[k] or UNKNOWN for k in ("id", "when", "world", "part", "craft", "autopilot", "ship_build", "cargo_t")}
    say.update(gravity=PLAIN, note=f["note"], recording=NA, source="the game's log", wind_ms="0")
    if f["when"] < BEFORE_PRACTICE:
        say["failures"] = "none"
    rows = table(L / f"recordings/{f['id']}.csv")
    if not rows:
        return merge(old or blank("KSP"), {**say, **from_track(f["id"])})
    notes = table(L / f"notes/{f['id']}.csv")
    source = "the flight recorder" + ("" if notes else ", before it kept conditions")
    say.update(from_recording(rows, name), recording=f"recordings/{f['id']}.csv", source=source)
    say.update(landing(f, rows, landings))
    say.update(from_notes(notes, known or {}))
    say.update(wind_ms=wind({"other_mods": say.get("other_mods", "")}), throttle_limit_pct=limit(say, rows), gravity=gravity(say))
    row = merge(old or blank("KSP"), say)
    row["cargo_t"] = cargo(row) if row["cargo_t"] == UNKNOWN else row["cargo_t"]
    row["cargo"] = "none" if row["cargo"] == UNKNOWN and row["cargo_t"] == "0" else row["cargo"]
    return row


def limit(say, rows):
    """the autopilot holds back to 95 % on the real Earth's climb since build hud-10"""
    if rows[0]["role"] != "stack":
        return NA
    build = say["autopilot"]
    new = build.startswith("hud-") and build[4:].isdigit() and int(build[4:]) >= 10
    return "95" if say["world"] == "Earth" and say["pilot"] == "autopilot" and new else "100"


def noted_by_hand(rows):
    """facts read from the game's logs by a person or by us, with where each comes from: ../data/known.csv"""
    R = {r["id"]: r for r in rows}
    for k in table(H / "data/known.csv"):
        r = R.get(k["id"])
        if r:  # a person's reading of the log wins: the recorder knows neither a breakup nor the Moon trip autopilot
            r[k["column"]] = k["value"]
    return rows


def fill(names=None, known=None):
    """every flight's row, old ones first. names: flight id -> the craft's name, only for new recordings"""
    old = {r["id"]: r for r in table(L / "conditions.csv")}
    flights, landings = table(L / "flights.csv"), table(L / "landings.csv")
    new = list(real_rows()) + list(sim_rows([f for f in flights if f["kind"] == "simulator"]))
    new += [game_row(f, old.get(f["id"]), landings, (names or {}).get(f["id"], ""), known) for f in flights if f["kind"] == "KSP"]
    new = {r["id"]: merge(old[r["id"]], r) if r["id"] in old else r for r in noted_by_hand(new)}
    rows = [new.pop(k, r) for k, r in old.items()] + list(new.values())
    save(L / "conditions.csv", list(COLUMNS), rows)
    save(L / "columns.csv", ("column", "kind", "unit", "what"), [dict(column=k, kind=a, unit=b, what=c) for k, (a, b, c) in COLUMNS.items()])
    return rows


def test():
    """a made-up flight with a private name, a private save, a fast warp and a broken engine"""
    global L
    import tempfile

    T = pathlib.Path(tempfile.mkdtemp())
    L = T / "library"
    L.mkdir()
    (T / "flights").mkdir()
    (T / "notes").mkdir()
    head = "t_s,ut,world,role,pilot,altitude_m,speed_ms,climb_ms,lat,lon,lean_deg,air_kpa,mach,g,mass_t,fuel_t,throttle,hottest_pct\n"
    fly = lambda t, role, who, h, v, thr: f"{t},{100 + t},Earth,{role},{who},{h},{v},0,25.9966,-97.1542,0,1,1,1,{0 if t == 0 else 5650},5236,{thr},5\n"
    p = T / "flights/2027-01-02_10-00-00_Somebody_s ship.csv"
    climb = [fly(0, "stack", "autopilot", 100, 0, 1), fly(1, "stack", "autopilot", 110, 20, 1), fly(99, "ship", "autopilot", 2e5, 7800, 0)]
    p.write_text(head + "".join(climb + [fly(t, "ship", "hand", 2e5, 7800, 1) for t in range(100, 400, 50)]))
    noted = ("0,100,save,Somebody's save", "5,105,broke,sea-level Raptor 2", "9,109,warp,50", "20,120,warp,1000", "0,100,crew,3")
    noted += ("0,100,other_mods,Kopernicus; Principia",)
    (T / "notes" / p.name).write_text("\n".join(("t_s,ut,what,value",) + noted) + "\n")
    flight = "ksp-a,2027-01-02 10:00:00,KSP,Earth,climb,Starship,hud-22,,,\n"
    (L / "flights.csv").write_text("id,when,kind,world,part,craft,autopilot,ship_build,cargo_t,note\n" + flight)
    (L / "landings.csv").write_text("when,craft,world,end,t_s,miss_m,down_ms,parts_lost\n2027-01-02 11:00:00,Starship,Earth,caught,900,1,1,0\n")
    keep(p, "ksp-a")
    r = next(r for r in fill({"ksp-a": "Starship V3 Refuelable"}) if r["id"] == "ksp-a")
    want = dict(pilot="autopilot", variant="refuelable", warp_max="1000", failures="sea-level Raptor 2", crew="3")
    want.update(started_from="save: named", start_mass_t="5650.0", throttle_limit_pct="95", site="Starbase")
    want.update(gravity=PRINCIPIA)
    want.update(end="in orbit", reentry_heat=UNKNOWN, booster_no=NA)
    assert {k: r[k] for k in want} == want, {k: (r[k], v) for k, v in want.items() if r[k] != v}
    assert "Somebody" not in "".join(q.read_text() for q in L.rglob("*.csv")), "a private name got in"
    assert next(x for x in fill() if x["id"] == "ksp-a") == r, "a second time changes nothing"
    assert merge(r, {**r, "crew": "9", "reentry_heat": "1"}) == {**r, "reentry_heat": "1"}, "only unknowns are filled in"
    early = dict(craft="Starship", world="Earth", when="2027-01-02 11:00:00", t_s="900", end="lost", parts_lost="0", miss_m="3", down_ms="0")
    lost = landing(dict(craft="Starship", world="Earth", when="2027-01-02 10:00:00"), [dict(t_s="905")], [early])
    down = {**early, "end": "landed", "parts_lost": "0", "lat": "26", "lon": "-97"}
    later = [dict(t_s="900", lat="26.001", lon="-97"), dict(t_s="1100", lat="26.001", lon="-97")]
    ship = dict(craft="Starship", world="Earth", when="2027-01-02 10:00:00")
    assert landing(ship, later, [down])["end"] == "landed", "recorded for minutes after landing"
    assert "end" not in landing(ship, [dict(t_s="900", lat="-20", lon="40")], [down]), "another ship's landing"
    assert lost == dict(end="lost", miss_m=NA, down_ms=NA), "a false landing in the air is no miss"
    assert landing(ship, [dict(t_s="905")], [{**early, "down_ms": "134"}])["down_ms"] == "134", "a hard crash, parts not counted yet"
    assert resting(dict(world="Mun", altitude_m="9e5", speed_ms="470")) == "in space"
    test_watched()
    shutil.rmtree(T)
    print("ALL AS EXPECTED")


def test_watched():
    """the worst of each measurement, and the time above a load of an older recording"""
    row = lambda t, g, **more: dict(t_s=str(t), g=str(g), **more)
    old = watched([row(0, 2), row(0.5, 3.5), row(1, 4.5), row(1.5, 1), row(100, 5), row(200, 1)])
    assert (old["over_3g_s"], old["over_4g_s"], old["margin_least_t"]) == ("1.0", "0.5", UNKNOWN), old
    a = dict(margin_t="12", margin_ms="300", off_aim_deg="3", drift_up_m="-900", over_3g_s="7", over_4g_s="0", push_pct="", engines_bad="0")
    b = dict(margin_t="-2.5", margin_ms="-60", off_aim_deg="4", drift_up_m="400", over_3g_s="9.25", over_4g_s="0", push_pct="97.2", engines_bad="1")
    new = watched([row(0, 1, **a), row(1, 1, **b)])
    want = dict(margin_least_t="-2.5", margin_least_ms="-60", off_aim_rms_deg="3.54", off_aim_max_deg="4.00", drift_up_m="-900")
    want.update(over_3g_s="9.2", push_least_pct="97.2", engines_bad="1", turn_max_degs=UNKNOWN)
    assert {k: new[k] for k in want} == want, new


if __name__ == "__main__" and sys.argv[1:] == ["test"]:
    test()
elif __name__ == "__main__":
    rows = fill()
    for r in rows:
        print(r["id"], sum(v == UNKNOWN for v in r.values()), "unknown")
