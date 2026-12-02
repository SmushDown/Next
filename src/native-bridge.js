/* WebView2 host adapter. Electron keeps using its existing preload bridge. */
(function () {
  if (window.nest || !window.chrome?.webview) return;
  const pending = new Map();
  const pinListeners = [];
  let serial = 0;
  function call(method, payload) {
    return new Promise((resolve, reject) => {
      const id = ++serial;
      const timer = setTimeout(() => { pending.delete(id); reject(new Error('Host response timed out')); }, 8000);
      pending.set(id, { resolve, reject, timer });
      window.chrome.webview.postMessage({ id, method, payload: payload ?? null });
    });
  }
  window.chrome.webview.addEventListener('message', (event) => {
    const message = event.data;
    if (message.event === 'pinChanged') { pinListeners.forEach((fn) => fn(message.value)); return; }
    const request = pending.get(message.id);
    if (!request) return;
    pending.delete(message.id); clearTimeout(request.timer);
    if (message.error) request.reject(new Error(message.error)); else request.resolve(message.result);
  });
  window.nest = {
    load: () => call('load'),
    save: (data) => call('save', data).catch((error) => {
      window.dispatchEvent(new CustomEvent('next-save-failed', { detail: error.message }));
      return false;
    }),
    expandSide: () => call('expandSide'),
    setExpanded: (on) => call('setExpanded', on),
    setMini: (on) => call('setMini', on),
    hide: () => call('hide'),
    getPin: () => call('getPin'),
    togglePin: () => call('togglePin'),
    onPinChanged: (fn) => pinListeners.push(fn),
    getAutoStart: () => call('getAutoStart'),
    setAutoStart: (on) => call('setAutoStart', on),
    openData: () => call('openData'),
    quit: async () => {
      if (window.__nextFlushData && !(await window.__nextFlushData())) return;
      await call('quit');
    },
  };
  document.addEventListener('DOMContentLoaded', () => {
    document.querySelector('.header')?.addEventListener('mousedown', (event) => {
      if (event.button !== 0 || event.detail > 1 || event.target.closest('button,input,textarea,select')) return;
      window.chrome.webview.postMessage({ id: 0, method: 'drag', payload: null });
    });
  });
})();
