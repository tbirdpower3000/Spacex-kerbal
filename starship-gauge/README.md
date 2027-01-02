# Fuel gauge and autosaves

Two small helpers in one plugin, for Starship, the tanker, the depot and the Moon lander in KSP 1.12. Unofficial, fan-made, needs no other mods. It never touches the ship: it only reads, draws and saves.

**State, 2027-01-01:** flown on Kerbin and on the real Earth. It made all four kinds of save, in about 0.02 s each by KSP's log. Loading one back failed: the time in the name had a dot ("06.38"), and KSP's load window cuts a name at the last dot. New names say "06h38", and older saves are renamed when the game starts. On the real Earth that renamed all 11, and one of them loaded and was flown home. The gauge's figures are checked outside the game, and against one flight, see below.

## Can I make it?

A card on the right of the screen, once Super Heavy is gone. Drag it anywhere, or fold it with the dash. It asks up to three things:

| Row | When it shows |
|---|---|
| Dock with ... | A ship with a port that fits circles the same world |
| Land on ... | Over a moon of the home planet |
| Come home | In flight at the home planet, or at or on one of its moons |

- **Green:** enough, with a margin. **Amber:** only just, or you'd make it but not get home after. **Red:** not enough, and how many tonnes short. **Grey:** it can't tell, and says why.
- Docking counts only the fuel above "Keep for own use" on the refueling port, because the docking autopilot leaves that alone too.
- The Moon lander has no heat shield, so its way home ends in orbit round the home planet.

### What the figures rest on

| Figure | From |
|---|---|
| Brake, flip and land at home | The autopilot's `ShipGuide.Reserve`, compiled in unchanged. Fly home wants 1.2 times this, and so does green. The checks hold green against the least fuel that the autopilot's simulated heavy landings on Kerbin needed (build hud-18 or later) |
| The way to another ship | The docking plugin's `Meet.Search`, compiled in unchanged, from the moment the orbit planes are matched. Red below 1.1 times the plan and 10 m/s, green from 1.5 times and 60 m/s |
| Landing on and leaving a moon | Our own sums in `Trip.cs`: flown step by step, with the real push and weight. Within 6 % of `starship-moon/src/mission.py`. Green from 1.2 times |

**Against a real flight in KSP (one so far):** a V3 tanker with 40 t came home to the tower on the real Earth with autopilot build hud-26. The autopilot expected about 19 t, which makes green start at about 23 t. It used 26.5 t, so green was too hopeful. About 9 t of that went into two pauses above the arms. Since build hud-28 the autopilot no longer climbs back up above the arms, and its figure for the same ship is about 24 t. Since hud-31 it stops beside the tower first, which makes it about 29 t. Green then starts at about 34 t, above what that flight used. No light ship has flown home on the real Earth with the new figure yet, so 30 t stays the least to keep there.

The margins are our choice. In 72 simulated meetings with another ship, a green answer always had enough.

### Limits

- It plans simple trips: a low point burn to leave a moon, no waiting for a better day, no fuel for mistakes.
- Not worked out: other planets, flying past a moon, launches, and trips from home orbit to a moon.
- Two ships docked together count as one, so it waits until they undock.
- For docking it uses the fuel to get beside the other ship. The thrusters' last few metres are inside the margin.

## Autosaves

It saves once before each risky step, and says so on the screen:

| Save | When |
|---|---|
| before docking | Automatic docking starts, and again under 300 m from the other ship (by hand too) |
| before coming home | Fly home is pressed |
| before entry | Less than a minute above the air, on the way down |
| before landing | About a minute above the ground, or before the braking on a moon |

- To go back to one: Alt+F9, then pick a name starting "Auto before". You're back in the ship at that moment, with the autopilot off. Press Dock or Fly home again, or fly it by hand.
- A save made after the braking burn can't restart Fly home, because that button only works in orbit. Use "before coming home" for that.
- It keeps the last 3 of each kind for each ship, in each saved game, and clears away older ones. Older saves it had to rename are never cleared away. Fly home pressed again within 5 minutes of game time makes no second save, so trying again from a loaded save doesn't push out older ones. It only deletes files on its own list (`PluginData/autosaves.txt`), and not even those if you saved over them. Your own saves and quicksave are never written to.
- It doesn't save while Super Heavy is flying home nearby, when KSP forbids quicksaves, or when KSP says a crash is near.
- The Autosave button on the card turns it off, and it stays off until you turn it on.

## Files

- `src/Trip.cs`, `Reach.cs`: the sums. `Watch.cs`: when to save and what to clear. `Card.cs`: how it looks. `Gauge.cs`: the KSP side.
- `sh src/check.sh`: checks the sums and the saving rules without KSP. `sh src/check.sh page.html` draws the card.
- `sh src/make_plugin.sh <copy of KSP_x64_Data/Managed>`: builds the plugin. Build it again when the autopilot's or docking's sums change.
- In `KSP.log`, look for `[StarshipGauge]`. To uninstall, delete `GameData/StarshipGauge`.
