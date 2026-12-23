# REV-FLOAT: panel "Elegidas" en el margen

Rama revisada: `origin/feature/frontend-panel-float` @0a57fcf, fusionada solo para prueba en `test/rev-float` sobre `origin/release` 9346c57. Revisión estática del diff (3 CSS). Sin capturas, sin navegador, sin tests.

**Veredicto: aprobado con condiciones. 0 altos, 0 medios, 3 bajos.**

## Builds

| Comando | Resultado |
|---|---|
| `dotnet build backend/ProntoPago.sln` | NO EJECUTADO: el diff no toca backend y hay poca memoria |
| `ng build` (frontend/) | OK, exit 0, sin errores ni advertencias (commit de prueba 6143e6a) |
| `docker compose -p prontopago-revfloat build web` | OK, exit 0, imagen `prontopago-web:local` construida |

## Geometría (calculada con el CSS)

Sea W = ancho − 264 (barra lateral), M = (W − 1056)/2 el margen entre la tabla y el borde.
- Desde 1668 px el panel mide 300 px y su borde derecho queda en `max(16, M − 316)`. Hueco con la tabla: 16 px. Si M < 332, `main` se mueve a la izquierda `332 − M` y el hueco sigue en 16 px. La tabla no cambia de ancho.
- En 1668 px: la tabla empieza en x = 280, o sea 16 px dentro de la barra lateral (264). No hay solape con ella. Mínimo seguro del cálculo: 1652 px.
- Bajo 1668 px: hoja inferior fija (`left 272`, `bottom 8` desde 861 px). Se reserva `padding-bottom: 140px`.
- En ningún ancho el panel queda encima de la tabla en reposo. Sin columna reservada.
- `.layout.has-panel` solo existe en `invoices-page`. La regla `main:has(...)` no afecta login, negociaciones ni operador. `position: relative` y `transition` en `main` no crean contenedor para `fixed` ni cambian nada sin panel.

## Hallazgos

- **L-01 (bajo) `100vw` con barra de scroll.** `100vw` incluye la barra (unos 15 px en escritorio con barra clásica). El margen calculado sobra 7,5 px. El hueco real baja de 16 a unos 8,5 px. No hay solape. Con barras superpuestas no pasa. Opcional: restar 8 px en el cálculo.
- **L-02 (bajo) Cabecera desalineada.** `main` se desplaza, pero la `.topbar` (app.css) no. Con panel abierto, de 1668 a unos 1900 px, el título queda unos 158 px a la derecha del contenido. Es solo estético.
- **L-03 (bajo) Navegadores sin `:has()`** (Chrome <105, Firefox <121): `main` no se mueve y el panel puede tapar el borde derecho de la tabla entre 1668 y 1760 px aprox. Mínimo de Angular 17 hace esto poco probable.
- Nota de diseño, no defecto: bajo 1668 px la hoja inferior (fija) cubre las últimas filas al desplazar. Con el espacio inferior reservado, se pueden ver todas al llegar al final.

## Otros

- `prefers-reduced-motion`: la transición de `main` solo existe con `no-preference`. Las animaciones del panel quedan en `none` con `reduce`. Correcto.
- Estructura (coding-standards): sin plantillas en línea, sin tipos nuevos, solo CSS. Sin hallazgos.
- Secretos en el diff: ninguno.

## No probado y riesgo

No probé render real (sin navegador por instrucción), `dotnet build` (el diff no toca backend) ni tests. Riesgo: un solape con otra barra de scroll o un fallo visual no se vería; los builds pasan.

