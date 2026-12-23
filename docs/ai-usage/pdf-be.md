# PDF-BE: descarga de negociaciones en PDF (backend)

- **Herramienta y modelo:** Kiro Crew, agente `pp-backend-engineer`, modelo seleccionado dinámicamente por el servidor (Auto).
- **Prompt recibido (anonimizado):** implementar ADR-025 y el contrato de `docs/api` en la rama `feature/backend-pdf`: `GET /api/v1/negotiations/{id}/pdf` y `GET /api/v1/negotiations/pdf?status=`, PDFsharp + MigraDoc 6.x con fuente libre e `IFontResolver`, puertos `INegotiationPdfService` e `INegotiationPdfRenderer` en Application, adaptador en Infrastructure, JWT, ES-11, tope de 100 (`EXPORT_TOO_LARGE`), pruebas unitarias y de integración.
- **Objetivo:** descargar el detalle de una negociación o de todas en PDF, generado en el backend con la misma autenticación y seguridad de la API.
- **Resultado:** ver el informe final del ítem (commits, archivos y pruebas).
- **Verificación:** `dotnet build backend/ProntoPago.sln` y `dotnet test` filtrado (resultado en el informe final). El texto del PDF se leyó con PdfPig (solo en pruebas).
- **Decisión del candidato:**