---
inclusion: always
---

# Orquestación: reglas de coordinación (Conductor y agentes)

Coordinador: el **Conductor nativo de Kiro Crew** (`kirocrew-conductor`, modo Conductor
del panel de Kiro Crew). Lleva el estado en su **work ledger**: un ítem por actividad,
una sesión por ítem, verificación con `accept_eval`. El plan completo está en
`.kiro/orchestration/execution-plan.md` y la meta para pegar en Conductor en
`.kiro/orchestration/conductor-goal.md`.

## Especialistas que Conductor despacha (`agent` explícito en cada `session_create`/`work_dispatch`)

| Agente | Rol | Escribe solo en |
|---|---|---|
| `pp-business-analyst` | Requisitos, supuestos, criterios de aceptación, trazabilidad | `docs/requirements.md`, `docs/acceptance-criteria.md`, `docs/assumptions.md` |
| `pp-solution-architect` | Arquitectura, ADR, contratos API, diagramas local y AWS; README y resumen de negocio en la Fase 7 | `ARCHITECTURE.md`, `docs/architecture-decisions.md`, `docs/api/**`, (Fase 7) `README.md`, `BUSINESS_SUMMARY.md`, `.env.example` |
| `pp-backend-engineer` | API .NET 8, dominio, persistencia, asíncrono, tesorería simulada, pruebas unitarias e integración | `backend/**` excepto `backend/tests/ProntoPago.AcceptanceTests/**` (después de crear su esqueleto) |
| `pp-frontend-engineer` | Angular 17+ | `frontend/**` |
| `pp-qa-security` | Plan y ejecución de pruebas, revisión de seguridad, colección de solicitudes, revisiones de diseño e integración | `docs/test-plan.md`, `docs/test-results.md`, `docs/security-review.md`, `docs/reviews/**`, `docs/requests/**`, `docs/delivery-checklist.md`, `backend/tests/ProntoPago.AcceptanceTests/**` |

Todos pueden escribir su propio borrador de uso de IA en `docs/ai-usage/<id-del-ítem>.md`.
Archivos de solo lectura para todos los agentes: `docs/source/**`, `.kiro/**`, `AI_USAGE.md`.

## Reglas obligatorias

1. **Un módulo, un dueño a la vez.** Dos ítems abiertos nunca escriben las mismas rutas.
   La tabla de arriba es la propiedad de rutas; un ítem que necesite tocar una ruta ajena
   reporta `question` a Conductor.
2. **Contratos únicos.** Los contratos de `docs/api/` aprobados en la puerta G2 son la
   única fuente. Backend los implementa, frontend los consume, QA los prueba. Nadie los
   cambia sin un ítem de cambio aprobado por Conductor y por el usuario.
3. **Sin decisiones contradictorias.** Si backend y frontend necesitan una decisión que
   el contrato o un ADR no cubre, reportan `question`; Conductor la resuelve, la registra
   con `action=decide` y la envía a ambos.
4. **Toda decisión arquitectónica relevante** queda en `docs/architecture-decisions.md`.
5. **Las reglas RN-01..RN-20 no se modifican.** Un cambio de interpretación requiere
   aprobación del usuario (caso de consulta humana) y queda en `docs/assumptions.md`.
6. **Las pruebas críticas se ejecutan y dejan evidencia**: comando exacto, salida
   resumida, número de pruebas, commit (`git rev-parse --short HEAD`). Sin evidencia,
   la prueba no cuenta.
7. **Bloqueos a Conductor**: `work_report` con `blocked` (dependencia externa) o
   `question` (decisión de Conductor), con la recomendación propia.
8. **Conductor revisa antes de cerrar.** Un `done` es una afirmación. Conductor ejecuta
   `accept_eval`, lee la evidencia (archivos cambiados del commit) y, para ítems de diseño
   o código, exige la revisión de otro agente distinto del autor antes de cerrar.
9. **Nada opcional antes de lo obligatorio.** Los opcionales (pantalla de operador,
   detector de atascos, correo simulado, CI) quedan en `Parked` hasta que VAL-1 esté
   aceptado.
10. **AI_USAGE.md con interacciones reales.** Cada ítem deja `docs/ai-usage/<id>.md`
    con: herramienta y modelo, el prompt recibido (seed) anonimizado, objetivo y
    contexto, resultado, y la verificación que el agente hizo. El campo "Su decisión"
    lo escribe el candidato al consolidar en `AI_USAGE.md`. Nadie inventa entradas.
11. **Sin secretos ni datos reales.** Claves de firma JWT y contraseñas de desarrollo por
    variable de entorno; en `.env.example` solo marcadores evidentes. Antes de cada commit,
    revisar el diff en busca de secretos.
12. **Nada se declara terminado si no cumple sus criterios** de
    `docs/acceptance-criteria.md`. Un criterio no verificado se reporta como no verificado.

## Git

La política completa (ramas por rol, validaciones previas al commit, push e informe final)
está en `.kiro/steering/git-policy.md` y es obligatoria. Resumen:

- Dos ramas largas: `release` (desarrollo, integración y pruebas) y `main` (solo lo estable y
  probado; se actualiza solo desde `release` tras pruebas en verde). Nunca se trabaja sobre
  `main` ni `release`: cada ítem va en su rama, con base en `release` (`feature/backend-<item>`,
  `feature/frontend-<item>`, `test/<item>`, `docs/<item>`). Sin fusión (a `release` o `main`)
  ni push a `main` sin aprobación del usuario (puerta `human_approval`).
- Cada ítem termina con al menos un commit propio, pequeño y con mensaje comprensible
  (Conventional Commits). El enunciado exige 10 o más commits que muestren la evolución.
- Agregar solo las rutas propias: `git add <rutas>` y `git commit -m "<mensaje>" -- <rutas>`
  (la forma con rutas confirma solo esas rutas aunque otro agente tenga archivos en el
  índice). Nunca `git add -A`, `git commit -a`, `--amend` sobre commits ajenos, `reset`,
  `git clean -fd`, `push --force` ni reescritura de historial.
- Si `index.lock` está ocupado por otro agente, esperar unos segundos y reintentar.

## Protocolo de trabajo de cada especialista dentro de Kiro Crew

1. Primera llamada: `work_brief`. Su `title` y `acceptance` definen el trabajo. Si
   responde `not_bound` o la herramienta no existe, el mensaje recibido es la tarea
   completa y no se usa `work_report`.
2. Leer las rutas que indica el seed y los archivos de steering y skills de su rol.
3. Primer `work_report` `progress` en cinco líneas: Ask, State, Items, Not doing, Risks.
4. `done` solo con evidencia en `artifacts` (commit, rutas, comando de prueba y resultado).
   El `summary` va en español, con hechos y rutas, máximo 500 caracteres.

## Conductor: reglas propias de este proyecto

- Despachar siempre con `agent` explícito con el nombre `pp-*` del rol del ítem (tabla de
  arriba). Si la instalación no lo resuelve, usar el respaldo documentado en
  `.kiro/orchestration/README.md` (sección "Ruta C").
- Respetar las dependencias y puertas del plan: G1 (requisitos) y G2 (arquitectura y
  contratos) son `human_approval`; ningún ítem de la Fase 4 se despacha antes de G2.
- Paralelo seguro solo entre líneas con rutas disjuntas: backend, frontend y QA.
  Dentro de una línea, los ítems van en orden y reutilizan la sesión del mismo dueño.
- Toda revisión o prueba de un entregable la hace un agente distinto de su autor.
- Un defecto encontrado por QA se convierte en un ítem `FIX-*` para el dueño de la ruta,
  y QA vuelve a verificar.
