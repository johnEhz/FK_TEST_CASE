# REV-PANEL: login-btn y panel-shift

Base `origin/release` 261fea6, más fusión local (solo para probar) de `feature/frontend-fix-login-btn` (a125321) y `feature/frontend-fix-panel-shift` (2fcff89). Revisión del diff (4 archivos de frontend). Sin capturas, sin navegador.

## Veredicto

Aprobado con condición: corregir M-01 antes de fusionar (o aceptarlo por escrito).

## Cumple

- Login: "Recordar mi correo" en su fila (`.check`, 420 px máx.). "Ingresar" en su fila, `width:100%` y `max-width:420px`, alto fijo `var(--control-h)`. El alto no depende del estado deshabilitado. Solo cambian CSS y una clase en el HTML; sin cambios de lógica.
- Panel: desde 1024 px la rejilla es `1fr 300px` fija. Ya no hay `transition` de `grid-template-columns`. Entrada y salida con fade y 10 px en 0,22 s. Bajo 1024 px hoja inferior y `padding-bottom: 140px` en la lista. `prefers-reduced-motion` anula las animaciones.
- Secretos: ninguno en el diff.

## Hallazgos

| Id | Nivel | Hallazgo |
|---|---|---|
| M-01 | Medio | Entre 861 y 1023 px el panel es una hoja fija con `bottom: 68px`, pero `app.css` (y credit-strip, login, quote-actions, styles, tooltip) siguen con corte en 860 px. En ese rango la barra móvil de 68 px no existe y se ve la barra lateral de escritorio. Resultado: el panel flota 68 px sobre el borde inferior, con un hueco vacío. Además `left: 8px` lo pone encima de la barra lateral (z-index 24). Lectura del CSS, no visto en pantalla. |
| L-01 | Bajo | `row-out` sigue en 0,2 s y `row-in` en 0,22 s. Es coherente con lo pedido, solo se anota. |
| L-02 | Bajo | Comentario con codificación dañada ("M��vil") en `selection-panel.css`. No afecta al render. |

Arreglo sugerido para M-01 (ítem `FIX-*` al dueño del frontend): mover el corte de `app.css`, credit-strip y demás a 1023 px, o poner `bottom: 8px` y `left` igual al ancho de la barra lateral entre 861 y 1023 px.

## Compilación (una a la vez, memoria libre ≥ 2,5 GB)

| Paso | Resultado |
|---|---|
| `ng build` (frontend/) | OK |
| `docker compose -p prontopago-revpanel build web` | OK (imagen `prontopago-web:local`) |
| `dotnet build`, `dotnet test`, `ng test`, `run-es.ps1` | No ejecutados por instrucción del usuario (no hay cambios de backend) |

No probado: render real entre 861 y 1023 px, y animaciones. Riesgo: M-01 solo está confirmado por lectura del CSS.
