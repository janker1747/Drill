const fs = require('fs');
const path = require('path');
const http = require('http');
const { chromium } = require(process.env.PLAYWRIGHT_MODULE || 'C:/Users/kin4e/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const root = path.resolve(process.env.DRILL_TEST_BUILD || 'Temp/CrazyGamesCurrent');
const locale=JSON.stringify(process.env.DRILL_TEST_LOCALE||'en-US');
const mock = `window.__events=[];window.CrazyGames={SDK:{init:()=>Promise.resolve(),ad:{hasAdblock:()=>Promise.resolve(false),addAdblockPopupListener:()=>{}},user:{systemInfo:{locale:${locale}}},game:{settings:{muteAudio:false},addSettingsChangeListener:f=>window.__settings=f,addQualityChangeListener:()=>{},gameplayStart:()=>{window.__startAt??=Date.now();window.__events.push('start')},gameplayStop:()=>window.__events.push('stop')}}};`;
const served=[];
const server = http.createServer((req, res) => {
  const started=Date.now();
  const name = decodeURIComponent(new URL(req.url,'http://localhost').pathname).replace(/^\/+/, '') || 'index.html';
  const file = path.resolve(root, name);
  if (!file.startsWith(root + path.sep)) return res.writeHead(403).end();
  fs.readFile(file,(err,data)=>{
    if(err)return res.writeHead(404).end();
    const bare=file.endsWith('.br')?file.slice(0,-3):file;
    const ext=path.extname(bare);
    const mime={'.html':'text/html','.js':'application/javascript','.wasm':'application/wasm','.data':'application/octet-stream','.css':'text/css','.png':'image/png'}[ext]||'application/octet-stream';
    const headers={'Content-Type':mime,'Cache-Control':'no-store'};
    if(file.endsWith('.br'))headers['Content-Encoding']='br';
    if(ext==='.html')data=Buffer.from(data.toString('utf8').replace('.then((unityInstance) => {','.then((unityInstance) => { window.__drillUnity = unityInstance;'));
    served.push({name,bytes:data.length,started});
    res.writeHead(200,headers).end(data);
  });
});
(async()=>{
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  let browser;
  try {
    browser=await chromium.launch({executablePath:process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true,args:['--enable-webgl','--use-angle=swiftshader','--enable-unsafe-swiftshader']});
    const touch=!!process.env.DRILL_TEST_TOUCH;
    const page=await browser.newPage({viewport:{width:907,height:510},deviceScaleFactor:1,hasTouch:touch,isMobile:touch,...(touch?{userAgent:'Mozilla/5.0 (Linux; Android 13; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Mobile Safari/537.36'}:{})});
    const click=async(x,y)=>touch?page.touchscreen.tap(x,y):page.mouse.click(x,y);
    const errors=[],logs=[];page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>logs.push(m.text()));
    await page.route('https://sdk.crazygames.com/crazygames-sdk-v3.js',route=>process.env.DRILL_TEST_OFFLINE?route.abort():route.fulfill({status:200,contentType:'application/javascript',body:mock}));
    await page.goto('http://localhost:'+server.address().port+'/?sdk_debug=true');
    await page.waitForFunction(()=>document.querySelector('canvas')?.classList.contains('drill-portrait-canvas'),null,{timeout:180000});
    if(process.env.DRILL_TEST_OFFLINE) await page.waitForFunction(()=>window.__drillUnity!=null,null,{timeout:180000});
    else await page.waitForFunction(()=>typeof window.__settings==='function',null,{timeout:180000});
    for(const [width,height] of [[907,510],[1216,684],[800,450],[360,640]]){
      await page.setViewportSize({width,height});
      const actual=await page.locator('canvas').boundingBox();
      const expected=width>height?height*9/16:width;
      if(Math.abs(actual.width-expected)>2||Math.abs(actual.height-height)>2)throw Error('Viewport '+width+'x'+height+': '+JSON.stringify(actual));
      console.log('PASS viewport '+width+'x'+height+' -> '+Math.round(actual.width)+'x'+Math.round(actual.height));
    }
    await page.screenshot({path:'Temp/CrazyGamesCurrent-test.png'});
    await page.setViewportSize({width:907,height:510});
    const game=await page.locator('canvas').boundingBox();
    if(process.env.DRILL_TEST_OFFLINE)await page.waitForTimeout(3000);
    await page.screenshot({path:'Temp/CrazyGamesCurrent-landscape.png'});
    if (process.env.DRILL_TEST_SHOP) {
      await click(game.x+game.width*.28,game.y+game.height*.52);
      await page.waitForTimeout(process.env.DRILL_TEST_NETWORK?12000:1800);
      if(process.env.DRILL_TEST_ARTIFACTS){await click(game.x+game.width*.74,game.y+game.height*.12);await page.waitForTimeout(500);}
      await page.screenshot({path:'Temp/CrazyGamesCurrent-shop.png'});
      if(process.env.DRILL_TEST_NETWORK)console.log('SHOP REQUESTS '+JSON.stringify(served)+'\nLOGS '+logs.slice(-30).join('\n'));
      if(process.env.DRILL_TEST_REOPEN){
        const before=served.filter(x=>x.name.endsWith('.bundle')).length;
        await click(game.x+game.width*.93,game.y+game.height*.045);await page.waitForTimeout(700);
        await click(game.x+game.width*.28,game.y+game.height*.52);await page.waitForTimeout(2000);
        await page.screenshot({path:'Temp/CrazyGamesCurrent-shop-reopen.png'});
        if(served.filter(x=>x.name.endsWith('.bundle')).length!==before)throw Error('Reopening shop unexpectedly downloaded another bundle');
        console.log('PASS reopening did not download bundles again');
      }
      console.log('Shop screenshot captured');
      return;
    }
    if (process.env.DRILL_TEST_WORKSHOP) {
      await click(game.x+game.width*.73,game.y+game.height*.52);
      await page.waitForTimeout(process.env.DRILL_TEST_NETWORK?12000:1800);
      await page.screenshot({path:'Temp/CrazyGamesCurrent-workshop.png'});
      if(process.env.DRILL_TEST_NETWORK)console.log('WORKSHOP REQUESTS '+JSON.stringify(served)+'\nLOGS '+logs.slice(-30).join('\n'));
      console.log('Workshop screenshot captured');
      return;
    }
    if (process.env.DRILL_TEST_PILOT) {
      await click(game.x+game.width*.83,game.y+game.height*.18);
      await page.waitForTimeout(1200);
      await page.screenshot({path:'Temp/CrazyGamesCurrent-pilot.png'});
      console.log('Pilot selection screenshot captured');
      return;
    }
    if (process.env.DRILL_TEST_SETTINGS) {
      await click(game.x+game.width*.06,game.y+game.height*.125);
      await page.waitForTimeout(1000);
      await page.screenshot({path:'Temp/CrazyGamesCurrent-settings.png'});
      await click(game.x+game.width*.5,game.y+game.height*.614);
      await page.waitForTimeout(1000);
      await page.screenshot({path:'Temp/CrazyGamesCurrent-settings-ru.png'});
      await page.reload();
      await page.waitForFunction(()=>typeof window.__settings==='function',null,{timeout:180000});
      await click(game.x+game.width*.06,game.y+game.height*.125);
      await page.waitForTimeout(1000);
      await page.screenshot({path:'Temp/CrazyGamesCurrent-settings-reload.png'});
      console.log('Settings screenshots captured before and after reload');
      return;
    }
    // A new profile departs directly. The first item choice happens underground.
    await page.waitForTimeout(1400);
    await click(game.x+game.width*.5,game.y+game.height*.94);
    if(process.env.DRILL_TEST_OFFLINE){
      await page.waitForTimeout(8000);
      await page.screenshot({path:'Temp/CrazyGamesCurrent-offline.png'});
      console.log('SDK script blocked: captured the first descent');
      return;
    }
    try {await page.waitForFunction(()=>window.__events.includes('start'),null,{timeout:30000});}
    catch(e){await page.screenshot({path:'Temp/CrazyGamesCurrent-after-click.png'});console.log('Unity logs:',logs.slice(-20).join('\n'));throw e;}
    if(process.env.DRILL_TEST_NETWORK){const start=await page.evaluate(()=>window.__startAt);const initial=served.filter(x=>x.started<=start);console.log('LOCAL BEFORE GAMEPLAY: '+JSON.stringify({bytes:initial.reduce((n,x)=>n+x.bytes,0),files:initial}));}
    await page.waitForTimeout(4000);
    await click(game.x+game.width*.925,game.y+game.height*.95);
    await page.waitForFunction(()=>window.__events.includes('stop'),null,{timeout:10000});
    await page.waitForTimeout(600);
    await page.keyboard.press('Escape',{delay:150});
    await page.waitForFunction(()=>window.__events.filter(x=>x==='start').length>=2,null,{timeout:10000});
    console.log('PASS SDK events: '+(await page.evaluate(()=>window.__events.join(' -> '))));
    if(process.env.DRILL_TEST_SAVE) {
      await page.waitForTimeout(8000);
      if(process.env.DRILL_TEST_NETWORK){const music=served.filter(x=>x.name.toLowerCase().includes('drillrunmusic')&&x.name.endsWith('.bundle'));if(!music.length)throw Error('Run music bundle was not requested after gameplay started');console.log('PASS run music requested after gameplay: '+JSON.stringify(music));}
      await page.setViewportSize({width:375,height:667});
      await page.waitForTimeout(800);
      const session=touch?await page.context().newCDPSession(page):null;
      for(let i=0;i<5;i++){
        if(touch){
          for(const [type,y] of [['touchStart',257],['touchMove',344],['touchEnd',0]]){
            await session.send('Input.dispatchTouchEvent',{type,touchPoints:y?[{x:186,y}]:[]});
            await page.waitForTimeout(130);
          }
        }else await page.keyboard.press('ArrowDown',{delay:150});
        await page.waitForTimeout(330);
      }
      await page.screenshot({path:'Temp/CrazyGamesCurrent-moved.png'});
      await page.evaluate(()=>window.__drillUnity.SendMessage('Player','TakeDamage',100));
      await page.waitForFunction(()=>window.__events.at(-1)==='stop',null,{timeout:10000});
      await page.waitForTimeout(4000);
      await page.screenshot({path:'Temp/CrazyGamesCurrent-results.png'});
      const records=await page.evaluate(async()=>{
        const output=[];
        for(const info of await indexedDB.databases()){
          const db=await new Promise((ok,bad)=>{const r=indexedDB.open(info.name);r.onsuccess=()=>ok(r.result);r.onerror=()=>bad(r.error);});
          for(const store of db.objectStoreNames){
            const rows=await new Promise((ok,bad)=>{const r=db.transaction(store,'readonly').objectStore(store).getAll();r.onsuccess=()=>ok(r.result);r.onerror=()=>bad(r.error);});
            for(const row of rows){let value=row?.contents??row;if(value instanceof Blob)value=await value.arrayBuffer();if(typeof value==='string')output.push(value);else if(value instanceof ArrayBuffer||ArrayBuffer.isView(value))output.push(new TextDecoder().decode(value));}
          }
          db.close();
        }
        return output;
      });
      const texts=[];
      for(const raw of records){texts.push(raw);for(const m of raw.matchAll(/[A-Za-z0-9+/=]{48,}/g)){try{texts.push(Buffer.from(m[0],'base64').toString('utf8'));}catch{}}}
      const save=texts.find(x=>x.includes('paidRunNumber'));
      if(!save)throw Error('Economy record not found in IndexedDB after death');
      const depth=Number(save.match(/"lastDepth"\s*:\s*([\d.]+)/)?.[1]);
      if(!(depth>0 && Number.isInteger(depth)))throw Error('Expected whole metres after completed steps, got '+depth);
      console.log('PASS saved depth '+depth+' m');
      await page.reload();await page.waitForFunction(()=>typeof window.__settings==='function',null,{timeout:180000});
      await page.waitForTimeout(1800);
      await page.screenshot({path:'Temp/CrazyGamesCurrent-save-reload.png'});
      console.log('PASS economy record exists in IndexedDB after a completed run; reload completed');
    }
    if(errors.length)throw Error('Page errors: '+errors.join('; '));
    console.log('PASS WebGL loaded and SDK initialized; frame responded to viewport changes (CrazyGames SDK mocked)');
  } finally { if(browser)await browser.close(); server.close(); }
})().catch(e=>{console.error(e.stack||e);process.exitCode=1;server.close();});
