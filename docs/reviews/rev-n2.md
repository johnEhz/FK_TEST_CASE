# REV-N2: revisión de FIX-N2 (tooltip en el flujo)

Rama `test/rev-n2`, desde `origin/feature/frontend-fix-n2` (b644544, base release 7d132eb). Revisión de los 5 archivos del diff.

## Veredicto: NO CONCLUYENTE (sin bloqueo confirmado, con una sospecha media)

Las pruebas unitarias pasan y la estructura cumple. Las comprobaciones visuales de N-04 y N-05 **no se ejecutaron**: la memoria libre no llegó a 3 GB en los 10 minutos que dio el Conductor (máximo 2,75 GB). No hay capturas. N-04 y N-05 quedan **no verificados**.

## Ejecutado

| Comando | Resultado |
|---|---|
| `ng test --watch=false --include src/app/shared/components/tooltip/tooltip.spec.ts --include "src/app/features/invoices/**/*.spec.ts"` | 4 archivos, 28 de 28 pruebas OK (tooltip 8, invoice-table 8, invoices-page 9, invoices-filter 3) |
| Compose aparte `-p prontopago-revn2`, puertos 55433/5581/4281, `CLOCK_MODE=Frozen`; web construida desde esta rama; semilla cargada | Los 3 contenedores arrancaron (db healthy). Luego `down -v`: sin contenedores, red ni volumen `revn2`. Imágenes `:revn2` borradas. Los `prontopago-*` y las imágenes `:local` del usuario siguen intactos. |

No ejecutado: `ng build` (memoria), capturas 1280 y 360 px, recorrido de hover/foco/toque/Escape en navegador, backend y aceptación (fuera del diff).

## Revisión estática

| Punto | Resultado |
|---|---|
| Estructura | OK: sin `template:`/`styles:` en línea, `templateUrl`/`styleUrl`, un tipo por archivo, sin dependencias nuevas (`package.json` fuera del diff), nginx y CSP fuera del diff. |
| aria-describedby / aria-controls | Sin cambios en el HTML salvo quitar `[style.left.px]`. Sin cambios en el botón. |
| closesOnNextClick, Escape, mouseenter/leave, blur, clic fuera | Lógica intacta en `tooltip.ts`; las 8 pruebas pasan. |
| N-04 / N-05 | Por construcción el panel ya no es `position:absolute`, así que no puede tapar texto (la prueba nueva lo comprueba: `position` static y `display:block`). Sin verificar en pantalla. |

## Hallazgos

| Id | Nivel | Hallazgo | Estado |
|---|---|---|---|
| R-01 | Medio (sospecha) | `:host(.is-open) { flex: 1 0 100% }` dentro de `.inv-state` (flex con `flex-wrap`) hace que, al abrir, el host pase a una línea nueva bajo la píldora. El icono se mueve hacia abajo bajo el puntero. Con hover (`mouseenter`/`mouseleave` en el host) el puntero queda fuera del host, se cierra y el icono vuelve: parpadeo posible. Con foco o toque no ocurre. | No verificado. Hay que probarlo en navegador a 1280 px con ratón. |
| R-02 | Bajo | Al abrir, la fila crece y las filas de abajo bajan. No hay salto de foco (el foco queda en el botón) y no se ve salto de scroll por código (no hay `scrollIntoView`). Aceptable si R-01 no aparece. Sin medir. | No verificado |
| R-03 | Bajo | `.inv-state` es una celda angosta: el panel (`max-width: min(280px,100%)`) puede quedar estrecho y largo con varios motivos. Sin medir. | No verificado |
| R-04 | Info | Los archivos terminan sin salto de línea final (`tooltip.css`, `tooltip.spec.ts`). Se quitó el bloque `prefers-reduced-motion`; correcto, ya no hay transición. | Cosmético |

## Para cerrar

Repetir la parte visual con memoria libre: ratón a 1280 px sobre el icono de la primera fila y de una intermedia (¿parpadea?), `focus()` a 360 px, y medir solapes contra todo el texto. Riesgo si se promueve sin eso: R-01 hace el tooltip inusable con ratón.
