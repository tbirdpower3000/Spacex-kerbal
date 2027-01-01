"""How hot do Starship's tiles get in the dips, in KSP's own sums? They come from starship-mod/src/heatcheck.py and were checked there
against a flight in the game, which stayed cooler than they say. Reads the steps in the air of one simulated flight:

    mono dips.exe Earth 1 20000 20 track | python3 moon-return/heat.py earth      (or kerbin)

Ends with an error code when a part's tiles get so hot that the layer under them starts to burn away."""
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / "starship-mod" / "src"))
from heatcheck import SIG, air, lerp  # noqa: E402

LIMIT = 3000  # K, the tiles (StarshipTiles.cs)
BACKUP = .8 * LIMIT  # K, from here the layer under them burns
TILES = {"earth": (.02, .01), "kerbin": (.1, .05)}  # share of the heat let in, and of the glow (shield.py)
PARTS = {"tank": (61, 190, 700), "nose": (27, 70, 300), "rear flap": (8, 45, 120)}  # t, m2, units of backup (heat_cases.py)
SKIN, LINK = .8, .36  # kJ per K and kW per K for a square meter of skin, and into the part behind it


def passes(lines):
    """One list of steps for every dip."""
    dips, now = [], []
    for line in lines:
        if line.startswith("air "):
            now.append(tuple(map(float, line.split()[1:])))
        elif now:
            dips.append(now)
            now = []
    return dips + ([now] if now else [])


def fly(steps, tiles, part, used):
    """One dip, starting cold: hottest skin, K, and the backup used up by then."""
    heat_in, glow = tiles
    mass, area, units = part
    skin = inside = top = 300.0
    for dt, speed, rho, sound in steps:
        shock, flow = air(speed, rho, speed / sound)
        flow = min(flow * heat_in, SKIN)
        behind = max(4, shock + (4 - shock) * lerp(rho, speed / sound))
        n = max(1, int(dt / .02))
        for _ in range(n):
            over = skin - BACKUP
            burn = over * SKIN * 2 if over > 0 and used < units else 0
            used += burn * area * dt / n / 1e4
            deep = LINK * (skin - inside)
            gain = .63 * (flow * (shock - skin) - deep) - glow * SIG * (skin**4 - behind**4) - burn
            skin += gain * dt / n / SKIN
            inside += .63 * deep * area / (mass * 800) * dt / n
        top = max(top, skin)
    return top, used


def main():
    dips, burnt = passes(sys.stdin), False
    for name, part in PARTS.items():
        used, tops = 0.0, []
        for steps in dips:
            top, used = fly(steps, TILES[sys.argv[1]], part, used)
            tops.append(top)
        burnt |= used > 0
        print(f"{name:9s} hottest {max(tops):.0f} of {LIMIT} K in {len(dips)} dips, backup used {used:.0f} of {part[2]}")
    return 1 if burnt else 0


if __name__ == "__main__":
    sys.exit(main())
