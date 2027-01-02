# Sounds and a voice for the autopilots

The autopilots make a sound at the moments that matter, and a voice says what is happening: "Separation in ten seconds", "Landing burn", "Two hundred meters", "Starship caught by the tower". Silent in its first flight, fixed since, and heard in the game from launch to the booster turning back. The rest is checked outside the game.

- **Two switches.** Sounds and Voice each have their own button on the flight display, above the dial. Both start on, and the game remembers them.
- **It only listens.** It reads what the autopilots are doing and never steers, burns or warps. If it fails, it goes silent and the flight carries on.
- **Loudness** follows KSP's own settings: the tones follow the interface's volume, the voice the voice volume.

## What you hear

Seven tones: something begins, a count, autopilot on, autopilot off, separation and flip, done, and a warning. The 50 spoken lines are in `src/lines.py`.

| When | Lines about |
|---|---|
| Going up | lift-off, Max Q, ten seconds to separation, separation, the burn into orbit, orbit |
| Super Heavy | boostback burn, landing burn, caught, landed or lost |
| Coming home | one minute and ten seconds before a burn, the braking burn, the atmosphere, belly flop, flip, landing burn, caught or touchdown |
| Near the ground | 5, 2 and 1 km, then 500, 200, 100 and 50 m, to the tower's arms or the ground |
| Warnings | little landing fuel, too heavy to land, Super Heavy can't get home or is lost, a fault the flight computer found |
| Who flies | autopilot on, and "You have control" |
| Other systems | docking, parking and backing away, the burns of the Moon trip, the Moon landing |

Warnings go first and cut off anything else. A line that has waited too long is dropped, so an old height is never read out. A loaded save or another ship starts silently. Which moments count, and the words, are our own choice; "Max Q" is the usual call for the moment the air pushes hardest.

## How it is made

- `src/tones.py` makes the tones from sine waves.
- `src/voice.py` makes the spoken lines with [Kokoro-82M](https://huggingface.co/hexgrad/Kokoro-82M), an open speech model (Apache 2.0), voice "Emma", a British woman's voice, speaking calmly. The model runs on your own computer and isn't part of the mod. The script downloads it (325 MB) and checks its fingerprint. `src/words.json` says how each word sounds, mostly from [Misaki](https://github.com/hexgrad/misaki)'s dictionary (Apache 2.0): a new word in `lines.py` needs its sounds there too.
- `src/Callouts.cs` decides what to say and knows nothing about KSP. `Watch.cs` reads the other plugins, by the names in `Wires.cs`. `Speaker.cs` plays.
- `sh src/check.sh` flies pretend flights past the callouts: the climb, both landings, warnings, docking, the trip to the Mun and its landing. Every line must be said at the right moment and have its file. With `<KSP>/KSP_x64_Data/Managed` behind it, it also looks up every name in the real plugins.

Limits: the countdowns before the burns of the Moon trip and the Moon landing need builds of those that share their next burn (`starship-helm`: trip-6, moon-9 or newer). Waits that were skipped end 45 s before a burn, so there you hear only "Burn in ten seconds". Nothing is said about a ship that breaks up.

## Install and undo

Copy `GameData/StarshipSounds` into the game's `GameData`. Delete that folder to undo it.
