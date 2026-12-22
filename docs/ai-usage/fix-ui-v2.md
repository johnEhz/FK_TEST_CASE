# FIX-UI-V2

- **Herramienta y modelo:** Kiro Crew, agente pp-frontend-engineer (modelo seleccionado por el servidor, Auto).
- **Prompt recibido (anonimizado):** corregir R-01..R-06 de `docs/reviews/rev-ui-v2.md` en `feature/frontend-fix-ui-v2` (desde c78fed7), solo `frontend/**`, sin dependencias, CSP igual, sin calcular dinero.
- **Objetivo:** neto visible en escritorio, totales con etiqueta, portada veraz, foco con contraste, sin BOM, sin 401 al salir.
- **Resultado:** R-01 resumen bajo la tabla hasta 1500 px; R-02 `data-label` en los totales; R-03 textos de portada; R-04 anillo de foco de dos tonos (naranja y aro blanco); R-06 el interceptor no envía peticiones sin token. R-05: `index.html` en c78fed7 ya no tenía BOM (verificado con `git cat-file`); se confirma sin cambio.
- **Verificación:** `ng build` correcto; `ng test --watch=false`: 96 de 96. No se verificó en navegador (lo hace QA).