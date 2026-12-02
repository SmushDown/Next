// Keep this installation's settings, tasks and browser storage in the project.
const { app } = require('electron');
const fs = require('node:fs');
const path = require('node:path');

const exeDir = path.dirname(process.execPath);
const installed = app.isPackaged && fs.existsSync(path.join(exeDir, 'installed.flag'));
const dataDir = installed
  ? path.join(app.getPath('appData'), 'Next')
  : path.join(app.isPackaged ? exeDir : __dirname, 'data');
const sessionDir = path.join(dataDir, 'session');
fs.mkdirSync(sessionDir, { recursive: true });
app.setPath('userData', dataDir);
app.setPath('sessionData', sessionDir);
app.setAppUserModelId('com.smushdown.next');

require('./main.js');
