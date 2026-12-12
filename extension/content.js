(() => {
  "use strict";

  const APP_SOURCE = "tw20-app";
  const EXT_SOURCE = "tw20-extension";
  const VERSION = 1;
  const PROVIDERS = ["outlook", "gmail"];

  const root = document.documentElement;
  if (root) {
    root.dataset.tw20ComposeExt = "1";
    root.dataset.tw20ComposeVersion = String(VERSION);
    root.dataset.tw20ComposeProviders = PROVIDERS.join(",");
  }

  function postToPage(payload) {
    const targetOrigin = window.location.origin && window.location.origin !== "null"
      ? window.location.origin
      : "*";
    window.postMessage({ source: EXT_SOURCE, ...payload }, targetOrigin);
  }

  function sendToBackground(message, onDone) {
    try {
      chrome.runtime.sendMessage(message, (response) => {
        if (chrome.runtime.lastError) {
          onDone({
            ok: false,
            errorCode: "OPEN_FAILED",
            error: chrome.runtime.lastError.message || "Extension background worker unavailable."
          });
          return;
        }
        onDone(response || {
          ok: false,
          errorCode: "OPEN_FAILED",
          error: "Empty response from extension."
        });
      });
    } catch (err) {
      onDone({
        ok: false,
        errorCode: "OPEN_FAILED",
        error: err instanceof Error ? err.message : "Extension messaging failed."
      });
    }
  }

  window.addEventListener("message", (event) => {
    if (event.source !== window) return;
    if (event.origin !== window.location.origin) return;

    const data = event.data;
    if (!data || typeof data !== "object" || data.source !== APP_SOURCE) return;

    const requestId = typeof data.requestId === "string" || typeof data.requestId === "number"
      ? String(data.requestId)
      : "";

    if (data.type === "TW20_COMPOSE_PING") {
      sendToBackground({ type: "TW20_COMPOSE_PING" }, (res) => {
        postToPage({
          type: "TW20_COMPOSE_PONG",
          requestId,
          version: res.version ?? VERSION,
          providers: Array.isArray(res.providers) ? res.providers : PROVIDERS,
          outlookAccount: res.outlookAccount || "office"
        });
      });
      return;
    }

    if (data.type === "TW20_OPEN_COMPOSE") {
      const payload = {
        provider: data.provider,
        outlookAccount: data.outlookAccount,
        subject: data.subject,
        body: data.body
      };

      // Forward any forbidden recipient keys verbatim so the background worker explicitly rejects them.
      for (const key of ["to", "cc", "bcc", "recipient", "recipients", "email", "toEmail"]) {
        if (Object.prototype.hasOwnProperty.call(data, key)) {
          payload[key] = data[key];
        }
      }

      sendToBackground({ type: "TW20_OPEN_COMPOSE", payload }, (res) => {
        if (res && res.ok) {
          postToPage({
            type: "TW20_OPEN_COMPOSE_RESULT",
            requestId,
            ok: true,
            provider: res.provider,
            outlookAccount: res.outlookAccount ?? null,
            opened: true,
            recipientBlank: true,
            sent: false
          });
        } else {
          postToPage({
            type: "TW20_OPEN_COMPOSE_RESULT",
            requestId,
            ok: false,
            errorCode: (res && res.errorCode) || "OPEN_FAILED",
            error: (res && res.error) || "Could not open compose window."
          });
        }
      });
    }
  });

  postToPage({
    type: "TW20_COMPOSE_READY",
    version: VERSION,
    providers: PROVIDERS
  });
})();
