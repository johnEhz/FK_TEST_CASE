# Uso de IA: SEC-EMAIL

- **Herramienta y modelo:** Kiro Crew, agente pp-qa-security, modelo Auto (selección del servidor).
- **Prompt recibido (anonimizado):** El Conductor pidió un documento de revisión de seguridad. El login debe pedir el correo y permitir guardarlo durante la sesión. Debía comparar opciones (nada, sessionStorage, localStorage, cookie), recomendar qué guardar, dónde y cuándo borrarlo, y fijar reglas de backend (límite de intentos, mismo mensaje y tiempo). Máximo una página, sin compilar ni Docker.
- **Objetivo:** decidir el almacenamiento del correo sin subir el riesgo.
- **Resultado:** `docs/reviews/sec-email.md`. Recomienda `sessionStorage`, solo el correo, casilla desmarcada, y reglas de login en backend.
- **Verificación:** leí `auth.service.ts`, `session.ts`, `docs/security-review.md` y busqué limitador en `backend/src` (sin resultados). No compilé ni ejecuté pruebas. No medí el tiempo de `Verify` con hash nulo; queda como prueba pedida.
- **Decisión del candidato:**
