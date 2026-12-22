# REV-MR2 (borrador de uso de IA)

- **Herramienta y modelo:** Kiro Crew, agente `pp-qa-security`; modelo seleccionado por el servidor (Auto).
- **Prompt recibido (anonimizado):** revisar `origin/feature/frontend-fix-mr` (7 archivos) contra los hallazgos M-01, L-01, L-02, L-03 y L-05 de REV-MR; pruebas acotadas al diff; capturas a 1280 y 360 px con un Docker aparte; informe `docs/reviews/rev-mr2.md`.
- **Objetivo:** confirmar que el arreglo corrige cada hallazgo sin romper nada.
- **Resultado:** aprobado. Un hallazgo nuevo bajo (el tooltip tapa la fecha de su fila) y dos de formato.
- **Verificación:** `ng test --watch=false` 156 de 156; script CDP (`walk.mjs`) con Chrome headless contra Compose `prontopago-rev2`; capturas vistas; contenedores propios eliminados.
- **Decisión del candidato:**
