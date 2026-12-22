// Recorrido REV-MR2. Uso: node walk.mjs <ancho> <alto> <salida> <clave>   (la clave llega por argumento; no se guarda)
import { spawn } from 'node:child_process';
import fs from 'node:fs';
const [, , W, H, out, pw] = process.argv;
const BASE = 'http://localhost:14201';
const port = 9500 + (Number(W) % 100);
const chrome = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe', ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${process.env.TEMP}/rev-mr2/prof${W}`, '--no-first-run', '--disable-gpu', 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let list;
for (let i = 0; i < 40; i++) { try { list = await (await fetch(`http://127.0.0.1:${port}/json`)).json(); break; } catch { await sleep(250); } }
const ws = new WebSocket(list.find((t) => t.type === 'page').webSocketDebuggerUrl);
await new Promise((r) => (ws.onopen = r));
let id = 0; const pend = new Map(); const cons = [];
ws.onmessage = (m) => {
  const d = JSON.parse(m.data);
  if (d.id && pend.has(d.id)) { pend.get(d.id)(d); pend.delete(d.id); }
  else if (d.method === 'Network.responseReceived' && d.params.response.status >= 400) cons.push('HTTP ' + d.params.response.status + ' ' + d.params.response.url);
  else if (d.method === 'Runtime.consoleAPICalled' || d.method === 'Log.entryAdded') cons.push(JSON.stringify(d.params).slice(0, 250));
};
const send = (method, params = {}) => new Promise((r) => { const i = ++id; pend.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const ev = async (expr) => { const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }); return r.result?.result?.value ?? JSON.stringify(r.result?.exceptionDetails?.text); };
const log = []; const L = (s) => { console.log(`[${W}] ${s}`); log.push(`[${W}] ${s}`); };
await send('Page.enable'); await send('Network.enable'); await send('Runtime.enable'); await send('Log.enable');
const metrics = (w = +W, h = +H) => send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 1, mobile: w < 600 });
await metrics();
const shot = async (name) => { const r = await send('Page.captureScreenshot', { format: 'png' }); fs.writeFileSync(`${out}/${W}-${name}.png`, Buffer.from(r.result.data, 'base64')); };
const nav = async (p) => { await send('Page.navigate', { url: BASE + p }); await sleep(1800); };
const clickSel = (sel, text) => ev(`(()=>{const e=[...document.querySelectorAll(${JSON.stringify(sel)})].find(x=>(!${JSON.stringify(text)}||x.textContent.trim().includes(${JSON.stringify(text)}))&&(x.offsetParent!==null||getComputedStyle(x).position==='fixed'));if(!e)return 'no '+${JSON.stringify(sel + (text || ''))};e.click();return 'ok'})()`);
const setv = (sel, v) => ev(`(()=>{const e=document.querySelector(${JSON.stringify(sel)});e.value=${JSON.stringify(v)};e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));return 'ok'})()`);
const ovf = async (n) => L(`${n}: overflow-x=` + await ev('document.documentElement.scrollWidth-document.documentElement.clientWidth'));
const center0 = async (sel) => JSON.parse(await ev(`(()=>{const e=document.querySelector(${JSON.stringify(sel)});e.scrollIntoView({block:'center'});const r=e.getBoundingClientRect();return JSON.stringify({x:r.left+r.width/2,y:r.top+r.height/2})})()`));
const center = async (sel) => { await center0(sel); await sleep(900); return center0(sel); };
const mouse = (type, x, y) => send('Input.dispatchMouseEvent', { type, x, y, button: type === 'mouseMoved' ? 'none' : 'left', clickCount: type === 'mouseMoved' ? 0 : 1 });
const press = async (x, y) => { if (+W < 600) { await ev(`(()=>{const e=document.elementFromPoint(${x},${y}).closest('button');e.focus();e.click()})()`); } else { await mouse('mousePressed', x, y); await mouse('mouseReleased', x, y); } };
const realClick = async (x, y) => { await mouse('mouseMoved', x, y); await mouse('mousePressed', x, y); await mouse('mouseReleased', x, y); await sleep(250); };

// 1. Login: tarjeta con usuario de dos roles
await nav('/login');
await shot('01-login');
const card = (n) => ev(`(()=>{const s=document.querySelector('.split').getBoundingClientRect();const b=document.querySelector('button[type=submit]').getBoundingClientRect();const f=document.querySelector('.entrar');return JSON.stringify({vw:innerWidth,vh:innerHeight,cardTop:Math.round(s.top),cardBottom:Math.round(s.bottom),btnBottom:Math.round(b.bottom),btnInsideCard:b.bottom<=s.bottom&&b.top>=s.top,docScrollH:document.documentElement.scrollHeight,entrar:!!f})})()`);
L('login un rol (S-001 elegido por defecto): ' + await card());
L('elegir mixto: ' + await clickSel('.acct', 'mixto@'));
await sleep(400);
L('login mixto: ' + await card());
await shot('02-login-mixto');
await ovf('login');
L('elegir proveedor1: ' + await clickSel('.acct', 'proveedor1@'));
L('login proveedor1 (un rol): ' + await card());
await clickSel('.acct', 'mixto@'); await sleep(300);
await setv('#password', pw); await sleep(300);
L('submit: ' + await clickSel('button[type=submit]')); await sleep(2500);
L('url: ' + await ev('location.pathname'));

// 2. Facturas: select-field aria-controls
await nav('/invoices');
await shot('03-facturas');
L('combobox cerrados (aria-controls): ' + await ev(`JSON.stringify([...document.querySelectorAll('[role=combobox]')].map(e=>({id:e.id,expanded:e.getAttribute('aria-expanded'),controls:e.getAttribute('aria-controls')})))`));
const cb = await ev(`document.querySelector('[role=combobox]')?.id`);
L('abrir primer combobox: ' + await clickSel('#' + cb));
await sleep(300);
L('combobox abierto: ' + await ev(`(()=>{const e=document.querySelector('#${cb}');const c=e.getAttribute('aria-controls');return JSON.stringify({expanded:e.getAttribute('aria-expanded'),controls:c,listExists:!!(c&&document.getElementById(c))})})()`));
await shot('04-select-abierto');
await ev(`document.querySelector('#${cb}').focus()`);
await send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
await send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
await sleep(250);
L('combobox tras Escape: ' + await ev(`(()=>{const e=document.querySelector('#${cb}');return JSON.stringify({expanded:e.getAttribute('aria-expanded'),controls:e.getAttribute('aria-controls')})})()`));

// 3. Tooltip: raton real (mover, clic, clic), posicion frente a "Por pagina" y al borde derecho
const infos = JSON.parse(await ev(`JSON.stringify([...document.querySelectorAll('app-tooltip .info')].map(e=>e.getAttribute('aria-describedby')))`));
L('tooltips en la pagina: ' + infos.length);
const tipState = (id) => ev(`(()=>{const b=document.querySelector('button.info[aria-describedby="${id}"]');const t=document.getElementById('${id}');const r=t.getBoundingClientRect();const pp=[...document.querySelectorAll('*')].find(e=>e.children.length===0&&/Por p.gina/i.test(e.textContent));const q=pp?pp.getBoundingClientRect():null;const ov=q?!(r.right<=q.left||r.left>=q.right||r.bottom<=q.top||r.top>=q.bottom):null;return JSON.stringify({expanded:b.getAttribute('aria-expanded'),open:t.classList.contains('open'),left:Math.round(r.left),right:Math.round(r.right),top:Math.round(r.top),bottom:Math.round(r.bottom),vw:document.documentElement.clientWidth,dentroDerecha:r.right<=document.documentElement.clientWidth&&r.left>=0,tapaPorPagina:ov,porPagina:q?[Math.round(q.left),Math.round(q.top)]:null})})()`);
if (infos.length) {
  const sel = `button.info[aria-describedby="${infos[0]}"]`;
  const c = await center(sel); await sleep(200);
  L('boton en ' + JSON.stringify(c) + ', elemento en ese punto: ' + await ev(`(()=>{const e=document.elementFromPoint(${c.x},${c.y});return e?e.tagName+'.'+(e.getAttribute('class')||''):'nada'})()`) + ', scrollY=' + await ev('scrollY'));
  await mouse('mouseMoved', 5, 5); await sleep(150);
  await mouse('mouseMoved', c.x, c.y); await sleep(250);
  L('1 hover: ' + await tipState(infos[0]));
  await shot('05-tooltip-hover');
  await press(c.x, c.y); await sleep(250);
  L('2 primer clic (L-01, debe seguir abierto): ' + await tipState(infos[0]));
  await shot('06-tooltip-clic1');
  await press(c.x, c.y); await sleep(250);
  L('3 segundo clic (debe cerrar): ' + await tipState(infos[0]));
  await mouse('mouseMoved', 5, 5); await sleep(250);
  L('4 raton fuera: ' + await tipState(infos[0]));
  // foco por teclado: Tab hasta el boton, luego clic
  await ev(`document.querySelector('${sel}').focus()`); await sleep(250);
  L('5 foco: ' + await tipState(infos[0]));
  const c2 = await center(sel); await sleep(150);
  await mouse('mouseMoved', 5, 5);
  await press(c2.x, c2.y); await sleep(250);
  L('6 foco + clic (debe seguir abierto): ' + await tipState(infos[0]));
  await ev('document.activeElement.blur()');
  // cada tooltip: dentro de la ventana
  const bad = [];
  for (const t of infos.slice(0, 14)) {
    const cc = await center(`button.info[aria-describedby="${t}"]`); await sleep(120);
    await mouse('mouseMoved', 5, 5); await sleep(100);
    await mouse('mouseMoved', cc.x, cc.y); await sleep(220);
    const s = JSON.parse(await tipState(t));
    if (!s.dentroDerecha || s.tapaPorPagina) bad.push({ t, ...s });
  }
  L(`tooltips con problema de borde o que tapan "Por pagina" (de ${Math.min(14, infos.length)} probados): ` + JSON.stringify(bad));
  // Ultimo tooltip de la pagina en pantalla, con "Por pagina" visible
  await ev(`(()=>{const p=[...document.querySelectorAll('*')].find(e=>e.children.length===0&&/Por p.gina/i.test(e.textContent));if(p)p.scrollIntoView({block:'center'})})()`); await sleep(300);
  const near = JSON.parse(await ev(`JSON.stringify([...document.querySelectorAll('app-tooltip .info')].map(e=>({id:e.getAttribute('aria-describedby'),y:e.getBoundingClientRect().top})).filter(x=>x.y>0&&x.y<innerHeight).map(x=>x.id))`));
  L('tooltips visibles junto a "Por pagina": ' + near.length);
  if (near.length) {
    const t = near[near.length - 1]; const cc = await center(`button.info[aria-describedby="${t}"]`); await sleep(200);
    await mouse('mouseMoved', 5, 5); await sleep(100); await mouse('mouseMoved', cc.x, cc.y); await sleep(300);
    L('ultimo tooltip visible: ' + await tipState(t));
    await shot('07-tooltip-junto-a-paginacion');
  }
}

// 4. Cambio de rol y Negociaciones
await mouse('mouseMoved', 5, 5);
await nav('/invoices');
L('conmutador visible: ' + await ev(`JSON.stringify([...document.querySelectorAll('.switcher')].map(e=>({vis:e.offsetParent!==null,w:Math.round(e.getBoundingClientRect().width)})))`));
await shot('08-antes-cambio-rol');
L('cambiar a Operador: ' + await clickSel('.switcher .seg', 'Operador')); await sleep(2500);
L('url tras cambio: ' + await ev('location.pathname'));
await ovf('tras cambio');
await shot('09-operador-tras-cambio');
await nav('/negotiations');
await ovf('negociaciones');
L('negociaciones texto: ' + await ev(`document.body.innerText.replace(/\\s+/g,' ').slice(0,500)`));
await shot('10-negociaciones');
L('consola/red: ' + JSON.stringify(cons.slice(0, 6)));
fs.writeFileSync(`${out}/recorrido-${W}.log.txt`, log.join('\n'));
ws.close(); chrome.kill();
process.exit(0);


