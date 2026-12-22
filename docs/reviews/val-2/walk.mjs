// Recorrido VAL-2 (tooltip de FIX-N). Uso: node walk.mjs <ancho> <alto> <salida>
// La clave llega por la variable de entorno VAL2_PW; no se guarda ni se imprime.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
const [, , W, H, out] = process.argv;
const pw = process.env.VAL2_PW;
const BASE = 'http://localhost:4280';
const port = 9600 + (Number(W) % 100);
const chrome = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe', ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${process.env.TEMP}/val2/prof${W}`, '--no-first-run', '--disable-gpu', 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let list;
for (let i = 0; i < 40; i++) { try { list = await (await fetch(`http://127.0.0.1:${port}/json`)).json(); break; } catch { await sleep(250); } }
const ws = new WebSocket(list.find((t) => t.type === 'page').webSocketDebuggerUrl);
await new Promise((r) => (ws.onopen = r));
let id = 0; const pend = new Map();
ws.onmessage = (m) => { const d = JSON.parse(m.data); if (d.id && pend.has(d.id)) { pend.get(d.id)(d); pend.delete(d.id); } };
const send = (method, params = {}) => new Promise((r) => { const i = ++id; pend.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const ev = async (expr) => { const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }); return r.result?.result?.value ?? JSON.stringify(r.result?.exceptionDetails?.text); };
const log = []; const L = (s) => { console.log(`[${W}] ${s}`); log.push(`[${W}] ${s}`); };
await send('Page.enable'); await send('Runtime.enable');
await send('Emulation.setDeviceMetricsOverride', { width: +W, height: +H, deviceScaleFactor: 1, mobile: +W < 600 });
const shot = async (name) => { const r = await send('Page.captureScreenshot', { format: 'png' }); fs.writeFileSync(`${out}/${W}-${name}.png`, Buffer.from(r.result.data, 'base64')); };
const nav = async (p) => { await send('Page.navigate', { url: BASE + p }); await sleep(2000); };
const clickSel = (sel, text) => ev(`(()=>{const e=[...document.querySelectorAll(${JSON.stringify(sel)})].find(x=>!${JSON.stringify(text)}||x.textContent.trim().includes(${JSON.stringify(text)}));if(!e)return 'no';e.click();return 'ok'})()`);
const mouse = (type, x, y) => send('Input.dispatchMouseEvent', { type, x, y, button: type === 'mouseMoved' ? 'none' : 'left', clickCount: type === 'mouseMoved' ? 0 : 1 });

await nav('/login');
L('cuenta: ' + await clickSel('.acct', 'proveedor1@'));
await sleep(300);
await ev(`(()=>{const e=document.querySelector('#password');e.value=${JSON.stringify(pw)};e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}))})()`);
await sleep(300);
L('submit: ' + await clickSel('button[type=submit]')); await sleep(2500);
L('url: ' + await ev('location.pathname'));
await nav('/invoices');
const ids = JSON.parse(await ev(`JSON.stringify([...document.querySelectorAll('app-tooltip .info')].map(e=>e.getAttribute('aria-describedby')))`));
L('tooltips (facturas no elegibles) en la pagina: ' + ids.length + ' ' + JSON.stringify(ids));
const pos = (t) => `(()=>{const b=document.querySelector('button.info[aria-describedby="${t}"]');b.scrollIntoView({block:'center'});const r=b.getBoundingClientRect();return JSON.stringify({x:r.left+r.width/2,y:r.top+r.height/2})})()`;
const hit = (a, b) => !(a.right <= b.left || a.left >= b.right || a.bottom <= b.top || a.top >= b.bottom);
const state = (t) => ev(`(()=>{const R=e=>{const r=e.getBoundingClientRect();return {left:r.left,right:r.right,top:r.top,bottom:r.bottom}};
const tip=document.getElementById('${t}');const row=tip.closest('li.inv-row');const due=row.querySelector('.inv-due');
const pp=[...document.querySelectorAll('*')].find(e=>e.children.length===0&&/Por p.gina/i.test(e.textContent));
const prev=row.previousElementSibling;const hdr=document.querySelector('header,.topbar,.app-header,app-shell header');
const above=document.elementsFromPoint((R(tip).left+R(tip).right)/2,Math.max(1,R(tip).top-2)).slice(0,3).map(e=>e.tagName+'.'+(e.getAttribute('class')||'').split(' ')[0]);
return JSON.stringify({open:tip.classList.contains('open'),tip:R(tip),due:R(due),row:R(row),pp:pp?R(pp):null,prevRow:prev?R(prev):null,hdr:hdr?R(hdr):null,vw:document.documentElement.clientWidth,vh:innerHeight,firstRow:!prev,above})})()`).then(JSON.parse);
const verdict = (s) => {
  const o = { abierto: s.open, dentroVentana: s.tip.left >= 0 && s.tip.right <= s.vw && s.tip.top >= 0 && s.tip.bottom <= s.vh,
    tapaVencimientoDeSuFila: hit(s.tip, s.due), tapaPorPagina: s.pp ? hit(s.tip, s.pp) : null,
    tapaEncabezado: s.hdr ? hit(s.tip, s.hdr) : null, abreArribaDelIcono: s.tip.bottom <= s.row.top + 40, tapaFilaPropia: hit(s.tip, s.row) };
  return o;
};
for (let k = 0; k < ids.length; k++) {
  const t = ids[k];
  const c = JSON.parse(await ev(pos(t))); await sleep(500);
  const c2 = JSON.parse(await ev(pos(t)));
  await mouse('mouseMoved', 3, 3); await sleep(150);
  if (+W < 600) { await ev(`document.querySelector('button.info[aria-describedby="${t}"]').focus()`); } else { await mouse('mouseMoved', c2.x, c2.y); } await sleep(350);
  const s = await state(t);
  L(`tooltip ${k + 1}/${ids.length} ${t} primeraFilaDeLaLista=${s.firstRow} -> ${JSON.stringify(verdict(s))} tip=${JSON.stringify(s.tip)} vence=${JSON.stringify(s.due)} hdr=${JSON.stringify(s.hdr)} arribaDelTip=${JSON.stringify(s.above)}`);
  await shot(`tooltip-${k + 1}-${s.firstRow ? 'fila-superior' : 'fila'}`);
  await mouse('mouseMoved', 3, 3); await sleep(200);
}
// Primera fila de la lista con la pagina arriba del todo (peor caso: panel hacia arriba cerca del encabezado)
await ev('window.scrollTo(0,0)'); await sleep(300);
const firstRowTip = await ev(`(()=>{const li=document.querySelector('li.inv-row');const t=li.querySelector('app-tooltip .info');return t?t.getAttribute('aria-describedby'):'ninguno'})()`);
L('primera fila de la lista tiene tooltip: ' + firstRowTip);
const any = ids[0];
if (any) {
  await ev(`window.scrollTo(0,0)`); await sleep(200);
  const r = JSON.parse(await ev(`(()=>{const b=document.querySelector('button.info[aria-describedby="${any}"]');const r=b.getBoundingClientRect();return JSON.stringify({x:r.left+r.width/2,y:r.top+r.height/2,inView:r.top>=0&&r.bottom<=innerHeight})})()`));
  L('tooltip 1 sin desplazar (scrollY=0): ' + JSON.stringify(r));
  if (r.inView) { if (+W < 600) { await ev(`document.querySelector('button.info[aria-describedby="${any}"]').focus()`); } else { await mouse('mouseMoved', r.x, r.y); } await sleep(350); const s = await state(any); L('sin desplazar: ' + JSON.stringify(verdict(s)) + ' tip=' + JSON.stringify(s.tip)); await shot('tooltip-sin-scroll'); }
}
fs.writeFileSync(`${out}/recorrido-${W}.log.txt`, log.join('\n'));
ws.close(); chrome.kill();
process.exit(0);

