"""Rank each row of a JSON file and suggest how to contact that person: visit, phone, email or letter.

Usage:
  python donors/jev_rank.py rows.json                 ask Jev about every row
  python donors/jev_rank.py rows.json --limit 10      try the first 10 rows only
  python donors/jev_rank.py rows.json --rules-only    local rules, no API call

The input is a JSON list of objects, or {"rows": [...]}.
JEV_API_KEY is read from the environment or from .env. Only the fields in SEND_FIELDS
are sent to the API, and text is sent only if it is a known value (TEXT_VALUES), so names,
addresses and contact details stay on this machine.
"""
import argparse, csv, json, math, os, pathlib, sys, time, urllib.error, urllib.request
from concurrent.futures import ThreadPoolExecutor

ROOT = pathlib.Path(__file__).resolve().parent.parent
DEFAULT_URL = "https://api.typesafe.ai/v1/systemone"

# constituent_id is deliberately absent: Jev does not need it.
SEND_FIELDS = [
    "constituent_type", "has_email", "has_phone", "do_not_solicit", "assigned_to", "last_gift_amount",
    "gift_count", "lifetime_giving_since_2024", "largest_gift", "fy26_total", "gave_fy25", "gave_fy26",
    "gave_fy27_so_far", "days_since_last_gift", "monthly_status", "monthly_amount", "giving_society_fy26",
    "volunteer_hours_last_12_mo", "unthanked_gifts", "unthanked_amount", "personal_contacts",
    "last_personal_contact_type", "last_personal_contact_outcome", "contacted_last_30_days",
]

# Text values allowed out. Anything else (free text, a name typed into a field) is left out.
YES_NO = {"yes", "no"}
TEXT_VALUES = {
    "constituent_type": {"Individual", "Household", "Business", "Foundation", "Faith or civic group"},
    "has_email": YES_NO, "has_phone": YES_NO, "do_not_solicit": YES_NO,
    "gave_fy25": YES_NO, "gave_fy26": YES_NO, "gave_fy27_so_far": YES_NO,
    "assigned_to": {"Development Director", "Donor Relations"},
    "monthly_status": {"Active", "Card failed", "Ended by donor"},
    "giving_society_fy26": {"Tier 1", "Tier 2", "Tier 3"},
    "last_personal_contact_type": {"Event conversation", "Failed-card follow-up", "Meeting", "Phone call",
                                   "Warehouse tour"},
    "last_personal_contact_outcome": {"Asked for a tour", "Good conversation", "Interested in Backpack program",
                                      "Left voicemail", "No answer", "Sent", "Updated card",
                                      "Will give at year end"},
}

CHANNELS = {
    "visit": "Meet in person or give a warehouse tour. Costs hours of staff time: only for major donors, "
             "giving society members, foundations, businesses or faith groups with large or growing gifts, "
             "or someone who asked for a tour.",
    "phone": "A personal call. For a failed monthly card, a sizeable unthanked or lapsed gift, "
             "or an engaged mid-level donor.",
    "email": "A personal email. For smaller or routine gifts, welcomes and reminders.",
    "letter": "A mailed note. There is no email address or phone number and a visit is not justified.",
}
PRIORITY = [
    "No reason to contact now",
    "Routine, can wait more than a month",
    "Worth contacting this month",
    "Contact this week",
    "Urgent: failed card, large unthanked gift, or a major donor at risk of lapsing",
]


def num(row, key):
    try:
        return float(row.get(key) or 0)
    except (TypeError, ValueError):
        return 0.0


def allowed_channels(row):
    out = ["visit"]
    if row.get("has_phone", "yes") == "yes":
        out.append("phone")
    if row.get("has_email", "yes") == "yes":
        out.append("email")
    if out == ["visit"]:
        out.append("letter")
    return out


def safe_state(row):
    """The only donor data that is sent: listed fields holding numbers, true/false or a listed value."""
    state = {}
    for key in SEND_FIELDS:
        value = row.get(key)
        if isinstance(value, (bool, int, float)):
            state[key] = value
        elif isinstance(value, str) and value in TEXT_VALUES.get(key, ()):
            state[key] = value
    return state


def hold_reason(row):
    """Hard rules that no model gets to override."""
    thanks_due = num(row, "unthanked_gifts") > 0
    if row.get("do_not_solicit") == "yes" and not thanks_due:
        return "do not solicit"
    if row.get("contacted_last_30_days") and not thanks_due:
        return "contacted in the last 30 days"
    return ""


def rules(row):
    """Transparent baseline classification."""
    value = max(num(row, "fy26_total"), num(row, "largest_gift"))
    failed = row.get("monthly_status") == "Card failed"
    unthanked = num(row, "unthanked_gifts") > 0
    lapsed = row.get("gave_fy26") == "yes" and row.get("gave_fy27_so_far") == "no"
    days = row.get("days_since_last_gift")
    new = num(row, "gift_count") == 1 and days is not None and float(days) <= 60

    major = (row.get("giving_society_fy26") in ("Tier 1", "Tier 2") or row.get("assigned_to") == "Development Director"
             or value >= 2500 or row.get("last_personal_contact_outcome") == "Asked for a tour")
    if major:
        want = "visit"
    elif failed or (value >= 250 and (lapsed or unthanked)) or value >= 500 \
            or (num(row, "volunteer_hours_last_12_mo") >= 24 and row.get("gave_fy27_so_far") == "yes"):
        want = "phone"
    else:
        want = "email"
    ok = allowed_channels(row)
    if want not in ok:  # no phone or no email: use the other one, then a letter
        want = next((c for c in ("phone", "email", "letter") if c in ok), "visit")

    score = (40 * failed + 30 * unthanked + 25 * lapsed + 15 * new
             + min(30, 7.5 * math.log10(1 + value)) + 5 * (num(row, "volunteer_hours_last_12_mo") > 0))
    return want, round(min(score, 100), 1), None


def load_env(name):
    if os.environ.get(name):
        return os.environ[name]
    env = ROOT / ".env"
    if env.exists():
        for line in env.read_text(encoding="utf-8-sig").splitlines():
            key, sep, value = line.strip().removeprefix("export ").partition("=")
            if sep and key.strip() == name:
                return value.strip().strip("\"'")
    return ""


def ask_jev(row, key, url):
    body = {
        "model": "jev-latest",
        "state": safe_state(row),
        "questions": {
            "channel": {"type": "choice",
                        "instructions": "How should a food bank contact this donor next?",
                        "criteria": {c: CHANNELS[c] for c in allowed_channels(row)}},
            "priority": {"type": "score",
                         "instructions": "How soon should a food bank contact this donor?",
                         "criteria": PRIORITY},
        },
    }
    req = urllib.request.Request(url, json.dumps(body).encode(), {
        "Authorization": f"Bearer {key}", "Content-Type": "application/json", "User-Agent": "donor-ranker"})
    for attempt in range(5):
        try:
            with urllib.request.urlopen(req, timeout=60) as res:
                answers = json.load(res)["answers"]
            break
        except urllib.error.HTTPError as e:
            if e.code in (429, 529) and attempt < 4:
                time.sleep(2 ** attempt)
                continue
            if e.code == 401:
                raise SystemExit(f"401 Unauthorized: {url} rejected JEV_API_KEY. Check which provider "
                                 "issued the key.")
            raise SystemExit(f"Jev API error {e.code}: {e.read().decode(errors='replace')[:500]}")
    score = answers["priority"]["score"] / (len(PRIORITY) - 1) * 100
    return answers["channel"]["choice"], round(score, 1), round(answers["channel"]["confidence"], 2)


def facts(row):
    """Evidence shown beside a result. Written from the row, not Jev's reasoning."""
    out = []
    if row.get("monthly_status") == "Card failed":
        out.append(f"Card failed on ${num(row, 'monthly_amount'):,.0f}/month gift")
    elif row.get("monthly_status") == "Ended by donor":
        out.append("Donor ended monthly gift")
    elif row.get("monthly_status") == "Active":
        out.append(f"Active ${num(row, 'monthly_amount'):,.0f}/month gift")
    if num(row, "unthanked_gifts"):
        out.append(f"${num(row, 'unthanked_amount'):,.0f} not yet thanked")
    if row.get("gave_fy26") == "yes" and row.get("gave_fy27_so_far") == "no":
        out.append(f"Gave ${num(row, 'fy26_total'):,.0f} last fiscal year, nothing yet this year")
    elif row.get("gave_fy27_so_far") == "yes":
        out.append("Has given this fiscal year")
    if row.get("days_since_last_gift") is not None:
        out.append(f"Last gift {num(row, 'days_since_last_gift'):,.0f} days ago")
    if num(row, "largest_gift"):
        out.append(f"Largest ${num(row, 'largest_gift'):,.0f}")
    if row.get("giving_society_fy26"):
        out.append(f"{row['giving_society_fy26']} giving society")
    if row.get("assigned_to"):
        out.append(f"Assigned to {row['assigned_to']}")
    if num(row, "volunteer_hours_last_12_mo"):
        out.append(f"{num(row, 'volunteer_hours_last_12_mo'):,.0f} volunteer hours")
    if row.get("last_personal_contact_outcome"):
        out.append(f"Last {row.get('last_personal_contact_type', 'contact').lower()}: "
                   f"{row['last_personal_contact_outcome']}")
    return "; ".join(out)


def rank(rows, classify):
    def one(row):
        held = hold_reason(row)
        channel, score, confidence = ("none", 0.0, None) if held else classify(row)
        return {"constituent_id": row.get("constituent_id", ""), "channel": channel, "priority": score,
                "confidence": confidence, "held_because": held, "facts": facts(row)}

    with ThreadPoolExecutor(max_workers=4) as pool:
        results = list(pool.map(one, rows))
    results.sort(key=lambda r: (bool(r["held_because"]), -r["priority"]))
    seen = {}
    for i, r in enumerate(results, 1):
        r["overall_rank"] = i
        seen[r["channel"]] = seen.get(r["channel"], 0) + 1
        r["rank_in_channel"] = seen[r["channel"]]
    return results


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("json_file", type=pathlib.Path)
    ap.add_argument("--limit", type=int, help="only the first N rows")
    ap.add_argument("--rules-only", action="store_true", help="do not call the API")
    ap.add_argument("--out", type=pathlib.Path, default=ROOT / "donors" / "output" / "ranked")
    args = ap.parse_args()

    data = json.loads(args.json_file.read_text(encoding="utf-8-sig"))
    rows = data.get("rows") if isinstance(data, dict) else data
    if not isinstance(rows, list) or not rows or not all(isinstance(r, dict) for r in rows):
        sys.exit('Expected a JSON list of objects, or {"rows": [...]}.')
    rows = rows[: args.limit]

    if args.rules_only:
        classify = rules
    else:
        key = load_env("JEV_API_KEY")
        if not key:
            sys.exit("JEV_API_KEY is not set in the environment or .env.")
        url = load_env("JEV_API_URL") or DEFAULT_URL
        classify = lambda row: ask_jev(row, key, url)

    results = rank(rows, classify)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.with_suffix(".json").write_text(json.dumps(results, indent=1), encoding="utf-8")
    with args.out.with_suffix(".csv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(results[0]))
        w.writeheader()
        w.writerows(results)
    counts = {}
    for r in results:
        counts[r["channel"]] = counts.get(r["channel"], 0) + 1
    print(f"Ranked {len(results)} rows: {counts}")
    print(f"Saved {args.out.with_suffix('.csv')} and .json")


if __name__ == "__main__":
    main()
