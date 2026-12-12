export const CONTRACT_VERSION = 1;
export const SUPPORTED_PROVIDERS = Object.freeze(["outlook", "gmail"]);
export const SUPPORTED_OUTLOOK_ACCOUNTS = Object.freeze(["office", "live"]);
export const DEFAULT_OUTLOOK_ACCOUNT = "office";

export const MAX_SUBJECT_LENGTH = 255;
export const MAX_BODY_LENGTH = 4000;
export const MAX_URL_LENGTH = 7500;

const FORBIDDEN_RECIPIENT_KEYS = Object.freeze([
  "to",
  "cc",
  "bcc",
  "recipient",
  "recipients",
  "email",
  "toEmail"
]);

const CONTROL_CHARS_RE = /[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F]/g;

function normalizeText(value) {
  return value.replace(/\r\n?/g, "\n").replace(CONTROL_CHARS_RE, "");
}

function hasForbiddenRecipient(payload) {
  for (const key of FORBIDDEN_RECIPIENT_KEYS) {
    if (!Object.prototype.hasOwnProperty.call(payload, key)) continue;
    const value = payload[key];
    if (typeof value === "string" && value.trim().length > 0) return true;
    if (Array.isArray(value) && value.some((v) => String(v ?? "").trim().length > 0)) return true;
    if (value && typeof value === "object" && !Array.isArray(value)) return true;
  }
  return false;
}

export function normalizeOutlookAccount(value, fallback = DEFAULT_OUTLOOK_ACCOUNT) {
  if (value === undefined || value === null || value === "") {
    return SUPPORTED_OUTLOOK_ACCOUNTS.includes(fallback) ? fallback : DEFAULT_OUTLOOK_ACCOUNT;
  }
  if (typeof value !== "string") return null;
  const normalized = value.trim().toLowerCase();
  return SUPPORTED_OUTLOOK_ACCOUNTS.includes(normalized) ? normalized : null;
}

/**
 * Validates a compose handoff payload and builds a safe compose deeplink URL.
 * Always leaves recipient blank (never includes to/cc/bcc).
 */
export function buildComposeHandoff(rawPayload, defaultOutlookAccount = DEFAULT_OUTLOOK_ACCOUNT) {
  if (!rawPayload || typeof rawPayload !== "object") {
    return { ok: false, errorCode: "EMPTY_SUBJECT", error: "Missing compose payload." };
  }

  if (hasForbiddenRecipient(rawPayload)) {
    return {
      ok: false,
      errorCode: "RECIPIENT_NOT_ALLOWED",
      error: "Recipient fields are not allowed. Enter the recipient manually in Outlook Web or Gmail."
    };
  }

  const provider = typeof rawPayload.provider === "string"
    ? rawPayload.provider.trim().toLowerCase()
    : "";

  if (!SUPPORTED_PROVIDERS.includes(provider)) {
    return {
      ok: false,
      errorCode: "INVALID_PROVIDER",
      error: "Provider must be 'outlook' or 'gmail'."
    };
  }

  const outlookAccount = provider === "outlook"
    ? normalizeOutlookAccount(rawPayload.outlookAccount, defaultOutlookAccount)
    : null;

  if (provider === "outlook" && !outlookAccount) {
    return {
      ok: false,
      errorCode: "INVALID_PROVIDER",
      error: "outlookAccount must be 'office' or 'live'."
    };
  }

  if (typeof rawPayload.subject !== "string") {
    return { ok: false, errorCode: "EMPTY_SUBJECT", error: "Subject must be a non-empty string." };
  }
  const subject = normalizeText(rawPayload.subject).replace(/\n+/g, " ").trim();
  if (!subject) {
    return { ok: false, errorCode: "EMPTY_SUBJECT", error: "Subject cannot be empty." };
  }
  if (subject.length > MAX_SUBJECT_LENGTH) {
    return {
      ok: false,
      errorCode: "TEXT_TOO_LONG",
      error: `Subject exceeds ${MAX_SUBJECT_LENGTH} characters.`
    };
  }

  if (typeof rawPayload.body !== "string") {
    return { ok: false, errorCode: "EMPTY_BODY", error: "Body must be a non-empty string." };
  }
  const body = normalizeText(rawPayload.body).trim();
  if (!body) {
    return { ok: false, errorCode: "EMPTY_BODY", error: "Body cannot be empty." };
  }
  if (body.length > MAX_BODY_LENGTH) {
    return {
      ok: false,
      errorCode: "TEXT_TOO_LONG",
      error: `Body exceeds ${MAX_BODY_LENGTH} characters.`
    };
  }

  const encodedSubject = encodeURIComponent(subject);
  const encodedBody = encodeURIComponent(body);

  let url;
  if (provider === "outlook") {
    const base = outlookAccount === "live"
      ? "https://outlook.live.com/mail/0/deeplink/compose"
      : "https://outlook.office.com/mail/deeplink/compose";
    url = `${base}?subject=${encodedSubject}&body=${encodedBody}`;
  } else {
    url = `https://mail.google.com/mail/?view=cm&fs=1&su=${encodedSubject}&body=${encodedBody}`;
  }

  if (url.length > MAX_URL_LENGTH) {
    return {
      ok: false,
      errorCode: "TEXT_TOO_LONG",
      error: "Encoded compose URL exceeds safe browser length. Shorten the draft before opening compose."
    };
  }

  return {
    ok: true,
    provider,
    outlookAccount,
    url
  };
}
