"use strict";

const form = document.querySelector(".zhuce form");
const errorSlot = form && form.querySelector(":scope > div");
const message = errorSlot ? errorSlot.textContent.trim() : "";
const incorrect = /帳號|賬號|账号|帐号|密碼|密码/.test(message)
    && /錯誤|错误|不正確|不正确|不對|不对|不存在/.test(message);

chrome.runtime.sendMessage({type: "document", invalid: incorrect}, response => {
    if (chrome.runtime.lastError || !response || !response.retry || !errorSlot) return;
    errorSlot.setAttribute("role", "alert");
    errorSlot.textContent = "帳號或密碼錯誤。請確認大小寫後重新輸入。";
    Object.assign(errorSlot.style, {
        padding: "6px 8px",
        borderRadius: "6px",
        backgroundColor: "#fff0ed",
        color: "#8c261d",
        fontWeight: "bold"
    });
});
