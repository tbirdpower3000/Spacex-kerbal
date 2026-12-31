# Starship Moon lander for KSP

Unofficial, fan-made, our own models. Based on what is published about SpaceX's lunar lander for NASA. Needs the StarshipV3 parts and the StarshipRefuel refueling port.

**State:** loads in KSP 1.12.4 without errors and has stood on the launch pad. Launch, landing, lift and lights not yet proven in the game.

## Install (KSP closed)
- `out/GameData/StarshipMoon` goes into `GameData`.
- `out/crafts/*.craft` goes into a save's `Ships/VAB`; `out/thumbs/*.png` goes into KSP's `thumbs` folder as `<save>_VAB_<name>.png`.
- Real Earth: `out/crafts-real-earth/*.craft`. Stats switch by themselves when Module Manager and Real Solar System are installed.
- Undo: delete `GameData/StarshipMoon` and the craft file.

## Fly it
1. Launch, separate, reach orbit on the Raptors. Out of the air, open the solar arrays (right-click the landing engine ring).
2. Fill it from the tanker or depot through the port on its back. Close the array on that side first: they fold together.
3. Burn for the Mun, brake into a low orbit, brake for landing on the Raptors.
4. G lowers the legs. About 100 m up and falling slowly, press 1 for the landing engines. The switch cuts the throttle to zero, so bring it up at once: "Throttle to hover" in the ring's menu says how much. Touch down under about 3 m/s.
5. Crew cabin menu: open the lift, let Kerbals out onto it, send it down. It can be called from the ground.
6. To dock a crew ship with a standard KSP port, open the nose cap.

## The trip in numbers
`out/mission.json`, from `src/mission.py`. Fuel left after each step, starting with full tanks (450 t) in a 100 km orbit of Kerbin, no cargo:
leave Kerbin 311 t, Mun orbit 273 t, landed 179 t, back in Mun orbit 118 t, back in Kerbin orbit on engines only 35 t.
Without refueling it can land and climb back to Mun orbit, but not come home. It has no heat shield, so it must never enter an atmosphere.
Real Earth, full tanks (1,600 t), no cargo: it lands and gets back to low lunar orbit with about 90 t left, which isn't enough to brake into Earth orbit. The real plan is the same: the crew comes home in another ship.

## Published, read from renders, or ours
- Published: 9 m wide, about 52 m tall, six Raptors, landing engines high on the hull used near the ground, no flaps or heat shield, two airlocks, a lift about 35 m up, docking port on the nose.
- From descriptions of leaked 2023 renders (not confirmed): 18 landing engines in six pods, five arrays 18 m long with a gap for the lift, four legs, black engine section.
- Ours: leg shape and 24 m footprint, windows, lift design, landing engine push (100 kN each) and efficiency, weights, four seats.
Sources are listed in `src/figures.py`.

## Rebuild
Python 3.11 with bpy 4.2.0, scipy, numpy<2, from `src`: `sh make_plugin.sh <KSP Managed folder>`, `python mission.py`, `python makelander.py`, `python check.py`, `python pictures.py landed launch lift legs pods nose stack thumb`.
Log lines in KSP.log start with `[StarshipMoon]`, with one line every 2 seconds in the last 5 km of a landing.
