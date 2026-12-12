(() => {
  "use strict";

  const reasons = new Map([
    ["Card failed", "card_failed"], ["Lapsed", "lapsed"],
    ["New donor", "new_donor"], ["Volunteer + donor", "volunteer_donor"]
  ]);

  // Work on the current text, including Alicia's edits. Never send it to a provider.
  // Compress phrases rather than clipping the end, where the ask and signature often live.
  function tighten(sentence) {
    if (/\b(?:do not|don['’]t|never|must not|cannot|can['’]t|shouldn['’]t)\b/i.test(sentence)) return sentence;
    return sentence
      .replace(/^I hope (?:this (?:email|message|note) finds you well|you['’]re (?:doing )?well)[.!]$/i, "")
      .replace(/^I wanted to welcome you personally\.$/i, "Welcome!")
      .replace(/^(I|We) (?:just )?wanted to (?:take a moment to )?(?:reach out (?:personally )?to )?(thank you|invite you|welcome you|ask you|share|let you know)\b/i,
        (_, who, start) => /^thank you/i.test(start) ? "Thank you" : who+"’d like to " + start)
      .replace(/^I['’]m reaching out to see if you['’]d like to (.+)[.?]$/i, "Would you like to $1?")
      .replace(/^(I|We) (?:just )?wanted to (?:reach out (?:and |to ))?(check in|follow up|touch base)\b/i, "$1 wanted to $2")
      .replace(/^I(?: am|['’]m) writing to (?:personally )?thank you\b/i, "Thank you")
      .replace(/^Thank you (?:so much|very much) for /i, "Thanks for ")
      .replace(/^Please (?:feel free|reach out if you want) to /i, "Please ")
      .replace(/^Would you be interested in learning more about /i, "Curious about ")
      .replace(/\b(?:due to the fact that|for the reason that)\b/g, "because")
      .replace(/^Would you be interested in a tour of the food bank\?/i, "Would you like a food bank tour?")
      .replace(/^Would you like an update on what['’]s happening at the food bank and how to get involved this season\?/i,
        "Want food bank news and ways to help this season?")
      .replace(/^Which part of our work would you like to hear more about\?/i, "Which of our programs interests you?")
      .replace(/^I['’]d be happy to (?:help )?(share|arrange|send|call|answer|discuss|schedule)\b/i, "I can $1")
      .replace(/^If you need help reviewing it, please contact the food bank through our usual channels\./i,
        "For help, contact us through our usual channels.")
      .replace(/^Please contact the food bank through our usual channels if you need help reviewing it\./i,
        "For help, contact us through our usual channels.")
      .replace(/^Thank you for being a monthly donor\.$/i, "Thanks for giving monthly.")
      .replace(/^Your (\$[\d,.]+) a month shows up on our shelves every single month\.$/i, "Your $1 monthly gift stocks our shelves.")
      .replace(/^Your support last year meant so much to the families we serve, and I wanted to reach out personally as December gets busy here\.$/i,
        "Thank you for helping local families last year.")
      .replace(/^If you['’]re able to give again this season, it goes straight to meals for neighbors in Montgomery County\.$/i,
        "Another gift this season would feed Montgomery County neighbors.")
      .replace(/^If you['’]d ever like to see where your gift goes, we['’]d love to show you around the warehouse\.$/i,
        "Would you like a warehouse tour?")
      .replace(/^You['’]ve given your time and your money to the food bank this year, and that['’]s rare\.$/i,
        "You volunteered and donated this year.")
      .replace(/\b(?:in order to|so as to)\b/g, "to")
      .replace(/\bat this point in time\b/g, "now")
      .replace(/\bplease feel free to /g, "please ");
  }

  window.shortenCardDraft = function (body) {
    const segments = Intl.Segmenter && new Intl.Segmenter("en", {granularity:"sentence"});
    const result = body.split("\n").map(line => {
      if (/^(?:hi|hello|dear|warmly|sincerely|regards|best)\b/i.test(line)) return line;
      return Array.from(segments ? segments.segment(line) : [{segment:line}], ({segment}) => {
        const text = segment.trim();
        const short = tighten(text);
        return !short ? "" : short.length < text.length ? segment.replace(text, () => short) : segment;
      }).join("");
    }).join("\n").replace(/\n{3,}/g,"\n\n").trim();
    return result && result.length < body.length ? result : body;
  };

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
