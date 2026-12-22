# FIX-MR-FE: correcciones de frontend de REV-MR

- **Herramienta y modelo:** Kiro Crew, agente pp-frontend-engineer (modelo seleccionado por el servidor, "Auto").
- **Prompt recibido (anonimizado):** corregir M-01 (tarjeta de login que no crece), L-01 (clic cierra el tooltip ya abierto), L-02 (el tooltip tapa "Por pagina") y L-03 (`aria-controls` a una lista inexistente) de `docs/reviews/rev-mr.md`. Pruebas para L-01 y L-03. Sin dependencias, sin tocar la CSP, sin calculos de dinero.
- **Objetivo:** cerrar los hallazgos de frontend de REV-MR.
- **Resultado:**
  - M-01: `login.css` usa `min-height: 560px` en lugar de `max-height: 640px`; el panel ya no recorta con scroll interno.
  - L-01: `tooltip.ts`: si el panel se abrio por hover o foco, el primer clic lo deja fijo; el segundo lo cierra.
  - L-02: `tooltip.css`: desde 600 px el panel va a la derecha del icono, no debajo. En movil queda debajo.
  - L-03: `select-field.html`: `aria-controls` solo con la lista abierta.
- **Verificacion:** `npx ng build` correcto; `npx ng test --watch=false`: 41 archivos, 156 pruebas correctas (3 nuevas). No se probo en navegador real ni con capturas a 1280x800 o 360 px.
- **Decision del candidato:**
