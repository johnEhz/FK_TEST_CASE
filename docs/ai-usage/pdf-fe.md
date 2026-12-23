# PDF-FE: descarga de PDF y cambio de rol sin segundo login

- **Herramienta y modelo:** Kiro (pp-frontend-engineer), modelo seleccionado por el servidor (Auto).
- **Prompt recibido (anonimizado):** parte 2 de la tarea de rutas por rol. (1) Botón "Descargar PDF" en el detalle y en la lista de negociaciones (ADR-025), con blob, errores leídos desde el blob y botón deshabilitado durante la descarga. (2) Al elegir otro rol en el ingreso, usar `POST /auth/switch-role` con la credencial del primer ingreso en memoria, sin segundo `POST /auth/login` ni contraseña guardada. (3) Pruebas.
- **Objetivo:** descargar PDF sin inventar contrato y sin gastar intentos del límite 429 al elegir rol.
- **Resultado:**
  - `NegotiationsService.downloadPdf` y `downloadListPdf` (GET con `responseType: 'blob'`; la lista envía solo `status`). Nombre de archivo de `Content-Disposition` o el del contrato.
  - `PdfDownloadButton` (spinner y `aria-busy`), `FileSaver` (crea y revoca el URL), `readBlobError` (lee el JSON del blob; en `EXPORT_TOO_LARGE` agrega `context.count` y `context.limit`).
  - `BEARER_OVERRIDE` (contexto HTTP) y `AuthService.switchRoleWith`: la credencial del primer ingreso vive solo en una variable del componente. Cancelar la descarta. El login ya no recibe ni reenvía la contraseña.
- **Verificación:** ver el informe final de la tarea (comandos y resultados).
- **Decisión del candidato:**
