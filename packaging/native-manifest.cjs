const fs = require('node:fs'), path = require('node:path'), crypto = require('node:crypto');
const payload = path.resolve(process.argv[2]);
const files = [], dirs = [];
function walk(dir, prefix = '') {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const relative = prefix + entry.name;
    if (entry.isDirectory()) { dirs.push(relative); walk(path.join(dir, entry.name), relative + '/'); }
    else files.push(relative);
  }
}
walk(payload);
const forbidden = /(^|\/)(data|session|webview2|backups|\.git)(\/|$)|tasknest.*\.json$|\.log$|icudtl\.dat|resources\.pak|chrome_.*\.pak/i;
if (files.some((file) => forbidden.test(file))) throw new Error('Private data or a bundled browser was found');
const manifest = files.sort().map((file) => ({ file, bytes: fs.statSync(path.join(payload, file)).size,
  sha256: crypto.createHash('sha256').update(fs.readFileSync(path.join(payload, file))).digest('hex') }));
fs.writeFileSync(path.join(path.dirname(payload), 'payload-manifest.json'), JSON.stringify(manifest, null, 2) + '\n');
const uninstall = files.map((file) => 'Delete "$INSTDIR\\' + file.replaceAll('/', '\\') + '"')
  .concat(dirs.sort((a, b) => b.length - a.length).map((dir) => 'RMDir "$INSTDIR\\' + dir.replaceAll('/', '\\') + '"'));
fs.writeFileSync(path.join(path.dirname(payload), 'uninstall-files.nsh'), uninstall.join('\n') + '\n');
console.log('Native payload: ' + manifest.reduce((sum, file) => sum + file.bytes, 0) + ' bytes across ' + files.length + ' files');
