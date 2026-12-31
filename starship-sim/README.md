# Starship simulator checks
Compares our Starship's real-Earth stats and KSP's stock drag with webcast telemetry of the V3 flights, outside the game.

- `data/flight11..16.csv`: speed and altitude each second, read off the webcast by Flight Replay (https://github.com/egnaro9/flight-replay, MIT, copyright Erik Hill; licence beside the data). Not SpaceX data. `flight16-events.json` has engine counts and event times.
- `src/kspaero.py`: KSP's drag formula with the numbers from KSP's Physics.cfg and PartDatabase.cfg. Not yet checked in the game.
- `src/check.py`: ascent speed, booster fall and belly flop. `src/inverse.py`: engine push and fuel the real path needs. `src/entry.py`: Flight 16 ship re-entry drag.
- `out/`: the results. The ship and booster masses in them are our estimates.

Run: `python src/check.py "<KSP folder>/Physics.cfg"` (same for the other two). Needs numpy. Uses `../starship-mod/src/stats.py`.

## Test bot (`bot/`)
- `guidance.py` steers along Flight 16's path; `dry_run.py` flies it in a simple simulation (`out/dry_run.txt`). `fly_ascent.py` does the same in KSP through kRPC and logs the flight. The KSP version is not tested yet.
- `earth_craft.py` writes a craft file with real-Earth fuel, because craft files keep their own fuel amounts.
