(function () {
  'use strict';

  if (window.__dhShareIntegrationLoaded) return;
  window.__dhShareIntegrationLoaded = true;

  var share = window.DHShare;
  if (!share) return;
  var site = share.supportedHost(window.location.hostname);
  if (!site) return;

  var BUTTON_ATTR = 'data-dm-share-button';
  var BUTTON_LABEL = 'DM: Скачать';
  var ICON_SVG = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v12"></path><path d="M7 10l5 5 5-5"></path><path d="M4 20h16"></path></svg>';
  var DIALOG_SELECTOR = [
    '[role="dialog"]',
    '[role="alertdialog"]',
    '[aria-modal="true"]',
    'tp-yt-paper-dialog',
    'ytd-unified-share-panel-renderer',
    'yt-unified-share-panel-renderer',
    'yt-share-panel-view-model',
    'ytd-share-panel-renderer',
    '[id*="share-panel"]',
    '[data-e2e="share-modal"]',
    '[data-e2e*="share-modal"]',
    '[class*="ShareModal"]',
    '[class*="share-modal"]',
    '[class*="ShareDialog"]',
    '[class*="share-dialog"]'
  ].join(',');

  var ADAPTERS = {
    youtube: ['Встроить', 'Embed', 'WhatsApp', 'Facebook', 'Сообщения', 'Электронная почта', 'Электронное письмо', 'Reddit', 'Pinterest', 'LinkedIn', 'Telegram'],
    tiktok: ['Отправить друзьям', 'Copy', 'Copy link', 'Скопировать ссылку', 'WhatsApp', 'Facebook', 'Telegram', 'Email', 'Reddit', 'Вставка', 'Embed', 'Встроить'],
    vk: ['Встроить', 'Embed', 'Telegram', 'WhatsApp', 'ВКонтакте', 'MAX', 'Одноклассники'],
    instagram: ['Копировать ссылку', 'Copy link', 'Facebook', 'Messenger', 'WhatsApp', 'Email', 'Threads']
  };

  var scanTimer = null;
  var toastTimer = null;

  function normalize(value) {
    return String(value == null ? '' : value).replace(/\s+/g, ' ').trim();
  }

  function isVisible(element) {
    if (!element || !element.isConnected) return false;
    try {
      var rect = element.getBoundingClientRect();
      if (rect.width < 60 || rect.height < 30) return false;
      var style = window.getComputedStyle(element);
      return style.display !== 'none' && style.visibility !== 'hidden' && style.opacity !== '0';
    } catch (e) {
      return false;
    }
  }

  function dialogText(element) {
    return normalize(element && (element.innerText || element.textContent)).slice(0, 8000);
  }

  function isShareDialogText(text) {
    return /(Поделиться|\bShare\b|Скопировать ссылку|Копировать ссылку|Copy link)/i.test(text);
  }

  function matchLabel(value, labels) {
    var normalized = normalize(value).toLowerCase();
    if (!normalized) return null;
    for (var i = 0; i < labels.length; i++) {
      var label = labels[i].toLowerCase();
      if (normalized === label || normalized.indexOf(label + ' ') === 0) return labels[i];
      if (label.length >= 5 && normalized.indexOf(label) >= 0) return labels[i];
    }
    return null;
  }

  function nativeLabelColor(dialog, labels) {
    var nodes = dialog.querySelectorAll('span, div, p, strong, label');
    for (var i = 0; i < nodes.length; i++) {
      var element = nodes[i];
      if (element.children.length !== 0 || element.closest('[' + BUTTON_ATTR + ']')) continue;
      if (!matchLabel(normalize(element.textContent), labels)) continue;
      var rect = element.getBoundingClientRect();
      if (rect.width <= 0 || rect.height <= 0) continue;
      var style = window.getComputedStyle(element);
      if (style.display === 'none' || style.visibility === 'hidden' || style.opacity === '0') continue;
      var color = window.getComputedStyle(element).color;
      if (color && color !== 'rgba(0, 0, 0, 0)') return color;
    }
    return null;
  }

  function alignLabel(button, dialog, labels) {
    try {
      var ourLabel = button.querySelector('.dm-share-label');
      if (!ourLabel || !button.isConnected) return;
      var nodes = dialog.querySelectorAll('span, div, p, strong, label');
      var desiredTop = null;
      for (var i = 0; i < nodes.length; i++) {
        var element = nodes[i];
        if (element.children.length !== 0 || element.closest('[' + BUTTON_ATTR + ']')) continue;
        if (!matchLabel(normalize(element.textContent), labels)) continue;
        var rect = element.getBoundingClientRect();
        if (rect.width <= 0 || rect.height <= 0) continue;
        var style = window.getComputedStyle(element);
        if (style.display === 'none' || style.visibility === 'hidden' || style.opacity === '0') continue;
        desiredTop = rect.top;
        break;
      }
      if (desiredTop === null) return;
      var relativeNudge = ourLabel.style.position === 'relative' ? (parseFloat(ourLabel.style.top) || 0) : 0;
      var delta = desiredTop - (ourLabel.getBoundingClientRect().top - relativeNudge);
      if (Math.abs(delta) < 0.5 || Math.abs(delta) > 30) return;
      var gap = parseFloat(window.getComputedStyle(button).gap) || 0;
      button.style.gap = Math.max(0, gap + delta) + 'px';
    } catch (e) {
    }
  }

  function collectLabelMatches(dialog, labels) {
    var nodes = dialog.querySelectorAll('button, a, [role="button"], [role="menuitem"], [role="link"], [aria-label], [title], span, div, p, strong, label');
    var matches = [];
    for (var i = 0; i < nodes.length; i++) {
      var element = nodes[i];
      if (element.closest('[' + BUTTON_ATTR + ']')) continue;
      var aria = normalize(element.getAttribute('aria-label') || element.getAttribute('title') || '');
      var text = element.children.length === 0 ? normalize(element.textContent) : '';
      if (matchLabel(aria, labels) || matchLabel(text, labels)) matches.push(element);
    }
    var result = [];
    for (var j = 0; j < matches.length; j++) {
      var nested = false;
      for (var k = 0; k < result.length; k++) {
        if (result[k].contains(matches[j])) {
          nested = true;
          break;
        }
      }
      if (!nested) result.push(matches[j]);
    }
    return result;
  }

  function optionAnchor(element, dialog) {
    var clickable = element.closest('button, a, [role="button"], [role="menuitem"], [role="link"]');
    if (clickable && dialog.contains(clickable)) return clickable;
    return element;
  }

  function ancestors(element) {
    var list = [];
    for (var node = element; node; node = node.parentElement) list.push(node);
    return list;
  }

  function lowestCommonAncestor(first, second) {
    var firstChain = ancestors(first);
    for (var node = second; node; node = node.parentElement) {
      if (firstChain.indexOf(node) >= 0) return node;
    }
    return null;
  }

  function topChildUnder(ancestor, element) {
    var node = element;
    while (node && node.parentElement && node.parentElement !== ancestor) node = node.parentElement;
    return node && node.parentElement === ancestor ? node : null;
  }

  function showToast(message, isError) {
    var host = document.body || document.documentElement;
    if (!host) return;
    var toast = document.getElementById('dm-share-toast');
    if (!toast) {
      toast = document.createElement('div');
      toast.id = 'dm-share-toast';
      toast.className = 'dm-share-toast';
      toast.setAttribute('role', 'status');
      host.appendChild(toast);
    }
    toast.className = 'dm-share-toast' + (isError ? ' dm-share-toast--error' : '');
    toast.textContent = message;
    if (toastTimer) clearTimeout(toastTimer);
    toastTimer = setTimeout(function () {
      toast.classList.add('dm-share-toast--hiding');
      setTimeout(function () {
        if (toast.parentNode) toast.parentNode.removeChild(toast);
      }, 220);
    }, 3400);
  }

  function createButton(kind) {
    var button = document.createElement('button');
    button.type = 'button';
    button.className = 'dm-share-button' + (kind === 'primary' ? ' dm-share-button--primary' : '');
    button.setAttribute(BUTTON_ATTR, kind || 'tile');
    button.setAttribute('aria-label', BUTTON_LABEL);
    button.title = BUTTON_LABEL;
    var icon = document.createElement('span');
    icon.className = 'dm-share-icon';
    icon.setAttribute('aria-hidden', 'true');
    icon.innerHTML = ICON_SVG;
    var label = document.createElement('span');
    label.className = 'dm-share-label';
    label.textContent = BUTTON_LABEL;
    button.appendChild(icon);
    button.appendChild(label);

    button.addEventListener('pointerdown', function (event) {
      event.stopPropagation();
    });
    button.addEventListener('mousedown', function (event) {
      event.stopPropagation();
    });
    button.addEventListener('click', function (event) {
      event.preventDefault();
      event.stopPropagation();
      if (button.dataset.dmBusy === '1') return;
      var url = share.canonicalUrl(window.location.href);
      if (!url) {
        showToast('На этой странице не найдено отдельное видео или публикация.', true);
        return;
      }
      button.dataset.dmBusy = '1';
      button.disabled = true;
      label.textContent = 'Отправляю…';
      var finish = function (success, message) {
        label.textContent = success ? 'Отправлено' : 'Не удалось';
        showToast(success ? 'Ссылка отправлена в Download Helper.' : 'Не удалось отправить ссылку: ' + message, !success);
        setTimeout(function () {
          label.textContent = BUTTON_LABEL;
          if (button.isConnected) {
            button.disabled = false;
            delete button.dataset.dmBusy;
          }
        }, 1800);
      };
      try {
        chrome.runtime.sendMessage({ type: 'download-url', url: url }, function (response) {
          var lastError = chrome.runtime.lastError;
          if (lastError) {
            finish(false, String(lastError.message || lastError));
            return;
          }
          if (!response || !response.ok) {
            finish(false, response && response.message ? response.message : 'Download Helper не принял ссылку.');
            return;
          }
          finish(true, '');
        });
      } catch (e) {
        finish(false, String(e && e.message ? e.message : e));
      }
    });
    return button;
  }

  function collectAnchors(dialog, labels) {
    var matches = collectLabelMatches(dialog, labels);
    var anchors = [];
    for (var i = 0; i < matches.length; i++) {
      var anchor = optionAnchor(matches[i], dialog);
      if (!anchor || !dialog.contains(anchor)) continue;
      var duplicate = false;
      for (var j = 0; j < anchors.length; j++) {
        if (anchors[j] === anchor || anchors[j].contains(anchor) || anchor.contains(anchors[j])) {
          duplicate = true;
          break;
        }
      }
      if (!duplicate) anchors.push(anchor);
    }
    return anchors;
  }

  function insertTile(dialog, labels, afterLabels) {
    if (dialog.querySelector('[' + BUTTON_ATTR + ']')) return true;
    var anchors = collectAnchors(dialog, labels);
    if (!anchors.length) return false;
    var first = anchors[0];
    var row;
    var before;
    if (anchors.length >= 2) {
      var second = anchors[1];
      row = lowestCommonAncestor(first, second);
      if (!row) return false;
      if (row === dialog) {
        row = first.parentElement;
        before = first;
      } else {
        before = topChildUnder(row, first);
      }
    } else {
      row = first.parentElement;
      before = first;
    }
    if (!row || !before || before === row) return false;
    var button = createButton('tile');
    if (site === 'instagram') {
      button.style.height = '84px';
      var instagramIcon = button.querySelector('.dm-share-icon');
      if (instagramIcon) {
        instagramIcon.style.width = '52px';
        instagramIcon.style.height = '52px';
        instagramIcon.style.position = 'relative';
        instagramIcon.style.top = '-2px';
        var instagramSvg = instagramIcon.querySelector('svg');
        if (instagramSvg) {
          instagramSvg.style.width = '22px';
          instagramSvg.style.height = '22px';
        }
      }
      var instagramLabel = button.querySelector('.dm-share-label');
      if (instagramLabel) {
        instagramLabel.style.position = 'relative';
        instagramLabel.style.top = '1px';
      }
    }
    if (site === 'youtube') {
      var shortsIcon = button.querySelector('.dm-share-icon');
      if (shortsIcon) {
        shortsIcon.style.position = 'relative';
        shortsIcon.style.top = '6px';
      }
      var shortsLabel = button.querySelector('.dm-share-label');
      if (shortsLabel) {
        shortsLabel.style.position = 'relative';
        shortsLabel.style.top = '2px';
      }
    }
    try {
      var nativeColor = nativeLabelColor(dialog, labels) || window.getComputedStyle(dialog).color;
      if (nativeColor && nativeColor !== 'rgba(0, 0, 0, 0)') button.style.color = nativeColor;
    } catch (e) {
    }
    if (afterLabels && afterLabels.length) {
      var preferred = collectLabelMatches(dialog, afterLabels);
      for (var k = 0; k < preferred.length; k++) {
        var preferredAnchor = optionAnchor(preferred[k], dialog);
        if (!preferredAnchor || !row.contains(preferredAnchor)) continue;
        var reference = topChildUnder(row, preferredAnchor);
        if (reference && reference.parentElement === row) {
          row.insertBefore(button, reference.nextSibling);
          alignLabel(button, dialog, labels);
          return true;
        }
      }
    }
    row.insertBefore(button, before);
    alignLabel(button, dialog, labels);
    return true;
  }

  function translateXOf(element) {
    var transform = window.getComputedStyle(element).transform;
    if (!transform || transform === 'none') return 0;
    var match = /matrix\([^,]+,[^,]+,[^,]+,[^,]+,\s*([^,]+)/.exec(transform);
    return match ? parseFloat(match[1]) || 0 : 0;
  }

  function insertTiktok(dialog) {
    if (dialog.querySelector('[' + BUTTON_ATTR + ']')) return true;
    var labels = ADAPTERS.tiktok;
    var anchors = collectAnchors(dialog, labels);
    if (anchors.length < 2) return false;
    var row = lowestCommonAncestor(anchors[0], anchors[1]);
    if (!row || row === dialog) return false;
    var reference = null;
    var preferred = collectLabelMatches(dialog, ['Copy', 'Copy link', 'Скопировать ссылку']);
    for (var i = 0; i < preferred.length; i++) {
      var anchor = optionAnchor(preferred[i], dialog);
      if (!anchor || !row.contains(anchor)) continue;
      var candidate = topChildUnder(row, anchor);
      if (candidate && candidate.parentElement === row) {
        reference = candidate;
        break;
      }
    }
    if (!reference) reference = topChildUnder(row, anchors[0]);
    if (!reference || reference.parentElement !== row) return false;

    var wrapper = reference.cloneNode(false);
    wrapper.removeAttribute('id');
    wrapper.removeAttribute('role');
    wrapper.removeAttribute('aria-label');
    wrapper.removeAttribute('aria-labelledby');
    wrapper.removeAttribute('tabindex');
    wrapper.removeAttribute('data-e2e');
    while (wrapper.firstChild) wrapper.removeChild(wrapper.firstChild);
    wrapper.setAttribute('data-dm-share-wrap', '1');
    wrapper.style.display = 'flex';
    wrapper.style.alignItems = 'flex-start';
    wrapper.style.justifyContent = 'center';
    wrapper.style.cursor = 'pointer';

    var rect = reference.getBoundingClientRect();
    var step = rect.width || 88;
    var insertX = translateXOf(reference) + step;
    wrapper.style.transform = 'translateX(' + insertX + 'px)';

    var button = createButton('tile');
    try {
      var nativeColor = nativeLabelColor(dialog, labels) || window.getComputedStyle(dialog).color;
      if (nativeColor && nativeColor !== 'rgba(0, 0, 0, 0)') button.style.color = nativeColor;
    } catch (e) {
    }
    var tiktokIcon = button.querySelector('.dm-share-icon');
    if (tiktokIcon) {
      tiktokIcon.style.width = '64px';
      tiktokIcon.style.height = '64px';
      tiktokIcon.style.position = 'relative';
      tiktokIcon.style.top = '12px';
    }
    var tiktokLabel = button.querySelector('.dm-share-label');
    if (tiktokLabel) {
      tiktokLabel.style.position = 'relative';
      tiktokLabel.style.top = '0px';
    }
    wrapper.appendChild(button);

    for (var sibling = reference.nextElementSibling; sibling; sibling = sibling.nextElementSibling) {
      sibling.style.transform = 'translateX(' + (translateXOf(sibling) + step) + 'px)';
    }
    var width = row.getBoundingClientRect().width + step;
    row.style.width = width + 'px';
    row.style.minWidth = width + 'px';
    row.insertBefore(wrapper, reference.nextSibling);
    alignLabel(button, dialog, labels);
    return true;
  }

  function insertRutube(dialog, text) {
    if (dialog.querySelector('[' + BUTTON_ATTR + ']')) return true;
    if (!/(Скопировать ссылку|Copy link)/i.test(text)) return false;
    var matches = collectLabelMatches(dialog, ['Скопировать ссылку', 'Copy link']);
    for (var i = 0; i < matches.length; i++) {
      var native = optionAnchor(matches[i], dialog);
      if (!native || !native.parentNode || !isVisible(native)) continue;
      native.parentNode.insertBefore(createButton('primary'), native);
      return true;
    }
    return false;
  }

  function insertVk(dialog) {
    if (dialog.querySelector('[' + BUTTON_ATTR + ']')) return true;
    var anchors = collectAnchors(dialog, ADAPTERS.vk);
    if (anchors.length < 2) return false;
    var row = lowestCommonAncestor(anchors[0], anchors[1]);
    if (!row || row === dialog || !row.parentNode) return false;
    var after = row;
    var parent = row.parentElement;
    if (parent && parent !== dialog) {
      var parentRect = parent.getBoundingClientRect();
      var rowRect = row.getBoundingClientRect();
      if (parentRect.width >= rowRect.width + 8) after = parent;
    }
    var button = createButton('primary');
    button.style.width = 'calc(100% - 24px)';
    button.style.margin = '2px 12px 8px 12px';
    button.style.flex = '0 0 auto';
    after.parentNode.insertBefore(button, after.nextSibling);
    return true;
  }

  function scan() {
    scanTimer = null;
    var dialogs = document.querySelectorAll(DIALOG_SELECTOR);
    for (var i = 0; i < dialogs.length; i++) {
      var dialog = dialogs[i];
      if (!isVisible(dialog)) continue;
      var text = dialogText(dialog);
      if (!isShareDialogText(text)) continue;
      if (site === 'rutube') insertRutube(dialog, text);
      else if (site === 'tiktok') insertTiktok(dialog);
      else if (site === 'vk') insertVk(dialog);
      else insertTile(dialog, ADAPTERS[site] || [], site === 'instagram' ? ['Копировать ссылку', 'Copy link'] : null);
    }
  }

  function scheduleScan() {
    if (scanTimer) return;
    scanTimer = setTimeout(scan, 120);
  }

  function mutationRelevant(mutation) {
    if (!mutation || mutation.type !== 'childList') return false;
    var target = mutation.target.nodeType === 1 ? mutation.target : mutation.target.parentElement;
    if (target && target.closest && target.closest(DIALOG_SELECTOR)) return true;
    for (var i = 0; i < mutation.addedNodes.length; i++) {
      var node = mutation.addedNodes[i];
      if (!node || node.nodeType !== 1) continue;
      if (node.hasAttribute && node.hasAttribute(BUTTON_ATTR)) continue;
      if (node.matches && node.matches(DIALOG_SELECTOR)) return true;
      if (node.querySelector && node.querySelector(DIALOG_SELECTOR)) return true;
    }
    return false;
  }

  var observer = new MutationObserver(function (mutations) {
    for (var i = 0; i < mutations.length; i++) {
      if (mutationRelevant(mutations[i])) {
        scheduleScan();
        break;
      }
    }
  });
  observer.observe(document.documentElement || document, { childList: true, subtree: true });

  document.addEventListener('click', function () {
    setTimeout(scheduleScan, 100);
    setTimeout(scheduleScan, 450);
  }, true);
  document.addEventListener('keydown', function (event) {
    if (event.key === 'Enter' || event.key === ' ') {
      setTimeout(scheduleScan, 150);
    }
  }, true);
  window.addEventListener('popstate', scheduleScan);
  window.addEventListener('hashchange', scheduleScan);

  scheduleScan();
  setTimeout(scheduleScan, 600);
  setTimeout(scheduleScan, 1600);
})();
