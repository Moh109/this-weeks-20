"""This Week's 20: build the Donor Relations Coordinator's weekly contact list.

Reads Raiser's Edge-style exports, drops names and ZIPs right after loading,
and writes a 20-donor list (IDs and numbers only) split across Tue/Wed/Thu.

Usage: python donors/weekly_list.py [data_folder]
Default data folder: sample-data/
"""
import sys, pathlib
import pandas as pd

DATA = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "sample-data")
OUT = pathlib.Path(__file__).parent / "output"
RUN = pd.Timestamp("2026-12-12")
PII = ["display_name", "zip", "name", "first_name", "last_name", "address", "email", "phone"]


def load():
    cons_file = next(DATA.glob("p2_constituents*.csv"))
    c = pd.read_csv(cons_file)
    c = c.drop(columns=[k for k in PII if k in c.columns])  # names never go past this line
    g = pd.read_csv(DATA / "p2_gifts.csv", parse_dates=["gift_date"])
    cl = pd.read_csv(DATA / "p2_contact_log.csv", parse_dates=["date"])
    c["first_gift_date"] = pd.to_datetime(c["first_gift_date"])
    return c, g, cl


def build(c, g, cl):
    recent = set(cl[cl.date >= RUN - pd.Timedelta(days=30)].constituent_id)
    ok = lambda df: df[(df.do_not_solicit == "no") & ~df.constituent_id.isin(recent)]
    fy26 = g[(g.gift_date >= "2025-07-01") & (g.gift_date < "2026-07-01")]
    fy_tot, fy_last = fy26.groupby("constituent_id").amount.sum(), fy26.groupby("constituent_id").gift_date.max()
    used, rows = set(), []

    def add(df, bucket, action, cap, reason):
        n = 0
        for _, r in df.iterrows():
            if n >= cap or r.constituent_id in used:
                continue
            used.add(r.constituent_id)
            owner = r.assigned_to if isinstance(r.get("assigned_to"), str) else "Donor Relations"
            rows.append(dict(constituent_id=r.constituent_id, bucket=bucket, action=action, reason=reason(r), owner=owner))
            n += 1

    add(ok(c[c.monthly_status == "Card failed"]).sort_values("monthly_amount", ascending=False),
        "Card failed", "Email, then call to update card", 5, lambda r: f"${r.monthly_amount:,.0f}/month gift stopped: card failed")
    add(g[g.acknowledged == "no"].sort_values("amount", ascending=False).merge(c, on="constituent_id"),
        "Not thanked", "Thank-you call or card", 5, lambda r: f"Gave ${r.amount:,.0f} on {r.gift_date:%b %d}, not thanked yet")
    lap = ok(c[(c.gave_fy26 == "yes") & (c.gave_fy27_so_far == "no")]).copy()
    lap["fy26"], lap["last"] = lap.constituent_id.map(fy_tot).fillna(0), lap.constituent_id.map(fy_last)
    lap["passed"] = (lap["last"] + pd.DateOffset(years=1)) < RUN
    lap = lap.sort_values(["passed", "fy26"], ascending=[False, False])
    nd = ok(c[c.first_gift_date >= "2026-10-15"]).sort_values("last_gift_amount", ascending=False)
    vg = ok(c[(c.volunteer_hours_last_12_mo > 0) & (c.gave_fy27_so_far == "yes")]).sort_values("volunteer_hours_last_12_mo", ascending=False)
    add(lap, "Lapsed", "Call", 20 - len(rows) - min(3, len(nd)) - min(2, len(vg)),
        lambda r: f"Gave ${r.fy26:,.0f} last year, usually by {r['last']:%b %d}, nothing yet this year")
    add(nd, "New donor", "Welcome email or call", 3, lambda r: f"First gift ${r.last_gift_amount:,.0f} on {r.first_gift_date:%b %d}, no welcome yet")
    add(vg, "Volunteer + donor", "Invite to a tour", 2, lambda r: f"{r.volunteer_hours_last_12_mo:.0f} volunteer hours and gave this year")
    out = pd.DataFrame(rows)
    out.insert(0, "day", [["Tue", "Wed", "Thu"][i * 3 // len(out)] for i in range(len(out))])
    return out


if __name__ == "__main__":
    week = build(*load())
    assert not set(PII) & set(week.columns), "PII column leaked into the output"
    OUT.mkdir(exist_ok=True)
    week.to_csv(OUT / "weekly_list.csv", index=False)
    print(week.to_string(index=False))
    print(f"\nSaved {len(week)} donors to {OUT / 'weekly_list.csv'}")
