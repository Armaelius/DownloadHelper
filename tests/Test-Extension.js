'use strict';

const assert = require('assert');
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const crypto = require('crypto');

const extensionDir = path.resolve(__dirname, '..', 'extension');
const format = require(path.join(extensionDir, 'cookie-format.js'));
const share = require(path.join(extensionDir, 'share-url.js'));

let passed = 0;
function check(condition, message) {
  assert.ok(condition, message);
  passed++;
}

const sample = [
  {
    name: 'sessionid',
    value: 'abc123',
    domain: 'instagram.com',
    path: '/',
    hostOnly: true,
    secure: true,
    session: true
  },
  {
    name: 'csrftoken',
    value: 'token',
    domain: '.instagram.com',
    path: '/',
    hostOnly: false,
    secure: true,
    expirationDate: 1893456000
  },
  {
    name: 'ms_cookie',
    value: 'v',
    domain: '.youtube.com',
    path: '/',
    hostOnly: false,
    secure: true,
    expirationDate: 1893456000000
  },
  {
    name: 'bad\tname',
    value: 'x',
    domain: '.youtube.com',
    path: '/',
    hostOnly: false,
    secure: true
  },
  {
    name: 'bad_value',
    value: 'line1\nline2',
    domain: '.youtube.com',
    path: '/',
    hostOnly: false,
    secure: true
  },
  {
    name: 'dup',
    value: 'old',
    domain: '.vk.com',
    path: '/',
    hostOnly: false,
    secure: true
  },
  {
    name: 'dup',
    value: 'new',
    domain: 'vk.com',
    path: '/',
    hostOnly: false,
    secure: false
  }
];

const text = format.buildNetscape(sample);
const lines = text.split('\n').filter(line => line && line.charAt(0) !== '#');
check(text.startsWith('# Netscape HTTP Cookie File\n'), 'Netscape header');
check(lines.length === 4, 'deduplicated and filtered cookie lines');
check(lines.some(line => line === 'instagram.com\tFALSE\t/\tTRUE\t0\tsessionid\tabc123'), 'host-only session line');
check(lines.some(line => line === '.instagram.com\tTRUE\t/\tTRUE\t1893456000\tcsrftoken\ttoken'), 'domain expiry line');
check(lines.some(line => line === '.youtube.com\tTRUE\t/\tTRUE\t1893456000\tms_cookie\tv'), 'millisecond expiry line');
check(lines.filter(line => line.endsWith('\tdup\tnew')).length === 1, 'duplicate resolved to newest');
check(!text.includes('bad\tname') && !text.includes('line1\nline2'), 'unsafe values skipped');
check(format.countCookieLines(text) === 4, 'cookie line counter');
check(format.countCookieLines(format.buildNetscape([])) === 0, 'empty cookie list');

for (const domain of ['instagram.com', 'www.instagram.com', '.tiktok.com', 'youtube.com', 'accounts.google.com', 'vk.com', 'vkvideo.ru', 'rutube.ru']) {
  check(format.isSupportedDomain(domain), 'supported domain ' + domain);
}
for (const domain of ['example.com', 'evilinstagram.com', 'instagram.com.evil.example', '']) {
  check(!format.isSupportedDomain(domain), 'unsupported domain ' + domain);
}

const manifest = JSON.parse(fs.readFileSync(path.join(extensionDir, 'manifest.json'), 'utf8'));
check(manifest.manifest_version === 3, 'manifest v3');
check(manifest.version === '1.0.3', 'extension version 1.0.3');
check(manifest.name === 'Интеграция с Download Helper', 'extension name');
check(!/\bcookies\b/i.test(manifest.name + ' ' + manifest.description), 'manifest has no user-facing cookies wording');
check(manifest.permissions.includes('cookies') && manifest.permissions.includes('nativeMessaging'), 'required permissions');
check(!manifest.permissions.includes('downloads'), 'downloads permission removed');
check(manifest.permissions.includes('storage') && manifest.permissions.includes('alarms'), 'sync permissions');
check(fs.existsSync(path.join(extensionDir, manifest.background.service_worker)), 'background file exists');
check(fs.existsSync(path.join(extensionDir, manifest.action.default_popup)), 'popup file exists');
check(Array.isArray(manifest.content_scripts) && manifest.content_scripts.length === 1, 'share content script declared');
const contentScript = manifest.content_scripts[0];
check(contentScript.js.includes('share-url.js') && contentScript.js.includes('share-integration.js'), 'share content scripts loaded in order');
check(contentScript.css.includes('share-integration.css'), 'share styles declared');
check(contentScript.run_at === 'document_idle', 'share content script runs at document idle');
for (const domain of ['youtube.com', 'instagram.com', 'tiktok.com', 'vk.com', 'vk.ru', 'vkvideo.ru', 'rutube.ru']) {
  check(contentScript.matches.includes('*://*.' + domain + '/*'), 'share content script matches ' + domain);
}
for (const file of contentScript.js.concat(contentScript.css)) {
  check(fs.existsSync(path.join(extensionDir, file)), 'content script asset exists ' + file);
}

for (const site of format.SITES) {
  for (const domain of site.domains) {
    const covered = manifest.host_permissions.some(pattern => pattern === '*://*.' + domain + '/*');
    check(covered, 'host permission ' + domain);
  }
}

for (const icon of Object.values(manifest.icons)) {
  check(fs.existsSync(path.join(extensionDir, icon)), 'icon exists ' + icon);
}

const popupHtml = fs.readFileSync(path.join(extensionDir, 'popup.html'), 'utf8');
const popupJs = fs.readFileSync(path.join(extensionDir, 'popup.js'), 'utf8');
check(!/\bcookies\b/i.test(popupHtml + ' ' + popupJs), 'popup has no cookies wording');
check(popupHtml.includes('Интеграция с Download Helper'), 'popup title');
check(popupHtml.includes('Синхронизировать вход'), 'popup action');
check(popupHtml.includes('login.txt'), 'popup explains integration file');
check(typeof manifest.key === 'string' && manifest.key.length > 100, 'manifest has stable extension key');
const manifestKeyDer = Buffer.from(manifest.key, 'base64');
const idHash = crypto.createHash('sha256').update(manifestKeyDer).digest();
const idChars = 'abcdefghijklmnop';
let extensionId = '';
for (let i = 0; i < 16; i++) extensionId += idChars[idHash[i] >> 4] + idChars[idHash[i] & 15];
check(extensionId === 'cdacnjofajgfikfbbldcpfainmdngnke', 'stable extension id from manifest key');
const backgroundSource = fs.readFileSync(path.join(extensionDir, 'background.js'), 'utf8');
check(!backgroundSource.includes('chrome.downloads'), 'background does not use chrome downloads');

new vm.Script(fs.readFileSync(path.join(extensionDir, 'background.js'), 'utf8'), { filename: 'background.js' });
new vm.Script(popupJs, { filename: 'popup.js' });
new vm.Script(fs.readFileSync(path.join(extensionDir, 'share-integration.js'), 'utf8'), { filename: 'share-integration.js' });
passed += 3;

const canonicalCases = [
  ['https://www.youtube.com/watch?v=D-tjkwZ32MA&si=abc&list=RD123', 'https://www.youtube.com/watch?v=D-tjkwZ32MA'],
  ['https://www.youtube.com/shorts/NtonSGj_12E?feature=share', 'https://www.youtube.com/watch?v=NtonSGj_12E'],
  ['https://www.instagram.com/reels/DhjWPNjI9vu/?igsh=abc', 'https://www.instagram.com/reel/DhjWPNjI9vu/'],
  ['https://www.instagram.com/p/ABCdef12345/?img_index=1', 'https://www.instagram.com/p/ABCdef12345/'],
  ['https://www.tiktok.com/@metallica/video/7665605395951471902?_t=abc', 'https://www.tiktok.com/@metallica/video/7665605395951471902'],
  ['https://vkvideo.ru/video-209571765_456240045?t=12', 'https://vk.com/video-209571765_456240045'],
  ['https://vk.com/clip-123_456?list=abc', 'https://vk.com/clip-123_456'],
  ['https://rutube.ru/video/65fe57fdd330c19a1093362b271c8a1b/?t=5', 'https://rutube.ru/video/65fe57fdd330c19a1093362b271c8a1b/']
];
for (const pair of canonicalCases) {
  check(share.canonicalUrl(pair[0]) === pair[1], 'canonical url ' + pair[0]);
}
for (const unsupported of ['https://r2be.ru/6hxjhJ5?r=wd', 'https://example.com/video', 'javascript:alert(1)', 'https://rutube.ru/channel/123/', 'https://www.youtube.com/playlist?list=RD123']) {
  check(share.canonicalUrl(unsupported) === null, 'canonical rejects ' + unsupported);
}

const outPath = process.argv[2];
if (outPath) {
  fs.writeFileSync(outPath, text, 'utf8');
  console.log('NETSCAPE_OUT=' + outPath);
}

function createChromeMock(initialCookies) {
  const store = {};
  let cookies = initialCookies.slice();
  const listeners = { installed: [], startup: [], alarm: [], changed: [], message: [] };
  const state = { nativeCalls: [], nativeMode: 'ok', downloadMode: 'ok', lastError: null, alarmCalls: [], downloads: 0 };
  const api = {
    runtime: {
      onInstalled: { addListener: fn => listeners.installed.push(fn) },
      onStartup: { addListener: fn => listeners.startup.push(fn) },
      onMessage: { addListener: fn => listeners.message.push(fn) },
      get lastError() { return state.lastError; },
      sendNativeMessage: (host, message, callback) => {
        state.nativeCalls.push({ host, message });
        const isDownload = message && message.action === 'download';
        const mode = isDownload ? state.downloadMode : state.nativeMode;
        let response = null;
        let error = null;
        if (mode === 'missing') {
          error = { message: 'Specified native messaging host not found.' };
        } else if (mode === 'error') {
          response = isDownload
            ? { ok: false, message: 'Не удалось начать загрузку: тестовая ошибка.' }
            : { ok: false, message: 'Не удалось сохранить вход: тестовая ошибка.' };
        } else if (isDownload) {
          response = { ok: true };
        } else {
          response = { ok: true, count: 1, time: Date.now() };
        }
        setTimeout(() => {
          state.lastError = error;
          try {
            callback(response);
          } finally {
            state.lastError = null;
          }
        }, 0);
      }
    },
    cookies: {
      getAll: async () => cookies.slice(),
      onChanged: { addListener: fn => listeners.changed.push(fn) }
    },
    downloads: {
      download: async options => {
        state.downloads++;
        throw new Error('chrome.downloads must not be used');
      }
    },
    storage: {
      local: {
        get: async keys => {
          const result = {};
          let names = [];
          if (Array.isArray(keys)) names = keys;
          else if (typeof keys === 'string') names = [keys];
          else names = Object.keys(store);
          for (const name of names) {
            if (Object.prototype.hasOwnProperty.call(store, name)) result[name] = store[name];
          }
          return result;
        },
        set: async values => {
          Object.assign(store, values);
        }
      }
    },
    alarms: {
      create: async (name, info) => {
        state.alarmCalls.push({ name, info });
      },
      onAlarm: { addListener: fn => listeners.alarm.push(fn) }
    }
  };
  return {
    api,
    listeners,
    store,
    state,
    setCookies: next => {
      cookies = next.slice();
    }
  };
}

async function loadBackground(initialCookies) {
  const mock = createChromeMock(initialCookies);
  const sandbox = {
    chrome: mock.api,
    setTimeout,
    clearTimeout,
    console,
    TextEncoder,
    TextDecoder,
    btoa: value => Buffer.from(value, 'binary').toString('base64'),
    atob: value => Buffer.from(value, 'base64').toString('binary'),
    crypto: crypto.webcrypto
  };
  sandbox.self = sandbox;
  sandbox.globalThis = sandbox;
  sandbox.importScripts = (...files) => {
    for (const file of files) {
      const code = fs.readFileSync(path.join(extensionDir, file), 'utf8');
      vm.runInContext(code, context, { filename: file });
    }
  };
  const context = vm.createContext(sandbox);
  const code = fs.readFileSync(path.join(extensionDir, 'background.js'), 'utf8');
  vm.runInContext(code, context, { filename: 'background.js' });
  return mock;
}

async function waitFor(predicate, message, timeoutMs) {
  const start = Date.now();
  const limit = timeoutMs || 3000;
  while (Date.now() - start < limit) {
    if (predicate()) return;
    await new Promise(resolve => setTimeout(resolve, 20));
  }
  check(false, message);
}

function trigger(listeners, name, argument) {
  for (const fn of listeners[name]) fn(argument);
}

async function testBackgroundSync() {
  const mock = await loadBackground(sample);
  const listeners = mock.listeners;
  const store = mock.store;
  const state = mock.state;

  trigger(listeners, 'installed');
  await waitFor(() => state.nativeCalls.length === 1, 'initial sync sends login data to native host once');
  check(state.nativeCalls[0].host === 'com.armael.downloadhelper', 'native host name');
  check(state.nativeCalls[0].message.action === 'writeIntegration', 'native host action');
  check(typeof state.nativeCalls[0].message.text === 'string' &&
    state.nativeCalls[0].message.text.startsWith('# Netscape HTTP Cookie File\n') &&
    state.nativeCalls[0].message.text.includes('\tsessionid\tabc123'), 'native host receives Netscape login data');
  check(state.downloads === 0, 'initial sync does not use chrome downloads');
  check(typeof store.lastHash === 'string' && store.lastHash.length === 64, 'sync stores content hash');
  check(store.lastSync && store.lastSync.ok === true && store.lastSync.count === 4, 'sync status saved');
  check(state.alarmCalls.some(call => call.name === 'dh-login-sync' && call.info.periodInMinutes === 5), 'periodic sync alarm configured');

  trigger(listeners, 'alarm', { name: 'dh-login-sync' });
  await new Promise(resolve => setTimeout(resolve, 150));
  check(state.nativeCalls.length === 1, 'unchanged content is not sent again');

  const changed = sample.map(item => Object.assign({}, item));
  changed[0].value = 'abc124';
  mock.setCookies(changed);
  store.lastDownloadAt = Date.now();
  trigger(listeners, 'alarm', { name: 'dh-login-sync' });
  await waitFor(() => store.lastSync && store.lastSync.deferred === true, 'changed content is deferred during cooldown');
  check(state.nativeCalls.length === 1, 'changed content is not sent during five-minute cooldown');

  store.lastDownloadAt = Date.now() - 6 * 60 * 1000;
  trigger(listeners, 'alarm', { name: 'dh-login-sync' });
  await waitFor(() => state.nativeCalls.length === 2, 'changed content is sent after cooldown');
  check(state.nativeCalls.length === 2, 'changed content creates second native message after cooldown');

  trigger(listeners, 'alarm', { name: 'dh-login-sync' });
  await new Promise(resolve => setTimeout(resolve, 150));
  check(state.nativeCalls.length === 2, 'unchanged content after cooldown is not sent again');

  const responses = [];
  for (const fn of listeners.message) {
    fn({ type: 'sync-now' }, {}, response => responses.push(response));
  }
  await waitFor(() => responses.length === 1 && state.nativeCalls.length === 3, 'manual sync forces a fresh send');
  check(state.nativeCalls.length === 3 && responses[0] && responses[0].ok === true, 'manual popup sync sends file even if content is unchanged');

  const changedAgain = changed.map(item => Object.assign({}, item));
  changedAgain[0].value = 'abc125';
  mock.setCookies(changedAgain);
  store.lastDownloadAt = Date.now() - 6 * 60 * 1000;
  trigger(listeners, 'changed', { cookie: { domain: '.youtube.com' } });
  await waitFor(() => state.nativeCalls.length === 4, 'cookie change triggers debounced sync', 6500);
  check(state.nativeCalls.length === 4, 'changed cookie triggers debounced sync');

  trigger(listeners, 'changed', { cookie: { domain: '.youtube.com' } });
  await new Promise(resolve => setTimeout(resolve, 4500));
  check(state.nativeCalls.length === 4, 'repeated cookie change without content change is skipped');

  const changedHostError = changedAgain.map(item => Object.assign({}, item));
  changedHostError[0].value = 'abc126';
  mock.setCookies(changedHostError);
  const hashBeforeError = store.lastHash;
  state.nativeMode = 'error';
  store.lastDownloadAt = Date.now() - 6 * 60 * 1000;
  trigger(listeners, 'alarm', { name: 'dh-login-sync' });
  await waitFor(() => store.lastSync && store.lastSync.ok === false, 'host error is reported');
  check(state.nativeCalls.length === 5, 'host error attempt recorded');
  check(String(store.lastSync.message || '').includes('тестовая ошибка'), 'host error message stored');
  check(store.lastHash === hashBeforeError, 'failed sync does not update content hash');
  check(state.downloads === 0, 'host error does not fall back to chrome downloads');

  state.nativeMode = 'missing';
  store.lastDownloadAt = Date.now() - 6 * 60 * 1000;
  trigger(listeners, 'alarm', { name: 'dh-login-sync' });
  await waitFor(() => store.lastSync && /Не найден локальный помощник/.test(store.lastSync.message || ''), 'missing host explains installation');
  check(state.nativeCalls.length === 6, 'missing host attempt recorded');
  check(state.downloads === 0, 'missing host does not fall back to chrome downloads');

  state.nativeMode = 'ok';
  store.lastDownloadAt = Date.now() - 6 * 60 * 1000;
  trigger(listeners, 'alarm', { name: 'dh-login-sync' });
  await waitFor(() => store.lastSync && store.lastSync.ok === true && state.nativeCalls.length === 7, 'sync recovers when host returns');
  check(state.nativeCalls.length === 7 && state.downloads === 0, 'native sync recovers without chrome downloads');
}

function sendExtensionMessage(mock, message) {
  return new Promise(resolve => {
    let responded = false;
    for (const fn of mock.listeners.message) {
      const result = fn(message, {}, response => {
        responded = true;
        resolve(response);
      });
      if (result !== true && !responded) {
        resolve({ ok: false, message: 'no async response' });
        return;
      }
    }
    if (mock.listeners.message.length === 0) resolve({ ok: false, message: 'no listener' });
  });
}

async function testBackgroundDownload() {
  const mock = await loadBackground(sample);
  const state = mock.state;
  const okResponse = await sendExtensionMessage(mock, {
    type: 'download-url',
    url: 'https://www.youtube.com/watch?v=D-tjkwZ32MA'
  });
  check(okResponse && okResponse.ok === true, 'download-url returns host confirmation');
  await waitFor(() => state.nativeCalls.length === 1, 'download-url sends one native message');
  check(state.nativeCalls[0].message.action === 'download', 'native message uses download action');
  check(state.nativeCalls[0].message.url === 'https://www.youtube.com/watch?v=D-tjkwZ32MA', 'native message carries page url');
  check(state.nativeCalls[0].host === 'com.armael.downloadhelper', 'download uses native host name');
  check(state.downloads === 0, 'download-url does not use chrome downloads');

  const invalid = await sendExtensionMessage(mock, { type: 'download-url', url: 'javascript:alert(1)' });
  check(invalid && invalid.ok === false, 'download-url rejects non-http url');
  check(state.nativeCalls.length === 1, 'invalid url is not sent to native host');

  state.downloadMode = 'error';
  const failed = await sendExtensionMessage(mock, { type: 'download-url', url: 'https://www.tiktok.com/@metallica/video/7665605395951471902' });
  check(failed && failed.ok === false && String(failed.message).includes('тестовая ошибка'), 'download host error is returned');
  check(state.nativeCalls.length === 2, 'failed download attempt recorded');

  state.downloadMode = 'missing';
  const missing = await sendExtensionMessage(mock, { type: 'download-url', url: 'https://vk.com/video-209571765_456240045' });
  check(missing && missing.ok === false && /Не найден локальный помощник/.test(missing.message || ''), 'missing helper is explained for download');
  check(state.nativeCalls.length === 3, 'missing helper download attempt recorded');
  check(state.downloads === 0, 'download errors do not fall back to chrome downloads');
}

testBackgroundSync().then(testBackgroundDownload).then(() => {
  console.log('Passed: ' + passed + ', failed: 0');
}).catch(error => {
  console.error(error && error.stack ? error.stack : String(error));
  process.exit(1);
});
