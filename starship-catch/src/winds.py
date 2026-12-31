"""python winds.py: real weather above Starbase. Picks 250 random two-day blocks of 2003-2022 from ERA5 (the European weather centre's record of the real atmosphere, public copy by WeatherBench 2)
and keeps the column nearest the launch tower, every 6 hours: wind, temperature and pressure from the ground to 20 km. Writes ../data/weather.json. Needs numpy, numcodecs. About 10 GB passes through; nothing big is stored."""
import json, pathlib, time, urllib.request, numpy as np, numcodecs
from concurrent.futures import ThreadPoolExecutor
B = "https://storage.googleapis.com/weatherbench2/datasets/era5/1959-2023_01_10-6h-240x121_equiangular_with_poles_conservative.zarr/"; codec = numcodecs.Blosc()
def get(p, dtype="<f4"):
    for k in range(5):
        try: return np.frombuffer(codec.decode(urllib.request.urlopen(B+p, timeout=60).read()), dtype)
        except Exception:
            if k == 4: raise
            time.sleep(2**k)
lat, lon, lev = get("latitude/0", "<f8"), get("longitude/0", "<f8"), get("level/0", "<i8"); hours = np.concatenate([get(f"time/{i}", "<i8") for i in range(4)])[:93544]
la, lo = int(np.argmin(abs(lat-25.9966))), int(np.argmin(abs(lon-(360-97.1542)))); print("column", lat[la], lon[lo]-360, "levels", lev)
def block(c):
    up = {k: get(f"{v}/{c}.0.0.0").reshape(8, 13, 240, 121)[:, :, lo, la].copy() for k, v in dict(u="u_component_of_wind", v="v_component_of_wind", T="temperature", z="geopotential").items()}
    lowr = {k: get(f"{v}/{c}.0.0").reshape(8, 240, 121)[:, lo, la].copy() for k, v in dict(u10="10m_u_component_of_wind", v10="10m_v_component_of_wind", T2="2m_temperature", msl="mean_sea_level_pressure").items()}
    out = []
    for i in range(8):
        z = up["z"][i]/9.80665; o = [j for j in np.argsort(z) if z[j] > 60]
        out.append(dict(when=str(np.datetime64("1959-01-01T00")+int(hours[c*8+i])), block=int(c), h=[10.]+[round(float(z[j]), 1) for j in o], u=[round(float(lowr["u10"][i]), 2)]+[round(float(up["u"][i][j]), 2) for j in o], v=[round(float(lowr["v10"][i]), 2)]+[round(float(up["v"][i][j]), 2) for j in o],
            T=[round(float(lowr["T2"][i]), 2)]+[round(float(up["T"][i][j]), 2) for j in o], p=[round(float(lowr["msl"][i])/1000*float(np.exp(-10*9.80665/287.05/lowr["T2"][i])), 3)]+[round(float(lev[j])/10, 3) for j in o]))
    return out
if __name__ == "__main__":
    t = np.datetime64("1959-01-01T00")+hours; a, b = np.searchsorted(t, np.datetime64("2003-01-01"))//8+1, np.searchsorted(t, np.datetime64("2023-01-01"))//8; pick = np.sort(np.random.default_rng(1631).choice(np.arange(a, b), 250, replace=False))
    with ThreadPoolExecutor(8) as p: W = [x for y in p.map(block, pick) for x in y]
    json.dump(dict(source="ERA5, WeatherBench 2 copy, 1.5 degree grid, 6-hourly", lat=float(lat[la]), lon=float(lon[lo]-360), profiles=W), open(pathlib.Path(__file__).parent.parent/"data/weather.json", "w")); print(len(W), "profiles", W[0])
