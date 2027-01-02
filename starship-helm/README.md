# Who has the controls

Our autopilots are separate plugins: climb, tower catch and Fly home (`starship-mod`), docking (`starship-refuel`), the Moon trip (`starship-trip`) and the Moon landing and liftoff (`starship-moon`). This folder holds the one file they all compile in, so that they know about each other.

What the player gets from it:

- One autopilot flies at a time. Starting one makes the one before it let go first. One that is landing or climbing on its engines doesn't let go to another, only to the player or to an abort.
- The flight display says who flies and what it waits for, such as "Moon trip: waiting to burn, 12 min left". It says Manual only when the player has the controls.
- Long waits run in fast time when "Auto time warp" is on. Stop the warp and that wait is yours to look around in; **Skip to the burn** then takes you on. Both end 45 s before the engines start, which is earlier than the middle of the burn that KSP's maneuver node marks. The ship turns to the burn's direction first. If it can't, time slows down earlier: 95 s on the way home, 150 s on the Moon trip.
- The tab "What it's doing" on the flight display opens a list of every decision with its reason and numbers.

## Files

| File | What it does |
|---|---|
| `src/Helm.cs` | The shared notice, the list of lines, and the rules for waits. Plain C#, no KSP |
| `src/Shape.cs` | How much the home planet is flattened by its spin: 0 in plain KSP, the real Earth's figure with the mod Principia. Needs KSP |
| `src/AutoWarp.cs` | Reads and sets the flight display's "Auto time warp" switch |
| `src/Check.cs`, `src/Other.cs`, `src/check.sh` | The checks, run as two separate programs' worth of code, as in the game. Needs Mono, not KSP |

## For a plugin

Compile `Helm.cs` in, unchanged. What is shared lives in the game's memory under `StarshipHelm.1` and `StarshipHelm.Lines.1` in plain types, so plugins built at different times understand each other. Every field is looked up by name and may be missing.

1. Once, in Awake: `Helm.Clock = () => Time.time;`
2. Before touching a control: `string no = Helm.Take(notice);` Not null: another one can't let go now, and `no` says so.
3. At every physics step while flying: `Helm.Tell(notice);` A notice that isn't renewed is gone after 2 seconds.
4. After letting go: `Helm.Leave(name);`
5. For each decision: `Helm.Say(name, gameTime, "Course check: lowest point 20.0 km, wanted 20.0 km. Close enough, so no correction.");`

To only listen, as the display or the sounds do: `Helm.Who(vessel.id)` is the notice of the one that flies this ship, or null for the player. `Helm.Line(notice, gameTime)` is it in one line. `Helm.Lines()` are the newest 200 lines, oldest first. `notice.next` is the game time the engines start when `notice.burn` is true.

State: checked outside the game. Not flown in the game yet.
