# MR-ARCH: ADR-021 usuarios con varios roles

- **Herramienta y modelo.** Kiro Crew, agente `pp-solution-architect` (modelo seleccionado automáticamente por el servidor).
- **Prompt recibido (seed, resumido y anonimizado).** Diseñar y documentar ADR-021: un usuario con 1..N roles y un solo rol activo en el JWT. Contrato en `docs/api/openapi.yaml` con el sobre `{data, meta}`: `role` opcional en login con rol por defecto justificado, `POST /auth/switch-role` con decisión sobre `Idempotency-Key`, ruta de cuentas de demostración, usuario `mixto@demo.test` como supuesto, y lista de cambios de backend y frontend sin código.
- **Objetivo y contexto.** Cambio de contrato aprobado por el usuario. RN-19 y ES-11 no deben volverse ambiguas.
- **Resultado.** ADR-021 en `docs/architecture-decisions.md`; rutas `switch-role` y `demo-users`, esquemas y código `ROLE_NOT_ASSIGNED` en `docs/api/openapi.yaml`, `docs/api/errors.md` y `docs/api/README.md`.
- **Verificación hecha.** `openapi.yaml` parsea con PyYAML y contiene las rutas nuevas. `validate-orchestration.ps1` sin errores. No se compiló ni se ejecutó código (solo documentación).
- **Su decisión.** (la escribe el candidato al consolidar en `AI_USAGE.md`)
