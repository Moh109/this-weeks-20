"""Write app/pii.local.js: names and ZIPs by constituent ID, for display in the browser only.

The file is git-ignored. Nothing here reads it back or sends it anywhere.

Usage: python donors/build_pii.py [export_zip]     default: sample-data/problem2-data.zip
"""
import csv, io, json, pathlib, sys, zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
src = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "sample-data" / "problem2-data.zip"
with zipfile.ZipFile(src) as z:
    member = next(m for m in z.namelist() if m.endswith("p2_constituents.csv"))
    rows = csv.DictReader(io.TextIOWrapper(z.open(member), encoding="utf-8-sig"))
    pii = {r["constituent_id"]: {"name": r.get("display_name", ""), "zip": r.get("zip", "")} for r in rows}

out = ROOT / "app" / "pii.local.js"
out.write_text("window.DONOR_PII = " + json.dumps(pii, separators=(",", ":")) + ";\n", encoding="utf-8")
print(f"Wrote {len(pii)} donors to {out}")
