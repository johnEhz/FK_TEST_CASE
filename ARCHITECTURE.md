# ARCHITECTURE: Pronto pago de facturas con cupo del pagador

- Estado: describe lo implementado en `release` (PostgreSQL 16 en contenedor, ADR-019). Dueño: `pp-solution-architect`.
- Las decisiones y sus razones están en `docs/architecture-decisions.md` (ADR-002..ADR-019; ADR-001, SQLite, está reemplazado por ADR-019). Aquí se muestran las dos vistas, los flujos por rol y las fallas.
- Los contratos están en `docs/api/` (`openapi.yaml`, `errors.md`, `README.md`).
- Las reglas RN-01..RN-20 no se reinterpretan. Los supuestos SUP-xx están en `docs/assumptions.md`.

## 1. Resumen de la solución

Un solo desplegable backend (.NET 8, ASP.NET Core) expone la API y hospeda el trabajador de desembolso (`BackgroundService`). Una base PostgreSQL 16 en contenedor (ADR-019) guarda negocio, auditoría, claves de idempotencia, outbox y el registro de la tesorería simulada. Un frontend Angular separado habla solo con la API. La tesorería es un adaptador detrás del puerto `ITreasuryGateway`. No hay código ni credenciales de AWS: la nube solo existe como diseño (vista 2).

Ideas que sostienen todo el diseño:

1. **La base de datos decide.** Cupo, facturas, estados e idempotencia se protegen con escrituras condicionales y restricciones de unicidad. Ningún `lock` en memoria.
2. **El cliente solo envía ids.** Montos, tasas, estados, rol y proveedor salen del servidor o del token.
3. **Todo efecto y su mensaje salen en una transacción.** La confirmación reserva, audita y escribe el mensaje de desembolso en el mismo `COMMIT` (outbox).
4. **Nunca se paga a ciegas.** Antes de cada pago se consulta la tesorería por la referencia determinista de la negociación.
5. **Dos relojes.** El reloj de negocio (fijable) decide vigencias, fecha valor, JWT y auditoría. El reloj del sistema decide esperas, arrendamientos y retención de claves (ADR-004).

## 2. Vista 1: lo que corre en la máquina

### 2.1 Componentes

```mermaid
flowchart LR
    subgraph Browser["Navegador"]
        FE["Frontend Angular 21<br/>/frontend"]
    end
    subgraph Proc["Un proceso ASP.NET Core 8"]
        direction TB
        API["ProntoPago.Api<br/>controladores, JWT, middleware de<br/>correlación e idempotencia, OpenAPI"]
        APP["ProntoPago.Application<br/>casos de uso y puertos"]
        DOM["ProntoPago.Domain<br/>cálculo, calendario, máquina de estados"]
        INF["ProntoPago.Infrastructure<br/>EF Core, SQL condicional, outbox,<br/>idempotencia, auditoría, reloj"]
        WRK["DisbursementWorker<br/>BackgroundService"]
        TRS["SimulatedTreasuryGateway<br/>adaptador de ITreasuryGateway"]
        API --> APP
        APP --> DOM
        INF -. "implementa puertos" .-> APP
        WRK --> APP
        WRK --> TRS
        APP --> INF
    end
    DB[("PostgreSQL 16 (contenedor)<br/>negocio, auditoría, idempotencia,<br/>outbox, pagos de tesorería")]
    FE -- "HTTPS JSON, Bearer JWT" --> API
    INF --> DB
    TRS --> DB
```

Dependencias hacia adentro: `Api` a `Application` a `Domain`. `Infrastructure` implementa los puertos de `Application`. El dominio no conoce EF Core, ASP.NET ni el reloj del sistema. Cuatro proyectos de producción más los de prueba.

| Proyecto | Responsabilidad | No hace |
|---|---|---|
| `ProntoPago.Domain` | `PricingCalculator` (descuento, comisión, neto con `decimal`), `RateTable`, `BusinessCalendar` (fecha valor, plazo), `NegotiationStateMachine` (tabla RN-13), reglas de elegibilidad, entidades y valores. | Acceso a datos, HTTP, hora del sistema. |
| `ProntoPago.Application` | Casos de uso: login, listar facturas, simular, confirmar, cancelar, consultar, listar, reintentar, cerrar, cupo, asignar límite, desembolsar, expirar. Puertos: `IClock` (sobre `TimeProvider`), `ICreditStore`, `INegotiationStore`, `IIdempotencyStore`, `IOutbox`, `IAuditLog` (solo agrega), `ITreasuryGateway`, `ITokenIssuer`. | SQL, EF Core. |
| `ProntoPago.Infrastructure` | EF Core con Npgsql (PostgreSQL), migraciones, SQL condicional, outbox, idempotencia, auditoría con triggers, `SimulatedTreasuryGateway`, JWT, semilla. | Reglas de negocio. |
| `ProntoPago.Api` | Controladores finos, autorización por rol, mapeo de excepciones a errores estables, `DisbursementWorker` registrado como servicio hospedado, OpenAPI, ganchos `/dev` solo en Development. | Cálculos de dinero. |

### 2.2 Datos

```mermaid
erDiagram
    PAYERS ||--o{ SUPPLIERS : "cupo compartido"
    SUPPLIERS ||--o{ INVOICES : "emite"
    SUPPLIERS ||--o{ NEGOTIATIONS : "negocia"
    NEGOTIATIONS ||--|{ NEGOTIATION_ITEMS : "contiene"
    INVOICES ||--o{ NEGOTIATION_ITEMS : "aparece en"
    NEGOTIATIONS ||--o{ AUDIT_LOG : "deja"
    NEGOTIATIONS ||--o{ OUTBOX : "genera"
    NEGOTIATIONS ||--o| TREASURY_PAYMENTS : "se paga con referencia"
    USERS }o--o| SUPPLIERS : "pertenece"
    USERS ||--o{ IDEMPOTENCY_KEYS : "llama con"
```

Tablas (detalle y restricciones en ADR-019, ADR-005, ADR-006, ADR-007, ADR-013):

| Tabla | Para qué | Restricción que importa |
|---|---|---|
| `payers` | Cupo del pagador P-001: límite, reservado, utilizado. | `CHECK (reserved_cents >= 0 AND used_cents >= 0 AND reserved_cents + used_cents <= limit_cents)`. El cupo no puede quedar negativo ni por un error de código. |
| `suppliers` | Proveedor, límite opcional, reservado y utilizado propios (SUP-21). | `CHECK (limit_cents IS NULL OR reserved_cents + used_cents <= limit_cents)`. |
| `users` | Usuarios de la semilla, rol, proveedor. Contraseña con hash PBKDF2. | `email` único. |
| `invoices` | Facturas y su estado (`AVAILABLE`, `RESERVED`, `NEGOTIATED`, `BLOCKED`). | Reserva por `UPDATE ... WHERE status = 'AVAILABLE'`. |
| `negotiations` | Cotización y negociación. Estado, versión, vigencia, totales congelados, referencia de pago, ciclo. | Transición por `UPDATE ... WHERE status = @esperado`. |
| `negotiation_items` | Valores congelados por factura (plazo, tasa, descuento, comisión, neto). | Índice único parcial sobre `invoice_id` donde `is_active` es verdadero: una factura no está en dos negociaciones activas. Simular inserta con `is_active = false` (dos `QUOTED` pueden coexistir); confirmar lo pone en `true` (ADR-005, ADR-019). |
| `audit_log` | Registro inmutable de cambios de estado, movimientos de cupo, intentos de pago, ambigüedad. | Solo inserción. Triggers `BEFORE UPDATE OR DELETE` y `BEFORE TRUNCATE` (PostgreSQL, migración `AuditImmutability`) abortan con `RAISE EXCEPTION`. |
| `idempotency_keys` | Clave, llamador, hash, estado, respuesta guardada, expiración. | Único en (`caller_id`, `key`). |
| `outbox` | Mensajes de desembolso pendientes, con arrendamiento. | Se escribe en la misma transacción que confirma. |
| `treasury_payments` | Registro propio de la tesorería: pagos realmente ejecutados. | `reference` única: nunca dos pagos con la misma referencia. |
| `treasury_attempts` | Contador de fallas por referencia para el modo `TRANSIENT_ERROR`. | Sobrevive a reinicios. |
| `dev_settings` | Reloj y modo de tesorería fijados por los ganchos `/dev`. Solo se lee en Development. | Visible a todas las instancias y al trabajador (ADR-004 punto 10). |

Dinero: columnas `bigint` en centavos (`*_cents`). El dominio usa `decimal`; un conversor de EF Core pasa de `decimal` a centavos sin pérdida. La API expone montos como texto decimal con dos decimales (`"10000.00"`). Los instantes son `bigint` en milisegundos UTC, así las comparaciones SQL son exactas (ADR-003, ADR-004).

### 2.3 Estados de la negociación

```mermaid
stateDiagram-v2
    [*] --> QUOTED: Proveedor simula, sin reservar
    QUOTED --> CONFIRMED: Proveedor confirma, reserva atómica
    QUOTED --> EXPIRED: Sistema, barrido o primer acceso tras la vigencia
    CONFIRMED --> DISBURSING: Sistema, el trabajador toma el mensaje
    CONFIRMED --> CANCELLED: Proveedor cancela
    DISBURSING --> DISBURSED: Tesorería confirma
    DISBURSING --> DISBURSEMENT_FAILED: Reintentos agotados o rechazo definitivo
    DISBURSEMENT_FAILED --> DISBURSING: Operador reintenta, nuevo ciclo
    DISBURSEMENT_FAILED --> CLOSED: Operador cierra, solo si el pago no se aplicó
    EXPIRED --> [*]
    CANCELLED --> [*]
    DISBURSED --> [*]
    CLOSED --> [*]
```

Efectos (RN-14): `CONFIRMED`, `DISBURSING` y `DISBURSEMENT_FAILED` mantienen cupo y facturas reservados. `DISBURSED` pasa el cupo a utilizado y las facturas a `NEGOTIATED`. `CANCELLED`, `CLOSED` y `EXPIRED` liberan todo (en `EXPIRED` no había nada reservado). Cada transición es un `UPDATE` condicional sobre el estado esperado y escribe su fila de auditoría en la misma transacción.

### 2.4 Secuencia del proveedor (SUPPLIER)

```mermaid
sequenceDiagram
    actor P as Proveedor
    participant UI as Frontend
    participant API as API
    participant DB as PostgreSQL
    P->>UI: Ingresa con correo y contraseña
    UI->>API: POST /auth/login
    API->>DB: Busca usuario y verifica el hash
    API-->>UI: JWT con rol y proveedor
    UI->>API: GET /invoices y GET /credit
    API->>DB: Facturas del proveedor del token
    API-->>UI: Facturas con elegibilidad, motivo y cupo visible
    P->>UI: Elige facturas elegibles y pulsa Simular
    UI->>API: POST /negotiations/simulate con solo invoiceIds y Idempotency-Key
    API->>DB: Una transacción, crea la negociación QUOTED, no reserva nada
    API-->>UI: 201 con desglose, totales, fecha valor y expiresAt
    P->>UI: Pulsa Confirmar, el botón queda deshabilitado
    UI->>API: POST /negotiations/id/confirm con la misma Idempotency-Key en cada reintento
    API->>DB: Una transacción, revalida, reserva facturas y cupos, CONFIRMED, audita, escribe outbox
    API-->>UI: 200 CONFIRMED sin esperar el desembolso
    loop Hasta un estado final, cada 5 s como máximo
        UI->>API: GET /negotiations/id
        API-->>UI: Estado y línea de tiempo
    end
    opt Antes de que el trabajador la tome
        P->>UI: Cancelar
        UI->>API: POST /negotiations/id/cancel con Idempotency-Key
        API->>DB: CONFIRMED a CANCELLED, libera cupo y facturas
        API-->>UI: 200 CANCELLED
    end
```

### 2.5 Secuencia del operador (OPERATOR)

```mermaid
sequenceDiagram
    actor O as Operador
    participant API as API
    participant T as Tesorería simulada
    participant DB as PostgreSQL
    participant W as Trabajador
    O->>API: GET /negotiations con status igual a DISBURSEMENT_FAILED
    API->>DB: Todas las negociaciones con ese estado, paginadas
    API-->>O: Lista con marca de pago sin confirmar
    alt Reintentar
        O->>API: POST /negotiations/id/retry con Idempotency-Key
        API->>DB: Una transacción, FAILED a DISBURSING, ciclo + 1, nuevo mensaje en outbox
        API-->>O: 200 DISBURSING
        W->>DB: Toma el mensaje con arrendamiento
        W->>T: Consulta el estado por la referencia y luego paga si no existe
    else Cerrar
        O->>API: POST /negotiations/id/close con Idempotency-Key
        API->>T: Consulta el estado por la referencia
        alt Tesorería dice que no se ejecutó
            API->>DB: Una transacción, FAILED a CLOSED, libera cupo y facturas
            API-->>O: 200 CLOSED
        else Se ejecutó o no responde
            API-->>O: 409 TRANSITION_NOT_ALLOWED, razón de pago aplicado o sin confirmar
        end
    end
    opt Asignar límite a un proveedor, RF-X1
        O->>API: PUT /suppliers/id/credit-limit con Idempotency-Key
        API->>DB: UPDATE condicional, el límite no puede ser menor que reservado + utilizado, audita
        API-->>O: 200 con el cupo del proveedor
    end
```

### 2.6 Secuencia del sistema y la tesorería (desembolso, ambigüedad, reinicio)

```mermaid
sequenceDiagram
    participant W as DisbursementWorker
    participant DB as PostgreSQL
    participant T as Tesorería simulada
    loop Sondeo, cada segundo
        W->>DB: Toma un mensaje, UPDATE condicional del arrendamiento
        alt Negociación ya no está CONFIRMED ni DISBURSING
            W->>DB: Marca el mensaje como hecho, sin cambios de estado ni pago
        else Procesa
            W->>DB: CONFIRMED a DISBURSING condicional, audita
            W->>T: Consultar estado por referencia PAY-id
            alt Ya figura pagado
                T-->>W: PAGADO
                W->>DB: Resuelve, DISBURSED, reservado pasa a utilizado
            else No figura
                T-->>W: NO_EXISTE
                W->>T: Pagar con la referencia y el neto
                alt OK
                    T-->>W: Pagado
                    W->>DB: DISBURSED, cupo utilizado, facturas NEGOTIATED
                else Error temporal
                    T-->>W: Error temporal
                    W->>DB: Audita el intento, available_at con espera creciente 1 s 2 s 4 s
                else Sin respuesta
                    T--xW: Timeout
                    W->>DB: Audita AMBIGUITY_DETECTED
                    W->>T: Consultar estado por referencia
                    alt Figura pagado
                        T-->>W: PAGADO
                        W->>DB: Audita AMBIGUITY_RESOLVED y pasa a DISBURSED
                    else Sigue sin respuesta
                        W->>DB: Cuenta el intento, el siguiente consulta primero
                    end
                else Rechazo definitivo
                    T-->>W: Rechazado
                    W->>DB: DISBURSEMENT_FAILED sin más intentos
                end
            end
        end
    end
    Note over W,DB: Tres intentos sin éxito, DISBURSEMENT_FAILED con cupo y facturas reservados. Si el último resultado fue desconocido queda marcado pago sin confirmar
    Note over W,DB: Reinicio, el arrendamiento vence y otra vuelta del trabajador retoma el mensaje y consulta primero la referencia
```

### 2.7 Idempotencia de una escritura

```mermaid
sequenceDiagram
    participant C as Cliente
    participant M as Filtro de idempotencia
    participant DB as PostgreSQL
    participant U as Caso de uso
    C->>M: POST con Idempotency-Key K
    alt Sin cabecera
        M-->>C: 400 IDEMPOTENCY_KEY_REQUIRED
    else Con cabecera
        M->>DB: INSERT IN_PROGRESS con unicidad en caller_id y K
        alt Insert nuevo
            M->>U: Ejecuta, los efectos y la respuesta guardada van en el mismo COMMIT
            U->>DB: Efectos y COMPLETED con la respuesta
            M-->>C: Respuesta
        else Ya existe
            M->>DB: Lee la fila
            alt Hash distinto
                M-->>C: 422 IDEMPOTENCY_KEY_REUSED
            else COMPLETED
                M-->>C: La misma respuesta guardada, cabecera Idempotent-Replayed true
            else IN_PROGRESS
                M->>DB: Espera acotada, hasta 5 s, a que pase a COMPLETED
                M-->>C: La respuesta guardada o 409 REQUEST_IN_PROGRESS
            end
        end
    end
```

### 2.8 Expiración de `QUOTED` a `EXPIRED`

Quien la escribe es el sistema, por dos caminos que producen el mismo resultado (ADR-011):

1. **Barrido**: el mismo `BackgroundService` ejecuta cada 30 s `UPDATE negotiations SET status = 'EXPIRED' WHERE status = 'QUOTED' AND expires_at <= @ahora`, y audita cada fila con actor `SYSTEM`.
2. **Primer acceso**: leer o confirmar una `QUOTED` vencida hace la misma transición condicional antes de responder. Así el resultado no depende de que el barrido haya corrido.

Confirmar una vencida devuelve `QUOTE_EXPIRED` sin tocar cupo ni facturas.

### 2.9 Contenedores locales (ADR-019)

```mermaid
flowchart LR
    B["Navegador"] -->|":4200"| W["web (nginx, Angular)"]
    B -->|":5080"| A["api (.NET 8 + trabajador)"]
    A -->|"Npgsql, red de compose"| D[("db: postgres:16-alpine<br/>volumen prontopago-pgdata")]
    S["seed (perfil tools)"] --> D
```

`docker-compose.yml` en la raíz levanta `db`, `api` y `web`; `seed` corre bajo demanda con `docker compose run --rm seed`. La configuración sale de `.env` (plantilla `.env.example`, ignorado por git). `api` espera a que `db` pase su healthcheck `pg_isready`. Varias instancias de `api` pueden compartir `db`. Las pruebas de integración y de aceptación usan Testcontainers con la misma imagen de PostgreSQL (`postgres:16-alpine`), así que necesitan Docker.
## 3. Flujo síncrono y asíncrono

| Parte | Qué ocurre | Garantía |
|---|---|---|
| Síncrona | Login, listar, simular, confirmar, cancelar, consultar, reintentar, cerrar, asignar límite. Responde sin esperar al banco. | Cada escritura es una transacción. Confirmar responde `CONFIRMED` (RF-03). |
| Asíncrona | El trabajador consume el outbox, paga, resuelve lo ambiguo, expira cotizaciones. | Entrega al menos una vez. Consumidor idempotente por estado y referencia. |
| Vínculo | La fila de outbox se inserta en el mismo `COMMIT` que pasa la negociación a `CONFIRMED` (o `DISBURSING` en el reintento). | No hay negociación confirmada sin mensaje ni mensaje sin negociación. |

## 4. Reintentos, duplicados y ambigüedad

- **Reintentos de pago**: hasta 3 intentos por ciclo, esperas `1 s, 2 s, 4 s` configurables. El contador de intentos vive en la fila de outbox, no en memoria. La espera es una fecha `available_at`, no un `sleep`: un reinicio no la pierde.
- **Duplicados**: el consumidor lee el estado. Si la negociación ya no está en `CONFIRMED` ni `DISBURSING`, descarta el mensaje. Si lo está, igualmente consulta la referencia antes de pagar. La tesorería deduplica por referencia (`UNIQUE`).
- **Ambigüedad**: tras un timeout se registra `AMBIGUITY_DETECTED`, se consulta por referencia y se registra `AMBIGUITY_RESOLVED` con el resultado real. Si la consulta tampoco responde, el intento cuenta, y el siguiente vuelve a consultar antes de pagar.
- **Ciclo sin resultado conocido**: termina en `DISBURSEMENT_FAILED` con `paymentUnconfirmed = true`. El operador solo puede cerrar si la tesorería afirma que no pagó (SUP-13).

## 5. Fallas parciales

| # | Falla | Qué pasa | Cómo se recupera | Regla |
|---|---|---|---|---|
| 1 | Tesorería paga y la respuesta nunca llega (`TIMEOUT_AFTER_SUCCESS`) | Resultado desconocido. | Se registra la ambigüedad, se consulta por referencia, se ve el pago y se pasa a `DISBURSED`. Un solo pago en el registro. | RN-15, RN-17, ES-07 |
| 2 | Error temporal de tesorería | Intento fallido, nada pagado. | Reintento con espera creciente, hasta 3 por ciclo. Paga al tercero con `TRANSIENT_ERROR` de 2 fallas. | RN-16, ES-06 |
| 3 | Rechazo definitivo | Sin pago. | `DISBURSEMENT_FAILED` sin reintentos, cupo reservado. El operador cierra y todo se libera. | RN-16, ES-08 |
| 4 | El proceso se cae a mitad de un desembolso | Mensaje tomado y pago posiblemente hecho. | El arrendamiento vence, el trabajador retoma el mensaje y consulta primero la referencia. Estado y mensajes están en PostgreSQL, no en memoria. | RN-15, RN-17, RF-10 |
| 5 | El mismo mensaje de desembolso llega dos veces | Dos consumidores o dos vueltas. | El arrendamiento condicional deja pasar a uno. El otro ve un estado final o consulta la referencia: sin segundo pago ni cambio de estado. | RN-15, ES-09 |
| 6 | Solicitud HTTP repetida o 20 en paralelo | Riesgo de doble reserva. | La clave única en `idempotency_keys` deja pasar a una. Las demás reciben la misma respuesta o `REQUEST_IN_PROGRESS`. | RN-18, ES-03 |
| 7 | Dos proveedores confirman a la vez sobre el último cupo | Riesgo de cupo negativo. | El `UPDATE` condicional del cupo lo decide en la base. El segundo recibe `INSUFFICIENT_CREDIT`. El `CHECK` de la tabla es la última barrera. | RN-12, ES-05 |
| 8 | La respuesta de confirmar se pierde (corte de red tras el `COMMIT`) | El cliente no sabe si se confirmó. | Reintenta con la misma clave y recibe la respuesta guardada. Sin efectos nuevos. El frontend conserva la clave en `sessionStorage`. | RN-18, RF-F4 |
| 9 | El proceso se cae entre guardar la clave `IN_PROGRESS` y los efectos | Clave huérfana. | La clave tiene `locked_until`. Pasado ese plazo otra solicitud idéntica la toma con un `UPDATE` condicional. | RN-18 |
| 10 | Cotización vencida o cambio de día | Confirmar con datos viejos. | `QUOTE_EXPIRED` sin efectos. El barrido la deja en `EXPIRED`. | RN-10, ES-12 |
| 11 | Cancelar mientras el trabajador toma la negociación | Carrera entre dos transiciones. | Ambas son condicionales sobre `CONFIRMED`: gana la primera. La otra recibe `TRANSITION_NOT_ALLOWED` sin cambios. | RN-13, SUP-07 |
| 12 | Cerrar una negociación cuyo pago pudo aplicarse | Liberar cupo de un pago hecho. | El cierre consulta antes la referencia. Pagado o sin respuesta: se rechaza el cierre. | SUP-13 |

## 6. Seguridad y secretos

- JWT HS256 emitido por `POST /auth/login` (solo desarrollo, ADR-012). La clave de firma y la contraseña de la semilla vienen de variables de entorno (`PRONTOPAGO_JWT_SIGNING_KEY`, `PRONTOPAGO_SEED_PASSWORD`); `.env.example` solo lleva marcadores. Sin la variable, la aplicación no arranca.
- Rutas públicas: `GET /health`, `POST /auth/login` y la documentación (SUP-11). Todo lo demás exige JWT válido. Rol y proveedor salen de los claims.
- Aislamiento: toda consulta se filtra por `supplier_id` del token en el servidor. Un recurso ajeno responde exactamente igual que uno inexistente (`NOT_FOUND`, mismo cuerpo salvo `correlationId`), también dentro de un lote (SUP-04).
- Rutas de operador: un proveedor recibe `FORBIDDEN` antes de mirar el recurso, así que no filtra existencia.
- Token vencido o alterado: `UNAUTHENTICATED` sin detalle. La validez usa el reloj de negocio.
- Contraseñas con PBKDF2 (`PasswordHasher` de ASP.NET). Los logs nunca llevan tokens, contraseñas ni la clave.
- Ganchos `/dev/*`: solo existen con `ASPNETCORE_ENVIRONMENT=Development` **y** `Dev:EnableHooks=true`; si la bandera está activa en otro entorno la aplicación no arranca. Exigen rol `OPERATOR` y sus escrituras exigen `Idempotency-Key`. `POST /dev/reset` recrea el esquema de la base y no toca los triggers de auditoría (ADR-014).
- CORS: `Cors:AllowedOrigins` exacto (origen del `ng serve`), sin comodines ni credenciales (ADR-012 punto 10).
- Cuerpos estrictos: una propiedad desconocida (`amount`, `status`, `role`) da `VALIDATION_ERROR` (ADR-014 punto 3).
- Límites conocidos: sin limitación de intentos de login ni rotación de claves (mejoras en la sección 9).

## 7. Observabilidad, trazabilidad y escalabilidad (vista 1)

- **correlationId**: el middleware lo toma de `X-Correlation-Id` (si es válido) o lo genera. Se devuelve en la cabecera y en todo error, y entra al ámbito de logs (`ILogger.BeginScope`). Cada fila de auditoría y cada mensaje de outbox lo guardan; el trabajador lo reutiliza del mensaje.
- **Logs estructurados** con plantilla (`Negotiation {NegotiationId} moved {From} to {To}`), sin datos sensibles.
- **Auditoría** (RN-20): tabla solo de inserción; la línea de tiempo de RF-04 sale de ella.
- **Escalabilidad local**: correcto con varias instancias de la API sobre la misma base PostgreSQL porque decide el motor (ADR-005, ADR-019). Las transacciones son cortas y las condiciones van en el `UPDATE`. En la vista 2 el mismo motor pasa a Aurora PostgreSQL.

## 8. Vista 2: producción en AWS (solo diseño)

Nada de esto se implementa ni se necesita para ejecutar la solución.

```mermaid
flowchart TB
    U["Usuarios"] --> R53["Route 53"]
    R53 --> CF["CloudFront con WAF"]
    CF --> S3["S3 privado<br/>Angular estático"]
    CF --> ALB["Application Load Balancer<br/>HTTPS, ACM"]
    subgraph VPC["VPC, 2 zonas de disponibilidad"]
        subgraph PRIV["Subredes privadas"]
            API["ECS Fargate<br/>servicio api<br/>N tareas"]
            WRK["ECS Fargate<br/>servicio worker<br/>Worker:Enabled"]
            RDS[("Aurora PostgreSQL<br/>Multi-AZ<br/>negocio, auditoría, outbox")]
        end
        VPE["VPC endpoints<br/>S3, SQS, Secrets Manager, Logs"]
    end
    COG["Cognito<br/>usuarios y JWT"]
    SQS["SQS cola de desembolso<br/>más DLQ"]
    SM["Secrets Manager<br/>más KMS"]
    EB["EventBridge Scheduler<br/>expirar QUOTED, detectar atascos"]
    CW["CloudWatch Logs, métricas,<br/>alarmas y X-Ray"]
    TRE["Tesorería del banco<br/>sistema externo por PrivateLink o VPN"]
    ALB --> API
    CF -. "valida JWT contra JWKS" .- COG
    API --> RDS
    API -- "relé del outbox" --> SQS
    SQS --> WRK
    WRK --> RDS
    WRK --> TRE
    EB --> API
    API --> SM
    WRK --> SM
    API --> CW
    WRK --> CW
```

### 8.1 Servicios elegidos y por qué

| Servicio | Para qué | Por qué este y no otro |
|---|---|---|
| CloudFront + S3 + WAF | Entrega del Angular y filtro de tráfico. | Estático, barato, sin servidores. WAF corta abusos de login antes de la API. |
| ALB | Entrada HTTPS a la API. | La API ya valida JWT; API Gateway no agrega nada que se necesite. |
| ECS Fargate (misma imagen, dos servicios: `api` y `worker`) | Ejecutar el backend. | Sin administrar servidores. La misma imagen con `Worker:Enabled` activa o no el trabajador, así sigue siendo un solo desplegable y se escala cada parte por separado. |
| Aurora PostgreSQL (o RDS PostgreSQL) Multi-AZ | Datos transaccionales. | Las invariantes (`UPDATE` condicional, `CHECK`, índice único parcial) funcionan igual. Alta disponibilidad y varias instancias de escritura de la API. El trabajador usa `FOR UPDATE SKIP LOCKED` en el arrendamiento. |
| SQS + DLQ | Entregar mensajes de desembolso al trabajador. | Entrega al menos una vez, escalado de consumidores y cola de mensajes muertos. El outbox sigue siendo la fuente de verdad: un relé publica filas pendientes, y un duplicado no daña porque el consumidor es idempotente. |
| Cognito | Identidad en lugar del login de desarrollo. | Emite JWT estándar; la API solo cambia la fuente de claves (JWKS) y los claims se mapean a rol y proveedor. |
| Secrets Manager + KMS | Credenciales de base y claves. | Rotación y acceso por rol IAM, nada en variables del repositorio. |
| EventBridge Scheduler | Disparar el barrido de expiración y el detector de atascados. | Reemplaza el temporizador interno sin infraestructura nueva. |
| CloudWatch (Logs, Metrics, Alarms) y X-Ray | Observabilidad y trazabilidad. | El `correlationId` ya está en los logs; X-Ray enlaza solicitud, relé y trabajador. |
| VPC endpoints / PrivateLink | Tráfico privado a servicios y a la tesorería. | Sin salida a internet para datos de negocio. |

### 8.2 Servicios descartados y por qué

| Servicio | Razón |
|---|---|
| Lambda para API y worker | La reserva y el trabajador necesitan conexiones de base estables y procesos largos con arrendamiento. Habría que sumar RDS Proxy y se perdería simplicidad. |
| DynamoDB | Reserva de cupo más 50 facturas más auditoría exigen transacciones multifila con condiciones. SQL lo expresa con una transacción; DynamoDB tendría topes de ítems y un modelo más difícil de explicar. |
| Step Functions | La máquina de estados ya vive en el dominio y en la base. Duplicarla en otro motor crea dos fuentes de verdad. |
| EKS | Operar Kubernetes para un solo servicio no aporta. |
| MSK o Kinesis | Volumen bajo y sin necesidad de orden global ni reproducción de eventos. |
| API Gateway | La API ya autentica y autoriza; sumaría coste y otra capa. |
| ElastiCache | No hay lecturas calientes que lo justifiquen. La verdad está en la base. |
| SNS | No hay varios suscriptores. SQS cubre el único consumidor. |

### 8.3 Cómo cubre la vista 2 lo pedido por el enunciado

| Tema | Respuesta |
|---|---|
| Despliegue | Dos servicios ECS de la misma imagen detrás de ALB, base Multi-AZ, estáticos en S3. |
| Comunicación | Navegador a CloudFront y ALB. API a base. Relé de outbox a SQS. Trabajador a SQS, base y tesorería por PrivateLink. |
| Datos | Una base relacional. Auditoría solo inserción con permisos de base que niegan `UPDATE` y `DELETE` al rol de la aplicación. |
| Flujo síncrono y asíncrono | Igual que la vista 1; el outbox se publica a SQS en vez de ser leído directo por el trabajador. |
| Reintentos y duplicados | Reintento con espera creciente en el trabajador, DLQ tras agotar la recepción de SQS, consumidor idempotente por estado y referencia. |
| Fallas parciales | La tabla de la sección 5 aplica igual. La DLQ y una alarma cubren el relé o el trabajador caídos. |
| Seguridad y secretos | Cognito, WAF, subredes privadas, roles IAM mínimos, Secrets Manager, KMS, TLS en el borde. |
| Observabilidad | Logs con `correlationId`, métricas (mensajes pendientes, edad del mensaje más viejo, negociaciones en `DISBURSING` más de N minutos, `DISBURSEMENT_FAILED`), alarmas, trazas. |
| Escalabilidad | Tareas `api` por CPU y solicitudes, tareas `worker` por profundidad de cola. El cupo se decide en una fila con `UPDATE` condicional: es un punto caliente por pagador, aceptable para el volumen del caso y medible. |
| Trazabilidad | `correlationId` de extremo a extremo y auditoría inmutable. |

## 9. Riesgos y mejoras para producción

| Riesgo o límite en esta entrega | Mejora |
|---|---|
| El pagador P-001 es una fila caliente: las confirmaciones se serializan en su `UPDATE`. | Aceptable para este caso; en producción, cupos fragmentados o colas por pagador. |
| La fila del pagador es un punto caliente de escritura. | Medir. Si molesta, dividir el cupo en tramos o reservar por lotes. |
| Sin limitación de intentos de login. | WAF y bloqueo progresivo. |
| Login de desarrollo con claves simétricas. | Cognito con claves asimétricas y rotación. |
| El barrido de expiración es un temporizador interno. | EventBridge Scheduler. |
| Sin detector de negociaciones atascadas en `DISBURSING` (opcional). | Consulta periódica y alarma. |
| La tesorería simulada comparte base con el negocio. | En producción es externa y la referencia sigue siendo la llave. |
| `GET /invoices` pagina y filtra desde ADR-022 (20 por defecto; 13 facturas en la semilla). Antes: sin paginación (13 facturas en la semilla). | Paginar si crece. |
| La línea de tiempo no pagina. | Paginar si una negociación llega a cientos de eventos. |
