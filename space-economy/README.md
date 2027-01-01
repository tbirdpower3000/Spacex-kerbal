# Space economy simulator

A web page that plays out years of building in space. Mining ships go to asteroids, melt the iron out and bring it to a yard, and the yard builds a station. Four setups run side by side, so you can see when that beats launching everything from Earth.

Open `index.html` in a browser, with `econ.js` and `moon.js` beside it. It needs no server. Settings stay in your browser.

**State:** on paper only. Nobody has mined an asteroid, and nothing here is in the game yet.

## What you can change

- What to build (small or large wheel station, or your own weight) and where: low Earth orbit, around the Moon, around Mars.
- Where the iron comes from: all from Earth, iron first, fuel first, or both together.
- Ships: Starship V3, V4, or a made-up ship twice V4's size.
- The asteroid: how easy it is to reach, and metal, stony or dark (with water and carbon).
- The way to get the iron out, the number of mining ships, how fast the yard builds, and prices.
- Launch pads at Starbase, Kennedy, Cape Canaveral and Starbase Louisiana, the days between launches from one pad, and whether to keep to the launches a year approved so far. The page shows how much of the time goes to waiting for launches, to building, and to travel.
- Whether the yard builds more mining ships, and keeps building for 40 years.

The **melting test bench** feeds the same rock to seven methods and shows the power and equipment each needs, with sliders for the distance from the Sun and for pulsing microwaves and lasers, and a switch to pull the metal out with magnets first.

## Results

Small wheel station (3,886 t), Starship V4, half of it from local iron. The middle of 200 runs, and the range that holds 90 % of them:

| Where | Setup | Launches | Years |
|---|---|---|---|
| Moon | Everything from Earth | 438 (385 to 494) | 4.3 |
| Moon | Iron first, easy metal asteroid | 185 (143 to 253) | 4.3 |
| Moon | Fuel first | 141 (92 to 203) | 9.9 |
| Moon | Both together | 166 (117 to 230) | 5.4 |
| Low Earth orbit | Everything from Earth | 119 | 2.0 |
| Low Earth orbit | Metal asteroids | most runs not done in 40 years | |
| Low Earth orbit | Six ships, easiest dark asteroids, melt and split | 58 (47 to 74), done in 94 % of runs | 8.5 |
| Mars | Everything from Earth | 518 (461 to 605) | 7.4 |
| Mars | Asteroid iron | most runs not done in 40 years | |

Five pads, one launch every 14 days from each, within the approved limits: 103 launches a year.

**More pads** shorten the Mars station from 7.4 years to about 5.0, and ten pads are enough for that. Then the limit is the next window for Mars (26 months), the 260-day trip and the yard, which builds 5 t a day. With a yard ten times as fast and 17 pads it takes about 3.0 years.

- **Precision:** the ranges above. 200 runs are within 3.5 % of 3,000.
- **Accuracy:** unknown, because there is no real flight to compare with. Against other people's sums: a 1,300 t asteroid brought home takes 7.57 t of fuel here and 7.7 t in the Keck study (1.7 % lower).
- **Error propagation:** around the Moon, how tightly cargo packs causes 40 to 50 % of the spread in launches, and the share made from local iron 30 to 40 %. The melting method barely matters.

## SpaceX's Moon city

In February 2026 Elon Musk said SpaceX is going for [a self-growing city on the Moon, potentially in less than 10 years](https://www.space.com/astronomy/moon/a-city-on-the-moon-why-spacex-shifted-its-focus-away-from-mars). [Metals would come from Moon soil, and chips and other things from Earth](https://finance.yahoo.com/technology/articles/pure-insanity-elon-musk-details-173635969.html). We found no size, launch count or tonnage from SpaceX, so those are ours. The sums are in `moon.js`.

A city of 1,000 people (50,000 t), Starship V4 landing 200 t and flying home on fuel from Earth, 13.7 launches for each landing. Middle of 200 runs:

| Launches a year | The Moon makes 90 % | Everything from Earth |
|---|---|---|
| 100 | 16 years (10 to 27), 1,633 launches | over 60 years |
| 200 | 10 years, about 2,000 launches | 28 years |
| 500 | 5.9 years | 10 years |
| 1,000 | 3.7 years | 4.9 years |

- **Precision:** 200 runs are within 1 % of 3,000. **Accuracy:** unknown, nobody has made metal on the Moon. Launches for a one-way landing agree with the Moon planner to within one. **Error propagation:** how heavy the city is per person causes about 29 % of the spread in years, and how much the machines make 22 %.
- **Machines:** a tonne of them makes 0.13 to 1 t a year. The low end is the growth in [Metzger and others](https://arxiv.org/abs/1612.03238), 12 t to 156 t in about 20 years; the high end is [NASA's 1980 study](https://www.rfreitas.com/Astro/GrowingLunarFactory1981.htm), 100 t making 100 t a year after a year of setting up.
- **Our estimates:** 25 to 100 t of city for each person (the International Space Station has about 60), 0.2 to 1 t of supplies a year each, 50 people on a ship, and the lander's weight.
- **Left out:** power for the machines, crews coming home, taking landed ships apart for their steel, and metal or satellites thrown out to sell.

### The launch track (mass driver)

The table above is without it. Electric magnets throw oxygen, left over from making metal, to a catcher at L2, beyond the Moon's far side. Ships from Earth fill up there: 6.6 launches for each V4 landing instead of 13.7. Their methane still comes from Earth. City of 1,000, the Moon makes 90 %:

| Launches a year | Without the track | With it |
|---|---|---|
| 50 | 53 years (20 to over 60) | 21 years (15 to 36) |
| 100 | 16 years (10 to 27), 1,633 launches | 13 years (10 to 23), 1,340 launches |
| 200 | 10 years | 9.6 years |
| 500 | 5.9 years | 5.9 years |
| 1,000 | 3.7 years | 3.8 years |

With the same uncertain values in both, at 100 launches a year, the track saves time in about 3 of 4 runs and costs time in the others. It pays when parts from Earth are the bottleneck.

- **Length:** speed squared over twice the push. At 2.4 km/s: 294 m at 1,000 g, 2.9 km at 100 g, 9.8 km at 30 g, 98 km at 3 g. So a short track is for cargo only.
- **Electricity:** 941 kWh to throw a tonne. A Starship V4 would burn about 3.6 t of fuel for it.
- **Published:** 2.4 km/s, 1,000 g, 3,130 t and 125 MW for 650,000 t a year ([NASA SP-428, 1977](https://settlement.nss.org/spaceres/III-3.html)); 25.4 kg every 10 s and 8.7 MW ([Miller 2023](https://www.sjsu.edu/ae/docs/project-thesis/Ethan.Miller-Su23.pdf); its 425 t and 84 % efficiency we only read in a machine-made summary); 27 t of track a kilometer, arrival at 200 m/s, a bag as catcher at L2 ([Heppenheimer 1977](https://ntrs.nasa.gov/api/citations/19910073677/downloads/19910073677.pdf)).
- **Our estimates:** the catcher (100 to 500 t, from Earth), 70 to 97 % of throws caught, shells of 0.05 to 0.3 t a tonne, 0.1 to 0.7 t of oxygen left over for each tonne made, 10 to 50 t of solar plant a megawatt, and the speeds to and from L2. **Our choice:** work starts when the city weighs ten times as much as the track, and a year of trying out follows.
- **SpaceX:** Musk wants one to put [500 to 1,000 TW a year of AI satellites into deep space](https://www.space.com/astronomy/moon/elon-musk-wants-to-put-a-satellite-catapult-on-the-moon-its-not-a-new-idea). We found no length, weight, power or date. Filling landers with thrown oxygen is our use of it, not SpaceX's plan.
- **Precision:** 200 runs are within 4 % of 3,000. **Accuracy:** our power formula gives 126 MW for NASA's design (125) and 8.7 for Miller's (8.7); whole tracks and catching are unproven. **Error propagation:** how much the machines make causes about 68 % of the spread in years, and the city's weight per person 19 %.

## Where the figures come from

Each figure in `econ.js` is marked P (published), E (our estimate) or O (our own design).

- **Ships:** the same as the [Moon trip planner](../mission-planner/README.md). "Twice V4" is our invention.
- **Station:** our own design, in 119 flights by size.
- **Speed changes:** to the Moon and its orbit, [Wikipedia's delta-v budget](https://en.wikipedia.org/wiki/Delta-v_budget). To Mars and the belt, [Taylor, McDowell and Elvis 2022](https://planet4589.org/jcm/pubs/sci/papers/2022/Taylor22.pdf): 5.45 km/s to Phobos's orbit, 648 days to the belt.
- **Bringing an asteroid home:** [Keck Institute study, 2012](https://kiss.resources.caltech.edu/uploads/2026/09/final-reports-asteroid-final-report.pdf).
- **Iron in metal asteroids, 85 %:** [Sanchez and others 2021](https://arxiv.org/abs/2109.13950), two asteroids. Stony: meteorites hold 10 to 30 % metal.
- **Melting:** iron takes about 354 kWh a tonne in a perfect furnace, electric arcs in steel mills 583 to 667. Microwaves: 900 kJ for 50 g of imitation Moon soil, about 5,000 kWh a tonne, a small test that should improve with size. Boiling iron, which a laser tuned to one element needs first, about 2,400 (our sum). Everything else about the methods is estimated, equipment weight above all. Microwaves can't be tuned to one element, and we found no evidence that pulses save energy, so here they don't.
- **Launch sites** (read 1 January 2027): [25 launches a year approved at Starbase, Texas](https://www.faa.gov/space/stakeholder_engagement/spacex_starship); [44 at Kennedy's pad 39A](https://en.wikipedia.org/wiki/Kennedy_Space_Center_Launch_Complex_39A); [76 at Cape Canaveral's pad 37](https://en.wikipedia.org/wiki/Cape_Canaveral_Space_Launch_Complex_37). [Ten pads announced in Louisiana](https://keeptrack.space/deep-dive/starbase-louisiana), nothing built or approved; Musk has said over a dozen. 14 days between launches from a pad is our guess: Starship's shortest gap between flights was 38 days in 2026, and [a Falcon 9 pad was used again after 32 hours](https://www.tikr.com/blog/musk-hails-a-32-hour-launch-pad-recycle-as-spacex-sets-its-fastest-same-pad-turnaround).
- **Price of a launch, $90 million:** what one customer's filing gives for a Starship launch. A mining ship's $500 million is a guess.

## What it leaves out

When new pads open (every pad counts from the first day), fuel that boils away, heat lost by an open pool of molten iron (about 270 kW per square meter, our sum), the lime and oxygen that turn iron into clean steel (rolling it is small: about 2 kWh a tonne and a mill of 2 to 9 t, our sum, inside the yard machines already counted), named asteroids and their dates, breakdowns, crews, the price of the station's own equipment, and metal mined on the Moon.

## Check

`node check.js` compares the ships with the Moon planner, flies mining trips in 2,000 small burns, compares with the sums of others, makes sure no iron or fuel appears or gets lost, flies the Moon landings in small burns, and compares 200 runs with 3,000.
