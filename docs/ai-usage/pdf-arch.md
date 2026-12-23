# PDF-ARCH - Descarga de negociaciones en PDF y rutas del frontend por rol

- Fecha y hora: 2026-12-22, tarde (America/Bogota, reloj del equipo; no es el reloj de referencia del proyecto).
- Herramienta y modelo: Kiro Crew / `pp-solution-architect` / modelo "Auto" (selección dinámica del servidor; no se conoce el modelo exacto).
- Prompt recibido (seed, anonimizado):
  > Tarea PDF-ARCH. Rama `docs/pdf-arch` desde `origin/release`. Pedido del usuario: "me gustaría poder descargar el detalle de las negociaciones de forma global o individual en documentos PDF, todo generado desde el backend con su respectiva autenticación y seguridad". Entregar: (1) ADR-025 con la librería PDF para .NET 8, libre y sin costo (comparar al menos QuestPDF Community y PdfSharp/MigraDoc), que funcione en la imagen Docker Linux sin servicios externos ni navegador; (2) contrato en `openapi.yaml` y guía de errores para `GET /negotiations/{id}/pdf` y `GET /negotiations/pdf` (mismos filtros, tope de filas y error, `application/pdf`, `Content-Disposition`, `Cache-Control: no-store`, JWT, ES-11, sin `Idempotency-Key`, puerto en Application y adaptador en Infrastructure); (3) nota sobre rutas del frontend `/provider/...` y `/operation/...` con 404 propia; (4) este archivo.
- Objetivo y contexto entregado: dejar el contrato y las decisiones listos para que backend y frontend implementen la descarga sin decidir nada más.
- Resultado: ADR-025 (PDFsharp + MigraDoc, MIT; dos puertos; tope de 100 negociaciones; `EXPORT_TOO_LARGE` 422; nombres de archivo deterministas), ADR-026 (rutas por rol, solo frontend), dos rutas y dos respuestas nuevas en `docs/api/openapi.yaml`, fila 15 y sección 8 en `docs/api/errors.md`, sección 7 y filas del mapa en `docs/api/README.md`, en la rama `docs/pdf-arch`.
- Verificación hecha por el agente:
  - `openapi.yaml` validado con `openapi-spec-validator` (válido, 23 rutas).
  - Revisión de Markdown: tablas, bloques de código, ids ADR/RN/ES citados; búsqueda de secretos y rutas locales en el diff.
  - No se compiló ni se probó nada: la elección de la librería se basa en su licencia y documentación publicada, no en una prueba en la imagen Docker. Las licencias de QuestPDF y iText se citan de memoria y no se volvieron a consultar en la fuente. No se renderizó ningún PDF.
- Dudas o errores detectados en el propio trabajo:
  - El tope de 100 negociaciones y el código `EXPORT_TOO_LARGE` son decisión propia del arquitecto (el pedido pedía definir un tope); no están en `docs/assumptions.md`.
  - Un primer volcado del texto del ADR se perdió por un comando de limpieza con ruta relativa; se reescribió completo y se comprobó el diff.
  - El archivo `docs/api/README.md` tenía una línea final `` ```n `` con la valla de código mal cerrada; se corrigió a `` ``` ``.
  - Riesgo abierto: PDFsharp en Linux exige un `IFontResolver` y una fuente incluida; el ADR exige una prueba con tildes en el contenedor.
- Decisión del candidato: <lo completa el humano>
- Cómo lo verificó el candidato: <lo completa el humano>