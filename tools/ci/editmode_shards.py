#!/usr/bin/env python3
"""EditMode shards for .github/workflows/unity-ci.yml: which test fixtures run in which parallel job.

tools/ci/editmode-shards.txt lists the slow fixtures by shard; the LAST shard is "every fixture not listed", so a new
fixture always runs somewhere without touching the list. Standard library only.

  count                          number of shards
  filter N                       the -testFilter value of shard N (regexes on the full test name, ';' between, '!' = not)
  check                          before Unity: every fixture in the sources is in exactly one shard (exit 1 if not)
  verify DIR [--category C]      after Unity: DIR holds one result XML per shard; every test ran exactly once and the
                                 total equals the full list Unity discovered minus the tests the category leaves out
  balance XML [XML...] [--shards N]   print a new editmode-shards.txt from the timings of finished runs
"""
import collections, glob, os, re, sys
import xml.etree.ElementTree as ET

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
LIST = os.path.join(ROOT, "tools", "ci", "editmode-shards.txt")
WORKFLOW = os.path.join(ROOT, ".github", "workflows", "unity-ci.yml")
SOURCES = ("Assets/_Game/Sim.Tests", "Assets/_Game/Runtime.Tests")
DEFAULT_CATEGORY = "!Slow;!RequiresGpu"


# ---------------------------------------------------------------- the list

def load(path=LIST):
    """[[fixture, ...], ...]; the last shard is empty here and means "the rest"."""
    shards, cur, rest = [], None, False
    for n, raw in enumerate(open(path, encoding="utf-8"), 1):
        line = raw.split("#")[0].strip()
        if not line:
            continue
        if line.startswith("shard"):
            if rest:
                sys.exit(f"{path}:{n}: 'rest' must be the last shard")
            cur = []
            shards.append(cur)
            rest = line.split()[-1] == "rest"
        elif cur is None or rest:
            sys.exit(f"{path}:{n}: a fixture outside a numbered shard: {line}")
        else:
            cur.append(line.split()[0])
    if not rest or len(shards) < 2:
        sys.exit(f"{path}: needs at least one numbered shard and a last 'shard rest'")
    return shards


def filter_of(shards, i):
    """Shard i (0-based) as Unity's -testFilter value. The dots stay unescaped (a backslash does not survive the runner's
    shells); check() reads the same regexes, so a name that matches by accident is reported."""
    if i < len(shards) - 1:
        return ";".join(f"^{f}." for f in shards[i])
    return ";".join(f"!^{f}." for s in shards[:-1] for f in s)


def matches(flt, full_name):
    """Unity's reading of the filter: any positive regex matches (when there are any), and no '!' regex does."""
    pos = [p for p in flt.split(";") if not p.startswith("!")]
    neg = [p[1:] for p in flt.split(";") if p.startswith("!")]
    return (not pos or any(re.search(p, full_name) for p in pos)) and not any(re.search(p, full_name) for p in neg)


# ---------------------------------------------------------------- the sources

def strip_comments(t):
    """Comments blanked, strings kept as "..." with braces, brackets and semicolons inside blanked."""
    out, i, n = [], 0, len(t)
    while i < n:
        two = t[i:i + 2]
        if two == "//":
            j = t.find("\n", i)
            i = n if j < 0 else j
        elif two == "/*":
            j = t.find("*/", i + 2)
            i = n if j < 0 else j + 2
            out.append(" ")
        elif t[i] == '"' or two in ('@"', '$"') or t[i:i + 3] in ('$@"', '@$"'):
            verbatim = "@" in t[i:i + 3].split('"')[0]
            j = t.index('"', i) + 1
            body = j
            while j < n:
                if verbatim and t[j:j + 2] == '""':
                    j += 2
                elif not verbatim and t[j] == "\\":
                    j += 2
                elif t[j] == '"':
                    break
                else:
                    j += 1
            out.append('"' + re.sub(r"[^\w!. -]", "_", t[body:j]) + '"')
            i = j + 1
        elif t[i] == "'":
            m = re.match(r"'(\\.[^']*|[^'\\])'", t[i:])
            out.append("' '" if m else t[i])
            i += len(m.group(0)) if m else 1
        else:
            out.append(t[i])
            i += 1
    return "".join(out)


def close(t, i, a, b):
    d = 0
    for j in range(i, len(t)):
        if t[j] == a:
            d += 1
        elif t[j] == b:
            d -= 1
            if d == 0:
                return j
    return len(t) - 1


def parse(text, classes):
    """Adds {class full name: {"cats", "base", "abstract", "tests": [(name, cases or None, cats)]}} from one C# file."""
    t = strip_comments(text)
    t = re.sub(r"(?m)^\s*#.*$", "", t)
    ns, stack, pending, stmt = "", [], [], ""
    i = 0
    while i < len(t):
        c = t[i]
        if c == "[" and not stmt.strip():
            j = close(t, i, "[", "]")
            pending.append(t[i + 1:j])
            i = j + 1
            continue
        if c in "{;}" or (c == "=" and t[i:i + 2] == "=>"):
            head = " ".join(stmt.split())
            attrs = " , ".join(pending)
            m = re.match(r"namespace ([\w.]+)$", head)
            k = re.search(r"\bclass (\w+)(?:<[^>]*>)?\s*(?::\s*([\w.]+))?", head)
            if c in "{" and m:
                ns = m.group(1)
                stack.append(None)
            elif c == "{" and k:
                outer = next((s for s in reversed(stack) if s), None)
                name = (outer + "+" + k.group(1)) if outer else (ns + "." if ns else "") + k.group(1)
                e = classes.setdefault(name, {"cats": set(), "base": None, "abstract": False, "tests": []})
                e["cats"] |= set(re.findall(r'\bCategory(?:Attribute)?\s*\(\s*"([^"]*)"', attrs))
                e["base"] = e["base"] or k.group(2)
                e["abstract"] |= bool(re.search(r"\babstract\b", head[:k.start()]))
                stack.append(name)
            elif c == "}":
                if stack:
                    stack.pop()
            else:
                if stack and stack[-1] and re.search(r"\b(Test|UnityTest|TestCase|TestCaseSource)\b", attrs):
                    cases = len(re.findall(r"(?:^|,|\[)\s*TestCase\s*\(", attrs))
                    if "TestCaseSource" in attrs or re.search(r"\[\s*(Values|ValueSource|Range|Random)\b", head):
                        cases = None
                    elif cases == 0:
                        cases = 1
                    n = re.search(r"(\w+)\s*(?:<[^>]*>)?\s*\(", head)
                    name = n.group(1) if n else "?"
                    cats = set(re.findall(r'\bCategory(?:Attribute)?\s*\(\s*"([^"]*)"', attrs))
                    own = re.findall(r'\bTestCase\s*\([^()]*\bCategory\s*=\s*"([^"]*)"', attrs) if cases else []
                    for k1 in own:   # [TestCase(..., Category = "Slow")]: a category on one case only
                        classes[stack[-1]]["tests"].append((name, 1, cats | {k1}))
                    if cases is None or cases > len(own):
                        classes[stack[-1]]["tests"].append((name, None if cases is None else cases - len(own), cats))
                if c == "{":
                    stack.append(None)   # a body: nothing in it is a fixture member
                elif c == "=":
                    e = i   # expression body: skip to the ';' that ends it, over nested brackets
                    d = 0
                    while e < len(t) and not (t[e] == ";" and d == 0):
                        d += (t[e] in "({[") - (t[e] in ")}]")
                        e += 1
                    i = e
            if c == "{" and stack and stack[-1] is None and not m:
                j = close(t, i, "{", "}")   # skip method, property, struct and enum bodies whole
                stack.pop()
                i = j
            pending, stmt = [], ""
            i += 1
            continue
        stmt += c
        i += 1


def fixtures(root=ROOT):
    """{fixture full name: [(test, cases or None, categories incl. the fixture's)]} from the test sources."""
    classes = {}
    for src in SOURCES:
        for d, dirs, files in os.walk(os.path.join(root, src)):
            dirs[:] = [x for x in dirs if not x.endswith("~")]
            for f in sorted(files):
                if f.endswith(".cs"):
                    parse(open(os.path.join(d, f), encoding="utf-8-sig").read(), classes)
    short = collections.defaultdict(list)
    for n in classes:
        short[re.split(r"[.+]", n)[-1]].append(n)
    out = {}
    for n, e in classes.items():
        if e["abstract"]:
            continue
        tests, cats, b, seen = list(e["tests"]), set(e["cats"]), e["base"], set()
        while b and short.get(b.split(".")[-1]) and b not in seen:   # inherited tests
            seen.add(b)
            be = classes[short[b.split(".")[-1]][0]]
            tests += be["tests"]
            cats |= be["cats"]
            b = be["base"]
        if tests:
            out[n] = [(t, c, k | cats) for t, c, k in tests]
    return out


# ---------------------------------------------------------------- the checks

def wanted(category):
    """Predicate on a test's category set for a Unity -testCategory value such as '!Slow;!RequiresGpu'."""
    parts = [p for p in category.split(";") if p]
    pos = {p for p in parts if not p.startswith("!")}
    neg = {p[1:] for p in parts if p.startswith("!")}
    return lambda cats: (not pos or bool(pos & cats)) and not (neg & cats)


def check(shards, fx):
    """Problems with the split, as sentences."""
    bad = []
    listed = collections.Counter(f for s in shards for f in s)
    bad += [f"{f} is listed {n} times" for f, n in listed.items() if n > 1]
    bad += [f"{f} is listed but no such fixture exists (renamed or removed?)" for f in listed if f not in fx]
    flts = [filter_of(shards, i) for i in range(len(shards))]
    for f, tests in sorted(fx.items()):
        inn = [i + 1 for i, q in enumerate(flts) if matches(q, f + "." + tests[0][0])]
        if len(inn) != 1:
            bad.append(f"{f} is in {'no shard' if not inn else 'shards ' + ', '.join(map(str, inn))}")
    return bad


def check_matrix(text, n):
    """The workflow's EditMode legs must be exactly shards 1 to n, once each."""
    legs = re.findall(r"(?m)^\s+- \{ mode: EditMode, shard: '(\w+)', n: (\d+)(?:, wait: \d+)? \}", text)
    want = [(f"{i}of{n}", str(i)) for i in range(1, n + 1)]
    return [] if sorted(legs) == sorted(want) else [f"the workflow's EditMode legs are {legs}, not shards 1 to {n} once each"]


def results(path):
    """(root testcasecount, {fixture: full case count}, [(full name, fixture, result, seconds, message)]) of one XML."""
    root = ET.parse(path).getroot()
    top = root.find("test-suite")
    fx = {s.get("fullname"): int(s.get("testcasecount") or 0) for s in root.iter("test-suite") if s.get("type") == "TestFixture"}
    # A test inherited from an abstract base carries the BASE as its class name; the fixture it ran in is the suite around it.
    inside = {id(c): s.get("fullname").split("(")[0] for s in root.iter("test-suite") if s.get("type") == "TestFixture" and s.get("fullname")
              for c in s.iter("test-case")}
    cases = []
    for c in root.iter("test-case"):
        m = c.find("failure/message")
        cases.append((c.get("fullname"), inside.get(id(c), c.get("classname")), c.get("result"), float(c.get("duration") or 0),
                      " ".join((m.text or "").split())[:300] if m is not None else ""))
    return int(top.get("testcasecount") if top is not None else 0), fx, cases


CROWD = re.compile(r"\[crowd part\] (\d+)/(\d+) minutes (\S+) stuck (\S+) (\S+) trembling (\S+) (\S+) kaiju (\S+) (\S+)")


def crowd(texts):
    """(problems, lines): CrowdSeenTests counts its matches in parts, one in every shard; its limits are for the sum of all of them."""
    parts, total = {}, 0
    for t in texts:
        for m in CROWD.finditer(t):
            parts[int(m.group(1))] = [float(x) for x in m.groups()[2:]]
            total = int(m.group(2))
    if not total or set(parts) != set(range(1, total + 1)):
        return [f"CrowdSeenTests: {len(parts)} of {total or '?'} parts gave their count, so there is no sum to judge"], []
    minutes = sum(p[0] for p in parts.values())
    bad, out = [], []
    for name, at in (("stuck in one another", 1), ("trembling", 3), ("the Kaiju trembling", 5)):
        rate, limit = sum(p[at] for p in parts.values()) / minutes, min(p[at + 1] for p in parts.values())
        out.append(f"crowd, {name}: {rate:.3f} a minute on one player's screen, limit {limit}")
        if rate > limit:
            bad.append(f"CrowdSeenTests, all {total} parts together: {name} {rate:.3f} a minute, limit {limit}")
    return bad, out


def xmls(d):
    found = []
    for p in sorted(glob.glob(os.path.join(d, "**", "*.xml"), recursive=True)):
        with open(p, encoding="utf-8", errors="replace") as fh:
            if "<test-run" in fh.read(4000):
                found.append(p)
    return found


def verify(shards, fx, d, category):
    """(problems, markdown lines)."""
    bad, out = [], []
    paths = xmls(d)
    if len(paths) != len(shards):
        bad.append(f"{len(paths)} result files for {len(shards)} shards: a shard did not finish")
    runs = [(p,) + results(p) for p in paths]
    out += ["| shard | tests | test time |", "|---|---|---|"]
    for p, _, _, cs in runs:
        out.append(f"| {os.path.relpath(p, d).split(os.sep)[0]} | {len(cs)} | {sum(c[3] for c in cs) / 60:.1f} min |")
    seen = collections.Counter(c[0] for r in runs for c in r[3])
    where = collections.defaultdict(set)
    for r in runs:
        for c in r[3]:
            where[c[1]].add(r[0])
    bad += [f"{f} ran in {len(w)} shards" for f, w in sorted(where.items()) if len(w) > 1]
    # Two cases of one fixture may share a name; only a name that repeats across shards is a double run (caught above).
    fulls = {r[1] for r in runs}
    ran = sum(seen.values())
    want = wanted(category)
    left_out = [(f, t, c) for f, ts in fx.items() for t, c, k in ts if not want(k)]
    unknown = [f"{f}.{t}" for f, t, c in left_out if c is None]
    skipped = sum(c or 0 for _, _, c in left_out)
    missing = sorted(f for f, ts in fx.items() if any(want(k) for _, _, k in ts) and f not in where)
    bad += [f"{f} ran in no shard" for f in missing[:10]]
    if len(missing) > 10:
        bad.append(f"and {len(missing) - 10} more fixtures ran in no shard")
    if len(fulls) != 1:
        bad.append(f"the shards disagree on the full list: {sorted(fulls)}")
    else:
        full = fulls.pop()
        out.append(f"\nfull list {full} = ran {ran} + left out by category '{category}' {skipped}")
        if unknown:
            bad.append("cannot count these left-out tests from the source: " + ", ".join(unknown))
        elif full != ran + skipped:
            bad.append(f"full list {full}, but {ran} ran and {skipped} are left out by category: {full - ran - skipped} unaccounted for")
    if any(re.search(r"\.CrowdSeen\d+Tests$", f) for f in fx):
        # Unity writes what a test prints to the console into the log beside the results, not into the XML.
        logs = sorted(glob.glob(os.path.join(d, "**", "*.log"), recursive=True))
        b, lines = crowd(open(p, encoding="utf-8", errors="replace").read() for p in paths + logs)
        bad += b
        out += lines
    kinds = collections.Counter(c[2] for r in runs for c in r[3])
    out.append("results: " + ", ".join(f"{v} {k}" for k, v in sorted(kinds.items())))
    out += [f"- FAIL `{c[0]}`: {c[4]}" for r in runs for c in r[3] if c[2] == "Failed"]
    return bad, out


def balance(paths, n):
    """Largest first into the lightest shard; everything small stays in 'rest', which starts with that load."""
    time = collections.Counter()
    for p in paths:
        for _, f, _, s, _ in results(p)[2]:
            time[f] += s / len(paths)
    total, target = sum(time.values()), sum(time.values()) / n
    order = [f for f, _ in time.most_common()]
    rest_load, rest = 0.0, set()
    for f in reversed(order):   # the smallest fixtures fill the last shard
        if rest_load + time[f] > target:
            break
        rest_load += time[f]
        rest.add(f)
    bins = [[0.0, []] for _ in range(n - 1)]
    for f in order:
        if f not in rest:
            b = min(bins, key=lambda q: q[0])
            b[0] += time[f]
            b[1].append(f)
    print(f"# {len(paths)} run(s), {total:.0f} s of tests, {n} shards, {target:.0f} s each")
    for i, (load_, fs) in enumerate(bins, 1):
        print(f"\nshard {i}   # {load_:.0f} s")
        for f in fs:
            print(f"{f}   # {time[f]:.0f} s")
    print(f"\nshard rest   # {rest_load:.0f} s in the measured run(s): every fixture not listed above")


def main(a):
    if not a:
        sys.exit(__doc__)
    cmd = a[0]
    if cmd == "balance":
        n = int(a[a.index("--shards") + 1]) if "--shards" in a else 8
        return balance([x for i, x in enumerate(a[1:], 1) if x.endswith(".xml")], n)
    shards = load()
    if cmd == "count":
        print(len(shards))
    elif cmd == "filter":
        i = int(a[1])
        if not 1 <= i <= len(shards):
            sys.exit(f"no shard {i}: the list has {len(shards)}")
        print(filter_of(shards, i - 1))
    elif cmd == "check":
        fx = fixtures()
        bad = check(shards, fx) + check_matrix(open(WORKFLOW, encoding="utf-8").read(), len(shards))
        print(f"editmode-shards: {len(fx)} fixtures in the sources, {len(shards)} shards, {len(bad)} problems")
        for b in bad:
            print("  " + b)
        return 1 if bad else 0
    elif cmd == "verify":
        cat = a[a.index("--category") + 1] if "--category" in a else DEFAULT_CATEGORY
        bad, out = verify(shards, fixtures(), a[1], cat)
        print("### EditMode, all shards\n\n" + "\n".join(out))
        print("\n**Every test ran exactly once.**" if not bad else "\n**NOT PROVEN that every test ran exactly once:**\n" + "\n".join("- " + b for b in bad))
        return 1 if bad else 0
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
