# Flight core: orbit sums in Rust, and the bridge to GMAT

Two new pieces for the autopilots and the mission planning. **Neither is in the game yet, and no autopilot uses them.** Everything here was checked outside KSP only.

1. **The flight core**, a small library in Rust that a KSP plugin can load. It knows two sums: where a coasting ship goes, and which speed brings it to a place on time (Lambert's problem). They do the same as `Conic.Coast` in `starship-trip/src/Sky.cs` and `Orbits.Lambert` in `starship-refuel/src/Meet.cs`.
2. **The bridge to GMAT**, NASA's program for planning missions. GMAT runs beside the game as a program of its own. The bridge gives it a ship and a goal, and brings back a burn.

Unofficial fan project, not connected to NASA. "To NASA's rules" means we follow the published ones below; nobody at NASA has looked at this. None of NASA's code is in this repository.

## What came out, 2027-01-01

| Compared | Result |
|---|---|
| Coasting, Rust against C#, 100,000 random orbits around Kerbin, the Mun, the Earth and the Moon | at most 0.02 mm apart on Linux, 0.3 mm on Windows, whose own sine and the like differ a little. Rust brings its own |
| Paths, Rust against C#, the same orbits | at most 0.000000002 m/s apart on Linux, 0.000000007 on Windows, and both find the same ones. Both miss 2 of about 75,000 direct paths, where start and end are nearly the same place |
| Burns for a far place, Rust against GMAT, 20 at Kerbin and 20 at the Earth. GMAT started 1 % off | at most 0.000004 m/s apart |
| Four threads at once | the same answers to the last bit |
| Speed for 100,000 paths, on the Linux machine that ran the tests | C# 80 ms, **Rust 111 ms**. On four threads 21 and 31 ms. GitHub's Windows machine: 90 and 150 ms |

The three measures of [MEASURES.md](../starship-measure/MEASURES.md), for the size of the burn, ours minus GMAT's, 20 burns each:

| | Accuracy | Precision | Propagated error |
|---|---|---|---|
| Kerbin | -0.00000008 m/s | 0.0000002 m/s | up to 0.00001 m/s |
| Earth | below 0.000000001 m/s | 0.000000006 m/s | up to 0.000001 m/s |

The propagated error comes from GMAT stopping its search within 1 cm of the goal along each axis. The differences are smaller than that, so they say nothing against either program. Against C# there is no precision to give: both give the same answer every time. This compares programs with each other, not with a flight.

Rust is not faster here: it flies every path once more to check it before giving it out. The gain is in what can't go wrong, not in speed.

## The rules and who checks them

[The Power of Ten](https://www.cs.otago.ac.nz/cosc345/resources/nasa-10-rules.pdf), by Gerard Holzmann of NASA's Jet Propulsion Laboratory, is written for C. It does not forbid loops: every loop needs a fixed limit, so that it always ends.

| Rule | Here | Checked by |
|---|---|---|
| 1. Simple flow, nothing calls itself | met | `check.py`, compiler |
| 2. Every loop has a fixed limit | met: only `for _ in 0..A_NUMBER`. `while` and `loop` are refused | `check.py` |
| 3. No new memory after the start | met in Rust: it can't ask for any. Not in the C# around it | compiler (`no_std`, no `alloc`) |
| 4. Functions of at most 60 lines | met, the longest has 36 | `check.py` |
| 5. Two checks per function | not met as written. Every sum checks its question, and its answer against the orbit's energy or by flying it | tests |
| 6. Data as local as possible | met: nothing is kept between calls | `check.py` |
| 7. Look at every answer a function gives | met | compiler |
| 8. Little preprocessor | no macros of our own | `check.py` |
| 9. Few pointers | only in `door.rs`, where C# hands over the question | `check.py` |
| 10. All warnings on, none left | met | compiler and clippy, on every pull request |

One more: a Rust program that finds something impossible stops everything ("panics"), which here would be KSP. This library can't: **the build fails if the compiler can't show that no such stop is left** (`src/no_panic.rs`).

## Why GMAT runs beside the game and not inside it

GMAT is written in C++ and could also be loaded straight into KSP, as the flight core is. Measured with GMAT R2026a on Linux:

| | Beside the game (chosen) | Loaded into the game |
|---|---|---|
| GMAT crashes | one answer is lost | KSP goes down with it, with the unsaved flight |
| GMAT hangs | it is stopped after a set time | its thread can't be stopped safely |
| Memory | 43 to 55 MB, and only while it works | 84 to 86 MB, all the time the game runs |
| One plan | 0.16 s, half of it starting up | 0.05 s, after 0.14 s once |
| Several at once | as many as there are cores | one: the whole of GMAT shares one engine |
| Work for us | small text files | our own C++ layer, rebuilt for every GMAT version |

So the one thing gained inside is a tenth of a second, which doesn't matter for a burn minutes away. On the owner's Windows PC a plan takes 0.4 s (40 burns, twice, 2027-01-01): the answers agree as well as on Linux, and the asking program never waited more than about half a thousandth of a second. That was our test program, not KSP. GMAT takes about 660 MB of disk and everyone installs it for themselves.

## How a plan travels

1. The game's own thread copies the ship's place and speed and the goal into a question (`Desk.Ask`). That takes under a millisecond.
2. A second thread writes GMAT's script, starts GMAT at low priority to the side, and waits (`Gmat.cs`).
3. The answer must be numbers, a possible burn, and arrive within 100 m when **our own** sums fly it.
4. The game's thread looks now and then (`Desk.Take`). It gets the plan only if the burn is still ahead and the ship is still on the path the question was about.
5. In every other case the autopilot keeps the plan it has. After three bad answers in a row GMAT is left alone.

The fuel isn't in the question yet: this first question is about one instant push.

## Listening only

The owner chose on 2027-01-01 that both first only listen in the game **[owner]**. `Listener.cs` takes each finished plan of the Moon trip's autopilot, works it out again with the Rust sums and GMAT on another thread, and hands back lines for `KSP.log` that start with `[FlightCore]`. Nothing goes back to the autopilot, so it can't change a flight. The Moon trip's plugin calls it since build trip-4. First run in KSP on 2027-01-01, one plan for a flyby of the Mun: both within 0.00000001 m/s of the planned 856.01 m/s, and GMAT took 1.5 s. That checks the plan, not how well it was flown.

## What GMAT is for, and what not

- **Orbits and burns:** yes. KSP pulls a ship towards one world at a time and GMAT knows the real, lumpy ones. So the bridge gives GMAT the game's planet: its "Earth" gets Kerbin's pull and size. A plan for the real sky would miss in the game.
- **Long burns and the pull of the Moon on the way:** GMAT can, our bridge doesn't ask for it yet. That is where it can beat our sums, which today are as good as GMAT on this question.
- **Landings:** no. GMAT plans paths between orbits; it doesn't steer a falling ship on its flaps and engines. Our own simulators stay the test for that.

## Next, in this order

1. Listen only: the Moon trip's autopilot asks the flight core and GMAT, writes the differences into `KSP.log`, and flies on the C# sums as now.
2. If a flight shows no differences, the flight core does those two sums in flight, with the C# ones behind it.
3. GMAT is asked about whole burns with fuel, thrust and the Moon's pull, for the planner and the Moon trip.
4. The rest of the guidance moves to Rust one file at a time. Each must fly all simulated flights as the C# does before it replaces it.

## Use it

```sh
sh flight-core/run.sh                                                 # rules, build, tests, about 10 seconds
GMAT=<GMAT's folder>/bin/GmatConsole sh flight-core/run.sh            # also the real GMAT
```

It needs Rust, LLVM's linker and Mono (`apt install lld mono-mcs mono-runtime`). GMAT R2026a comes from [sourceforge.net/projects/gmat](https://sourceforge.net/projects/gmat/) (Apache 2.0).

| File | |
|---|---|
| `src/coast.rs`, `src/lambert.rs` | the two sums. `vec3.rs`, `fault.rs`: vectors, and the reasons for no answer |
| `src/door.rs` | what C# can call. `no_panic.rs`: the proof that it can't stop the game |
| `cs/FlightCore.cs` | loads the library, asks it a known question first, and uses the C# sums if anything is wrong |
| `cs/Gmat.cs`, `cs/Desk.cs` | the bridge, and the desk that keeps it off the game's thread |
| `cs/RealSky.cs` | the question to GMAT for a game where every world pulls at once (Principia): where a plan ends up if nobody corrects it. Ready and tested outside the game, not connected to an autopilot yet. Checked against [physics-study/gmat](../physics-study/gmat/README.md): 39 plans within 0.07 m, one without an answer, 0.5 to 2.4 s each |
| `cs/Listener.cs` | listening only: compares and writes down, gives nothing back |
| `cs/Tests.cs`, `cs/BridgeTests.cs` | the tests. GitHub also runs them on Windows, with the very file KSP would load |
| `check.py` | the rules |

The Windows library is called `flight_core.native` and not `.dll`, because KSP tries to load every `.dll` in GameData as a plugin and [complains about others](https://forum.kerbalspaceprogram.com/topic/168125-using-a-non-plugin-dll). It needs no other file, not even the usual Windows runtime. Loading a native library from a mod is proven practice: [Principia](https://github.com/mockingbirdnest/Principia) does it with its C++ sums.
