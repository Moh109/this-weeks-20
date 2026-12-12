"""Turn the problem 2 exports (zip) into one de-identified JSON row per constituent.

Names and ZIP codes are never copied into the output.

Usage: python donors/build_rows.py [zip_file] [out_json]
"""
import csv, io, json, pathlib, sys, zipfile
from datetime import date, timedelta

ROOT = pathlib.Path(__file__).resolve().parent.parent
RUN = date(2026, 12, 12)  # same "today" as weekly_list.py
COPY = ["constituent_id", "constituent_type", "has_email", "has_phone", "do_not_solicit", "assigned_to",
        "first_gift_date", "last_gift_date", "last_gift_amount", "gift_count", "lifetime_giving_since_2024",
        "largest_gift", "gave_fy25", "gave_fy26", "gave_fy27_so_far", "monthly_status", "monthly_amount",
        "giving_society_fy26", "volunteer_hours_last_12_mo", "events_attended"]
NUMBERS = {"last_gift_amount", "gift_count", "lifetime_giving_since_2024", "largest_gift",
           "monthly_amount", "volunteer_hours_last_12_mo"}


def read(z, name):
    member = next(m for m in z.namelist() if m.endswith(name))
    return list(csv.DictReader(io.TextIOWrapper(z.open(member), encoding="utf-8-sig")))


def build(zip_path):
    with zipfile.ZipFile(zip_path) as z:
        people, gifts, log = (read(z, n) for n in ("p2_constituents.csv", "p2_gifts.csv", "p2_contact_log.csv"))
    rows = []
    for p in people:
        cid = p["constituent_id"]
        row = {k: (float(p[k]) if k in NUMBERS and p[k] else p[k]) for k in COPY}
        mine = [g for g in gifts if g["constituent_id"] == cid]
        unthanked = [g for g in mine if g["acknowledged"] == "no"]
        row["fy26_total"] = round(sum(float(g["amount"]) for g in mine
                                      if "2025-07-01" <= g["gift_date"] < "2026-07-01"), 2)
        row["unthanked_gifts"] = len(unthanked)
        row["unthanked_amount"] = round(sum(float(g["amount"]) for g in unthanked), 2)
        row["days_since_last_gift"] = ((RUN - date.fromisoformat(p["last_gift_date"])).days
                                       if p["last_gift_date"] else None)
        contacts = sorted((c for c in log if c["constituent_id"] == cid), key=lambda c: c["date"])
        personal = [c for c in contacts if c["contact_type"] != "Thank-you card"]
        row["personal_contacts"] = len(personal)
        row["last_personal_contact_type"] = personal[-1]["contact_type"] if personal else ""
        row["last_personal_contact_outcome"] = personal[-1]["outcome"] if personal else ""
        row["contacted_last_30_days"] = bool(contacts) and date.fromisoformat(contacts[-1]["date"]) >= RUN - timedelta(days=30)
        rows.append(row)
    return rows


if __name__ == "__main__":
    src = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "sample-data" / "problem2-data.zip"
    out = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / "donors" / "output" / "donor_rows.json"
    rows = build(src)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(rows, indent=1), encoding="utf-8")
    print(f"Wrote {len(rows)} rows to {out}")
