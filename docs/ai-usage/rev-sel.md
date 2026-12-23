# AI usage: REV-SEL

- Herramienta y modelo: Kiro Crew, pp-qa-security (modelo automático).
- Prompt recibido (anonimizado): revisar en test/rev-sel la fusión de docs/sel-arch, feature/backend-sel y feature/frontend-modal-ui; revisar selection-summary, ES-11, decimal, frontend sin cálculo de dinero, PDF, secretos; validar tres builds; escribir rev-sel.
- Objetivo: revisión estática mínima del diff y builds.
- Resultado: `docs/reviews/rev-sel.md`, aprobado, 0 altos, 0 medios, 2 bajos.
- Verificación: lectura del servicio, mapper, controlador; búsqueda de secretos y double/float; dotnet build, ng build y docker compose build.
- Decisión del candidato:
