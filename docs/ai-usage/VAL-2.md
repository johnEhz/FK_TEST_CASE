# AI usage: VAL-2

- **Herramienta y modelo:** Kiro Crew, agente `pp-qa-security` (modelo seleccionado por el servidor, "Auto").
- **Prompt recibido (anonimizado):** validar antes de promover `release` a `main`: rama `test/val-2` desde `feature/frontend-fix-n`; revisar el diff de FIX-N (tooltip hacia arriba desde 600 px, formato, `closesOnNextClick`), con atención a la primera fila; correr la suite completa un paso pesado a la vez; Docker aparte con otro proyecto y puertos, `run-es.ps1` y capturas del tooltip a 1280 y 360 px; escribir `docs/reviews/val-2.md`, `docs/test-results.md`; commit, push y `git ls-remote`.
- **Objetivo y contexto:** puerta de validación previa a la promoción de `release` a `main`, con la memoria del equipo limitada.
- **Resultado:** `docs/reviews/val-2.md`, `docs/reviews/val-2/` (script, logs y capturas), actualización de `docs/test-results.md`. Veredicto: aprobado, con 2 hallazgos bajos.
- **Verificación hecha:** todas las suites se ejecutaron con salida real (91, 161, 83 con 2 omitidas, 156 en frontend; `run-es.ps1` 67/67). Errores propios durante la prueba: en PowerShell 5.1 el alias `R` llamó al historial y `RandomNumberGenerator.GetBytes` no existe, por lo que la primera subida de Docker tuvo secretos vacíos; se bajó, se repitió con un archivo de entorno temporal y se borró al final. Esa primera subida con `--build` reconstruyó las imágenes locales del usuario (anotado como riesgo). El primer recorrido a 360 px falló por falta de la variable de la clave y se repitió.
- **Su decisión:** (la completa el candidato).
