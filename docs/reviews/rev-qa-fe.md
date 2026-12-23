# REV-QA-FE: revisión de fix-quote-anim y fix-pdf-status

Base `origin/release` 57a6ea9. Fusión local `--no-ff` de `feature/frontend-fix-quote-anim` (9f675a4) y `feature/backend-fix-pdf-status` (6b3cb67). Solo diff, sin navegador ni pruebas.

**Veredicto: aprobado.** Sin hallazgos altos ni medios.

## Hallazgos
- Alto: ninguno.
- Medio: ninguno.
- Bajo:
  - L-01: `.row-out` anima `max-height` hasta 0 sobre un `li`, pero `row-in` fija 80 px. Una fila más alta de 80 px se recorta en la entrada. Solo visual.
  - L-02: el modo `overlay` del tooltip usa `left: 0` sin control de borde derecho. En pantallas angostas puede salirse; `max-width` lo limita.
  - L-03: no hay prueba de la pastilla de color de cada estado salvo las del renderer. No se ejecutaron.

## Revisado
- Tabla de cotización: un solo borde (`.table-wrap`), `white-space: nowrap` y `tabular-nums` en cifras. Sin cálculo de dinero en el frontend.
- Panel de elegidas: `animate.enter`/`animate.leave` (Angular 21), rejilla de 0 a 300 px, y `prefers-reduced-motion` anula animaciones y transición.
- Tooltip: nuevo input `placement` con `inline` por defecto. Solo `credit-impact` usa `overlay`. La lista de facturas queda en inline (N-04/N-05).
- PDF: pastilla con fondo suave y texto oscuro, colores por estado, "Neto pagado" solo en `DISBURSED`; `CANCELLED`/`CLOSED`/`EXPIRED` dicen "Neto"; el resto "Neto a recibir". Sin cambio de contrato.
- Secretos en el diff: ninguno.
- Estructura (coding-standards): un tipo por archivo y `templateUrl` respetados en el diff.

## Builds (commit fusionado)
| Paso | Resultado |
|---|---|
| `dotnet build backend/ProntoPago.sln` | 0 advertencias, 0 errores |
| `ng build` (frontend/) | correcto |
| `docker compose -p prontopago-revqafe build api web` | api y web construidas |

No ejecutado por instrucción: `dotnet test`, `ng test`, `run-es.ps1`, navegador.
