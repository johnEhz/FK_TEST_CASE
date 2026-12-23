# fix-qa-fe (feature/frontend-fix-quote-anim)

- Herramienta y modelo: Kiro (pp-frontend-engineer), modelo Auto.
- Prompt recibido (anonimizado): arreglar la tabla de cotización (borde doble, cifras partidas, fila fuera del contenedor), igual en el detalle de negociación con fila "Totales", y animar suavemente el panel "Elegidas" (entrada/salida del panel y de cada fila), sin dependencias nuevas y con prefers-reduced-motion.
- Objetivo: solo presentación en `frontend/**`. Sin cambios de lógica, servicios ni contrato.
- Resultado:
  - `items-table.css`: un solo borde (el del contenedor `.table-wrap`); filas y totales con fondo suave sin borde; `white-space: nowrap` y `tabular-nums` en celdas y cabeceras; tabla al 100 % con padding en el contenedor. Por debajo de 600 px siguen las tarjetas por fila.
  - `selection-panel.html/.css`: `animate.enter` / `animate.leave` (Angular 21, sin paquetes nuevos) con fade y desplazamiento corto de 0,2 s; filas con fade y altura. Sin animación con `prefers-reduced-motion: reduce`.
- Verificación: NO ejecutada. `ng build` y `ng test` no se corrieron porque había 2,09 GB libres (mínimo pedido: 2,5 GB). No se revisó a 360 px ni en navegador.

## Decisión del candidato

