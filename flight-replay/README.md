# Flight 16 replay

A web page that plays our KSP flights next to SpaceX's real Flight 16: height, speed and the main moments, with a time bar and play button. Open `index.html` in a browser.

- **Two parts:** launch and booster catch, counted from liftoff, and Starship's way home, counted back from touchdown.
- **Six flights so far:** the three real-Earth flights of 31 December 2026 from launch to their crash (the refueled Starship, the tanker and the crewed V4), a Kerbin flight from launch to landing, an earlier Kerbin launch with a booster catch, and the first real-Earth launch, which stops 2 minutes 27 seconds in.
- **Drag, expected and actual:** on the way home of the three real-Earth flights, how hard the air was to slow the ship by the autopilot's own drag table, against how hard it did. `starship-measure/src/drag.py` makes these figures from the game's recording and log, and explains them.
- **New flights:** pick the files the recorder saved in `GameData/StarshipMeasure/PluginData/flights`. They stay in the browser. The recorder is in `starship-measure`.
- **Scaled to the planet:** speed as a share of low-orbit speed over the ground (7,363 m/s on Earth, 2,041 m/s on Kerbin) and height as a share of 100 km and 70 km. This scaling is our own.

## Where the numbers come from

- Flight 16: webcast readings by [Flight Replay](https://github.com/egnaro9/flight-replay) (Erik Hill, [MIT licence](LICENSE-flight-replay.txt)). Not SpaceX data. Dashed lines are readings it marks as unsure or estimated.
- [Wikipedia's timeline](https://en.wikipedia.org/wiki/Starship_flight_16), credited to SpaceX, is a few seconds earlier for the booster: separation at 2:20 and catch at 6:29, where the webcast readings give 2:25 and 6:32. For Starship's catch it gives both 22:31:22 and 22:32:09. The readings end at 22:31:29, which the page uses as touchdown.
- Ours: the game's recordings, from the flight library in `starship-measure`. In them Super Heavy's clock starts late, so `build.py` lines it up with the climb by height.

## Files

- `python build.py [<starship-measure folder>]` writes `flights.js`. It needs the flight library.
- `replay.js` has the sums, `index.html` the page.
- `node check.js` tests both, without the game. `build.sh` runs it when Node is installed.
