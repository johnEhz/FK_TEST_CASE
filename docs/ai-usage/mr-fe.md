# mr-fe

- **Herramienta y modelo:** Kiro Crew, agente pp-frontend-engineer (modelo seleccionado por el servidor).
- **Prompt (seed, anonimizado):** implementar en el frontend el contrato ADR-021 (usuarios con varios roles): `LoginResponse` con `roles` y `activeRole`, `POST /auth/switch-role`, `GET /auth/demo-users` (solo Development, 404 fuera de él con lista fija más `mixto@demo.test`), `role` en el login solo con varios roles, control de cambio de rol visible solo con más de un rol, y el interceptor deja pasar `demo-users` y el login sin token.
- **Resultado:** tipos en `core/api/models.ts`; `AuthService.login(role?)` y `switchRole`; `DemoUsersService`; `RoleSwitcher` (menú lateral y móvil); interceptor con rutas públicas y `switch-role` con token pero sin `Idempotency-Key`; pruebas nuevas con `HttpTestingController`.
- **Verificación:** ver el informe de la tarea (build y pruebas se ejecutan cuando hay memoria libre).
- **Su decisión:** (la completa el candidato).
