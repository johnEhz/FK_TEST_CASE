# AI usage: REV-UI-01

- **Herramienta y modelo:** Kiro Crew, agente `pp-qa-security`, modelo elegido por el servidor (Auto).
- **Prompt recibido (anonimizado):** revisar `feature/frontend-fix-ui-01` (2 commits sobre release), comprobar el cierre de UI-01, UI-02, UI-03, UI-05 y UI-06, estructura, que no calcule dinero, CSP sin aflojar y WOFF2 servido; capturas a 360 y 1280 px de cotización y lista; no fusionar.
- **Objetivo y contexto:** decidir si los arreglos de interfaz de REV-UI se pueden fusionar en `release`.
- **Resultado:** `docs/reviews/rev-ui-01.md` y capturas en `docs/reviews/rev-ui-01/`. Aprobado, sin altos ni medios; 1 baja nueva (UI-07, falta `viewport-fit=cover`).
- **Verificación hecha por el agente:** `ng test` 92 de 92 y `ng build` correctos; recorrido en Docker (proyecto `prontopago-rev`, bajado al terminar) con Chrome headless; fuente WOFF2 medida en red (200, `font/woff2`, `Manrope:loaded`); cifras de la cotización recalculadas a mano. Lo no ejecutado está marcado en la revisión.
- **Decisión del candidato:**
