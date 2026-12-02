const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const project = path.resolve(__dirname, '..');
const runtime = path.resolve('virtual-runtime');
const roaming = path.resolve('virtual-roaming');
const source = fs.readFileSync(path.join(project, 'portable.js'), 'utf8');

function pathsFor(packaged, marker) {
  const paths = {};
  const app = { isPackaged: packaged, getPath: () => roaming,
    setPath: (name, value) => { paths[name] = value; }, setAppUserModelId() {} };
  vm.runInNewContext(source, { __dirname: project, process: { execPath: path.join(runtime, 'Next.exe') },
    require: (name) => {
      if (name === 'electron') return { app };
      if (name === 'node:fs') return { mkdirSync() {}, existsSync: () => marker };
      if (name === 'node:path') return path;
      if (name === './main.js') return {};
      throw new Error(name);
    },
  });
  return paths;
}

test('portable upgrades keep using the existing adjacent data directory', () => {
  assert.equal(pathsFor(true, false).userData, path.join(runtime, 'data'));
});
test('installed builds use a separate persistent per-user profile', () => {
  const paths = pathsFor(true, true);
  assert.equal(paths.userData, path.join(roaming, 'Next'));
  assert.equal(paths.sessionData, path.join(roaming, 'Next', 'session'));
});
test('development data stays inside the source project', () => {
  assert.equal(pathsFor(false, false).userData, path.join(project, 'data'));
});
