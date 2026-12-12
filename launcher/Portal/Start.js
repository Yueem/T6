"use strict";

const params = new URLSearchParams(location.search);
const fallback = params.has("fallback");
const value = params.get(fallback ? "fallback" : "line");
const route = value !== null && /^\d+$/.test(value) ? Number(value) : -1;
const status = document.getElementById("status");
const direct = document.getElementById("direct");

async function openPortal() {
    const autofill = location.hash.length > 1;
    let login = null;
    if (autofill) {
        let handoff = "";
        try { handoff = decodeURIComponent(location.hash.slice(1)); } catch (_) { }
        history.replaceState(null, "", location.pathname + location.search);
        if (/^http:\/\/127\.0\.0\.1:\d{1,5}\/[A-F0-9]{64}$/.test(handoff)) {
            const controller = new AbortController();
            const timer = setTimeout(() => controller.abort(), 5000);
            try {
                const response = await fetch(handoff, {cache: "no-store", redirect: "error", signal: controller.signal});
                if (response.ok) login = await response.json();
            } catch (_) {
                // The portal can still be used for manual login.
            } finally {
                clearTimeout(timer);
            }
        }
    }

    chrome.runtime.sendMessage({type: "begin", route, autofill, login}, () => { void chrome.runtime.lastError; });
}

if (!T6_ROUTES[route]) {
    status.textContent = "找不到指定線路，請回到啟動器重新選擇。";
} else {
    direct.href = T6_ROUTES[route];
    direct.hidden = false;
    if (fallback) {
        status.textContent = "網站沒有完成登入。即將開啟所選遊戲線路，請在遊戲內手動輸入帳號和密碼。";
        setTimeout(() => location.replace(T6_ROUTES[route]), 3200);
    } else {
        void openPortal();
    }
}
