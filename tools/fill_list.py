"""fill_list.py -- writes the newest result of every test (docs/test-results.jsonl, res.py) into the table of
docs/TEST-LIST.md: the Alone or Game column of the line with that ID, the note behind it. A result whose ID has no line
(a control found while testing) gets a line in the section "Found while testing".

    python fill_list.py            fills the list, prints the counts
"""
import json, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__))
LIST, RES = os.path.join(HERE, "..", "docs", "TEST-LIST.md"), os.path.join(HERE, "..", "docs", "test-results.jsonl")

def main():
    newest = {}
    with open(RES, encoding="utf-8") as f:
        for line in f:
            if line.strip():
                r = json.loads(line); newest[(r["id"], r["col"])] = r
    with open(LIST, encoding="utf-8") as f: lines = f.read().split("\n")
    seen = set(); out = []; cut = None
    for i, l in enumerate(lines):
        if l.startswith("## Found while testing"): cut = i; break
    if cut is not None: lines = lines[:cut]
    for l in lines:
        m = re.match(r"\| (EVP-T-[0-9a-z.]+) \|", l)
        if not m: out.append(l); continue
        tid = m.group(1)
        # | ID | control | should | how | alone | game | notes |   (a \| inside a cell is not a divider)
        cells = [c.strip() for c in re.split(r"(?<!\\)\|", l)[1:-1]]
        while len(cells) < 7: cells.append("")
        cells = cells[:6] + [" ".join(cells[6:]).strip()]
        for col, at in (("alone", 4), ("game", 5)):
            r = newest.get((tid, col))
            if r:
                seen.add((tid, col)); cells[at] = r["result"]
                note = r["note"].replace("|", "/")
                if note and note not in cells[6]: cells[6] = (note if not cells[6].strip() or cells[6].startswith(("PASS", "FAIL")) else note + " // " + cells[6].strip())
        out.append("| " + " | ".join(c.strip() for c in cells) + " |")
    extra = [r for k, r in sorted(newest.items()) if k not in seen]
    if extra:
        out += ["## Found while testing (results whose control had no line of its own, or that cover a range)", "",
                "| ID | Column | Result | What was seen |", "|---|---|---|---|"]
        out += ["| %s | %s | %s | %s |" % (r["id"], r["col"], r["result"], r["note"].replace("|", "/")) for r in extra]
        out.append("")
    with open(LIST, "w", encoding="utf-8", newline="\n") as f: f.write("\n".join(out))
    c = {}
    for r in newest.values(): c[r["result"].split()[0]] = c.get(r["result"].split()[0], 0) + 1
    print("results:", c, "| lines without a result yet:", sum(1 for l in out if re.match(r"\| EVP-T-", l) and len(re.split(r"(?<!\\)\|", l)) >= 9 and re.split(r"(?<!\\)\|", l)[5].strip() == "" and re.split(r"(?<!\\)\|", l)[6].strip() == ""))

if __name__ == "__main__": main()
