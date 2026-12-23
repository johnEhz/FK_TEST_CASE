# fix-qa-fe (feature/frontend-fix-quote-anim)

- Herramienta y modelo: Kiro (pp-frontend-engineer), modelo Auto.
- Prompt recibido (anonimizado): arreglar la tabla de cotización (borde doble, cifras partidas, fila fuera del contenedor), igual en el detalle de negociación con fila "Totales", y animar suavemente el panel "Elegidas" (entrada/salida del panel y de cada fila), sin dependencias nuevas y con prefers-reduced-motion.
- Objetivo: solo presentación en `frontend/**`. Sin cambios de lógica, servicios ni contrato.
- Resultado:
  - `items-table.css`: un solo borde (el del contenedor `.table-wrap`); filas y totales con fondo suave sin borde; `white-space: nowrap` y `tabular-nums` en celdas y cabeceras; tabla al 100 % con padding en el contenedor. Por debajo de 600 px siguen las tarjetas por fila.
  - `selection-panel.html/.css`: `animate.enter` / `animate.leave` (Angular 21, sin paquetes nuevos) con fade y desplazamiento corto de 0,2 s; filas con fade y altura. Sin animación con `prefers-reduced-motion: reduce`.
  - 	ooltip compartido: nuevo input placement (inline por defecto, igual que antes en la lista de facturas; overlay flota con position absolute y z-index 40, dentro de la pantalla). La cotización (credit-impact) usa overlay.
  - invoices-page.css: la rejilla existe siempre en escritorio y la columna del panel pasa de 0 a 300 px con transición (sin salto de la tabla); sin transición con prefers-reduced-motion.
- Verificación: 
g build ok. 
g test --include uno a uno, todos en verde: tooltip 10 (1 nuevo), invoice-table 17, selection-panel 7, invoices-page 14, credit-impact 4, negotiation-detail-page 7, quote-page 8. No se corrió la suite completa ni se vio en navegador (360 px, escritorio).
## Decisión del candidato

