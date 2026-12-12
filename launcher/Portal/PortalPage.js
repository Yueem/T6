"use strict";

const form = document.querySelector(".zhuce form");
const account = form && form.querySelector('input[name="username"]');
const password = form && form.querySelector('input[type="password"][name="password"]');
const action = form && new URL(form.action);
const loginForm = Boolean(account && password && form.method.toLowerCase() === "post"
    && action.href === "http://www.zhaijidi.com/index.do");
const errorSlot = form && form.querySelector(":scope > div");
const message = errorSlot ? errorSlot.textContent.trim() : "";
const incorrect = /帳號|賬號|账号|帐号|密碼|密码/.test(message)
    && /錯誤|错误|不正確|不正确|不對|不对|不存在/.test(message);

function showNotice(text) {
    const notice = document.createElement("p");
    notice.textContent = text;
    notice.setAttribute("role", "status");
    notice.style.cssText = "padding: 8px 14px; background: #edf8ff; color: #164066; text-align: center;";
    document.body.prepend(notice);
}

chrome.runtime.sendMessage({type: "document", invalid: incorrect, loginForm}, response => {
    if (chrome.runtime.lastError || !response) return;
    if (response.retry) {
        if (errorSlot) {
            errorSlot.setAttribute("role", "alert");
            errorSlot.textContent = "帳號或密碼錯誤，請重新輸入。";
        }
        if (password) {
            password.value = "";
            password.focus();
        }
        return;
    }
    if (response.manual) {
        showNotice("無法自動完成網站登入。請在官網手動登入；如果已登入其他帳號，請先登出。");
        return;
    }
    if (loginForm && response.login && location.origin === "http://www.zhaijidi.com") {
        account.value = response.login.account;
        password.value = response.login.password;
        // Use the site's own form so its normal redirect and session cookies are kept.
        HTMLFormElement.prototype.submit.call(form);
    }
});
