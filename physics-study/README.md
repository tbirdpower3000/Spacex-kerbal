# KSP's physics, Principia's kind of physics, and a real flight

How much better would the physics get with the mod [Principia](https://github.com/mockingbirdnest/Principia), where every world pulls at once, and what would our autopilots need? All of it is calculated outside the game. Nothing here has been flown in KSP, and nothing in the game uses these files.

"All worlds" below is our own sum of that kind of gravity (`NBody.cs`, `gravity.py`), not Principia's code and not a run of Principia.

## Against the real flight

The reference is Artemis II as it was flown in April 2026: NASA's best estimate after the flight (`EM2_FODNAVBET_revF_PUBLIC.oem`, [NAIF](https://naif.jpl.nasa.gov/pub/naif/ARTEMIS/kernels/spk/aareadme.txt)). Each test starts from the real ship's place and speed, coasts without engines over a stretch without a large burn, and is compared with the real ship. Definitions: [MEASURES.md](../starship-measure/MEASURES.md).

| | KSP (one world at a time) | All worlds |
|---|---|---|
| Accuracy: mean miss after 12 h, 11 coasts | 186 km | 2.1 km |
| Precision: spread of those misses | 145 km | 0.7 km |
| Propagated error, from NASA's own covariance (with the reference's) | 1.4 km | 1.4 km |
| Error against its uncertainty | 4.2 times: a real difference | 1.5 times: within the uncertainty |
| Miss after 44 h, past the Moon | 4,689 km | 20.6 km, ± 5.4 km propagated: a real difference |
| Flyby height told 20 h ahead (real 6,545 km) | 7,143 km | 6,544 km |

- KSP gets its best case: its Moon starts exactly at the real one's place and speed.
- The 11 coasts are stretches of one mission, not 11 missions.
- What is left in "all worlds" is likely vents, small thruster firings and sunlight, which the sum leaves out. That cause is our guess.
- 400 random starts through the flyby scatter by 5.4 km, the formula says 5.6 km.
- `Check.cs` flies the same 44 h in the C# sum: 21 km.

## The Moon trip autopilot in that gravity

40 trips there and back each, the same random troubles as in `starship-trip`'s own test flights (trip-5).

| | KSP's gravity | All worlds, as it is | All worlds, trial rewrite |
|---|---|---|---|
| Real Moon | 40 of 40 | 0 of 40 | 40 of 40 |
| Mun | 40 of 40 | 18 of 40 | 40 of 40 |
| Burnt above the plan, home from the Mun | 0.2 % | 28 % | 0.2 % |

- On the real Moon 31 of the 40 stopped before leaving, because the orbit no longer fitted the plan. That is the safe way to fail.
- `prototype.py` is the trial rewrite: about a dozen small changes to copies of `Sky.cs`, `Route.cs` and `Guide.cs`, plus `NBody.cs`. Steering, burns and checks stay as they are.
- The trial knows exactly the gravity it is flown in. Principia has finer pulls (a lumpy Earth and Moon), and the game must be asked where the Moon and the Sun will be: the finished rewrite in [`starship-trip`](../starship-trip/README.md#with-principia-every-world-pulls-at-once) does both, since Principia no longer has a link for other mods.

## Low orbits round the real Earth

`low_orbit.py`: the flattened Earth, which KSP leaves out and Principia has.

- Fly home: after a 12 h wait at 203 km the ship is 868 km from where KSP's orbit says, and the orbit's crossing of the equator has turned by 4.0 degrees.
- Docking, 200 km to 300 km: the gap is foretold 15 km wrong over 45 minutes. 2 km apart in the same orbit: 1.1 m over 10 minutes.

## Against Principia itself

[gmat/](gmat/README.md): two real coasts from a game with Principia, and the Moon trip's plans, flown again by NASA's GMAT.

## Run it

```sh
pip install numpy scipy jplephem naif-de440
python3 real_numbers.py <the .oem file> > real_numbers.json   # 10 s
python3 low_orbit.py                                          # 10 s
sh build.sh <work folder>                                     # needs Mono and the sources before the rewrite: git checkout 0ad3d86
cd <work folder>
PHYSICS=nbody TABLE=moon.txt CSV=b/Moon-nbody-trial-0.csv mono trip-trial.exe 10 Moon 7 0
python3 stats.py b > trips.json
```

`trip-nbody.exe` is the autopilot as it is, `trip-trial.exe` the trial. `PHYSICS=ksp` is KSP's gravity, `mun.txt` and `Mun` the small Mun. Our runs: seed 7, flights 0 to 39. The program's own line "worked out step by step" and its exit code compare with KSP's gravity, so ignore them under `nbody`.
