#!/bin/sh
# Flies whole missions on a pretend game (needs Mono), a few seconds.   sh check.sh <page.html> only draws the window to a page.
set -e; case "$1" in ''|/*) out=$1;; *) out=$PWD/$1;; esac
cd "$(dirname "$0")"; T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
if [ -n "$out" ]; then mcs -out:"$T/p.exe" Bot.cs Rocket.cs Panel.cs Preview.cs && mono "$T/p.exe" "$out"; exit; fi
mcs -warnaserror -out:"$T/t.exe" Bot.cs Rocket.cs Lapse.cs BotTest.cs && mono "$T/t.exe"
