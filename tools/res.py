"""res.py -- one line per test result, appended to docs/test-results.jsonl (the test list's table is filled from it)."""
import json, os, time
PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "test-results.jsonl")
def put(tid, col, result, note=""):
    with open(PATH, "a", encoding="utf-8") as f:
        f.write(json.dumps({"id": tid, "col": col, "result": result, "note": note, "at": time.strftime("%Y-%m-%d %H:%M")}, ensure_ascii=False) + "\n")
    print("%s %s %s  %s" % (tid, col, result, note))
