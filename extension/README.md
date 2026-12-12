# This Week's 20 — Compose Handoff Chrome Extension (MV3)

Lightweight Chrome Manifest V3 extension that lets Alicia open a pre-filled **Outlook Web** (Microsoft 365 or Outlook.com) or **Gmail** compose window directly from her reviewed draft in **This Week's 20**.

## Safety & privacy guardrails

- **Recipient always blank:** The extension rejects any request containing non-empty `to`, `cc`, `bcc`, `recipient`, or `email` fields and never populates a recipient in the compose URL. Alicia looks up and enters the donor's email in Outlook Web or Gmail.
- **No sending, no mailbox reading, no credentials:** Zero mail host permissions (`outlook.*` / `mail.google.com` are never injected or inspected). The extension only opens an official compose deeplink in a new tab.
- **No automatic "emailed" status:** Returning `opened: true, sent: false` confirms only that the compose tab opened; Alicia confirms sent emails manually in the app.
- **Minimal permissions:** `manifest.json` requests only `["storage"]` (used exclusively to store the `office` vs `live` Outlook Web toggle in the popup — never donor data, subjects, or bodies).

## Install in Chrome (unpacked, ~30 seconds)

1. Open Chrome and go to `chrome://extensions`.
2. Turn on **Developer mode** (top right).
3. Click **Load unpacked** and select this repo's `extension/` folder.
4. Pin **This Week's 20 — Compose Handoff** to the toolbar (optional).
5. Click the extension icon to choose **Work / Microsoft 365 (`outlook.office.com`)** (default) or **Personal Outlook.com (`outlook.live.com`)**.

## Browser handoff contract (`v1`)

The content script runs **only** on the local demo and the team's exact deployment origin:

- `http://localhost/*`
- `http://127.0.0.1/*`
- `https://this-weeks-20.vercel.app/*`

It does **not** request wildcard `https://*.vercel.app/*` access.

### Adding another exact deployment origin

If you host another deployment URL (for example a preview or custom domain), add that exact origin to `extension/manifest.json` under `content_scripts[0].matches`:

```json
"matches": [
  "http://localhost/*",
  "http://127.0.0.1/*",
  "https://this-weeks-20.vercel.app/*",
  "https://your-exact-host.example.com/*"
]
```

Then open `chrome://extensions` and click the **Reload** icon on **This Week's 20 — Compose Handoff**.

### 1. Extension detection

- On load (`document_start`), the extension sets attributes on `document.documentElement`:
  - `data-tw20-compose-ext="1"`
  - `data-tw20-compose-version="1"`
  - `data-tw20-compose-providers="outlook,gmail"`
- It also posts `{ source: "tw20-extension", type: "TW20_COMPOSE_READY", version: 1, providers: ["outlook", "gmail"] }` on `window`.
- Optional active ping via `window.postMessage(..., window.location.origin)`:
  - Request: `{ source: "tw20-app", type: "TW20_COMPOSE_PING", requestId: "<id>" }`
  - Response: `{ source: "tw20-extension", type: "TW20_COMPOSE_PONG", requestId: "<id>", version: 1, providers: ["outlook", "gmail"], outlookAccount: "office" | "live" }`

### 2. Open compose (only on explicit user click)

```js
window.postMessage(
  {
    source: "tw20-app",
    type: "TW20_OPEN_COMPOSE",
    requestId: "req-1",
    provider: "outlook",        // "outlook" | "gmail"
    outlookAccount: "office",   // optional ("office" | "live"); defaults to popup setting
    subject: reviewedSubject,   // required non-empty plain text (<= 255 chars)
    body: reviewedBody          // required non-empty plain text (<= 4000 chars)
  },
  window.location.origin
);
```

Response on `window` (`source: "tw20-extension"`, `type: "TW20_OPEN_COMPOSE_RESULT"`):

- Success:
  ```json
  {
    "source": "tw20-extension",
    "type": "TW20_OPEN_COMPOSE_RESULT",
    "requestId": "req-1",
    "ok": true,
    "provider": "outlook",
    "outlookAccount": "office",
    "opened": true,
    "recipientBlank": true,
    "sent": false
  }
  ```
- Error:
  ```json
  {
    "source": "tw20-extension",
    "type": "TW20_OPEN_COMPOSE_RESULT",
    "requestId": "req-1",
    "ok": false,
    "errorCode": "RECIPIENT_NOT_ALLOWED",
    "error": "Recipient fields are not allowed. Enter the recipient manually in Outlook Web or Gmail."
  }
  ```
  Error codes: `INVALID_PROVIDER`, `EMPTY_SUBJECT`, `EMPTY_BODY`, `TEXT_TOO_LONG`, `RECIPIENT_NOT_ALLOWED`, `OPEN_FAILED`.

## Smoke tests (synthetic data only)

### Automated unit tests (zero dependencies, Node 18+)

```bash
node --test extension/test/unit.test.mjs
```

### Automated Chrome MV3 extension smoke test (Playwright + Chrome)

Loads `extension/` unpacked in Chrome, serves `extension/test/smoke.html` on `127.0.0.1`, verifies DOM detection, `PING`/`PONG`, recipient-field rejection, Outlook Web compose tab creation, and Gmail compose tab creation with invented data only:

```bash
node extension/test/chrome-smoke.mjs
```

*(If `playwright` is installed outside this repo, pass `PLAYWRIGHT_PATH=/path/to/node_modules/playwright` or `NODE_PATH=/path/to/node_modules`.)*

### Manual smoke test in Chrome

1. Click the extension toolbar icon and click **Test Outlook Web** or **Test Gmail** (uses invented sample text only).
2. Confirm a compose window opens with **To** blank, the synthetic subject and body populated, and nothing sent.
3. Or serve `extension/test/smoke.html` on `http://127.0.0.1` to test the full `window.postMessage` bridge and recipient-rejection guardrail.
