# fix-tip-float

- Herramienta y modelo: Kiro IDE, pp-frontend-engineer (modelo Auto).
- Prompt recibido (anonimizado): en la lista de facturas el tooltip de motivos abre en linea y empuja las filas. Usar el modo overlay, sin tapar vencimiento ni monto, hacia arriba en la ultima fila visible, z-index sobre filas y paginacion, mismo estilo que credit-impact, teclado/Escape/clic y prefers-reduced-motion.
- Objetivo: tooltip flotante en la lista de facturas sin saltos de tabla.
- Resultado: `invoice-table.html` usa `placement="overlay"` y `boundary=".inv-state"`. `Tooltip` (overlay) mide el DOM al abrir: abre hacia arriba si abajo hay menos de 140 px, y limita el ancho al borde derecho de la celda de estado (`--tip-room`). Inline y credit-impact no cambian. Animacion de 120 ms solo con `prefers-reduced-motion: no-preference`. No se tocaron invoices-page.css, selection-panel.css ni styles.css.
- Verificacion: NO se ejecutaron `ng build` ni `ng test` (memoria libre 1,4 GB, el Conductor pidio esperar). Se agregaron 2 pruebas en `tooltip.spec.ts` sin ejecutar. Sin revision visual.
- Decision del candidato:
