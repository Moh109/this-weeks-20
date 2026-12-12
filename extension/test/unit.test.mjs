import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

import {
  buildComposeHandoff,
  MAX_BODY_LENGTH,
  MAX_SUBJECT_LENGTH
} from "../compose-url.js";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const EXT_DIR = path.resolve(__dirname, "..");

const SYNTHETIC_SUBJECT = "Checking in on your monthly support (Synthetic #104)";
const SYNTHETIC_BODY = "Hello [Donor Name],\n\nThank you for supporting our synthetic food bank demo.\n\nWarmly,\nAlicia";

test("builds Outlook Web (Microsoft 365) deeplink with blank recipient", () => {
  const res = buildComposeHandoff({
    provider: "outlook",
    subject: SYNTHETIC_SUBJECT,
    body: SYNTHETIC_BODY
  });

  assert.equal(res.ok, true);
  assert.equal(res.provider, "outlook");
  assert.equal(res.outlookAccount, "office");

  const parsed = new URL(res.url);
  assert.equal(parsed.origin, "https://outlook.office.com");
  assert.equal(parsed.pathname, "/mail/deeplink/compose");
  assert.equal(parsed.searchParams.get("subject"), SYNTHETIC_SUBJECT);
  assert.equal(parsed.searchParams.get("body"), SYNTHETIC_BODY);
  assert.equal(parsed.searchParams.has("to"), false);
  assert.equal(parsed.searchParams.has("cc"), false);
  assert.equal(parsed.searchParams.has("bcc"), false);
  assert.equal(res.url.includes("+"), false, "Uses %20 instead of + for spaces");
});

test("builds Outlook.com (Personal) deeplink when outlookAccount is live", () => {
  const res = buildComposeHandoff({
    provider: "outlook",
    outlookAccount: "live",
    subject: SYNTHETIC_SUBJECT,
    body: SYNTHETIC_BODY
  });

  assert.equal(res.ok, true);
  assert.equal(res.outlookAccount, "live");
  const parsed = new URL(res.url);
  assert.equal(parsed.origin, "https://outlook.live.com");
  assert.equal(parsed.pathname, "/mail/0/deeplink/compose");
  assert.equal(parsed.searchParams.get("subject"), SYNTHETIC_SUBJECT);
  assert.equal(parsed.searchParams.get("body"), SYNTHETIC_BODY);
  assert.equal(parsed.searchParams.has("to"), false);
});

test("builds Gmail compose URL with blank recipient", () => {
  const res = buildComposeHandoff({
    provider: "gmail",
    subject: SYNTHETIC_SUBJECT,
    body: SYNTHETIC_BODY
  });

  assert.equal(res.ok, true);
  assert.equal(res.provider, "gmail");
  assert.equal(res.outlookAccount, null);

  const parsed = new URL(res.url);
  assert.equal(parsed.origin, "https://mail.google.com");
  assert.equal(parsed.pathname, "/mail/");
  assert.equal(parsed.searchParams.get("view"), "cm");
  assert.equal(parsed.searchParams.get("fs"), "1");
  assert.equal(parsed.searchParams.get("su"), SYNTHETIC_SUBJECT);
  assert.equal(parsed.searchParams.get("body"), SYNTHETIC_BODY);
  assert.equal(parsed.searchParams.has("to"), false);
  assert.equal(parsed.searchParams.has("cc"), false);
  assert.equal(parsed.searchParams.has("bcc"), false);
});

test("rejects any non-empty recipient field (to, cc, bcc, recipient, email)", () => {
  for (const field of ["to", "cc", "bcc", "recipient", "email"]) {
    const res = buildComposeHandoff({
      provider: "outlook",
      [field]: "donor@example.invalid",
      subject: SYNTHETIC_SUBJECT,
      body: SYNTHETIC_BODY
    });
    assert.equal(res.ok, false, `Expected rejection for field '${field}'`);
    assert.equal(res.errorCode, "RECIPIENT_NOT_ALLOWED");
  }
});

test("allows explicitly empty recipient strings without populating URL", () => {
  const res = buildComposeHandoff({
    provider: "outlook",
    to: "",
    subject: SYNTHETIC_SUBJECT,
    body: SYNTHETIC_BODY
  });
  assert.equal(res.ok, true);
  assert.equal(new URL(res.url).searchParams.has("to"), false);
});

test("rejects invalid provider, empty subject, empty body, and oversized text", () => {
  assert.equal(
    buildComposeHandoff({ provider: "yahoo", subject: "Hi", body: "Hello" }).errorCode,
    "INVALID_PROVIDER"
  );
  assert.equal(
    buildComposeHandoff({ provider: "outlook", subject: "   ", body: "Hello" }).errorCode,
    "EMPTY_SUBJECT"
  );
  assert.equal(
    buildComposeHandoff({ provider: "gmail", subject: "Hi", body: "  \n " }).errorCode,
    "EMPTY_BODY"
  );
  assert.equal(
    buildComposeHandoff({ provider: "outlook", subject: "a".repeat(MAX_SUBJECT_LENGTH + 1), body: "Hello" }).errorCode,
    "TEXT_TOO_LONG"
  );
  assert.equal(
    buildComposeHandoff({ provider: "outlook", subject: "Hi", body: "a".repeat(MAX_BODY_LENGTH + 1) }).errorCode,
    "TEXT_TOO_LONG"
  );
});

test("normalizes CRLF newlines and flattens subject newlines", () => {
  const res = buildComposeHandoff({
    provider: "outlook",
    subject: "Line 1\r\nLine 2",
    body: "Para 1\r\n\r\nPara 2"
  });
  assert.equal(res.ok, true);
  const parsed = new URL(res.url);
  assert.equal(parsed.searchParams.get("subject"), "Line 1 Line 2");
  assert.equal(parsed.searchParams.get("body"), "Para 1\n\nPara 2");
});

test("manifest.json enforces Manifest V3 and minimal permissions", () => {
  const manifest = JSON.parse(fs.readFileSync(path.join(EXT_DIR, "manifest.json"), "utf8"));
  assert.equal(manifest.manifest_version, 3);
  assert.deepEqual(manifest.permissions, ["storage"]);
  assert.equal(manifest.host_permissions, undefined);
  assert.equal(manifest.content_scripts.length, 1);

  const matches = manifest.content_scripts[0].matches;
  assert.deepEqual(matches, [
    "http://localhost/*",
    "http://127.0.0.1/*",
    "https://this-weeks-20.vercel.app/*"
  ]);
  for (const m of matches) {
    assert.equal(m.includes("outlook"), false, "Must not inject into Outlook");
    assert.equal(m.includes("google.com"), false, "Must not inject into Gmail");
    assert.equal(m.includes("*.vercel.app"), false, "Must not grant wildcard Vercel access");
    assert.notEqual(m, "<all_urls>", "Must not request <all_urls>");
  }

  for (const iconPath of Object.values(manifest.icons)) {
    assert.equal(fs.existsSync(path.join(EXT_DIR, iconPath)), true, `Missing ${iconPath}`);
  }
});
