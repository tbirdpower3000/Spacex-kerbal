# Accuracy, precision and error propagation

The owner's rule: every prediction and every comparison carries all three. This page is the one place for the definitions and formulas. `src/measures.py` holds the same formulas as code: import it instead of writing them again.

| Measure | The question it answers | Short form |
|---|---|---|
| **Accuracy** | How far are we from the real or flown value? | `e` |
| **Precision** | How much do repeats of the same flight differ from each other? | `s`, with the number of flights `n` |
| **Propagated error** | How sure can the result be, given how well we know what went in? | `u` |

A result can be precise and wrong (every landing in the same place, far from the target), or accurate on average and scattered. That is why one number is not enough.

## 1. Accuracy

Error is always **ours minus the reference**, with its sign. Plus means too fast, too high or too long.

- One value: `e = x - r`. In percent: `100 e / r`.
- Mean of several flights (also called bias): `e = mean(x) - r`.
- Along a whole climb, second by second from T+10 to T+124 s, with `e_i` the error at each second:
  - steady part: `bias = mean(e_i)`
  - total: `rms = sqrt(mean(e_i^2))`, and in percent `100 rms / mean(r_i)`. This is the "typical miss" in our tables.
  - changing part: `sqrt(rms^2 - bias^2)`
- Landings: the distance from the target to the middle of the landings, `sqrt(mean(past)^2 + mean(right)^2)`. Also give the mean miss.

Always name the reference. A match with KSP is not a match with SpaceX.

## 2. Precision

Sample standard deviation of repeats:

`s = sqrt( sum (x_i - mean(x))^2 / (n - 1) )`

- Landings, in two directions at once: `s = sqrt( sum (distance from the middle)^2 / (n - 1) )`.
- **At least 3 similar flights.** With fewer, write "not enough flights (2 of 3)" and no number.
- Always give `n`. With 3 flights `s` itself is only good to about half its value (`1 / sqrt(2(n-1))`), with 9 to a quarter.
- The mean is better known than one flight: `s / sqrt(n)`. Its 95 % range is `t s / sqrt(n)`, where `t` is 4.3 for 3 flights, 3.2 for 4, 2.8 for 5 and 2.3 for 10 (Student's t).
- The seconds of one flight are not repeats. Never divide by the square root of the number of seconds.
- The simulator gives the same answer every time, so it has no precision of its own. Write "n/a". Runs with inputs drawn at random belong to the propagated error, not here.

**Similar flights** have the same planet, the same gravity (plain KSP, or all worlds pulling at once with the mod Principia), rocket version (V3 or V4), cargo within 5 t, fuel at liftoff within 1 %, the same pilot (autopilot or hand), the same throttle limit, and no failures switched on. The conditions are in `library/conditions.csv`. "On autopilot" means at least 95 % of the time with engines burning, until the ship is in space. A change of autopilot build is allowed if it did not touch that part of the flight; say so.

## 3. Propagated error

Each input `x_i` has an uncertainty `u_i`, one standard deviation. Move one input at a time up and down and run the calculation `f` again:

`share_i = ( f(x_i + u_i) - f(x_i - u_i) ) / 2`

`u = sqrt( sum share_i^2 )`

- This assumes the inputs are independent. If two move together, add `2 r share_i share_j`, where `r` is their correlation.
- Check it by drawing all inputs at random at once, 400 times or more, and taking the standard deviation of the answers. If the two differ by more than 10 %, the problem is not straight enough for the formula: use the random runs and say so.
- List the inputs with their uncertainties and where each comes from. Say which are measured and which are our own judgement.
- Say what is left out. The result is only as complete as its list of inputs.

## 4. Putting them together

The uncertainty of an error has up to three parts:

`u_e = sqrt( u_ours^2 + u_ref^2 + s^2 / n )`

- `u_ours`: the propagated error of our value. `u_ref`: how well the reference is known (webcast readings: about 1.2 % in speed and 1.6 % in height). `s^2 / n`: only when the value is a mean of repeats.
- A single KSP flight has no `s` yet. Then `u_e` is a lower limit: write "at least".

Then compare the error with its uncertainty, `z = |e| / u_e`:

| z | Say |
|---|---|
| up to 2 | within the uncertainty: we can't tell it from zero |
| over 2 | a real difference |

"Within the uncertainty" is not "correct". A very unsure result always passes, so give `u_e` too.

## How to write it

- `5,342 ± 407 km/h` always means one standard deviation. For a 95 % range use 2 `u`, and say "95 % range".
- A prediction's range is 95 %: value ± 2 `u`. Afterwards count how many real values fall inside. About 19 of 20 should; many more means the ranges are too wide.
- Two figures for an uncertainty, and the value to the same place.
- All three in one line: "517 km/h too fast (accuracy), not enough flights (1 of 3) (precision), ± 409 km/h (propagated error): within the uncertainty."

## In code

```python
from measures import accuracy, along, precision, precision2, propagate, error_of

accuracy(x, r)                       # error, percent
along(ours, real)                    # bias, changing, rms, percent
precision([..])                      # s, n, mean_u, or None with fewer than 3
propagate(f, {"thrust": (1, .03)})   # value, u, shares
error_of(e, u_ours, u_ref, s, n)     # u_e, z, verdict, and whether it is only a lower limit
```

`python src/measures.py` works all three out for every comparison we have and writes `library/measures.csv`. `python src/measures.py test` tests the formulas.

The method is the usual one: propagation as in the [Guide to the Expression of Uncertainty in Measurement](https://www.bipm.org/en/web/guest/publications/guides) (JCGM 100, section 5), random runs as in its Supplement 1 (JCGM 101). What we call accuracy is the measured error, which those guides call bias or trueness.
