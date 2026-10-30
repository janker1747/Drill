const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const {chromium} = require('C:/Users/kin4e/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');

const root = path.resolve(process.argv[2] || 'Temp/RunItemsWebGL');
const output = path.resolve('Tests/RunItems');
fs.mkdirSync(path.join(output,'Previews'),{recursive:true});
for(const name of ['WebGL-browser-error.txt']){const target=path.join(output,name);if(fs.existsSync(target))fs.unlinkSync(target);}
const logs = [], pageErrors = [];
const types = {'.html':'text/html','.js':'application/javascript','.wasm':'application/wasm','.data':'application/octet-stream','.json':'application/json','.png':'image/png','.css':'text/css'};
const server = http.createServer((req,res)=>{
  const pathname = decodeURIComponent(new URL(req.url,'http://localhost').pathname);
  const target = path.resolve(root,'.'+(pathname==='/'?'/index.html':pathname));
  if(!target.startsWith(root+path.sep)){res.writeHead(403);res.end();return;}
  fs.stat(target,(err,stat)=>{
    if(err||!stat.isFile()){res.writeHead(404);res.end();return;}
    res.setHeader('Content-Type',types[path.extname(target)]||'application/octet-stream');
    res.setHeader('Cross-Origin-Opener-Policy','same-origin');res.setHeader('Cross-Origin-Embedder-Policy','require-corp');
    fs.createReadStream(target).pipe(res);
  });
});
let browser,interval;
const start=Date.now();
async function main(){
  if(!fs.existsSync(path.join(root,'index.html')))throw Error('WebGL build is missing');
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const executable = [process.env.CHROME_PATH,chromium.executablePath(),'C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&fs.existsSync(p));
  if(!executable)throw Error('No installed Chromium browser');
  browser=await chromium.launch({executablePath:executable,headless:true,args:['--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--autoplay-policy=no-user-gesture-required','--enable-webgl','--enable-unsafe-swiftshader']});
  const page=await browser.newPage({viewport:{width:1100,height:760},deviceScaleFactor:1});
  let resolveDone,resolveReload;
  const done=new Promise(resolve=>resolveDone=resolve);
  page.on('console',msg=>{const text=msg.text();if(logs.length<2500)logs.push(text);for(const marker of ['RUN_ITEMS_BROWSER_RESULT ','RUN_ITEMS_RELOAD_RESULT ']){const index=text.indexOf(marker);if(index>=0){try{const value=JSON.parse(text.slice(index+marker.length).split('\n')[0].trim());if(value.reload){if(resolveReload)resolveReload(value);}else resolveDone(value);}catch(e){pageErrors.push('Harness JSON: '+e.message);}}}});
  page.on('pageerror',err=>pageErrors.push(err.message));
  await page.goto(`http://127.0.0.1:${server.address().port}/`,{waitUntil:'domcontentloaded',timeout:60000});
  await page.bringToFront();await page.locator('canvas').click({position:{x:2,y:2},timeout:60000});
  interval=setInterval(()=>{fs.writeFileSync(path.join(output,'browser-status.json'),JSON.stringify({elapsedSeconds:(Date.now()-start)/1000,logs:logs.slice(-6),pageErrors},null,2));},5000);
  await page.waitForTimeout(5000);
  await page.screenshot({path:path.join(output,'Previews/browser-start.png')});
  let timeout;
  const result=await Promise.race([done,new Promise((_,reject)=>timeout=setTimeout(()=>reject(Error('Browser verification timeout')),600000))]);clearTimeout(timeout);
  const renderer=await page.evaluate(()=>{const canvas=document.querySelector('canvas');const gl=canvas&&(canvas.getContext('webgl2')||canvas.getContext('webgl'));if(!gl)return null;const ext=gl.getExtension('WEBGL_debug_renderer_info');return ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER);});
  result.browser=await browser.version();result.renderer=renderer;result.pageErrors=pageErrors;result.passed=result.passed&&pageErrors.length===0;
  await page.screenshot({path:path.join(output,'Previews/browser-final.png')});
  if(result.passed){
    const reloaded=new Promise(resolve=>resolveReload=resolve);
    await page.waitForTimeout(1500);await page.reload({waitUntil:'domcontentloaded',timeout:60000});
    let reloadTimeout;result.storageReload=await Promise.race([reloaded,new Promise((_,reject)=>reloadTimeout=setTimeout(()=>reject(Error('Storage reload timeout')),60000))]);clearTimeout(reloadTimeout);
    result.passed=result.passed&&result.storageReload.passed;await page.screenshot({path:path.join(output,'Previews/browser-reload.png')});
  }
  fs.writeFileSync(path.join(output,'WebGL-browser-results.json'),JSON.stringify(result,null,2));
  fs.writeFileSync(path.join(output,'WebGL-browser-console.txt'),logs.join('\n'));
  console.log(JSON.stringify(result));if(!result.passed)process.exitCode=1;
}
main().catch(err=>{fs.writeFileSync(path.join(output,'WebGL-browser-error.txt'),err.stack);fs.writeFileSync(path.join(output,'WebGL-browser-console.txt'),logs.join('\n'));console.error(err.stack);process.exitCode=1;}).finally(async()=>{if(interval)clearInterval(interval);if(browser)await browser.close();server.close();});
