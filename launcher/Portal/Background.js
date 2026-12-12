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
    if (useFallback) {
        const url = chrome.runtime.getURL("Start.html") + "?fallback=" + flow.route;
        chrome.tabs.update(tabId, {url}, () => { void chrome.runtime.lastError; });
        return;
    }

    chrome.tabs.create({
        url: T6_ROUTES[flow.route].member,
        windowId: flow.windowId,
        openerTabId: tabId,
        active: true
    }, () => { void chrome.runtime.lastError; });
}

function completeMemberPage(tabId, flow) {
    if (flow.memberResponse && flow.memberDocument && flow.didSubmit) finish(tabId, false);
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
            memberResponse: false, memberDocument: false, didSubmit: false};
        flows.set(tabId, flow);
        setStage(tabId, flow, "filling", 15000);
        return;
    }

    const flow = flows.get(tabId);
    if (!flow || from.origin !== portal || message.type !== "document") return;
    if (from.pathname === "/user/index.do") {
        if (!flow.didSubmit) return;
        flow.memberDocument = true;
        completeMemberPage(tabId, flow);
    } else if (from.pathname === "/" || from.pathname === "/index.do") {
        if (flow.stage === "submitted" && message.invalid === true) {
            setStage(tabId, flow, "waiting");
            reply({retry: true});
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
    if ((flow.stage === "filling" || flow.stage === "submitted") &&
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
    if (flow && (flow.stage === "filling" || flow.stage === "submitted") && details.error !== "net::ERR_ABORTED")
        finish(details.tabId, true);
}, portalRequests);

chrome.tabs.onRemoved.addListener(tabId => {
    const flow = flows.get(tabId);
    if (!flow) return;
    clearTimeout(flow.timer);
    flows.delete(tabId);
});
