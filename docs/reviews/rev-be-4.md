# Revisión REV-BE-4: BE-4, REFAC-BE y reverificación de FIX-FE-1

- Revisor: `pp-qa-security` (autores distintos: `pp-backend-engineer`, `pp-frontend-engineer`).
- Objetos y commits:
  - `feature/backend-be-4` @ `9071536` (desembolso, tesorería simulada, reintentos, retry y close, fix de `GET /credit`).
  - `feature/backend-refac-be` @ `8c76c81` (sale de be-4: PostgreSQL 16, EF Core, un tipo por archivo, RF-X1, Dockerfile, purga de claves). Se leyó el código final de esta rama, que contiene BE-4.
  - `feature/frontend-fix-fe-1` @ `e79521e`.
- Base de comparación: `origin/release` @ `e88ea06`. `git merge-tree` de release con refac-be: **sin conflictos**.
- Método: lectura con `git show` y `git grep`. **No se compiló ni se ejecutó ninguna prueba** (restricción de memoria). Líneas de archivo en los commits indicados.
- Referencias: `docs/api/openapi.yaml`, `docs/api/errors.md`, ADR-005..ADR-009 y ADR-019 (este último solo existe en `origin/docs/infra-adr`), `.kiro/steering/coding-standards.md`, `docs/reviews/fe-review.md`.

## Veredicto

**APROBADO CON CONDICIONES. Se puede fusionar a `release`** (backend y FIX-FE-1). Sin hallazgos críticos ni altos.

| Severidad | Cantidad |
|---|---:|
| Crítico | 0 |
| Alto | 0 |
| Medio | 2 |
| Bajo | 9 |

Condiciones, sin bloquear la fusión:

1. Fusionar `docs/infra-adr` antes o junto con refac-be (B-04): hoy `release` dice SQLite y el código dice PostgreSQL.
2. Abrir un `FIX-*` para M-01 (backend) y comprobar M-02 (frontend) con la imagen Docker real antes de la entrega.

## Hallazgos del backend

### Medios

**M-01. La tesorería simulada traga cualquier `DbUpdateException` al registrar el pago y responde `Paid`.**
`backend/src/ProntoPago.Infrastructure/Treasury/SimulatedTreasuryGateway.cs:91-94`. El `catch` está pensado para la carrera por referencia única (línea 93), pero no mira el código de error. Una falla distinta de `23505` (conexión cortada, FK, tiempo de espera de PostgreSQL) devuelve `PaymentResult.Paid` sin fila en `treasury_payments`. El procesador (`DisbursementProcessor.cs:148-157`) pasa a `DISBURSED` y mueve el cupo a utilizado con un pago que el registro de tesorería no tiene. Rompe la evidencia de RN-15 ("registro de pagos reales") y la regla RN-17 (el resultado se confirma por consulta). Es el mismo patrón que sí se hizo bien en `EfIdempotencyStore.cs:28` (filtra `SqlState: "23505"`).
Recomendación: capturar solo `PostgresException { SqlState: "23505" }`; cualquier otra excepción se deja subir y el procesador la trata como intento fallido (la consulta por referencia siguiente decide). Agregar una prueba de que un error distinto no devuelve `Paid`.
Reglas: RN-15, RN-17.

**M-02 (frontend, ver más abajo).** Está en la sección de frontend.

### Bajos

**B-01. El cierre de desembolso inconsistente reintenta sin fin y sin estado de salida.** `DisbursementProcessor.cs:286-289`. Si tras un pago confirmado las filas afectadas no coinciden, lanza `InvalidOperationException`; la transacción se revierte, el arrendamiento vence y el mismo mensaje vuelve a fallar cada ciclo (`DisbursementWorker.cs:58-62` solo registra el error). La negociación queda en `DISBURSING` con el pago hecho. No paga dos veces (la consulta previa devuelve `Paid`), pero no hay alarma más allá del log. Es el caso que cubriría el detector de atascados (opcional). Recomendación: dejar un comentario `// shortcut:` que lo diga. Reglas: RN-14, RN-17.

**B-02. `close` consulta la referencia fuera de la transacción y luego cierra.** `EfNegotiationOperations.cs:378-406`. Entre la consulta (`NOT_FOUND`) y el `UPDATE` condicional un pago tardío de una tesorería real podría aparecer. Con la tesorería simulada no ocurre (el trabajador no corre en `DISBURSEMENT_FAILED`), así que es teórico. El comentario de la línea 378 explica por qué va fuera de la transacción pero no nombra el límite. Recomendación: `// shortcut:` que diga "con tesorería real, reconciliar pagos tardíos tras el cierre". Reglas: RN-15, RN-17.

**B-03. El `Release` del middleware puede borrar la fila de otra solicitud.** `IdempotencyMiddleware.cs:187-190` y `EfIdempotencyStore.cs:72-75`. Si `EfIdempotencyScope.CompleteAsync` lanza porque otra solicitud retomó la clave (`EfIdempotencyScope.cs:19-22`), el `catch` ejecuta `ReleaseAsync` sobre la misma `(caller, key)`, que ya es de quien la retomó y sigue `IN_PROGRESS`. Efecto: se libera una clave ajena; un tercer reintento ejecutaría de nuevo, pero los efectos están protegidos por estado y unicidad, así que no hay doble efecto. Solo con una solicitud más lenta que `LockSeconds` (ya documentado como M-02 en el middleware). Reglas: RN-18.

**B-04. ADR-019 y el contrato no están en `release` ni en la rama revisada.** `git grep ADR-019` da 0 resultados en `origin/release` y en `feature/backend-refac-be`; da 7 en `origin/docs/infra-adr`. Los comentarios del código citan ADR-019 y `release` sigue con ADR-001 (SQLite) vigente. `docs/api/openapi.yaml` no cambió con REFAC-BE; no hace falta, porque el contrato no depende del motor. Recomendación: fusionar `docs/infra-adr` primero. Reglas: sección 6 de `architecture.md`.

**B-05. No hay prueba de la purga de claves de idempotencia.** `EfIdempotencyStore.cs:77-81` y su uso en `DisbursementWorker.cs:46`. Se vio la lista de pruebas de integración de refac-be: ninguna contiene `Purge`. La purga borra por `ExpiresAt < ahora` y `RetentionHours` es 24 (`appsettings.json:19`), así que cumple la vigencia mínima de RN-18, pero sin prueba un cambio de unidad (ms contra s) pasaría inadvertido. Reglas: RN-18.

**B-06. `close` con pago sin confirmar usa `TRANSITION_NOT_ALLOWED` con `reason` en el contexto.** `NegotiationErrors.cs:16-21`. Es coherente con el catálogo de códigos (`ErrorCode.cs` tiene 12), pero **no se verificó** que `openapi.yaml` y `errors.md` documenten `reason: PAYMENT_APPLIED | PAYMENT_UNCONFIRMED` en `close`; una búsqueda de `PAYMENT_UNCONFIRMED` en el contrato no se hizo. QA debe incluirlo en las pruebas de aceptación. Reglas: sección 5 de `architecture.md`.

**B-07. `double` en el cálculo de páginas.** `EfNegotiationOperations.cs:504` (`totalItems / (double)pageSize`). No es dinero, pero el estándar prohíbe `double` en cálculo financiero y el revisor automático lo marcará. Recomendación: `(totalItems + pageSize - 1) / pageSize`.

### Cumple (backend)

| Punto | Resultado | Evidencia |
|---|---|---|
| RN-12 cupo atómico | Cumple | `EfNegotiationOperations.cs:108-114`: `ExecuteUpdateAsync` con `Where(limite - reservado - utilizado >= total)` y cuenta de filas, dentro de la transacción de `ConfirmOnceAsync` (`:67`). Sin lectura previa. Límite del proveedor igual (`:117-123`). Reintento ante `40001`/`40P01` hasta 3 veces (`:24-50`) y 503 si se agota. |
| RN-09/RN-11 todo o nada | Cumple | Factura fallida acumula motivos (`:87-104`) y lanza; al salir de `await using var tx` sin `CommitAsync` hay rollback. El motivo por factura sale de `NotEligibleAsync` (`:198-223`). |
| RN-08 una negociación activa | Cumple | Reserva condicional (`:92-94`) más índice único parcial `ux_negotiation_items_active_invoice` (`NegotiationItemConfiguration.cs`, `HasFilter("is_active")`) y manejo de `23505` (`:135-141`). |
| RN-15 pago una vez | Cumple, con M-01 | Referencia `"PAY-" + guid` (`NegotiationService.cs:18`), estable entre ciclos. La tesorería deduplica por `Reference` (`SimulatedTreasuryGateway.cs:17-20`) y la tabla la tiene como clave. |
| RN-17 resultado desconocido | Cumple | El procesador consulta antes de pagar (`DisbursementProcessor.cs:113`), tras un `TIMEOUT` consulta de nuevo (`:164-168`, `:172-193`), y deja `AMBIGUITY_DETECTED`/`AMBIGUITY_RESOLVED` en la línea de tiempo. Cada llamada tiene tiempo máximo (`:198-215`). |
| RN-16 reintentos | Cumple | `EndAttemptAsync` (`:219-237`): espera creciente desde configuración, `FailCycleAsync` al agotar `MaxAttemptsPerCycle`; el rechazo definitivo no reintenta (`:149-153`). La espera vive en `outbox.available_at`, no en memoria. |
| ES-09 mensajes repetidos | Cumple | `IsPrimaryAsync` (`:327-329`) y estado y ciclo verificados antes de actuar (`:81-89`); duplicado se marca `DONE` sin pagar. |
| B-04 estado antes de pagar | Cumple | Segunda lectura justo antes de `PayAsync` (`:137-143`). Además `CONFIRMED→CANCELLED` solo sale de `CONFIRMED` y el procesador pasa a `DISBURSING` antes de pagar (`:94`), así que una cancelación posterior no es posible. Prueba `Consumer_NegotiationCancelledWhileMessagePending_DoesNotPay`. |
| Reinicio a mitad | Cumple | Arrendamiento en `outbox.lease_until` (`:61-64`), `RESUMED_AFTER_RESTART` (`:100-103`), prioridad a `DISBURSING` (`:55`) y consulta primero. Prueba `Restart_AfterPayingBeforeRecording_ResumesQueriesFirstAndDoesNotPayAgain`. |
| Varias instancias | Cumple | Toma del mensaje con `UPDATE` condicional y cuenta de filas (`:62-68`); transiciones con `Where(Status == from)` (`:243`, `:266`, `:306`). |
| Tesorería: 4 modos | Cumple | `OK`, `TRANSIENT_ERROR` (contador atómico por referencia, `:53-75`), `TIMEOUT_AFTER_SUCCESS` (inserta y luego lanza, `:30-34`), `PERMANENT_REJECTION` (`:24-25`). Cambiar el modo solo existe con `Development` y `Dev:EnableHooks` (`DevControllerFeatureProvider.cs`, `Program.cs:109-112`). |
| RF-09 retry y close | Cumple | Solo `OPERATOR` (`NegotiationsController.cs:35,44`); `retry` sube el ciclo y crea mensaje nuevo con la misma referencia (`EfNegotiationOperations.cs:328-343`); `close` consulta antes (SUP-13), libera cupo y facturas con cuenta de filas (`:267-286`). |
| RN-14 efectos | Cumple | `CompleteAsync` mueve reservado a utilizado y facturas a `NEGOTIATED` en una transacción con auditoría (`DisbursementProcessor.cs:262-300`); cancelar y cerrar liberan (`:267-286`). |
| RN-20 auditoría | Cumple | Tabla `audit_log` con triggers `BEFORE UPDATE OR DELETE` y `TRUNCATE` (`AuditImmutability.cs`); sin `Update`/`Remove` sobre `AuditLog` en el código. Prueba `AuditLog_UpdateAndDelete_AreRejectedByTriggers`. |
| RN-18 idempotencia | Cumple | Alta atómica por clave única `(caller_id, key)` (`EfIdempotencyStore.cs:13-36`), hash que incluye método, ruta y cuerpo, respuesta guardada en la transacción de los efectos (`EfIdempotencyScope`), retención de 24 h y purga (`:77-81`). Falla cerrado sin `sub` (`IdempotencyMiddleware.cs:42-47`). |
| RN-19 / ES-11 | Cumple | `Authorize(Roles=...)` en cada acción; el proveedor sale del token (`User.RequiredSupplierId()`); id ajeno o no UUID responde `NOT_FOUND` igual (`NegotiationService.cs:42,72`; `EfNegotiationOperations.cs:479-484`). `FallbackPolicy` exige usuario autenticado (`Program.cs:75-76`). |
| RF-X1 / SUP-22 | Cumple | `PUT /suppliers/{id}/credit-limit` solo `OPERATOR` (`SuppliersController.cs:14`), monto como texto con dos decimales (`CreditService.cs:12-13`), escritura condicional que no deja el límite bajo reservado más utilizado (`EfCreditStore.cs:26-36`), auditoría `CREDIT_LIMIT_ASSIGNED` y `Idempotency-Key` por el middleware. |
| Fix `GET /credit` | Cumple | `CreditService.GetAsync` (`:15-30`): el proveedor recibe el pagador y su fila; el operador recibe pagador y todos. Un proveedor sin fila responde `NOT_FOUND`. |
| Estructura (coding-standards) | Cumple | EF Core es el único acceso: sin `FromSql`, `ExecuteSql`, Dapper ni Sqlite (`git grep` sin resultados fuera de migraciones). Un tipo público por archivo: la comprobación por script sobre todo `backend/src` no halló archivos con más de uno (excluye migraciones). `Entities/`, `Configurations/` (una clase por archivo con `IEntityTypeConfiguration<T>`), `Enums/`, `Mappers/`, `Contracts/` y controladores delgados que solo llaman a servicios y mappers. `BusinessController` y `NegotiationsController` no contienen reglas. |
| Dinero | Cumple | `decimal` y columnas `*_cents` con conversor; solo `double` en B-07 (no es dinero). Sin `DateTime.Now`/`UtcNow`. |
| Dockerfile | Cumple | Dos etapas con SDK 8 y runtime ASP.NET 8, restore por capas, `USER app` (no root), sin secretos (claves por entorno), `.dockerignore` excluye `tests/`, `.env`, `*.db`. `appsettings.Development.json` viaja en la imagen pero solo se usa con `ASPNETCORE_ENVIRONMENT=Development`; el compose usa `Production` por defecto. Sin `HEALTHCHECK` (la imagen no trae `curl`; `GET /health` existe) y no se construyó la imagen. |
| Rutas `/dev` | Cumple | El controlador no se registra fuera de `Development` con la bandera (`DevControllerFeatureProvider.cs:15-24`) y la app falla al arrancar si la bandera está activa en otro entorno (`Program.cs:109-112`). |
| Secretos | Cumple | `appsettings.json:7` trae cadena de conexión sin contraseña; la semilla exige `PRONTOPAGO_SEED_PASSWORD` (`DatabaseSeeder.cs:26-31`). `git grep Password=` sin resultados. |
| Pruebas presentes | Presentes, no ejecutadas | Cubren ES-03, ES-05, ES-07, ES-08, ES-09, reinicio, cancelación con mensaje pendiente, retry tras rechazo, close con pago aplicado, resultado desconocido, límites de RF-X1 y triggers. Falta la de purga (B-05) y la de M-01. |

## Frontend: reverificación de FIX-FE-1 contra `fe-review.md`

Commits revisados: `5868a02`, `568d260`, `b67215b`, `13ecc58`, `2d32413`, `fb4726b`, `e79521e`.

### Medio

**M-02. La CSP puede impedir que carguen los estilos de producción (por verificar).**
`frontend/nginx-security-headers.conf:6` define `script-src 'self'` sin `unsafe-inline` ni hash. El build de producción de Angular 21 inlinea el CSS crítico (opción `optimization.styles.inlineCritical`, activa por defecto; `angular.json` solo la desactiva con `"optimization": false` en la configuración de desarrollo) y convierte el `<link>` de `styles-*.css` en `media="print" onload="this.media='all'"`. Un manejador `onload` en línea lo bloquea esa CSP: el `<link>` quedaría en `media="print"` y la página se vería sin estilos. Es un riesgo conocido de Angular con CSP estricta; **no se construyó la imagen ni se abrió en navegador**, por eso queda como medio por verificar. Recomendación: abrir la imagen con `docker compose up web` y mirar la consola; si falla, poner `"optimization": { "styles": { "inlineCritical": false } }` en la configuración de producción, o servir la CSP con `script-src-attr` según la guía de Angular. El `fix` correcto no debe volver a `unsafe-inline` en scripts.
Reglas: RN-19 (defensa en profundidad), RF-F1..RF-F6 (la vista debe usarse).

### Bajos

**B-08. El diálogo declara `aria-modal="true"` sin trampa de foco.** `action-confirm.html:1` y `action-confirm.ts`. El foco entra al título (`afterNextRender`), Escape cierra y el foco vuelve a quien abrió, pero Tab puede salir del diálogo hacia el resto de la página. Para `aria-modal` conviene ciclar el foco entre los dos botones o marcar el resto como `inert`. Impacto: accesibilidad, sin efecto sobre dinero.

**B-09. Revisión parcial de B-05, B-07 y B-08 de `fe-review.md`.** Los commits `2d32413` y `13ecc58` (anuncio del vencimiento, limpieza de `sessionStorage`, aviso de `config.json`, plazo de sesión acotado, `select` tipado) se confirmaron por su asunto, por el listado de archivos del diff y por la lectura de `app-config.service.ts` (avisos `console.warn` presentes) y `session-deadline.ts`. `quote-page.html`, `quote-page.ts` y `negotiations-page.html` no se leyeron línea por línea.

### Estado de cada hallazgo de REV-FE

| Hallazgo | Estado | Evidencia |
|---|---|---|
| M-01 cabeceras nginx perdidas | **Resuelto** | `nginx.conf`: las 4 `location` (`/config.json`, `/index.html`, assets, `/`) hacen `include /etc/nginx/security-headers.conf`. El archivo (`nginx-security-headers.conf`) trae `nosniff`, `X-Frame-Options DENY`, `Referrer-Policy` y CSP con `frame-ancestors 'none'`. El script de arranque lo genera desde la plantilla con el origen de la API (`docker-entrypoint-config.sh`, validado con lista de caracteres). Ver M-02 por la CSP. |
| B-01 `.npmrc` | **Resuelto** | El archivo ya no figura en `frontend/` (`git ls-tree`). Que `npm ci` funcione sin él lo afirma el commit `568d260`; no se ejecutó. |
| B-02 compose sin `environment` | Sin cambio | Es del dueño de infraestructura (`docker-compose.yml`). El `Dockerfile` mantiene el valor por omisión y deja `-e API_BASE_URL` como vía. |
| B-03 foco del diálogo | **Resuelto**, con B-08 | `action-confirm.ts`: foco al título, Escape (si no está `busy`), devolución del foco a `opener` o a `#main`. `negotiation-detail-page.ts:86-90`: `effect` descarta `pending` si la acción ya no aplica. |
| B-04 sondeo | **Resuelto** | `polling-stops.ts`: se detiene en estados finales y en `DISBURSEMENT_FAILED`. `negotiation-detail-page.ts:158-169` y `:72-77`: con pestaña oculta no consulta, marca `resumeOnVisible` y retoma en `visibilitychange`; `pollingStopped` ofrece actualizar a mano. Tras reintentar, `reload()` retoma el sondeo si el estado lo pide (`:128`). |
| B-05 vencimiento sin `aria-live` | Resuelto por commit, no leído | Ver B-09. |
| B-06 un tipo público por archivo | **Resuelto** | 10 archivos nuevos (`action-texts.ts`, `final-statuses.ts`, `action-intent.ts`, `missing-idempotency-intent-error.ts`, `idempotency-intent.ts`, `stored-quote.ts`, `poll-interval.ts`, etc.); el diff quita las definiciones de `api-interceptor.ts`, `idempotency-key.store.ts`, `quote.store.ts`. |
| B-07 `sessionStorage` tras confirmar | Resuelto por commit, no leído | Ver B-09. |
| B-08 casos de borde de configuración | **Resuelto** | `app-config.service.ts`: tres avisos `console.warn` (estado no OK, `apiBaseUrl` inválido, JSON ausente). |

## No verificado

- Compilación, pruebas (79 unitarias y 96 de integración que declara BE-4; 58 del frontend) e imagen Docker: no se ejecutaron.
- Comportamiento real contra PostgreSQL 16 (interbloqueos, `40001`, cuenta de filas de `ExecuteUpdateAsync`): solo se revisó el código; la concurrencia ES-03 y ES-05 depende de las pruebas del autor.
- Que `docs/api/openapi.yaml` documente `reason` en el error de `close` (B-06) y el cuerpo de `PUT /suppliers/{id}/credit-limit` campo a campo: se confirmó que las rutas existen (`credit-limit`, `retry`, `close`, `/dev/*`), no cada campo.
- Migración `Initial`: no se leyó completa (solo `AuditImmutability` y las configuraciones de `negotiation_items`, `idempotency_keys`, `audit_log`).
- Contraste, lector de pantalla y 360 px en el frontend.
