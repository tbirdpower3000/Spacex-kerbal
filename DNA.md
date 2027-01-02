# Project DNA

Read this first. It says what this mod is, the rules for working on it, and the real numbers behind each system.

**Keep it true:** a change to a rule, a number or how something works updates this page in the same pull request. Where this page and the code differ, the code is what the game runs, so fix this page.

- Making a model or a new part: [MODEL_GUIDE.md](MODEL_GUIDE.md)
- Installing and rebuilding: [README.md](README.md)

Describes the mod as of 2026-12-31. Each choice is marked:

- **[owner]** The project owner decided this. Don't change it without asking them.
- **[ours]** Claude proposed it and it is in use. It can change for a good reason.

## 1. What it is

SpaceX's Starship in Kerbal Space Program (KSP) 1.12, at real size, built and flown the way the real one is as far as the game allows. It comes with the places and ships around it: Starbase, a mission control, tankers, a depot, a Moon lander, and later other craft.

It is two things at once **[owner]**:

- **A mod to play.** The owner flies it, by hand and on autopilot.
- **A simulator to learn from.** KSP is used to test Starship ideas against real science and real flight data.

It is unofficial and fan-made.

## 2. Core rules

1. **Plain KSP is enough. [owner]** No other mods are needed. Extras such as Real Solar System are used if they are there and never required.
2. **Real sizes. [owner]** 9 m wide, 124.4 m tall stacked. Parts don't have to line up with KSP's own.
3. **Our own models, from code. [owner]** Every model, texture, setting and rocket file is made by a script that gives the same result every time. Never edit a finished file by hand: change the script and rebuild.
4. **Real science and engineering. [owner]** Figures come from published sources. Say which are published, which are estimates and which are our own design.
5. **Keep to orbital mechanics. [owner]** Ships move by burning fuel. No teleporting, no edited orbits, no free fuel. A trip has to add up on paper.
6. **Works on both worlds. [owner]** Kerbin figures are the default. Real-Earth figures switch on when Real Solar System and Module Manager are installed.
7. **By hand or on autopilot. [owner]** Starship and Super Heavy each have their own switch, and the pilot can always take over. Touching a flight key hands Starship back.
8. **KSP's Vehicle Assembly Building stays as it is. [owner]** The full rocket doesn't fit in it, so it comes as a ready-made rocket launched from the launch pad's own list.
9. **Say what has been tried. [ours]** "Checked on paper", "loads in the game" and "flown in the game" are three different things. Never write one when you mean another.
10. **Copy nothing. [ours]** No art from other mods, no logos, no KSP files in this repository. Other Starship mods may be all rights reserved.
11. **A testing ground against SpaceX's real flights. [owner]** Predict each flight before it launches, compare once it has flown, and use what we got wrong to improve the simulator and the KSP setup. Every prediction carries its date and is never changed afterwards, and the page says openly what was wrong. **[ours]** How it works, and the scorecard: [REAL_FLIGHTS.md](REAL_FLIGHTS.md).
12. **Measure it properly. [owner]** Every prediction and comparison reports accuracy, precision and error propagation. Repeat the same flight at least three times to measure precision. With too few flights, say "not enough flights" instead of guessing.
13. **Keep every flight. [owner]** Real flights, KSP flights and simulator runs go into one table with their full conditions: rocket, fuel, cargo, launch site, orbit, autopilot version, autopilot or by hand, settings and result. Nothing gets deleted.

## 3. Look and feel

- Bare steel with black heat tiles on the belly, six engines on the ship and 33 on the booster: Starship V3.
- Real order of events: hot staging, boostback, tail-first fall on the grid fins, landing burn, catch between the tower's arms.
- The flight display looks like a launch webcast strip. **[ours]**
- Plain words in menus and messages. A player should not need to know KSP's jargon.

## 4. The systems and their numbers

### Starship and Super Heavy: `starship-mod`

Sizes live in `src/spec.py`, weights and thrust in `src/stats.py`.

| Size | Value | Basis |
|---|---|---|
| Hull | 9.0 m | published |
| Ship, booster, stack height | 52.1, 72.3, 124.4 m | published |
| Span over the rear flaps | 17.0 m | published |
| Fin, flap and nose shapes | see `spec.py` | measured from photos, most within 0.1 to 0.8 m |

| | Kerbin **[ours]** | Real Earth |
|---|---|---|
| Booster fuel, empty mass | 1,500 t, 300 t | 3,650 t, 275 t |
| Ship fuel, empty mass | 450 t, 180 t | 1,600 t, 100 t |
| Liftoff mass with 100 t of cargo | 2,530 t | 5,725 t |
| Push against weight at liftoff | 1.73 | 1.44 |
| Speed change needed, available | 3,400, 5,066 m/s | 9,400, 10,112 m/s |

Kerbin is about a tenth of Earth's size, so the ship is made heavier and weaker there to stay fun to fly. Real-Earth fuel loads are published; the empty masses are estimates or figures for older versions.

- KSP's two standard fuels stand in for methane and oxygen.
- 12 t of the ship's fuel sits in the nose, so the belly flop stays balanced.
- On paper the belly flop balances with up to about 20 t of cargo.
- The booster's 33 engines are one part, with sets of 33, 13 and 3.
- The crew cabin has 16 seats and swaps with the payload bay. The cabin, the legs and the steering thrusters are our own design. These legs don't unfold yet, and the payload door doesn't open yet.
- 12 steering thrusters burn the main tanks' own fuel.

### Starship V4: `starship-v4`

- New rockets beside V3: tanker, cargo and crewed. V3's parts and rockets stay as they are, and there is no V1 or V2. **[owner]**
- V3's nose, bay, flaps, legs and fins, with longer tanks, nine engines on the ship and stronger engines. **[ours]**

| | Kerbin **[ours]** | Real Earth | Basis on the real Earth |
|---|---|---|---|
| Ship, booster, stack height | 70, 81, 151 m | the same | stated plans |
| Ship fuel, empty mass | 720 t, 234 t | 2,560 t, 131 t | Elon Musk's "over 60 % more"; estimate |
| Booster fuel, empty mass | 1,650 t, 315 t | 4,050 t, 290 t | planned; estimate |
| Fuel a tanker delivers | 420 t | 250 t | simulated; Elon Musk says more than 200 t |

- The flights should match what Elon Musk and SpaceX state. **[owner]** We compare and say where they differ, and don't adjust figures until they fit. **[ours]**
- Our simulator is generous: V3 gets about 155 t to orbit in it, against the 100 t stated. So count tanker flights with 200 t for V4, not 250 t.
- The autopilot (build hud-21) scales its air forces to the longer ship, climbs steeper on the real Earth, and reads each ship's engine swing from the part. V3 passes all its tests. One change is for V3 too: while falling, the ship no longer changes its mind about which engines to land on.
- Simulated only: the booster was caught in all 6 launches, the ship in 35 of 37 returns (autopilot build hud-33).
- A V4 Moon lander and a V4 depot. **[owner]** Nobody has published either, so they are our own design: V3's, with V4's tanks and nine engines, and legs a quarter larger. Empty on the real Earth 142 t and 117 t, on Kerbin 237 t and 205 t. **[ours]** Checked outside the game only.
- On the real Moon the V4 lander saves no launches without cargo: 8 to land and get back to Moon orbit, against 7 with V3's, because it is heavier. It can land 100 t and come back up in 11 launches, which V3's can't. On the Mun it saves one launch. A depot filled first saves one or none. `starship-v4/src/moontrip.js` does the sums.

### Testing ground against SpaceX's flights: `flight-forecast`

- Every real flight is predicted before it flies, compared afterwards, and the misses are used to improve our simulators. **[owner]** A forecast is made once and never changed. **[ours]**
- Waiting for their flight: Flight 17 (made 1 January 2027) and the first V4 (made 31 December 2026). **[ours]**
- Flight 17 should be like Flight 16: the booster lets go at T+2:19, 55 km. V4 should let go at about T+2:09, 40 km.
- On past flights, our simulation alone did worse than "like the last flight". Started from the last real flight's numbers it does about as well. On V3's first flight every method missed by a lot, so expect surprises from V4.
- Biggest gap between KSP and the real V3 in the flights so far: our ship stopped its engines at 203 km, the real ones at 148 to 164 km. Build hud-27 and later stop at 160 km. Not compared with a flight yet.

### Heat shield: `starship-mod/src/shield.py`, `StarshipTiles.cs`

- The black-tiled belly is the heat shield. **[owner]** The engine end is bare steel. **[ours]**
- KSP heats a part as a whole, so our plugin works out how much of the surface facing the air is tiled.
- **On Kerbin** KSP's own heat is used. Tiles take 3,000 K and let in a tenth of the heat. Bare steel takes 1,800 K. A thin backup layer burns above 2,400 K. Its weight comes out of the part's own. **[ours]**
- **On the real Earth** our own heat replaces KSP's on the hull and flaps (`HeatMath.cs`). **[owner]** KSP read far too low there: 1,136 K at the nose on the flight of 1 January 2027, mostly because our older setting let in only 2 % of the heat.
  - Eight points on the tiles of each hull part, with their weights worked out beforehand, and two on its bare steel. Each point has the heating of Sutton and Graves's published formula, the glow, and the heat soaking through a tile into the steel. It runs on its own processor thread.
  - Tiles melt at 1,978 K (published for the Shuttle's LI-900 tile; Starship's aren't). The spot is then bare steel, which melts at 1,670 K, and then the part is lost. The backup layer does nothing there.
  - Simulated on the recorded flight of 1 January 2027, 281 t: nose tip 1,841 K, average over the nose 835 K, steel under the tiles 489 K. The belly is about 1,340 K. Our error there is about 150 K either way, from the tiles' coating and the nose tip's radius, which aren't published. **[ours]**
  - Engines, legs, thrusters and the crew port keep KSP's heat.
- On paper, returns from low Kerbin orbit, the Mun and low Earth orbit work. A return from the Moon to the real Earth does not.

### Lights: `starship-mod/src/lights.py`, `StarshipLights.cs`

- Every Starship version has red, green and flashing white position lamps, landing and docking lights, and lit windows where it has windows. KSP's lights button (U) switches them.
- The lamp colours follow SpaceX's Dragon. We found nothing published about lamps on Starship, so where they sit is our own design. **[ours]**

### Autopilot and flight display: `starship-mod/src/autopilot`

- Starship starts on manual and Super Heavy on autopilot. **[ours]**
- The grid fins stay open for the whole flight, like the real ones. **[owner]**
- The catch arms are damped, so the booster doesn't bounce off. **[owner]** They accept up to 4 m/s, 9 degrees of lean and 2.2 m off centre. **[ours]**
- Fuel kept for the booster's return: about 380 to 435 t on Kerbin and 475 to 530 t on the real Earth.
- The tower catches the booster only after a launch from Starbase. From anywhere else the booster lands on its engines where it took off.
- "Fly home" brings Starship back from orbit by real burns, into the arms of the first free tower: Starbase, then the second pad. If neither is free, it lands on the ground nearby. **[ours]**
- Starship lands on its three sea-level engines when they push more than 1.5 times its weight. A heavier ship starts on six and drops to three once three can finish. Near the ground a vacuum engine burns as much as a sea-level one for a third of the push, which used up nearly all the fuel at the first tower catch. Since build hud-18, tested in the simulator, not yet flown in KSP. **[ours]**
- Super Heavy's catch in wind: at most 12 degrees of lean near the end of the burn, a wait beside the arms until the drift has stopped, and a correction for steady wind. Since build hud-19, tested in the simulator, not yet flown in KSP. **[ours]**
- Fly home on the real Earth: three Starships came down 800 to 1,170 km short on 2026-12-31 and crashed (build hud-21), however much fuel they had. Our drag figures came from Kerbin's slower returns, and KSP brakes 1.4 to 1.6 times harder above Mach 10 and up to 3 times harder in very thin air. Build hud-22 plans with KSP's own curves. Flown once (crewed V4): its expected drag was 7 % too low between 70 and 50 km, where hud-21's was 42 % too low, and the ship lit its engines over Starbase 9 m off its aim. It was lost at the tower, see section 5. **[ours]**
- Both ships use the measured distance to the ground, not the height above the tower. **[owner]** A ship that can't get back to its place lands softly on the ground below it. Since build hud-22. Flown in KSP once, at Kerbin on 2027-01-01 after the Mun flyby: 2.3 m/s at touchdown, upright, 22 t of fuel left. **[ours]**
- Fly home doesn't turn or burn while another ship is close. It backs away first, and holds the braking burn if that would pass within 50 m. Since build hud-22, not yet flown in KSP. **[ours]**
- Before the fall, Fly home pumps fuel down to the main tank, so that the flaps can hold the nose. A nearly empty Tanker tipped over at 22 km on the real Earth, with its flaps at the end of their travel. Fitted to two falls, since build hud-22, not yet flown in KSP. **[ours]**
- Fly home comes in stages: it aims 250 m beside the tower first, and at the tower only once the ship falls flat below 480 m/s. **[owner]** The figures are ours. In simulation it waits 12 hours in orbit on the real Earth on average instead of 23, because it no longer skips a pass it had chosen. Since build hud-24, not yet flown in KSP. **[ours]**
- At a tower, Starship waits with its whole tail clear of the arms, whatever its length. If they don't take it in time it leaves them and lands on the ground in front of the tower. Landing burns run at normal time speed. Since build hud-26, after a V4 was lost at the tower on the real Earth on 2026-12-31; a V3 and a V4 have been caught with it since. Since hud-28 it doesn't climb back up once it is on its way down between the arms, comes in 12 m on the open side, and waits until its foot is over the gap too (not yet flown in KSP). **[ours]**
- On the real Earth, V3's booster turns at 90 km after its boostback burn, as on Flight 16. It is let go at the same moment as before. **[owner]** Since build hud-25, simulated only.
- The autopilot has the onboard systems of a real spacecraft: it reads mass, speed, flight path and fuel and changes the plan with them, compares expected with actual drag, checks its readings, engines and tanks, and plans on several processor cores. The tower's heading is a rotation tensor, the ship's mass an inertia tensor, and place and path are also kept in spherical coordinates. **[owner]** Compared with real vehicles in [SPACECRAFT.md](flight-standard/SPACECRAFT.md). Since build hud-24, not yet flown in KSP. **[ours]**
- An "Auto time warp" switch lets the autopilot and automatic docking speed up the waits. It is off until the player turns it on. The Moon trip and the Moon landing follow the same switch. **[ours]**
- The autopilots know about each other through one shared notice (`starship-helm`). One flies at a time, and its panel says what it waits for. **[owner]** Every skipped or automatic wait ends 45 s before the engines start, not before the node. **[owner]** The ship turns to the burn first, and "Skip to the burn" takes the player on after looking around. **[owner]** Each decision is written down with its reason and numbers, for a list on the flight display. **[owner]** The Moon trip doesn't take a ship that the main autopilot is landing, or one whose trip home has ended. **[ours]** Since builds moon-9, trip-7 and refuel-21. The display's own part comes with its next build. Checked outside the game only.
- On the real Earth the autopilot climbs the first stage at 95 % throttle, because at full power our climb ran ahead of the real flights. **[owner]** Flying by hand, the ship's own burn and Kerbin are unchanged.
- On the real Earth Starship's own burn stays under 4 g and stops the engines at 160 km, 20 km above the air. The path then rises by itself to 203 km, where a burn of about 13 m/s makes the orbit round, 44 minutes later. **[owner]** Real Flights 13 to 16 peaked at 3.3 to 4.0 g and stopped at 148 to 164 km; ours reached 5.6 g (V3) and 6.6 g (V4). It saves 5 to 14 t of fuel in simulation (V3 and V4, with and without cargo). The idea comes from Oberth (1923) and Sänger (1933): less time spent holding the ship up. Kerbin is unchanged. In build hud-27, not flown yet.
- The Moon lander and the depot get the same automatic climb on Super Heavy, V3 and V4, with the booster's return. **[owner]** They have no flaps or heat shield, so they never turn back to land and keep no fuel for it. Since build hud-29, simulated only. **[ours]**
- The autopilot's panel shows the speed KSP's nav ball shows and names it: surface, orbit or target. **[owner]** In Target mode it used to show the speed over the ground, thousands of m/s against a few. The steering never used that number. Since build hud-30. **[ours]**
- Both ships come down beside the tower first, about 40 m in front of it, and go in between the arms only when the landing engines push as they should, the tower is free, they hang still and there is fuel for it. Otherwise they land on the ground there. **[owner]** A switch on the HUD turns it off, back to straight in. **[owner]** It costs Super Heavy about 9 t of fuel on the real Earth and Starship 3 to 6 t. In simulation as many boosters are caught as before, 986 of 1,000 with wind against 985 straight in, and with 3 of the 13 landing engines dead 11 of 200 touch the tower instead of 98. Since build hud-31. A V4 tanker was caught this way on the real Earth on 2027-01-01, at 0.5 m/s. Super Heavy's: simulated only.
- Fly home sets off whenever the fuel is enough to land beside the tower: 50 t for an empty Tanker on Kerbin, 22 t on the real Earth. With too little for the arms it lands on the ground. **[owner]** Keep 65 t and 35 t to be caught. Since build hud-31.
- When the way down misses Starbase and the ship is still above the thick of the air, it spends spare fuel on a push or another round to get back to the tower, never the landing fuel. Otherwise it lands where it comes down. **[owner]** In 119 simulated misses 90 were caught. Since build hud-32, simulated only.
- A ship too heavy to land can dump fuel with a button, after a second press. It stops by itself and never takes the landing fuel. **[owner]** Since build hud-32, simulated only.
- The panel has a "What it's doing" tab: which autopilot is in charge, what it waits for and a key to skip the wait. **[owner]** Since build hud-32.
- While two ships are docked, the autopilot doesn't count landing engines. Before build hud-33 it took both ships' engines as its own healthy figure, and after undocking it landed beside a free tower. This happened to a V4 tanker on the real Earth on 2027-01-01. Hud-33 isn't flown yet.
- In a game with the mod Principia the real Earth is flattened, as it really is, and that turns a low orbit by several degrees a day. Since build hud-34 Fly home plans its wait, its braking and its fall with that shape. Build hud-33 and older don't know it: on 2027-01-02 a V3 braked on the autopilot there, found that it would miss Starbase by 668 km and went back up. Flown again in our simulator from the place of a second such flight, the new build is caught by the tower. In plain KSP every planet is a ball and nothing changes. Flown once: caught on 2027-01-02. **[owner asked for it]**
- Every burn that takes Starship home from a wait is worked out again within 95 s before it. In an orbit that only grazes the air, Fly home climbs back up instead of waiting for a fall that never comes. Since build hud-34, in every game, not yet flown. **[ours]**
- Falling tail first with engines lit, the ship's drag area is about 70 + 170 sin²b m² and its side force area about 330 sin 2b + 80 sin b m², where b is the lean from tail first. Measured on one flight on Kerbin.
- Past 55 km, KSP stops simulating the booster, so the same guidance finishes its flight as a calculation.
- While the game changes its speed, by physics time warp, its steps grow or shrink and its clock runs one step ahead of the ship. Up to build hud-34 the navigation check took that for a false place, refused up to 30 readings at each change, and during one fall from orbit aimed at the ground beside the towers for 2 seconds. Since build hud-35 it allows for the step. Checked outside the game, not yet flown. **[ours]**
- After separation the upper stage never coasts before it is clear, and the booster doesn't turn or light its engines behind it with less than 60 m of room, unless 15 s have passed. Starship burns straight ahead until it has gained 45 m/s. This came from a flight on 2026-12-31 where Super Heavy knocked a heavy Starship. Since build hud-14. Flown once on Kerbin with hud-15, with 61 m of room. **[ours]**
- Launch window: with a ship in orbit as target, the display counts down to the best moment and the autopilot can lift off by itself then. The climb asks the docking plugin (`StarshipRefuel.LaunchWindow.Plane()`) for the target's plane at every step, because our axes turn with the planet near the ground. Without a target it climbs due east. In simulation it ends within 0.25 degrees of the plane. Since build hud-15, flown once on Kerbin. **[ours]**
- Broken engines: Super Heavy plans its burns with the push its nozzles really have left, never with the full figure. A dead one is found by counting the nozzles whose `thrustTransformMultipliers` is above 0, because their sum stays 1. Since build hud-17, tested in the simulator, not yet flown in KSP. **[ours]**
- A guard (`Guard.cs`) refuses readings and orders that can't be true. Without good readings it holds the last good order for 0.5 s and then cuts the engines, except in the last 100 m, where it keeps holding. In the plugin since build hud-13. Tested in the simulator, not yet flown in KSP. **[ours]**
- The guidance, tests and simulator follow [our flight code standard](flight-standard/README.md), taken from NASA's published rules and what SpaceX people have said in public. It is not a certification. **[ours]**
- SpaceX hasn't published its guidance. Ours follows the real order of events with our own steering rules.

### Starbase and Johnson Space Center: `starbase-jsc`

- Starbase is a second launch site, with a 146 m tower, arms, mount, tank farm and Mega Bay. KSP's space center acts as Johnson Space Center. **[owner]**
- A second pad with its own tower and arms stands 357 m west and 63 m north, for when a booster is still on the first tower. **[owner]** It is for catching only, not launching. **[ours]**
- On Kerbin the plugin finds a flat coast by itself. On the real Earth, Starbase is at 25.9966 N, 97.1542 W.
- Not done: moving the space center to Houston on the real Earth.

### Tanker, depot and docking: `starship-refuel`, `orbital-refueling`

- The method comes from our study: dock back to back, push the pair gently at 0.0001 g so the fuel settles, and move it by tank pressure. **[ours]**
- Settling takes about 16 minutes, pumping runs at up to 425 kg/s, and 1.1 % is lost.
- Fast time warp works while the fuel settles and flows, up to 100x. **[owner]** KSP switches thrusters off in fast warp, so the plugin counts the settling push and burns their fuel for it, but leaves the orbit exactly as it is. **[owner]** The push left out would be up to 2.3 m/s for 200 t. Since refuel-18, not yet flown in KSP.
- Automatic docking works by real burns only **[owner]**, from another orbit down to contact at about 0.08 m/s. Time warp is held while it burns, because fast warp carries a ship along without thrust. It plans again if it ends up far off, and stops if it uses clearly more fuel than planned. It stops 500 m short of the other ship on the side it comes from, further out for a big station, so its path never leads through it. Builds up to refuel-13 could pass within 60 m in simulation. Corrected in refuel-14, not flown yet. **[ours]**
- In a game with the mod Principia, docking and the launch windows plan with the real, flattened Earth. **[owner asked for it]** Simulated: 500 of 500 meetings worked, none dipped into the air; after a launch window about 130 to 200 m/s instead of 420 to 500. In plain KSP nothing changes. Not run in KSP yet.
- When docking ends, the main engines are put back as they were before it, at zero throttle. Up to refuel-19 they stayed off, so the throttle did nothing afterwards (Tanker on Kerbin, 2027-01-01). Since refuel-20, checked outside the game, not flown in KSP. **[ours]**
- Automatic parking, for ships that work beside another one without docking: it stops 150 m ahead or behind on the other ship's own orbit and turns its doors to it. **[ours]** 300 of 300 worked in simulation. Not flown in KSP.
- After undocking at our ports, the ship you fly backs away by itself on its thrusters, until neither ship can reach the other by turning, and then takes an orbit that keeps them apart. Any flight key takes over. Why: in a real-Earth flight on 2026-12-31 the two ships were about a metre apart after undocking and touched when one began to turn for home. Since refuel-17, 300 of 300 got clear in simulation. Not flown in KSP. **[ours]**
- On the pad, a refueling port shows when to launch to meet a ship in orbit. During the climb the ship falls about 27.5 degrees behind on Kerbin (measured on three flights) and 17.9 degrees on the real Earth (simulated only; 19 before build hud-27's lower climb).

### Moon lander: `starship-moon`

- Six Raptors, 18 small landing engines high on the hull, four seats, a lift, and no heat shield.
- Filled up in Kerbin orbit, it lands on the Mun and gets back to Kerbin orbit with about 35 t left. Without refueling it only gets back to Mun orbit.
- On the real Earth it can't bring its crew home. That needs a second ship: the refuelable crewed Starship below. NASA's plan uses Orion.
- Its nose cap swings right back (175 degrees), so it can dock against a flat hull.
- It can land by itself on worlds without air. **[owner]** From a low orbit it looks for flat ground under its path, flies the whole landing ahead in its own calculation, and offers it only if that lands with 10 % of the fuel to spare. Then it lowers the orbit, brakes along Apollo's published braking curve, comes down upright on the Raptors, and hands over to the landing engines at about 100 m. **[ours]**
- It measures its engines' real push from the speed gained, as Apollo's lander did, and corrects the throttle. Too weak landing engines hand back to the Raptors. Simulated only. **[owner]**
- The landing spot can be moved on the way down, with keys or a mouse click, until the last 100 m, as Apollo's crews did. **[owner]** The ship flies the rest of the landing ahead to the new spot first, shows the extra fuel, and refuses a spot that is too steep, out of reach or too dear. If nobody moves it, the landing is the same as before. Simulated only. **[ours]**
- An abort button (and KSP's abort key) stops the landing at any moment and flies back to a low orbit, if the fuel is enough. Apollo's lander had the same. Simulated only. **[ours]**
- Once landed, "Back to orbit" flies it up again by itself. **[owner]** It shows the fuel it takes and what is left. With a ship in orbit as the target it goes into that ship's orbit plane and can wait until the landing place passes under it; otherwise it goes against the Moon's turning, as the trip autopilot arrives. Simulated only. **[ours]**
- Real burns only. Any flight key gives the ship back. **[owner]** Limits, all **[ours]**: slope up to 6 degrees, touchdown at 1 m/s, landing engines able to push 1.5 times the ship's weight, a target within 600 m of the path (more on bigger worlds).
- In our simulator with wrong push, late engines, weak controls, wrong ground height, false height readings and, in one flight of three, hidden engine losses, 2,995 of the last 3,000 random flights landed (1,000 each on the Mun, Minmus and the real Moon). The other 5 touched down just under 3 m/s after losing engines in the last seconds. It doesn't believe a height that suddenly jumps, a check taken from Apollo 11's own landing program. Not flown in KSP.

### Moon trip autopilot: `starship-trip`

- Flies any Starship from a low orbit to a low orbit of the Moon and back to one round home: the burn to leave, corrections on the way, and the braking. **[owner]** It starts where the docking and refueling end, and ends where the automatic landing starts.
- Real burns only, and any flight key gives the ship back. **[owner]** Waits are skipped with fast time warp, which can be switched off.
- It passes ahead of the Moon, so its orbit there runs against the Moon's turning. On the way home it arrives in a 101 km (Kerbin) or 203 km (real Earth) orbit that reaches over Starbase, on engines only. **[ours]** That is how the Moon lander comes back. A Starship with tiles and flaps brakes in the air instead, see "Moon return by dips" below. A switch on the panel turns that off.
- It weighs waiting against fuel: 25 minutes may cost 1 m/s, as for docking. **[ours]**
- In space it burns the vacuum Raptors only. **[owner]** All engines burn in the air or when a vacuum engine is out. A burn starts when half its speed will be gained at the node, and the nose turns along with the path, after published studies. **[ours]** In the simulator a trip to the real Moon arrives with 22.9 ± 1.9 t more fuel. Not flown.
- The first Moon flight is a flyby. **[owner]** A switch on the panel makes the trip one: past the Mun at 100 km, or the real Moon at 2,000 km, and home by the moon's own pull, with no burn there. **[ours]** At the Mun it comes back even without corrections. At Minmus and the real Moon it comes back too, but could then hit the planet. In the simulator 2,250 of 2,250 flybys came home. Flown in KSP once, at the Mun on 2027-01-01: 253.9 t of fuel left, 254.0 ± 0.9 predicted. Fly home then refused the ship as too heavy, which the trip doesn't check yet.
- In the simulator 3,000 of 3,000 random trips went there and back (Mun, Minmus, real Moon). Compiled against KSP 1.12.4. A trip that stops at a moon hasn't flown in KSP.

- In a game with the mod Principia it works with every world pulling at once. **[owner]** Plain KSP stays enough and flies exactly as before. **[ours]** In the simulator 120 of 120 trips that stopped at a moon came home in that gravity, and 40 of 40 flybys of the Mun and the real Moon. Flybys of Minmus: 17 of 20. Flown in KSP so far: only parked ships, which its sums fit within 13 km after 22 hours.

### Crewed Starship for Moon trips: `starship-crew`

- The crewed Starship with the refueling socket and a crew docking port. **[owner]** The port slides 1 m out when a ship with a matching port is within 150 m and pulls in again, out of the way of refueling. **[owner]** It sits on the cabin's bare steel, 34.6 m up and 54 degrees round from the refueling side, so a tanker and the lander can be docked at the same time, 1.5 m apart at the nearest place. The port's place and shape are our choice. **[ours]** SpaceX is to put a docking assembly on a Version 3's nose cone for Artemis III.
- The lander docks to it nose first, and crews cross without a spacewalk. Automatic docking does it from either ship and opens the lander's nose cap. In our simulator 300 of 300 worked. Not flown in KSP.
- Fuel only goes through refueling ports. A ship on a crew port keeps its own fuel, and with three ships docked the settling push still goes through their common centre of mass. **[ours]**
- Coming back from the real Moon it must brake into low orbit on its engines before Fly home. Our heat sums give about 7,350 K for a straight return, and the steel takes 3,000 K. **[ours]**
- Elon Musk's "6 to 8" refueling flights for a landing is the target. **[owner]** Our sums reach it with V4 tankers: 6 to land and climb back to low Moon orbit, against 12 with V3. That counts on SpaceX's planned 200 t a flight. Bringing the crew home in this ship takes 7 more (14 with V3). Topping up in a higher orbit saves none. `starship-crew/src/tankers.js` does the sums.

### Starship's cabin and VR: `starship-vr`

- The inside of the crewed Starship: crew deck with 12 seats, 12 beds, galley and washroom, flight deck above with 4 seats, 3 touchscreens and 11 windows. Based on Crew Dragon where nothing real is published. **[owner]** The decks, numbers and screens are our design. **[ours]**
- It replaces the stock view inside the crewed Starships while you play. Only the camera walks around; the crew, the ship and the orbit are not touched. **[ours]**
- With the KerbalVR mod you press the screens with a fingertip and walk with the sticks. Without it everything works with mouse and keyboard. Not tried in KSP or a headset yet.

### Moon return by dips: `moon-return`

- Instead of braking into low orbit on the engines alone, the ship brakes a third of the way and the air does the rest, in many small dips. **[owner]** chose it from our list of tests; the design is ours. **[ours]** SpaceX has published no such plan.
- Real Earth, 300 t ship: the engines brake 1,126 m/s, about 81 t of fuel instead of about 175 t. The air does the rest, in about 20 dips over 2.5 days, with the tiles at about 1,190 °C. Our tanker sums then need 4 V4 tankers for the trip home instead of 7.
- The heat limit is 20 W/cm². An earlier choice, 30, would have saved a day, but in KSP's own heat sums it burns up the backup layer of the rear flaps. At 20 no part burns any: 2,100 of 3,000 K at the hottest. A part that gets hotter than 80 % of its limit makes the next dips shallower. **[ours]**
- At Kerbin it is about 4 dips in 5 hours, and takes about 45 t less fuel than the engines alone, for a 320 t ship.
- The guidance is `starship-mod/src/autopilot/Dips.cs`. The Moon trip autopilot flies it (`starship-trip/src/Down.cs`), ends in a low orbit and then offers Fly home, or says how much too heavy the ship is for it. Flown in KSP once, at Kerbin after a Mun flyby. At the real Earth simulated only.

### Fuel gauge and autosaves: `starship-gauge`

- A card in flight answers "Can I make it?" for docking, landing and coming home, in tonnes, before the pilot commits. **[owner]**
- The fuel to come home is the autopilot's own figure, and the way to another ship comes from the docking plugin's own search, so they agree. Built with the autopilot's build hud-18, which counts the vacuum engines' waste near the ground: landing 230 t (50 t of cargo) in the arms on Kerbin is green from about 108 t, and ran dry in our simulator below 95 t.
- A plain yes needs a fifth more than the trip takes, as Fly home does. For docking it needs one and a half times the plan and 60 m/s more, where the docking autopilot would stop itself. **[ours]**
- It saves the game before docking, before coming home, before entry and before landing. **[owner]** It keeps the last 3 of each for each ship, under names starting "Auto before", and never writes over or deletes any other save. **[ours]** No dots in a save's name: KSP's load window cuts a name at the last one and then finds no file.

### Failure practice: `starship-failures`

- In flight, the player can switch off engines or jam a flap, by choice or at a random moment, to see whether the autopilot copes. It is off until switched on, off again every flight, and everything can be mended. **[owner]**
- It can also keep 0 to 8 of Super Heavy's 13 landing engines from lighting for the landing burn, as on real flights. **[owner]** Which ones is left to chance, and they work until then. **[ours]** Not flown in KSP.
- Nothing is destroyed: a dead engine gets no fuel, and a stuck flap stops steering. What is broken is kept in the save it was broken in. **[ours]**
- Starship's autopilot sees a dead engine, because it reads the thrust of each one. Super Heavy's 33 are one part, so it only notices from build hud-17, which counts the working ones. **[ours]**
- In our simulator, with build hud-33, the autopilot brings Starship home in 82 of 88 flights with an engine out or a jammed flap, and Super Heavy in 21 of 22. It loses Super Heavy when three of the ring of ten die at the landing burn. A rear flap stuck folded is the worst for Starship. Results are in the folder's README. Not flown in KSP.
- A switch in Super Heavy's menu, off by default, makes its landing burn start higher, planned on 9 of the 13 engines. **[owner]** In our simulator with wind, on the real Earth, it is then caught in 172 of 200 landings with 5 engines dead, where the normal burn is never caught. It costs fuel kept for the way home, about 23 t there and 26 t on Kerbin. **[ours]** Not flown in KSP.

### Mission bot: `starship-missions`

- A bot runs the flight computer from the launch plan: launch, dock, refuel, fly home, then the next ship. **[owner]**
- Every ship is really flown by KSP, one after another. None is calculated. **[owner]**
- It looks like a time lapse, refueling included. **[owner]** Burns and flying through air run at 2x by default (up to 4x), refueling at up to 100x, and lift-off, docking and landing at normal speed. **[ours]**
- Starbase and Johnson take turns. **[ours]** The owner asked for both at the same time, but KSP deletes a ship in the air that is too far from the one being flown. A ship in orbit is safe, so the next one climbs while the first waits there.
- Touching a flight key pauses it. It also pauses when a ship is lost, a pad is blocked or a step fails three times. **[ours]**
- Used boosters and tankers are cleared from the pads by themselves, or after a short wait. **[owner]** The bot does both: 15 seconds to look, then KSP's Recover before the next ship needs the place. Only ships its mission launched, never one with a crew. **[ours]**
- Never undock until time warp has fully ended: KSP's warp index reads 0 while the ships are still on rails. In the first run in KSP (missions-2) the bot undocked too early and KSP deleted the Moon lander it had filled. Fixed in missions-3. **[ours]**
- It can also launch the ship to be filled: a refuelable Starship or, from autopilot build hud-29 on, the Moon lander or the depot, which then stay in orbit. A lander that a crewed ship will meet launches empty. **[ours]**

### Sounds and voice: `starship-sounds`

- The autopilots make sounds, and a voice reads out important information. Each has its own off button on the flight display. The voice is Emma, a British woman's voice. **[owner]**
- Which moments get a sound or a line, and the words, are our choice: 7 tones and 50 lines, four of them for the fuel dump and the ways back to the tower in the build after hud-31. Warnings go first. **[ours]**
- It only listens: it never steers, burns or warps. Its first flight, 2 January 2027, was silent: it read the copies of the autopilot's classes in the fuel gauge, and stopped. Fixed since: later that day it spoke in the game, from launch to the booster turning back. Its two buttons are on the flight display.

### Moon trip planner: `mission-planner`

- A web page that lists every launch, tanker flight and burn in order with the fuel left after each, for KSP's Mun first and the real Moon second. It is the owner's idea; where it lives and how it looks is ours. **[ours]**
- Defaults: 5 % extra on every burn, and the lander keeps 15 t (Kerbin) or 26 t (real Earth). **[ours]**
- With those, no cargo and all tankers going straight to the lander: 2 tankers for the Mun and back to Kerbin orbit, with about 22 t left; 12 for the real Moon and back up to Moon orbit; 25 in KSP with Real Solar System, or 27 in the real sky, when the crewed Starship brings the crew home to Earth. With V4 tankers: 1, 6, and 13 or 14. With V4's Moon lander as well: 1, 7, and 14 or 15, and it can carry 100 t of cargo. The page has a switch for the two, because KSP's Earth is perfectly round and its Moon's pull ends at a fixed distance. On the real Earth a V4 tanker counts as 192 t handed over, from SpaceX's planned 200 t; the planner's own sums give 173 t.
- It uses the same trip sums as `starship-moon/src/mission.py` and the same launch window as the game. `node check.js` compares them. Nothing in it has been flown with the lander.

### Space economy simulator: `space-economy`

- A web page that plays years of asteroid mining: ships that eat asteroids and melt them, iron first, and a yard that builds a station from it, compared with launching everything from Earth. The idea, iron first, and trying different melting methods are the owner's. **[owner]** The sums, ranges and looks are ours. **[ours]**
- On paper, small wheel station, V4, middle of 200 runs with the range that holds 90 % of them. Around the Moon: 438 launches all from Earth (385 to 494), 185 with iron first (143 to 253), 141 with fuel first (92 to 203) but about 10 years instead of 4.3. In low Earth orbit it takes 119 launches from Earth, and metal asteroids don't get it done in 40 years; six ships working the easiest dark asteroids do it in 58 launches and about 8.5 years, in 94 % of runs. Around Mars, launching from Earth wins in the setups tried.
- Launches are spread over pads at Starbase, Kennedy, Cape Canaveral and Louisiana, which was the owner's question. **[owner]** Five pads at one launch each 14 days, within the approved limits, give 103 a year. **[ours]** More pads cut the Mars station from 7.4 to about 5.0 years; after that the Mars window, the trip and the yard's building speed decide.
- SpaceX's Moon city is in it too. **[owner]** SpaceX has given no size or launch count, so ours are 1,000 people and 50 t of city each. **[ours]** At 100 launches a year it takes about 16 years (10 to 27) when the Moon makes 90 % of it, and over 60 with everything from Earth. Musk's "less than 10 years" needs about 200 launches a year or more.
- The city can have a launch track (mass driver). **[owner]** It throws left-over oxygen to a catcher at L2, where landers fill up: 6.6 launches for each V4 landing instead of 13.7. **[ours]** At 100 launches a year the city takes 13 years instead of 16, at 50 it takes 21 instead of 53, and at 500 or more it gains nothing. 294 m long at 1,000 g, so cargo only. Catching is unproven. On paper, not in the game.
- Seven ways to get the iron out. The energy to melt and boil iron, the electric arc and one microwave lab test are published; the rest is estimated. Pulses save no energy, because we found no evidence that they do.
- The method barely changes the launch count. How tightly cargo packs and how much can be made from local iron matter most.
- Nobody has mined an asteroid, so there is no real flight to check it against. Nothing of it is in the game.

### F-104 Starfighter: `f104`

A real-size jet made from the owner's GEO-VR model. It shows how to bring in an existing model.

### Checks against real flights: `starship-sim`

- Compares our numbers with webcast readings of Flights 11 to 16. Flight 16, where both ships were caught, is the one we follow. **[ours]**
- KSP's own drag is about 2 to 3 times too high for the ship's re-entry and 3 to 4 times too low for the falling booster. This is calculated, not measured in the game.

### How often the catch works: `starship-catch`

- Simulated outside the game with autopilot build hud-13, real weather above Starbase and errors in weight, engines, drag and sensors: 890 of 1,000 caught on the real Earth (true rate 87 to 91 %), 997 of 1,000 on Kerbin without wind.
- Most misses run out of fuel waiting beside the tower. A trial set of changes to the guidance catches 983 of the same 1,000. The autopilot has them since build hud-19, with a limit on the wind correction that saves fuel in still air. Build hud-26 catches 985 (95 % range 97.5 to 99.2 %) and lands with about 12 t more fuel, because its landing burn is shorter. Not flown in the game yet.

### Better physics, a study: `physics-study`

- Against the real Artemis II, KSP's gravity misses by 186 km after a 12-hour coast and all worlds pulling at once by 2.1 km (11 coasts). Calculated, not flown.
- In that gravity the Moon trip autopilot as it is made 0 of 40 simulated trips to the real Moon and back, a trial rewrite 40 of 40. The finished rewrite is in `starship-trip`, as a switch.
- NASA's GMAT flew two real coasts from the Principia game again, from their recorded start: 0.2 km off after 46 hours and 9 km after 47.5 days, which is about what the recording's rounding explains. With only the pulls our autopilot knows it is 25 and 587 km off. What is missing is the Earth's lumps. The Moon trip autopilot repairs that by itself: 100 of 100 simulated trips in a sky with the lumps. So GMAT checks and doesn't steer. The coasts were flown in the game, the rest is calculated. **[ours]**
- Plain KSP stays enough: Principia would only be for a separate copy of the game. **[ours]**

### Checked with NASA's programs: `nasa-check`

- The owner asked for NASA's open source code as an outside check on our sums. **[owner]** JEOD flies our orbits and dockings again, GMAT our Moon trips. We also compared our tests with Trick and our autopilot's checks with the Core Flight System. They are only run or read; no NASA code is in the mod. **[ours]**
- Orbits agree to a fraction of a millimetre, whole dockings as far as our simulator's 0.02 s steps allow, and 3,000 of 3,000 new simulated dockings worked. Calculated, not flown.
- KSP pulls a ship towards one point, also in the real-Earth copy. The real Earth's bulge would turn a parked ship's orbit by about 8 degrees a day. The Moon planner counts that for the real Moon, so its launch times there don't fit the game.
- Our guidance was flown next to NASA's published guidance in the same simulated ships (`nasa-check/autopilots`, the owner's ask **[owner]**). Moon landing, 1,000 flights each: ours burns 253 t and lands within 3 m, Apollo's method set up for Starship burns 270 t and stops 12 m short. Climb with the lower path, 300 each: the same fuel within 0.2 t and the same accuracy, about 1 km from a round orbit at 203 km. The lower path itself leaves 7.6 t more than the Shuttle's guidance going straight up at 5.5 g. The comparison also showed a fault in our landing when it came in over ground 8 km or more above the spot, since fixed: 1,050 of 1,050 landed. Simulated, not flown.
- Found in the planner, fixed in pull request 35: on the real Earth it lets a parked ship go about 26 m/s too fast for its height, so the burn for the Moon looks that much too cheap. With all real pulls, 12 trips cost 29 to 56 m/s more than planned, and the way home 18 to 23. The planner's 5 % extra covers that.

### Flight core and GMAT bridge: `flight-core`

- The owner's ask **[owner]**: GMAT in the autopilot and the mission planning, the code to NASA's rules, in Rust, on threads of its own, and a bridge instead of rewriting GMAT. **In the game it only listens to the Moon trip's plans; no autopilot steers by it.**
- The Rust library does two sums, coasting and Lambert's problem. Against the C# ones on 100,000 random orbits: at most 0.3 mm and 0.000000007 m/s apart, on Linux and Windows. It is not faster than C#.
- Every loop has a fixed limit and nothing calls itself (Power of Ten; loops as such are allowed). The build fails if the library could stop the game.
- GMAT runs beside the game as its own program, off the game's thread. A missing, slow, crashed or wrong GMAT costs one answer, never the flight: our own sums check each burn first. 40 of 40 burns agree with ours within 0.000004 m/s, outside the game. First run in KSP on 2027-01-01, one plan for a flyby of the Mun: both within 0.00000001 m/s of the planned 856.01 m/s, and GMAT took 1.5 s. That checks the plan, not how well it was flown.
- GMAT plans orbits and burns, not landings.
- 700 simulated trips planned by the Moon trip autopilot, worked out again by GMAT under KSP's rule of one pull at a time: the lowest point agrees within 0.43 m at worst, and no difference can be told from GMAT's own rounding. A burn off by 0.02 m/s and 0.1 s (our guess) moves it by 0.4 to 41 km, in both alike. In the real sky, uncorrected, the plans pass about 11,500 ± 4,300 km beside their aim at the Moon. Calculated, not flown: `nasa-check/trips`.

### Flight replay: `flight-replay`

- A web page that plays three flights side by side: a real one (Flights 12 to 16), one of ours in KSP, and the same flight in our simulator, from launch to booster catch and from re-entry to touchdown. The replay is the owner's pick; how it looks and works is ours. **[ours]**
- It opens recordings from the game's flight recorder directly. The real side is webcast readings, not SpaceX data. Our saved forecast of Flight 17 can be picked there too, with its likely range shaded.
- `live.py` follows a real flight while it happens, from SpaceX's public tracker file, when SpaceX fills it. Tested with a made-up flight only. Its recordings stay off the public repository. **[ours]**
- "Scaled to the planet" divides speed by low-orbit speed over the ground (7,363 m/s on Earth, 2,041 m/s on Kerbin) and height by 100 km or 70 km. **[ours]**

### Accuracy and precision: `starship-measure`

- Rules 12 and 13 in numbers: the definitions and formulas are in `starship-measure/MEASURES.md`, all comparisons so far in `library/measures.csv`. Precision needs at least three similar flights. **[ours]**
- `library/conditions.csv` is the one table of flights, with the same columns for real, KSP and simulated ones. What wasn't noted is marked unknown. The recorder saves the conditions by itself since 31 December 2026, 22:00; the thirteen flights since then have them.
- A recorder plugin saves every flight and landing, and only watches. When a craft breaks up it keeps the one recording, and stops after about 10 s without anything to read. Before that fix it made a new file at every frame, about 2,100 in 30 s. Checked outside the game. **[ours]**
- Results so far, as typical misses in speed: KSP is 5.2 % off real Flight 16 in the climb partly flown by hand, and 5.4 and 11.2 % off in two climbs on autopilot (refuelable Starship and tanker), and the simulator is 2.2 % off KSP. The re-entry model is 2.5 % off Flight 12, which it had not seen.
- At the tower on the real Earth, flown in KSP: Starship V4 was caught in 2 of 4 tries, 0.50 and 0.19 m off the middle, and V3 in 1 of 2, 0.53 m off. The two V4 losses and the V3 one were with builds before hud-26. Too few flights yet for a precision.
- On the real flights' own paths at full power, our Starship ends up 8 to 17 % too fast.
- Three Kerbin climbs scatter by 2 km/h and 9 m after one minute (one standard deviation). That is our first precision score.
- Drag on the way home from orbit of the real Earth was 1.8 times what the autopilot's table expected (build hud-21) between 70 and 50 km, on both V3 flights, and 1.7 times on the V4 flight. That table was fitted on Kerbin; hud-22 has a corrected one.
- Every landing, catch, crash and big loose piece is kept with its coordinates and its miss (long or short, left or right), to correct the autopilot's aim. **[owner]**
- The flight library (`library/`) keeps every flight with its score and only grows.
- The data suggests 5 % less engine push in the climb. It was fitted on Flights 13 and 14 and holds on 15 and 16. The autopilot will throttle to 95 % on the real-Earth climb. **[owner]** In the autopilot since build hud-10, flown twice.
- Simulated fuel left in orbit is good to about 16 t either way, mostly because the ship's empty mass is an estimate.
- Keep predictions apart from results fitted to the same flight, and always give the number of flights. **[ours]**
- The recorder also saves five things a space agency watches: fuel margin, each engine's push, pointing, load on the crew with the seconds above 3 and 4 g, and drift from the planned path. Chosen by the owner. **[owner]** The autopilot has to hand over its aim, fuel need and plan, which builds up to hud-31 don't do. Checked outside the game, not run in KSP yet.
- Before a flight home from orbit, `starship-measure/src/ranges.py` saves the range of 300 simulated ones. Afterwards it lists what fell outside. A saved prediction is never made again. First one scored: V4's flight home with build hud-22 was inside on 11 of 24 figures. The air braked it about 10 % less than predicted, and the catch predicted in all 300 didn't happen, because the simulator can't touch the tower. Second: an empty V4's flight home with hud-26 was inside on 19 of 24, with every speed and the fuel left inside, and it was caught. The simulator still takes 15 to 20 s too long from 60 to 20 km. **[ours]**

## 5. What has really been tried

As of 2026-12-31. Update a row when the game's log shows it.

| Thing | State |
|---|---|
| Launch, staging, orbit, trip to the Mun | Flown |
| Launch from Starbase on Kerbin | Flown |
| Crewed version | Flown |
| Automatic climb and separation, booster caught live by the arms | Flown on Kerbin, two catches, 0.44 and 0.46 m off centre, the second at 0.6 m/s with 42 t of fuel left |
| Heat shield, belly first from low Kerbin orbit | Flown, nothing lost to heat |
| Starship's flight home from orbit on autopilot | Flown twice on Kerbin from the button. The first (build hud-9) worked down to 5 km and chose the free second tower. Then the landing burn fell 1.4 km short, the fuel ran out 311 m from the tower, and the ship hit the ground at 29.5 m/s. With the corrected burn (hud-15) the second was caught by the second tower. On the real Earth: see below |
| Starship's catch by the arms | Flown on Kerbin, one catch: 0.75 m/s, 2.4 m off centre, 3.7 t of fuel left, no parts lost. Landing on the ground on its engines: flown once, 2.3 m/s, upright, no parts lost |
| Flight recorder | Saved a day of flights on Kerbin, with the place of Starship's catch. It recorded the real-Earth crashes, with the place |
| Real-Earth launch | Flown five times. The first ended slightly low. The next four, a refuelable Starship, a tanker at the launch window and two crewed V4s, reached orbit from Starbase on autopilot |
| Real-Earth docking and refueling | Flown once: the tanker met the other Starship, docked on its own and gave it 112 t |
| Real-Earth flight home of Starship | Flown three times with build hud-21, all lost: a refuelable V3 972 km short of the tower, a tanker about 1,170 km and a crewed V4 794 km short. The air slowed them almost twice as hard as the autopilot expected. It also counted height from the tower, so two of them lit no landing engine over high ground. Corrected in hud-22 and flown once, a crewed V4 on 2026-12-31: it reached the tower, then hovered beside the arms for two minutes, swinging and touching something, most likely the arms. It waits too low for V4's length. The autopilot took a touch for a landing and cut the engines about 150 m up with 36 t of fuel left, and the ship was lost. **Builds before hud-26 have this fault: don't use Fly home with them.** With hud-26 the second tower **caught both ships** flown, on 2026-12-31: a V3 tanker that started home with 40 t of fuel, at 1.4 m/s and 0.8 m off centre with 13.5 t left, and an empty V4 with 277 t, at 1.3 m/s and 0.2 m off with 199 t left. The tanker stopped twice above the arms and used 26.5 t; Fly home had said 19 t. Hud-28 corrects both, in the simulator only so far. With hud-31, on 2027-01-01, one V4 tanker landed beside the towers, because of the fault hud-33 fixes, and the next was **caught** at 0.5 m/s, 0.2 m off centre, with 179 t left |
| Tanker and refueling ports | Flown on Kerbin. 208 t of fuel moved from the tanker to another Starship, with the settling rules switched off. Realistic settling and pumping hasn't been seen through to the end. On the real Earth 112 t were moved. After undocking the two ships touched when one turned for home, and nothing broke. They back away since refuel-17, not flown yet |
| Depot, Moon lander | Load in the game, not used in flight |
| Crewed Starship that refuels, its crew port, docking it with the lander | Checked outside the game only |
| Automatic docking | Flown twice on Kerbin. On the first try, matching the orbit, the transfer burn and the first correction worked. Time warp during the next correction carried the ship past, and it burned its fuel chasing. The corrected version then did it all on its own: launch at the window, meeting from 241 km away, approach and touch. Then it backed off, and the ports caught only after the game was loaded again. That is fixed since. Flown once on the real Earth, where it docked |
| A game with Principia's gravity | One ship came home there: Starship V3 on autopilot, after a wait of 22 hours, **caught** by the second tower at the first try on 2027-01-02, 0.14 m off centre at 0.47 m/s, with 127.5 t left (the build before had missed Starbase from the same save by 668 km). Docking, launch windows and the Moon trip there: simulated only |
| Launch windows | Used once on Kerbin, in that same flight, and once on the real Earth |
| Fast time warp during a transfer, the refueling window | Checked outside the game only |
| Automatic parking beside another ship | Simulated only |
| Autopilot for the trip to the Moon and back | One flyby of the Mun flown in KSP and back in orbit at home. Stopping at a moon and the real Moon: simulated only |
| Automatic time warp, lights, F-104, the Moon lander's automatic landing | Checked outside the game only |
| Autosaves | One flight on Kerbin: saved twice before docking, then before coming home, entry and landing, about 0.02 s each. Loading one back failed on the real Earth, because of a dot in the name. Since the fix, the game renamed all 11 older ones there when it started, and the one from before coming home loaded and was flown home to a catch |
| Fuel gauge | Loaded and ran without errors. Compared with one flight so far, a V3 tanker coming home on the real Earth with build hud-26: the figure behind it was about 19 t, so green from about 23 t, and the flight used 26.5 t. Too hopeful by about 7 t. Two pauses above the tower's arms cost about 9 t of that. Since build hud-31 the figure for the same ship is about 29 t, so green from about 34 t, above what that flight used. Calculated, not checked by a new flight of a light ship |
| Starship V4 | Crewed ones flew twice on the real Earth, and both were lost on the way home, see above. The tanker, cargo ship, Moon lander and depot are checked outside the game only |
| Moon return by dips into the air | Flown once at Kerbin, after the flyby: five dips. Real Earth: simulated only |
| Failure practice, Moon trip plan | Checked outside the game only |
| Mission bot | Run once in KSP on the real Earth with missions-2: two tankers launched, one docked and moved 195 t, then the filled ship was lost at undocking. The fix, missions-3, is checked outside the game only |
| Real-Earth booster catch | Not tried live: on these flights Super Heavy came home by the mod's calculation |
| Real Earth with the mod Principia, all worlds pulling at once, in its own copy of the game | Three launches of a refuelable V3 reached orbit on autopilot, alike to 1.1 km/h after two minutes. Fly home up to hud-32, which reckons with the Earth's pull alone, would have missed Starbase each time and turned back. One ship was then braked by hand and set down on the sea by the autopilot at 1.7 m/s. With the corrected Fly home (hud-34) the same ship was flown again from its save and caught by the second tower on the first try: 0.14 m off centre, 0.47 m/s, 127.5 t of fuel left. No live booster catch. After 66.8 days in low orbit our sums with all worlds were 818 km off, with the Earth's pull alone 7,245 km (one coast) |
| Real heat on the real Earth | Checked outside the game only |
| Real-Earth re-entry | Flown, with the older heat. Nothing was lost to heat on the two V3 ships whose logs we read: 767 and 825 K at the hottest, of 3,000 K |

## 6. Where it is heading

1. Done or being tested: Starship V3 with Super Heavy, then the tanker and depot, then the Moon lander. **[owner]**
2. Starship V4: built beside V3, flown twice in the game. **[owner]**
3. Starship returning to Starbase by itself. **[owner]** The flight home has been flown twice on Kerbin: a crash, then a catch by the tower's arms. On the real Earth four flights home were lost, then build hud-26 was caught both times, a V3 and a V4. So was a V4 tanker with build hud-31, and a V3 with build hud-34 in a game with the mod Principia. Build hud-35, now in the mod, isn't flown yet. **[ours]**
4. VR: started, in a separate copy of the game. **[owner]** It should stay an optional extra. **[ours]**
5. A web page for what KSP can't simulate, starting with heat across the tiles. **[owner]**
6. Later: other SpaceX craft, as updates. **[owner]**

Open question for the owner: which licence the mod gets (needed before listing it on a mod site).

## 7. How we work

- Changes go in as pull requests to `main`. The owner merges them.
- `sh build.sh` remakes everything into `ready-to-install/` and runs the checks. Run it before a pull request that changes parts.
- Flight code meets [flight-standard](flight-standard/README.md): requirements with tests, short functions, no compiler warnings. The owner asked for NASA and SpaceX standards **[owner]**; which rules fit a game mod is our choice **[ours]**. `sh flight-standard/run.sh full` checks it, and GitHub runs it on every pull request.
- Each system has its own folder, `GameData` folder, plugin and log tag, such as `[StarshipV3]`. New systems import the shared scripts and don't change them.
- After a test flight, read `KSP.log` for our tags before asking the player what happened.
- Copy files into a game only while KSP is closed. Ask before changing anything outside our own mod folders, above all saved games.
- This repository is public. Keep out names, emails, computer paths, saves and logs.
