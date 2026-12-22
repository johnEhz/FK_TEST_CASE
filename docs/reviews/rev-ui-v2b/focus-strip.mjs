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
  else if (d.method === 'Network.responseReceived') net.push(d.params.response.url);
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

await nav('/login');
await setv('#email', 'proveedor1@demo.test'); await setv('#password', pw); await sleep(300);
await click('button[type=submit]'); await sleep(2500);
await click('#sel-INV-003'); await sleep(400);
await ev(`document.querySelector('.strip-action .btn-primary').focus()`); await sleep(200);
await send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Shift', code: 'ShiftLeft', windowsVirtualKeyCode: 16 });
await send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Shift', code: 'ShiftLeft', windowsVirtualKeyCode: 16 });
L('foco simular: ' + await ev(`(()=>{const e=document.activeElement;const s=getComputedStyle(e);return e.textContent.trim()+' | '+s.outlineStyle+' '+s.outlineWidth+' '+s.outlineColor+' off '+s.outlineOffset+' matches focus-visible='+e.matches(':focus-visible')})()`));
await shot('11-foco-simular-strip');
ws.close(); chrome.kill(); process.exit(0);
