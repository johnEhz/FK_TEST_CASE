---
inclusion: always
---

# Política Git común (obligatoria para todos los agentes)

Aplica a Conductor y a los cinco agentes `pp-*`. Prevalece sobre cualquier texto de
`.kiro/steering/orchestration.md`, de los prompts o del plan que la contradiga.

## Reglas (palabras del usuario, sin debilitar)

1. Utilizar el repositorio Git actual y su remoto `origin`
   (`https://github.com/johnEhz/FK_TEST_CASE.git`).
2. Nunca trabajar directamente sobre `main` ni sobre `release`.
3. Crear ramas independientes por funcionalidad o tarea: `feature/backend-...`,
   `feature/frontend-...`, `test/...`, `docs/...`.
4. Cada agente trabaja únicamente en los archivos de su responsabilidad (tabla de rutas de
   `.kiro/steering/orchestration.md`).
5. Commits pequeños, coherentes, con mensajes descriptivos según Conventional Commits.
6. Antes de hacer commit, ejecutar las validaciones correspondientes.
7. No sobrescribir ni descartar cambios de otros agentes.
8. No ejecutar `git reset --hard`, `git clean -fd` ni force push.
9. No fusionar ramas (ni a `release` ni a `main`) ni hacer push a `main` sin aprobación del usuario.
   Aprobación permanente del usuario (2026-12-21): cada tarea aceptada por el Conductor se
   fusiona en `release` con `git merge --no-ff`, la hace el Conductor o el trabajador que él
   indique. Sigue prohibido fusionar o hacer push a `main` sin aprobación explícita.
10. Al terminar cada tarea, informar rama, commits, archivos modificados y pruebas ejecutadas.

## Flujo de dos ramas largas: `release` y `main`

- `release`: rama de desarrollo, integración y pruebas. Las ramas por tarea
  (`feature/backend-*`, `feature/frontend-*`, `test/*`, `docs/*`) **salen de `release`**
  y **se integran en `release`**.
- `main`: solo lo estable, probado y sin conflictos. Se actualiza **solo desde `release`**,
  tras pruebas en verde.
- La regla 9 se mantiene: ninguna fusión (ni a `release` ni a `main`) y ningún push a
  `main` sin aprobación del usuario. Conductor pide cada fusión a `main` con una puerta
  `human_approval`.
- Aprobación permanente del usuario (2026-12-21): cada tarea aceptada por el Conductor se
  fusiona en `release` con `git merge --no-ff`, la hace el Conductor o el trabajador que él
  indique. Sigue prohibido fusionar o hacer push a `main` sin aprobación explícita.
- Los agentes solo hacen push de su propia rama de tarea. Nadie trabaja ni hace commit directo
  en `release` ni en `main` (salvo el commit base inicial).

## Estado inicial del repositorio

El repositorio y `origin` estaban vacíos. El commit base está en `release`; `main` se crea
desde `release` en la primera promoción aprobada por el usuario. Las ramas de trabajo salen
de `release`.

## Rama por rol

| Agente | Rama | Ejemplo |
|---|---|---|
| `pp-backend-engineer` | `feature/backend-<item>` | `feature/backend-be-1` |
| `pp-frontend-engineer` | `feature/frontend-<item>` | `feature/frontend-fe-1` |
| `pp-qa-security` | `test/<item>` | `test/qa-acc` |
| `pp-business-analyst` | `docs/<item>` | `docs/p1-ba` |
| `pp-solution-architect` | `docs/<item>` | `docs/p2-arch` |

`<item>` es el id del ítem del plan en minúsculas. Si la sesión se reutiliza para varios
ítems del mismo dueño, cada ítem usa su propia rama, creada desde `release` (o desde
la rama de la que dependa, si Conductor lo indica en el seed). Si la rama ya existe, el
agente la reutiliza; no la recrea.

## Validación antes del commit (regla 6)

| Agente | Validación mínima |
|---|---|
| `pp-backend-engineer` | `dotnet build backend/ProntoPago.sln` sin advertencias y `dotnet test backend/ProntoPago.sln` en verde |
| `pp-frontend-engineer` | `ng build` y `ng test --watch=false` (desde `frontend/`) en verde |
| `pp-qa-security` | Las pruebas que escribió o ejecutó (`dotnet test` de `backend/tests/ProntoPago.AcceptanceTests` o la colección `docs/requests/`); revisión de Markdown en sus documentos; solo sobre el diff de la rama (`git diff --name-only <base>..<head>`) con `--filter` / `--include`; suite completa solo antes de `main`, si el diff toca infraestructura compartida o si el Conductor lo pide (ver `.kiro/agents/prompts/qa-security.md`) |
| `pp-business-analyst` | Revisión de Markdown (enlaces, tablas, ids RN/RF/ES coherentes) y `powershell -ExecutionPolicy Bypass -File .kiro\orchestration\scripts\validate-orchestration.ps1` si tocó algo citado desde `.kiro/` |
| `pp-solution-architect` | Revisión de Markdown y del contrato (`docs/api/openapi.yaml` parsea y coincide con el ADR); `validate-orchestration.ps1` si tocó algo citado desde `.kiro/` |

Una validación que no se pudo ejecutar se informa como no ejecutada, con el motivo. No se
hace commit con una validación en rojo salvo que el commit sea la prueba que reproduce un
defecto y el informe lo diga.

## Commits y push

- Conventional Commits: `feat`, `fix`, `test`, `docs`, `chore`, `refactor`, con alcance
  (`feat(backend): reserva atómica de cupo con actualización condicional`).
- Agregar solo las rutas propias: `git add <rutas>` y
  `git commit -m "<mensaje>" -- <rutas>`. Nunca `git add -A` ni `git commit -a`.
- Antes de cada commit revisar `git status` y `git diff --staged` en busca de archivos
  ajenos y de secretos.
- Prohibido: `git reset --hard`, `git clean -fd`, `push --force` (y `--force-with-lease`),
  `--amend` o rebase sobre commits ajenos, borrar ramas de otros.
- Push permitido solo de la propia rama a `origin`: `git push -u origin <rama>`. Nunca push
  a `main`.
- Nunca fusionar a `main` ni hacer push a `main` sin aprobación explícita del usuario (puerta
  `human_approval`). La fusión a `release` de tareas aceptadas se hace con `git merge --no-ff`
  según la aprobación permanente del 2026-12-21.
- Si cambió el árbol de trabajo por otro agente, no lo descartes: confirma solo lo tuyo y
  deja lo ajeno intacto. Si `index.lock` está ocupado, esperar unos segundos y reintentar.

## Informe final de cada tarea (regla 10)

El `summary` y `artifacts` de `work_report` `done` incluyen:

- **Rama**: nombre y si se hizo push a `origin`.
- **Commits**: hash corto y asunto de cada uno (`git log --oneline <base>..HEAD`).
- **Archivos modificados**: lista (`git diff --name-only <base>..HEAD`).
- **Pruebas ejecutadas**: comando exacto, resultado resumido (totales, fallidas) y commit
  (`git rev-parse --short HEAD`); lo no ejecutado, marcado como tal.
