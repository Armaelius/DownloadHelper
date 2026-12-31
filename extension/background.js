importScripts('cookie-format.js');

const FILE_NAME = 'DownloadHelper-Integration/login.txt';
const ALARM_NAME = 'dh-login-sync';
const SYNC_PERIOD_MINUTES = 5;
const MIN_AUTO_WRITE_INTERVAL_MS = 5 * 60 * 1000;
const NATIVE_HOST = 'com.armael.downloadhelper';
let inFlight = null;
let pendingReason = null;
let debounceTimer = null;

function collectCookies() {
  let chain = Promise.resolve([]);
  DHIntegration.SITES.forEach(site => {
    site.domains.forEach(domain => {
      chain = chain.then(async all => {
        try {
          const list = await chrome.cookies.getAll({ domain });
          if (list && list.length) all.push.apply(all, list);
        } catch (e) {
        }
        return all;
      });
    });
  });
  return chain;
}

function toBase64(text) {
  const bytes = new TextEncoder().encode(text);
  let binary = '';
  const chunk = 0x8000;
  for (let i = 0; i < bytes.length; i += chunk) {
    binary += String.fromCharCode.apply(null, bytes.subarray(i, i + chunk));
  }
  return btoa(binary);
}

async function sha256Hex(text) {
  const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return Array.from(new Uint8Array(digest), byte => byte.toString(16).padStart(2, '0')).join('');
}

function sendToHost(text) {
  return new Promise(resolve => {
    try {
      chrome.runtime.sendNativeMessage(NATIVE_HOST, { action: 'writeIntegration', text }, response => {
        const lastError = chrome.runtime.lastError;
        if (lastError) {
          const detail = String(lastError.message || lastError);
          let message = 'Не удалось передать вход приложению Download Helper: ' + detail;
          if (/not found|не найден/i.test(detail)) {
            message = 'Не найден локальный помощник Download Helper. Установите или переустановите Download Helper 1.7.5.';
          }
          resolve({ ok: false, message });
          return;
        }
        if (!response || !response.ok) {
          resolve({
            ok: false,
            message: response && response.message
              ? response.message
              : 'Приложение Download Helper не подтвердило сохранение входа.'
          });
          return;
        }
        resolve(response);
      });
    } catch (e) {
      resolve({ ok: false, message: 'Не удалось передать вход приложению Download Helper: ' + String(e && e.message ? e.message : e) });
    }
  });
}

function sendDownloadToHost(url) {
  return new Promise(resolve => {
    try {
      chrome.runtime.sendNativeMessage(NATIVE_HOST, { action: 'download', url }, response => {
        const lastError = chrome.runtime.lastError;
        if (lastError) {
          const detail = String(lastError.message || lastError);
          let message = 'Не удалось передать ссылку приложению Download Helper: ' + detail;
          if (/not found|не найден/i.test(detail)) {
            message = 'Не найден локальный помощник Download Helper. Установите или переустановите Download Helper.';
          }
          resolve({ ok: false, message });
          return;
        }
        if (!response || !response.ok) {
          resolve({
            ok: false,
            message: response && response.message
              ? response.message
              : 'Приложение Download Helper не подтвердило получение ссылки.'
          });
          return;
        }
        resolve(response);
      });
    } catch (e) {
      resolve({ ok: false, message: 'Не удалось передать ссылку приложению Download Helper: ' + String(e && e.message ? e.message : e) });
    }
  });
}

async function writeIntegrationFile(reason, force) {
  const cookies = await collectCookies();
  const text = DHIntegration.buildNetscape(cookies);
  const count = DHIntegration.countCookieLines(text);
  if (count === 0) {
    const empty = {
      ok: false,
      count: 0,
      time: Date.now(),
      message: 'Не найдено данных входа. Войдите на поддерживаемые сайты в браузере.'
    };
    await chrome.storage.local.set({ lastSync: empty });
    return empty;
  }
  const hash = await sha256Hex(text);
  const stored = await chrome.storage.local.get(['lastHash', 'lastDownloadAt']);
  const now = Date.now();
  const lastHash = stored && typeof stored.lastHash === 'string' ? stored.lastHash : '';
  const lastWrite = stored && Number.isFinite(Number(stored.lastDownloadAt)) ? Number(stored.lastDownloadAt) : 0;
  const manual = reason === 'popup' || force === true;
  if (!manual && hash === lastHash) {
    const same = { ok: true, count, time: now, reason, unchanged: true };
    await chrome.storage.local.set({ lastSync: same });
    return same;
  }
  if (!manual && lastWrite > 0 && now - lastWrite < MIN_AUTO_WRITE_INTERVAL_MS) {
    const deferred = { ok: true, count, time: now, reason, deferred: true };
    await chrome.storage.local.set({ lastSync: deferred });
    return deferred;
  }
  const sent = await sendToHost(text);
  if (!sent.ok) {
    const failed = { ok: false, count, time: Date.now(), reason, message: sent.message };
    await chrome.storage.local.set({ lastSync: failed });
    return failed;
  }
  const result = { ok: true, count, time: Date.now(), reason };
  await chrome.storage.local.set({ lastSync: result, lastHash: hash, lastDownloadAt: result.time });
  return result;
}

async function syncNow(reason, force) {
  if (inFlight) {
    pendingReason = { reason, force };
    return inFlight;
  }
  inFlight = (async () => {
    try {
      return await writeIntegrationFile(reason, force);
    } catch (err) {
      const failed = {
        ok: false,
        count: 0,
        time: Date.now(),
        message: 'Не удалось сохранить вход: ' + String(err && err.message ? err.message : err)
      };
      await chrome.storage.local.set({ lastSync: failed });
      return failed;
    } finally {
      inFlight = null;
    }
  })();
  const result = await inFlight;
  if (pendingReason) {
    const next = pendingReason;
    pendingReason = null;
    return syncNow(next.reason, next.force);
  }
  return result;
}

function queueSync(reason) {
  if (debounceTimer) clearTimeout(debounceTimer);
  debounceTimer = setTimeout(() => {
    debounceTimer = null;
    syncNow(reason);
  }, 4000);
}

async function ensureAlarm() {
  try {
    await chrome.alarms.create(ALARM_NAME, { periodInMinutes: SYNC_PERIOD_MINUTES });
  } catch (e) {
  }
}

chrome.runtime.onInstalled.addListener(() => {
  ensureAlarm();
  syncNow('install');
});

chrome.runtime.onStartup.addListener(() => {
  ensureAlarm();
  syncNow('startup');
});

chrome.alarms.onAlarm.addListener(alarm => {
  if (alarm && alarm.name === ALARM_NAME) syncNow('alarm');
});

chrome.cookies.onChanged.addListener(changeInfo => {
  const cookie = changeInfo && changeInfo.cookie;
  if (cookie && DHIntegration.isSupportedDomain(cookie.domain)) queueSync('change');
});

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (!message) return false;
  if (message.type === 'sync-now') {
    syncNow('popup', true).then(sendResponse);
    return true;
  }
  if (message.type === 'get-status') {
    chrome.storage.local.get('lastSync').then(data => sendResponse(data.lastSync || null));
    return true;
  }
  if (message.type === 'download-url') {
    const url = typeof message.url === 'string' ? message.url : '';
    if (!/(^https?:\/\/)/i.test(url)) {
      sendResponse({ ok: false, message: 'Некорректная ссылка.' });
      return false;
    }
    sendDownloadToHost(url).then(sendResponse);
    return true;
  }
  return false;
});

ensureAlarm();
