"""Measures our flight code against the coding rules in README.md, without compiling it.

python flight-standard/codecheck.py            compare with baseline.json: fails if any file got worse
python flight-standard/codecheck.py --table    print the table
python flight-standard/codecheck.py --accept   save today's figures as the new baseline (only when they went down, or with the owner's yes)

Complexity counts the branches in a function plus one: if, for, foreach, while, case, catch, ?:, &&, || and ??.
"""
import ast
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
BASELINE = pathlib.Path(__file__).with_name("baseline.json")
MAX_LINE = 160  # characters
MAX_FUNCTION = 60  # lines, Power of Ten rule 4
MAX_COMPLEXITY = 15  # NASA SWE-220
SOURCES = ("starship-mod/src/autopilot", "starship-refuel/src", "starship-sim", "starship-measure", "starship-moon/src",
           "starship-missions/src", "starship-sounds/src", "starship-trip/src", "moon-return", "flight-standard", "flight-core/cs",
           "starship-helm/src")
CS_BRANCH = re.compile(r"\b(?:if|for|foreach|while|case|catch)\b|&&|\|\||\?\?|\?(?![.\[>?])")
CS_HEAD = re.compile(r"([A-Za-z_]\w*)\s*(?:<[^<>;{}()]*>)?\s*\([^;{}]*\)\s*(?:where[^{;]*|:\s*(?:base|this)\s*\([^{;]*\)\s*)?$")
CS_NOT_FUNCTION = {"if", "for", "foreach", "while", "switch", "catch", "using", "lock", "fixed", "return", "new"}
CS_TYPE = re.compile(r"\b(?:class|struct|interface|enum|namespace)\s+[\w.]+[^;(){}]*$")


def blank_strings(text):
    """The same text with comments, strings and characters replaced by spaces, so that braces inside them don't count."""
    pattern = re.compile(r'//[^\n]*|/\*.*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])+\'', re.S)
    return pattern.sub(lambda m: re.sub(r"[^\n]", " ", m.group()), text)


def cs_functions(text):
    """Every function in a C# file: name, first line, number of lines, complexity. Lambdas count towards the function they are in."""
    code = blank_strings(text)
    found, scopes, start = [], [], 0
    for i, char in enumerate(code):
        if char == "{":
            head = code[start:i].strip()
            inside = any(kind == "function" for kind, _, _ in scopes)
            match = CS_HEAD.search(head)
            if CS_TYPE.search(head) and not inside:
                kind, name = "type", ""
            elif match and match.group(1) not in CS_NOT_FUNCTION and not inside:
                kind, name = "function", match.group(1)
            else:
                kind, name = "block", ""
            scopes.append((kind, name, i))
        elif char == "}" and scopes:
            kind, name, begin = scopes.pop()
            if kind == "function":
                body = code[begin:i]
                line = code.count("\n", 0, begin) + 1
                found.append((name, line, body.count("\n") + 1, 1 + len(CS_BRANCH.findall(body))))
        if char in "{};":
            start = i + 1
    return found


def py_functions(text):
    branches = (ast.If, ast.For, ast.While, ast.IfExp, ast.ExceptHandler, ast.comprehension)
    found = []
    for node in ast.walk(ast.parse(text)):
        if not isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)):
            continue
        inside = list(ast.walk(node))
        count = 1 + sum(isinstance(x, branches) for x in inside)
        count += sum(len(x.values) - 1 for x in inside if isinstance(x, ast.BoolOp))
        found.append((node.name, node.lineno, node.end_lineno - node.lineno + 1, count))
    return found


def silent_catches(text, python):
    """Errors that are caught and thrown away without a word."""
    if python:
        handlers = [x for x in ast.walk(ast.parse(text)) if isinstance(x, ast.ExceptHandler)]
        return sum(len(x.body) == 1 and isinstance(x.body[0], ast.Pass) for x in handlers)
    return len(re.findall(r"\bcatch\s*(?:\([^)]*\))?\s*\{\s*\}", blank_strings(text)))


def measure(path):
    text = path.read_text(encoding="utf-8")
    python = path.suffix == ".py"
    functions = py_functions(text) if python else cs_functions(text)
    return {
        "long_lines": sum(len(line) > MAX_LINE for line in text.splitlines()),
        "long_functions": sum(f[2] > MAX_FUNCTION for f in functions),
        "complex_functions": sum(f[3] > MAX_COMPLEXITY for f in functions),
        "worst_complexity": max((f[3] for f in functions), default=0),
        "silent_catches": silent_catches(text, python),
    }


def measure_all():
    paths = sorted(p for top in SOURCES for p in (ROOT / top).rglob("*") if p.suffix in (".cs", ".py"))
    return {p.relative_to(ROOT).as_posix(): measure(p) for p in paths if "__pycache__" not in p.parts}


def compare(now, before):
    """What got worse. A file that is not in the baseline has to meet every rule."""
    worse = []
    for name, figures in now.items():
        allowed = before.get(name, {"worst_complexity": MAX_COMPLEXITY})
        for key, value in figures.items():
            limit = max(allowed.get(key, 0), MAX_COMPLEXITY if key == "worst_complexity" else 0)
            if value > limit:
                worse.append(f"{name}: {key} is {value}, at most {limit} allowed")
    return worse


def table(now):
    keys = ("long_lines", "long_functions", "complex_functions", "worst_complexity", "silent_catches")
    lines = ["| File | Lines over 160 | Functions over 60 lines | Functions over complexity 15 | Highest complexity | Silent catches |", "|---|---|---|---|---|---|"]
    return "\n".join(lines + [f"| `{name}` | " + " | ".join(str(f[k]) for k in keys) + " |" for name, f in now.items()])


def main():
    now = measure_all()
    if "--table" in sys.argv:
        print(table(now))
        return 0
    if "--accept" in sys.argv:
        BASELINE.write_text(json.dumps(now, indent=1) + "\n", encoding="utf-8")
        return 0
    worse = compare(now, json.loads(BASELINE.read_text(encoding="utf-8")))
    print("\n".join(worse) or f"code rules: {len(now)} files, none worse than the baseline")
    return 1 if worse else 0


if __name__ == "__main__":
    sys.exit(main())
