const SYNTHETIC_SUBJECT = "Quick check-in about your monthly support (Synthetic Test)";
const SYNTHETIC_BODY = [
  "Hello [Donor Name],",
  "",
  "Thank you for being part of our monthly donor community. We noticed a recent card issue and wanted to share an easy way to update it when you have a moment.",
  "",
  "Warmly,",
  "Alicia (Synthetic Smoke Test — No Real Donor Data)"
].join("\n");

const statusEl = document.getElementById("status");
const radios = Array.from(document.querySelectorAll('input[name="outlookAccount"]'));
const testOutlookBtn = document.getElementById("test-outlook");
const testGmailBtn = document.getElementById("test-gmail");

function setStatus(text) {
  statusEl.textContent = text;
}

function sendMessage(message) {
  return new Promise((resolve) => {
    chrome.runtime.sendMessage(message, (res) => {
      if (chrome.runtime.lastError) {
        resolve({ ok: false, error: chrome.runtime.lastError.message });
        return;
      }
      resolve(res || { ok: false, error: "No response from extension." });
    });
  });
}

async function init() {
  const res = await sendMessage({ type: "TW20_COMPOSE_PING" });
  const current = res?.outlookAccount === "live" ? "live" : "office";
  for (const radio of radios) {
    radio.checked = radio.value === current;
  }
}

for (const radio of radios) {
  radio.addEventListener("change", async () => {
    if (!radio.checked) return;
    const res = await sendMessage({
      type: "TW20_SET_OUTLOOK_ACCOUNT",
      outlookAccount: radio.value
    });
    if (res?.ok) {
      setStatus(
        radio.value === "live"
          ? "Saved: Outlook.com (Personal)."
          : "Saved: Outlook Web (Work / Microsoft 365)."
      );
    } else {
      setStatus(res?.error || "Could not save setting.");
    }
  });
}

async function runSyntheticTest(provider) {
  setStatus(`Opening ${provider === "outlook" ? "Outlook Web" : "Gmail"} compose...`);
  const res = await sendMessage({
    type: "TW20_OPEN_COMPOSE",
    payload: {
      provider,
      subject: SYNTHETIC_SUBJECT,
      body: SYNTHETIC_BODY
    }
  });
  if (res?.ok) {
    const label = provider === "outlook"
      ? `Outlook Web (${res.outlookAccount})`
      : "Gmail";
    setStatus(`Opened ${label} compose with blank To. Not sent.`);
  } else {
    setStatus(res?.error || "Failed to open compose tab.");
  }
}

testOutlookBtn.addEventListener("click", () => runSyntheticTest("outlook"));
testGmailBtn.addEventListener("click", () => runSyntheticTest("gmail"));

init();
