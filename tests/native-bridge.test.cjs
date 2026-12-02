const test = require('node:test');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const bridge = fs.readFileSync(require.resolve('../src/native-bridge.js'), 'utf8');

function host(reply) {
  const requests = [], events = [], listeners = {};
  const window = {
    dispatchEvent: (event) => events.push(event),
    chrome: { webview: {
      addEventListener: (name, fn) => { listeners[name] = fn; },
      postMessage: (message) => {
        requests.push(message);
        queueMicrotask(() => listeners.message({ data: { id: message.id, ...reply(message) } }));
      },
    } },
  };
  vm.runInNewContext(bridge, { window, document: { addEventListener() {} },
    setTimeout, clearTimeout, CustomEvent: class { constructor(type, details) { this.type = type; this.detail = details.detail; } } });
  return { window, requests, events, notify: (value) => listeners.message({ data: value }) };
}

test('native bridge loads data, persists edits and delivers pin changes', async () => {
  const data = { categories: [{ id: 'work' }], tasks: [{ title: '测试' }] };
  let saved;
  const h = host(({ method, payload }) => {
    if (method === 'load') return { result: { status: 'ok', data } };
    if (method === 'save') { saved = payload; return { result: true }; }
    throw Error('Unexpected operation');
  });
  assert.deepEqual(await h.window.nest.load(), { status: 'ok', data });
  data.tasks[0].done = true;
  assert.equal(await h.window.nest.save(data), true);
  assert.equal(saved.tasks[0].done, true);
  let pinned;
  h.window.nest.onPinChanged((value) => { pinned = value; });
  h.notify({ event: 'pinChanged', value: true });
  assert.equal(pinned, true);
});

test('a failed native save is visible and prevents exit until flushing succeeds', async () => {
  const h = host(({ method }) => method === 'save' ? { error: 'disk unavailable' } : { result: true });
  assert.equal(await h.window.nest.save({}), false);
  assert.equal(h.events[0].type, 'next-save-failed');
  assert.equal(h.events[0].detail, 'disk unavailable');
  h.window.__nextFlushData = async () => false;
  await h.window.nest.quit();
  assert.equal(h.requests.filter((request) => request.method === 'quit').length, 0);
  h.window.__nextFlushData = async () => true;
  await h.window.nest.quit();
  assert.equal(h.requests.filter((request) => request.method === 'quit').length, 1);
});

test('native adapter preserves the existing Electron preload API', () => {
  const nest = {};
  const window = { nest };
  vm.runInNewContext(bridge, { window });
  assert.equal(window.nest, nest);
});
