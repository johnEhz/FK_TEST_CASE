# AI usage: REV-UI-V2

- **Herramienta y modelo:** Kiro Crew, agente `pp-qa-security`, modelo elegido por el servidor (Auto).
- **Prompt recibido (anonimizado):** revisar `feature/frontend-ui-v2` (c78fed7, 5 commits sobre `feature/frontend-fix-ui-01`): rediseño financiero con login dividido, menú lateral, migas, tarjeta de cupo, insignias, pestañas móviles e íconos SVG propios; comparar con cuatro imágenes de referencia del usuario; comprobar que no inventa datos ni calcula dinero, sin plantillas en línea, sin dependencias ni CDN, CSP igual, rutas y servicios sin cambio, contraste AA, foco visible y arreglos UI-01..06; recorrido con capturas a 1280 y 360 px; correr `ng test`; no fusionar.
- **Objetivo y contexto:** decidir si el rediseño se puede fusionar en `release`.
- **Resultado:** `docs/reviews/rev-ui-v2.md` y capturas en `docs/reviews/rev-ui-v2/`. Aprobada con condiciones: 0 altos, 1 medio (R-01, Neto cortado a 1280 px en la cotización), 5 bajos.
- **Verificación hecha por el agente:** `ng test` 96 de 96; compose aparte `prontopago-rev` (puertos 14200, 15080, 15432), construido, sembrado, recorrido con Chrome headless y bajado con `down -v`; contraste calculado con las fórmulas WCAG; CSP leída de la respuesta; revisión del diff. Lo no ejecutado está en la sección «No verificado» de la revisión.
- **Decisión del candidato:**
