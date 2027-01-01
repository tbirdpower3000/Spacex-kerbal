# Starship telemetry: real flights, KSP and our simulator

A web page that plays three flights side by side: one of SpaceX's real Starship flights (12 to 16), one of our KSP flights, and the same flight in our simulator. It shows height, speed and the main moments, with a time bar and play button. Open `index.html` in a browser.

- **Two parts:** launch and booster catch, counted from liftoff, and Starship's way home, counted back from touchdown.
- **Six KSP flights so far:** the three real-Earth flights of 31 December 2026 from launch to their crash (the refueled Starship, the tanker and the crewed V4), a Kerbin flight from launch to landing, an earlier Kerbin launch with a booster catch, and the first real-Earth launch, which stops 2 minutes 27 seconds in.
- **Drag, expected and actual:** on the way home of the three real-Earth flights, how hard the air was to slow the ship by the autopilot's own drag table, against how hard it did. `starship-measure/src/drag.py` makes these figures from the game's recording and log, and explains them.
- **New flights:** pick the files the recorder saved in `GameData/StarshipMeasure/PluginData/flights`. They stay in the browser. The recorder is in `starship-measure`.
- **Flight 17, forecast:** in the list of real flights you can also pick our forecast of SpaceX's next flight, with its likely range shaded, launch only. It comes unchanged from `flight-forecast/flight17.json`.
- **Scaled to the planet:** speed as a share of low-orbit speed over the ground (7,363 m/s on Earth, 2,041 m/s on Kerbin) and height as a share of 100 km and 70 km. This scaling is our own.

## Following a real flight live

```sh
python live.py      # then open http://localhost:8016
```

- It asks for the public file behind SpaceX's own tracker page (spacex.com/vehicle-tracker) every 5 seconds, saves each new reading in `real-flights/`, and the page shows the flight as it goes. It needs only Python, and only works while it runs.
- **What it gives:** time, place, height and speed of the ship, as SpaceX sends them. Speed is checked against the distance flown, because the file doesn't say its unit.
- **What can go wrong:** the file is undocumented, and SpaceX decides when it is filled. Other trackers recorded Ship 42's flight (Flight 15) from it, about one reading every 30 seconds. It has two public addresses, and `live.py` tries both. On 1 January 2027 one didn't answer and the one on content.spacex.com was empty, unchanged since 26 July 2026. So live tracking of the next flight depends on SpaceX filling the file again. The file may hold no booster.
- **Tested** with a made-up tracker (`python livecheck.py`), and it reads SpaceX's real file, but that was empty. Not yet used in a real flight.
- The file has no stated licence, so recordings stay on your computer. `.gitignore` leaves them out.
- Afterwards, Flight Replay usually publishes webcast readings (Flight 16's within days). Those are MIT licensed: put the file in `starship-sim/data`, add a line to `build.py`.

## Where the numbers come from

- Flights 12 to 16: webcast readings by [Flight Replay](https://github.com/egnaro9/flight-replay) (Erik Hill, [MIT licence](LICENSE-flight-replay.txt)). Not SpaceX data. Dashed lines are readings it marks as unsure or estimated.
- [Wikipedia's timeline](https://en.wikipedia.org/wiki/Starship_flight_16), credited to SpaceX, is a few seconds earlier for the booster: separation at 2:20 and catch at 6:29, where the webcast readings give 2:25 and 6:32. For Starship's catch it gives both 22:31:22 and 22:32:09. The readings end at 22:31:29, which the page uses as touchdown.
- How Flights 12 to 15 ended: [Wikipedia](https://en.wikipedia.org/wiki/List_of_Starship_launches), read 1 January 2027. Their readings stop after the launch, except Flight 12's.
- The simulator: the program the autopilot is tested in, with the same guidance, no cargo. Calculated, not flown. `starship-measure/src/simflight.py` writes it to `starship-measure/library/simulated`, also with climb speed, weight and flight phase. Its way home is a separate run from a round orbit. Run it again after changing the autopilot.
- KSP: the game's recordings, from the flight library in `starship-measure`. In them Super Heavy's clock starts late, so `build.py` lines it up with the climb by height.

## Files

- `python build.py [<starship-measure folder>]` writes `flights.js`. It needs the flight library.
- `replay.js` has the sums, `index.html` the page.
- `node check.js` tests both, without the game. `build.sh` runs it when Node is installed, and `livecheck.py`.
