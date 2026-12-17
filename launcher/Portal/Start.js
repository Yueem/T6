"use strict";

const params = new URLSearchParams(location.search);
const value = params.get("fallback");
const route = value !== null && /^\d+$/.test(value) ? Number(value) : -1;
const status = document.getElementById("status");
const direct = document.getElementById("direct");
const progress = document.getElementById("progress");
const title = document.getElementById("title");
document.documentElement.lang = T6_LANGUAGE;
document.title = t6Text(document.title);
title.textContent = t6Text(title.textContent);
direct.textContent = t6Text(direct.textContent);
progress.setAttribute("aria-label", t6Text(progress.getAttribute("aria-label")));
const redirectDelay = 3200;
const messages = new Map([
    ["network", "無法連上官網。"],
    ["server", "官網伺服器暫時發生錯誤。"],
    ["busy", "官網目前忙碌。"],
    ["timeout", "官網未在時間內完成登入。"]
]);

if (!T6_ROUTES[route]) {
    status.textContent = t6Text("找不到指定線路，請回到啟動器重新選擇。");
} else {
    direct.href = T6_ROUTES[route].direct;
    direct.hidden = false;
    const reason = messages.get(params.get("reason")) || "網站沒有完成登入。";
    status.textContent = t6Text(reason) + t6Text("即將開啟所選線路，請在遊戲內手動登入。");
    progress.style.setProperty("--prepare-time", redirectDelay + "ms");
    progress.hidden = false;
    setTimeout(() => location.replace(T6_ROUTES[route].direct), redirectDelay);
}
