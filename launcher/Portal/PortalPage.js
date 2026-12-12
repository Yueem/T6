"use strict";

const errorSlot = document.querySelector(".zhuce form > div");
const message = errorSlot ? errorSlot.textContent.trim() : "";
const incorrect = /帳號|賬號|账号|帐号|密碼|密码/.test(message)
    && /錯誤|错误|不正確|不正确|不對|不对|不存在/.test(message);

// Inspect the public error message only. The portal owns its form and passwords.
chrome.runtime.sendMessage({type: "document", invalid: incorrect}, response => {
    if (chrome.runtime.lastError || !response || !response.retry || !errorSlot) return;
    errorSlot.setAttribute("role", "alert");
    errorSlot.textContent = "帳號或密碼錯誤，請重新輸入。";
});
