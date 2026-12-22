# Uso de IA: API-ENV-QA

- **Herramienta y modelo:** Kiro Crew, agente `kirocrew-worker` con el rol `pp-qa-security`; modelo elegido por el servidor (Auto).
- **Prompt recibido (anonimizado):** ítem API-ENV-QA: fusionar localmente cuatro ramas aceptadas en `test/api-env-qa`, ajustar pruebas de aceptación y `docs/requests/` al sobre `{ data, meta }` sin debilitar aserciones, revisar controladores, paginación, frontend, scripts y contrato, ejecutar Docker con memoria suficiente y escribir la revisión.
- **Objetivo y contexto:** ADR-020 cambió el formato de éxito de la API; 55 de 65 pruebas de aceptación fallaban por eso.
- **Resultado:** `Resp.Json`/`Resp.Meta` en `Support.cs`, ajustes de lectura en tres archivos de prueba, requests actualizados, `docs/reviews/api-env-qa.md`, sección 9 de `docs/test-results.md`.
- **Verificación:** unitarias 79/79, integración 117/117, aceptación 63 OK y 2 omitidas, frontend 88/88, Docker `up -Seed` + login de 3 usuarios + `run-es.ps1` 67/67 + `-Down`. La primera corrida de `run-es.ps1` falló 2 comprobaciones nuevas por un error propio (variable `$m` contra el parámetro `$M`); se corrigió y se repitió. Una corrida de integración falló porque el Conductor borró el contenedor de pruebas; se repitió.
- **Límites:** no se ejecutó `parallel.ps1`, los `.http` ni `ng build`. La licencia de YamlDotNet no se verificó en el paquete.
- **Su decisión:** (lo escribe el candidato)