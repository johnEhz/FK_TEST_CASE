# Uso de IA: REV-PDF

- **Herramienta y modelo:** Kiro Crew, agente `pp-qa-security`, modelo seleccionado por el servidor (Auto).
- **Prompt recibido (anonimizado):** revisar en `test/rev-pdf` la fusión de `docs/pdf-arch`, `feature/backend-pdf` y `feature/frontend-pdf`. Puntos: seguridad de los PDF, lectura de `Content-Disposition` y CORS, flujo de ingreso por rol, rutas por rol, selección de facturas sin dinero en cliente, componentes sin plantilla en línea. Compilar backend, frontend y las imágenes. Sin capturas, sin `dotnet test` ni `ng test`.
- **Objetivo:** informe corto con veredicto, hallazgos por nivel y resultado de las tres compilaciones.
- **Resultado:** `docs/reviews/rev-pdf.md`. Aprobado con condiciones: 1 hallazgo medio (CORS no expone `Content-Disposition`) y 3 bajos.
- **Verificación:** `dotnet build` 0 advertencias; `ng build` correcto; `docker compose -p prontopago-revpdf build api web` correcto. No se ejecutaron pruebas por instrucción.
- **Decisión del candidato:**
