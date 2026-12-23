# FIX-PDF-BE

- Herramienta y modelo: Kiro (KiroCrew), modelo Auto.
- Prompt recibido (anonimizado): tarea FIX-PDF-BE para pp-backend-engineer: M-01 exponer Content-Disposition en CORS y B-02 Cache-Control no-store en errores JSON de las rutas PDF, con pruebas; sin cambiar el contrato.
- Objetivo: cerrar M-01 y B-02 de docs/reviews/rev-pdf.md.
- Resultado: `Program.cs` expone también Content-Disposition. `ErrorWriter` pone no-store en los errores de rutas que terminan en /pdf (404, 400, 401). Tres pruebas de integración nuevas en NegotiationPdfTests.
- Verificación: dotnet build 0 advertencias; dotnet test con filtro Pdf|Cors: unitarias 6/6, integración 19/19, aceptación sin coincidencias.
- Decisión del candidato:
