(() => {
  "use strict";

  const reasons = new Map([
    ["Card failed", "card_failed"], ["Lapsed", "lapsed"],
    ["New donor", "new_donor"], ["Volunteer + donor", "volunteer_donor"]
  ]);

  // Use the export date, never today's clock, for replayable sample data.
  function elapsed(asOf, since, months = false) {
    const end = new Date(asOf), start = new Date(since);
    if (!asOf || !since || !(end >= start)) return undefined;
    if (!months) return Math.floor((end - start) / 86400000);
    return (end.getUTCFullYear() - start.getUTCFullYear()) * 12
      + end.getUTCMonth() - start.getUTCMonth()
      - Number(end.getUTCDate() < start.getUTCDate());
  }

  window.requestCardDraft = async function (row, bucket, tone = "warm", signal) {
    const reasonCode = reasons.get(bucket);
    const allowed = row.doNotSolicit === false || row.do_not_solicit === "no";
    const email = row.hasEmail === true || row.has_email === "yes";
    if (!reasonCode || !allowed || !email || row.doNotSolicit === true ||
        row.do_not_solicit === "yes" || row.hasEmail === false || row.has_email === "no" ||
        row.action === "review" || row.reasonCode === "verify_payment") {
      throw new Error("Review this record before drafting.");
    }
    const style = tone === "short" ? "brief" : tone;
    if (!["warm", "brief", "formal"].includes(style)) throw new Error("Unsupported tone.");

    const amount = row.monthlyAmount ?? row.monthly;
    const signals = {
      reasonCode, tone: style,
      monthlyAmount: Number.isFinite(amount) && amount > 0 ? amount : undefined,
      givingHistoryMonths: elapsed(row.asOf, row.firstGiftDate, true),
      daysSinceLastContact: elapsed(row.asOf, row.contacts?.[0]?.date)
    };
    const response = await fetch("/api/drafts", {
      method: "POST", headers: { "Content-Type": "application/json" },
      body: JSON.stringify(signals), signal
    });
    if (!response.ok) throw new Error("Draft service unavailable.");
    const {subject, body, generatedBy} = await response.json();
    if (typeof subject !== "string" || !subject.trim() || typeof body !== "string" ||
        !body.trim() || !["template", "claude"].includes(generatedBy)) {
      throw new Error("Incomplete draft response.");
    }
    return {subject, body, generatedBy};
  };
})();
