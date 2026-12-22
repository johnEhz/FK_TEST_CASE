# VAL-2: validación previa a promover `release` a `main`

Rama `test/val-2` desde `origin/feature/frontend-fix-n` @52aa435 (base `release` @20c1ab5). Solo revisión y pruebas; no se tocó código de producción.

## Veredicto

**Aprobado para promover.** 0 hallazgos críticos, altos o medios. 2 bajos (N-04, N-05) y 1 informativo.

## Diff de FIX-N contra `release` (5 archivos)

| Archivo | Cambio | Resultado |
|---|---|---|
| `frontend/src/app/shared/components/tooltip/tooltip.css` | Desde 600 px: `top:auto; bottom:calc(100% + 6px)` (abre hacia arriba) | N-01 cumplido a 1280 px (ver abajo) |
| `frontend/src/app/shared/components/tooltip/tooltip.ts` | `pinned` pasa a `closesOnNextClick`, texto del comentario, línea en blanco | N-03 cumplido; misma lógica, solo nombre y comentario |
| `tooltip.spec.ts`, `select-field.spec.ts` | Formato (llaves y línea en blanco) | N-02 cumplido; ninguna aserción cambió |
| `docs/ai-usage/FIX-N.md` | Borrador de uso de IA | Sin secretos |

## Hallazgos

| Id | Nivel | Hallazgo | Evidencia |
|---|---|---|---|
| N-04 | Bajo | En la primera fila de la lista, a 1280 px, el panel sube sobre la línea "Fecha valor: ... como máximo." y tapa parte de la palabra "máximo". No tapa el encabezado, el filtro ni el vencimiento. El texto vuelve al cerrar el panel. | `1280-tooltip-1-fila-superior.png` |
| N-05 | Bajo | Por debajo de 600 px el panel sigue abriendo hacia abajo y tapa el vencimiento de su fila (se lee "Vence 2026" y el resto queda cubierto). FIX-N no cambió este rango; el pedido N-01 solo cubre desde 600 px. | `360-tooltip-1-fila-superior.png` |
| N-06 | Informativo | A 1280 px la caja del bloque "Vence" empieza 1,6 px por encima del borde inferior del panel. Es relleno vacío de la caja, el texto no se tapa (se ve en la captura). | `1280-tooltip-1-fila-superior.png` |

N-05 y N-04 no bloquean. Si se quiere cerrar N-05, hay que abrir un ítem `FIX-*` para frontend (por ejemplo, abrir hacia arriba también en móvil, o alinear el panel a la derecha del icono).

## Comprobaciones del tooltip (Chrome headless por CDP, Docker, `CLOCK_MODE=Frozen`)

Script: `docs/reviews/val-2/walk.mjs` (la clave llega por variable de entorno y no se guarda). Logs: `docs/reviews/val-2/recorrido-1280.log.txt` y `recorrido-360.log.txt`. Los cuatro tooltips de la página (INV-005, INV-013, INV-007, INV-006), con ratón real a 1280 px y con foco a 360 px.

| Comprobación a 1280 px | Resultado |
|---|---|
| Panel abre hacia arriba del icono (borde inferior del panel a 6 px sobre el botón) | Sí, 4 de 4 |
| Panel dentro de la ventana | Sí, 4 de 4 |
| Tapa el encabezado de la app | No |
| Tapa "Por página" | No |
| Tapa el texto "Vence ..." de su fila | No (solo 1,6 px de relleno de la caja, N-06) |
| Primera fila (INV-005) no se corta arriba | Cumple, con la página desplazada y sin desplazar (`tooltip-sin-scroll`) |

A 360 px el panel queda dentro de la ventana (4 de 4), abre hacia abajo y no tapa el encabezado ni "Por página" (N-05 arriba).

## Suite completa (commit `52aa435`)

| Paso | Comando | Resultado |
|---|---|---|
| Compilación | `dotnet build backend/ProntoPago.sln` | 0 advertencias, 0 errores |
| Unitarias | `dotnet test backend/tests/ProntoPago.UnitTests --no-build` | 91 superadas, 0 fallidas |
| Integración | `dotnet test backend/tests/ProntoPago.IntegrationTests --no-build` | 161 superadas, 0 fallidas |
| Aceptación | `dotnet test backend/tests/ProntoPago.AcceptanceTests --no-build` | 83 superadas, 0 fallidas, 2 omitidas (total 85) |
| Frontend build | `npx ng build` | Correcta |
| Frontend tests | `npx ng test --watch=false` | 41 archivos, 156 superadas, 0 fallidas |
| ES-01..ES-12 | `docs/requests/run-es.ps1 -Base http://localhost:5580` contra Docker | 67/67 comprobaciones OK, 0 fallas |

`run-es.ps1` cubre L-04 de REV-MR (lista paginada con `meta.page`, `pageSize` y `totalItems`: OK). Vectores del Anexo B en ES-01: INV-001 131,25 / 50,00 / 9.818,75; INV-002 18,75 / 12,50 / 2.469,25; INV-004 0,50 / 2,00 / 197,50; total neto 12.485,50.

Las 2 pruebas omitidas son las mismas de validaciones anteriores (`Skip` con motivo en `Be4ScenarioTests`, incluida la de reinicio a mitad de desembolso, que se cubre en integración).

## Docker

Proyecto compose `prontopago-val2`, puertos 55432 (db), 5580 (api) y 4280 (web), `CLOCK_MODE=Frozen`, `Development` con ganchos `/dev` activos solo para esta prueba. Secretos aleatorios en un archivo temporal fuera del repositorio, borrado al final. Al terminar: `docker compose down -v`; 0 contenedores `prontopago-val2`, 0 volúmenes, 0 contenedores de Testcontainers. Siguen solo los 3 contenedores `prontopago-*` del usuario, sin tocar.

## Riesgos y lo que no se probó

- Una primera subida con `--build` (con secretos vacíos por un error mío de PowerShell) reconstruyó las imágenes locales `prontopago-web:local` y `prontopago-api:local`. Los contenedores del usuario siguen en ejecución con sus imágenes anteriores; si el usuario los recrea con `compose up`, usarán la imagen reconstruida desde el commit `52aa435`. No hay pérdida de datos. Para volver a la imagen anterior basta reconstruir desde su rama.
- No se ejecutaron `docs/requests/parallel.ps1` (pide PowerShell 7) ni los `.http` (necesitan un cliente REST).
- Toque real en pantalla táctil: se emuló con `focus()` y `click()`, no con eventos táctiles.
- El resto de la interfaz (login, negociaciones, vista de operador) no se recorrió: queda fuera del diff.
