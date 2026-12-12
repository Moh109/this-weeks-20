import {
  CONTRACT_VERSION,
  DEFAULT_OUTLOOK_ACCOUNT,
  SUPPORTED_PROVIDERS,
  buildComposeHandoff,
  normalizeOutlookAccount
} from "./compose-url.js";

const STORAGE_KEY_OUTLOOK_ACCOUNT = "outlookAccount";

async function getSavedOutlookAccount() {
  try {
    const stored = await chrome.storage.local.get(STORAGE_KEY_OUTLOOK_ACCOUNT);
    return normalizeOutlookAccount(stored?.[STORAGE_KEY_OUTLOOK_ACCOUNT], DEFAULT_OUTLOOK_ACCOUNT)
      || DEFAULT_OUTLOOK_ACCOUNT;
  } catch {
    return DEFAULT_OUTLOOK_ACCOUNT;
  }
}

async function setSavedOutlookAccount(account) {
  const normalized = normalizeOutlookAccount(account, null);
  if (!normalized) {
    return { ok: false, errorCode: "INVALID_PROVIDER", error: "outlookAccount must be 'office' or 'live'." };
  }
  await chrome.storage.local.set({ [STORAGE_KEY_OUTLOOK_ACCOUNT]: normalized });
  return { ok: true, outlookAccount: normalized };
}

async function handleOpenCompose(payload) {
  const defaultAccount = await getSavedOutlookAccount();
  const built = buildComposeHandoff(payload, defaultAccount);
  if (!built.ok) {
    return built;
  }

  try {
    await chrome.tabs.create({ url: built.url, active: true });
    return {
      ok: true,
      provider: built.provider,
      outlookAccount: built.outlookAccount,
      opened: true,
      recipientBlank: true,
      sent: false
    };
  } catch (err) {
    return {
      ok: false,
      errorCode: "OPEN_FAILED",
      error: err instanceof Error ? err.message : "Could not open compose tab."
    };
  }
}

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (!message || typeof message !== "object") {
    return false;
  }

  if (message.type === "TW20_COMPOSE_PING") {
    getSavedOutlookAccount().then((outlookAccount) => {
      sendResponse({
        ok: true,
        version: CONTRACT_VERSION,
        providers: [...SUPPORTED_PROVIDERS],
        outlookAccount
      });
    });
    return true;
  }

  if (message.type === "TW20_SET_OUTLOOK_ACCOUNT") {
    const extBaseUrl = chrome.runtime.getURL("");
    if (!sender?.url || !sender.url.startsWith(extBaseUrl)) {
      sendResponse({ ok: false, errorCode: "OPEN_FAILED", error: "Only the extension popup can change saved settings." });
      return false;
    }
    setSavedOutlookAccount(message.outlookAccount).then(sendResponse);
    return true;
  }

  if (message.type === "TW20_OPEN_COMPOSE") {
    handleOpenCompose(message.payload).then(sendResponse);
    return true;
  }

  return false;
});
