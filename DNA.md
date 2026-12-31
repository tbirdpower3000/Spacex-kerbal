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

### Heat shield: `starship-mod/src/shield.py`, `StarshipTiles.cs`

- The black-tiled belly is the heat shield. **[owner]** The engine end is bare steel. **[ours]**
- KSP heats a part as a whole, so our plugin works out how much of the surface facing the air is tiled.
- Tiles take 3,000 K and let in a tenth of the heat. Bare steel takes 1,800 K.
- A thin backup layer burns above 2,400 K. Its weight comes out of the part's own.
- On paper, returns from low Kerbin orbit, the Mun and low Earth orbit work. A return from the Moon to the real Earth does not.

### Autopilot and flight display: `starship-mod/src/autopilot`

- Starship starts on manual and Super Heavy on autopilot. **[ours]**
- The grid fins stay open for the whole flight, like the real ones. **[owner]**
- The catch arms are damped, so the booster doesn't bounce off. **[owner]** They accept up to 4 m/s, 9 degrees of lean and 2.2 m off centre. **[ours]**
- Fuel kept for the booster's return: about 380 to 435 t on Kerbin and 475 to 530 t on the real Earth.
- The tower catches only after a launch from Starbase. From anywhere else the booster lands on its engines where it took off.
- Past 55 km, KSP stops simulating the booster, so the same guidance finishes its flight as a calculation.
- SpaceX hasn't published its guidance. Ours follows the real order of events with our own steering rules.

### Starbase and Johnson Space Center: `starbase-jsc`

- Starbase is a second launch site, with a 146 m tower, arms, mount, tank farm and Mega Bay. KSP's space center acts as Johnson Space Center. **[owner]**
- On Kerbin the plugin finds a flat coast by itself. On the real Earth, Starbase is at 25.9966 N, 97.1542 W.
- Not done: moving the space center to Houston on the real Earth.

### Tanker, depot and docking: `starship-refuel`, `orbital-refueling`

- The method comes from our study: dock back to back, push the pair gently at 0.0001 g so the fuel settles, and move it by tank pressure. **[ours]**
- Settling takes about 16 minutes, pumping runs at up to 425 kg/s, and 1.1 % is lost.
- Automatic docking works by real burns only **[owner]**, from another orbit down to contact at about 0.08 m/s.

### Moon lander: `starship-moon`

- Six Raptors, 18 small landing engines high on the hull, four seats, a lift, and no heat shield.
- Filled up in Kerbin orbit, it lands on the Mun and gets back to Kerbin orbit with about 35 t left. Without refueling it only gets back to Mun orbit.
- On the real Earth it can't bring its crew home. That needs a second ship, which is also NASA's plan.

### F-104 Starfighter: `f104`

A real-size jet made from the owner's GEO-VR model. It shows how to bring in an existing model.

### Checks against real flights: `starship-sim`

- Compares our numbers with webcast readings of Flights 11 to 16. Flight 16, where both ships were caught, is the one we follow. **[ours]**
- KSP's own drag is about 2 to 3 times too high for the ship's re-entry and 3 to 4 times too low for the falling booster. This is calculated, not measured in the game.

### Accuracy and precision: `starship-measure`

- Accuracy is how close a flight comes to its target or to a real flight. Precision is how alike repeats are, and needs at least three of them.
- A recorder plugin saves every flight and landing, and only watches. **[ours]**
- Results so far, as typical misses in speed: KSP is 5.2 % off real Flight 16 in the climb (one flight, partly by hand), and the simulator is 2.2 % off KSP. The re-entry model is 2.5 % off Flight 12, which it had not seen.
- On the real flights' own paths at full power, our Starship ends up 8 to 17 % too fast.
- Two Kerbin climbs, each started by hand, matched within 0.2 % in speed.
- Every landing, catch, crash and big loose piece is kept with its coordinates and its miss (long or short, left or right), to correct the autopilot's aim. **[owner]**
- The flight library (`library/`) keeps every flight with its score and only grows.
- The data suggests 5 % less engine push in the climb. It was fitted on Flights 13 and 14 and holds on 15 and 16. The autopilot will throttle to 95 % on the real-Earth climb. **[owner]** Works in the simulator. In build hud-10, not flown yet.
- Simulated fuel left in orbit is good to about 16 t either way, mostly because the ship's empty mass is an estimate.
- Keep predictions apart from results fitted to the same flight, and always give the number of flights. **[ours]**

## 5. What has really been tried

As of 2026-12-31. Update a row when the game's log shows it.

| Thing | State |
|---|---|
| Launch, staging, orbit, trip to the Mun | Flown |
| Launch from Starbase on Kerbin | Flown |
| Crewed version | Flown |
| Automatic climb and separation, booster caught live by the arms | Flown on Kerbin, two catches, 0.44 and 0.46 m off centre |
| Heat shield, belly first from low Kerbin orbit | Flown, nothing lost to heat |
| Starship's automatic flight home to Starbase, with flip and landing burn | Flown once with build hud-9: came down short, hovered until the fuel ran out, crashed 330 m from the second tower |
| Flight recorder | Saved one whole flight on Kerbin. Its fix for missed crashes hasn't been flown |
| Real-Earth launch | Flown once, orbit slightly too low |
| Tanker, depot, refueling ports | Load in the game, not used in flight |
| Automatic docking, Moon lander, F-104 | Checked outside the game only |
| Real-Earth Starbase, booster catch and re-entry | Not tried |

## 6. Where it is heading

1. Done or being tested: Starship V3 with Super Heavy, then the tanker and depot, then the Moon lander. **[owner]**
2. Next version: Starship V4. **[owner]**
3. Starship returning to Starbase by itself. **[owner]** Landing beside the tower is built and works in our simulator. The arms come later. **[ours]**
4. VR: started, in a separate copy of the game. **[owner]** It should stay an optional extra. **[ours]**
5. A web page for what KSP can't simulate, starting with heat across the tiles. **[owner]**
6. Later: other SpaceX craft, as updates. **[owner]**

Open questions for the owner: which licence the mod gets (needed before listing it on a mod site), and whether to build a crewed Starship that can refuel, for real Moon trips.

## 7. How we work

- Changes go in as pull requests to `main`. The owner merges them.
- `sh build.sh` remakes everything into `ready-to-install/` and runs the checks. Run it before a pull request that changes parts.
- Each system has its own folder, `GameData` folder, plugin and log tag, such as `[StarshipV3]`. New systems import the shared scripts and don't change them.
- After a test flight, read `KSP.log` for our tags before asking the player what happened.
- Copy files into a game only while KSP is closed. Ask before changing anything outside our own mod folders, above all saved games.
- This repository is public. Keep out names, emails, computer paths, saves and logs.
