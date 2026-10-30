const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const { chromium } = require(process.env.PLAYWRIGHT_MODULE || 'C:/Users/kin4e/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');

(async () => {
  const project = path.resolve(__dirname, '../..');
  const root = path.join(project, 'Temp/CameraStreamingWebGL');
  const output = path.join(project, 'Tests/CameraStreaming');
  const logs = [], errors = [];
  const server = http.createServer((req, res) => {
    const requestPath = decodeURIComponent((req.url || '/').split('?')[0]);
    const file = path.resolve(root, '.' + (requestPath === '/' ? '/index.html' : requestPath));
    if (!file.startsWith(root + path.sep)) { res.writeHead(403).end(); return; }
    const mime = { '.html': 'text/html', '.js': 'application/javascript', '.wasm': 'application/wasm', '.css': 'text/css', '.png': 'image/png', '.data': 'application/octet-stream' };
    fs.readFile(file, (error, data) => {
      if (error) { res.writeHead(404).end(); return; }
      res.writeHead(200, { 'Content-Type': mime[path.extname(file)] || 'application/octet-stream' });
      res.end(data);
    });
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  let browser;
  try {
    browser = await chromium.launch({
      executablePath: process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
      headless: true,
      args: ['--no-sandbox', '--enable-webgl', '--use-angle=swiftshader', '--enable-unsafe-swiftshader']
    });
    const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
    let finish;
    const completed = new Promise(resolve => { finish = resolve; });
    page.on('pageerror', error => errors.push(error.message));
    page.on('console', message => {
      const value = message.text(); logs.push(value);
      if (value.includes('CAMERA_STREAMING_REPORT_END')) finish(value);
    });
    await page.goto('http://127.0.0.1:' + server.address().port, { waitUntil: 'domcontentloaded' });
    const timer = setTimeout(() => finish(null), 180000);
    const value = await completed;
    clearTimeout(timer);
    await page.waitForTimeout(1500); // Let subsequent UI render callbacks expose runtime errors.
    fs.writeFileSync(path.join(output, 'WebGL-console.txt'), logs.join('\n') + '\n' + errors.join('\n'));
    if (!value) throw new Error('Timed out waiting for the Unity WebGL report');
    const report = value.slice(value.indexOf('CAMERA_STREAMING_REPORT_BEGIN') + 'CAMERA_STREAMING_REPORT_BEGIN'.length, value.indexOf('CAMERA_STREAMING_REPORT_END')).trim();
    fs.writeFileSync(path.join(output, 'WebGL-results.txt'), report + '\n');
    console.log(report);
    if (/FAIL |Exception|NullReference|MissingReference/.test(report) || errors.length) throw new Error('WebGL checks failed: ' + errors.join('; '));
    console.log('Browser runtime: ' + await browser.version());
  } finally {
    if (browser) await browser.close();
    await new Promise(resolve => server.close(resolve));
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
