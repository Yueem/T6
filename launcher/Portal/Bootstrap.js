"use strict";

const bridge = document.getElementById("t6-login-bridge");
const route = bridge && bridge.getAttribute("data-route");
if (route !== null && /^\d+$/.test(route) && /^\/start\/[A-F0-9]{64}$/.test(location.pathname))
    chrome.runtime.sendMessage({type: "bootstrap", route: Number(route), remember: bridge.dataset.remember === "yes"},
        () => { void chrome.runtime.lastError; });
