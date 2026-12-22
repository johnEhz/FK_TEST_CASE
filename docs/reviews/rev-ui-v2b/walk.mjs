// Recorrido rev-ui-v2b. Uso: node walk.mjs <ancho> <alto> <salida> <clave> (clave de la semilla por argumento; no se guarda).
import { spawn } from 'node:child_process';
import fs from 'node:fs';
const [, , W, H, out, pw] = process.argv;
const BASE = 'http://localhost:14200';
const port = 9400 + (Number(W) % 100);
const chrome = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe', ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${process.env.TEMP}/rev-ui-v2b/prof${W}`, '--no-first-run', '--disable-gpu', 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let list;
for (let i = 0; i < 40; i++) { try { list = await (await fetch(`http://127.0.0.1:${port}/json`)).json(); break; } catch { await sleep(250); } }
const page = list.find((t) => t.type === 'page');
const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise((r) => (ws.onopen = r));
let id = 0; const pend = new Map(); const net = []; const cons = [];
ws.onmessage = (m) => {
  const d = JSON.parse(m.data);
  if (d.id && pend.has(d.id)) { pend.get(d.id)(d); pend.delete(d.id); }
  else if (d.method === 'Network.responseReceived') { net.push(d.params.response.url); if (d.params.response.status >= 400) cons.push('HTTP ' + d.params.response.status + ' ' + d.params.response.url); }
  else if (d.method === 'Runtime.consoleAPICalled' || d.method === 'Log.entryAdded') cons.push(JSON.stringify(d.params).slice(0, 300));
};
const send = (method, params = {}) => new Promise((r) => { const i = ++id; pend.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const ev = async (expr) => { const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }); return r.result?.result?.value ?? JSON.stringify(r.result?.exceptionDetails?.text); };
const log = []; const L = (s) => { console.log(`[${W}] ${s}`); log.push(`[${W}] ${s}`); };
await send('Page.enable'); await send('Network.enable'); await send('Runtime.enable'); await send('Log.enable');
const metrics = () => send('Emulation.setDeviceMetricsOverride', { width: +W, height: +H, deviceScaleFactor: 1, mobile: +W < 600 });
await metrics();
const P = W === '360' ? 'm360' : 'd' + W;
const shot = async (name) => { const r = await send('Page.captureScreenshot', { format: 'png' }); fs.writeFileSync(`${out}/${P}-${name}.png`, Buffer.from(r.result.data, 'base64')); };
const full = async (name) => { const h = await ev('document.documentElement.scrollHeight'); await send('Emulation.setDeviceMetricsOverride', { width: +W, height: Math.min(h, 2200), deviceScaleFactor: 1, mobile: +W < 600 }); await sleep(300); await shot(name); await metrics(); await sleep(300); };
const nav = async (p) => { await send('Page.navigate', { url: BASE + p }); await sleep(1800); };
const click = (sel) => ev(`(()=>{const e=[...document.querySelectorAll(${JSON.stringify(sel)})].find(x=>x.offsetParent!==null||getComputedStyle(x).position==='fixed');if(!e)return 'no '+${JSON.stringify(sel)};e.click();return 'ok'})()`);
const clickText = (sel, t) => ev(`(()=>{const e=[...document.querySelectorAll(${JSON.stringify(sel)})].find(x=>x.textContent.trim().includes(${JSON.stringify(t)})&&(x.offsetParent!==null||getComputedStyle(x).position==='fixed'));if(!e)return 'no '+${JSON.stringify(t)};e.click();return 'ok'})()`);
const setv = (sel, v) => ev(`(()=>{const e=document.querySelector(${JSON.stringify(sel)});e.value=${JSON.stringify(v)};e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));return e.value})()`);
const ovf = async (n) => L(`${n}: overflow-x=` + await ev('document.documentElement.scrollWidth-document.documentElement.clientWidth'));
const txt = async (n) => L(`${n} texto: ` + await ev(`document.body.innerText.replace(/\\s+/g,' ').slice(0,900)`));
const fixed = async (n) => L(`${n} barras fijas / contenido: ` + await ev(`(()=>{window.scrollTo(0,document.documentElement.scrollHeight);const f=[...document.querySelectorAll('*')].filter(e=>getComputedStyle(e).position==='fixed'&&e.offsetHeight>0).map(e=>({c:e.className||e.tagName,top:Math.round(e.getBoundingClientRect().top),h:Math.round(e.getBoundingClientRect().height)}));const vis=[...document.querySelectorAll('main *')].filter(e=>e.children.length===0&&e.getBoundingClientRect().height>0&&getComputedStyle(e).position!=='fixed');const mb=Math.max(...vis.map(e=>e.getBoundingClientRect().bottom));return JSON.stringify({vh:innerHeight,fixed:f,lowestContent:Math.round(mb)})})()`));
const focusProbe = async (n) => {
  await ev('document.body.focus()');
  const res = [];
  for (let i = 0; i < 6; i++) {
    await send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Tab', code: 'Tab', windowsVirtualKeyCode: 9 });
    await send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Tab', code: 'Tab', windowsVirtualKeyCode: 9 });
    await sleep(120);
    res.push(await ev(`(()=>{const e=document.activeElement;const s=getComputedStyle(e);return (e.tagName+'.'+(e.className||'')+' "'+(e.textContent||'').trim().slice(0,20)+'" outline='+s.outlineStyle+' '+s.outlineWidth+' '+s.outlineColor)})()`));
  }
  L(`${n} foco con Tab:\n  ` + res.join('\n  '));
};

const ONLY_OP = !!process.env.ONLY_OP; const USER = process.env.SUP || 'proveedor2@demo.test';
if (!ONLY_OP) {
// 1. login (sin sesi├│n)
await nav('/login');
await shot('01-login');
await ovf('login'); await txt('login');
L('fuente: ' + await ev(`document.fonts.check('16px Manrope')`));
await focusProbe('login');
await shot('01b-login-foco');
// 2. proveedor
L('usuario: ' + await setv('#email', USER));
await setv('#password', pw); await sleep(300);
L('submit: ' + await click('button[type=submit]')); await sleep(2500);
L('url: ' + await ev('location.href'));
await sleep(800);
await ovf('facturas'); await txt('facturas');
await shot('02-facturas-arriba');
await full('02b-facturas-completa');
await fixed('facturas'); await shot('02c-facturas-fin');
await ev('window.scrollTo(0,0)'); await sleep(300);
await focusProbe('facturas');
await shot('02d-facturas-foco');
await ev('document.activeElement.blur();window.scrollTo(0,0)');
const ids = await ev(`JSON.stringify([...document.querySelectorAll('input[id^=sel-]')].slice(0,2).map(e=>e.id))`); L('facturas elegidas: ' + ids); for (const i of JSON.parse(ids)) L('marca ' + i + ': ' + await click('#' + i)); await sleep(500);
await shot('03-facturas-elegidas');
L('simular: ' + await click(+W < 860 ? '.mobile-bar .btn-primary' : '.strip-action .btn-primary')); await sleep(3000);
L('url: ' + await ev('location.href'));
await ovf('cotizacion'); await txt('cotizacion');
await ev('window.scrollTo(0,0)'); await sleep(300);
await shot('04-cotizacion-arriba');
await full('04b-cotizacion-completa');
L('R-01 tabla: ' + await ev(`(()=>{const t=document.querySelector('table');const w=t.parentElement;const th=[...t.querySelectorAll('th')].map(x=>x.textContent.trim()+':'+Math.round(x.getBoundingClientRect().right));const nt=[...document.querySelectorAll('td[data-label=Neto],td.strong')].slice(0,1).map(x=>Math.round(x.getBoundingClientRect().right)+'/'+innerWidth);return JSON.stringify({wrapScroll:w.scrollWidth,wrapClient:w.clientWidth,tableW:t.offsetWidth,th,netoRightVsVw:nt,thead:getComputedStyle(t.querySelector('thead')).display})})()`));
L('R-02 tfoot: ' + await ev(`(()=>{const c=[...document.querySelectorAll('tfoot td')].map(x=>x.dataset.label+'|'+getComputedStyle(x,'::before').content+'|'+x.getBoundingClientRect().width);return JSON.stringify(c)})()`));
await fixed('cotizacion'); await shot('04c-cotizacion-fin');
L('confirmar: ' + await clickText('button', 'Confirmar')); await sleep(3500);
L('url tras confirmar: ' + await ev('location.href'));
await ev('window.scrollTo(0,0)'); await sleep(300);
await shot('05-cotizacion-confirmada');
L('ver negociacion: ' + await clickText('a', 'Ver negociaci')); await sleep(2500);
L('url: ' + await ev('location.href'));
await ovf('detalle'); await txt('detalle');
await ev('window.scrollTo(0,0)'); await sleep(300);
await shot('06-detalle-arriba');
await full('06b-detalle-completo');
await nav('/negotiations');
await ovf('negociaciones'); await txt('negociaciones');
await shot('07-negociaciones');
await full('07b-negociaciones-completa');
await focusProbe('negociaciones (menu y pesta├▒as)');
}
// 3. operador
if (!ONLY_OP) { L('antes de salir, consola: ' + JSON.stringify(cons.length)); L('salir: ' + await click(+W < 860 ? '.logout-mobile' : '.side .logout')); await sleep(1500); }
L('url tras salir: ' + await ev('location.href'));
await nav('/login');
await setv('#email', 'operador@demo.test'); await setv('#password', pw); await sleep(300);
L('submit operador: ' + await click('button[type=submit]')); await sleep(2500);
L('url operador: ' + await ev('location.href'));
await nav('/negotiations');
await ovf('operador-negociaciones'); await txt('operador-negociaciones');
await shot('08-operador-negociaciones');
await full('08b-operador-negociaciones-completa');
L('ver detalle (operador): ' + await clickText('a', 'Ver')); await sleep(2500);
L('url: ' + await ev('location.href'));
await ovf('operador-detalle'); await txt('operador-detalle');
await ev('window.scrollTo(0,0)'); await sleep(300);
await shot('10-operador-detalle');
await full('10b-operador-detalle-completo');
await nav('/credit');
await ovf('operador-cupo'); await txt('operador-cupo');
await shot('09-operador-cupo');
await full('09b-operador-cupo-completo');
// ruta no permitida: operador abre /invoices
await nav('/invoices');
L('operador en /invoices -> ' + await ev('location.pathname'));
const hosts = [...new Set(net.map((u) => new URL(u).origin))];
L('origenes de red: ' + JSON.stringify(hosts));
L('consola: ' + JSON.stringify(cons.slice(0, 8)));
fs.writeFileSync(`${out}/recorrido-${ONLY_OP ? 'op-' : ''}${W}.log.txt`, log.join('\n'));
ws.close(); chrome.kill();
process.exit(0);

