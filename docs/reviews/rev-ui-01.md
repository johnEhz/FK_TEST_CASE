# REV-UI-01: revisión de `feature/frontend-fix-ui-01`

- **Revisado:** `origin/feature/frontend-fix-ui-01` @ `f7ed7d6` (2 commits sobre release `4c6429c`). Rama de revisión: `test/rev-ui-01`.
- **Veredicto: APROBADO para fusionar.** Sin hallazgos altos ni medios. 1 baja nueva.

## Cierre de hallazgos de REV-UI

| Id | Estado | Evidencia |
|---|---|---|
| UI-01 Desglose en móvil | Cerrado | A 360 px cada factura es una tarjeta con etiqueta y valor por fila; sin desborde horizontal (`overflow-x=0`). `m360-05-cotizacion-completa.png`. A 1280 px sigue la tabla (`d1280-04-cotizacion-arriba.png`). |
| UI-02 Estado leído una vez | Cerrado | Se quitó el texto oculto de `negotiation-detail-page.html`; queda el resumen. En la cotización el texto "Estado:" aparece 1 vez. La página de detalle no se recorrió en pantalla: verificado por código y por `negotiation-detail-page.spec.ts` (verde). |
| UI-03 Cabecera Valor | Cerrado | `th` Valor tiene `class="num"` (medido en el DOM) y se ve alineada a la derecha a 1280 px. |
| UI-05 Barras fijas | Cerrado, con una observación (UI-07) | A 360 px al final de la lista y de la cotización, el último contenido queda sobre la barra fija, no debajo (`m360-02-lista-fin.png`, `m360-06-cotizacion-fin.png`). `body` tiene `padding-bottom` 120 px. |
| UI-06 WOFF2 | Cerrado | Red: `200 font/woff2 .../media/Manrope-VariableFont_wght-ETLV5QWN.woff2` (53.764 bytes, cabecera mágica `wOF2`). `document.fonts`: `Manrope:loaded`. El TTF (164.700 bytes, `application/octet-stream`) queda de respaldo y no se pidió. |

## Hallazgos nuevos

| Id | Severidad | Dónde | Hallazgo | Sugerencia |
|---|---|---|---|---|
| UI-07 | Baja | `frontend/src/index.html` (meta viewport) | Falta `viewport-fit=cover`. Sin él, `env(safe-area-inset-bottom)` vale 0 en iPhone y el espacio extra bajo las barras no se aplica. No se puede ver en Chrome de escritorio; sin impacto en Android ni escritorio. | Añadir `, viewport-fit=cover` al meta viewport. |
| UI-04 | Baja (sin cambio) | CSP `style-src 'unsafe-inline'` | Ya existía; la rama no la toca. | Documentar en el ADR. |

## Comprobaciones

- **Estructura:** los 9 archivos tocados son HTML, CSS, un `.ts` (solo se quita un import y una entrada de `imports`) y el WOFF2. Sin `template:` ni `styles:` en línea; un tipo por archivo se mantiene.
- **Dinero:** la rama no calcula nada. Las cifras salen del backend con `currency`. Revisé a mano: INV-010 7.500,00 a 49 días, 10,50 %: descuento 107,19, comisión 37,50, neto 7.355,31; INV-011: 385,00, 150,00, 29.465,00; totales 492,19 / 187,50 / 36.820,31. Coinciden.
- **CSP:** `nginx-security-headers.conf` y `nginx.conf` sin cambios (`git diff 4c6429c..f7ed7d6`). La CSP servida es la misma; la fuente carga con `default-src 'self'`.
- **Etiquetas móviles:** vienen de `data-label` fijo en HTML y se muestran con `attr()`. Solo texto estático.

## Pruebas ejecutadas

| Qué | Comando | Resultado |
|---|---|---|
| Unitarias | `ng test --watch=false` (en `frontend/`) | 29 archivos, 92 de 92 verdes |
| Build | `ng build` | correcto |
| Recorrido visual | Chrome headless por CDP (`rev-ui-01/walk.mjs`), proyecto compose `prontopago-rev` (puertos 14200, 15080, 15432), proveedor2, INV-010 e INV-011 | Capturas a 360 y 1280 px de lista y cotización; logs `recorrido-360.log.txt` y `recorrido-1280.log.txt` |

Tras el recorrido se bajó el proyecto con `docker compose -p prontopago-rev down -v` y se borró la imagen `prontopago-rev-web:local`. El stack `prontopago` del usuario no se tocó.

## No verificado

- Pantalla de detalle de negociación con el nuevo CSS (solo código y pruebas).
- Safe area real en iPhone (UI-07), lector de pantalla, Safari y Firefox.
- Pruebas de aceptación del backend: no aplican, la rama solo cambia frontend.
- La API del recorrido usó la imagen local `prontopago-api:local` ya construida.
