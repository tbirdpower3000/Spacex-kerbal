# The Moon trip autopilot against GMAT

The autopilot of [`starship-trip`](../../starship-trip/README.md) plans 700 trips, and NASA's GMAT works out each of them by itself. Then both fly the same trips with a burn that is slightly wrong, to see how errors grow. Calculated on 2027-01-01 with GMAT R2026a. Nothing here was flown in KSP. Unofficial fan project, not connected to NASA.

## What came out

Lowest point at the other end, ours minus GMAT's, 100 trips of each kind, under KSP's rule that one world pulls at a time. The three measures are those of [MEASURES.md](../../starship-measure/MEASURES.md). "GMAT's own" is how far GMAT moves when its step setting is ten times coarser or finer.

| Trip | Accuracy | Precision | Largest | GMAT's own | Propagated error, ours and GMAT's alike |
|---|---|---|---|---|---|
| To the Mun | 0.8 mm | 2.7 mm | 7.6 mm | 4.6 mm | 2.3 km |
| Past the Mun and home | 0.2 mm | 8.8 mm | 38 mm | 15 mm | 4.8 km |
| Home from the Mun | -0.0001 mm | 0.05 mm | 0.1 mm | 0.09 mm | 0.35 km |
| To Minmus | -5 mm | 60 mm | 430 mm | 100 mm | 37 km |
| Home from Minmus | -0.0002 mm | 0.005 mm | 0.01 mm | 0.01 mm | 0.80 km |
| To the Moon | 6 mm | 40 mm | 196 mm | 69 mm | 41 km |
| Home from the Moon | -0.05 mm | 0.7 mm | 4.4 mm | 1.3 mm | 2.7 km |

- No difference can be told from zero once GMAT's own error is counted.
- The propagated error is for a burn 0.02 m/s off along each axis and 0.1 s off in time, one standard deviation each. **Those sizes are our own judgement**, not measured in KSP. 1,000 random flights for each kind in each program; the formula agrees with them within 7 %.
- The burns GMAT finds by itself, starting 1 % off, are within 0.000002 m/s of ours in size.

**In the real sky it is different.** 39 plans to the real Moon, flown by GMAT with all the real pulls and no corrections:

| GMAT counts | Beside the aim, mean and one standard deviation | Would hit the Moon | Extra burn needed |
|---|---|---|---|
| Earth and Moon at once | 2,650 ± 720 km | 39 of 39 | 0.48 ± 0.13 m/s |
| also the Sun | 2,480 ± 1,470 km | 33 of 39 | 0.43 ± 0.33 m/s |
| also the Earth's bulge | 11,520 ± 4,300 km | 14 of 39 | 2.3 ± 0.8 m/s |

So the plans are right for the game and only a first guess for the real sky. The extra burn is out of about 3,121 m/s.

## Limits

- Agreement shows that the sums are right, not that KSP or the steering does what they say.
- Both count the burn as one instant push. No corrections on the way, which the real autopilot makes.
- In each flight, the moment of changing worlds is ours. GMAT's own places of ship and moon at that moment are used from there on.
- The autopilot moves the Moon on a fixed oval. For the real sky it is laid through the Moon's real place at the arrival. One of 40 trips is left out, because its arrival time didn't settle.
- The worlds and ships are copied from `TripSim.cs`. Its real Moon figures are from memory of Real Solar System's.

## Run it

Needs Mono, Python 3 and [GMAT R2026a](https://sourceforge.net/projects/gmat/). About 7 minutes on four processors.

```sh
GMAT=<its folder> sh nasa-check/trips/run.sh <work folder>
```

`Cases.cs` writes the plans with the autopilot's own files, `fly.py` and `sky.py` run GMAT, `stats.py` works out `results.json` and the files behind the page, and `page.html` is the page.
