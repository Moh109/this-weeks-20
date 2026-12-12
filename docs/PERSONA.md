# Persona: Alicia, Donor Relations Coordinator

> Prototype persona. The brief names the role, not the person, so "Alicia" is invented. Check it with the MCFB fellows (Jacob Rosenberg, Francisco Zhou).

## Who Alicia is

- **Role:** Part-time Donor Relations Coordinator, Montgomery County Food Bank
- **Schedule:** Tuesday to Thursday only. Away Friday to Monday.
- **Age / experience:** 46, three years in donor relations
- **Disposition:** Warm on the phone and careful about privacy. Would rather make one good call than send five generic emails.
- **Tools Alicia knows:** Raiser's Edge (looks donors up, logs contacts), Excel (sorts and filters all day), Outlook, a desk phone. Uses Claude now and then to polish emails.
- **Tools Alicia doesn't use:** Notion, Loop and other "techie" tools. Anything new has to feel like a spreadsheet or an inbox.
- **Device:** Desktop at the office. The tool is desktop-first and still works on a phone.

## The big moment: Tuesday morning

Alicia gets back to the desk after four days away and wonders:

- What changed since Thursday? New gifts, failed cards, anything urgent?
- Did someone already follow up with this donor while I was out?
- Where do I start?

## Pain points

- Lists arrive in pieces: scheduled emails, hand-pulled Raiser's Edge queries.
- No single view of who to contact this week, and why.
- Hard to tell if a donor was already contacted by someone else.
- Writing each email from scratch takes time Alicia doesn't have in December.
- At Thursday's end, nothing says what's done and what needs a callback next week.

## Needs

1. One prioritized list for the week, split across Tue, Wed and Thu.
2. For each donor: the reason, **last contact and latest gifts side by side, with dates.**
3. A ready **email draft** in Alicia's style, and the choice to email or call. Email first, call to follow up, or the other way round. Alicia decides.
4. Simple actions on each row: **act** (email or call), **defer**, **correct** the suggestion, **mark done**, add a note.
5. A **Thursday handoff**: what's done, what's waiting, and who needs a callback.
6. **Export** to Excel or CSV, and a reminder to log each contact in Raiser's Edge.

## What makes Alicia trust it

- The recommendation shows its evidence: last contact and latest gifts, with dates.
- Alicia can override it. Nothing is sent or logged automatically.
- Donor names never go to the AI. Alicia looks names up in Raiser's Edge by ID.

## Business requirements (from the food bank's rules)

- Input: Raiser's Edge exports (donors, gifts, contact log, appeals). No live connection.
- Nothing writes back into Raiser's Edge. A person logs every contact.
- IDs and numbers only; no names, addresses or contact details in the tool or in Claude.
- Skip do-not-solicit donors for any ask. Thank-yous are fine.
- Owner: Donor Relations Coordinator. Secondary viewer: Director of Development (progress charts).

## What the prototype must prove

Can Alicia come back after an interruption, see the last contact for a donor, and decide the next step **without opening another report?**

## Secondary user: Director of Development

- Wants a weekly progress view: contacts made, failed cards fixed, lapsed donors who gave again, dollars recovered.
- Charts are secondary to Alicia's work list.
