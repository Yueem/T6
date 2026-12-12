"use strict";

const portal = "http://www.zhaijidi.com";
const portalRequests = {urls: [portal + "/*"], types: ["main_frame"]};
const flows = new Map();

function setStage(tabId, flow, stage, timeoutMs) {
    clearTimeout(flow.timer);
    flow.stage = stage;
    flow.timer = timeoutMs === undefined ? undefined : setTimeout(() => finish(tabId, true), timeoutMs);
}

function finish(tabId, useFallback) {
    const flow = flows.get(tabId);
    if (!flow) return;
    clearTimeout(flow.timer);
    flows.delete(tabId);
    const url = useFallback
        ? chrome.runtime.getURL("Start.html") + "?fallback=" + flow.route
        : T6_ROUTES[flow.route];
    chrome.tabs.update(tabId, {url}, () => { void chrome.runtime.lastError; });
}

function completeMemberPage(tabId, flow) {
    if (flow.memberResponse && flow.memberDocument && (!flow.mustSubmit || flow.didSubmit)) finish(tabId, false);
}

async function begin(tabId, route, endpoint) {
    const flow = {route, memberResponse: false, memberDocument: false, mustSubmit: true, didSubmit: false};
    flows.set(tabId, flow);
    try {
        const response = await fetch(endpoint, {method: "POST", cache: "no-store", redirect: "error"});
        if (!response.ok) return;
        const login = await response.json();
        if (typeof login.account !== "string" || typeof login.password !== "string"
            || login.account.length === 0 || login.account.length > 256
            || login.password.length === 0 || login.password.length > 256) return;
        if (flows.get(tabId) !== flow) return;
        flow.login = login;
    } catch (_) {
        return; // The startup page opens the public login form automatically.
    } finally {
        if (!flow.login && flows.get(tabId) === flow)
            flows.delete(tabId);
    }

    setStage(tabId, flow, "loading", 15000);
    chrome.tabs.update(tabId, {url: portal + "/"}, () => { void chrome.runtime.lastError; });
}

chrome.runtime.onMessage.addListener((message, sender, reply) => {
    const tabId = sender.tab && sender.tab.id;
    if (tabId === undefined || sender.frameId !== 0 || !sender.url || !message) return;
    const from = new URL(sender.url);

    if (message.type === "bootstrap") {
        const match = /^\/start\/([A-F0-9]{64})$/.exec(from.pathname);
        if (from.protocol !== "http:" || from.hostname !== "127.0.0.1" || !from.port || !match
            || !Number.isInteger(message.route) || !T6_ROUTES[message.route] || flows.has(tabId)) return;
        void begin(tabId, message.route, from.origin + "/" + match[1]);
        return;
    }

    const flow = flows.get(tabId);
    if (!flow || from.origin !== portal || message.type !== "document") return;
    if (from.pathname === "/user/index.do") {
        if (flow.mustSubmit && !flow.didSubmit) {
            flow.login = null;
            setStage(tabId, flow, "waiting");
            reply({manual: true});
            return;
        }
        flow.memberDocument = true;
        completeMemberPage(tabId, flow);
    } else if (from.pathname === "/" || from.pathname === "/index.do") {
        if (flow.stage === "loading") {
            setStage(tabId, flow, "waiting");
            if (flow.mustSubmit && (!flow.login || message.loginForm !== true)) {
                flow.login = null;
                reply({manual: true});
                return;
            }
        }
        if (flow.stage === "submitted" && message.invalid === true) {
            setStage(tabId, flow, "waiting");
            reply({retry: true});
        } else if (flow.stage === "waiting" && flow.login && message.loginForm === true) {
            const login = flow.login;
            flow.login = null;
            setStage(tabId, flow, "filling", 15000);
            reply({login});
        }
    }
});

chrome.webRequest.onBeforeRequest.addListener(details => {
    const flow = flows.get(details.tabId);
    if (!flow) return;
    flow.memberResponse = false;
    flow.memberDocument = false;
    if (details.method === "POST" && new URL(details.url).pathname === "/index.do") {
        flow.didSubmit = true;
        setStage(details.tabId, flow, "submitted", 20000);
    }
}, portalRequests);

chrome.webRequest.onHeadersReceived.addListener(details => {
    const flow = flows.get(details.tabId);
    if (!flow) return;
    if ((flow.stage === "loading" || flow.stage === "submitted") &&
        (details.statusCode >= 500 || details.statusCode === 408 || details.statusCode === 429)) {
        finish(details.tabId, true);
        return;
    }
    if ((details.statusCode >= 200 && details.statusCode < 300 || details.statusCode === 304) &&
        new URL(details.url).pathname === "/user/index.do") {
        flow.memberResponse = true;
        completeMemberPage(details.tabId, flow);
    }
}, portalRequests);

chrome.webRequest.onErrorOccurred.addListener(details => {
    const flow = flows.get(details.tabId);
    if (flow && (flow.stage === "loading" || flow.stage === "submitted") && details.error !== "net::ERR_ABORTED")
        finish(details.tabId, true);
}, portalRequests);

chrome.tabs.onRemoved.addListener(tabId => {
    const flow = flows.get(tabId);
    if (!flow) return;
    clearTimeout(flow.timer);
    flows.delete(tabId);
});
