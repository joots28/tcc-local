const { app, BrowserWindow, dialog, shell } = require('electron');
const { spawn } = require('node:child_process');
const fs = require('node:fs/promises');
const http = require('node:http');
const path = require('node:path');
const { randomBytes } = require('node:crypto');

let apiProcess = null;
let webServer = null;
let mainWindow = null;

const MIME_TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.webmanifest': 'application/manifest+json',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.woff': 'font/woff',
  '.woff2': 'font/woff2',
  '.ico': 'image/x-icon'
};

function getResourcePath(...segments) {
  return app.isPackaged
    ? path.join(process.resourcesPath, ...segments)
    : path.join(__dirname, '..', ...segments);
}

function startWebServer(webRoot) {
  return new Promise((resolve, reject) => {
    const root = path.resolve(webRoot);
    const server = http.createServer(async (request, response) => {
      if (request.method !== 'GET' && request.method !== 'HEAD') {
        response.writeHead(405).end();
        return;
      }

      let pathname;
      try {
        pathname = decodeURIComponent(new URL(request.url, 'http://localhost').pathname);
      } catch {
        response.writeHead(400).end('Requisição inválida.');
        return;
      }

      let target = path.resolve(root, '.' + pathname);
      const relative = path.relative(root, target);
      if (relative.startsWith('..') || path.isAbsolute(relative)) {
        response.writeHead(403).end('Acesso negado.');
        return;
      }

      try {
        const stat = await fs.stat(target);
        if (stat.isDirectory()) target = path.join(target, 'index.html');
      } catch {
        // Rotas do frontend devem retornar o index.html.
        if (path.extname(pathname)) {
          response.writeHead(404).end('Arquivo não encontrado.');
          return;
        }
        target = path.join(root, 'index.html');
      }

      try {
        const body = await fs.readFile(target);
        response.writeHead(200, {
          'Content-Type': MIME_TYPES[path.extname(target).toLowerCase()] || 'application/octet-stream',
          'Content-Length': body.length,
          'Cache-Control': 'no-store',
          'X-Content-Type-Options': 'nosniff'
        });
        response.end(request.method === 'HEAD' ? undefined : body);
      } catch {
        response.writeHead(404).end('Arquivo não encontrado.');
      }
    });

    server.once('error', reject);
    server.listen(0, '127.0.0.1', () => {
      webServer = server;
      resolve(server.address().port);
    });
  });
}

function findFreePort() {
  return new Promise((resolve, reject) => {
    const server = http.createServer();
    server.once('error', reject);
    server.listen(0, '127.0.0.1', () => {
      const port = server.address().port;
      server.close(error => error ? reject(error) : resolve(port));
    });
  });
}

async function getJwtSecret(userDataPath) {
  const secretPath = path.join(userDataPath, 'jwt-secret.key');
  try {
    const current = await fs.readFile(secretPath, 'utf8');
    if (current.trim().length >= 32) return current.trim();
  } catch {
    // Gera uma chave exclusiva na primeira execução.
  }

  const secret = randomBytes(48).toString('base64url');
  await fs.writeFile(secretPath, secret, { encoding: 'utf8', flag: 'wx' }).catch(async error => {
    if (error.code !== 'EEXIST') throw error;
  });

  return (await fs.readFile(secretPath, 'utf8')).trim();
}

async function waitForApiReady(processRef, apiUrl) {
  for (let attempt = 0; attempt < 50; attempt += 1) {
    if (processRef.exitCode !== null) {
      throw new Error('A API encerrou antes de ficar disponível.');
    }

    try {
      const response = await fetch(apiUrl + '/health/ready');
      if (response.ok) {
        const status = await response.json();
        if (status.database === 'connected') return;
      }
    } catch {
      // A API ainda está inicializando.
    }

    await new Promise(resolve => setTimeout(resolve, 400));
  }

  throw new Error('A API local não ficou pronta. Verifique os logs do aplicativo.');
}

async function createMainWindow(webPort, apiUrl) {
  mainWindow = new BrowserWindow({
    width: 1440,
    height: 930,
    minWidth: 960,
    minHeight: 640,
    show: false,
    autoHideMenuBar: true,
    backgroundColor: '#f8fafc',
    webPreferences: {
      preload: path.join(__dirname, 'preload.cjs'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
      additionalArguments: ['--churchmanager-api-url=' + apiUrl]
    }
  });

  mainWindow.webContents.setWindowOpenHandler(({ url }) => {
    if (url.startsWith('https://') || url.startsWith('http://')) {
      shell.openExternal(url);
    }
    return { action: 'deny' };
  });

  mainWindow.once('ready-to-show', () => mainWindow.show());
  await mainWindow.loadURL('http://127.0.0.1:' + webPort);
}

async function startApplication() {
  const webRoot = app.isPackaged
    ? getResourcePath('web')
    : path.resolve(__dirname, '../frontend/dist');
  const apiExecutable = app.isPackaged
    ? getResourcePath('api', 'ChurchManager.Api.exe')
    : path.resolve(__dirname, 'build/api/ChurchManager.Api.exe');

  await fs.access(path.join(webRoot, 'index.html'));
  await fs.access(apiExecutable);

  const webPort = await startWebServer(webRoot);
  const apiPort = await findFreePort();
  const apiUrl = 'http://127.0.0.1:' + apiPort;
  const userDataPath = app.getPath('userData');

  await fs.mkdir(path.join(userDataPath, 'data'), { recursive: true });
  const jwtSecret = await getJwtSecret(userDataPath);

  apiProcess = spawn(apiExecutable, ['--urls=' + apiUrl], {
    cwd: path.dirname(apiExecutable),
    windowsHide: true,
    env: {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Production',
      CHURCHMANAGER_DB_PATH: path.join(userDataPath, 'data', 'churchmanager.db'),
      JWT_KEY: jwtSecret,
      FRONTEND_ORIGIN: 'http://127.0.0.1:' + webPort
    },
    stdio: ['ignore', 'pipe', 'pipe']
  });

  apiProcess.stdout.on('data', chunk => console.log('[ChurchManager API]', chunk.toString()));
  apiProcess.stderr.on('data', chunk => console.error('[ChurchManager API]', chunk.toString()));
  apiProcess.once('error', error => console.error('Falha ao iniciar a API:', error));

  await waitForApiReady(apiProcess, apiUrl);
  await createMainWindow(webPort, apiUrl);
}

app.whenReady().then(async () => {
  try {
    await startApplication();
  } catch (error) {
    console.error(error);
    await dialog.showMessageBox({
      type: 'error',
      title: 'ChurchManager',
      message: 'Não foi possível iniciar o aplicativo.',
      detail: error.message
    });
    app.quit();
  }
});

app.on('before-quit', () => {
  if (apiProcess && !apiProcess.killed) apiProcess.kill();
  if (webServer) webServer.close();
});

app.on('window-all-closed', () => {
  app.quit();
});
