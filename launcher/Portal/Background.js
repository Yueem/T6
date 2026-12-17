"use strict";

const portal = "http://www.zhaijidi.com";
const portalRequests = {urls: [portal + "/*"], types: ["main_frame"]};
const flows = new Map();

function setStage(tabId, flow, stage, timeoutMs) {
    clearTimeout(flow.timer);
    flow.stage = stage;
    flow.timer = timeoutMs === undefined ? undefined : setTimeout(() => finish(tabId, "timeout"), timeoutMs);
}

function finish(tabId, reason) {
    const flow = flows.get(tabId);
    if (!flow) return;
    clearTimeout(flow.timer);
    flows.delete(tabId);
    if (reason) {
        const url = chrome.runtime.getURL("Start.html") + "?fallback=" + flow.route + "&reason=" + reason;
        chrome.tabs.update(tabId, {url}, () => { void chrome.runtime.lastError; });
        return;
    }

    function report(opened) {
        const save = flow.remember && flow.originalPost && flow.didSubmit && flow.memberResponse;
        fetch(flow.origin + "/result/" + flow.token, {method: "POST", credentials: "omit",
            headers: {"X-T6-Login": flow.token, "X-T6-Opened": opened ? "yes" : "no", "X-T6-Save": save ? "yes" : "no"}})
            .catch(() => {});
    }

    const url = T6_ROUTES[flow.route].member;
    chrome.tabs.create({url, windowId: flow.windowId, openerTabId: tabId, active: true}, tab => {
        if (chrome.runtime.lastError || !tab) {
            chrome.tabs.create({url, windowId: flow.windowId, active: true},
                retry => report(!chrome.runtime.lastError && !!retry));
        } else {
            report(true);
        }
    });
}

chrome.runtime.onMessage.addListener((message, sender, reply) => {
    const tabId = sender.tab && sender.tab.id;
    if (tabId === undefined || sender.frameId !== 0 || !sender.url || !message) return;
    const from = new URL(sender.url);

    if (message.type === "bootstrap") {
        const match = /^\/start\/([A-F0-9]{64})$/.exec(from.pathname);
        if (from.protocol !== "http:" || from.hostname !== "127.0.0.1" || !from.port || !match
            || !Number.isInteger(message.route) || !T6_ROUTES[message.route] || flows.has(tabId)) return;
        const flow = {route: message.route, windowId: sender.tab.windowId,
            memberResponse: false, didSubmit: false, originalPost: false,
            origin: from.origin, token: match[1],
            remember: message.remember === true};
        flows.set(tabId, flow);
        setStage(tabId, flow, "filling", 30000);
        return;
    }

    const flow = flows.get(tabId);
    if (!flow || from.origin !== portal || message.type !== "document") return;
    if (from.pathname === "/user/index.do") {
        // The login tab has committed the member document. A cached or redirected load
        // can omit a webRequest event on older Chromium builds.
        flow.windowId = sender.tab.windowId;
        reply({memberUrl: T6_ROUTES[flow.route].member});
        finish(tabId);
    } else if (from.pathname === "/" || from.pathname === "/index.do") {
        if (flow.stage === "submitted" && message.invalid === true) {
            flow.originalPost = false;
            setStage(tabId, flow, "waiting");
            reply({retry: true});
        }
    }
});

chrome.webRequest.onBeforeRequest.addListener(details => {
    const flow = flows.get(details.tabId);
    if (!flow) return;
    flow.memberResponse = false;
    if (details.method === "POST" && new URL(details.url).pathname === "/index.do") {
        if (flow.didSubmit)
            flow.originalPost = false;
        else
            flow.originalPost = details.initiator === flow.origin;
        flow.didSubmit = true;
        setStage(details.tabId, flow, "submitted", 35000);
    }
}, portalRequests);

chrome.webRequest.onHeadersReceived.addListener(details => {
    const flow = flows.get(details.tabId);
    if (!flow) return;
    if ((flow.stage === "filling" || flow.stage === "submitted") &&
        (details.statusCode >= 500 || details.statusCode === 408 || details.statusCode === 429)) {
        const reason = details.statusCode === 408 ? "timeout"
            : details.statusCode === 429 ? "busy" : "server";
        finish(details.tabId, reason);
        return;
    }
    if ((details.statusCode >= 200 && details.statusCode < 300 || details.statusCode === 304) &&
        new URL(details.url).pathname === "/user/index.do") {
        flow.memberResponse = true;
    }
}, portalRequests);

chrome.webRequest.onErrorOccurred.addListener(details => {
    const flow = flows.get(details.tabId);
    if (flow && (flow.stage === "filling" || flow.stage === "submitted") && details.error !== "net::ERR_ABORTED")
        finish(details.tabId, "network");
}, portalRequests);

chrome.tabs.onRemoved.addListener(tabId => {
    const flow = flows.get(tabId);
    if (!flow) return;
    clearTimeout(flow.timer);
    flows.delete(tabId);
});
