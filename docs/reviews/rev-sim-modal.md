# REV-SIM-MODAL: revisión de feature/frontend-fix-sim-modal (b267b93)

Rama de prueba: `test/rev-sim-modal` (desde release 23b78c1). Revisión estática del diff contra release. Sin capturas, sin navegador, sin `dotnet test` ni `ng test` (instrucción del usuario).

## Fusión

1. `origin/main` (1a3775e): sin conflicto.
2. `origin/feature/frontend-fix-sim-modal` (b267b93): sin conflicto, pero **git perdió en silencio** las dos líneas de `shortfallNotice` (`box.append(bar, legend, ...Faltan...)` y `pp-short-help`). Motivo: main las borró y la rama no tocó esas líneas respecto de release, así que la fusión de tres vías aplicó el borrado. La rama sí las tiene.
3. Resolución (9fc6be3): `dialog-content.ts` tomado de b267b93. Se conservan los textos de 1a3775e en `selection-panel.html` y `credit-impact.html`.

## Hallazgos

- **Alto:** ninguno en el código. Riesgo de proceso: si el Conductor fusiona la rama y `main` por separado en `release`, el orden `rama` y luego `main` repite la pérdida. Usar el resultado de `test/rev-sim-modal` o fusionar `main` primero.
- **Medio:** ninguno.
- **Bajo:**
  - L-01: `shortfallNotice` conserva "Quite facturas hasta llegar a" mientras 1a3775e cambió el texto análogo de `credit-impact.html` a "Ajuste las facturas...". Textos distintos para lo mismo.
  - L-02: en `selection-panel.css`, la regla sticky depende de que `.layout` sea `position: relative` (en `invoices-page.css`); no se vio en pantalla.
  - L-03: sin verificar visualmente el pie (16/24 px) ni el sticky; no se usó navegador.

## Revisión del diff

- Sin dinero calculado en el modal: leyenda (`Disponible`, `Estas facturas`, `Libre después`) y aviso usan `availableBefore`, `toReserve`, `availableAfter` y `shortfall` de la API. Los anchos son `flex-grow` del valor, sin sumas. OK.
- Barra: `draw: false` deja "Disponible" solo en la leyenda. OK.
- Pie SweetAlert2: `.pp-swal .swal2-popup:not(.swal2-toast) .swal2-actions` con `padding: 16px 24px 4px`, `justify-content: flex-end`; en móvil 16 px lateral. Aplica a todos los modales `pp-swal`. OK.
- Panel: `position: sticky; top: 96px` dentro de un host absoluto `left: calc(100% + 16px)`, alto igual al de la lista; no cambia el ancho de la tabla (fuera de flujo). OK.
- Tema: solo variables CSS (`--border`, `--shadow-pop`, `--warn-*`). OK.
- Estructura: sin plantillas en línea; un tipo por archivo; sin secretos en el diff.

## Compilaciones (commit 9fc6be3)

| Comando | Resultado |
|---|---|
| `ng build` (frontend/) | OK |
| `dotnet build backend/ProntoPago.sln` | OK, 0 advertencias, 0 errores |
| `docker compose -p prontopago-rev build api web` | OK, imágenes api y web construidas |

## Veredicto

Aprobada con condiciones: fusionar usando la resolución de `dialog-content.ts` (9fc6be3) y corregir L-01 si se quiere texto uniforme.

No probado: apariencia en navegador, tema oscuro, tests. Riesgo: sticky y pie sin ver en pantalla.
