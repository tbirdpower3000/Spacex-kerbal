"""Gathers what the build scripts made into ready-to-install/. Called by build.sh. A texture whose picture didn't change keeps its old file, so git sees no change."""
import os, shutil, struct, sys, zlib
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."); sys.path.insert(0, os.path.join(R, "starship-measure/src")); import flight16; O = os.path.join(R, "ready-to-install"); N = O + ".new"
def picture(p):
    b = open(p, "rb").read(); i, head, data = 8, b"", b""
    while i < len(b):
        n, = struct.unpack(">I", b[i:i + 4]); t = b[i + 4:i + 8]
        if t == b"IHDR": head = b[i + 8:i + 8 + n]
        if t == b"IDAT": data += b[i + 8:i + 8 + n]
        i += 12 + n
    return head, zlib.decompress(data)      # our own files are always written unfiltered
shutil.rmtree(N, ignore_errors=True); G = os.path.join(N, "GameData"); cp = lambda a, b: shutil.copytree(os.path.join(R, a), b, dirs_exist_ok=True)
cp("starship-mod/out/KSP/GameData/StarshipV3", os.path.join(G, "StarshipV3")); cp("starbase-jsc/out/GameData/StarbaseJSC", os.path.join(G, "StarbaseJSC")); cp("starship-refuel/out/GameData/StarshipRefuel", os.path.join(G, "StarshipRefuel")); cp("starship-moon/out/GameData/StarshipMoon", os.path.join(G, "StarshipMoon"))
shutil.move(os.path.join(G, "StarshipV3", "Ships"), os.path.join(N, "Ships")); cp("starship-refuel/out/crafts", os.path.join(N, "Ships", "VAB")); cp("starship-refuel/out/crafts-real-earth", os.path.join(N, "Ships-real-Earth", "VAB"))
cp("starship-v4/out/GameData/StarshipV4", os.path.join(G, "StarshipV4")); cp("starship-v4/out/crafts", os.path.join(N, "Ships", "VAB")); cp("starship-v4/out/crafts-real-earth", os.path.join(N, "Ships-real-Earth", "VAB"))
cp("starship-moon/out/crafts", os.path.join(N, "Ships", "VAB")); cp("starship-moon/out/crafts-real-earth", os.path.join(N, "Ships-real-Earth", "VAB"))
cp("starship-crew/out/GameData/StarshipCrew", os.path.join(G, "StarshipCrew")); cp("starship-crew/out/crafts", os.path.join(N, "Ships", "VAB")); cp("starship-crew/out/crafts-real-earth", os.path.join(N, "Ships-real-Earth", "VAB"))
cp("f104/out/GameData/F104", os.path.join(G, "F104")); cp("f104/out/crafts", os.path.join(N, "Ships", "SPH"))
os.makedirs(os.path.join(G, "StarshipGauge", "Plugins")); shutil.copy(os.path.join(R, "starship-gauge/out/plugin/StarshipGauge.dll"), os.path.join(G, "StarshipGauge", "Plugins"))
os.makedirs(os.path.join(G, "StarshipFailures", "Plugins")); shutil.copy(os.path.join(R, "starship-failures/out/plugin/StarshipFailures.dll"), os.path.join(G, "StarshipFailures", "Plugins"))
os.makedirs(os.path.join(G, "StarshipTrip", "Plugins")); shutil.copy(os.path.join(R, "starship-trip/out/plugin/StarshipTrip.dll"), os.path.join(G, "StarshipTrip", "Plugins"))
os.makedirs(os.path.join(G, "StarshipMissions", "Plugins")); shutil.copy(os.path.join(R, "starship-missions/out/plugin/StarshipMissions.dll"), os.path.join(G, "StarshipMissions", "Plugins"))
cp("starship-sounds/out/GameData/StarshipSounds", os.path.join(G, "StarshipSounds")); cp("starship-sounds/out/plugin", os.path.join(G, "StarshipSounds", "Plugins"))
cp("starship-measure/out/plugin", os.path.join(G, "StarshipMeasure", "Plugins")); flight16.write(os.path.join(G, "StarshipMeasure", "PluginData"))
kept = 0
for d, _, fs in os.walk(N):
    for f in fs:
        p = os.path.join(d, f); old = os.path.join(O, os.path.relpath(p, N))
        if f.endswith(".png") and os.path.exists(old) and picture(old) == picture(p): shutil.copyfile(old, p); kept += 1
shutil.rmtree(O, ignore_errors=True); os.rename(N, O); print("ready-to-install/:", sum(len(f) for _, _, f in os.walk(O)), "files,", kept, "textures unchanged")
