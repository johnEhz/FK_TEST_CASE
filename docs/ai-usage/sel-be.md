# SEL-BE: resumen de selección (ADR-027) y PDF "Banca moderna"

- **Herramienta y modelo:** Kiro Crew (agente pp-backend-engineer), modelo seleccionado dinámicamente por el servidor.
- **Prompt recibido (anonimizado):** implementar `GET /api/v1/invoices/selection-summary?ids=...` según ADR-027 y `docs/api/openapi.yaml`, reutilizando la elegibilidad y el `creditImpact` existentes, con pruebas; y rediseñar los PDF de negociación (detalle y lista) con cabecera verde, tres cifras, tabla de facturas, línea de tiempo con viñetas, pie con fecha y página.
- **Objetivo:** que el panel de selección reciba total, plazos, elegibilidad e impacto en el cupo calculados en el servidor, sin efectos; y un PDF más claro.
- **Resultado:** ruta nueva (`InvoiceSelectionService`, DTO, mapper, controlador), pruebas de integración de la ruta, cobertura en `ContractShapeTests`; renderer MigraDoc nuevo, `PdfStatus`, `PdfTimelineText`, `PdfPalette`, formato `$`/`%`/`d` en `PdfText`; pruebas de PDF ajustadas.
- **Verificación:** `dotnet build backend/ProntoPago.sln` con 0 advertencias; `dotnet test --filter` de selección, contrato, lista de facturas y PDF en verde. No se vio el PDF en un visor ni se corrió la suite completa.
- **Decisión del candidato:**