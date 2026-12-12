// Optional ES module for the hosted page. Loading it never triggers a request.
async function post(path, payload, signal) {
  const response = await fetch(path, {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload), signal
  });
  if (!response.ok) throw new Error(path + ' returned HTTP ' + response.status);
  return response.json();
}

export function rank(request, signal) {
  return post('/api/rank', request, signal);
}

export function draft(profile, recommendation, tone = 'warm', signal) {
  if (!profile.constituentId || profile.constituentId !== recommendation.constituentId ||
      profile.doNotSolicit !== false || profile.hasEmail !== true || recommendation.action !== 'email') {
    throw new Error('Review this record before drafting.');
  }
  // Explicit allowlist. No ID, raw notes, donor history or free-form reason.
  return post('/api/drafts', {
    reasonCode: recommendation.reasonCode, monthlyAmount: profile.monthlyAmount,
    givingHistoryMonths: profile.givingHistoryMonths, daysSinceLastContact: profile.daysSinceLastContact,
    tone
  }, signal);
}

// Project only contract fields. Never forward complete CSV rows to the API.
export function rankingRequest(cons, gifts, contacts, appeals = []) {
  const names = new Map(appeals.map(a => [a.appeal_code, a.appeal_name]));
  const number = v => v ? Number(v) : null;
  const donors = cons.map(c => ({
    constituentId: c.constituent_id, constituentType: c.constituent_type,
    hasEmail: c.has_email === 'yes', hasPhone: c.has_phone === 'yes',
    doNotSolicit: c.do_not_solicit !== 'no', assignedTo: c.assigned_to || null,
    monthlyStatus: c.monthly_status || null, monthlyAmount: number(c.monthly_amount),
    firstGiftDate: c.first_gift_date || null, lastGiftDate: c.last_gift_date || null,
    lastGiftAmount: number(c.last_gift_amount),
    lifetimeGivingSince2024: number(c.lifetime_giving_since_2024),
    gaveFy26: c.gave_fy26 === 'yes', gaveFy27SoFar: c.gave_fy27_so_far === 'yes',
    volunteerHoursLast12Mo: number(c.volunteer_hours_last_12_mo), gifts: [], contacts: []
  }));
  const byId = new Map(donors.map(d => [d.constituentId, d]));
  let asOf = '';
  for (const g of gifts) {
    if (g.gift_date > asOf) asOf = g.gift_date;
    byId.get(g.constituent_id)?.gifts.push({
      giftId: g.gift_id, giftDate: g.gift_date, amount: Number(g.amount),
      paymentMethod: g.payment_method, giftType: g.gift_type,
      appealCode: g.appeal_code || null, appealName: names.get(g.appeal_code) || null
    });
  }
  for (const c of contacts) byId.get(c.constituent_id)?.contacts.push({
    date: c.date, contactType: c.contact_type, outcome: c.outcome, staffRole: c.staff_role
  });
  return {asOf, limit: 20, donors};
}
