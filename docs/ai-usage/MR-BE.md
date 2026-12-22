# MR-BE: backend multi-rol (ADR-021)

- **Herramienta y modelo:** Kiro Crew, agente pp-backend-engineer, modelo seleccionado por el servidor (Auto).
- **Prompt recibido (anonimizado):** implementar ADR-021 en la rama feature/backend-multi-role: usuario con 1..N roles (user_roles, EF Core, migracion), login con `role` opcional (por defecto SUPPLIER), 403 ROLE_NOT_ASSIGNED, JWT con un solo rol activo, ruta de cambio de rol sin Idempotency-Key, GET /auth/demo-users solo en Development, usuario mixto en la semilla, pruebas de AC-125..AC-128.
- **Objetivo y contexto:** un mismo usuario puede ser proveedor y operador sin que el token mezcle alcances (RN-19, ES-11).
- **Resultado:** ver commits de la rama. Migracion `MultiRole` con paso de datos escrito a mano (el rename que genera EF perdia el rol).
- **Verificacion:** `dotnet build backend/ProntoPago.sln` sin advertencias; UnitTests 88/88; IntegrationTests 130/130 (incluye contrato contra openapi.yaml y MultiRoleTests). AcceptanceTests (QA, sin tocar): 5 fallan por el cambio de contrato (login `role` -> `activeRole`, `role` ya aceptado en el cuerpo del login, 4 usuarios en la semilla).