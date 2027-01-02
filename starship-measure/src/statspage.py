"""python statspage.py <folder>: turns library/measures.csv, conditions.csv and columns.csv into the files behind the statistics web page.
The page itself is stats.html. Run measures.py first. Only rewording happens here: no figure is worked out or changed."""

import csv
import json
import pathlib
import re
import sys

H = pathlib.Path(__file__).resolve().parent.parent
SHIPS = {"standard": "Starship", "refuelable": "Refuelable Starship", "tanker": "Tanker Starship"}
PILOTS = {"mixed": "partly by hand", "autopilot": "on autopilot", "hand": "by hand"}
LOAD = "cargo_t cargo crew start_mass_t start_fuel_t booster_fuel_t ship_fuel_t"
START = "gravity when liftoff_utc site pad start_s start_lat start_lon start_height_m game_time_s started_from orbit_aim orbit_aim_km other_ship"
FLYING = "pilot autopilot_share_pct throttle_limit_pct engine_limit_pct throttle_max_pct warp_max failures wind_ms"
RESULT = "end booster_end end_fuel_t seconds separation_s height_max_km speed_max_ms g_max air_max_kpa hottest_pct"
RESULT += " over_3g_s over_4g_s margin_least_t margin_least_ms engines_bad push_least_pct leak_max_ts off_aim_rms_deg off_aim_max_deg"
RESULT += " turn_max_degs drift_up_m drift_right_m drift_ahead_m"
RESULT += " orbit_high_km orbit_low_km miss_m down_ms parts_lost"
GAME = "ksp_version game_mode cheats reentry_heat drag_setting other_mods autopilot ship_build docking gauge failure_build recorder"
ABOUT = "craft version variant part booster_no ship_no recording source note id"
GROUPS = dict(Load=LOAD, Start=START, Flying=FLYING, Result=RESULT, Game=GAME, Rocket=ABOUT)
UNITS = {"degrees": "°", "times": "×", "people": "", "local time": "", "UTC": ""}


def table(name):
    return list(csv.DictReader(open(H / f"library/{name}.csv")))


def number(x):
    """a number, or nothing where the table says why there is none"""
    m = re.search(r"[-+]?\d+(\.\d+)?(e[-+]?\d+)?$", x)
    return float(m.group()) if m else None


def who(about):
    """'tanker Starship in KSP, real Earth, climb by autopilot' in plainer words"""
    m = re.match(r"([\w ]+) Starship in (KSP.*), real Earth, climb by (\w+)", about)
    return f"{m[2]}: {SHIPS.get(m[1], m[1].capitalize())}, {PILOTS[m[3]]}" if m else about.replace("3 similar", "KSP: 3 similar").replace(" in KSP", "")


def verdict(v):
    known = {"n/a": "No real value to compare with", "within the uncertainty": "Within the uncertainty", "a real difference": "A real difference"}
    return known.get(v, "Not sure yet")


def comparison(r):
    about, what = r["about"].split(": ", 1)
    t = re.search(r" at T\+(\d+) s", what)
    o = dict(id=r["id"], who=who(about), what=what[0].upper() + what[1:].split(" at T+")[0], t=int(t[1]) if t else None)
    o.update(against=r["compared_with"][0].upper() + r["compared_with"][1:], unit=r["unit"])
    for k in ("ours", "reference", "accuracy", "accuracy_pct", "propagated", "reference_u", "error_u", "times"):
        o[k] = number(r[k])
    few = r["precision"].startswith("not enough")
    o.update(precision=None if few else number(r["precision"]), flights=number(r["flights"]), few=few, repeats=r["flights"] != "n/a")
    o.update(at_least="at least" in r["error_u"], verdict=verdict(r["verdict"]), note=r["note"])
    return o


def flight(r):
    """the row as it is, with a name people can read"""
    at = r["when"][5:16].replace("-", "/") if len(r["when"]) > 12 else r["id"].split("-", 1)[1].replace("-", " ").capitalize()
    run = f"Simulator: {r['version']}, {r['world']}, {r['part']}"
    label = dict(real=f"Real {r['id'].replace('real-', 'Flight ')}", KSP=f"KSP {at}", simulator=run)[r["kind"]]
    principia = "Principia" in r["gravity"]  # its own group on the page: other gravity than plain KSP
    return {"flight": label + (", Principia" if principia else ""), **r, "kind": "Principia" if principia else r["kind"]}


def column(r):
    unit = UNITS.get(r["unit"], r["unit"])
    group = next((g for g, names in GROUPS.items() if r["column"] in names.split()), "")
    title = TITLES.get(r["column"], r["column"].replace("_", " ").capitalize())
    return dict(column=r["column"], title=title, unit=unit, group=group, what=r["what"])


TITLES = dict(
    when="Flown (local time)",
    liftoff_utc="Liftoff (UTC)",
    booster_no="Booster",
    ship_no="Ship",
    crew="Crew",
    cargo_t="Cargo weight",
    cargo="Cargo",
    start_mass_t="Total weight at start",
    start_fuel_t="Fuel at start",
    booster_fuel_t="Booster's fuel",
    ship_fuel_t="Ship's fuel",
    start_s="Recording starts at",
    start_lat="Latitude at start",
    start_lon="Longitude at start",
    start_height_m="Height at start",
    game_time_s="Game clock",
    started_from="Started from",
    orbit_aim="Planned path",
    orbit_aim_km="Planned orbit",
    other_ship="Target ship set",
    autopilot_share_pct="Flown by autopilot",
    throttle_limit_pct="Most push allowed",
    engine_limit_pct="Engine limit",
    throttle_max_pct="Most push used",
    warp_max="Fastest time warp",
    failures="Failures",
    wind_ms="Wind",
    end="How it ended",
    booster_end="How the booster ended",
    end_fuel_t="Fuel at the end",
    seconds="Recording length",
    separation_s="Separation at",
    height_max_km="Greatest height",
    speed_max_ms="Greatest speed",
    g_max="Greatest load",
    air_max_kpa="Greatest air pressure",
    hottest_pct="Hottest part",
    over_3g_s="Time above 3 g",
    over_4g_s="Time above 4 g",
    margin_least_t="Smallest fuel margin",
    margin_least_ms="Smallest margin in speed",
    engines_bad="Weak engines at once",
    push_least_pct="Least engine push",
    leak_max_ts="Greatest fuel leak",
    off_aim_rms_deg="Typical aim error",
    off_aim_max_deg="Greatest aim error",
    turn_max_degs="Fastest turning",
    drift_up_m="Off the path, up",
    drift_right_m="Off the path, right",
    drift_ahead_m="Off the path, ahead",
    orbit_high_km="Orbit's high point",
    orbit_low_km="Orbit's low point",
    miss_m="Miss",
    down_ms="Touchdown speed",
    parts_lost="Parts lost",
    ksp_version="KSP version",
    game_mode="Game mode",
    reentry_heat="Heating setting",
    drag_setting="Drag setting",
    other_mods="Other mods",
    ship_build="Ship's plugin",
    failure_build="Failure practice",
    docking="Docking plugin",
    gauge="Fuel gauge",
    id="Name in the files",
    pilot="Pilot",
)


def main(folder):
    code = [dict(label=n, value=(H / "src" / n).read_text(), type="code", lang="python") for n in ("measures.py", "conditions.py", "statspage.py")]
    for name, rows, n in (
        ("measures", [comparison(r) for r in table("measures")], 0),
        ("flights", [flight(r) for r in table("conditions")], 1),
        ("columns", [column(r) for r in table("columns")], 1),
    ):
        (folder / f"{name}.json").write_text(json.dumps(dict(rows=rows, meta=[code[n], code[2]]), ensure_ascii=False))


if __name__ == "__main__":
    main(pathlib.Path(sys.argv[1]))
