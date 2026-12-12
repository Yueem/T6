"use strict";

const params = new URLSearchParams(location.search);
const fallback = params.has("fallback");
const value = params.get(fallback ? "fallback" : "line");
const route = value !== null && /^\d+$/.test(value) ? Number(value) : -1;
const status = document.getElementById("status");
const direct = document.getElementById("direct");

if (!T6_ROUTES[route]) {
    status.textContent = "找不到指定線路，請回到啟動器重新選擇。";
} else {
    direct.href = T6_ROUTES[route];
    direct.hidden = false;
    if (fallback) {
        status.textContent = "網站沒有完成登入。即將開啟所選遊戲線路，請在遊戲內手動輸入帳號和密碼。";
        setTimeout(() => location.replace(T6_ROUTES[route]), 3200);
    } else {
        chrome.runtime.sendMessage({type: "begin", route}, () => { void chrome.runtime.lastError; });
    }
}
