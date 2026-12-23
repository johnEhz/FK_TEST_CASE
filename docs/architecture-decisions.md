# Decisiones de arquitectura (ADR)

- Ítem: P2-ARCH. Dueño: `pp-solution-architect`. Estado de todas: **propuesta**, a la espera de la puerta G2 (aprobación del usuario). Tras G2 son vinculantes para backend, frontend y QA.
- Cada ADR tiene contexto, opciones, decisión, consecuencias y las reglas RN/ES/SUP que atiende.
- No cambian reglas de negocio. Lo que añade un supuesto nuevo se marca "Supuesto nuevo" y va a Conductor.

## Índice y relación con la sección 7 del enunciado

| Punto de la sección 7 | ADR |
|---|---|
| 1. Base de datos, atomicidad de la reserva y unicidad de negociaciones | ADR-001, ADR-005 |
| 2. Idempotencia y tiempo de las claves | ADR-006 |
| 3. Concurrencia del cupo y varias instancias | ADR-005 |
| 4. Pago una sola vez y resultado desconocido | ADR-008 |
| 5. Reinicio a mitad de un desembolso | ADR-009 |
| 6. Cambio de tasa entre cotizar y confirmar | ADR-010 |
| 7. Hora de cambio de día hábil y cotización de las 23:59 | ADR-004 |
| 8. Servicios de AWS elegidos y descartados | ADR-015 |

| ADR | Tema |
|---|---|
| ADR-001 | Motor de base de datos local: SQLite (reemplazado por ADR-019) |
| ADR-002 | Forma de la solución y capas |
| ADR-003 | Dinero, redondeo y tasas |
| ADR-004 | Reloj, calendario, cambio de día y cotización de las 23:59 |
| ADR-005 | Reserva atómica del cupo del pagador y del proveedor |
| ADR-006 | Idempotencia de escrituras |
| ADR-007 | Outbox y trabajador asíncrono |
| ADR-008 | Pago como máximo una vez y resultado desconocido |
| ADR-009 | Reinicio a mitad de un desembolso |
| ADR-010 | Tasa y valores congelados en la cotización |
| ADR-011 | Expiración de `QUOTED` a `EXPIRED` |
| ADR-012 | Autenticación, autorización y privacidad entre proveedores |
| ADR-013 | Auditoría inmutable y línea de tiempo |
| ADR-014 | Convenciones del contrato API y ganchos de desarrollo |
| ADR-015 | Servicios de AWS (solo diseño) |
| ADR-016 | `global.json` fijado a SDK 8.0.x |
| ADR-017 | Tesorería simulada |
| ADR-018 | Actualización de estado en el frontend |
| ADR-019 | PostgreSQL 16 en contenedor (reemplaza a ADR-001) |
| ADR-020 | Sobre estándar de respuesta y paginación estándar |
| ADR-021 | Usuarios con varios roles y rol activo en el token |
| ADR-022 | Filtro por estado y paginación en GET /invoices |
| ADR-023 | Motivo INVOICE_PAST_DUE y reloj fijo en la demo |
| ADR-024 | Estado visible de la factura, impacto en el cupo, login por correo y correo recordado |
| ADR-025 | Descarga de negociaciones en PDF, generada en el backend |
| ADR-026 | Rutas del frontend por rol |
| ADR-027 | Resumen de la selección de facturas (panel lateral y modal Simular) |

---

## ADR-001. Motor de base de datos local: SQLite

- **Estado: REEMPLAZADO por ADR-019 (PostgreSQL 16 en contenedor).** Se conserva como historial; no aplicar.

- **Estado: REEMPLAZADO por ADR-019 (PostgreSQL 16 en contenedor).** Se conserva como historial; no aplicar.

- **Contexto.** Se necesita una base relacional local, sin costo, que se ejecute con el README y sin instalar servidores. Debe permitir escrituras condicionales, restricciones `CHECK`, índices únicos parciales y triggers. Atiende RN-08, RN-11, RN-12, RN-20 y la sección 7, puntos 1 y 3.
- **Opciones.**
  1. SQLite (archivo, modo WAL) con EF Core.
  2. PostgreSQL en Docker.
  3. SQL Server LocalDB o Express.
- **Decisión.** Opción 1. Archivo `prontopago.db` configurado por `ConnectionStrings__Default`. Modo WAL (persistente en el archivo) y, **en cada conexión que se abre** (interceptor de conexión de EF Core o cadena `Foreign Keys=True;Default Timeout=5`): `PRAGMA busy_timeout = 5000` y `PRAGMA foreign_keys = ON`. Estas dos opciones son por conexión y se pierden en cada conexión nueva del pool; sin ellas habría `SQLITE_BUSY` inmediato con 20 solicitudes en paralelo (ES-03) y claves foráneas sin aplicar. Una prueba abre una conexión nueva y comprueba ambos valores.
- **Reglas de uso que el código debe cumplir.**
  1. Toda transacción de escritura empieza con una **sentencia de escritura** (el `UPDATE` condicional del cupo o el `INSERT` de la clave). Nunca "leer y luego escribir" dentro de una transacción diferida: en WAL esa mejora de lectura a escritura puede fallar con `SQLITE_BUSY`. Si falla, la transacción se reintenta como máximo 3 veces dentro del caso de uso.
  2. Transacciones cortas, sin llamadas de red adentro (la llamada a tesorería nunca va dentro de una transacción de negocio).
  3. Dinero en columnas `INTEGER` de centavos (`*_cents`). EF Core guarda `decimal` como `TEXT` en SQLite y eso rompe sumas y comparaciones en SQL. El conversor `decimal` a `long` (multiplicar por 100, exacto porque los montos tienen 2 decimales) mantiene el dominio en `decimal` y la base en enteros.
  4. Instantes en `INTEGER` de milisegundos UTC.
- **Atomicidad y unicidad (punto 1 de la sección 7).** La reserva es una transacción con `UPDATE` condicionales (ADR-005). La unicidad de "una factura en una sola negociación activa" tiene dos barreras: el `UPDATE ... WHERE status = 'AVAILABLE'` con cuenta de filas, y un índice único parcial `negotiation_items(invoice_id) WHERE is_active = 1`. La segunda es la que sigue valiendo aunque el código tenga un error.
- **Consecuencias.** Un escritor a la vez: correcto, sin paralelismo real de escritura. Con varias instancias sobre el mismo archivo sigue siendo correcto (bloqueo de archivo del motor), pero solo en la misma máquina. Para producción se cambia a PostgreSQL (ADR-015): el SQL condicional y las restricciones son portables; cambian el tipo de columna y el arrendamiento (`FOR UPDATE SKIP LOCKED`).
- **Por qué no PostgreSQL ahora.** Exige Docker o una instalación. El enunciado dice que Docker es opcional y que otra persona debe ejecutar la solución sin ayuda. Se pierde paralelismo de escritura, que este caso no necesita.
- **Reglas.** RN-08, RN-11, RN-12, RN-20, sección 7 puntos 1 y 3.

## ADR-002. Forma de la solución y capas

- **Contexto.** Un solo desplegable, máximo cuatro proyectos de producción, dominio sin dependencias de infraestructura (`architecture.md`, secciones 1 y 6).
- **Opciones.** (a) Cuatro proyectos por capas. (b) Un solo proyecto con carpetas. (c) Microservicios.
- **Decisión.** (a): `ProntoPago.Api`, `ProntoPago.Application`, `ProntoPago.Domain`, `ProntoPago.Infrastructure`, más proyectos de prueba (`Domain.Tests`, `Application.Tests`, `Api.IntegrationTests`, `AcceptanceTests`). El trabajador es un `BackgroundService` registrado en `Api` e implementado en `Infrastructure`. Un indicador `Worker:Enabled` (por defecto `true`) permite apagarlo en pruebas y, en la vista 2, correr la misma imagen como servicio solo-API o solo-trabajador.
- **Sin** repositorios genéricos, bus interno, CQRS completo ni event sourcing. Los puertos son pocos y específicos: `INegotiationStore`, `ICreditStore`, `IIdempotencyStore`, `IOutbox`, `IAuditLog`, `ITreasuryGateway`, `ITokenIssuer`, `IClock`.
- **Consecuencias.** Un `dotnet run` levanta todo. Los casos de uso se prueban con puertos reales sobre una base temporal.
- **Reglas.** `architecture.md` 1 y 6.

## ADR-003. Dinero, redondeo y tasas

- **Contexto.** RN-01 exige USD con 2 decimales, aritmética exacta, redondeo una vez por factura con mitad hacia arriba. Anexo B fija los vectores.
- **Decisión.**
  1. `decimal` en dominio y DTO. Prohibidos `double` y `float`.
  2. Descuento = `Math.Round(valor * tasa * plazo / 360m, 2, MidpointRounding.AwayFromZero)`. Comisión = `Math.Max(2.00m, Math.Round(valor * 0.005m, 2, MidpointRounding.AwayFromZero))`. Neto = valor − descuento − comisión, con los valores ya redondeados. Cada componente se redondea una sola vez.
  3. Los totales del lote suman valores ya redondeados.
  4. Tasa como `decimal` en fracción (`0.1050m`). Tabla de tasas (Anexo A) en configuración (`Business:RateTable`), consultada solo por el dominio.
  5. En la API, montos como **texto decimal con dos decimales** (`"2500.50"`, patrón `^\d+\.\d{2}$`) y tasas como texto con cuatro decimales (`"0.1050"`). Así ningún cliente pierde precisión con `number` de JavaScript y el frontend solo formatea (`CurrencyPipe` acepta texto numérico).
  6. En la base, centavos enteros (ADR-001). La tasa congelada se guarda como `TEXT` y nunca se compara en SQL.
- **Opciones descartadas.** `number` en JSON (pierde exactitud en clientes), `format: decimal` (no estándar en OpenAPI 3.0).
- **Consecuencias.** El backend convierte en el borde. Los vectores del Anexo B y los derivados de `docs/requirements.md` (INV-003: 7,55; INV-010: 107,19) son pruebas unitarias del dominio.
- **Reglas.** RN-01, RN-05, RN-06, RN-07, AC-001..AC-005.

## ADR-004. Reloj, calendario, cambio de día y cotización de las 23:59

- **Contexto.** Sección 3: la hora se fija por configuración (`2026-03-02T10:00:00-05:00`). RN-02, RN-10 y SUP-03 (aprobado): la cotización vence en `min(creación + 15 min, siguiente 00:00 UTC-5)`, sin corte a mediodía. SUP-15: modo congelado y modo que avanza. Atiende la sección 7, punto 7.
- **Decisión.**
  1. **Dos relojes.** `IClock` (sobre `TimeProvider`) es el **reloj de negocio**: decide fecha valor, vigencia, expiración, validez del JWT y la marca de tiempo de la auditoría. Es fijable. `TimeProvider.System` es el **reloj del sistema**: decide esperas del trabajador (`available_at`), arrendamientos, tiempo de espera de la idempotencia y la retención de 24 h de las claves. Razón: con el reloj de negocio congelado, una espera de 1 s nunca terminaría y las claves nunca vencerían.
  2. Configuración: `Clock:Mode` = `System` | `Frozen` | `Running`, por defecto `System` fuera de Development y `Frozen` en Development (con el reloj congelado el JWT nunca vence mientras no se mueva el reloj; el README lo avisa); `Clock:Instant` (por defecto `2026-03-02T10:00:00-05:00`). `Running` parte del instante y avanza con el reloj real. La zona del negocio es `Business:UtcOffset = -05:00` (fija, Colombia no tiene horario de verano). Festivos en `Business:Holidays` (`2026-03-09`, `2026-05-01`).
  3. **Cambio de día**: 00:00 en UTC-5, hora local del negocio, no UTC. La fecha de negocio es `DateOnly` de `instante + (-05:00)`. Un instante `2026-03-03T02:00:00Z` es 2026-03-02 21:00 local (AC-007).
  4. **Vencimiento**: `expiresAt = min(createdAt + Quote:TtlMinutes, inicio del siguiente día local)`. `Quote:TtlMinutes` por defecto 15, configurable para ES-12. Confirmar exige `ahora < expiresAt` (en el instante exacto ya está vencida).
  5. **Cotización de las 23:59**: vence a las 00:00, a un minuto. Es consecuencia de SUP-03. Lo mismo vale un sábado: la cotización de las 23:59 vence a las 00:00 del domingo (más estricto que "día hábil", pero siempre dentro de los 15 minutos).
  6. Al confirmar se revalida además que `valueDate` guardada sea la fecha valor de hoy. Con la regla anterior no puede diferir, pero protege contra un cambio de configuración de festivos.
  7. **Fecha valor** (RN-02): fecha local de hoy si es día hábil; si no, el siguiente día hábil. Plazo = días calendario entre fecha valor y vencimiento (RN-03).
  8. El JWT usa el reloj de negocio: `iat`, `exp` y la validación. Con el reloj fijado en 2026-03-02 el token vence pasados `Auth:TokenMinutes` (60). Para un token vencido (ES-11) se avanza el reloj con el gancho `/dev/clock`.
  9. Ningún código usa `DateTime.Now` ni `DateTime.UtcNow`.
  10. **Dónde vive el estado del gancho de reloj** (R-09): el modo y el instante fijados por `/dev/clock` se guardan en la tabla `dev_settings(key, value)` de la base (solo existe y se lee en Development) y `IClock` los lee en cada uso (con una caché de 500 ms como máximo). Así todas las instancias y el trabajador separado ven el mismo reloj. Fuera de Development la tabla no se consulta y rige la configuración.
- **Nota (ADR-023).** La demo usa `Clock:Mode = Frozen` con `2026-03-02T10:00:00-05:00`: `.env.example` lo trae por defecto. El Anexo A está fechado en marzo de 2026 y con `System` casi ninguna factura es elegible (H-03). `System` sigue disponible.
- **Consecuencias.** Cambiar el reloj por el gancho `/dev/clock` afecta a la vez cotizaciones, JWT y fecha valor, lo que reproduce ES-12 y ES-11 sin esperar. Las pruebas de integración inyectan un `FakeTimeProvider`.
- **Reglas.** RN-02, RN-03, RN-10, ES-11, ES-12, SUP-03, SUP-15.

## ADR-005. Reserva atómica del cupo del pagador y del proveedor

- **Contexto.** RN-11 y RN-12: confirmar es una operación atómica que reserva facturas y cupo; el disponible nunca es negativo, ni con confirmaciones simultáneas ni con varias instancias. SUP-21 agrega un límite opcional por proveedor que debe cumplirse en la misma operación. Atiende la sección 7, puntos 1 y 3, y ES-05.
- **Opciones.**
  1. Leer disponible, comparar en memoria, escribir. **Descartada**: carrera.
  2. `lock` en memoria. **Descartada**: no sirve con varias instancias.
  3. `UPDATE` condicional dentro de una transacción, con `CHECK` en la tabla como última barrera.
  4. Bloqueo de fila con `SELECT ... FOR UPDATE` (PostgreSQL). Equivalente, pero SQLite no lo tiene.
- **Decisión.** Opción 3. Una transacción por confirmación, con este orden:
  1. `UPDATE negotiations SET status='CONFIRMED', version=version+1, confirmed_at=@ahora WHERE id=@id AND supplier_id=@proveedor AND status='QUOTED' AND expires_at > @ahora`. Es la primera escritura. 0 filas: se diagnostica con un `SELECT` y se devuelve `NOT_FOUND` (no existe o es ajena), `QUOTE_EXPIRED` o `TRANSITION_NOT_ALLOWED`.
  2. Por cada factura de la cotización (máximo 50): `UPDATE invoices SET status='RESERVED', negotiation_id=@id WHERE id=@factura AND supplier_id=@proveedor AND status='AVAILABLE' AND amount_cents=@valor_cotizado`. La condición de valor garantiza que el valor sigue siendo el cotizado en la misma escritura. Si alguna no afecta una fila, se calcula el motivo de cada factura (un elemento por motivo), se hace rollback y se devuelve `INVOICES_NOT_ELIGIBLE`.
  3. `UPDATE payers SET reserved_cents = reserved_cents + @total WHERE id='P-001' AND limit_cents - reserved_cents - used_cents >= @total`. 0 filas: `INSUFFICIENT_CREDIT` con `context.scope = PAYER`.
  4. `UPDATE suppliers SET reserved_cents = reserved_cents + @total WHERE id=@proveedor AND (limit_cents IS NULL OR limit_cents - reserved_cents - used_cents >= @total)`. 0 filas: `INSUFFICIENT_CREDIT` con `context.scope = SUPPLIER`.
  5. Hace `UPDATE negotiation_items SET is_active = 1 WHERE negotiation_id=@id` y exige que afecte tantas filas como facturas (si el índice único parcial lo rechaza, es la barrera de RN-08 y se traduce a `INVOICES_NOT_ELIGIBLE`). Inserta las filas de auditoría (cambio de estado y dos movimientos de cupo), la fila de outbox y la respuesta de idempotencia. `COMMIT`.
  6. Cualquier fallo en 2 a 5 hace rollback completo: no quedan reservas parciales.
- **Cuándo vale `is_active`.** Simular inserta los ítems con **`is_active = 0`**, con los valores congelados (ADR-010). Dos cotizaciones `QUOTED` de la misma factura pueden coexistir (SUP-02) porque el índice único parcial solo mira `is_active = 1`. Confirmar lo pone en 1 (paso 5). Cancelar, cerrar y expirar lo ponen en 0. `DISBURSED` lo deja en 1 (la factura queda `NEGOTIATED`). Prueba exigida: dos `QUOTED` sobre una factura y, al confirmar la primera, la segunda falla al confirmar con `INVOICES_NOT_ELIGIBLE` (`IN_ACTIVE_NEGOTIATION`).
- **`@total`** es la suma del **valor** de las facturas de la cotización, no del neto (RN-12). Se lee de la negociación guardada, nunca del cliente.
- **Varias instancias.** La decisión la toma el motor, no el proceso. En PostgreSQL (ADR-019) el `UPDATE` bloquea la fila del pagador hasta el `COMMIT` y el segundo reevalúa la condición con el valor ya confirmado.
- **Barreras extra.** `CHECK` en `payers` y `suppliers` (ver `ARCHITECTURE.md`, 2.2) y el índice único parcial de ADR-001. Si el código falla, el `CHECK` aborta la transacción en vez de dejar un cupo negativo.
- **Conteo de filas obligatorio.** Toda liberación y el paso a `DISBURSED` comprueban las filas afectadas de **cada** `UPDATE` (estado, facturas, ítems, pagador, proveedor). Un 0 donde se esperaba al menos una fila aborta la transacción con una excepción interna (`INTERNAL_ERROR`, rollback completo, sin cambios parciales de cupo o facturas) y queda en logs con el `correlationId`. Prueba exigida: forzar un 0 (por ejemplo `reserved_cents` insuficiente) y comprobar el rollback.
- **Liberación.** Cancelar, cerrar y expirar liberan con `UPDATE payers SET reserved_cents = reserved_cents - @total WHERE reserved_cents >= @total` (y lo mismo en `suppliers`), `invoices` a `AVAILABLE` y `is_active = 0`, todo en la transacción de la transición. `DISBURSED` hace `reserved - total` y `used + total`.
- **Asignar límite (RF-X1).** `UPDATE suppliers SET limit_cents=@nuevo WHERE id=@id AND (@nuevo IS NULL OR @nuevo >= reserved_cents + used_cents)`. 0 filas con proveedor existente: `VALIDATION_ERROR` en el campo `limit`.
- **Pruebas exigidas de concurrencia.** ES-05 y ES-03 con el pico en paralelo contra la API en proceso (`WebApplicationFactory`) y, además, una prueba con **dos procesos reales de la API** sobre la misma base PostgreSQL (ADR-019), con el trabajador apagado en uno (`Worker:Enabled=false`). Vale también entre máquinas porque decide el motor.
- **Consecuencias.** ES-05 se repite en bucle sin riesgo. El pagador es un punto caliente de escritura (anotado en `ARCHITECTURE.md`, sección 9).
- **Reglas.** RN-08, RN-09, RN-11, RN-12, RN-14, ES-05, SUP-19, SUP-21.

## ADR-006. Idempotencia de escrituras

- **Contexto.** RN-18: toda escritura exige `Idempotency-Key`; misma clave y mismo contenido da la misma respuesta sin efectos nuevos, también en paralelo; otro contenido es error; vigencia mínima 24 h. SUP-09 y SUP-11. Atiende la sección 7, punto 2, ES-03 y ES-04.
- **Opciones.** (a) Tabla de claves con unicidad en la base. (b) Caché en memoria. (c) Solo unicidad natural de la negociación. Se descartan (b) y (c): (b) no sobrevive a reinicios ni a instancias; (c) no cubre cancelar, cerrar ni respuestas idénticas.
- **Decisión.** (a). Tabla `idempotency_keys(caller_id, key, request_hash, status, response_status, response_body, correlation_id, locked_until, created_at, expires_at)` con `UNIQUE (caller_id, key)`.
  1. **Alcance de la clave**: `caller_id` es el `sub` del JWT. Dos llamadores con la misma clave no chocan.
  2. **Qué lleva clave**: simular, confirmar, cancelar, reintentar, cerrar y asignar límite. Sin clave o en blanco: `IDEMPOTENCY_KEY_REQUIRED`, sin efectos. Una clave con formato inválido (fuera de `^[A-Za-z0-9._:-]{8,128}$`): `VALIDATION_ERROR`. **No llevan clave**: `POST /auth/login` (SUP-11) y los `GET`. **Los ganchos `/dev` que escriben** (`PUT /dev/clock`, `PUT /dev/treasury`, `POST /dev/negotiations/{id}/republish-disbursement`, `POST /dev/reset`) **sí exigen `Idempotency-Key`**, igual que toda escritura (RN-18). Con `POST /dev/reset` la tabla de claves se recrea con la base, así que su clave solo se valida por presencia.
  3. **Contenido**: `request_hash` = SHA-256 de `METHOD + ruta con ids + cuerpo canónico`. Cuerpo canónico: JSON con claves ordenadas, sin espacios, y `invoiceIds` ordenado (el orden no tiene significado). Confirmar, cancelar, reintentar y cerrar no llevan cuerpo, así que el hash depende de la ruta: la misma clave con otra negociación da `IDEMPOTENCY_KEY_REUSED` (ES-04).
  4. **Orden de decisiones**: autenticación, autorización por rol, **presencia de la clave** (sin clave, `IDEMPOTENCY_KEY_REQUIRED` aunque el cuerpo sea inválido), validación del cuerpo (`VALIDATION_ERROR`), registro de la clave y caso de uso. Un 401 o 403 no consume la clave. Una validación fallida no deja fila.
  5. **Registro atómico antes del efecto**: `INSERT ... status='IN_PROGRESS', locked_until = ahora_sistema + 60 s` en su propia transacción corta. La unicidad decide quién gana, sin leer antes.
  6. **Ganador**: ejecuta el caso de uso y, **en la misma transacción de los efectos**, pasa la fila a `COMPLETED` con el estado HTTP y el cuerpo. No existe "efecto sin respuesta guardada".
  7. **Perdedor** (violación de unicidad): lee la fila. Hash distinto: `IDEMPOTENCY_KEY_REUSED` (422). `COMPLETED`: devuelve la respuesta guardada con la cabecera `Idempotent-Replayed: true`. `IN_PROGRESS`: espera hasta 5 s (sondeo cada 100 ms) a `COMPLETED` y la devuelve; si no llega, `REQUEST_IN_PROGRESS` (409) con `Retry-After: 1`. Si durante la espera la fila **desaparece** (el ganador falló con 400 o 5xx y la liberó), el perdedor repite el `INSERT` y se convierte en el ganador.
  8. **Clave huérfana** (el proceso murió entre el paso 5 y el 6): pasado `locked_until`, otra solicitud idéntica toma la fila con `UPDATE ... WHERE status='IN_PROGRESS' AND locked_until < @ahora_sistema` y ejecuta el caso de uso. Los efectos tampoco se duplicaron porque la transacción del paso 6 nunca se confirmó.
  9. **Errores guardados**: un error de negocio (409, 422) se guarda como respuesta y se repite igual con la misma clave y contenido. Un error de validación (400) o inesperado (5xx) libera la clave (se borra la fila) para permitir corregir y reintentar.
  10. **Retención**: `expires_at = creación + 24 h` según el reloj del sistema, configurable (`Idempotency:RetentionHours`, mínimo 24). El barrido borra las vencidas.
  11. **Replays**: el cuerpo guardado conserva el `correlationId` original; la cabecera `X-Correlation-Id` de la respuesta repetida es la de la solicitud actual.
- **Consecuencias.** Las 20 solicitudes paralelas de ES-03 dan 1 negociación, 1 reserva, 1 fila de auditoría de reserva y 19 respuestas idénticas o `REQUEST_IN_PROGRESS`. Confirmar otra vez una cotización ya confirmada con una clave distinta no es un reintento: da `TRANSITION_NOT_ALLOWED` (SUP-09).
- **Reglas.** RN-18, ES-03, ES-04, SUP-09, SUP-11.

## ADR-007. Outbox y trabajador asíncrono

- **Contexto.** RF-10 y 4.4: procesamiento asíncrono local, entrega al menos una vez, mensajes repetidos posibles, confirmar responde sin esperar el desembolso (RF-03).
- **Opciones.** (a) Tabla outbox en la misma base consumida por un `BackgroundService`. (b) Broker local (RabbitMQ, Kafka). (c) `Channel<T>` en memoria. Se descarta (c): se pierde en un reinicio. Se descarta (b): agrega un servicio sin dar nada que (a) no dé.
- **Decisión.** (a).
  1. Tabla `outbox(id, message_id UNIQUE, type, negotiation_id, cycle, attempt, status, available_at, lease_owner, lease_until, correlation_id, created_at)`. `status`: `PENDING` | `DONE`.
  2. Se inserta en la **misma transacción** que pasa a `CONFIRMED` (ADR-005) y en la que pasa `DISBURSEMENT_FAILED` a `DISBURSING` (reintento, `cycle + 1`).
  3. El trabajador sondea cada `Worker:PollMilliseconds` (por defecto 1000) y toma un mensaje con `UPDATE outbox SET lease_owner=@w, lease_until=@ahora_sistema+30s WHERE id=@id AND status='PENDING' AND available_at <= @ahora_sistema AND (lease_until IS NULL OR lease_until < @ahora_sistema)`. Una fila afectada significa que lo ganó.
  4. Cada intento y cada espera quedan en la fila (`attempt`, `available_at`). Nada vive en memoria.
  5. `Worker:InitialDelaySeconds` (por defecto 0) retrasa el primer proceso de un mensaje, para poder observar `CONFIRMED` y probar cancelación (SUP-07).
  6. El barrido de `QUOTED` a `EXPIRED` y la limpieza de claves vencidas corren en el mismo `BackgroundService`, cada 30 s.
  7. El trabajador nunca mantiene una transacción abierta durante una llamada a tesorería.
  8. El arrendamiento (30 s) no se renueva. Para que una llamada lenta no lo venza, cada llamada a tesorería tiene un tiempo de espera `Treasury:CallTimeoutSeconds` (por defecto 10, menor que el arrendamiento); al agotarse cuenta como resultado desconocido. // shortcut: sin renovación del arrendamiento, renovarlo si el tiempo de la tesorería real pasa de 30 s.
- **Mensajes repetidos** (ES-09): `message_id` es único para cada publicación. El gancho `POST /dev/negotiations/{id}/republish-disbursement` inserta un segundo mensaje igual para la misma negociación y ciclo. El consumidor verifica estado y referencia (ADR-008), así que el duplicado no paga ni cambia estado. El gancho publica otro `message_id`; la entrega repetida del **mismo** `message_id` (liberar el arrendamiento y reprocesar) se prueba con una prueba de integración, no con el gancho.
- **Consecuencias.** Latencia de hasta un segundo entre confirmar y empezar a pagar. Un solo hilo de sondeo por instancia, suficiente para el caso. En producción el relé publica a SQS (ADR-015).
- **Reglas.** RN-15, RN-16, RF-03, RF-10, ES-09, `architecture.md` sección 4.

## ADR-008. Pago como máximo una vez y resultado desconocido

- **Contexto.** RN-15, RN-16, RN-17. La tesorería puede pagar y no responder. Atiende la sección 7, punto 4, ES-06, ES-07, ES-08, SUP-13 y SUP-20.
- **Decisión.**
  1. **Referencia determinista**: `PAY-<negotiationId>`, con el GUID en formato `N` (32 hexadecimales). Es la misma en cada intento, ciclo y reinicio. Se guarda en `negotiations.payment_reference` al confirmar.
  2. **La tesorería deduplica por referencia**: `treasury_payments.reference` es `UNIQUE`. Pagar dos veces con la misma referencia devuelve el pago existente sin insertar otro. Es el registro "de pagos realmente ejecutados" que prueba que no hubo pagos dobles.
  3. **Consultar antes de pagar**: en **cada** intento, el trabajador llama `GetPaymentAsync(reference)`. Si figura pagado, no paga: pasa a `DISBURSED`. Solo con `NO_EXISTE` llama `PayAsync(reference, amount)`. Se audita la consulta cuando sigue a una ambigüedad o a un reinicio, o cuando encuentra el pago.
  4. **Resultado desconocido**: timeout o error sin respuesta en `PayAsync` es `AMBIGUITY_DETECTED`. Siguiente paso: consultar por referencia. Pagado: `AMBIGUITY_RESOLVED` y `DISBURSED`. No existe: el intento cuenta como fallido y sigue el ciclo. La consulta también sin respuesta: el intento cuenta y el siguiente consulta primero. **Nunca se paga a ciegas.**
  5. **Intentos**: hasta 3 por ciclo (`Treasury:MaxAttemptsPerCycle`), esperas `1 s, 2 s, 4 s` (`Treasury:BackoffSeconds`). Un rechazo definitivo no reintenta y pasa de inmediato a `DISBURSEMENT_FAILED`.
  6. **Agotado el ciclo**: `DISBURSEMENT_FAILED`. Si el último resultado siguió desconocido, `negotiations.payment_unconfirmed = 1` y la línea de tiempo lo dice (SUP-13).
  7. **Reintento del operador**: `DISBURSEMENT_FAILED` a `DISBURSING`, `cycle + 1`, mismo `payment_reference` y `payment_unconfirmed = 0`, nuevo mensaje en outbox en la misma transacción.
  8. **Cierre del operador** (SUP-13): `POST /negotiations/{id}/close` consulta la referencia antes. `NO_EXISTE`: cierra y libera. Pagado o sin respuesta: `TRANSITION_NOT_ALLOWED` con `context.reason` = `PAYMENT_APPLIED` o `PAYMENT_UNCONFIRMED`; el operador debe reintentar, y esa consulta lleva a `DISBURSED`. La consulta se hace fuera de la transacción de cierre; no hay carrera porque solo el trabajador paga y no procesa negociaciones en `DISBURSEMENT_FAILED`.
  9. **Transiciones condicionales**: `CONFIRMED` a `DISBURSING` y `DISBURSING` a `DISBURSED` o `DISBURSEMENT_FAILED` son `UPDATE ... WHERE status = @esperado`. Una cancelación concurrente y el trabajador compiten por la misma condición: gana uno.
  10. **Paso a `DISBURSED`**: en una transacción, estado, `reserved - total`, `used + total` (pagador y proveedor), facturas a `NEGOTIATED`, auditoría y mensaje a `DONE`.
- **Consecuencias.** Un pago por negociación aunque haya reintentos, duplicados o respuestas perdidas. Cuesta una consulta extra por intento, barata en una tesorería simulada y razonable en una real.
- **Reglas.** RN-15, RN-16, RN-17, RN-14, ES-06..ES-09, SUP-13, SUP-20.

## ADR-009. Reinicio a mitad de un desembolso

- **Contexto.** Sección 7, punto 5. El proceso puede morir tras pagar y antes de registrar, o con el arrendamiento tomado.
- **Decisión.**
  1. Estado, intentos y mensajes pendientes viven en SQLite (ADR-007). No hay estado de desembolso en memoria.
  2. Si el proceso muere con un mensaje tomado, `lease_until` vence (30 s) y el sondeo lo vuelve a tomar.
  3. Si la negociación quedó en `DISBURSING`, el trabajador la retoma sin repetir la transición y **consulta primero la referencia** (ADR-008, paso 3). Si el pago se hizo, pasa a `DISBURSED`; si no, continúa en el intento que tocaba.
  4. Al arrancar, antes del sondeo normal, el trabajador procesa primero los mensajes cuya negociación esté en `DISBURSING` (resolver lo ambiguo antes que lo nuevo).
  5. La línea de tiempo registra "retomado tras reinicio" cuando el mensaje se toma con el arrendamiento vencido.
- **Consecuencias.** Un reinicio puede retrasar el pago hasta 30 s, nunca duplicarlo. Es lo que verifica una prueba de integración que mata el trabajador tras `PayAsync` y antes del registro.
- **Reglas.** RN-15, RN-17, RF-10.

## ADR-010. Tasa y valores congelados en la cotización

- **Contexto.** Sección 7, punto 6: qué pasa si cambia la tasa entre cotizar y confirmar. RN-11: confirmar usa los valores de la cotización. SUP-17.
- **Decisión.** Al simular se guardan en `negotiation_items` el plazo, la tasa, el descuento, la comisión y el neto de cada factura, y en `negotiations` la fecha valor y los totales. Confirmar **no recalcula**: usa esos valores. Los montos que se pagan (`netTotal`) y el cupo reservado (suma del valor) salen de lo guardado. Un cambio de la tabla de tasas afecta solo cotizaciones nuevas. La vigencia de 15 minutos y el límite del día acotan cuánto puede diferir lo cotizado de la realidad.
- **Confirmar sí revalida** lo que no es cálculo: dueño, estado `AVAILABLE`, valor sin cambios, vigencia, misma fecha valor y cupos (ADR-005).
- **Consecuencias.** Cotización y pago coinciden siempre. No se puede cobrar con una tasa que el proveedor no vio.
- **Reglas.** RN-04, RN-11, SUP-17.

## ADR-011. Expiración de `QUOTED` a `EXPIRED`

- **Contexto.** SUP-05 (aprobado): simular crea la negociación en `QUOTED` sin reservar, y el sistema la pasa a `EXPIRED`. RN-13 lo define como transición del sistema. ES-12: confirmar una vencida es error de vigencia y sin efectos.
- **Opciones.** (a) Solo barrido periódico. (b) Solo al acceder. (c) Ambos.
- **Decisión.** (c).
  1. **Barrido**: cada 30 s el trabajador ejecuta `UPDATE negotiations SET status='EXPIRED', version=version+1 WHERE status='QUOTED' AND expires_at <= @ahora_negocio RETURNING id` y, en la misma transacción, inserta una fila de auditoría **solo por cada id devuelto** (actor `SYSTEM`; con varias instancias, una fila ya cambiada por otra no se audita dos veces) y no toca cupo ni facturas porque no había reserva.
  2. **Primer acceso**: `GET`, listados y `confirm` aplican la misma transición condicional a las `QUOTED` vencidas que toquen, antes de responder. Así la respuesta no depende del barrido y siempre muestra `EXPIRED`.
  3. `confirm` sobre una vencida, **esté ya en `EXPIRED` por el barrido o aún en `QUOTED`**: siempre `QUOTE_EXPIRED` (409), nunca `TRANSITION_NOT_ALLOWED`. Si aún estaba `QUOTED`, antes hace la transición a `EXPIRED`. Prueba exigida: ES-12 con el barrido ya ejecutado y sin ejecutar. Es el único caso en que una solicitud con error escribe, y lo escrito (`EXPIRED`) no afecta cupo ni facturas ("sin efectos" de ES-12).
  4. El barrido usa el **reloj de negocio** para decidir qué venció y el **reloj del sistema** para su periodo. Con el reloj de negocio congelado nada vence hasta que se mueva.
- **Consecuencias.** El resultado observable es el mismo con o sin barrido. Una `QUOTED` nunca bloquea facturas (SUP-02).
- **Reglas.** RN-10, RN-13, RN-14, RN-20, ES-12, SUP-05.

## ADR-012. Autenticación, autorización y privacidad entre proveedores

- **Contexto.** RN-19, SUP-04, SUP-10, SUP-11, SUP-12. ES-10 y ES-11.
- **Decisión.**
  1. **Login de desarrollo**: `POST /auth/login` con correo y contraseña. Busca en `users` (semilla del Anexo A). La contraseña de la semilla viene de `PRONTOPAGO_SEED_PASSWORD`; en la base solo queda su hash PBKDF2. Credencial inválida: `UNAUTHENTICATED`, mismo mensaje para correo o contraseña incorrectos. Sin variable de entorno, la semilla falla con un mensaje claro.
  2. **JWT HS256**. Clave de firma de `PRONTOPAGO_JWT_SIGNING_KEY` (mínimo 32 bytes, la aplicación no arranca si falta o es corta). Claims: `sub` (id de usuario), `role` (`SUPPLIER` | `OPERATOR`), `supplier_id` (solo `SUPPLIER`), `jti`, `iat`, `exp`. Emisor y audiencia fijos y validados. `ClockSkew` en cero. Vigencia 60 min (`Auth:TokenMinutes`).
  3. **Autorización**: `[Authorize(Roles=...)]` por ruta según la matriz de `docs/requirements.md` 2.1. La identidad del proveedor sale **solo** del claim. Ningún contrato recibe rol ni proveedor.
  4. **Aislamiento y existencia**: las consultas de proveedor llevan `WHERE supplier_id = @claim`. Si no hay fila, responde `NOT_FOUND` con el mismo código, mensaje, forma y estado HTTP que un id inexistente. En un lote, una factura ajena recibe el motivo `NOT_FOUND` igual al de una inexistente (SUP-04). Un proveedor en ruta de operador recibe `FORBIDDEN` antes de mirar el recurso, sin importar si el id existe.
  5. **Token vencido o alterado**: `UNAUTHENTICATED` con un cuerpo único, sin distinguir la causa (cabecera `WWW-Authenticate: Bearer` sin `error_description`).
  6. **Cupo según rol** (SUP-10, opción b): el proveedor ve límite y disponible del pagador y sus propios límite, reservado y utilizado; el operador ve todo.
  7. **Excepción administrativa RF-X1.** Asignar el límite de un proveedor es la única entrada de monto de toda la API. RN-19 prohíbe montos, tasas y estados del cliente para proteger el flujo del proveedor contra valores manipulados; `limit` no entra en ese flujo: es un parámetro administrativo de **solo `OPERATOR`**, aprobado en SUP-21. Barreras: (a) ruta con rol `OPERATOR`: un `SUPPLIER` recibe `FORBIDDEN` con cualquier cuerpo, antes de leerlo; (b) `additionalProperties: false` y el único campo es `limit`; (c) validación `limit >= reservado + utilizado` y formato de monto, en el servidor, con `UPDATE` condicional (ADR-005); (d) exige `Idempotency-Key`; (e) auditoría inmutable (`CREDIT_LIMIT_ASSIGNED`, actor y valor anterior y nuevo); (f) no toca cálculo, estados ni negociaciones en curso. Esta es una excepción a la lectura literal de RN-19; este ADR no modifica `docs/assumptions.md` (es del analista). **El usuario la confirma en la puerta G2.** Prueba exigida: `SUPPLIER` recibe 403 en esa ruta con cualquier cuerpo.
  8. **Rutas públicas** (SUP-11): `GET /health`, `POST /auth/login`, `GET /openapi/v1.json` y `GET /docs`.
  9. **Tiempos del ingreso** (R-22): si el correo no existe, se verifica la contraseña contra un hash ficticio fijo para igualar los tiempos de respuesta. No hay limitación de intentos en esta entrega (mejora de producción: WAF y bloqueo progresivo).
  10. **CORS** (R-10): política por configuración `Cors:AllowedOrigins` (lista de orígenes exactos, por defecto el del `ng serve` local, `http://localhost:4200`), sin comodines. Métodos `GET`, `POST`, `PUT`, `OPTIONS`. Cabeceras permitidas: `Authorization`, `Content-Type`, `Idempotency-Key`, `X-Correlation-Id`. Cabeceras expuestas al navegador: `X-Correlation-Id`, `Idempotent-Replayed`, `Retry-After`. Sin `AllowCredentials` (el token va en `Authorization`, no en cookies). Prueba: una solicitud con un origen no listado no recibe cabeceras CORS.
- **Consecuencias.** Un cambio a Cognito (vista 2) solo sustituye el emisor y la fuente de claves.
- **Reglas.** RN-19, ES-02, ES-10, ES-11, SUP-04, SUP-10..SUP-12.

## ADR-013. Auditoría inmutable y línea de tiempo

- **Contexto.** RN-20, SUP-08, ES-07.
- **Decisión.**
  1. Tabla `audit_log(id AUTOINCREMENT, negotiation_id, supplier_id, kind, from_status, to_status, actor, occurred_at, credit_scope, credit_movement, amount_cents, attempt, outcome, note, correlation_id)`. `kind`: `STATE_CHANGE`, `CREDIT_MOVEMENT`, `PAYMENT_ATTEMPT`, `TREASURY_QUERY`, `AMBIGUITY_DETECTED`, `AMBIGUITY_RESOLVED`, `RESUMED_AFTER_RESTART`, `CREDIT_LIMIT_ASSIGNED`.
  2. **Solo inserción**: `IAuditLog` solo expone `AppendAsync`. La base lo refuerza con triggers `BEFORE UPDATE` y `BEFORE DELETE` que hacen `RAISE(ABORT, 'audit_log es inmutable')`. En producción, permisos de base sin `UPDATE`/`DELETE` para el rol de la aplicación.
  3. `actor`: `SUPPLIER:<id>`, `OPERATOR:<id>` o `SYSTEM`. `occurred_at` usa el reloj de negocio; el orden de la línea de tiempo es por `id`.
  4. Toda fila de auditoría se inserta en la **misma transacción** que el cambio que describe.
  5. **Línea de tiempo** (RF-04): las filas de la negociación en orden de `id`. Todas las clases de evento con `negotiation_id` son visibles para el proveedor dueño y para el operador (los dos roles ven los mismos eventos); `CREDIT_LIMIT_ASSIGNED` no pertenece a una negociación y no sale en ninguna línea de tiempo. `sequence` se numera de 1 en adelante **sobre los eventos visibles de esa negociación**, sin huecos. Un mensaje duplicado ignorado (ES-09) va solo a logs.
  6. `correlation_id` es el de la solicitud, o el del mensaje de outbox en el trabajador.
- **Consecuencias.** La ambigüedad de ES-07 y su resolución aparecen como dos eventos con el resultado real.
- **Reglas.** RN-20, SUP-08, ES-07.

## ADR-014. Convenciones del contrato API y ganchos de desarrollo

- **Contexto.** `architecture.md` sección 5, RF-01..RF-11, RF-X1.
- **Decisión.**
  1. **Versión**: prefijo `/api/v1`. Fuera del prefijo: `/health`, `/openapi/v1.json`, `/docs`.
  2. **Montos y tasas** como texto decimal (ADR-003). **Fechas de negocio** `YYYY-MM-DD`; **instantes** ISO 8601 con desfase (`2026-03-02T10:00:00-05:00`).
  3. **Cuerpos estrictos** (R-08): se activa `JsonUnmappedMemberHandling.Disallow` (o un validador equivalente) en todos los DTO de entrada. Un cuerpo con `amount`, `rate`, `status`, `role`, `supplierId` u otra propiedad desconocida da `VALIDATION_ERROR` por el manejador estable, no 201. Prueba exigida con esos cinco campos.
  3b. **Errores**: `{ code, message, correlationId, fields?, invoices?, context? }` y los 11 tipos de `docs/api/errors.md`. Más `INTERNAL_ERROR` (500) para lo inesperado, sin traza ni detalle interno. Un único manejador global traduce las excepciones de dominio. Una factura con varios motivos genera **un elemento de `invoices` por motivo** (el mismo `invoiceId` repetido), en este orden de precedencia: `NOT_FOUND`, `INVOICE_NOT_AVAILABLE`, `IN_ACTIVE_NEGOTIATION`, `INVOICE_PAST_DUE`, `TERM_TOO_SHORT`, `TERM_TOO_LONG`, `AMOUNT_BELOW_MINIMUM`, `DUPLICATE_IN_BATCH` (R-04).
  4. **Cabeceras**: `Authorization`, `Idempotency-Key` (escrituras de negocio), `X-Correlation-Id` (opcional en la solicitud; siempre en la respuesta), `Idempotent-Replayed` (solo en repeticiones), `Retry-After` en `REQUEST_IN_PROGRESS`.
  5. **Paginación**: `page` (base 1, por defecto 1) y `pageSize` (1..100, por defecto 20). Orden fijo por creación descendente, desempate por id. Respuesta `{ items, page, pageSize, totalItems, totalPages }` (reemplazada por el sobre `PagedResponse` de ADR-020). Valores fuera de rango: `VALIDATION_ERROR` (SUP-06).
  6. **Rutas**:
     - `GET /health`, `POST /auth/login`
     - `GET /invoices` (RF-01)
     - `POST /negotiations/simulate` (RF-02), `POST /negotiations/{id}/confirm` (RF-03), `GET /negotiations/{id}` (RF-04), `GET /negotiations` (RF-05 y RF-08, el alcance lo fija el rol), `POST /negotiations/{id}/cancel` (RF-06), `POST /negotiations/{id}/retry` y `POST /negotiations/{id}/close` (RF-09)
     - `GET /credit` (RF-07), `PUT /suppliers/{supplierId}/credit-limit` (RF-X1)
  7. **Una sola ruta de lista** para proveedor y operador: el servidor filtra por el claim. Evita dos rutas para la misma capacidad.
  8. **La lista de facturas no se pagina** (la semilla tiene 13). Anotado como atajo.
  9. **Documentación** (RF-11): `GET /openapi/v1.json` generado por Swashbuckle y `GET /docs`. Debe coincidir con `docs/api/openapi.yaml`; QA lo compara. Las rutas `/dev` aparecen solo en Development.
  10. **Ganchos solo de Development** (R-05, R-06). Dos condiciones a la vez para que existan: `ASPNETCORE_ENVIRONMENT=Development` **y** `Dev:EnableHooks=true` (por defecto `false`; solo la plantilla de configuración local de desarrollo lo activa). Si `Dev:EnableHooks=true` con otro entorno, la aplicación **no arranca**. Prueba de integración en `Production` y en `Development` con la bandera apagada: 404 en `/api/v1/dev/*` y ausencia en `/openapi/v1.json`. Exigen `OPERATOR`. **Las escrituras exigen `Idempotency-Key`** (ADR-006). El estado que cambian (reloj, modo de tesorería) vive en `dev_settings` (ADR-004 punto 10):
      - `PUT /dev/clock`: fija el reloj de negocio (`System`, `Frozen`, `Running`) y el instante.
      - `PUT /dev/treasury`: cambia el modo de tesorería y el número de fallas del modo `TRANSIENT_ERROR`.
      - `POST /dev/negotiations/{id}/republish-disbursement`: publica de nuevo el mensaje de desembolso (ES-09).
      - `GET /dev/treasury/payments`: registro de pagos realmente ejecutados (para comprobar un solo pago).
      - `POST /dev/reset`: **recrea el archivo de base de datos** (pausa el trabajador, cierra conexiones, borra el archivo, aplica las migraciones desde cero y carga la semilla del Anexo A con el reloj de referencia) para repetir escenarios sin reiniciar (R-01). No desactiva ni modifica los triggers de `audit_log` en una base viva: la inmutabilidad (RN-20) no se toca. Es una comodidad de QA que no cambia reglas.
  11. **Reproducción de ES-03 y ES-05**: se hace con un script que dispara solicitudes **en paralelo** (PowerShell `ForEach-Object -Parallel` o `curl` con `xargs -P`), no con un `.http` secuencial. Detalle y ejemplos en `docs/api/README.md`.
- **Consecuencias.** Una colección `.http` sirve para ES secuenciales; las concurrentes necesitan el script. Ningún contrato acepta montos, tasas, estados, rol ni proveedor, con la salvedad de RF-X1 (ADR-012, punto 7).
- **Reglas.** RN-18, RN-19, RF-01..RF-11, RF-X1, RF-11, ES-03, ES-05.

## ADR-015. Servicios de AWS (solo diseño)

- **Contexto.** Sección 7, punto 8 y 4.5. Nada de AWS en el código; la aplicación corre sin credenciales.
- **Decisión.** Detalle y diagrama en `ARCHITECTURE.md`, sección 8. Elegidos: CloudFront con WAF y S3 (Angular), ALB, ECS Fargate (misma imagen en dos servicios, `api` y `worker`), Aurora PostgreSQL Multi-AZ, SQS con DLQ (el outbox sigue siendo la fuente de verdad y un relé publica), Cognito, Secrets Manager con KMS, EventBridge Scheduler, CloudWatch con X-Ray y VPC endpoints.
- **Descartados.** Lambda, DynamoDB, Step Functions, EKS, MSK/Kinesis, API Gateway, ElastiCache, SNS. Razones en `ARCHITECTURE.md` 8.2.
- **Consecuencias.** Cambiar a PostgreSQL y a SQS es de infraestructura. El dominio y los puertos no cambian.
- **Reglas.** Sección 4.5 y 7.8 del enunciado.

## ADR-016. `global.json` fijado a SDK 8.0.x

- **Contexto.** Una máquina con varios SDK (por ejemplo 8.0 y 9.0) compila con el más nuevo si no se fija, y el proyecto apunta a `net8.0`. Se pide un SDK 8.0.x reproducible.
- **Decisión.** Un `global.json` en la raíz del repositorio:
  ```json
  { "sdk": { "version": "8.0.100", "rollForward": "latestFeature", "allowPrerelease": false } }
  ```
  `latestFeature` usa el SDK 8.0.x más alto instalado (cualquier banda de funciones 8.0.1xx a 8.0.4xx) y nunca salta al 9. Si no hay ningún 8.0.x, el comando falla con un mensaje claro y el README indica instalarlo.
- **Quién lo crea.** La raíz del repositorio no es ruta de ningún agente. Este ítem **no lo escribe**. Se pide a Conductor asignarlo al primer ítem de backend (BE-0, esqueleto) y que el README (DOC-1) indique la versión. El ADR es la especificación.
- **Consecuencias.** Compilaciones iguales en cualquier máquina con .NET 8. Las pruebas usan `net8.0`.
- **Reglas.** `coding-standards.md` (C# / .NET 8).

## ADR-017. Tesorería simulada

- **Contexto.** 4.3: ejecutar un pago con referencia, consultar por referencia, cuatro modos por configuración y registro de pagos reales.
- **Decisión.**
  1. Puerto `ITreasuryGateway { Task<PaymentResult> PayAsync(reference, supplierId, amount, ct); Task<PaymentStatus> GetPaymentAsync(reference, ct); }`. `PaymentStatus`: `PAID` o `NOT_FOUND`. `PayAsync` puede devolver `Paid`, lanzar `TreasuryTransientException` (error temporal), `TreasuryTimeoutException` (sin respuesta) o devolver `Rejected` (definitivo).
  2. Adaptador `SimulatedTreasuryGateway` con registro propio `treasury_payments(reference UNIQUE, negotiation_id, supplier_id, amount_cents, executed_at)`. Es su propia tabla y no la consulta el negocio salvo por el puerto.
  3. Modos (`Treasury:Mode`, cambiable con `/dev/treasury`; el modo y las fallas se guardan en `dev_settings`, ver ADR-004 punto 10, para que todas las instancias lo vean): `OK` paga. `TRANSIENT_ERROR` falla `Treasury:TransientFailures` veces por referencia (contador en `treasury_attempts`, por defecto 2) y luego paga. `TIMEOUT_AFTER_SUCCESS` inserta el pago y luego lanza `TreasuryTimeoutException`; las consultas posteriores devuelven `PAID`. `PERMANENT_REJECTION` devuelve `Rejected` y no registra pago.
  4. Idempotente por referencia: un `PayAsync` repetido con una referencia ya pagada devuelve el pago existente. Una referencia con distinto monto es un error de la prueba, no de negocio.
  5. `GetPaymentAsync` nunca falla en los cuatro modos. La rama "la consulta tampoco responde" (`payment_unconfirmed`, rechazo de cierre por `PAYMENT_UNCONFIRMED`) no tiene modo en el gancho: se prueba con pruebas de integración con un `ITreasuryGateway` de prueba cuya consulta lanza `TreasuryTimeoutException`. Pruebas exigidas: (a) ciclo agotado con consulta sin respuesta deja `payment_unconfirmed = 1`; (b) cerrar en ese estado da `TRANSITION_NOT_ALLOWED` con `reason = PAYMENT_UNCONFIRMED`; (c) reintentar y consulta que ya figura pagada lleva a `DISBURSED`. QA las lista en el plan de pruebas.
- **Consecuencias.** Un pago por referencia, comprobable con una consulta a `treasury_payments` o con el gancho `/dev/treasury/payments`.
- **Reglas.** RN-15, RN-17, ES-06..ES-09.

## ADR-018. Actualización de estado en el frontend

- **Contexto.** RF-F5: el estado se actualiza sin recargar. SUP-16.
- **Opciones.** (a) Sondeo. (b) WebSocket o SSE. Se elige (a): no agrega componentes ni conexiones persistentes y el tiempo máximo de espera de 5 s es aceptable para un desembolso.
- **Decisión.** El frontend consulta `GET /negotiations/{id}` cada 2 a 5 s mientras el estado no sea final (`DISBURSED`, `CANCELLED`, `CLOSED`, `EXPIRED`) y se detiene al llegar a uno. Anuncia cambios en una región `aria-live="polite"`.
- **Consecuencias.** Carga baja y sin infraestructura nueva.
- **Reglas.** RF-F5, SUP-16.

---

## ADR-019. PostgreSQL 16 en contenedor (reemplaza a ADR-001)

- **Estado.** Aprobado por el usuario (pedido de infraestructura Docker del 2026-12-21). **Reemplaza a ADR-001.** ADR-005, 006, 007 y 013 siguen vigentes; solo cambian el motor, los tipos de columna y los detalles de bloqueo que se indican aquí.
- **Contexto.** El usuario pidió la base de datos y el backend en Docker. Con SQLite en archivo no habría una base dockerizada. Además la revisión BE-3 (`docs/reviews/be-3-review.md`, M-02) mostró que la concurrencia entre varias instancias solo se probó dentro de un proceso, y SQLite solo la garantiza en una máquina. Atiende `architecture.md` sección 2 (cupo, unicidad, arrendamiento, auditoría, idempotencia) y la sección 7, puntos 1 y 3.
- **Opciones.**
  1. Mantener SQLite y solo empaquetar la API. No cumple "base dockerizada" ni M-02.
  2. PostgreSQL 16 en contenedor (`postgres:16-alpine`). El SQL condicional casi no cambia y dos instancias comparten la base.
  3. SQL Server en contenedor. Imagen pesada y con licencia. Descartada.
- **Decisión.** Opción 2. EF Core con `Npgsql.EntityFrameworkCore.PostgreSQL` (8.x) y migraciones con `dotnet ef migrations add`. Las migraciones se regeneran para Npgsql; las de SQLite se descartan porque aún no hay datos que conservar. La cadena de conexión va en `ConnectionStrings__Default`, tomada de `.env`.
- **Cómo cumple cada invariante en PostgreSQL.**

  | Invariante | Mecanismo en PostgreSQL |
  |---|---|
  | Cupo nunca negativo (RN-12, ADR-005) | `UPDATE payers SET reserved_cents = reserved_cents + @total WHERE id = 'P-001' AND limit_cents - reserved_cents - used_cents >= @total`, con `ExecuteUpdateAsync` y conteo de filas afectadas. 0 filas es `INSUFFICIENT_CREDIT`. El `UPDATE` bloquea la fila hasta el `COMMIT`; el segundo escritor, en `READ COMMITTED`, vuelve a evaluar la condición con el valor confirmado. `CHECK (limit_cents - reserved_cents - used_cents >= 0)` queda como última barrera. Todo en la misma transacción que reserva facturas, crea la negociación y escribe auditoría. |
  | Factura en una sola negociación activa (RN-08) | Índice único parcial: `CREATE UNIQUE INDEX ux_negotiation_items_active ON negotiation_items (invoice_id) WHERE is_active`. `is_active` pasa a `boolean`. Un duplicado da el error `23505` (`unique_violation`) y se traduce a `INVOICES_NOT_ELIGIBLE`. |
  | Todo o nada (RN-09, RN-11) | Una transacción por confirmación; cualquier fallo hace `ROLLBACK`. |
  | Arrendamiento del outbox (RN-15, ADR-007) | Se conserva el `UPDATE` condicional de ADR-007 (`WHERE status='PENDING' AND available_at <= @ahora AND (lease_until IS NULL OR lease_until < @ahora)` con conteo de filas). Es válido con varias instancias porque el motor bloquea por fila. Alternativa permitida: `SELECT ... FOR UPDATE SKIP LOCKED LIMIT 1` en la misma transacción que fija `lease_owner` y `lease_until`. Se elige el `UPDATE` condicional por ser el menor cambio sobre BE-3. |
  | Auditoría solo de inserción (RN-20, ADR-013) | Triggers `BEFORE UPDATE OR DELETE` y `BEFORE TRUNCATE` sobre `audit_log` que ejecutan `RAISE EXCEPTION`, creados en la migración con SQL crudo (permitido por `coding-standards.md`). `REVOKE UPDATE, DELETE` no basta mientras la API sea dueña de las tablas. // shortcut: un solo rol de base de datos; separar rol de migración y rol de ejecución con `REVOKE` al endurecer producción. |
  | Idempotencia (RN-18, ADR-006) | `UNIQUE (caller_id, key)` en `idempotency_keys`. El `INSERT` perdedor da `23505` y se trata como "ya existe". `locked_until` y el `UPDATE` de clave huérfana no cambian. |
  | Pago como máximo una vez (RN-15) | `UNIQUE (reference)` en `treasury_payments` y `UNIQUE (message_id)` en `outbox`. Sin cambios. |
  | Transiciones válidas (RN-13) | `UPDATE ... WHERE status = @esperado` con conteo de filas. Sin cambios. |

- **Tipos de columna.** Se conservan `bigint` en centavos (`*_cents`, conversor `decimal` a `long`) e instantes en `bigint` de milisegundos UTC, para no reescribir el código ni las pruebas aceptadas de BE-1 a BE-3. // shortcut: pasar a `numeric(18,2)` y `timestamptz` si se quiere consultar la base a mano, con una migración y nuevos conversores. `is_active` y los indicadores pasan a `boolean`. Se eliminan `PRAGMA`, WAL y `busy_timeout`. El reintento por `SQLITE_BUSY` (ADR-001, regla 1) se reemplaza por reintento ante `40001` (serialization_failure) y `40P01` (deadlock), máximo 3 veces.
- **Contenedores.** `docker-compose.yml` en la raíz con `db` (`postgres:16-alpine`, volumen nombrado `prontopago-pgdata`, healthcheck `pg_isready`), `api` (build `backend/Dockerfile`, puerto 5080, espera `db` healthy), `web` (build `frontend/Dockerfile`, nginx, puerto 4200 en el equipo) y `seed` (perfil `tools`; `docker compose run --rm seed` ejecuta `seed`, que migra y carga el Anexo A). Los Dockerfile de `backend/` y `frontend/` los crean sus dueños. El de la API debe usar `ENTRYPOINT ["dotnet","ProntoPago.Api.dll"]` para que `command: ["seed"]` funcione, y escuchar en `http://+:5080`. La configuración sale de `.env` (plantilla `.env.example`, valores `CHANGE_ME_*`). `.env`, `secrets/`, `*.pem` y `docker-compose.override.yml` están en `.gitignore`.
- **Pruebas de integración.** Se usa **Testcontainers** (`Testcontainers.PostgreSql`, imagen `postgres:16-alpine`), no el contenedor de compose. Cada ejecución arranca una base limpia y aislada, con puerto aleatorio, sin depender de `.env` ni de datos de otra corrida. Requiere Docker en la máquina de pruebas. La prueba de M-02 levanta **dos instancias de la API** (dos procesos o dos `WebApplicationFactory`) contra el mismo contenedor, una con `Worker:Enabled=false`, repite ES-03 y ES-05 y comprueba que lo reservado es la suma de las facturas confirmadas y nunca negativo. Las pruebas de dominio y aplicación siguen sin base de datos.
- **Consecuencias.** Quien ejecute la solución necesita Docker (el README debe explicarlo). La corrección con varias instancias ya no depende de que estén en la misma máquina. Cambia el código de BE-1 a BE-3 en: paquete de EF, conversores de `bool`, migraciones, triggers y reintento de transacción. Un ítem de backend lo aplica (propuesto: `REFAC-PG`). El contrato `docs/api/` no cambia. ADR-015 (Aurora PostgreSQL) queda alineado: local y producción usan el mismo motor.
- **Reglas.** RN-08, RN-09, RN-11, RN-12, RN-15, RN-18, RN-20, `architecture.md` secciones 2 y 4, sección 7 puntos 1 y 3.

## ADR-020. Sobre estándar de respuesta y paginación estándar

- **Estado.** Aprobado por el usuario (pedido del 2026-12-21: respuestas estándar en todos los controladores y paginación estándar). Cambia el contrato aprobado en G2; el pedido del usuario es la aprobación. **Modifica** ADR-014 en la forma del cuerpo de éxito y de la página (la paginación `{ items, page, ... }` de ADR-014 y de `docs/api/README.md` queda reemplazada). El formato de error de `architecture.md` sección 5 y `errors.md` no cambia.
- **Contexto.** Cada ruta devolvía una forma distinta: objeto suelto, `{ valueDate, items }`, `{ items }`, `{ items, page, ... }`, `{ messageId }`. El cliente no tenía un lugar fijo para el `correlationId` ni para los datos de paginación, y los controladores armaban cada forma a mano. Atiende RN-18 (la respuesta repetida debe ser igual) y `architecture.md` sección 5 (`correlationId` en toda respuesta).
- **Opciones.**
  1. Dejar las formas actuales. Sin cambio, pero cada ruta sigue distinta.
  2. Sobre único `{ data, meta }` en todo éxito con cuerpo; lista paginada con `meta` ampliado. Una sola forma para el cliente y para las pruebas.
  3. Sobre con `data`, `meta` y `links` (HATEOAS). Nadie lo pide (YAGNI). Descartada.
  4. Paginación por cursor. La lista máxima es de decenas de filas y el orden es fijo; descartada.
- **Decisión.** Opción 2.

  | Tipo | Forma | Uso |
  |---|---|---|
  | `ApiResponse<T>` | `{ "data": T, "meta": { "correlationId": string } }` | Todo éxito con cuerpo de un solo recurso. |
  | Lista sin paginar | `{ "data": T[], "meta": { "correlationId" } }` | `GET /invoices`, `GET /dev/treasury/payments`. |
  | `PagedResponse<T>` | `{ "data": T[], "meta": { "correlationId", "page", "pageSize", "totalItems", "totalPages" } }` | `GET /negotiations`. Parámetros `?page=1&pageSize=20` (1 a 100), sin cambios. |
  | Sin cuerpo | 204, sin sobre | `POST /dev/reset`. |
  | Error | `ErrorResponse` (`Error` en el contrato), **sin envolver** | Todos los errores. |

  Reglas del contrato:
  1. Aplica a las 16 rutas de negocio con cuerpo de éxito, incluidas `POST /auth/login` y `/dev/*`, y a `GET /health`. Quedan fuera `GET /openapi/v1.json` y `GET /docs`: son los documentos de la propia API y deben ser OpenAPI y HTML puros.
  2. `data` contiene el mismo objeto que antes (`Negotiation`, `NegotiationDetail`, `LoginResponse`, etc.), sin cambiar campos. `GET /credit` devuelve en `data` la `SupplierCreditView` o la `OperatorCreditView` (sigue el discriminador `view`). `POST .../republish-disbursement` devuelve `{ "data": { "messageId" }, "meta" }` con 202.
  3. `GET /invoices` tenía `valueDate` junto a la lista. Pasa a `meta.valueDate` (`InvoiceListMeta`, que amplía `ResponseMeta`). La alternativa de repetirlo en cada factura se descartó por redundante.
  4. `meta.correlationId` es el mismo de la cabecera `X-Correlation-Id`. El `meta` de una lista paginada se define como `PageMeta` (amplía `ResponseMeta`). Sin `links` ni otros campos.
  5. El contrato define `ResponseMeta` y `PageMeta` en `components/schemas`, más un esquema `*Envelope` por cada tipo de `data` (OpenAPI 3.0 no tiene genéricos).
  6. Idempotencia (RN-18, ADR-006): la respuesta guardada es el **sobre completo** (cuerpo serializado tal como se envió, con su `meta`). La repetición lo devuelve byte a byte igual, con `Idempotent-Replayed: true`. Por eso, en una repetición, `meta.correlationId` es el de la solicitud original y puede diferir de la cabecera `X-Correlation-Id` de la repetición. Es la única excepción a la regla 4. Los errores guardados no cambian.

  Regla para backend (verificable en revisión):
  - Un controlador solo recibe la solicitud, llama a **un servicio de aplicación** y devuelve el sobre. Sin lambdas, sin métodos privados, sin clases abstractas y sin lógica de dominio ni de cálculo.
  - El servicio devuelve el resultado de dominio o de aplicación (por ejemplo `PagedResult<T>` con la página y los totales). Nunca devuelve el sobre ni lo conoce.
  - El sobre se arma con tipos de `Api/Contracts/` (`ApiResponse<T>`, `PagedResponse<T>`, `ResponseMeta`, `PageMeta`, uno por archivo) y fábricas estáticas públicas (`ApiResponse.Ok(data, correlationId)`, `PagedResponse.From(page, correlationId)`). El `correlationId` sale del contexto de la solicitud; no se calcula en el controlador.
  - Los errores siguen saliendo del manejador global y no pasan por el sobre.
  - El middleware de idempotencia guarda el cuerpo ya envuelto y no lo vuelve a envolver.
  - Una prueba compara las formas de las 16 rutas con `openapi.yaml`.
- **Consecuencias.** Cambian todas las respuestas de éxito: **cambio incompatible** para el frontend (leer `body.data` y `body.meta`) y para las pruebas de aceptación y la colección `docs/requests/`. Se implementa en dos ítems en paralelo (backend y frontend) contra este contrato. La documentación generada en tiempo de ejecución (RF-11) debe coincidir. Las respuestas guardadas por idempotencia antes del cambio no se migran: la vigencia es de 24 h y la base de desarrollo se recrea con `dev/reset`. Cada respuesta pesa unos 40 bytes más. // shortcut: sin `links` ni cursor; agregarlos solo si aparece una lista que supere las páginas por número.
- **Reglas.** RN-18, `architecture.md` secciones 5 y 6, `coding-standards.md` (controlador sin reglas, DTO uno por archivo).

---

## ADR-021. Usuarios con varios roles y rol activo en el token

- **Estado.** Aprobado por el usuario (pedido del 2026-12-22: "un usuario puede ser tanto proveedor como operador"). Cuenta como cambio de contrato aprobado. **Modifica** ADR-012 (puntos 1, 2 y 3: login, claims y autorización) y ADR-014 (punto 3: cuerpos estrictos, con la excepción de `role` en dos rutas). RN-19 y ES-11 no cambian.
- **Contexto.** Hoy `users` tiene una columna `role`: un usuario es `SUPPLIER` u `OPERATOR`. El pedido exige que una misma persona pueda ser ambos. Riesgo: si el token llevara los dos roles a la vez, "un proveedor solo ve lo suyo" y "el operador ve todo" dejarían de ser reglas separables y ES-11 se volvería ambigua (¿esta lista es del proveedor o del operador?).
- **Opciones.**
  1. Token con lista de roles (`roles: [SUPPLIER, OPERATOR]`) y que cada ruta decida. La misma llamada daría resultados distintos según la ruta y el alcance de `GET /negotiations` y `GET /credit` quedaría ambiguo. Descartada.
  2. Dos cuentas separadas para la misma persona. Sin cambio de código, pero no cumple el pedido (un usuario, ambos roles).
  3. Un usuario con 1..N roles y **un solo rol activo por token**. El token sigue con un claim `role`, igual que hoy. Todo el código de autorización y de alcance (ADR-012) queda como está. Elegida.
- **Decisión.** Opción 3.
  1. **Modelo.** Un usuario tiene de 1 a N roles del conjunto `SUPPLIER`, `OPERATOR`. `users.supplier_id` es único por usuario (nulo si no es proveedor). Reglas de datos: con rol `SUPPLIER`, `supplier_id` no es nulo; sin ese rol, es nulo.
  2. **Token.** Un solo `role` (el rol activo) y, solo si es `SUPPLIER`, `supplier_id` (el del usuario). El token **no** lleva la lista de roles. Con rol activo `OPERATOR` no lleva `supplier_id`: el alcance es el del operador (ve todo). Con rol activo `SUPPLIER` el alcance es el del proveedor, aunque el mismo usuario también sea operador (ES-11 intacta). Vigencia y claims restantes sin cambio.
  3. **Login** (`POST /auth/login`, sin JWT, sin `Idempotency-Key`, SUP-11). Cuerpo: `email`, `password` y `role` opcional. Orden: credencial primero (`UNAUTHENTICATED`, mismo mensaje); después el rol.
     - Con `role` y el usuario lo tiene: ese rol.
     - Con `role` y el usuario no lo tiene: `ROLE_NOT_ASSIGNED`, 403. Se decide después de verificar la credencial, así que no filtra qué roles tiene una cuenta a quien no la conoce. Un valor fuera de `SUPPLIER`/`OPERATOR` es `VALIDATION_ERROR`.
     - Sin `role` y un solo rol: ese rol.
     - Sin `role` y varios roles: **`SUPPLIER`** (rol por defecto fijo). Se eligió sobre devolver un error por tres razones: es el rol de menor privilegio (el operador ve todo); el cliente que no conoce los roles múltiples (pruebas existentes, colección `docs/requests/`) sigue funcionando sin cambios; y la respuesta dice cuál quedó activo (`activeRole`) junto con la lista (`roles`), así que no es silencioso. Un error obligaría a todo cliente a manejar un caso que no pidió.
     - Respuesta (`LoginResponse`): `accessToken`, `tokenType`, `expiresAt`, `activeRole`, `roles` (orden fijo SUPPLIER, OPERATOR), `userId`, `supplierId` (solo con `SUPPLIER` activo). **`role` se renombra a `activeRole`** (un término por concepto); es un cambio incompatible para quien lee `role`.
  4. **Cambio de rol** (`POST /auth/switch-role`, cuerpo `{ role }`, exige JWT válido de cualquier rol). Lee los roles del usuario en la base (no del token), y emite un token **nuevo** con el rol pedido. Misma respuesta que el login. Rol no asignado: `ROLE_NOT_ASSIGNED` (403). Pedir el rol ya activo es válido. El token anterior vive hasta que vence (JWT sin estado; sin lista de revocación; vigencia 60 min). Cada token lleva `jti` propio.
  5. **Idempotencia del cambio de rol: sin `Idempotency-Key`**, igual que el login. RN-18 pide la clave en escrituras y SUP-11 exime solo el login; este ADR pide al analista ampliar esa exención al cambio de rol. Razones: (a) no cambia ningún dato de negocio ni estado persistente: solo emite un token; (b) repetir la llamada no tiene efectos que duplicar, y no tiene sentido devolver el **mismo** token (cada emisión es válida e independiente); (c) la tabla de idempotencia guarda la respuesta completa durante 24 h y dejaría un JWT vigente en la base, lo que RN-19 y la regla de no registrar tokens desaconsejan. Queda registrado como excepción a la lectura literal de RN-18, igual que RF-X1 con RN-19. Si el usuario no acepta la excepción, la alternativa es exigir la clave y excluir el cuerpo guardado, a costa de un caso especial en el middleware.
  6. **Cuentas de demostración** (`GET /auth/demo-users`). Sin JWT (SUP-11), solo con `ASPNETCORE_ENVIRONMENT=Development` y `Dev:EnableHooks=true` (fuera de eso la ruta no existe, 404). Lista `email`, `displayName`, `roles` y `supplierId` de cada usuario de la semilla, ordenada por correo, para que la pantalla de ingreso muestre las cuentas y sus roles. Nunca devuelve contraseñas ni hashes. No se agrega `GET /auth/me`: el cliente conserva la respuesta del login o del cambio de rol (YAGNI).
  7. **Excepción a ADR-014 punto 3.** `role` se acepta en el cuerpo solo en `login` y `switch-role`. No es una autoridad que el cliente imponga: es una **selección** que el servidor valida contra los roles guardados en la base. El resto de las rutas sigue rechazando `role` y `supplierId` con `VALIDATION_ERROR`. RN-19 ("el cliente envía solo identificadores de facturas") habla del flujo de negociación; este ADR lo declara como excepción aprobada, como RF-X1.
  8. **Datos.** El Anexo A no cambia. Se propone **un usuario de demostración nuevo**, `mixto@demo.test`, ligado al proveedor `S-001`, con los roles `SUPPLIER` y `OPERATOR` y la misma contraseña de la semilla (`PRONTOPAGO_SEED_PASSWORD`). Es un supuesto: el analista lo escribe en `docs/assumptions.md` (junto con la ampliación de SUP-11 a `switch-role` y `demo-users`). Los tres usuarios del Anexo A conservan su único rol.
  9. **Auditoría y logs.** El cambio de rol no cambia el estado de una negociación ni mueve cupo, así que RN-20 no lo exige. Cada login y cada cambio de rol registra en logs `userId`, rol anterior, rol nuevo y `correlationId`, nunca el token. Cada fila de auditoría existente ya guarda el actor y su rol activo (ADR-013), así que lo que un usuario mixto hace como operador queda distinguible de lo que hace como proveedor.
- **Qué cambia en el backend** (sin código).
  1. Persistencia: nueva tabla `user_roles` (`user_id`, `role`; clave primaria compuesta; `CHECK` sobre los dos valores; FK a `users`). Se retira `users.role`. Migración EF que crea la tabla, copia el rol actual de cada usuario y elimina la columna. Entidad en `Infrastructure/Persistence/Entities/` y configuración propia (`coding-standards.md`).
  2. Semilla: los tres usuarios del Anexo A con una fila de rol cada uno y `mixto@demo.test` con dos. La semilla sigue siendo idempotente.
  3. Aplicación: el servicio de autenticación recibe `role` opcional, aplica la regla de rol por defecto y lanza `ROLE_NOT_ASSIGNED`; un caso de uso nuevo para `switch-role`. `ROLE_NOT_ASSIGNED` se agrega al enum de errores y al manejador global (403).
  4. Emisión del JWT: igual que hoy (un `role`, `supplier_id` solo con `SUPPLIER`); solo cambia de dónde sale el rol.
  5. API: rutas `switch-role` y `demo-users`; el middleware de idempotencia las exime junto con `login`; los DTO de login cambian (`role` en la solicitud; `activeRole` y `roles` en la respuesta). `demo-users` se registra solo con las condiciones de `/dev`.
  6. Pruebas exigidas: (a) usuario con un solo rol sin `role`; (b) `mixto` sin `role` da `SUPPLIER`; (c) `mixto` con `role=OPERATOR` ve todo y con `SUPPLIER` ve solo `S-001`; (d) `proveedor1` con `role=OPERATOR` da 403 `ROLE_NOT_ASSIGNED`; (e) credencial incorrecta con `role` inválido da 401 igual que sin `role`; (f) `switch-role` sin token da 401; (g) tras cambiar a `SUPPLIER`, `PUT /suppliers/{id}/credit-limit` da 403, y a `OPERATOR` da 200; (h) ES-11 con `mixto` como proveedor de `S-001` sobre una negociación de `S-002` responde igual que una inexistente; (i) `demo-users` no existe fuera de Development y nunca incluye contraseñas.
- **Qué cambia en el frontend** (sin código).
  1. Tipos de `core/api/`: `LoginResponse` con `activeRole` y `roles`, `SwitchRoleRequest`, `DemoUser`. El código que leía `role` pasa a leer `activeRole`.
  2. Sesión: guarda `activeRole`, `roles` y el token nuevo al cambiar de rol. Guardas y menú se basan en `activeRole` (comodidad visual; decide el backend).
  3. Pantalla de ingreso: lista las cuentas de `demo-users` cuando la API las ofrece (si responde 404, se oculta la lista) y muestra el selector de rol solo si la cuenta tiene más de uno. Sin selector, no envía `role`.
  4. Selector de rol en la cabecera para usuarios con más de un rol: llama a `switch-role`, reemplaza el token, descarta datos en memoria del rol anterior y redirige a la vista inicial del rol nuevo. Sin `Idempotency-Key` en esta llamada: el interceptor no la agrega a `/auth/login` ni a `/auth/switch-role`.
  5. Estado de carga, error con `correlationId` y `aria-live` en el cambio de rol, y un pipe para mostrar el nombre del rol en español. El frontend sigue sin calcular dinero.
- **Consecuencias.** Cambio incompatible solo en `LoginResponse` (`role` pasa a `activeRole`). Un usuario mixto que actúa como operador puede reintentar o cerrar negociaciones que él mismo creó como proveedor: la prueba no pide separación de funciones, pero queda anotado como riesgo residual; la auditoría muestra el actor y el rol de cada acción. El cambio de rol no revoca el token anterior: ambos valen hasta vencer (60 min). // shortcut: sin revocación de tokens ni lista de bloqueo por `jti`; agregarla solo si se exige cierre de sesión inmediato.
- **Reglas.** RN-19, ES-11, RN-18 (excepción documentada), RN-20, SUP-04, SUP-10, SUP-11, ADR-012, ADR-014, ADR-020.

---

## ADR-022. Filtro por estado y paginación en GET /invoices

- **Estado.** Aprobado por el usuario (pedido del 2026-12-22: filtro por estado y paginación en la vista Facturas, como Negociaciones). Cuenta como cambio aprobado del contrato de G2. **Modifica** ADR-014 (decisión de no paginar facturas) y la fila de `GET /invoices` de ADR-020.
- **Contexto.** `GET /invoices` no recibe parámetros y devuelve todas las facturas del proveedor. La vista necesita filtrar por estado y paginar. `GET /negotiations` ya lo hace (ADR-020).
- **Opciones.**
  1. Filtrar y paginar en el cliente. Rompe la regla de no repetir lógica en el frontend y no escala; descartada.
  2. Solo `status` y paginación. Falta ver "solo elegibles", que es lo que el proveedor necesita para elegir qué simular.
  3. `status`, `eligible`, `page`, `pageSize`. Elegida.
- **Decisión.** Opción 3, mismo estilo que `GET /negotiations`.

  | Parámetro | Valores | Defecto |
  |---|---|---|
  | `status` | `AVAILABLE`, `RESERVED`, `NEGOTIATED`, `BLOCKED` (enum `InvoiceStatus`) | todos |
  | `eligible` | `true` o `false` (minúsculas) | ambos |
  | `page` | entero ≥ 1 | 1 |
  | `pageSize` | entero 1 a 100 (`PaginationQuery` de ADR-020) | **20** |

  Reglas:
  1. Respuesta: `PagedResponse<Invoice>` (ADR-020): `meta` con `correlationId`, `page`, `pageSize`, `totalItems`, `totalPages`, y se conserva `meta.valueDate`. Esquema nuevo `InvoicePagedEnvelope`; `InvoiceListMeta` ahora amplía `PageMeta`.
  2. Los filtros se combinan con Y y se aplican **antes** de paginar. `totalItems` cuenta las facturas filtradas, no todas.
  3. Orden fijo: `dueDate` ascendente, desempate por `id` (determinista entre páginas).
  4. Una página mayor que `totalPages` devuelve `data: []` con 200 (igual que negociaciones); `totalPages` es 0 si no hay filas.
  5. Valor inválido (estado desconocido, `eligible` distinto de `true`/`false`, `page` o `pageSize` fuera de rango o no numérico) responde 400 `VALIDATION_ERROR` con el nombre del parámetro en `details`. No se corrige en silencio.
  6. Alcance (RN-19, ES-11): el filtro de proveedor sale siempre del token y se aplica antes que cualquier otro. Un parámetro no puede ampliar el alcance. No hay parámetro `supplierId`.
  7. `eligible` usa la misma regla de RN-08 con la fecha valor vigente: `status = AVAILABLE`, plazo de 10 a 120 días y valor ≥ 100,00; "en negociación activa" ya está reflejado en `RESERVED`. No existe una segunda definición de elegibilidad.
  8. `pageSize` por defecto 20: igual que negociaciones, cubre las 13 facturas de la semilla en una página (el frontend actual no ve diferencia) y limita la respuesta. El máximo 100 evita lecturas enormes.
- **Revisión de `GET /negotiations`.** Ya acepta `status`, `page` y `pageSize` (1 a 100, defecto 20), con orden fijo por creación descendente y desempate por id, y responde `PagedResponse`. No cambia. Faltantes posibles para una UI de filtro y paginación, sin cambiarlos aquí: no hay filtro por rango de fechas ni por proveedor para el operador; no hay orden elegible por el usuario; `status` admite un solo valor (no varios).
- **Qué cambia en el backend** (sin código).
  1. Consulta de facturas con filtro por proveedor del token, `status`, `eligible`, orden y salto/límite; `totalItems` con el mismo filtro. El cálculo de elegibilidad y de `eligible` queda en un solo lugar de aplicación/dominio, no en el controlador.
  2. Un tipo de consulta con `status`, `eligible`, `page`, `pageSize` que reutiliza la validación de `PaginationQuery`. El controlador devuelve `PagedResponse` con `valueDate` en `meta`.
  3. El enum de `status` se valida contra `InvoiceStatus`; un valor desconocido da `VALIDATION_ERROR`.
  4. Pruebas: sin parámetros (13 filas, página 1 de 1); `status=AVAILABLE`; `eligible=true` y `false`; ambos combinados; `pageSize=5` da 3 páginas; página fuera de rango da `data` vacío; `pageSize=0`, `101`, `status=X`, `eligible=si` dan 400; un proveedor nunca ve facturas de otro con ningún filtro (ES-11); el orden no cambia entre páginas; los vectores del Anexo B no cambian.
  5. Se actualiza la documentación generada en tiempo de ejecución (RF-11) para que coincida con `openapi.yaml`.
- **Qué cambia en el frontend** (sin código).
  1. Tipos de `core/api/`: `InvoiceList` pasa a página (`items` más `page`, `pageSize`, `totalItems`, `totalPages`, `valueDate`), construida por el servicio con la lectura del sobre (ADR-020). Los componentes de presentación reciben datos por `input()`.
  2. Servicio de facturas: acepta `status`, `eligible`, `page`, `pageSize` y los envía como parámetros de consulta; no filtra ni ordena en el cliente.
  3. Vista Facturas: selector de estado y de elegibilidad, y control de página igual al de Negociaciones (reutilizar el componente de paginación si existe). Cambiar un filtro vuelve a la página 1. Estados de carga, error con `correlationId` y vacío, y `aria-live` en el cambio de resultados.
  4. La selección para simular guarda solo ids y puede abarcar páginas; al cambiar de página o filtro no se pierde. El límite de 50 facturas por negociación (RN-09) se sigue validando en el backend.
  5. El frontend no calcula dinero ni elegibilidad: muestra `eligible` y `ineligibleReasons` del backend.
- **Consecuencias.** Cambio compatible en la forma de los parámetros (todos opcionales) pero **incompatible en `meta`**: ahora trae campos de página, y un proveedor con más de 20 facturas ya no recibe todas sin pedirlas. Las pruebas de aceptación y `docs/requests/` deben pasar `pageSize` si esperan la lista completa. // shortcut: sin orden elegible, sin varios estados a la vez y sin búsqueda por texto; agregarlos solo si la vista lo exige.
- **Reglas.** RN-08, RN-19, ES-11, RN-01 (el frontend no calcula), ADR-014, ADR-020.

## ADR-023. Motivo INVOICE_PAST_DUE y reloj fijo en la demo

- **Estado.** Aprobado por el usuario (2026-12-22). Cuenta como cambio aprobado del contrato de G2. Enmienda breve; no cambia RN-08.
- **Contexto.** Con `CLOCK_MODE=System` la fecha valor es la de hoy y las facturas del Anexo A ya vencieron. La vista mostraba plazo negativo y el motivo "El plazo es menor a 10 días", que confunde. El estado `AVAILABLE` es el estado de la factura (condición de RN-08), distinto de "elegible".
- **Decisión.**
  1. Nuevo valor `INVOICE_PAST_DUE` en `InvoiceReasonCode` (`docs/api/openapi.yaml`), mensaje "La factura ya venció." Se informa cuando el vencimiento es anterior a la fecha valor, **en lugar de** `TERM_TOO_SHORT`. Un vencimiento igual a la fecha valor (plazo 0) sigue siendo `TERM_TOO_SHORT`.
  2. Una factura vencida sigue sin ser elegible (RN-08, plazo de 10 a 120 días). Solo cambia el motivo informado. Precedencia: después de `IN_ACTIVE_NEGOTIATION` y antes de `TERM_TOO_SHORT`. Aplica a `invoices` de los errores y a `ineligibleReasons` de `GET /invoices`.
  3. `.env.example` trae `CLOCK_MODE=Frozen` con `CLOCK_INSTANT=2026-03-02T10:00:00-05:00` (ver nota en ADR-004).
- **Consecuencias.** Backend: nuevo motivo en el cálculo de elegibilidad (un solo lugar) y en la documentación generada (RF-11). Frontend: el pipe de motivos agrega el texto. Pruebas y `docs/requests/` que esperen `TERM_TOO_SHORT` para facturas vencidas deben esperar `INVOICE_PAST_DUE`.
- **Reglas.** RN-02, RN-03, RN-08, ADR-004, ADR-022.

---

## ADR-024. Estado visible de la factura, impacto en el cupo, login por correo y correo recordado

- **Estado.** Pedido del usuario (capturas del 2026-12-22, vía Conductor); el punto 5 es decisión expresa del usuario del 2026-12-22. Cuenta como cambio de contrato posterior a G2: el Conductor registra la aprobación. **Modifica** ADR-022 (filtro `status` y parámetro `eligible` de `GET /invoices`), ADR-021 (uso de `login`, `switch-role` y `demo-users` por la interfaz) y agrega campos de respuesta a `Negotiation`. RN-01..RN-20 no cambian. El punto 4 incorpora la revisión de seguridad SEC-EMAIL (`docs/reviews/sec-email.md`, commit 7d37d9c).
- **Contexto.** Las capturas muestran cuatro fallas de la vista.
  1. INV-007 está `NEGOTIATED` y su insignia dice "Vencida". Con el filtro "Negociada" aparece una factura vencida. La insignia mezcla dos preguntas distintas: en qué estado está la factura y si sirve para simular. El filtro de ADR-022 filtra por el estado de dominio, pero la insignia sale de otra regla.
  2. Antes de confirmar, el proveedor no ve cuánto cupo consume la cotización ni cuánto queda.
  3. La pantalla de ingreso depende de `GET /auth/demo-users` (lista de cuentas) y no sirve fuera de Development.
  4. El proveedor repite su correo en cada ingreso.
- **Decisión.**
  1. **Estado visible (`displayStatus`), calculado por el backend.** Un solo valor por factura, con esta precedencia (el primero que se cumple gana):

     | Prioridad | `displayStatus` | Condición |
     |---|---|---|
     | 1 | `NEGOTIATED` | `status = NEGOTIATED` |
     | 2 | `RESERVED` | `status = RESERVED` (en negociación activa) |
     | 3 | `BLOCKED` | `status = BLOCKED` |
     | 4 | `PAST_DUE` | `status = AVAILABLE` y vencimiento anterior a la fecha valor |
     | 5 | `ELIGIBLE` | cumple RN-08 con la fecha valor vigente |
     | 6 | `NOT_ELIGIBLE` | `AVAILABLE`, no vencida y sin cumplir RN-08 (plazo fuera de 10 a 120 días o valor menor que 100,00) |

     `RESERVED` no estaba en la lista del pedido. Se agrega porque, sin él, una factura reservada caería en `NOT_ELIGIBLE` y se perdería que está en una negociación. Va después de `NEGOTIATED` y antes de `BLOCKED`. Una factura negociada, reservada o bloqueada nunca sale como `PAST_DUE`. Un vencimiento igual a la fecha valor (plazo 0) no es `PAST_DUE` (ADR-023): es `NOT_ELIGIBLE`.
     - `Invoice` agrega `displayStatus` (obligatorio). Se conservan `status` (dominio), `eligible` e `ineligibleReasons` sin cambio de significado: `ineligibleReasons` sigue explicando por qué no es elegible (RN-08, ADR-023).
     - **Filtro.** `GET /invoices?status=` pasa a recibir los valores de `displayStatus` (`NEGOTIATED`, `RESERVED`, `BLOCKED`, `PAST_DUE`, `ELIGIBLE`, `NOT_ELIGIBLE`). Un valor desconocido, incluido `AVAILABLE`, da 400 `VALIDATION_ERROR`. "Vencida" (`PAST_DUE`) no devuelve negociadas, reservadas ni bloqueadas; "Negociada" no devuelve vencidas. Como cada factura tiene un solo `displayStatus`, los filtros no se solapan.
     - **Se retira el parámetro `eligible`** (ADR-022): `status=ELIGIBLE` lo reemplaza. Dos parámetros que se contradicen (`status=PAST_DUE&eligible=true`) no aportan nada. La interfaz une el selector y la casilla "Solo elegibles" en un solo selector.
     - **Paginación y conteos.** El filtro se aplica en la base antes de paginar; `totalItems` y `totalPages` usan el mismo predicado. Orden y desempate de ADR-022 sin cambio. No se agregan conteos por estado (YAGNI).
     - **Un solo lugar.** Una función de dominio calcula `displayStatus` a partir de estado, vencimiento, fecha valor y elegibilidad. La consulta SQL del filtro es el mismo predicado escrito como expresión de base de datos. Una prueba de paridad recorre las 13 facturas de la semilla y varios casos sintéticos y exige que, para cada valor de filtro, el conjunto devuelto por la base sea igual al que dan la función y el filtro en memoria.
     - **Interfaz.** La insignia principal muestra `displayStatus` en español; el estado de dominio sale en texto pequeño solo si aporta (p. ej. no se repite "Negociada" debajo de "Negociada"). El motivo de no elegible sigue en el tooltip. La casilla de selección se deshabilita salvo con `ELIGIBLE`.
  2. **Impacto en el cupo (`creditImpact`).** `Negotiation` agrega `creditImpact` (obligatorio, nulo si el estado no es `QUOTED`). Aparece en la respuesta de `POST /negotiations/simulate` y en `GET /negotiations/{id}` con la cotización vigente. Contenido:
     - `asOf`: instante de lectura.
     - `toReserve`: suma del **valor** de las facturas (RN-12), igual a `totals.amount`.
     - `payer`: `availableBefore` (límite − reservado − utilizado del pagador) y `availableAfter` (`availableBefore − toReserve`).
     - `supplier`: igual, más `limit`, con el límite propio del proveedor (SUP-21). Nulo si el operador no le asignó límite.
     - `sufficient`: `toReserve` cabe en ambos disponibles.
     - La tasa aplicada por factura ya viaja en `items[].annualRate` (RN-04); no se repite.
     - Los saldos salen de la base en cada lectura, en la misma consulta de saldos que usa `GET /credit`. `availableAfter` puede ser negativo **solo en esta proyección** (con `sufficient = false`); el cupo almacenado nunca baja de cero (RN-12).
     - **Es informativo.** Simular no reserva nada (RN-10) y no rechaza por cupo: dos cotizaciones pueden mostrar el mismo disponible. `POST /confirm` revalida todo y reserva con escritura condicional en su transacción (RN-11, RN-12); si el cupo ya no alcanza responde `INSUFFICIENT_CREDIT`. La solicitud sigue llevando solo `invoiceIds` (RN-19); ningún contrato acepta montos, tasas ni saldos. La interfaz muestra los números tal cual y no calcula el dinero.
     - Una cotización vencida (`QUOTE_EXPIRED`) deja de mostrarse como confirmable; el campo se recalcula solo mientras está en `QUOTED`.
  3. **Login por correo.** `POST /auth/login` recibe `email` y `password`; la pantalla no lista cuentas ni depende de `GET /auth/demo-users` (ADR-021 sigue válido para esa ruta, que queda solo en Development y para pruebas).
     - Un rol: entra directo. Varios (`roles.length > 1`): el token ya es válido con el rol por defecto `SUPPLIER` (ADR-021), la interfaz abre un modal obligatorio para elegir el rol y, si la elección es otro, llama a `POST /auth/switch-role` y reemplaza el token. Si elige el rol ya activo, no llama. El campo `role` de `LoginRequest` queda opcional y la interfaz no lo envía.
     - **Sin revelar si el correo existe.** Correo inexistente, contraseña incorrecta y usuario inactivo dan el mismo `401 UNAUTHENTICATED`, el mismo cuerpo y el mismo mensaje en pantalla ("Correo o contraseña incorrectos"). El tiempo también es igual: si el usuario no existe, el servidor verifica la contraseña contra un hash ficticio fijo, de modo que se ejecuta el mismo costo de hash. Un correo mal formado da `VALIDATION_ERROR` (no depende de la base). El correo se normaliza (sin espacios en los extremos y sin distinguir mayúsculas). `ROLE_NOT_ASSIGNED` solo puede aparecer después de verificar la credencial.
     - **Límite de intentos (SEC-EMAIL).** `POST /auth/login` cuenta intentos por IP y por correo normalizado: 5 por minuto cada uno, ventana fija, configurable. El sexto recibe `429 TOO_MANY_ATTEMPTS` con `Retry-After` en segundos, mismo formato de error y `correlationId`. El conteo es igual para correos que no existen. No hay bloqueo permanente de la cuenta (un tercero dejaría fuera al proveedor). Código nuevo `TOO_MANY_ATTEMPTS` en `ErrorCode`, respuesta 429 en la ruta y fila 14 de `docs/api/errors.md`. La IP sale de la conexión (con proxy, solo de la cabecera de reenvío de un proxy configurado como de confianza). El limitador es de ASP.NET Core en memoria; con varias instancias cada una cuenta por separado (riesgo anotado abajo).
     - **Registros.** Cada fallo se registra con `correlationId`, nunca con la contraseña, y con el correo enmascarado (`p***@demo.test`).
  4. **Recordar el correo.** Según SEC-EMAIL:
     - Solo el **correo**, en `sessionStorage`, clave propia **`pp.email`**, separada de `pp.session`. Nunca la contraseña ni el token en esa clave. No se usa `localStorage` ni cookie.
     - Casilla "Recordar mi correo", **desmarcada** por defecto. Al abrir el login se rellena el campo con `pp.email` si existe.
     - Se borra al desmarcar la casilla, al enviar el login con la casilla desmarcada y al cerrar sesión salvo que la casilla siga marcada. `logout()` ya limpia `pp.session`, `pp.idem.*` y `pp.quote`; `pp.email` solo se conserva si la casilla está marcada.
     - El correo va con `autocomplete="username"` y la contraseña con `autocomplete="current-password"`: la contraseña la recuerda, si el usuario quiere, el gestor del navegador, no la aplicación.
     - 429: mensaje distinto, "Demasiados intentos, espera un momento", con el tiempo de `Retry-After` si la interfaz lo muestra.
     - No hay cambio de contrato: es una decisión solo de frontend. Su riesgo residual (un XSS lee el correo y el token por igual) lo cubre la CSP de nginx, no esta decisión.
  5. **Tasa y cupo solo se muestran (decisión del usuario, 2026-12-22).** En el modal de simular y confirmar, la tasa anual por factura (`items[].annualRate`) y el impacto en el cupo (`creditImpact`) se muestran en **solo lectura** y los calcula el backend. No hay control para elegir la tasa ni el pagador: RN-04 fija la tasa por plazo (Anexo A) y hay un solo pagador (P-001). Ningún contrato agrega campos de entrada para ellos. RN-04 no cambia. Elegir pagador queda fuera de esta tarea.
- **Opciones consideradas.**
  - Estado visible: (a) que el frontend combine `status`, vencimiento y `eligible`. Descartada: duplica reglas y ya causó la falla de la captura. (b) Agregar un segundo filtro. Descartada: dos parámetros contradictorios. (c) `displayStatus` del backend como único criterio de insignia y filtro. Elegida.
  - Impacto en el cupo: (a) que el cliente reste del `GET /credit`. Descartada: calcula dinero en el cliente y puede leer saldos viejos. (b) Un `GET /negotiations/{id}/credit-impact` aparte. Descartada: una llamada más sin motivo. (c) Campo en la cotización. Elegida.
  - Login: (a) lista de cuentas en la pantalla. Descartada: expone correos y no existe fuera de Development. (b) Error si hay varios roles y no se manda `role`. Descartada en ADR-021. (c) Rol por defecto más modal. Elegida.
  - Recordar correo: `localStorage` o cookie. Descartadas por SEC-EMAIL (persisten en equipos compartidos y revelan quién usó el equipo).
- **Qué cambia en el backend** (sin código).
  1. Función de dominio `displayStatus` y su predicado en la consulta de `GET /invoices`; se retira `eligible` del parámetro de consulta (ahora 400). `InvoiceDto` agrega `displayStatus`.
  2. `creditImpact` en el caso de uso de simular y en la lectura de negociaciones en `QUOTED`, con la consulta de saldos existente. Dos DTO nuevos (`CreditImpact`, `CreditProjection`), uno por archivo.
  3. Login: hash ficticio fijo para usuarios inexistentes; `AddRateLimiter` en `POST /auth/login` por IP y por correo normalizado; `429` con `Retry-After` y `TOO_MANY_ATTEMPTS` en el manejador de errores; log con correo enmascarado.
  4. La documentación generada en tiempo de ejecución (RF-11) debe coincidir con `openapi.yaml`.
  5. Pruebas: (a) INV-007 `NEGOTIATED` y vencida da `displayStatus = NEGOTIATED` y no aparece con `status=PAST_DUE`; (b) paridad del filtro con la función de dominio para los seis valores y paginación (`pageSize=5`); (c) `eligible=true` y `status=AVAILABLE` dan 400; (d) `creditImpact` con y sin límite del proveedor, con cupo insuficiente (`sufficient=false`) y nulo tras confirmar; los vectores del Anexo B no cambian; (e) tras simular dos cotizaciones de 30.000,00 con disponible 40.000,00, confirmar la segunda da `INSUFFICIENT_CREDIT`; (f) mismo cuerpo y estado para correo inexistente y contraseña errónea, y tiempos del mismo orden; (g) el sexto intento seguido da 429 con `Retry-After`, también con correo inexistente; (h) ES-11 y ES-01..ES-12 sin cambios.
- **Qué cambia en el frontend** (sin código).
  1. Tipos de `core/api/`: `InvoiceDisplayStatus`, `CreditImpact`, `CreditProjection`; `Invoice.displayStatus`; `Negotiation.creditImpact`.
  2. Facturas: un solo selector de estado con los seis valores (más "Todas") que se envía como `status`; se quita la casilla "Solo elegibles"; la insignia sale de `displayStatus`. Sin cálculo de elegibilidad ni de vencimiento en el cliente.
  3. Cotización (paso 2): bloque "Impacto en el cupo" con disponible antes, a reservar y disponible después del pagador y, si hay límite propio, del proveedor; aviso cuando `sufficient = false`, con el botón Confirmar aún permitido porque decide el backend. `aria-live` en el cambio.
  4. Ingreso: solo correo y contraseña, casilla "Recordar mi correo", modal accesible (foco atrapado, Escape no lo cierra sin elegir) con los roles de `roles`; manejo de 401 y 429 con `correlationId`.
  5. Sin `Idempotency-Key` en login y switch-role (sin cambio).
- **Consecuencias.** Cambio **incompatible** en `GET /invoices`: `status` cambia de valores y se retira `eligible`; la colección `docs/requests/`, las pruebas de aceptación y el frontend deben actualizarse. `Negotiation` crece con un campo obligatorio y anulable. Login suma un 429 que el cliente debe manejar. El limitador en memoria no comparte conteo entre instancias; con una sola instancia (la forma de esta solución) es suficiente. // shortcut: sin almacén compartido de intentos ni retardo creciente; agregarlos al escalar a varias instancias. Sin conteos por estado en `meta`. `availableAfter` negativo en la proyección es un caso que la interfaz debe explicar.
- **Riesgos.** (1) Dos cotizaciones simultáneas muestran el mismo disponible y la segunda confirmación puede fallar: es el comportamiento de RN-10 y RN-11, no un defecto. (2) El límite por IP detrás de un proxy sin configurar cuenta la IP del proxy y puede bloquear a todos; documentarlo en el README del ítem que lo implemente. (3) La paridad entre la función de dominio y el predicado SQL se rompe si solo se cambia uno; la prueba de paridad lo detecta.
- **Reglas.** RN-08, RN-10, RN-11, RN-12, RN-04, RN-19, ES-11, SUP-21, ADR-021, ADR-022, ADR-023, ADR-012.

## ADR-025. Descarga de negociaciones en PDF, generada en el backend

- **Estado.** Pedido del usuario (2026-12-22, vía Conductor). Cuenta como cambio de contrato posterior a G2: el Conductor registra la aprobación. **Agrega** dos rutas de lectura y el código de error `EXPORT_TOO_LARGE`. No cambia ninguna ruta, campo ni regla existente. RN-01..RN-20 no cambian.
- **Contexto.** El usuario quiere descargar el detalle de las negociaciones en PDF, de una sola o de todas, generado en el backend y con la misma autenticación y seguridad de la API. Debe correr en la imagen Docker Linux actual (ADR-019), sin servicios externos ni navegador, con licencia libre y sin costo. Un PDF es una lectura: no cambia estado, cupo ni facturas.
- **Decisión.**
  1. **Librería: PDFsharp + MigraDoc 6.x (paquete `PDFsharp-MigraDoc`, build multiplataforma sin GDI+ ni WPF), licencia MIT.** Se arma el documento con el modelo de MigraDoc (secciones, párrafos, tablas) y se genera a un `byte[]` en memoria.
  2. **Fuente incluida en el repositorio.** En Linux no hay fuentes del sistema que PDFsharp pueda usar. La API registra un `IFontResolver` propio que sirve un archivo de fuente con licencia libre (por ejemplo Liberation Sans, SIL OFL) copiado a la imagen como recurso. Debe cubrir tildes y la letra ñ. El backend elige la fuente exacta y anota su licencia en el README; el contrato no depende de ella.
  3. **Dónde vive.** Puerto `INegotiationPdfService` en `Application`: recibe el llamador (rol y proveedor del token) y devuelve `PdfDocumentResult { FileName, Content }`. Hace la autorización por proveedor, lee de la base con las mismas consultas de `GET /negotiations` y `GET /negotiations/{id}`, aplica el tope y arma un modelo de lectura sin tipos de PDF. Puerto `INegotiationPdfRenderer` en `Application` (`byte[] Render(NegotiationPdfModel)`) y adaptador `MigraDocNegotiationPdfRenderer` en `Infrastructure`, el único lugar que referencia PDFsharp y MigraDoc. `Domain` no cambia. El controlador solo llama al servicio y devuelve `File(content, "application/pdf", fileName)` con las cabeceras de abajo. Sin repositorios genéricos ni bus interno.
  4. **Dos rutas `GET`, sin cuerpo y sin `Idempotency-Key`** (RN-18 aplica a escrituras):
     - `GET /api/v1/negotiations/{negotiationId}/pdf`: detalle de una negociación.
     - `GET /api/v1/negotiations/pdf`: listado global con los mismos filtros que `GET /negotiations`. Hoy el filtro es `status` (`NegotiationStatus`); un filtro que `GET /negotiations` agregue después se agrega aquí igual. `page` y `pageSize` **no** se aceptan (el PDF no se pagina): dan `400 VALIDATION_ERROR`. Mismo orden que el listado (creación descendente, desempate por id, SUP-06).
     - `pdf` es un segmento literal. ASP.NET Core da prioridad a `/negotiations/pdf` sobre `/negotiations/{negotiationId}`; además el id lleva restricción `:guid`. No se confunden.
  5. **Respuesta 200.** `Content-Type: application/pdf`, `Content-Disposition: attachment; filename="<nombre>"`, `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Correlation-Id`. Sin sobre `{ data, meta }`: el cuerpo es el archivo (el sobre de ADR-020 es para JSON). Los errores siguen siendo JSON con el formato estándar y `correlationId`, aunque el cliente envíe `Accept: application/pdf`.
  6. **Nombre de archivo determinista**, solo ASCII, sin datos personales:
     - Una: `negociacion-<negotiationId>.pdf`.
     - Global: `negociaciones-<filtro>-<fecha>.pdf`. `<filtro>` es el estado en minúsculas o `todas`. `<fecha>` es la fecha del reloj de negocio (`yyyy-MM-dd`, UTC-5, mismo proveedor de reloj de todo el sistema). Con el reloj fijo, el mismo pedido da el mismo nombre.
  7. **Seguridad.**
     - JWT obligatorio en ambas rutas (RN-19). Roles permitidos: `SUPPLIER` y `OPERATOR`. Sin token o con token malo: `401 UNAUTHENTICATED`.
     - `SUPPLIER`: el servicio filtra por el `supplierId` **del token**. La negociación de otro proveedor responde `404 NOT_FOUND` idéntico al de una inexistente (ES-11). En el listado global solo entran las suyas.
     - `OPERATOR`: todas.
     - Rol y proveedor salen solo del token. Ningún parámetro acepta montos, tasas, proveedor ni rol; el único filtro es `status`. Todo valor impreso sale de la base.
     - MigraDoc imprime los textos de la base como texto, sin interpretar marcado. Se recortan a un largo máximo por celda.
     - El PDF no se guarda en disco ni en la base: se genera por solicitud y se descarta. Una `QUOTED` vencida se imprime ya como `EXPIRED` (ADR-011), igual que el JSON.
     - Registro: un log estructurado por descarga con `correlationId`, rol, id del proveedor (o `ALL`), cantidad de negociaciones y bytes. No es auditoría RN-20 (no cambia estado ni cupo), así que no escribe en la tabla de auditoría.
  8. **Tope de filas.** El listado global admite como máximo **100 negociaciones** por PDF (`Pdf:MaxNegotiations`, 100 por defecto). Con hasta 50 facturas por negociación (RN-09) son como máximo 5.000 líneas de factura. El servicio cuenta primero con el mismo predicado del listado y, si el total supera el tope, **no genera nada** y responde **`422 EXPORT_TOO_LARGE`** con `context.limit` y `context.count`; el mensaje pide filtrar por estado. 100 exactas se permiten. Cero coincidencias dan un PDF válido con "Sin negociaciones", no un error.
  9. **Contenido** (todo desde la base; montos con dos decimales y tasa con cuatro, igual que el JSON):
     - **Una negociación:** encabezado (id, estado, proveedor, pagador, creación, vencimiento de la cotización si está `QUOTED`, fecha valor, referencia de pago si existe, fecha de generación); tabla de facturas (número, vencimiento, plazo, tasa anual, valor, descuento, comisión, neto); totales (valor, descuento, comisión, neto); línea de tiempo resumida (instante, estado origen y destino, actor; incluye el resultado desconocido y su resolución, RN-17).
     - **Global:** portada con el filtro, la fecha de generación y el conteo; luego el mismo bloque de detalle por cada negociación; al final un total general (suma de valores ya redondeados por negociación, RN-01, todo en USD).
     - Pie de página con número de página y el `correlationId` de la solicitud, para soporte.
  10. **Frontend (solo consume).** Descarga con `HttpClient` y `responseType: 'blob'`, para que el interceptor agregue `Authorization`. No se usa un enlace directo `<a href>`, porque no llevaría el token. El nombre del archivo sale de `Content-Disposition`. Un error llega como JSON: el cliente lee el blob de error como texto y lo interpreta como `Error`. Sin `Idempotency-Key`.
- **Opciones consideradas.**

  | Opción | Licencia | Linux sin navegador | Veredicto |
  |---|---|---|---|
  | **PDFsharp + MigraDoc 6.x** | MIT | Sí (build sin GDI+/WPF; requiere `IFontResolver` y una fuente) | **Elegida.** Licencia libre sin condiciones, solo código administrado, sin binarios nativos. |
  | QuestPDF Community | Propia, no MIT: gratis bajo un umbral de ingresos anuales de la empresa | Sí (usa Skia nativo; trae binarios y puede pedir librerías de fuentes en la imagen) | Descartada. Mejor API de diseño, pero la licencia es condicional y debe declararse. Es la alternativa si la prueba de fuentes de abajo falla. |
  | iText 7/8 | AGPL (comercial de pago) | Sí | Descartada: AGPL obliga a abrir el código de quien lo use en red. |
  | HTML a PDF (Puppeteer, wkhtmltopdf, Playwright) | Libre | Requiere navegador o binario externo | Descartada: pide justo lo que el usuario excluyó. |
  | Generar el PDF en Angular | Libre | n/a | Descartada: el usuario pidió backend, y el cliente no es fuente de confianza para los montos (RN-19). |
  | Servicio externo de PDF | De pago o de terceros | n/a | Descartada: sin servicios externos y sin sacar datos financieros. |
  | Guardar el PDF ya generado | n/a | n/a | Descartada: el estado cambia (reloj, desembolso). Generar por solicitud evita archivos viejos y almacenamiento que proteger. |

  **Simplicidad.** Una dependencia MIT, dos puertos pequeños y un adaptador. Sin cola, sin almacenamiento, sin navegador. Hasta 100 negociaciones se generan en memoria y de forma síncrona. Sin trabajos asíncronos para PDF.
- **Consecuencias.**
  - El contrato crece en dos rutas `GET`, un código de error y las cabeceras de descarga. Sin cambios incompatibles. Un cliente generado desde el OpenAPI debe tratar `application/pdf` como binario.
  - **Riesgo de fuente.** Sin `IFontResolver`, PDFsharp falla en Linux. El backend incluye la fuente en la imagen y una prueba que genera en el contenedor un PDF con "Ñandú ó é". Si esa prueba falla con MigraDoc, se pide a Conductor un ADR de reemplazo por QuestPDF Community.
  - **Memoria y carga.** Un PDF de 100 negociaciones ocupa del orden de megabytes durante la solicitud; el tope lo acota. Generar PDF cuesta más que un JSON. // shortcut: sin limitador de descargas ni caché; agregar un límite por usuario si la API se abre a más público.
  - **Datos sensibles.** El archivo descargado queda en el equipo del usuario. `Cache-Control: no-store` evita la caché de proxies y del navegador.
  - **Pruebas.** (a) Vectores del Anexo B dentro del PDF (texto extraíble de INV-001: 131,25, 50,00 y 9.818,75). (b) `SUPPLIER` pide la negociación de otro proveedor: 404 con el mismo cuerpo que una inexistente. (c) Sin token: 401. (d) El listado de `SUPPLIER` trae solo lo suyo; el de `OPERATOR`, todo. (e) `status` inválido y `page`: 400. (f) 101 negociaciones dan 422 `EXPORT_TOO_LARGE`; 100 dan 200. (g) Cabeceras `Content-Type`, `Content-Disposition` y `Cache-Control: no-store`. (h) El nombre de archivo es igual en dos pedidos iguales con el reloj fijo. (i) El contenido empieza con `%PDF-`. (j) ES-01..ES-12 sin cambios.
- **Riesgos.** (1) Un carácter fuera de la fuente sale como cuadro: la prueba de tildes lo detecta. (2) El filtro del PDF y el de `GET /negotiations` pueden separarse con el tiempo: ambos usan el mismo método de consulta y una prueba compara los ids. (3) Un PDF grande ocupa un hilo unos segundos; con el tope es tolerable.
- **Reglas.** RN-01, RN-17, RN-18, RN-19, ES-11, SUP-04, SUP-06, ADR-011, ADR-019, ADR-020.

## ADR-026. Rutas del frontend por rol

- **Estado.** Pedido del usuario (2026-12-22, vía Conductor). **Solo frontend.** La API no cambia sus rutas y no hay cambio de contrato. Complementa ADR-021 (rol activo en el token).
- **Contexto.** Hoy las pantallas de proveedor y de operador comparten rutas. El usuario quiere URLs distintas por rol.
- **Decisión.**
  1. `SUPPLIER` navega bajo **`/provider/...`** y `OPERATOR` bajo **`/operation/...`**. Cada árbol es una ruta Angular con carga diferida (`loadChildren`).
  2. Una guarda de ruta (`CanActivateFn`) compara el rol activo del token con el prefijo. Un rol dentro del árbol del otro, o una ruta que no existe, muestra una **página 404 propia**, sin revelar qué existe en el otro árbol. No se redirige en silencio.
  3. La raíz `/` y el login llevan al inicio del rol activo (`/provider/invoices` o `/operation/negotiations`). Tras `POST /auth/switch-role`, la interfaz va al inicio del nuevo rol.
  4. **La guarda no es seguridad.** Es comodidad de navegación. La autorización real sigue en el backend por rol y por proveedor (RN-19, ES-10, ES-11). Ocultar una ruta no protege ningún dato.
  5. La API conserva sus rutas `/api/v1/...`. No hay pruebas de API nuevas por esta decisión.
  6. Los botones de descarga PDF (ADR-025) aparecen en ambos árboles: el proveedor descarga lo suyo; el operador, todo.
- **Opciones consideradas.** (a) Una sola ruta con vistas según rol. Descartada: es lo que se quiere cambiar. (b) Redirigir al otro árbol. Descartada: oculta el error y confunde. (c) Dos árboles con 404 propia. Elegida.
- **Consecuencias.** Hay que actualizar enlaces, pruebas de ruta del frontend y documentos que citen las rutas anteriores. Los marcadores viejos del navegador dan la 404 propia. Sin impacto en backend ni en `docs/api/`.
- **Reglas.** RN-19, ES-10, ES-11, ADR-021.

## ADR-027. Resumen de la selección de facturas (panel lateral y modal Simular)

- **Estado.** Pedido del usuario (2026-12-22, vía Conductor). Contrato nuevo, solo de lectura. Complementa ADR-022 y ADR-024. **Ruta y error de `ids` reemplazados por ADR-028** (ahora es `POST` con cuerpo). (ADR-026 ya lo usa "Rutas del frontend por rol", por eso este es el 027.)
- **Contexto.** El panel lateral de facturas elegidas y el modal "¿Simular?" muestran el total, el rango de plazos y el efecto en el cupo antes de simular. El cliente no puede calcular montos (RN-19), y la lista paginada de `GET /invoices` no trae las facturas elegidas de otras páginas. Hace falta una lectura que reciba ids y devuelva lo que calcula el servidor.
- **Decisión.**
  1. **Ruta:** `GET /api/v1/invoices/selection-summary?ids=INV-012,INV-009`. Solo rol `SUPPLIER` (el operador no tiene facturas propias: `FORBIDDEN`). JWT obligatorio.
  2. **Sin efectos.** No reserva (RN-10), no crea cotización, no escribe auditoría de cupo y **no lleva `Idempotency-Key`** (RN-18 aplica a escrituras). Lleva `X-Correlation-Id` como toda ruta.
  3. **Respuesta** `{ data, meta }` (ADR-020), con `data`:
     - `count`, `totalAmount` (suma del valor nominal, antes de descuento y comisión; igual a `creditImpact.toReserve`), `minTermDays`, `maxTermDays`.
     - `items[]` en el orden de `ids`: `invoiceId`, `dueDate`, `termDays`, `amount`, `eligible`, `reasons[]` (mismos motivos de RN-08 que `GET /invoices`, con `INVOICE_PAST_DUE` de ADR-023).
     - `creditImpact` con el esquema `CreditImpact` de ADR-024: `asOf`, `toReserve`, `payer` y `supplier` con `availableBefore` y `availableAfter` (el proveedor también con `limit`), y `sufficient`. El pagador expone el cupo ya con reservado y utilizado descontados (`limit - reserved - used = availableBefore`); este contrato no agrega campos nuevos a ese esquema. `toReserve` suma **todas** las facturas pedidas, elegibles o no, porque es una proyección de la selección tal como está.
  4. **Montos:** `Money` (texto decimal con 2 decimales, ADR-003). El total se suma en el servidor con `decimal` desde la base (RN-01). El plazo se calcula con la fecha valor vigente (RN-02, RN-03).
  5. **Errores.**

     | Caso | HTTP | Código |
     |---|---|---|
     | `ids` ausente, vacío o con un elemento vacío | 400 | `VALIDATION_ERROR` (campo `ids`) |
     | Más de 50 ids (RN-09) | 400 | `VALIDATION_ERROR` (campo `ids`) |
     | Ids repetidos (RN-09) | 400 | `VALIDATION_ERROR` (campo `ids`) |
     | Algún id no existe **o** es de otro proveedor | 404 | `NOT_FOUND`, mismo cuerpo en ambos casos (ES-11) |
     | Sin token, token inválido | 401 | `UNAUTHENTICATED` |
     | Rol `OPERATOR` | 403 | `FORBIDDEN` |

     Un id no encontrado hace fallar toda la solicitud (404), sin datos parciales y sin decir cuál id falló. Así no hay forma de distinguir "ajeno" de "inexistente". Una factura no elegible **no** es error: sale con `eligible=false` y sus motivos, porque el panel debe mostrarla.
  6. **Orden de validación:** autenticación, rol, formato de `ids` (vacío, tope, repetidos) y al final la existencia y pertenencia. Un lote mal formado nunca llega a la base.
  7. **Cálculo.** Una sola consulta por `Id IN (...)` y `SupplierId = <token>`, más una lectura de los saldos de cupo. Sin lecturas por factura (sin N+1).
- **Opciones consideradas.**

  | Opción | Veredicto |
  |---|---|
  | **GET con `ids` en la consulta** | **Elegida.** Es una lectura segura, sin efectos, que se puede repetir y no necesita clave. Con 50 ids de unos 7 caracteres la URL mide menos de 500 caracteres, muy por debajo de los límites de servidores y proxies. |
  | POST con cuerpo de ids | Descartada. Por RN-18 todo POST exigiría `Idempotency-Key`, y una lectura no debe crear filas de clave. Además se confunde con una escritura y no se puede cachear ni probar desde el navegador. Sería la opción si el tope pasara de unos cientos de ids. |
  | Ampliar `GET /invoices` con un filtro de ids | Descartada. Mezcla paginación con un conjunto fijo y no trae el total ni el cupo. |
  | Calcular el total en el frontend | Descartada. Rompe RN-19 y RN-01 (el cliente no calcula dinero). |
  | Usar `POST /negotiations/simulate` para el panel | Descartada. Crea una cotización y escribe en la base: el panel cambia con cada clic. |

  **Tope de 50.** Es el máximo de facturas de una negociación (RN-09). Pedir más no tiene uso, y el tope acota la consulta y el largo de la URL.
- **Consecuencias.**
  - El contrato crece en una ruta `GET` y tres esquemas. Sin cambios incompatibles. No hay códigos de error nuevos.
  - **No es una promesa.** La proyección puede cambiar antes de confirmar. Simular y confirmar siguen revalidando todo (RN-10, RN-11).
  - **Cupo, sin reservar.** Dos proveedores que miran el panel a la vez pueden ver el mismo disponible. Solo `confirm` reserva, con la escritura condicional atómica (RN-12).
  - **Pruebas.** (a) Total y plazos con INV-001, INV-002 e INV-004 (10.000,00 + 2.500,50 + 200,00 = 12.700,50 del Anexo A; plazos 10 a 45). (b) Una elegible y una no elegible: 200 con `eligible=false` y motivos. (c) Id de otro proveedor y id inexistente: 404 con cuerpo idéntico. (d) `ids` vacío, 51 ids y repetidos: 400. (e) 50 ids: 200. (f) Sin token: 401; `OPERATOR`: 403. (g) Sin `Idempotency-Key` la ruta responde 200 y no crea filas en la tabla de claves. (h) Después de llamar, cupo reservado, facturas y auditoría no cambian. (i) `creditImpact.toReserve` es igual a `totalAmount`. (j) ES-01..ES-12 sin cambios.
  - Los ids van en la URL y pueden quedar en logs de acceso. Son identificadores de negocio sin datos personales. // shortcut: sin ofuscación; si un id pasara a ser sensible, pasar a POST con una clave de lectura.
- **Riesgos.** (1) Un cliente que no codifique la coma da 400, no 404. (2) El motivo de `eligible` y el de `GET /invoices` pueden separarse: ambos usan el mismo predicado de dominio, y una prueba compara sus resultados. (3) El tope de 50 ids debe estar también en el frontend para no ofrecer lo que la API rechaza, pero la API decide.
- **Reglas.** RN-01, RN-03, RN-08, RN-09, RN-10, RN-11, RN-12, RN-18, RN-19, ES-11, ADR-003, ADR-020, ADR-022, ADR-023, ADR-024.

## ADR-028. Resumen de la selección por POST y faltante de cupo en `creditImpact`

- **Estado.** Pedido del usuario (2026-12-23, vía Conductor), contrato aprobado. **Reemplaza** los puntos 1 (ruta) y 5 (error de `ids`) de ADR-027 y amplía el esquema `CreditImpact` de ADR-024. El resto de ADR-027 sigue vigente.
- **Contexto.** (1) `GET /invoices/selection-summary?ids=...` pone los ids en la URL. La URL crece con los ids, los ids quedan en logs de acceso, proxies e historial del navegador, y no escala si cambia el tope. (2) Con cupo insuficiente, `availableAfter` salía negativo y el cliente tenía que restar para saber cuánto falta. Restar es calcular dinero en el cliente (RN-19, RN-01).
- **Decisión.**
  1. **Ruta:** `POST /api/v1/invoices/selection-summary`, cuerpo `{ "invoiceIds": ["INV-007", "INV-012"] }`. Solo `SUPPLIER`. JWT obligatorio. Cuerpo estricto: otra propiedad da `VALIDATION_ERROR`.
  2. **Solo lectura.** No reserva (RN-10), no crea cotización, no escribe auditoría de cupo ni filas de clave. **No exige `Idempotency-Key`**, igual que `POST /auth/login` y `POST /auth/switch-role` (SUP-11, ADR-021). Una clave enviada se ignora. Repetir la llamada es seguro: da el mismo resultado mientras los datos no cambien.
  3. **Por qué no contradice RN-18.** RN-18 dice "toda escritura exige `Idempotency-Key`". La regla se define por el efecto, no por el verbo. Esta ruta no escribe nada, así que no hay efecto que duplicar ni respuesta que guardar. Pedir clave obligaría a crear una fila por cada clic del panel.
  4. **Validación (RN-09).** 1 a 50 ids, sin repetidos y sin ids vacíos. Vacío, más de 50, repetidos o ids vacíos dan `400 VALIDATION_ERROR` con el campo `invoiceIds`. Un id inexistente **o** de otro proveedor da el mismo `404 NOT_FOUND` para toda la solicitud (ES-11), sin datos parciales. Orden: autenticación, rol, formato, existencia.
  5. **El GET se elimina**, no se marca `deprecated`. El único cliente es el frontend del repositorio, que migra en el mismo cambio. No hay clientes externos ni versiones publicadas. Dejarlo suma una ruta con el defecto de la URL y una prueba más. El Conductor coordina que backend y frontend cambien juntos.
  6. **`creditImpact`** (en el resumen y en la cotización de simular) agrega:
     - `payer.shortfall` y `supplier.shortfall` (`Money`): `max(0, toReserve - availableBefore)`.
     - `shortfall` de nivel superior: el mayor de los dos. `"0.00"` si alcanza.
     - `sufficient` ya existe y vale `shortfall = 0`.
  7. **`availableAfter` se devuelve en `"0.00"` cuando no alcanza**, es decir `max(0, availableBefore - toReserve)`. Nunca sale negativo. El faltante lo da `shortfall`. El cliente muestra los dos valores y no resta.
  8. **Montos** con `Money` y `decimal` en el servidor (ADR-003, RN-01). Todo se calcula desde la base en cada lectura.
  9. **RN-12 no cambia.** El cupo almacenado nunca baja de cero. `confirm` revalida dentro de su transacción con la escritura condicional atómica y responde `INSUFFICIENT_CREDIT` si no alcanza (RN-11). `sufficient=true` no promete que confirmar funcione.
- **Opciones consideradas.**

  | Opción | Veredicto |
  |---|---|
  | **POST con cuerpo, sin clave, sin `GET`** | **Elegida.** Ids fuera de la URL. Sin ruta duplicada. |
  | POST con cuerpo y mantener el GET `deprecated` | Descartada. No hay clientes externos que proteger. |
  | POST con `Idempotency-Key` obligatoria | Descartada. No hay escritura que proteger y cada clic crearía una fila. |
  | Mantener el GET | Descartada. URL larga y ids en logs, proxies e historial. |
  | `availableAfter` negativo y que el cliente use `shortfall` | Descartada. Un saldo negativo puede mostrarse por error y contradice la lectura de RN-12 ("nunca negativo"). |
  | Solo `shortfall` en el nivel superior | Descartada. No dice si falta el cupo del pagador o el del proveedor. |
- **Consecuencias.**
  - Cambio incompatible: el GET desaparece (404 de ruta o 405). Backend y frontend deben desplegarse juntos. Las pruebas de aceptación y `docs/requests/` que usen el GET deben migrar.
  - `shortfall` es un campo obligatorio nuevo en `CreditImpact` y en `CreditProjection`. Los clientes que ignoran campos extra no se rompen.
  - Un POST sin clave rompe el hábito "todo POST lleva clave". Queda documentado en la descripción de la ruta, en `README.md` y en `errors.md`.
  - Los ids ya no quedan en la URL. Siguen pudiendo quedar en logs de cuerpo si se activan; la política de logs no registra cuerpos.
  - **Pruebas.** (a) POST con 1 y con 50 ids: 200. (b) Vacío, 51, repetidos, id vacío y propiedad extra: 400. (c) Id ajeno e id inexistente: 404 con cuerpo idéntico. (d) Sin token 401; `OPERATOR` 403. (e) Sin `Idempotency-Key`: 200 y cero filas en la tabla de claves; con clave: 200 y cero filas. (f) El GET responde 404 o 405. (g) Cupo que alcanza: `sufficient=true`, `shortfall="0.00"`. (h) Cupo que no alcanza: `sufficient=false`, `availableAfter="0.00"`, `shortfall=toReserve-availableBefore`. (i) Falta solo el límite del proveedor: `payer.shortfall="0.00"` y `supplier.shortfall>0`. (j) La misma proyección en `simulate` y en `GET /negotiations/{id}` con `QUOTED`. (k) Tras llamar, cupo, facturas y auditoría no cambian. (l) ES-01..ES-12 sin cambios; `confirm` sin cupo sigue dando `INSUFFICIENT_CREDIT` aunque la proyección dijera `true`.
- **Riesgos.** (1) Un cliente puede tratar `availableAfter="0.00"` como cupo agotado exacto. Debe leer `sufficient` y `shortfall`. (2) Un proxy o caché que guarde POST es raro, pero la respuesta lleva `Cache-Control: no-store`. (3) Quien lea "POST sin clave" como omisión: está justificado arriba.
- **Reglas.** RN-01, RN-09, RN-10, RN-11, RN-12, RN-18, RN-19, ES-11, SUP-11, ADR-003, ADR-020, ADR-021, ADR-024, ADR-027.
