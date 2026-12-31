"""Checks that requirements and tests match: every requirement in REQUIREMENTS.md marked "test" has one in Tests.cs, and every test names a requirement that exists."""
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROW = re.compile(r"^\| (FS-\d+) \| (.+?) \| (.+?) \| (.+?) \| (.+?) \|$", re.M)


def main():
    rows = ROW.findall((HERE / "REQUIREMENTS.md").read_text(encoding="utf-8"))
    known = {row[0] for row in rows}
    promised = {row[0] for row in rows if re.search(r"\btest\b", row[3])}
    tested = set(re.findall(r'"(FS-\d+)"', (HERE / "src/Tests.cs").read_text(encoding="utf-8")))
    problems = [f"{x}: marked as tested, but no test names it" for x in sorted(promised - tested)]
    problems += [f"{x}: tested, but not in REQUIREMENTS.md" for x in sorted(tested - known)]
    if len(known) != len(rows):
        problems.append("a requirement number is used twice")
    print("\n".join(problems) or f"requirements: {len(rows)}, of which {len(promised)} have their own test")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
