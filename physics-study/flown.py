"""Artemis II as it was flown: NASA's best estimate after the flight, every minute or faster, with its uncertainty.
File: EM2_FODNAVBET_revF_PUBLIC.oem from https://naif.jpl.nasa.gov/pub/naif/ARTEMIS/kernels/spk/ (Johnson Space Center navigation team, public)."""
from datetime import datetime
import numpy as np

START = datetime(2026, 4, 2)


def stamp(s):
    return (datetime.fromisoformat(s[:26]) - START).total_seconds()


def read(path):
    """t (s from 2026-04-02 00:00 UTC), states (km, km/s), and the covariances: times and 6x6 in km and km/s, as the OEM standard
    (CCSDS 502) has it. They start very loose (15 km, 3 m/s) where a stretch of tracking begins, and settle to some 200 m and 6 mm/s in half a day."""
    t, y, ct, c, rows, inside = [], [], [], [], [], False
    for line in open(path):
        w = line.split()
        if line.startswith("COVARIANCE_START"):
            inside = True
        elif line.startswith("COVARIANCE_STOP"):
            inside = False
        elif not inside and len(w) == 7 and w[0][:4] == "2026":
            t.append(stamp(w[0])); y.append([float(x) for x in w[1:]])
        elif inside and line.startswith("EPOCH"):
            ct.append(stamp(w[2])); rows = []
        elif inside and w and w[0] not in ("COV_REF_FRAME",):
            rows.append([float(x) for x in w])
            if len(rows) == 6:
                m = np.zeros((6, 6))
                for i, r in enumerate(rows):
                    m[i, :i + 1] = r; m[:i + 1, i] = r
                c.append(m)
    t, i = np.unique(np.array(t), return_index=True)
    return t, np.array(y)[i], np.array(ct), np.array(c)
