# fix-panel-m01

- Herramienta y modelo: Kiro Crew, agente pp-frontend-engineer, modelo Auto.
- Prompt recibido (anonimizado): corregir M-01 y L-02 de rev-panel. Entre 861 y 1023 px la hoja del panel de seleccion tenia bottom: 68px y left: 8px, y se solapaba con la barra lateral.
- Objetivo: opcion minima sin tocar los cortes globales de 860/861 px.
- Resultado: en `selection-panel.css` se anade un bloque 861-1023 px con `left: calc(264px + 8px)` y `bottom: calc(8px + env(safe-area-inset-bottom))`. Se corrige el comentario con codificacion danada (L-02). Sin cambios de logica. Alinear todo a 1023/1024 tocaria app.css, login, tooltip y otras vistas; se descarta.
- Verificacion: `ng build` ok; `ng test --watch=false` con invoices-page y selection-panel: 21/21. Sin comprobacion visual en navegador a 861-1023 px.
- Decision del candidato:
