function renderSites() {
  const container = document.getElementById('sites');
  container.textContent = '';
  DHIntegration.SITES.forEach(site => {
    const chip = document.createElement('span');
    chip.className = 'chip';
    chip.textContent = site.name;
    container.appendChild(chip);
  });
}

function formatTime(ms) {
  try {
    return new Date(ms).toLocaleString('ru-RU', {
      day: '2-digit',
      month: '2-digit',
      hour: '2-digit',
      minute: '2-digit'
    });
  } catch (e) {
    return new Date(ms).toLocaleString();
  }
}

function showStatus(last) {
  const status = document.getElementById('status');
  status.classList.remove('ok', 'error');
  if (!last) {
    status.textContent = 'Синхронизация ещё не выполнялась. Нажмите кнопку ниже или войдите на нужный сайт в браузере.';
    return;
  }
  if (last.ok) {
    status.classList.add('ok');
    status.textContent = 'Вход синхронизирован: ' + formatTime(last.time) + ' · сохранено ' + last.count + ' записей.';
  } else {
    status.classList.add('error');
    status.textContent = (last.message || 'Не удалось синхронизировать вход.') +
      (last.time ? ' (' + formatTime(last.time) + ')' : '');
  }
}

async function refreshStatus() {
  try {
    const data = await chrome.storage.local.get('lastSync');
    showStatus(data.lastSync || null);
  } catch (e) {
    showStatus({ ok: false, message: 'Не удалось прочитать состояние расширения.' });
  }
}

document.addEventListener('DOMContentLoaded', async () => {
  renderSites();
  await refreshStatus();
  const button = document.getElementById('sync');
  button.addEventListener('click', async () => {
    button.disabled = true;
    const status = document.getElementById('status');
    status.classList.remove('ok', 'error');
    status.textContent = 'Синхронизирую вход…';
    try {
      const result = await chrome.runtime.sendMessage({ type: 'sync-now' });
      if (result) showStatus(result);
      else await refreshStatus();
    } catch (e) {
      showStatus({ ok: false, message: 'Не удалось связаться с фоновой частью расширения.' });
    } finally {
      button.disabled = false;
    }
  });
});
