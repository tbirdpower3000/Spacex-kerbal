# Mission bot

Flies a mission of many launches by itself: it launches a tanker, docks, refuels, flies home, then sends the next one until the ship is full. For KSP 1.12 with this mod's autopilot and refueling parts. Unofficial, fan-made, needs no other mods.

**State, 2027-01-01:** run in KSP once, on the real Earth, with build missions-2. It launched a Moon lander and two tankers, docked the first and moved 195 t. Then it undocked before fast time warp had ended, and KSP deleted the lander. Build missions-3 fixes that and is checked outside the game only. Don't use missions-1 or missions-2.

![The window before the start, while it runs, after a landing, while it makes room at the towers, and paused](pictures/window.png)

## What it does

A toolbar button (two rockets) opens the window, in flight and at the space center. Choose the ship to fill, the tanker, the launch pad, and press Start mission.

- **Every ship is really flown by KSP**, one after another. Nothing is calculated, skipped or moved. The bot only presses what you would: the autopilot, the launch window, docking, Send, Undock, Fly home.
- **The ship to fill** is one that is already in orbit, or one that the bot launches first: a refuelable Starship, a Moon lander or a depot, V3 or V4. Landers and depots need autopilot build hud-29 or newer; with an older one they are not in the list. A lander that gets a crewed ship at the end launches empty, because its four seats are for that crew.
- **Then dock** sends one crewed ship up at the end, if you want.
- **Two pads:** Starbase, Johnson, or taking turns. With turns, a second tanker lifts off from the other pad while the first is in orbit, and the first one up docks first.
- **Clearing the pads:** you get 15 seconds to look at a ship that is home. Before the next launch, the bot recovers its own used tankers and boosters from the pad it needs and from Starbase's two towers, with KSP's own Recover. If both towers are taken when a tanker is ready to fly home, the tanker stays in orbit while the bot does that first. It never recovers a ship with a crew or one that the mission didn't launch: if that is in the way, it pauses and says so.
- **Undocking** waits until fast time warp has fully ended. If the other ship disappears anyway, the bot pauses and names the save to load.
- **Take over at any time:** touch a flight key and the bot pauses. Carry on starts it again from where the ship is.
- **It pauses and says why** when a ship is lost, something blocks the pad, there is no launch window, a step fails three times, or after 60 launches. It also pauses when you load a save or change the scene yourself.

The plan is kept in the save.

## Time lapse

| Part | Speed |
|---|---|
| Waiting for the window, coasts | Fast time warp, by the autopilot and the docking plugin |
| Climb above 300 m, braking burn, re-entry down to 5 km | 2x, or 1x to 4x by your choice |
| Refueling | 100x, or less by your choice |
| Lift-off, docking, landing and catch | Normal speed |

The camera changes its view every 14 seconds and turns slowly. The right mouse button or the wheel gives it back to you for half a minute. It can be switched off.

KSP flies burns faster by taking longer steps. We flew the simulated flights again with steps 2, 3 and 4 times as long, on the autopilot build hud-22: climbs, booster returns, flights home and automatic landings all came out as at normal speed. Only landings flown by our pretend human pilot crashed more often (at 2x, five more on the real Earth and one on Kerbin). The simulator has stiff ships. KSP's joints can bend more with longer steps, so 2x is the default until a flight shows that more is safe.

**How long it takes:** an estimate of 25 to 30 minutes for each tanker at 2x. It comes from one real flight on Kerbin that took 47 minutes at normal speed, with waits that the bot doesn't have. Twelve tankers would be 5 to 6 hours. Not measured yet.

## What it can't do

- **Two climbs at the same moment.** KSP flies one place at a time. A ship in the air that is too far from the one you watch is deleted by the game, and the pads are 75 km apart on Kerbin and 1,660 km on the real Earth. Ships in orbit are safe, which is why taking turns works.
- **Bring a lander or a depot home.** They have no heat shield or flaps, so they stay in orbit.
- **Fill a lander from a depot.** Tankers fly straight to the ship you choose.
- **The flight to the Moon.** The bot stops when the ship is full or the crew has docked.

## Files

| File | What it does |
|---|---|
| `src/Bot.cs` | The decisions, without KSP |
| `src/Rocket.cs` | Which of our ships a rocket file holds |
| `src/Lapse.cs` | How fast time may run, and the camera's views |
| `src/Panel.cs` | The window |
| `src/Eyes.cs`, `src/Hands.cs` | Reads the game; presses the buttons |
| `src/Link.cs` | The autopilot's names. If one is missing, the bot says which and doesn't start |
| `src/Mission.cs` | Ties it together and keeps the plan in the save |
| `src/BotTest.cs`, `src/check.sh` | 150 whole missions and 126 take-overs on a pretend game, with faults, slow ends of time warp and full towers. It checks the order of the buttons, not the flying |

Build the plugin with `sh src/make_plugin.sh <KSP folder>/KSP_x64_Data/Managed` (needs Mono). `sh src/check.sh page.html` draws the window to a page.
