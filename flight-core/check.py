"""Measures the Rust sums in src/ against the Power of Ten rules, see README.md.   python3 check.py

The compiler and clippy check the rest (warnings, answers nobody looks at, indexing, panics). This file checks what they don't:
loops with a fixed limit, nothing that calls itself, short functions, and `unsafe` only at the door to C#.
Complexity counts the branches in a function plus one, like flight-standard/codecheck.py.
"""
import pathlib
import re
import sys

MAX_LINES, MAX_COMPLEXITY, MAX_WIDTH = 60, 15, 160
DOORS = {"door.rs", "no_panic.rs"}
LOOP = re.compile(r"\b(?:for|while|loop)\b(?!<)")
FIXED = re.compile(r"for \w+ in 0\.\.[A-Z][A-Z_]*\s*$")
BRANCH = re.compile(r"\b(?:if|for|while|loop)\b|&&|\|\||=>|\?(?=[;.)])")
FORBIDDEN = {r"\bstatic mut\b": "memory shared between threads", r"\balloc::|\bBox\b|\bVec<|\bString\b": "asks for memory",
             r"\bmacro_rules!|\bgoto\b": "a macro of our own", r"\.fold\(|\.map_while\(|iter::from_fn|\brepeat": "a hidden loop"}


def plain(text):
    """The same text with comments and strings blanked."""
    return re.sub(r'//[^\n]*|/\*.*?\*/|"(?:\\.|[^"\\])*"', lambda m: re.sub(r"[^\n]", " ", m.group()), text, flags=re.S)


def functions(code):
    """Every function with a body: name, first line, body."""
    for m in re.finditer(r"\bfn (\w+)[^{;]*\{", code):
        depth, i = 1, m.end()
        while depth:
            depth += {"{": 1, "}": -1}.get(code[i], 0)
            i += 1
        yield m.group(1), code.count("\n", 0, m.start()) + 1, code[m.end():i - 1]


def circles(calls):
    """Functions that can reach themselves. Names only, so two functions with one name count as one: that errs on the strict side."""
    found = []
    for name in calls:
        seen, todo = set(), list(calls[name])
        while todo:
            n = todo.pop()
            if n not in seen:
                seen.add(n)
                todo += calls.get(n, ())
        if name in seen:
            found.append(name)
    return found


def check(files):
    """files: name -> text. Returns what is wrong, and the longest and the most complex function."""
    wrong, bodies, longest, hardest = [], {}, 0, 0
    for file, text in files.items():
        code = plain(text)
        wrong += [f"{file}:{i}: longer than {MAX_WIDTH} characters" for i, l in enumerate(text.split("\n"), 1) if len(l) > MAX_WIDTH]
        for pattern, why in FORBIDDEN.items():
            wrong += [f"{file}:{code.count(chr(10), 0, m.start()) + 1}: {why}" for m in re.finditer(pattern, code)]
        if file not in DOORS and re.search(r"\bunsafe\b", code):
            wrong.append(f"{file}: unsafe code outside the door")
        for name, line, body in functions(code):
            bodies[name] = bodies.get(name, "") + body
            lines, hard = body.count("\n") + 1, 1 + len(BRANCH.findall(body))
            longest, hardest = max(longest, lines), max(hardest, hard)
            if lines > MAX_LINES or hard > MAX_COMPLEXITY:
                wrong.append(f"{file}:{line}: {name} has {lines} lines and complexity {hard}")
            for m in LOOP.finditer(body):
                if not FIXED.match(body[m.start():body.index("{", m.start())]):
                    wrong.append(f"{file}:{line}: {name} has a loop without a fixed limit")
    # `.cross(` and `Self::new(` are calls too; operators (`a + b`) call add, sub, mul and neg, which call nothing but `new`
    calls = {n: {c for c in re.findall(r"\b(\w+)\s*\(", b) if c in bodies} for n, b in bodies.items()}
    wrong += [f"{n} can call itself" for n in circles(calls)]
    return wrong, longest, hardest, len(bodies)


def bites():
    """The check itself is checked: each of these has to be refused."""
    bad = {"endless": "fn a() { loop { } }", "while": "fn a() { while x < 1.0 { x += 1.0; } }", "open for": "fn a() { for i in 0..n { } }",
           "self": "fn a() { a() }", "round about": "fn a() { b() }\nfn b() { a() }", "unsafe": "fn a() { unsafe { b() } }",
           "long": "fn a() {" + "\n" * 61 + "}", "memory": "fn a() { Vec<f64>::new() }"}
    good = {"ok": "const N: u32 = 3;\nfn a() { for _ in 0..N { b(); } }\nfn b() {}"}
    missed = [n for n, t in bad.items() if not check({"x.rs": t})[0]] + [n for n, t in good.items() if check({"x.rs": t})[0]]
    assert not missed, f"the check is blind to: {missed}"


if __name__ == "__main__":
    bites()
    src = pathlib.Path(__file__).resolve().parent / "src"
    wrong, longest, hardest, n = check({p.name: p.read_text() for p in sorted(src.glob("*.rs"))})
    print("\n".join(wrong) or f"Rust rules: {n} functions, longest {longest} lines, highest complexity {hardest}, every loop has a fixed limit, nothing calls itself")
    sys.exit(bool(wrong))
