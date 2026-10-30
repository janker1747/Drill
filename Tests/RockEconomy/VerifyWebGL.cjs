const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const { chromium } = require(process.env.PLAYWRIGHT_MODULE || 'C:/Users/kin4e/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');

(async () => {
  const project = path.resolve(__dirname, '../..');
  const root = path.join(project, 'Temp/RockEconomyWebGL');
  const output = path.join(project, 'Tests/RockEconomy');
  const logs = [], errors = [];
  const server = http.createServer((req, res) => {
    const requestPath = decodeURIComponent((req.url || '/').split('?')[0]);
    const file = path.resolve(root, '.' + (requestPath === '/' ? '/index.html' : requestPath));
    if (!file.startsWith(root + path.sep)) { res.writeHead(403).end(); return; }
    const mime = { '.html': 'text/html', '.js': 'application/javascript', '.wasm': 'application/wasm', '.css': 'text/css', '.png': 'image/png', '.data': 'application/octet-stream' };
    fs.readFile(file, (error, data) => {
      if (error) { res.writeHead(404).end(); return; }
      // Test harness only: expose the existing instance, without changing built game files.
      if (path.extname(file) === '.html') data = Buffer.from(data.toString('utf8').replace(
        '.then((unityInstance) => {', '.then((unityInstance) => { window.__drillUnity = unityInstance;'));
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
    let finish = () => {};
    page.on('pageerror', error => errors.push(error.message));
    page.on('console', message => {
      const value = message.text(); logs.push(value);
      if (value.includes('ROCK_ECONOMY_REPORT_END')) finish(value);
    });
    async function run(reload) {
      const completed = new Promise(resolve => { finish = resolve; });
      if (reload) await page.reload({ waitUntil: 'domcontentloaded' });
      else await page.goto('http://127.0.0.1:' + server.address().port, { waitUntil: 'domcontentloaded' });
      const timer = setTimeout(() => finish(null), 180000);
      const value = await completed; clearTimeout(timer);
      await page.waitForTimeout(2000);
      if (!value) throw new Error('Timed out waiting for Unity WebGL');
      const report = value.slice(value.indexOf('ROCK_ECONOMY_REPORT_BEGIN') + 'ROCK_ECONOMY_REPORT_BEGIN'.length, value.indexOf('ROCK_ECONOMY_REPORT_END')).trim();
      if (/FAIL |Exception|NullReference|MissingReference/.test(report) || errors.length) throw new Error('WebGL checks failed: ' + report + errors.join('; '));
      return report;
    }
    async function savedProfile() {
      // Read only this fresh test context's own local-server origin.
      const contents = await page.evaluate(async () => {
        const texts = [];
        for (const info of await indexedDB.databases()) {
          const db = await new Promise((resolve, reject) => { const request = indexedDB.open(info.name); request.onsuccess = () => resolve(request.result); request.onerror = () => reject(request.error); });
          for (const name of db.objectStoreNames) {
            const values = await new Promise((resolve, reject) => { const request = db.transaction(name, 'readonly').objectStore(name).getAll(); request.onsuccess = () => resolve(request.result); request.onerror = () => reject(request.error); });
            for (const value of values) {
              let data = value?.contents ?? value;
              if (data instanceof Blob) data = await data.arrayBuffer();
              if (typeof data === 'string') texts.push(data);
              else if (data instanceof ArrayBuffer || ArrayBuffer.isView(data)) texts.push(new TextDecoder().decode(data));
            }
          }
          db.close();
        }
        return texts;
      });
      for (const text of contents) {
        const candidates = [text];
        for (const match of text.matchAll(/[A-Za-z0-9+/=]{48,}/g)) { try { candidates.push(Buffer.from(match[0], 'base64').toString('utf8')); } catch {} }
        for (const candidate of candidates) {
          const start = candidate.indexOf('{'), end = candidate.lastIndexOf('}');
          if (start < 0 || end < start || !candidate.includes('paidRunNumber')) continue;
          try { const data = JSON.parse(candidate.slice(start, end + 1)); if (typeof data.balance === 'number') return data; } catch {}
        }
      }
      fs.writeFileSync(path.join(output, 'WebGL-storage-inspection.txt'), JSON.stringify(contents));
      throw new Error('Could not find the economy record in this test origin IndexedDB');
    }
    const first = await run(false);
    await page.evaluate(() => window.__drillUnity.SendMessage('Player', 'TakeDamage', 100));
    await page.waitForTimeout(300);
    const beforeReload = await savedProfile();
    await page.screenshot({ path: path.join(output, 'WebGL-first.png') });
    const second = await run(true);
    await page.evaluate(() => window.__drillUnity.SendMessage('Player', 'TakeDamage', 100));
    await page.waitForTimeout(300);
    const afterReload = await savedProfile();
    await page.screenshot({ path: path.join(output, 'WebGL-reloaded.png') });
    if (!(beforeReload.balance > 0 && afterReload.balance > beforeReload.balance && afterReload.paidRunNumber > beforeReload.paidRunNumber)) throw new Error('Browser reload failed to preserve and advance the saved profile');
    const persistence = 'PASS Actual IndexedDB wallet survives page reload: ' + beforeReload.balance + ' -> ' + afterReload.balance;
    fs.writeFileSync(path.join(output, 'WebGL-initial-results.txt'), first + '\n');
    fs.writeFileSync(path.join(output, 'WebGL-results.txt'), second + '\n' + persistence + '\n');
    fs.writeFileSync(path.join(output, 'WebGL-persistence.json'), JSON.stringify({ beforeReload, afterReload }, null, 2));
    fs.writeFileSync(path.join(output, 'WebGL-console.txt'), logs.join('\n') + '\n' + errors.join('\n'));
    console.log(second + '\n' + persistence);
    console.log('Browser runtime: ' + await browser.version());
  } finally {
    fs.writeFileSync(path.join(output, 'WebGL-console.txt'), logs.join('\n') + '\n' + errors.join('\n'));
    if (browser) await browser.close();
    await new Promise(resolve => server.close(resolve));
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
