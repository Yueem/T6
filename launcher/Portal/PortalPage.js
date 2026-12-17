"use strict";

const form = document.querySelector(".zhuce form");
const errorSlot = form && form.querySelector(":scope > div");
const message = errorSlot ? errorSlot.textContent.trim() : "";
const incorrect = /帳號|賬號|账号|帐号|密碼|密码/.test(message)
    && /錯誤|错误|不正確|不正确|不對|不对|不存在/.test(message);

chrome.runtime.sendMessage({type: "document", invalid: incorrect}, response => {
    if (chrome.runtime.lastError || !response) return;
    if (response.memberUrl) {
        const link = document.createElement("a");
        link.href = response.memberUrl;
        link.target = "_blank";
        link.rel = "noopener";
        link.textContent = t6Text("開啟啟動器選定的線路 ↗");
        Object.assign(link.style, {
            position: "fixed", right: "18px", bottom: "18px", zIndex: "2147483647",
            padding: "10px 16px", borderRadius: "12px", background: "#0b5b9d",
            color: "white", fontSize: "14px", fontWeight: "bold", textDecoration: "none"
        });
        document.body.appendChild(link);
    }
    if (!response.retry || !errorSlot) return;
    errorSlot.setAttribute("role", "alert");
    errorSlot.textContent = t6Text("帳號或密碼錯誤。請確認大小寫後重新輸入。");
    Object.assign(errorSlot.style, {
        padding: "6px 8px",
        borderRadius: "6px",
        backgroundColor: "#fff0ed",
        color: "#8c261d",
        fontWeight: "bold"
    });
});
