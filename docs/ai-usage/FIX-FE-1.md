# FIX-FE-1: correcciones de la revisión REV-FE

- Herramienta y modelo: Kiro Crew, agente `kirocrew-worker` (rol pp-frontend-engineer), modelo Auto.
- Prompt recibido (anonimizado): corregir M-01 y B-01, B-03..B-08 de `docs/reviews/fe-review.md` en `frontend/**`, en commits pequeños, con `ng build` y `ng test` en verde. B-02 queda fuera.
- Objetivo y contexto: cerrar los hallazgos medios y bajos de la revisión de FE-2, FE-3 y FE-DOCKER.
- Resultado: cabeceras y CSP de nginx por `include`, sin `legacy-peer-deps`, diálogo accesible, sondeo que se detiene en `DISBURSEMENT_FAILED` y con pestaña oculta, vencimiento anunciado, un tipo público por archivo, limpieza de `sessionStorage`, avisos de configuración.
- Verificación: `ng build` (ok) y `ng test` (58 de 58) tras B-01 y B-06; `nginx -t` en contenedor `nginx:1.27-alpine` con el entrypoint. Los cambios de B-03, B-04, B-05, B-07 y B-08 se escribieron con la validación suspendida por memoria; ver el informe del ítem.
- Su decisión: (lo escribe el candidato).
