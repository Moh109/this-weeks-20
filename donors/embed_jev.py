"""Copy ranking results into app/index.html so the page works offline, with no API key in the browser.

Usage: python donors/embed_jev.py [ranked_json]     default: donors/output/ranked_jev.json
"""
import json, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
KEEP = ["constituent_id", "channel", "priority", "confidence", "held_because", "overall_rank", "facts"]

src = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "donors" / "output" / "ranked_jev.json"
rows = [{k: r[k] for k in KEEP} for r in json.loads(src.read_text(encoding="utf-8"))]
data = json.dumps(rows, separators=(",", ":")).replace("<", "\\u003c")

page = ROOT / "app" / "index.html"
html = page.read_bytes().decode("utf-8")
block = re.compile(r'(<script id="jev-results" type="application/json">).*?(</script>)', re.S)
if not block.search(html):
    sys.exit("app/index.html has no jev-results block.")
page.write_bytes(block.sub(lambda m: m[1] + data + m[2], html, count=1).encode("utf-8"))
print(f"Embedded {len(rows)} results into {page}")
