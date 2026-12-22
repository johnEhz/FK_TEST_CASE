# REV-UX (borrador de uso de IA)

- **Herramienta y modelo:** Kiro Crew, agente pp-qa-security. Modelo: selección dinámica del servidor (no informado al agente).
- **Prompt recibido (anonimizado):** Tarea REV-UX. Rama `test/rev-ux` desde `feature/backend-ux`, fusionar `feature/frontend-ux` y `test/rev-n2` solo para probar. Revisar ADR-024 (backend y frontend), ajustar 2 pruebas de aceptación al filtro `status`, agregar casos de 429 y `creditImpact`, correr pruebas y capturas. Luego llegó una instrucción que reemplazó pruebas y pantalla: solo `dotnet build`, `ng build` y `docker compose build api web`; sin más capturas; informe corto sin carpeta de capturas.
- **Objetivo:** Dar un veredicto de calidad y seguridad del paquete UX y dejar las pruebas de aceptación al día.
- **Resultado:** `docs/reviews/rev-ux.md` (aprobado con condiciones, 2 medios, 6 bajos), pruebas nuevas y ajustadas en `backend/tests/ProntoPago.AcceptanceTests`. Acceptance completa 92 correctas y 2 omitidas antes de la instrucción; build de solución, `ng build` e imágenes de Docker generadas después.
- **Verificación:** Pruebas ejecutadas y contadas en el informe. El comportamiento de la clave de idempotencia tras un 409 se comprobó en el navegador (misma referencia repetida) y con una prueba de aceptación. Las capturas se borraron por instrucción.
- **Decisión del candidato:**
