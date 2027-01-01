# The inside of the crewed Starship

Our own design in the manner of Crew Dragon, built by code inside the cabin section of our 9 m ship. Built for KSP with and without a headset. Not tried in KSP or a headset yet.

- `src/cabin.py` the model, `src/displays.py` the three touchscreens, `src/check.py` does everything fit, `src/pictures.py` the pictures (`QUICK=1` for a fast look). Needs bpy 5.1.2 and the kits in `../../station-interior/src` and `../../space-station/src`.
- Crew deck: floor at ship height 33.60 m, 12 seats in three rows, 12 beds, galley, washroom, hatch (azimuth 180), crew docking port (azimuth 126, height 34.6), ladder. Flight deck: floor at 35.95 m, 4 seats, 3 touchscreens on a desk that swings with the seats, 11 windows, two suits.
- Everybody faces the window side with their back to the heat shield. The seats lean back a quarter turn for launch and landing burns, because engines push along the ship; upright for the glide, when air pushes on the belly.
- Windows, hatch and port sit where our ship's hull already has them.

![From the seat](pictures/game_seat.jpg)
![Crew deck](pictures/game_crew.jpg)

The pictures show the baked cabin as the game gets it, with the screens from the test flight. They are not from KSP.

## Real and ours
Real (SpaceX and NASA, lunar lander): white padded walls, wood-toned ceiling panel, strapped padded bed, row of windows, light strips, seen in NASA's pictures of "Cabin 1" of 23 October 2026, as described by https://teslanorth.com/2026/10/23/starship-moon-lander-cabin-nasa/ (the pictures themselves could not be opened from here). Crew Dragon: slim seats, three touchscreens, lever in the middle: https://www.space.com/41494-spacex-crew-dragon-spaceship-inside-look.html
Ours: the two decks, the numbers of seats and beds, the turning seats, the desk, all screen contents. No published layout of a Starship flight deck was found.

## In KSP
Own folder `GameData/StarshipCabin`, plugin `StarshipCabin.dll`, log lines `[StarshipCabin]`. It only touches the part `StarshipV3.shipCabin` (the crewed Starships, V3 and V4), and only while you play: KSP's stock MK3 crew cabin inside it is swapped for ours, its 16 seats are moved to ours, and the crew stays as it is. No other mod's file changes. Take the folder out and the stock cabin is back.

- **From a seat:** the cabin, the real view through the windows, and three screens you click: flight path (orbit, landing, docking), attitude with a belly camera and the autopilot's switch, and the ship (fuel, switches, crew).
- **Walking around:** button on the third screen, top left of the seat view, or right-click the cabin. Both decks, with the ladder between them. Only the camera walks: the crew stays in the seats (and can't be seen while you walk), ship and orbit are not touched. Works standing upright on the ground and in space; engine push holds you to the floor; above 6 m/s2, and in the air, it puts you back in your seat.
- **In a headset** (KerbalVR, with `../station-vr`): press the screens with your right fingertip, walk with the sticks, "Cabin" on the panel over your left hand.
- **Not built:** seats that lean back for the burns (they stay upright), the row of small buttons under the screens, and walking through the crew port into a station.

## Make it
`src/gamebake.py deck1|deck2` bakes the light, `../../station-interior/walk-inside/src/finish.py` takes out the noise (with `OUT` on `out/walk`; `src/finish.py` here does that), `src/gamepack.py` writes the game's files, `src/gamepics.py` shows them. Plugin: compile `plugin/*.cs` with `../station-vr/src/Names.cs` as C# 5 against KSP's own DLLs.
Checks without KSP: `plugin/test/StrollTest.cs` (walking, ladder, floating), `plugin/test/ScreenTest.cs` with `screenpic.py` (runs the real screen code on a made-up flight and paints it), `src/check.py`, `src/gamecheck.py` (walks through the packed rooms).
