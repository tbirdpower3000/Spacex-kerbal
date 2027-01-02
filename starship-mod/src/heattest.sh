#!/bin/sh
# Tests the real heat's sums outside the game: sh heattest.sh [flight files]. Needs Mono.
set -e; cd "$(dirname "$0")"; T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
${PYTHON:-python3} - "$T" <<'P'
import sys, shield
f = lambda p: ", ".join(f"{x:.6g}" for q in p for x in q)
open(sys.argv[1] + "/few.txt", "w").write(f(shield.points("ship_nose")))
s = shield.surface("ship_nose", .5); s[:, 4] /= s[:, 4].sum(); open(sys.argv[1] + "/all.txt", "w").write(f(s))
P
mcs -warn:4 -warnaserror -optimize+ -out:"$T/t.exe" heattest.cs HeatMath.cs
[ $# -gt 0 ] || set -- heatflights/*.txt
# the sums on their own first, then every flight beside the others
mono "$T/t.exe" "$T/few.txt" "$T/all.txt"
printf '%s\n' "$@" | xargs -P 4 -I{} mono "$T/t.exe" "$T/few.txt" "$T/all.txt" {}
