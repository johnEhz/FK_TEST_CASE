# Uso de IA: REV-MR

- **Herramienta y modelo:** Kiro Crew, agente `kirocrew-worker` con rol pp-qa-security, modelo seleccionado de forma dinamica por el servidor.
- **Prompt recibido (anonimizado):** integrar tres ramas en `test/rev-mr`, ajustar pruebas de aceptacion y coleccion al contrato multi-rol, revisar ADR-021/022/023 y el frontend, correr pruebas en serie con memoria suficiente, hacer recorrido en un compose aparte con capturas a 1280 y 360 px.
- **Objetivo y contexto:** validar el contrato nuevo (ingreso con rol, switch-role, lista paginada, INVOICE_PAST_DUE) sin debilitar pruebas.
- **Resultado:** `docs/reviews/rev-mr.md`, dos archivos de pruebas nuevos y ajustes en `FoundationTests` y `Support.cs`, coleccion `13-multirol-listas.http`, 20 capturas.
- **Verificacion hecha:** pruebas de aceptacion (83 ok, 2 omitidas previas), integracion (161), unitarias (91) y `ng test` (153) ejecutadas; barrido de 80 dias contra una regla RN-08 independiente; capturas revisadas a ojo. Memoria insuficiente en parte del tiempo, asi que se espero. Un script de capturas fallo a 360 px y quedo anotado como limite.
- **Su decision:** la escribe el candidato.