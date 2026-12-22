# Plan de ejecución para Conductor

Plan de referencia que el Conductor nativo de Kiro Crew (`kirocrew-conductor`) usa para
descomponer la meta de `.kiro/orchestration/conductor-goal.md` en ítems del work ledger.
Las reglas de coordinación están en `.kiro/steering/orchestration.md` (Conductor las
recibe porque su spec carga `file://.kiro/steering/**/*.md`).

Convenciones:

- `REPO` = ruta absoluta de este repositorio (`D:\Dev_Tools\FK_TEST_CASE`).
- `BASE` = `git -C REPO rev-parse HEAD` tomado **justo antes** de despachar el ítem.
- Aceptaciones (tipos del evaluador de Kiro Crew):
  - `git_commit`: `{"kind":"git_commit","repo":"REPO","branch":"RAMA","base":"BASE"}`, donde `RAMA` es la rama del ítem según `.kiro/steering/git-policy.md` (`feature/backend-<item>`, `feature/frontend-<item>`, `test/<item>` o `docs/<item>`), con base en `release`; nunca `main` ni `release`. `BASE` es el HEAD de `release`.
    Conductor revisa en la evidencia que los archivos cambiados son los del ítem.
  - `file`: `{"kind":"file","path":"REPO\\<ruta>","min_bytes":N,"newer_than":"<hora de despacho ISO-8601 con zona>"}`.
  - `human_approval`: puerta que decide el usuario.
- Presupuesto: primera línea del seed `budget: <N>m`.
- `agent`: siempre explícito. Ver `.kiro/orchestration/README.md` para el nombre efectivo
  según la ruta de instalación (A: `pp-*`; C: `kirocrew-worker` con rol por archivo).

## Requisito previo (Ronda 0)

- El repositorio tiene al menos un commit en `release` (el de esta configuración); sin él no existe
  `BASE` para `git_commit`.
- Conductor registra la meta (`action=goal`) con el texto de `conductor-goal.md`.
- Conductor despacha **un revisor del plan** (regla nativa: "A reviewer grills your plan")
  con `agent: kirocrew-worker`, `agent_kind: "template"`, sembrado con este archivo. Solo
  reporta; Conductor responde cada punto antes de la Fase 1.

## Grafo de dependencias

```mermaid
flowchart LR
  BA[P1-BA requisitos] --> G1{G1 aprobación usuario}
  G1 --> ARCH[P2-ARCH arquitectura y contratos]
  ARCH --> AREV[P2-REV revisión QA del diseño]
  AREV --> G2{G2 contratos congelados}
  G2 --> QAP[P3-QA plan de pruebas y .http]
  G2 --> BE1[BE-1 fundaciones]
  G2 --> FE1[FE-1 base Angular, login, facturas, cupo]
  BE1 --> BE2[BE-2 dominio y cotización]
  BE2 --> BE3[BE-3 confirmación atómica, idempotencia, consultas]
  BE3 --> BE4[BE-4 desembolso asíncrono, tesorería, operador]
  FE1 --> FE2[FE-2 simulación y confirmación]
  FE2 --> FE3[FE-3 negociaciones y línea de tiempo]
  BE1 --> QAA[QA-ACC pruebas de aceptación ES-01..ES-12]
  QAP --> QAA
  BE4 --> INT[INT-1 integración]
  FE3 --> INT
  QAA --> INT
  INT --> VAL[VAL-1 validación completa]
  VAL --> DOC1[DOC-1 README, BUSINESS_SUMMARY, .env.example]
  DOC1 --> DOC2[DOC-2 verificación de entrega]
  DOC2 --> GF{G-FINAL aprobación usuario}
```

Líneas paralelas seguras (rutas disjuntas): **backend** (BE-1→BE-4), **frontend**
(FE-1→FE-3) y **QA** (P3-QA→QA-ACC). Dentro de cada línea los ítems son secuenciales y
reutilizan la sesión del mismo dueño ("bind a finished worker only to the next step of
its own line"). Los defectos generan ítems `FIX-*` en la línea del dueño.

## Ítems

### Fase 1 — Análisis funcional

| Campo | P1-BA |
|---|---|
| Agente | `pp-business-analyst` |
| Depende de | Ronda 0 |
| Escribe | `docs/requirements.md`, `docs/acceptance-criteria.md`, `docs/assumptions.md`, `docs/ai-usage/P1-BA.md` |
| Aceptación | `git_commit` |
| Presupuesto | 30m |
| Conductor revisa | Que existan los tres archivos; que la matriz cubra RN-01..RN-20, RF-01..RF-11, RF-F1..RF-F6, ES-01..ES-12 sin huecos; que los supuestos no contradigan `business-rules.md`. |

**G1** (`human_approval`): el usuario aprueba requisitos y supuestos. Conductor le muestra
la lista de supuestos `SUP-xx` y los marcados "requiere aprobación".

### Fase 2 — Diseño arquitectónico

| Campo | P2-ARCH | P2-REV |
|---|---|---|
| Agente | `pp-solution-architect` | `pp-qa-security` (no es el autor) |
| Depende de | G1 | P2-ARCH aceptado |
| Escribe | `ARCHITECTURE.md`, `docs/architecture-decisions.md`, `docs/api/openapi.yaml`, `docs/api/errors.md`, `docs/api/README.md`, `docs/ai-usage/P2-ARCH.md` | `docs/reviews/architecture-review.md`, `docs/ai-usage/P2-REV.md` |
| Aceptación | `git_commit` | `git_commit` |
| Presupuesto | 60m | 20m |
| Conductor revisa | ADR para las 8 decisiones de la sección 7; contratos cubren RF-01..RF-11 y los 11 tipos de error; ningún contrato acepta montos/tasas/estados del cliente; vista 1 y vista 2 separadas; tabla de ≥ 5 fallas. | Hallazgos con severidad. Cada hallazgo "bloqueante" vuelve a P2-ARCH (misma sesión del arquitecto) antes de G2. |

**G2** (`human_approval`): el usuario aprueba ADR y contratos. Desde aquí `docs/api/**` y
`docs/architecture-decisions.md` quedan congelados; un cambio es un ítem `CHG-*` aprobado.

### Fase 3 — Preparación de pruebas (en paralelo con el inicio de la Fase 4)

| Campo | P3-QA |
|---|---|
| Agente | `pp-qa-security` |
| Depende de | G2 |
| Escribe | `docs/test-plan.md`, `docs/requests/*.http`, `docs/ai-usage/P3-QA.md` |
| Aceptación | `git_commit` |
| Presupuesto | 40m |
| Conductor revisa | Matriz de trazabilidad completa; un caso por ES con datos del Anexo A, reloj fijo y modo de tesorería; `.http` contra rutas de `docs/api/openapi.yaml`, sin secretos. |

### Fase 4 — Implementación (tres líneas en paralelo tras G2)

| Ítem | Agente | Depende de | Alcance | Aceptación | Presupuesto |
|---|---|---|---|---|---|
| BE-1 | `pp-backend-engineer` | G2 | Solución y capas; configuración y reloj fijable; base de datos, migraciones y semilla del Anexo A con un comando; `/health`; login de desarrollo y validación JWT con roles; formato de error estable y `correlationId`; middleware de idempotencia (RN-18); esqueleto vacío de `backend/tests/ProntoPago.AcceptanceTests` registrado en la solución. | `git_commit` | 60m |
| BE-2 | `pp-backend-engineer` (misma sesión) | BE-1 | Dominio financiero (RN-01..RN-07), calendario y fecha valor, tasas, elegibilidad (RN-08, RN-09), cotización y vigencia (RN-10); RF-01, RF-02, RF-07; pruebas unitarias con vectores del Anexo B. | `git_commit` | 45m |
| BE-3 | `pp-backend-engineer` (misma sesión) | BE-2 | Confirmación atómica (RN-11, RN-12), máquina de estados (RN-13, RN-14), auditoría (RN-20), cancelación (RF-06), consultas RF-03..RF-05 y RF-08; outbox en la transacción; pruebas de integración de concurrencia (ES-03, ES-05). | `git_commit` | 75m |
| BE-4 | `pp-backend-engineer` (misma sesión) | BE-3 | Worker de desembolso, tesorería simulada con 4 modos y registro de pagos, reintentos y resultado desconocido (RN-15..RN-17), recuperación tras reinicio, RF-09, RF-10, OpenAPI en ejecución (RF-11). | `git_commit` | 75m |
| FE-1 | `pp-frontend-engineer` | G2 | Proyecto Angular 17+, ingreso por rol (RF-F1), cliente API e interceptor (token, `Idempotency-Key`, correlación), lista de facturas con selección de elegibles (RF-F2), cupo visible (RF-F6). | `git_commit` | 45m |
| FE-2 | `pp-frontend-engineer` (misma sesión) | FE-1 | Simulación con desglose y vigencia restante (RF-F3), confirmación sin doble envío (RF-F4). | `git_commit` | 45m |
| FE-3 | `pp-frontend-engineer` (misma sesión) | FE-2 | Lista y detalle de negociaciones con línea de tiempo y actualización sin recargar (RF-F5); vistas mínimas de operador para RF-08/RF-09 si el tiempo lo permite tras lo obligatorio. | `git_commit` | 45m |
| QA-ACC | `pp-qa-security` (misma sesión de P3-QA) | P3-QA y BE-1 | Pruebas automatizadas ES-01..ES-12 en `backend/tests/ProntoPago.AcceptanceTests`; se vuelven verdes a medida que BE-2..BE-4 aterrizan. | `git_commit` | 90m |

Conductor, en cada `done` de la Fase 4: `accept_eval`; revisar que el commit solo toca las
rutas del dueño; exigir en `artifacts` el comando de build y pruebas con su resultado. Un
`done` sin evidencia de pruebas se responde con un steer pidiendo la evidencia, no se cierra.

### Fase 5 — Integración

| Campo | INT-1 |
|---|---|
| Agente | `pp-qa-security` |
| Depende de | BE-4, FE-3, QA-ACC |
| Escribe | `docs/reviews/integration-review.md`, `docs/ai-usage/INT-1.md` |
| Verifica | OpenAPI en ejecución = `docs/api/openapi.yaml`; frontend ↔ backend (CORS, token, errores, idempotencia en reintentos); persistencia tras reinicio; worker asíncrono procesando la cola; correlación extremo a extremo. |
| Aceptación | `git_commit` |
| Presupuesto | 45m |

INT-1 integra en `release` (las ramas de tarea aceptadas se fusionan en `release` con `git merge --no-ff` por aprobación permanente del usuario; `main` sigue requiriendo aprobación explícita).

Cada discrepancia → ítem `FIX-BE-n` o `FIX-FE-n` al dueño (misma sesión de su línea);
cuando aterriza, INT-1 se vuelve a verificar.

### Fase 6 — Validación

| Campo | VAL-1 |
|---|---|
| Agente | `pp-qa-security` |
| Depende de | INT-1 aceptado y todos los `FIX-*` cerrados |
| Escribe | `docs/test-results.md`, `docs/security-review.md`, `docs/ai-usage/VAL-1.md` |
| Ejecuta | `dotnet test` completo; ES-01..ES-12 automatizados y con `.http`; vectores del Anexo B; concurrencia en varias rondas; reinicio a mitad de desembolso; revisión de seguridad (JWT vencido/alterado/`alg:none`, roles, aislamiento, campos extra, secretos en historial). |
| Aceptación | `git_commit` |
| Presupuesto | 60m |

VAL-1 se ejecuta sobre `release`.

VAL-1 solo se acepta si `docs/test-results.md` muestra **cada** ES-01..ES-12 ejecutado sobre
el commit indicado, sin defectos abiertos de severidad alta. Después de VAL-1 se pueden
mover a Plan los opcionales de `Parked` si el usuario lo pide.

### Fase 7 — Documentación y entrega

| Campo | DOC-1 | DOC-2 |
|---|---|---|
| Agente | `pp-solution-architect` | `pp-qa-security` |
| Depende de | VAL-1 | DOC-1 |
| Escribe | `README.md`, `BUSINESS_SUMMARY.md`, `.env.example`, actualización de `ARCHITECTURE.md` con lo realmente implementado, `docs/ai-usage/DOC-1.md` | `docs/delivery-checklist.md`, `docs/ai-usage/DOC-2.md` |
| Aceptación | `git_commit` | `git_commit` |
| Presupuesto | 45m | 30m |

DOC-2 verifica y deja evidencia de:

- `README.md`: seguido paso a paso desde un clon limpio (`git clone REPO "$env:TEMP\prontopago-clean-clone"`),
  instala, carga semilla, ejecuta backend y frontend, con versiones y usuarios de prueba,
  supuestos y limitaciones.
- `ARCHITECTURE.md`, `AI_USAGE.md`, `BUSINESS_SUMMARY.md` (≤ 2 páginas), `.env.example`
  (sin valores reales), `docs/requests/` (ES-01..ES-12), migraciones y datos semilla.
- `git rev-list --count HEAD` ≥ 10 y mensajes comprensibles (`git log --oneline`).
- Sin secretos en el historial (`git log -p` filtrado por patrones de clave/token).
- `AI_USAGE.md` consolidado por el candidato desde `docs/ai-usage/` y coherente con los
  commits. DOC-2 no inventa entradas: si falta, lo reporta.

**G-FINAL** (`human_approval`): el usuario revisa `docs/delivery-checklist.md` y aprueba.

**G-PROMO** (`human_approval`): una única promoción a `main` al final. Se crea o actualiza `main` desde `release` (ya probada en VAL-1 y aprobada en G-FINAL); la fusión y el push a `main` los aprueba el usuario.

## Plantilla de seed

```
budget: <N>m
Rol: <agente>. Ítem: <ID> — <título>.
Lee primero: .kiro/agents/prompts/<rol>.md, .kiro/orchestration/execution-plan.md (ítem <ID>),
y las rutas: <entradas del ítem>.
Haz: <alcance del ítem, copiado de la tabla>.
Escribe solo: <rutas del ítem>.
Aceptación: <objeto de aceptación>. Además: commit propio con mensaje comprensible y
docs/ai-usage/<ID>.md.
Reporta con work_report (progress al empezar, done con commit, rutas y evidencia de pruebas).
```

## Gestión del tiempo

Ruta crítica estimada: P1-BA 30 + G1 + P2-ARCH 60 + P2-REV 20 + G2 + BE-1..BE-4 255 +
INT-1 45 + VAL-1 60 + DOC-1 45 + DOC-2 30 ≈ 9 h de trabajo de agentes más el tiempo de las
puertas humanas. Si a mitad del plazo de 48 h la línea backend va atrasada, Conductor
recorta primero FE-3 (vistas de operador) y los opcionales, nunca RN, ES ni seguridad.
