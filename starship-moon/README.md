# Starship Moon lander for KSP

Unofficial, fan-made, our own models. Based on what is published about SpaceX's lunar lander for NASA. Needs the StarshipV3 parts and the StarshipRefuel refueling port.

**State:** loads in KSP 1.12.4 without errors and has stood on the launch pad. Launch, landing, lift, lights and the automatic landing not yet proven in the game.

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
6. To dock the [crewed Starship](../starship-crew/README.md), press Dock on the display: the nose cap opens by itself. By hand, or for any other ship with a standard KSP port, open the cap first.

## Let it land by itself
1. Fly the lander alone into a low orbit round a world without air, such as the Mun. Its high point must be lower than the world's own radius. The "Automatic landing" panel appears.
2. Press "Find a landing spot". It shows the slope, the time, the fuel it takes, and whether enough is left to climb back to orbit. To come down near a ship that already stands there, set that ship as your target first. Your orbit must pass over it.
3. Press "Land there". It does the burns, lowers the legs and changes to the landing engines.
4. "Skip the waits with time warp" is the same switch as "Auto time warp" on the flight display. "Skip to the burn" skips one wait, up to 45 s before the engines start.
5. "Abort: back to orbit", or KSP's abort key (Backspace), stops the landing and flies the ship back to a low orbit. The button shows the fuel that takes, with a fifth to spare, and is off when there isn't enough.
6. A green ring shows where it will come down. To land somewhere else, press I, J, K or L (away from you, left, closer, right, as you look at it) or tick "Pick it with the mouse" and click on the ground. One press is 20 m near the ground and up to 1 km high up. The new spot turns from yellow to green when the ship goes there, and the panel says what the move costs in fuel. It stays where it was, and the new spot turns red, if the ground is too steep (over 6 degrees), out of reach, or too dear, or if something stands there. Moving ends about 100 m above the ground; the panel counts down to it.
7. Any flight key, or "Stop", gives you the ship.

## Let it lift off by itself
1. Send the crew lift up and fold it first. On the ground the panel is called "Back to orbit" and shows how much fuel the way up takes and how much is left then.
2. To meet a ship in orbit, such as the one that takes the crew home, set it as your target. The panel says how far this place is from that ship's orbit, and when it passes under it. "Wait for its orbit with time warp" waits for that.
3. Press "Back to orbit". It lifts off on the landing engines, changes to the Raptors 30 m up, folds the legs and ends in a low orbit clear of the highest ground. There the "Moon trip" panel offers the way home. Any flight key gives you the ship.

Without a target it goes against the Moon's turning, because the [Moon trip autopilot](../starship-trip/README.md) arrives that way round. That is our choice.

## How it works
`Planner.cs` picks the spot and flies the landing ahead, `Descent.cs` steers, `Redirect.cs` decides if the spot can be moved, `Meter.cs` measures the engines' push, `Ascent.cs` flies back up after an abort, `BurnCheck.cs` compares push, fuel and specific impulse for the log, `Landing.cs`, `Choosing.cs` and `Lifting.cs` connect them to KSP. The braking curve is Apollo's (Klumpp, "Apollo lunar descent guidance", 1974). SpaceX hasn't published its own, so every limit is ours.

Test flights without KSP, on made-up hills, with wrong push (7 % weak to 5 % strong), engines up to 0.8 s late, controls at 60 to 110 %, ground up to 8 m off, now and then an impossible reading, and in one flight of four a second in which the ground seems to be 3 m under the soles, 100 flights a batch. In one of three, much of the engines' push is missing without the ship being told:

| World | Flights | Landed | Refused | Lost | Hardest landing |
|---|---|---|---|---|---|
| Mun | 1,000 | 998 | 0 | 2 | 2.4 m/s |
| Minmus | 1,000 | 999 | 0 | 1 | 1.1 m/s |
| The real Moon | 1,000 | 998 | 0 | 2 | 2.5 m/s |

In the 5 that count as lost, the landing engines lost about two thirds of their push in the last 3 to 7 seconds and the ship touched down at 2.7 to 2.9 m/s, over the limit of 2.5 m/s. No other flight was lost. In a later batch of 2,700, two were lost in the same way and touched down at 5 and 6 m/s.

In an earlier batch of 3,000 flights without engine losses, build moon-4 lost 19 and refused 37, and moon-5 lost and refused none. What changed in moon-5:

- A turn is never faster than the reaction wheels alone can stop. Before, a turn begun with the engines' swing could run on after they shut down.
- Below 16 m, and near the spot, it only stands still. Before, it could still be sliding toward the spot when it touched down.
- While it waits near the ground it holds a height. Before, engines weaker than believed let it sink all the way.
- A height that jumps by more than 15 m and an eighth of the height is not believed for 2 seconds. This follows Apollo's lander, which tested its landing radar in the same way (50 feet and an eighth): `SERVICER.agc` in the [Luminary 099 listing](https://github.com/chrislgarry/Apollo-11), public domain. The idea is Apollo's, the code is ours.
- "Too heavy" now goes by the weight after braking.

The ship measures what its engines really push (`Meter.cs`), as Apollo's did with its accelerometers: it compares the speed gained with the push ordered and corrects the throttle. Landing engines too weak to stop the ship in the height left hand back to the Raptors. In one test flight of three, up to half the Raptors' push and 70 % of the landing engines' is missing without the ship being told.

After each burn the log has one line with three figures that should agree: the push KSP reports, the push from the fuel burned times the specific impulse KSP reports (325 s for the landing engines, 330 and 355 s for the Raptors, tuned for play on Kerbin), and the share of full push from the speed gained.

Not simulated: legs flexing or sliding on the ground, fuel sloshing, rocks, and KSP's own engine and steering behavior.
The ship never falls faster while braking than it can still stop from after turning upright. Before, a landing that came in more than about 8 km above its spot, as into a deep basin behind mountains, could be lost: another test in this project found that.

Aborts, pressed at a random moment between the first burn and the ground, in the same simulator: 2,998 of 2,998 came back to an orbit clear of the highest ground. None ran out of fuel, and none that began above 300 m came closer than about 220 m to the ground. The order of events is from Apollo's abort programs (P70 and P71 in Luminary 099): full push at once, straight up near the ground, then over into orbit. The code and the limits are ours. Real burns only.

## Moving the landing spot
![The markers and the panel](pictures/spot.png)

A drawing from `src/spotpic.py`, not a screenshot. The numbers in it are from one simulated landing on the Mun.

Apollo's crews moved their landing point from about 2 km up, one click of the hand controller at a time, and the computer worked out a new way there (program P64, "landing point redesignation", in the Luminary 099 listing). The idea is Apollo's, the code and limits are ours. Apollo's computer took every click; ours first flies the rest of the landing ahead, to the old spot and to the new one, with the engines' measured push. The difference is the cost it shows.

Simulated, with the same errors as above and the spot moved about 18 times in the last minutes of each flight, by up to 67 km from high up:

| World | Flights | Landed | Moves taken | Refused | Real fuel against the cost shown |
|---|---|---|---|---|---|
| Mun | 297 | 297 | 3,871 | 379 | 5 t less to 3 t more |
| Minmus | 297 | 296 | 7,820 | 456 | 10 t less to 3 t more |
| The real Moon | 297 | 297 | 4,232 | 354 | 4 t less to 3 t more |

The one that counts as lost had a third of its landing engines' push left and touched down at 1.0 m/s, but 1.3 m/s sideways, over the limit of 1. All 891 aborts after a move came back to orbit. When nobody moves the spot, each landing is the same as in the build before, number for number.

Two faults were found and fixed on the way. Sent far away on Minmus, the ship climbed instead of sliding over, until the fuel ran out. And one abort after a bold move hit a hill, because the way up was worked out only once. It is now checked again every 3 s while the ship falls or is low.

Liftoffs, in the same simulator: 450 of 450 reached orbit, 150 on each world, a third of them into another ship's orbit plane. The plane was right within 3 degrees on Minmus and 1 degree on the other two, and the fuel within 3 % of what was said with whole engines.

Run them with `mcs -out:land.exe Descent.cs Meter.cs Ascent.cs Planner.cs Redirect.cs LandSim.cs && mono land.exe 100`.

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
Log lines in KSP.log start with `[StarshipMoon]`, with one line every 2 seconds in the last 5 km of a landing. The automatic landing's lines start with `[StarshipMoon] landing:`.
