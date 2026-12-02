const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');

const [runtimeArg, outputArg] = process.argv.slice(2);
if (!runtimeArg || !outputArg) throw new Error('Usage: node packaging/stage-release.cjs RUNTIME_DIR OUTPUT_DIR');
const runtime = path.resolve(runtimeArg), output = path.resolve(outputArg);
const source = path.resolve(__dirname, '..');
if (fs.existsSync(output) && fs.readdirSync(output).length) throw new Error('Staging directory must be empty');
fs.mkdirSync(output, { recursive: true });
const copy = (from, relative) => {
  const target = path.join(output, relative);
  fs.mkdirSync(path.dirname(target), { recursive: true });
  fs.copyFileSync(from, target);
};

// Explicit runtime allowlist: never include a user's portable data or logs.
const runtimeFiles = [
  'chrome_100_percent.pak', 'chrome_200_percent.pak', 'd3dcompiler_47.dll',
  'dxcompiler.dll', 'dxil.dll', 'ffmpeg.dll', 'icudtl.dat', 'LICENSE',
  'LICENSES.chromium.html', 'resources.pak', 'snapshot_blob.bin',
  'v8_context_snapshot.bin', 'version', 'vk_swiftshader_icd.json',
  'vk_swiftshader.dll', 'vulkan-1.dll',
];
for (const file of runtimeFiles) copy(path.join(runtime, file), file);
const executable = ['electron.exe', 'Next.exe', 'Task Nest.exe'].find((file) => fs.existsSync(path.join(runtime, file)));
if (!executable) throw new Error('Electron runtime executable not found');
copy(path.join(runtime, executable), 'Next.exe');
// The application UI is Chinese, with English as Chromium's fallback locale.
for (const file of ['zh-CN.pak', 'en-US.pak']) {
  copy(path.join(runtime, 'locales', file), 'locales/' + file);
}
const appFiles = [
  'main.js', 'preload.js', 'portable.js', 'package.json', 'LICENSE', 'NOTICE.md',
  'src/index.html', 'src/app.js', 'src/next-core.js', 'src/styles.css',
  'src/minimal.css', 'src/themes.css', 'build/icon.png',
];
for (const file of appFiles) copy(path.join(source, file), 'resources/app/' + file);
copy(path.join(source, 'NOTICE.md'), 'NOTICE.md');

function walk(directory, prefix = '') {
  return fs.readdirSync(directory, { withFileTypes: true }).flatMap((entry) => {
    const relative = prefix + entry.name;
    return entry.isDirectory() ? walk(path.join(directory, entry.name), relative + '/') : [relative];
  });
}
const files = walk(output).sort();
const forbidden = /(^|\/)(data|session|backups|update-backups|\.git)(\/|$)|tasknest.*\.json$|\.log$/i;
if (files.some((file) => forbidden.test(file))) throw new Error('Private data found in staging');
const manifest = files.map((file) => ({
  file, bytes: fs.statSync(path.join(output, file)).size,
  sha256: crypto.createHash('sha256').update(fs.readFileSync(path.join(output, file))).digest('hex'),
}));
const manifestPath = path.join(path.dirname(output), 'payload-manifest.json');
fs.writeFileSync(manifestPath, JSON.stringify(manifest, null, 2) + '\n');
const dirs = new Set(files.flatMap((file) => {
  const result = []; let dir = path.posix.dirname(file);
  while (dir !== '.') { result.push(dir); dir = path.posix.dirname(dir); }
  return result;
}));
const uninstall = [
  ...files.map((file) => 'Delete "$INSTDIR\\' + file.replaceAll('/', '\\') + '"'),
  ...[...dirs].sort((a, b) => b.length - a.length).map((dir) => 'RMDir "$INSTDIR\\' + dir.replaceAll('/', '\\') + '"'),
].join('\n');
fs.writeFileSync(path.join(path.dirname(output), 'uninstall-files.nsh'), uninstall + '\n');
console.log('Staged ' + files.length + ' clean application files; manifest: ' + manifestPath);
