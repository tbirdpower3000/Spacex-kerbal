"""How a real Starship flies, worked out from the webcast readings of Flights 11 to 16, for predicting V4's first flight.

Not the mod's autopilot and not KSP: this follows the real flights. Every run is one column of an array, so 1,000 flights
are flown at once. SI units inside; tonnes, km and km/h only where a name says so.
Air: US Standard Atmosphere 1976. The Earth turns; the flight is due east from Starbase, close to the real 97 degrees."""

import csv
import pathlib

import numpy as np

DATA = pathlib.Path(__file__).resolve().parents[2] / "starship-sim/data"
G0, RE, MU, W, LAT = 9.80665, 6371e3, 3.986004e14, 7.2921e-5, np.radians(26)
TF = 9806.65  # newtons in a tonne of push
CORI = 2 * W * np.cos(LAT)
LAND_BURN = 17.0  # s, T+376 to T+393 on Flight 16
RETURNS = (13, 14, 15, 16)  # boosters that burned back; Flight 12's failed, Flight 11's webcast is V2's
FADE = 6.0  # s of throttling down before the booster's cutoff
TURN = 7.0  # s from the booster's cutoff to its burn back, T+138 to T+145 on Flight 16
STAGE_GAP = 7.0  # s from the booster's cutoff to the ship's full push: 137 to 144 s on Flight 16


def _air_table():
    layers = [(0, 288.15, -0.0065), (11e3, 216.65, 0), (20e3, 216.65, 0.001), (32e3, 228.65, 0.0028)]
    layers += [(47e3, 270.65, 0), (51e3, 270.65, -0.0028), (71e3, 214.65, -0.002), (84852, None, None)]
    grid = np.arange(0, 200e3, 100.0)
    rho, sound, press = [], [], []
    for h in grid:
        z, p = min(h * 6356766 / (6356766 + h), 84852), 101325.0
        for (b, t0, lapse), (top, _, _) in zip(layers, layers[1:]):
            x = min(z, top) - b
            t = t0 + lapse * x
            p *= (t / t0) ** (-G0 / (287.053 * lapse)) if lapse else np.exp(-G0 * x / (287.053 * t0))
            if z <= top:
                break
        p *= np.exp(-max(0, h - 86e3) / 6500)
        rho.append(p / (287.053 * t))
        sound.append(np.sqrt(1.4 * 287.053 * t))
        press.append(p / 101325)
    return grid, np.log(rho), np.array(sound), np.array(press)


_H, _LR, _C, _P = _air_table()


def air(h):
    """density kg/m3, speed of sound m/s, pressure in atmospheres"""
    return np.exp(np.interp(h, _H, _LR)), np.interp(h, _H, _C), np.interp(h, _H, _P)


def smooth(t, y, n):
    out, slope = np.empty_like(y), np.empty_like(y)
    for i, x in enumerate(t):
        k = abs(t - x) <= n
        c = np.polyfit(t[k] - x, y[k], min(2, k.sum() - 1))
        out[i], slope[i] = c[-1], c[-2]
    return out, slope


def place(flight):
    """a flight number, or the path of a file made like Flight Replay's"""
    return DATA / f"flight{flight}.csv" if isinstance(flight, int) else flight


def readings(flight, stage, lo=-1.0, hi=1e9):
    """time s, speed m/s, height m: only what was read on the screen, nothing filled in"""
    path = pathlib.Path(flight) if str(flight).endswith(".csv") else DATA / f"flight{flight}.csv"
    rows = []
    for r in csv.DictReader(open(path)):
        if r["stage"] == stage and r["speed_kmh"] and r["alt_km"] and "speed:read;alt:read" == r["provenance"] and lo <= float(r["t_s"]) <= hi:
            rows.append((float(r["t_s"]), float(r["speed_kmh"]) / 3.6, float(r["alt_km"]) * 1e3))
    return np.array(rows, float).reshape(-1, 3).T


def climb_drag(mach, longer=1.0):
    """drag area nose first, m2: a typical slender rocket on the 9 m circle, our estimate; a longer hull rubs a little more"""
    cd = np.interp(mach, [0, 0.6, 0.9, 1.1, 1.5, 2, 3, 5, 10], [0.25, 0.25, 0.35, 0.55, 0.48, 0.38, 0.28, 0.22, 0.2])
    return 63.6 * cd * (1 + 0.3 * (longer - 1))


def pull(h, v, sin, cos):
    """gravity less the Earth's turning, along the path and across it (m/s2 for the first, 1/s x m/s for the second)"""
    r = RE + h
    g = MU / r**2 - W * W * r * np.cos(LAT) ** 2
    return -g * sin, -(g - v * v / r - CORI * v) * cos


# The figures of each version: tonnes, tonnes of push, seconds. Stated = said or published, est = our estimate
VERSIONS = {
    # V2 as on Flight 11, https://en.wikipedia.org/wiki/SpaceX_Starship ; empty weights est
    "V2": dict(boost_prop=3250, boost_dry=275, boost_push=33 * 230, ship_prop=1500, ship_dry=100, ship_push=3 * 230 * 350 / 330 + 3 * 258, longer=121.3 / 124.4),
    "V3": dict(boost_prop=3650, boost_dry=275, boost_push=33 * 250, ship_prop=1600, ship_dry=100, ship_push=3 * 250 * 350 / 333 + 3 * 275, longer=1.0),
    "V4": dict(boost_prop=4050, boost_dry=290, boost_push=33 * 300, ship_prop=2560, ship_dry=131, ship_push=2700, longer=151 / 124.4),
}
CARGO = {11: 16, 12: 38, 13: 34, 14: 44, 15: 44, 16: 41}  # t, as in starship-sim/src/inverse.py; Flight 11: 8 dummy satellites of about 2 t
ISP_SL, ISP_VAC, ISP_SHIP = 333.0, 350.0, 365.0


def habits(flight, version):
    """What one real flight did, in a form another rocket can copy: its climb angle and push against speed, the most push
    it allowed itself, and the fuel it kept. Our weights go in, so an error in them comes out as push."""
    s = VERSIONS[version]
    t, v, h = readings(flight, "booster", 0, 146)
    vs, vd = smooth(t, v, 3)
    hs, hd = smooth(t, h, 6)
    m = m0 = (s["boost_prop"] + s["boost_dry"] + s["ship_prop"] + s["ship_dry"] + CARGO.get(flight, 50)) * 1e3
    share, felt, sines, mass = [], [], [], []
    for i in range(len(t)):
        dt = t[i] - t[i - 1] if i else t[0]
        rho, c, p = air(hs[i])
        sin = 1.0 if vs[i] < 60 else float(np.clip(hd[i] / vs[i], 0, 1))
        drag = 0.5 * rho * vs[i] ** 2 * climb_drag(vs[i] / c, s["longer"])
        push = max(0.0, m * (vd[i] - pull(hs[i], vs[i], sin, 0)[0]) + drag)
        isp = ISP_VAC + (ISP_SL - ISP_VAC) * p
        share.append(push / (s["boost_push"] * TF * isp / ISP_SL))
        felt.append((push - drag) / m / G0)
        sines.append(sin)
        m -= push / isp / G0 * dt
        mass.append(m)
    share, felt, sines, mass = map(np.array, (share, felt, sines, mass))
    low = (t > 110) & (felt < 1.0)
    end = t[low][0] - 1 if low.any() else t[-1]
    keep = t <= end
    limit = float(np.median(np.sort(felt[keep])[-8:]))
    k = keep & (t > 6)
    grid = np.arange(30.0, 1800.0, 30.0)
    order = np.maximum.accumulate(vs[k])
    top = np.interp(end, t, vs)
    free = np.where(felt[k] > 0.97 * limit, np.nan, share[k])
    good = ~np.isnan(free) & (t[k] < end - 10)
    push = np.interp(grid, order[good], free[good])
    push = np.array([np.median(push[max(0, i - 2) : i + 3]) for i in range(len(push))])  # single bad readings go
    fade = float(np.mean(felt[(t > end - FADE) & keep])) / limit
    left = (s["boost_prop"] * 1e3 - (m0 - np.interp(end, t, mass))) / 1e3
    return dict(flight=flight, grid=grid, sine=np.interp(grid, order, sines[k]), push=push, limit=limit, fade=fade, end=float(end), left_share=left / s["boost_dry"], top=float(top))


def climb(spec, habit, dt=0.25):
    """The booster's climb to its cutoff. spec: arrays, one value a run. habit: rows of the same length, from habits()."""
    n = len(spec["boost_prop"])
    rows = np.arange(n)
    v, h = np.full(n, 0.5), np.zeros(n)
    fuel = spec["boost_prop"] * 1e3
    rest = (spec["boost_dry"] + spec["ship_prop"] + spec["ship_dry"] + spec["cargo"]) * 1e3
    stop = spec["boost_dry"] * 1e3 * habit["left_share"]
    done = np.zeros(n, bool)
    end = np.full(n, np.nan)
    track, step, grid = [], 0, habit["grid"]
    qmax, qtime = np.zeros(n), np.zeros(n)
    x = np.zeros(n)
    while not done.all() and step * dt < 260:
        t = step * dt
        rho, c, p = air(h)
        m = rest + fuel
        isp = ISP_VAC + (ISP_SL - ISP_VAC) * p
        full = spec["boost_push"] * TF * isp / ISP_SL
        i = np.clip((v - grid[0]) / (grid[1] - grid[0]), 0, len(grid) - 1.001)
        j, f = i.astype(int), i - i.astype(int)
        pick = lambda a: a[rows, j] * (1 - f) + a[rows, j + 1] * f
        q = 0.5 * rho * v * v
        drag = q * climb_drag(v / c, spec["longer"])
        last = habit["limit"] * habit["fade"] * m / isp * FADE  # the fuel of the last seconds, throttled down for the separation
        cap = habit["limit"] * np.where(fuel - stop < last, habit["fade"], 1)
        push = np.minimum(pick(habit["push"]) * full, cap * m * G0 + drag) * (t > 2)
        sin = np.where(v < 60, 1.0, pick(habit["sine"]))
        cos = np.sqrt(1 - sin**2)
        track.append((v.copy(), h.copy()))
        better = (q > qmax) & ~done
        qmax, qtime = np.where(better, q, qmax), np.where(better, t, qtime)
        go = ~done
        acc = np.maximum((push - drag) / m + pull(h, v, sin, cos)[0], 0 if t < 10 else -99)
        v = v + acc * dt * go
        h = h + v * sin * dt * go
        x = x + v * cos * RE / (RE + h) * dt * go
        fuel = fuel - push / isp / G0 * dt * go
        now = go & (fuel <= stop)
        end[now] = t
        done |= now
        step += 1
    out = dict(meco=end, v=v, h=h, x=x, sine=sin, fuel=fuel, qmax=qmax, qtime=qtime, track=np.array(track), dt=dt)
    return out


def path_up(flight):
    """When the real ship's engines stopped, at what speed, height and climb, and the most push it allowed itself"""
    rows = [r for r in csv.DictReader(open(place(flight))) if r["stage"] == "ship" and r["speed_kmh"] and r["alt_km"]]
    t, v, h = np.array([(float(r["t_s"]), float(r["speed_kmh"]) / 3.6, float(r["alt_km"]) * 1e3) for r in rows if 150 <= float(r["t_s"]) <= 640]).T
    end = t[np.argmax(v > 26450 / 3.6)]
    k = t <= end
    after = (t > end + 3) & (t < end + 70)
    slope, high = np.polyfit(t[after] - end, h[after], 1)
    felt = smooth(t[k], v[k], 6)[1][-40:].max() / G0
    return dict(seco=float(end), seco_h=float(high), seco_climb=float(slope), seco_v=float(v[(t > end) & (t < end + 12)].max()), ship_limit=float(felt))


def time_left(need, m, full, ve, limit):
    """s to gain `need` m/s: at full push first, then throttled to the limit (g)"""
    flow = full / ve
    tau = np.maximum(m - full / limit / G0, 0) / flow
    gain = ve * np.log(m / np.maximum(m - flow * tau, 1))
    return np.where(need < gain, m / flow * (1 - np.exp(-need / ve)), tau + (need - gain) / limit / G0)


def ship_burn(spec, start, path, share, dt=1.0):
    """The ship's burn from separation to cutoff. Its push up changes as a straight line in time, solved again every step, so that
    it reaches the real flight's height and climb when it reaches its speed. share: part of the full push it uses, from learn()"""
    v, h, sin = start
    m = (spec["ship_prop"] + spec["ship_dry"] + spec["cargo"]) * 1e3
    empty = (spec["ship_dry"] + spec["cargo"]) * 1e3
    full, ve, limit = spec["ship_push"] * TF * share, ISP_SHIP * G0, path["ship_limit"]
    n = len(v)
    vz, vx = v * sin, v * np.sqrt(1 - sin**2)
    done, end, track, felt = np.zeros(n, bool), np.full(n, np.nan), [], np.zeros(n)
    for i in range(900):
        v = np.hypot(vx, vz)
        track.append((v.copy(), h.copy()))
        go = ~done
        push = np.minimum(full, limit * m * G0)
        a = push / m
        left = np.maximum(1.03 * time_left(np.maximum(path["seco_v"] - v, 1), m, full, ve, limit), 6)
        net = 6 * (path["seco_h"] - h - vz * left) / left**2 - 2 * (path["seco_climb"] - vz) / left
        g = -pull(h, vx, 0, 1)[1]
        up = np.clip(net + g, -0.4 * a, 0.75 * a)
        across = np.sqrt(a**2 - up**2) - vx * vz / (RE + h)
        gain = (across * vx + (up - g) * vz) / v
        part = np.clip((path["seco_v"] - v) / np.maximum(gain * dt, 1e-3), 0, 1)  # the last step ends at the wanted speed
        now = go & (part < 1) & (gain > 0)
        end[now] = (i + part[now]) * dt
        part = part * dt * go
        vx, vz = vx + across * part, vz + (up - g) * part
        h = h + vz * part
        m = m - push / ve * part
        felt = np.maximum(felt, np.where(go, a / G0, 0))
        done |= now | (m <= empty)
        if done.all():
            break
    return dict(seco=end, h=h, climb=vz, v=np.hypot(vx, vz), left=(m - empty) / 1e3, track=np.array(track), felt=felt, dt=dt)


def fall_drag(mach, longer=1.0):
    """The booster falling tail first with its fins out, m2: from Flights 13, 14 and 16 between 28 and 11 km (starship-sim/out/check.txt)"""
    return np.interp(mach, [0, 1, 2.6, 3.2, 3.8, 5], [120, 190, 160, 180, 187, 180]) * (1 + 0.3 * (longer - 1))


def drop(x, h, vx, vy, m, longer, drag, dt=0.5, burn=17.0, track=None):
    """Fall without engines to the landing burn. burn: s the landing burn lasts. Gives where it would come down, and when it lights."""
    n = len(x)
    x, h, vx, vy = (np.array(a, float) for a in (x, h, vx, vy))
    lit, t_lit, v_lit, h_lit = np.zeros(n, bool), np.full(n, np.nan), np.zeros(n), np.zeros(n)
    best, t_best, high, t_high = np.zeros(n), np.zeros(n), h.copy(), np.zeros(n)
    for i in range(1200):
        t = i * dt
        v = np.hypot(vx, vy)
        if track is not None:
            track.append((np.where(lit, np.nan, v), np.where(lit, np.nan, h)))
        now = ~lit & (vy < 0) & (h < 0.45 * v * burn)
        t_lit[now], v_lit[now], h_lit[now] = t, v[now], h[now]
        lit |= now
        if lit.all():
            break
        rho, c, _ = air(h)
        a = 0.5 * rho * v * fall_drag(v / c, longer) * drag / m
        go = ~lit
        r = RE + h
        g = MU / r**2 - W * W * r * np.cos(LAT) ** 2 - vx**2 / r - CORI * vx
        better = go & (vy < 0) & (v > best)
        best, t_best = np.where(better, v, best), np.where(better, t, t_best)
        vx = vx + (-a * vx - vx * vy / r - CORI * vy) * dt * go
        vy = vy + (-a * vy - g) * dt * go
        x, h = x + vx * RE / r * dt * go, h + vy * dt * go
        top = h > high
        high, t_high = np.where(top, h, high), np.where(top, t, t_high)
    return dict(x=x + vx * burn * 0.25, lit=t_lit, v=v_lit, h=h_lit, best=best, t_best=t_best, high=high, t_high=t_high)


def go_back(spec, start, home, burn, dt=0.5):
    """The booster's way home: turn round, burn back with 13 engines until it would fall on the tower, fall, landing burn.
    home, from ways_home(): tilt, degrees the burn points up; push, share of 13 engines' full push; drag, against fall_drag()"""
    x, h, v, sin, fuel = start
    vx, vy = v * np.sqrt(1 - sin**2), v * sin
    m = spec["boost_dry"] * 1e3 + fuel
    ve = ISP_VAC * G0
    full = spec["boost_push"] * 13 / 33 * TF * ISP_VAC / ISP_SL * home["push"]
    n, done, end = len(x), np.zeros(len(x), bool), np.full(len(x), np.nan)
    track, i, up = [], 0, np.radians(home["tilt"])
    while not done.all() and i * dt < 150:
        t = i * dt
        track.append((np.hypot(vx, vy), h.copy()))
        on = (t >= TURN) & ~done
        if i % 2 == 0 and on.any() and (vx < 0).any():
            hit = drop(x, h, vx, vy, m, spec["longer"], home["drag"], 1.0, burn)["x"] <= 0
            now = on & hit & (vx < 0)
            end[now] = t
            done |= now
            on &= ~done
        r = RE + h
        g = MU / r**2 - W * W * r * np.cos(LAT) ** 2 - vx**2 / r - CORI * vx
        a = full / m * on
        go = ~done
        vx = vx + (-a * np.cos(up) - vx * vy / r - CORI * vy) * dt * go
        vy = vy + (a * np.sin(up) - g) * dt * go
        x, h = x + vx * RE / r * dt * go, h + vy * dt * go
        m = m - full / ve * dt * on
        i += 1
    way = []
    d = drop(x, h, vx, vy, m, spec["longer"], home["drag"], dt, burn, way)
    land = m - m * (1 - np.exp(-(d["v"] + 9.8 * burn) / (ISP_SL * G0)))
    return dict(d, burn_end=end, lit=end + d["lit"], t_best=end + d["t_best"], t_high=end + d["t_high"], caught=end + d["lit"] + burn, left=(land - spec["boost_dry"] * 1e3) / 1e3, first=np.array(track), fall=np.array(way), dt=dt)


def one(values, n):
    """the same figures for n runs"""
    return {k: np.repeat(np.array([x], float), n, 0) for k, x in values.items()}


def fly(spec, habit, path, home):
    """The whole flight: the booster's climb, its way home, and the ship to its cutoff"""
    up = climb(spec, habit)
    back = go_back(spec, (up["x"], up["h"], up["v"], up["sine"], up["fuel"]), home, home["burn"])
    vz = up["v"] * up["sine"]
    vx, late = np.sqrt(up["v"] ** 2 - vz**2), vz - 9.6 * STAGE_GAP
    v = np.hypot(vx, late)
    ship = ship_burn(spec, (v, up["h"] + (vz + late) / 2 * STAGE_GAP, late / v), path, path["share"])
    return up, back, ship


def way_home(flight, version, habit):
    """The turn, push and drag of a real booster's return: the best of a grid against the webcast"""
    t, v, h = readings(flight, "booster", 190)
    k = t < 390
    grid = np.array([(a, b, c) for a in np.arange(-12, 13, 2.0) for b in (0.8, 0.9, 1.0, 1.1, 1.2) for c in (1.0, 1.1, 1.2, 1.3, 1.4, 1.5)])
    n = len(grid)
    spec = one(dict(VERSIONS[version], cargo=CARGO[flight]), n)
    up = climb(spec, habit_rows([habit], np.zeros(n, int)))
    home = dict(tilt=grid[:, 0], push=grid[:, 1], drag=grid[:, 2], burn=np.full(n, LAND_BURN))
    b = go_back(spec, (up["x"], up["h"], up["v"], up["sine"], up["fuel"]), home, home["burn"])
    miss = np.zeros(n)
    for i in range(n):
        clock = up["meco"][i] + b["burn_end"][i] + np.arange(len(b["fall"])) * b["dt"]
        ok = ~np.isnan(b["fall"][:, 0, i])
        sv, sh = np.interp(t[k], clock[ok], b["fall"][ok, 0, i]), np.interp(t[k], clock[ok], b["fall"][ok, 1, i])
        use = t[k] > clock[0]
        miss[i] = np.mean(((sv - v[k])[use] / 30) ** 2 + ((sh - h[k])[use] / 1500) ** 2) if use.sum() > 60 else 1e9
    best = int(np.argmin(miss))
    return dict(tilt=grid[best, 0], push=grid[best, 1], drag=grid[best, 2], burn=LAND_BURN, miss=float(miss[best]))


def habit_rows(habits_list, which):
    """picks one flight's habits for each run"""
    keep = [k for k in habits_list[0] if k not in ("grid", "flight")]
    return dict({k: np.array([h[k] for h in habits_list], float)[which] for k in keep}, **({"grid": habits_list[0]["grid"]} if "grid" in habits_list[0] else {}))


def learn(flight, version):
    """everything the prediction copies from one flight"""
    habit, path = habits(flight, version), path_up(flight)
    shares = np.arange(0.76, 1.12, 0.02)
    n = len(shares)
    spec = one(dict(VERSIONS[version], cargo=CARGO[flight]), n)
    rows = habit_rows([path], np.zeros(n, int))
    home = dict(tilt=np.zeros(n), push=np.ones(n), drag=np.ones(n), burn=np.full(n, LAND_BURN))
    up, _, ship = fly(spec, habit_rows([habit], np.zeros(n, int)), dict(rows, share=shares), home)
    seco = up["meco"] + STAGE_GAP + ship["seco"]
    ok = ~np.isnan(seco)
    path["share"] = float(np.interp(-path["seco"], -seco[ok], shares[ok]))
    return dict(flight=flight, habit=habit, path=path, home=way_home(flight, version, habit) if flight in RETURNS else None)
