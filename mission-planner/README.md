# Moon trip planner

A web page to keep open beside the game. It lists every launch, tanker flight and burn of a Moon trip in order, with the time, the speed change and the fuel left after each. Tick steps off as you fly them. Type in the fuel you really have, or how late you are, and the rest is worked out again.

Open `index.html` in a browser. It needs no server. Settings stay in your browser.

**State:** worked out and checked outside the game. Starship has flown the launches, docking and refueling in KSP, on Kerbin and on the real Earth. The lander has not been launched, refueled or landed yet, and flying home on the real Earth has crashed three times (31 December 2026, autopilot build hud-21). The correction in hud-22 is simulated only.

## What it covers

- KSP's Mun with the mod's Kerbin figures, and the real Moon with the real-Earth figures and real dates.
- Three endings: crew back home, back up in orbit of the moon, or stay on the surface.
- On Kerbin the lander comes back to orbit and the crew goes down in the crewed Starship, which docks with it. On the real Earth the lander can't come back, so the plan adds a second ship that can be refueled and carries the crew. That ship is in [starship-crew](../starship-crew/README.md), built but not flown yet.
- Tankers can be Starship V3 or the planned V4 ([starship-v4](../starship-v4/README.md), whose tanker is not flown yet). For the real Moon and back that is 25 flights with V3 or 13 with V4 in KSP, and 27 or 14 in the real sky; for the landing and back to low Moon orbit 12 or 6 in both.
- The real Earth can be the game's or the real one ("Where you fly it"). KSP with Real Solar System, the page's first choice, has a perfectly round Earth, and its Moon stops pulling at a fixed distance. In the real sky, Earth's bulge turns the orbits, the Moon keeps pulling and fuel boils off. Launch times for one don't fit the other.

## How it works (`plan.js`)

- **Fuel:** rocket equation, with the weights and engines of `starship-mod/src/stats.py` and `starship-moon/src/figures.py`. Landing and climb are flown in small steps, as in `starship-moon/src/mission.py`.
- **Tanker flights:** the same launch window sums as `starship-refuel/src/Launch.cs`. Reaching the other ship is set to at least 125 m/s (Kerbin) or 110 m/s (Earth), about the middle of what our simulator needed. Each tanker keeps the fuel for its own way home, and 1.1 % is lost in the transfer.
- **V4 Moon lander:** our own design, its weights from `starship-v4/src/moon4.py`. Without cargo it needs one tanker more than V3's on the real Moon and one fewer on the Mun. It can land 100 t on the real Moon and climb back up, which V3's can't.
- **V4 tankers:** the same sums with V4's size and engines. On the real Earth a V4 tanker counts for two V3 ones, 192 t handed over, because SpaceX plans 200 t to orbit against 100 t. These sums alone give 173 t (15 flights to the Moon and back), and the autopilot in our simulator delivers 250 t.
- **Burn for the moon:** Lambert's problem solved for thousands of start and travel times. The cheapest wins, with 25 minutes of waiting worth 1 m/s.
- **Real Moon:** its place comes from the main terms in Meeus, *Astronomical Algorithms*, chapter 47. Every ship starts with 26 t less than calculated, the uncertainty of our simulated climbs.
- **Real sky only:** Earth's bulge turns the orbit and changes how fast the ship goes round it (Brouwer's first-order terms). 0.62 t a day boils off, from the refueling study. Braking at the Moon is counted without KSP's fixed edge, which costs about 30 m/s more.
- **Corrected 1 January 2027:** our comparison with NASA's GMAT showed that the parked ship was 26 m/s too fast, its place drifted 2.3 degrees a day, and braking at the real Moon was up to 24 m/s too cheap. The V4 count for the real sky went from 13 to 14.

## What it leaves out

- Landings away from the equator, and the moon's pull while still far from it (KSP leaves that out too).
- Where the Mun is at the start of a game is our best guess (1.7 rad); sources disagree. It moves the time of the burn for the Mun, not the fuel: five starting places gave the same leftover to within 0.3 t.
- With Real Solar System the Moon may be elsewhere on a given date, so go by the angle for that burn.

## Check

`node check.js` compares the trip sums with `mission.py`, the V4 tanker with `starship-v4/src/v4.py` and the V4 lander with `moon4.py`, flies the path to the moon step by step, follows a parked ship round the real Earth and its bulge for a week (speed, plane and place), checks the Moon's place against Meeus's own example, compares 24 launch windows with the game's code (needs Mono) and tests whole plans.
