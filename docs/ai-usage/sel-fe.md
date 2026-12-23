# SEL-FE: panel de elegidas, modales y cotización

- **Herramienta y modelo:** Kiro Crew (agente pp-frontend-engineer), modelo seleccionado dinámicamente por el servidor.
- **Prompt recibido (anonimizado):** implementar seis diseños aprobados (panel lateral "Elegidas (N)", modal Simular sin tabla con barra de cupo, skeletons de cotización, tabla de cotización en tarjetas, modal Confirmar tipo recibo, pie de modales). El frontend no calcula dinero. Valor total, plazos y cupo del panel y del modal vienen de `GET /invoices/selection-summary` (ADR-027), añadido a mitad de la tarea.
- **Objetivo:** presentar lo que entrega el backend; sin sumas ni cálculos en el cliente.
- **Resultado:** componente `selection-panel` (reemplaza `selection-tray` y `simulate-fab`), `SelectionSummaryService`, pipe `invoiceCode`, `quote-skeleton`, tabla de ítems en tarjetas, totales Valor y Recibes, modal Simular y modal recibo, pie común de modales (también `action-confirm`).
- **Verificación:** `ng build` correcto; `ng test --watch=false`: 58 archivos, 263 pruebas en verde. No se probó en navegador ni a 360 px; no se corrió Docker ni el backend real.
- **Decisión del candidato:**
