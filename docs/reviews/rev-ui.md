# REV-UI: revisión de UI-REDESIGN y FIX-BE-JSON

- Rama de revisión: `test/rev-ui` (desde `origin/release` c4826ba, con `feature/frontend-ui-redesign` 661ecd0 y `feature/backend-fix-json` bf7e8f2 fusionadas localmente sin conflictos; HEAD de pruebas b2b0271).
- Revisor: `pp-qa-security`. Código leído completo en los archivos nuevos y el diff de backend; recorrido real en Docker.

## Veredicto de fusión

**Aprobado para fusionar las dos ramas en `release`.** Sin hallazgos altos. Un hallazgo medio (tabla de cotización recortada a 360 px) y cinco bajos; ninguno bloquea.

## Pruebas ejecutadas (commit b2b0271)

| Prueba | Comando | Resultado |
|---|---|---|
| Frontend | `ng test --watch=false` (en `frontend/`) | 29 archivos, **92 pasan**, 0 fallan |
| Aceptación | `dotnet test backend/tests/ProntoPago.AcceptanceTests` | **63 pasan, 0 fallan, 2 omitidas** (ES-07 y reinicio, ya omitidas en release), 29 s |
| Contenedores tras aceptación | `docker ps -a --filter label=org.testcontainers=true` | 0 postgres (tras unos segundos; queda solo `ryuk`, que se retira solo). **M-01 cumplido.** |
| Recorrido Docker | proyecto `prontopago-rev`, puertos 15080/14200/15432 | EJECUTADO, ver abajo |
| `ProntoPago.IntegrationTests` | no pedido | NO EJECUTADO (las dos pruebas nuevas de JSON están ahí; se leyó su código) |

Docker: el stack del usuario (`prontopago`, puertos 4200/5080/5432) estaba corriendo y no se tocó. Se usó el proyecto `prontopago-rev`, imágenes `prontopago-rev-*` y volumen propio. Se bajó con `down -v` solo ese proyecto y se borraron sus imágenes. El stack del usuario sigue arriba.

## Recorrido (1280 px y 360 px, Chrome headless, playwright-core)

Log: `docs/reviews/rev-ui/recorrido.log.txt`. Capturas en `docs/reviews/rev-ui/` (`d1280-*` y `m360-*`: login, operador, proveedor2, elegida, cotización, lista, detalle).

- Login de `proveedor1`, `proveedor2` y `operador`: entran y caen en `/invoices` o `/credit`.
- Login con clave mala: muestra "Credenciales inválidas." con correlación.
- Facturas: 7 elegibles y 4 con motivo en 1280 px; en 360 px, 6 y 5 (INV-001 ya había sido negociada por el recorrido de escritorio).
- Simular INV-001 (vector B): 45 d, 10,50 %, descuento 131,25, comisión 50,00, neto 9.818,75. En 360 px, INV-002: 18,75, 12,50, 2.469,25. Coinciden con el Anexo B.
- Confirmar: pasa al paso 3, trae referencia de pago y el detalle llega a Desembolsada.
- Sin desbordamiento horizontal de la página en ninguna pantalla (0 px).
- Manrope se aplica (`font-family` y render). Foco al tabular: contorno sólido 3 px `#B35C00`.
- Consola: solo el 401 del login malo hecho a propósito.
- `curl -i` al login con credenciales malas: `401`, `Content-Type: application/json; charset=utf-8`, cuerpo `{"code":"UNAUTHENTICATED","message":"Credenciales inválidas.",...}` con la á literal.

## Revisión de diseño y estructura

| Punto | Resultado |
|---|---|
| Solo presentación | `credit-strip.ts` elige campos del backend (`available`, `used`, `reserved`); la barra usa el decimal como `flex-grow`, sin sumar ni restar. `quote-totals.ts` solo reenvía `Totals`. `steps.ts` no tiene dinero. Sin aritmética de dinero. |
| `template:`/`styles:` en línea | Ninguno (`git grep`). Los 3 componentes nuevos usan `templateUrl` y `styleUrl`. |
| CDN | Ninguno. Manrope en `src/assets/fonts` con `OFL.txt`. |
| CSP de nginx | `frontend/nginx.conf` sin cambios respecto de release (diff vacío). |
| Contraste AA (calculado) | texto/fondo 13,42; secundario/blanco 5,16; secundario/fondo 4,92; blanco/acento 5,13; blanco/hover 7,61; ámbar 6,80; error 8,12; borde de control 3,63 (1.4.11); foco/blanco 4,72; foco/fondo 4,50. Todo cumple. |
| Foco visible, labels | `:focus-visible` 3 px; cada casilla tiene `label` oculto; `aria-describedby` al motivo; `aria-current="step"`; barra con `role="img"` y `aria-label`. |
| aria-live | `aria-live="polite"` en carga, errores, confirmación y contador móvil. |
| reduced-motion | `@media (prefers-reduced-motion: reduce)` en `styles.css`. |
| Un tipo por archivo, CLI | Cumple en los 3 componentes nuevos. |

## Hallazgos

| Id | Sev. | Dónde | Descripción | Sugerencia |
|---|---|---|---|---|
| UI-01 | Media | `frontend/src/styles.css:75` (`table { min-width: 560px }`) con `items-table.html` | A 360 px la tabla del desglose de la cotización se recorta: se ven Factura, Valor, Plazo y Tasa; Descuento, Comisión y Neto quedan tras scroll horizontal dentro de la tarjeta (`m360-06-cotizacion.png`). El total sí se ve. No hay pista de que hay más columnas. | En móvil, mostrar cada factura como bloque o reducir columnas. |
| UI-02 | Baja | `negotiation-detail-page.html:13` y `negotiation-summary.html:2` | El estado se lee dos veces con lector de pantalla (texto oculto más el resumen). | Quitar uno de los dos. |
| UI-03 | Baja | `items-table` (cabecera "Valor") | En 1280 px la cabecera "Valor" queda a la izquierda y las cifras a la derecha. | Poner `class="num"` en esa cabecera. |
| UI-04 | Baja | `frontend/nginx.conf` (CSP con `style-src 'unsafe-inline'`) | Ya estaba en release (commit 5868a02); esta rama no lo cambia. | Documentar en el ADR si no está. |
| UI-05 | Baja | `credit-strip.css`, barra móvil fija | No se probó el scroll real de la barra fija: en la captura de página completa queda a media imagen. | Verificar en un teléfono o con captura de ventana. |
| UI-06 | Baja | `frontend/src/assets/fonts/Manrope-VariableFont_wght.ttf` | El TTF pesa 160 KB. Una petición directa a la ruta del fuente devolvió `text/html` (el build lo publica con otro nombre); sin error de carga en consola. | Opcional: servir WOFF2. |
| JS-01 | Info | `backend/src/ProntoPago.Api/Http/ApiJson.cs` | Correcto: `UnicodeRanges.All` escapa `<`, `>`, `&`, `'` (lo prueba un test nuevo) y se usa en MVC y en `ErrorWriter`. La respuesta idempotente guardada sale idéntica byte a byte (test nuevo). | — |
| M01-OK | Info | `PostgresServer.cs` (aceptación e integración) | `ProcessExit` libera el contenedor. Verificado: 0 postgres tras la corrida. | — |

## No probado y riesgo

No se corrió `IntegrationTests`, ni cancelar, ni vencimiento a los 15 min, ni el error de tesorería en pantalla. Tampoco un lector de pantalla real ni Safari o Firefox. Riesgo: UI-01 en teléfonos pequeños.
