# fix-panel-shift

- Herramienta: Kiro, modelo Auto.
- Prompt: la lista de facturas se expande y contrae al aparecer el panel Elegidas; columna fija en escritorio.
- Resultado: desde 1024 px la columna del panel mide siempre 300 px con hueco de 16 px; se quito la transicion de grid-template-columns. El panel entra y sale con fade y translateX de 10 px en 220 ms. Bajo 1024 px el panel es la hoja inferior fija y la lista tiene padding inferior de 140 px. Sin animacion con prefers-reduced-motion (ya existia). Sin cambios de logica.
- Verificacion: ng build OK; ng test --include invoices-page y selection-panel: 21/21. Sin prueba visual en navegador.

## Decision del candidato

