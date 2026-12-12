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
