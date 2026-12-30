#!/usr/bin/env python3
"""Check the files of a release before delivery. Exit code 1 when something is missing or wrong.

It only reads files. See SKILL.md beside this file for the rules.
"""
import argparse, json, os, re, subprocess, sys

MY_MODS = ["City Advisor", "City Challenges", "City Transit", "Fire Department", "Save Guard"]
CLOSING_NOTE = "Do you make mods and need something from mine? Tell me in the comments. Thanks for playing!"
CLOSING_DESC = ("[b]If you're enjoying {0}, a thumbs up and a favorite help other mayors find it. "
                "Thanks for playing![/b]")
AUTHOR = "vancenniv"

errors, warnings = [], []


def fail(where, text):
    errors.append(f"{where}: {text}")


def warn(where, text):
    warnings.append(f"{where}: {text}")


def read(path, label):
    try:
        with open(path, encoding="utf-8-sig") as f:
            return f.read().replace("\r\n", "\n").strip()
    except OSError as e:
        fail(label, f"cannot read {path} ({e.strerror})")
        return ""


def forbidden_names(extra):
    """Personal names that must not be public. Read from git, so that no name is written here."""
    names = set(extra)
    here = os.path.dirname(os.path.abspath(__file__))
    for cmd in (["config", "user.name"], ["remote", "get-url", "origin"]):
        try:
            out = subprocess.run(["git", "-C", here] + cmd, capture_output=True, text=True).stdout.strip()
        except OSError:
            out = ""
        if cmd[0] == "remote":
            m = re.search(r"github\.com[:/]([^/]+)/", out)
            out = m.group(1) if m else ""
        if out:
            names.add(out)
            names.update(re.split(r"[\s\-_.]+", out))
    return {n for n in names if len(n) >= 4 and n.lower() not in (AUTHOR, "claude")}


def check_public_text(label, text, names):
    for n in names:
        if re.search(rf"\b{re.escape(n)}\b", text, re.I):
            fail(label, f"contains the personal or account name '{n}'")
    if re.search(r"github|gitlab|bitbucket", text, re.I):
        fail(label, "mentions or links a code repository")


def check_voice(label, text):
    found = sorted({m.lower() for m in re.findall(r"\b(we|us|our|we're|we've|we'll|let's)\b", text, re.I)})
    if found:
        fail(label, f"speaks as a team ({', '.join(found)}): use I, me, my")


PENDING = r"\[(FILL|OPEN|TODO|TBD|PENDING)\b[^\]]*\]|\b(TODO|TBD|FIXME)\b|<[^<>\n]*(fill|version)[^<>\n]*>"


def tested_versions(label, text, own):
    """Mod and version pairs: a list in the change note and one line in the description compare the same."""
    found = {}
    for mod in MY_MODS:
        if mod == own or mod not in text:
            continue
        m = re.search(rf"{mod} v?(\d+\.\d+(?:\.\d+)?)\b", text)
        if not m:
            fail(label, f"'Tested with' names {mod} without a version")
            continue
        found[mod] = m.group(1) + (".0" if m.group(1).count(".") == 1 else "")
    return found


def check_note(text, mod, version):
    label = "change note"
    lines = text.split("\n")
    if not re.fullmatch(rf"{re.escape(mod)} {re.escape(version)}: .+", lines[0]):
        fail(label, f"the first line must be '{mod} {version}: <a few words>'")
    if re.search(r"\[/?(b|i|h\d|list|olist|url|\*)", text):
        fail(label, "must be plain text, without BBCode")
    # header -> place in the order
    order = {"NEW": 1, "CHANGED AND FIXED": 2, "CHANGED": 2, "FIXED": 2, "YOUR CITY": 3,
             "TESTED WITH (all optional)": 5, "FOR MOD AUTHORS": 6}
    sections, current, last = {}, None, 0
    for line in lines[1:]:
        s = line.strip()
        is_header = s in order or (re.fullmatch(r"[A-Z][A-Z ]+( \(.*\))?", s) is not None)
        if is_header:
            if s not in order:
                fail(label, f"unknown section '{s}'")
                current = None
                continue
            if order[s] < last:
                fail(label, f"section '{s}' is out of order")
            if s in sections:
                fail(label, f"section '{s}' appears twice")
            current, last = s, max(last, order[s])
            sections[s] = []
        elif re.match(r"(Thank you|Thanks to)\b", s):
            if last > 4:
                fail(label, "the thanks to players go before TESTED WITH")
            current, last = None, 4
        elif s == CLOSING_NOTE:
            current = None
        elif s and current:
            sections[current].append(s)
    if not any(k in sections for k in ("NEW", "CHANGED AND FIXED", "CHANGED", "FIXED")):
        fail(label, "no NEW section and no CHANGED AND FIXED section")
    for name, body in sections.items():
        if not body:
            fail(label, f"section '{name}' is empty")
    if "FOR MOD AUTHORS" not in sections:
        fail(label, "no FOR MOD AUTHORS section (every change note has it, also when nothing technical changed)")
    elif len(sections["FOR MOD AUTHORS"]) > 4:
        fail(label, "FOR MOD AUTHORS has more than 4 points")
    if "TESTED WITH (all optional)" not in sections:
        warn(label, "no 'TESTED WITH (all optional)' section: right only when no other mod was in the test")
    elif any("optional" in s for s in sections["TESTED WITH (all optional)"]):
        fail(label, "'optional' is in the TESTED WITH title only, not on each mod")
    if lines[-1].strip() != CLOSING_NOTE:
        fail(label, f"the last line must be: {CLOSING_NOTE}")


def check_description(text, mod, version):
    label = "description"
    if not text.startswith("[b]"):
        fail(label, "must start with the hook in bold")
    heads = [(m.start(), m.end(), m.group(1)) for m in re.finditer(r"\[h2\](.*?)\[/h2\]", text)]
    blocks = [(h, text[e:(heads[i + 1][0] if i + 1 < len(heads) else len(text))]) for i, (_, e, h) in enumerate(heads)]
    short = version[:-2] if version.endswith(".0") else version
    new_re = rf"New in ({re.escape(version)}|{re.escape(short)})\b"
    want = [("New in " + version, new_re), ("What you get", r"What you get"), ("Start here", r"Start here"),
            ("Good to know", r"Good to know")]
    pos = {}
    for name, pattern in want + [("Coming next", r"Coming next"), ("Found a bug?", r"Found a bug\?")]:
        hit = [i for i, (h, _) in enumerate(blocks) if re.match(pattern, h)]
        if not hit:
            fail(label, f"no '{name}' part")
        else:
            pos[name] = hit[0]
    got = [pos[n] for n, _ in want if n in pos]
    if got != sorted(got):
        fail(label, "the parts are out of order: New in, What you get, Start here, Good to know")
    for name in ("Coming next", "Found a bug?"):
        if name in pos and "Good to know" in pos and pos[name] < pos["Good to know"]:
            fail(label, f"'{name}' goes after 'Good to know'")

    def body(name):
        return blocks[pos[name]][1] if name in pos else ""

    for name, limit in (("New in " + version, 5), ("What you get", 6)):
        n = body(name).count("[*]")
        if name in pos and not 1 <= n <= limit:
            fail(label, f"'{name}' has {n} points, the limit is {limit}")
    if body("Start here").count("[*]") > 3:
        warn(label, "'Start here' has more than 3 steps")
    good = body("Good to know")
    if "Good to know" in pos:
        if "Restart the game" not in body("Start here"):
            fail(label, "'Start here' must say to restart the game")
        if good.count("Tested with:") != 1:
            fail(label, "'Good to know' needs one 'Tested with:' line")
        elif not re.search(r"Tested with:.*\(all optional\)", good):
            fail(label, "the 'Tested with:' line must end with '(all optional)'")
        if "English and Spanish are the originals" not in good:
            fail(label, "'Good to know' needs the languages line")
        elif "Corrections are welcome!" not in good:
            warn(label, "the languages line has no 'Corrections are welcome!'")
    nxt = body("Coming next")
    if "Coming next" in pos:
        if not re.search(r"tell me", nxt, re.I):
            fail(label, "'Coming next' must ask players to tell me")
        if re.search(r"\b\d+\.\d+\b|\b20\d\d\b", nxt):
            fail(label, "'Coming next' has no version numbers and no dates")
    if not text.endswith(CLOSING_DESC.format(mod)):
        fail(label, f"must end with: {CLOSING_DESC.format(mod)}")


def check_versions(args, note, desc):
    try:
        data = json.loads(read(args.mod_json, "mod.json") or "{}")
    except json.JSONDecodeError as e:
        fail("mod.json", f"not valid JSON ({e})")
        data = {}
    if data.get("version") != args.version:
        fail("mod.json", f"version is {data.get('version')}, not {args.version}")
    if data.get("author") != AUTHOR:
        fail("mod.json", f"author must be '{AUTHOR}'")
    if data.get("description", "").replace("\r\n", "\n").strip() != desc:
        fail("mod.json", "the description is not the same as the Steam description file")
    # CHANGELOG.md: "## X.Y.Z: ...". A mod without it uses "## Changes in X.Y.Z" in its README. Newest first.
    first = re.search(r"^## +(?:Changes in +)?(\d+\.\d+\.\d+)", read(args.changelog, "changelog"), re.M)
    if not first or first.group(1) != args.version:
        fail("changelog", f"the first entry is {first.group(1) if first else 'missing'}, not {args.version}")
    short = args.version[:-2] if args.version.endswith(".0") else args.version
    code = read(args.version_file, "version file")
    owner, _, constant = args.version_constant.rpartition(".")
    values = "|".join(re.escape(v) for v in {args.version, short})
    if owner and not re.search(rf"\b(class|struct)\s+{re.escape(owner)}\b", code):
        fail("version file", f"{args.version_file} has no class {owner}")
    elif not re.search(rf'^[^/\n]*\b{re.escape(constant)}\s*=\s*"({values})"', code, re.M):
        fail("version file", f'{args.version_file} has no {constant} = "{args.version}"')
    listed = note.partition("TESTED WITH")[2].partition("FOR MOD AUTHORS")[0].partition("Thank")[0]
    line = (re.search(r"Tested with:.*", desc) or [""])[0]
    a = tested_versions("change note", listed, args.mod)
    b = tested_versions("description", line, args.mod)
    if a != b:
        fail("tested with", f"the change note has {a} and the description has {b}")
    return data


def check_whats_new(args):
    label = "What's new"
    files = [f for f in os.listdir(args.loc) if f.endswith(".json")] if os.path.isdir(args.loc) else []
    if "English.json" not in files:
        fail(label, f"no English.json in {args.loc}")
        return

    def entries(name):
        try:
            data = json.loads(read(os.path.join(args.loc, name), label))
            return {e["key"]: e["text"] for e in data["entries"]}
        except (json.JSONDecodeError, KeyError, TypeError):
            fail(label, f"cannot read the texts of {name}")
            return {}

    titles = [k for k, v in entries("English.json").items() if v.startswith(f"What's new in {args.mod}")]
    if len(titles) != 1:
        fail(label, f"expected one title 'What's new in {args.mod} {{0}}' in English.json, found {len(titles)}")
        return
    for name in sorted(files):
        title = entries(name).get(titles[0], "")
        if args.mod not in title or "{0}" not in title:
            fail(label, f"{name}: the title needs the mod name and {{0}} for the version")
        elif re.search(r"\d+\.\d+", title):
            fail(label, f"{name}: the version number is typed in the title")
    digits = args.version.replace(".", "")
    for i, picture in enumerate(args.pictures):
        if not os.path.isfile(os.path.join(args.images, picture)):
            fail(label, f"picture {picture} is not in {args.images}")
        if not picture.startswith("new" + digits):
            fail(label, f"picture {picture} is not a picture of {args.version} (name it new{digits}...)")
    images = os.path.realpath(args.images)
    for shot in args.seen:
        if os.path.realpath(shot).startswith(images + os.sep):
            fail(label, f"the screenshot {shot} is in the Images folder: it would be installed with the mod")
        if not os.path.isfile(shot) or os.path.getsize(shot) == 0:
            fail(label, f"no screenshot of the window in the game: {shot}")


def main():
    p = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    p.add_argument("--mod", required=True, help='name of the mod, for example "Fire Department"')
    p.add_argument("--version", required=True, help="X.Y.Z")
    p.add_argument("--note", required=True, help="change note (text file)")
    p.add_argument("--description", required=True, help="Steam description (text file)")
    p.add_argument("--mod-json", required=True)
    p.add_argument("--changelog", required=True, help="CHANGELOG.md, or the README of a mod without one")
    p.add_argument("--version-file", required=True, help="source file with the version constant")
    p.add_argument("--version-constant", required=True,
                   help='name of the constant, for example WhatsNew.CurrentVersion')
    p.add_argument("--loc", required=True, help="folder with the Loc/*.json files")
    p.add_argument("--images", required=True, help="folder with the pictures of the mod")
    p.add_argument("--pictures", required=True, nargs="+", help="What's new pictures, the main new thing first")
    p.add_argument("--seen", required=True, nargs="+", help="screenshots of the What's new window in the game")
    p.add_argument("--cover", required=True, help="preview.png of this version")
    p.add_argument("--forbid", nargs="*", default=[], help="more names that must not be public")
    args = p.parse_args()
    if not re.fullmatch(r"\d+\.\d+\.\d+", args.version):
        p.error("--version must be X.Y.Z")

    note = read(args.note, "change note")
    desc = read(args.description, "description")
    names = forbidden_names(args.forbid)
    if not names:
        fail("names", "git gives no account name: pass it with --forbid")
    if note:
        check_note(note, args.mod, args.version)
    if desc:
        check_description(desc, args.mod, args.version)
    data = check_versions(args, note, desc)
    for label, text in (("change note", note), ("description", desc), ("mod.json", json.dumps(data, ensure_ascii=False))):
        check_public_text(label, text, names)
    for label, text in (("change note", note), ("description", desc)):
        pending = re.search(PENDING, text, re.I if label == "change note" else 0)
        if pending:
            fail(label, f"has a pending placeholder: {pending.group(0)}")
    check_voice("change note", note)
    check_voice("description", desc)
    check_whats_new(args)
    if not os.path.isfile(args.cover):
        fail("cover", f"no file {args.cover}")

    for w in warnings:
        print("WARN ", w)
    for e in errors:
        print("FAIL ", e)
    print(f"{args.mod} {args.version}: " + (f"failures: {len(errors)}" if errors else "all checks passed"))
    print("Check by eye: the cover shows this version, the main picture shows the main new thing, "
          "every name in the thanks has a source.")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
