# REV-MR2: revisión de FIX-MR-FE

Rama `test/rev-mr2`, base `origin/feature/frontend-fix-mr` (cdede07; release 0dd761b). Alcance: el diff contra release (7 archivos: `login.css`, `select-field.html` y su spec, `tooltip.ts`, `tooltip.css` y su spec, más `docs/ai-usage/FIX-MR-FE.md`).

## Veredicto

**Aprobado.** M-01, L-01, L-02, L-03 y L-05 quedan resueltos con evidencia. Sin hallazgos altos ni medios. Un hallazgo nuevo, bajo (N-01), y dos de formato.

## Pruebas

| Comando | Resultado |
|---|---|
| `ng test --watch=false` en `frontend/` (commit cdede07) | 41 archivos, **156 correctas**, 0 fallidas |

Nota: corrí la suite completa antes de recibir la orden de acotar el alcance. Incluye los specs del diff (`tooltip.spec.ts`, `select-field.spec.ts`) y los del login.

No corrí (fuera del diff): pruebas de backend, integración y aceptación, `run-es.ps1`, la colección `.http`.

## Verificación de hallazgos (navegador real, Chrome headless por CDP, `CLOCK_MODE=Frozen`)

Script: `docs/reviews/rev-mr2/walk.mjs`. Logs: `recorrido-1280.log.txt`, `-600`, `-360`.

| Id | Estado | Evidencia |
|---|---|---|
| M-01 | Resuelto | 1280x800, usuario `mixto` (dos roles): tarjeta de 36 a 764 px, botón "Ingresar" termina en 726 px, dentro de la tarjeta. Con un solo rol, la tarjeta es más baja y el botón también queda dentro. A 360 y 600 px, igual. `1280-02-login-mixto.png`. |
| L-01 | Resuelto | Ratón real a 1280 y 600: pasar el ratón abre, el primer clic lo deja abierto (`aria-expanded=true`), el segundo lo cierra. Foco y luego clic: sigue abierto. A 360 solo pude simular el toque con `focus()` y `click()`, no con un toque real. Mismo resultado. |
| L-02 | Resuelto | A 1280 y 600 px el panel va a la derecha del icono. En los 4 tooltips probados por ancho, `tapaPorPagina=false` y el panel queda dentro de la ventana. `1280-07-tooltip-junto-a-paginacion.png` muestra "Por página" libre. A 360 px (menos de 600) el panel va debajo y se desplaza hacia adentro: 133 a 352 de 360, sin salirse. |
| L-03 | Resuelto | Cerrado: sin `aria-controls`. Abierto: `aria-controls=sf-0-list` y la lista existe. Tras Escape: sin `aria-controls`. Igual a 1280, 600 y 360. |
| L-05 | Resuelto | 360 px: el cambio de rol existe en `.role-mobile` (no está plegado). Cambiar a Operador lleva a `/credit` sin desbordar (`360-09-operador-tras-cambio.png`). Negociaciones a 360 px sin desbordar y con la pestaña inferior activa (`360-10-negociaciones.png`). |

## Hallazgos nuevos

| Id | Sev. | Hallazgo |
|---|---|---|
| N-01 | Baja | A 1280 px el panel del tooltip, ahora a la derecha del icono, tapa parte de la fecha de vencimiento de su propia fila (INV-006, `1280-07-tooltip-junto-a-paginacion.png`). Es un efecto del arreglo de L-02. El panel desaparece al quitar el ratón. Aceptable; si molesta, subirlo un poco o dejarlo debajo en filas de tabla. |
| N-02 | Baja (formato) | `tooltip.spec.ts` y `select-field.spec.ts` terminan en `});});` y con una sangría de un solo espacio en `it(`. `tooltip.ts` perdió la línea en blanco antes de `onDocumentClick`. Un `prettier` lo arregla. |
| N-03 | Informativa | Tras un clic el panel queda "fijo" solo mientras no haya `mouseleave` ni `blur`: ambos lo cierran. Es coherente con el comentario del código, pero el nombre `pinned` promete más. |

## Qué no verifiqué

- Toque real en pantalla táctil: usé `focus()` más `click()`, no eventos táctiles. Los eventos de ratón de CDP no se aplican con emulación móvil.
- Tooltip cerca del borde derecho en 360 px con un icono pegado al borde: en esta lista los iconos están a media fila, así que el desplazamiento horizontal no se ejercitó con un caso extremo.
- Contraste AA medido; backend, integración y aceptación (fuera del diff).

## Entorno y limpieza

Compose `prontopago-rev2` (puertos 15081, 14201, 15433), imágenes `prontopago-rev2-*`, secretos aleatorios en un archivo temporal fuera del repositorio. Terminado con `docker compose -p prontopago-rev2 down -v`, imágenes borradas y archivo temporal eliminado. Quedan solo los tres contenedores del usuario (`prontopago-web-1`, `-api-1`, `-db-1`), sin tocar. No hubo contenedores de Testcontainers porque no corrí pruebas de backend.

Capturas en `docs/reviews/rev-mr2/` (`1280-*`, `600-*`, `360-*`).
