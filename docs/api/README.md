# Contratos de la API: cómo leerlos

- Ítem: P2-ARCH. Borrador para la puerta G2. Tras la aprobación, los contratos se congelan: un cambio es un ítem de cambio aprobado por Conductor y por el usuario.
- Archivos: `openapi.yaml` (OpenAPI 3.0.3, fuente única), `errors.md` (códigos y formato de error), este archivo (convenciones, ejemplos y reproducción de escenarios).
- Decisiones detrás: `docs/architecture-decisions.md` (ADR-003, 004, 006, 012, 014, 020).
- Ítem API-ENV-ARCH: ADR-020 cambia la forma de toda respuesta de éxito (sobre `{ data, meta }`). Los ejemplos de esta guía ya lo usan.

## 1. Convenciones

| Tema | Regla |
|---|---|
| Base | `/api/v1`. Fuera del prefijo: `GET /health`, `GET /openapi/v1.json`, `GET /docs`. En los ejemplos, `{base}` es `http://localhost:5080` (el puerto se fija en la configuración). |
| Autenticación | `Authorization: Bearer <JWT>`. Públicas solo: salud, `POST /api/v1/auth/login`, `GET /api/v1/auth/demo-users` (solo Development) y la documentación (SUP-11). |
| Roles | `SUPPLIER` y `OPERATOR`. El rol y el proveedor salen del token. Ningún cuerpo ni ruta los acepta. |
| Cabeceras | `Idempotency-Key` (obligatoria en escrituras de negocio), `X-Correlation-Id` (opcional al enviar, siempre en la respuesta), `Idempotent-Replayed: true` (respuesta guardada), `Retry-After` (solo `REQUEST_IN_PROGRESS`). |
| Montos | Texto decimal con dos decimales: `"2500.50"`. Nunca `number`. El frontend solo los formatea. |
| Tasas | Texto decimal con cuatro decimales en fracción: `"0.1050"` es 10,50 %. |
| Fechas | De negocio `YYYY-MM-DD` (`valueDate`, `dueDate`). Instantes en ISO 8601 con desfase: `2026-03-02T10:00:00-05:00`. |
| Ids | Facturas `INV-001`. Proveedores `S-001`. Negociaciones: UUID. |
| Entrada del cliente | Solo ids de facturas (simular) y, para el operador, el límite de un proveedor (RF-X1, excepción administrativa de solo `OPERATOR`, ADR-012). Los cuerpos rechazan propiedades desconocidas con `VALIDATION_ERROR`. |
| CORS | `Cors:AllowedOrigins` por configuración (por defecto `http://localhost:4200`). Cabeceras permitidas `Authorization`, `Content-Type`, `Idempotency-Key`, `X-Correlation-Id`. Expuestas `X-Correlation-Id`, `Idempotent-Replayed`, `Retry-After`. |
| Sobre de éxito | Todo éxito con cuerpo es `{ "data": T, "meta": { "correlationId" } }` (ADR-020). Listas sin paginar: `data` es un arreglo. 204 sin cuerpo. Los errores no se envuelven. Fuera del sobre: `/openapi/v1.json` y `/docs`. |
| Paginación | `?page=1&pageSize=20` (`pageSize` de 1 a 100). Respuesta `{ "data": [...], "meta": { "correlationId", "page", "pageSize", "totalItems", "totalPages" } }`. Orden fijo: creación descendente, desempate por id. |
| Errores | Formato estable de `errors.md`. 11 tipos más `INTERNAL_ERROR`. |
| Rutas `/dev` | Solo existen con `ASPNETCORE_ENVIRONMENT=Development` **y** `Dev:EnableHooks=true`. Exigen `OPERATOR`. Sus escrituras (`PUT clock`, `PUT treasury`, `POST republish-disbursement`, `POST reset`) exigen `Idempotency-Key`. Si no se cumplen las dos condiciones devuelven 404 (y con la bandera activa en otro entorno la API no arranca). |

## 2. Mapa de capacidades a rutas

| Capacidad | Ruta | Rol |
|---|---|---|
| Cambiar rol activo (ADR-021) | `POST /api/v1/auth/switch-role` | cualquier rol con JWT |
| Cuentas de demostración (ADR-021) | `GET /api/v1/auth/demo-users` | público, solo Development |
| Cambiar rol activo (ADR-021) | `POST /api/v1/auth/switch-role` | cualquier rol con JWT |
| Cuentas de demostración (ADR-021) | `GET /api/v1/auth/demo-users` | público, solo Development |
| Ingreso (RF-F1) | `POST /api/v1/auth/login` | público |
| Facturas con elegibilidad (RF-01) | `GET /api/v1/invoices` | SUPPLIER |
| Simular (RF-02) | `POST /api/v1/negotiations/simulate` | SUPPLIER |
| Confirmar (RF-03) | `POST /api/v1/negotiations/{id}/confirm` | SUPPLIER |
| Consultar con línea de tiempo (RF-04) | `GET /api/v1/negotiations/{id}` | SUPPLIER (suyas), OPERATOR |
| Listar (RF-05, RF-08) | `GET /api/v1/negotiations?status=&page=&pageSize=` | SUPPLIER (suyas), OPERATOR (todas) |
| Resumen de la selección de facturas (ADR-027, ADR-028) | `POST /api/v1/invoices/selection-summary` con `{ "invoiceIds": [...] }` (solo lectura, sin `Idempotency-Key`) | SUPPLIER |
| PDF de una negociación (ADR-025) | `GET /api/v1/negotiations/{id}/pdf` | SUPPLIER (suyas), OPERATOR |
| PDF del listado global, tope 100 (ADR-025) | `GET /api/v1/negotiations/pdf?status=` | SUPPLIER (suyas), OPERATOR (todas) |
| Cancelar (RF-06) | `POST /api/v1/negotiations/{id}/cancel` | SUPPLIER |
| Cupo (RF-07) | `GET /api/v1/credit` | SUPPLIER (vista propia), OPERATOR (completa) |
| Reintentar (RF-09) | `POST /api/v1/negotiations/{id}/retry` | OPERATOR |
| Cerrar (RF-09) | `POST /api/v1/negotiations/{id}/close` | OPERATOR |
| Asignar límite (RF-X1) | `PUT /api/v1/suppliers/{supplierId}/credit-limit` | OPERATOR |
| Documentación (RF-11) | `GET /openapi/v1.json`, `GET /docs` | público |
| Salud | `GET /health` | público |
| Desembolso asíncrono (RF-10) | Sin ruta: lo hace el trabajador. Se observa en la línea de tiempo de RF-04. | n/a |

## 3. Ejemplos

Ingreso:

```http
POST {base}/api/v1/auth/login
Content-Type: application/json

{ "email": "proveedor1@demo.test", "password": "<valor de PRONTOPAGO_SEED_PASSWORD>" }
```

```json
{
  "data": {
    "accessToken": "<jwt>",
    "tokenType": "Bearer",
    "expiresAt": "2026-03-02T11:00:00-05:00",
    "activeRole": "SUPPLIER",
    "roles": ["SUPPLIER"],
    "userId": "U-001",
    "supplierId": "S-001"
  },
  "meta": { "correlationId": "7d1f0c6e2a9b4e58" }
}
```

Simular (ES-01, lote INV-001, INV-002, INV-004; fecha valor 2026-03-02):

```http
POST {base}/api/v1/negotiations/simulate
Authorization: Bearer <jwt>
Idempotency-Key: simulate-es01-0001
Content-Type: application/json

{ "invoiceIds": ["INV-001", "INV-002", "INV-004"] }
```

```json
{
  "data":
  {
    "id": "3f9c2b7a-5d0e-4c11-9a52-1b7e6f0d8a44",
    "status": "QUOTED",
    "supplierId": "S-001",
    "valueDate": "2026-03-02",
    "createdAt": "2026-03-02T10:00:00-05:00",
    "expiresAt": "2026-03-02T10:15:00-05:00",
    "confirmedAt": null,
    "items": [
      { "invoiceId": "INV-001", "amount": "10000.00", "termDays": 45, "annualRate": "0.1050", "discount": "131.25", "commission": "50.00", "net": "9818.75" },
      { "invoiceId": "INV-002", "amount": "2500.50", "termDays": 30, "annualRate": "0.0900", "discount": "18.75", "commission": "12.50", "net": "2469.25" },
      { "invoiceId": "INV-004", "amount": "200.00", "termDays": 10, "annualRate": "0.0900", "discount": "0.50", "commission": "2.00", "net": "197.50" }
    ],
    "totals": { "amount": "12700.50", "discount": "150.50", "commission": "64.50", "net": "12485.50" },
    "paymentReference": null,
    "disbursementCycle": 0,
    "paymentUnconfirmed": false
  },
  "meta": { "correlationId": "7d1f0c6e2a9b4e58" }
}
```

Confirmar (sin cuerpo; la misma clave en cada reintento):

```http
POST {base}/api/v1/negotiations/3f9c2b7a-5d0e-4c11-9a52-1b7e6f0d8a44/confirm
Authorization: Bearer <jwt>
Idempotency-Key: confirm-es01-0001
```

Respuesta: el mismo sobre con la negociación en `data` y `status: "CONFIRMED"`, `paymentReference: "PAY-3f9c2b7a5d0e4c119a521b7e6f0d8a44"`, `disbursementCycle: 1`.

Consultar (`data` recortado a la línea de tiempo, ES-07; el sobre lleva además `meta`):

```json
{
  "status": "DISBURSED",
  "timeline": [
    { "sequence": 1, "type": "STATE_CHANGE", "fromStatus": null, "toStatus": "QUOTED", "actor": "SUPPLIER:S-001", "note": "Cotización creada" },
    { "sequence": 2, "type": "STATE_CHANGE", "fromStatus": "QUOTED", "toStatus": "CONFIRMED", "actor": "SUPPLIER:S-001", "note": "Confirmada" },
    { "sequence": 3, "type": "CREDIT_MOVEMENT", "creditScope": "PAYER", "creditMovement": "RESERVE", "amount": "12700.50", "actor": "SUPPLIER:S-001", "note": "Cupo reservado" },
    { "sequence": 4, "type": "STATE_CHANGE", "fromStatus": "CONFIRMED", "toStatus": "DISBURSING", "actor": "SYSTEM", "note": "Desembolso iniciado" },
    { "sequence": 5, "type": "PAYMENT_ATTEMPT", "attempt": 1, "outcome": "TIMEOUT", "actor": "SYSTEM", "note": "Tesorería no respondió" },
    { "sequence": 6, "type": "AMBIGUITY_DETECTED", "actor": "SYSTEM", "note": "Resultado desconocido. Se consultará la referencia" },
    { "sequence": 7, "type": "AMBIGUITY_RESOLVED", "outcome": "PAID", "actor": "SYSTEM", "note": "Tesorería informa pago ejecutado" },
    { "sequence": 8, "type": "STATE_CHANGE", "fromStatus": "DISBURSING", "toStatus": "DISBURSED", "actor": "SYSTEM", "note": "Pagado" }
  ]
}
```

(Cada evento real incluye también `occurredAt` y `correlationId`. `sequence` se numera sin huecos sobre los eventos visibles de la negociación, que son los mismos para el proveedor dueño y el operador.)

Cupo para `SUPPLIER` y para `OPERATOR` (contenido de `data`; el sobre es `{ "data": <vista>, "meta": { "correlationId" } }`):

```json
{ "view": "SUPPLIER", "payerLimit": "50000.00", "payerAvailable": "37299.50",
  "supplier": { "supplierId": "S-001", "name": "Proveedor Andino Demo S.A.", "limit": null, "reserved": "0.00", "used": "12700.50", "available": null } }
```

```json
{ "view": "OPERATOR",
  "payer": { "id": "P-001", "name": "Corporación Ancla Demo S.A.", "limit": "50000.00", "reserved": "0.00", "used": "12700.50", "available": "37299.50" },
  "suppliers": [
    { "supplierId": "S-001", "name": "Proveedor Andino Demo S.A.", "limit": null, "reserved": "0.00", "used": "12700.50", "available": null },
    { "supplierId": "S-002", "name": "Distribuciones Litoral Demo Cía. Ltda.", "limit": null, "reserved": "0.00", "used": "0.00", "available": null }
  ] }
```

Lista paginada (`GET /api/v1/negotiations?page=1&pageSize=20`):

```json
{
  "data": [
    { "id": "3f9c2b7a-5d0e-4c11-9a52-1b7e6f0d8a44", "status": "CONFIRMED", "supplierId": "S-001", "valueDate": "2026-03-02",
      "createdAt": "2026-03-02T10:00:00-05:00", "expiresAt": "2026-03-02T10:15:00-05:00", "invoiceCount": 3,
      "totals": { "amount": "12700.50", "discount": "150.50", "commission": "64.50", "net": "12485.50" }, "paymentUnconfirmed": false }
  ],
  "meta": { "correlationId": "7d1f0c6e2a9b4e58", "page": 1, "pageSize": 20, "totalItems": 1, "totalPages": 1 }
}
```

Lista paginada de facturas (`GET /api/v1/invoices?status=&page=&pageSize=`, ADR-022 y ADR-024; `status` recibe `displayStatus`): `{ "data": [ <Invoice>, ... ], "meta": { "correlationId": "...", "page": 1, "pageSize": 20, "totalItems": 13, "totalPages": 1, "valueDate": "2026-03-02" } }`.

Repetición idempotente (RN-18): el cuerpo guardado es el sobre completo y se devuelve igual, con `Idempotent-Replayed: true`. Su `meta.correlationId` es el de la solicitud original.

## 4. Reproducir los escenarios

Prerrequisitos: API en Development con `PRONTOPAGO_JWT_SIGNING_KEY` y `PRONTOPAGO_SEED_PASSWORD` definidos, base sembrada con el comando de semilla, `Worker:Enabled=true`. Para repetir un escenario sin reiniciar: `POST /api/v1/dev/reset` (recrea la base con el Anexo A y el reloj `2026-03-02T10:00:00-05:00`). Todas las escrituras de `/dev` llevan su propia `Idempotency-Key`. Todos los pasos empiezan con el reloj de referencia: `PUT /api/v1/dev/clock` con `{"mode":"Frozen","instant":"2026-03-02T10:00:00-05:00"}`.

| Escenario | Cómo se reproduce |
|---|---|
| ES-01 | `dev/treasury` en `OK`. Simular INV-001, INV-002 e INV-004, confirmar, consultar hasta `DISBURSED`. Comprobar con `GET /credit` y `GET /dev/treasury/payments` (una fila, 12485.50). |
| ES-02 | Como S-001, simular `INV-005`, `INV-010`, `INV-013`. Esperado: 422 con tres motivos y `GET /credit` sin cambios. |
| ES-03 | **Script en paralelo** (sección 5): simular una vez, y confirmar 2 veces en secuencia y 20 en paralelo con la misma clave. Comprobar una sola negociación (`GET /negotiations`) y reservado `10000.00` si el lote es solo INV-001. |
| ES-04 | Confirmar la cotización A con la clave K. Confirmar la cotización B con la misma K. Esperado: `IDEMPOTENCY_KEY_REUSED`. |
| ES-05 | **Script en paralelo** (sección 5): S-001 simula `INV-012` y S-002 simula `INV-011` (30000.00 cada una). Confirmar las dos a la vez con claves distintas. Esperado: una 200 y una 409 `INSUFFICIENT_CREDIT`. Repetir en bucle con `dev/reset`. |
| ES-06 | `PUT /dev/treasury` con `TRANSIENT_ERROR` y `transientFailures: 2`. Confirmar un lote válido. La línea de tiempo muestra dos intentos fallidos y el pago al tercero. |
| ES-07 | `PUT /dev/treasury` con `TIMEOUT_AFTER_SUCCESS`. Línea de tiempo con `AMBIGUITY_DETECTED` y `AMBIGUITY_RESOLVED`. Una sola fila en `dev/treasury/payments`. |
| ES-08 | `PUT /dev/treasury` con `PERMANENT_REJECTION`. Estado `DISBURSEMENT_FAILED` con cupo reservado. Como operador, `POST .../close`: `CLOSED`, cupo liberado. Cero pagos. |
| ES-09 | Con la negociación ya `DISBURSED` o en curso, `POST /dev/negotiations/{id}/republish-disbursement`. Esperado: sin segundo pago ni cambio de estado. Para observar un duplicado antes del pago, usar `Worker:InitialDelaySeconds` de unos segundos y publicar de nuevo durante la espera. |
| ES-10 | (a) Cancelar una `DISBURSED`. (b) Como operador, reintentar una `CONFIRMED` o `DISBURSED`. (c) Con token `SUPPLIER`, `POST .../retry`. Esperado: 409 `CANCEL`, 409 `RETRY` y 403. Sin cambios. |
| ES-11 | (a) S-001 consulta una negociación de S-002 y un UUID inexistente: respuestas idénticas. (b) `PUT /dev/clock` con el reloj dos horas adelante y repetir con el token anterior. (c) Modificar un carácter del token. Esperado: 404 idéntico, 401 y 401. |
| ES-12 | Simular. `PUT /dev/clock` con el reloj 16 minutos después (o al día siguiente). Confirmar. Esperado: 409 `QUOTE_EXPIRED` y reservado sin cambios. |

Notas:

- ES-03 y ES-05 **no** se pueden reproducir con un `.http` secuencial: ese formato envía una solicitud a la vez y no ejercita la concurrencia. Se usan los scripts de la sección 5. El `.http` de `docs/requests/` cubre los pasos de preparación y los escenarios secuenciales.
- Cambiar el reloj afecta la validez del JWT. Después de mover el reloj hacia adelante hay que volver a ingresar, o volver a fijar el reloj de referencia con un token de operador nuevo.
- El modo de tesorería aplica a los pagos que se hagan después del cambio. Se fija antes de confirmar.

## 5. Scripts de concurrencia

Requieren PowerShell 7 o superior (`ForEach-Object -Parallel`) o bash con `curl` y `xargs`. `$token` es el JWT de un proveedor y `$negId` el id de una cotización ya simulada. Cada `-Parallel` abre un hilo distinto, así que las solicitudes se solapan de verdad.

ES-03: 20 confirmaciones paralelas con la misma clave (PowerShell 7):

```powershell
$base  = 'http://localhost:5080'
$negId = '<id de la cotizacion QUOTED>'
$key   = 'confirm-es03-' + [guid]::NewGuid().ToString('N')
1..20 | ForEach-Object -ThrottleLimit 20 -Parallel {
  $r = Invoke-WebRequest -SkipHttpErrorCheck -Method Post `
        -Uri "$using:base/api/v1/negotiations/$using:negId/confirm" `
        -Headers @{ Authorization = "Bearer $using:token"; 'Idempotency-Key' = $using:key }
  "{0} {1}" -f $r.StatusCode, ($r.Headers['Idempotent-Replayed'] -join '')
} | Group-Object | Select-Object Count, Name
```

Esperado: respuestas 200 (una original y las repetidas con `Idempotent-Replayed: true`) y, como máximo, algunas 409 `REQUEST_IN_PROGRESS`. Luego `GET /negotiations` debe mostrar una sola negociación y `GET /credit` un reservado igual al valor del lote.

ES-03 con curl (bash):

```bash
seq 1 20 | xargs -P 20 -I{} curl -s -o /dev/null -w "%{http_code}\n" -X POST \
  -H "Authorization: Bearer $TOKEN" -H "Idempotency-Key: confirm-es03-fixed-key" \
  "$BASE/api/v1/negotiations/$NEG_ID/confirm" | sort | uniq -c
```

ES-05: dos proveedores a la vez (PowerShell 7):

```powershell
$jobs = @(
  @{ Token = $tokenS1; Neg = $negS1; Key = 'confirm-es05-s1-' + [guid]::NewGuid().ToString('N') },
  @{ Token = $tokenS2; Neg = $negS2; Key = 'confirm-es05-s2-' + [guid]::NewGuid().ToString('N') }
)
$jobs | ForEach-Object -ThrottleLimit 2 -Parallel {
  $r = Invoke-WebRequest -SkipHttpErrorCheck -Method Post `
        -Uri "$using:base/api/v1/negotiations/$($_.Neg)/confirm" `
        -Headers @{ Authorization = "Bearer $($_.Token)"; 'Idempotency-Key' = $_.Key }
  "{0} {1}" -f $r.StatusCode, (($r.Content | ConvertFrom-Json).code)
}
```

Esperado: un `200 ` y un `409 INSUFFICIENT_CREDIT`. `GET /credit` como operador: reservado `30000.00`, disponible `20000.00`. Repetir en bucle (`POST /dev/reset`, volver a simular, confirmar) para descartar carreras.

## 6. Qué comprueba QA contra este contrato

- Que `GET /openapi/v1.json` de la API en Development coincide con `openapi.yaml` (rutas, métodos, esquemas, códigos). Las rutas `/dev` no aparecen fuera de Development.
- Que ningún esquema de solicitud acepta montos, tasas, estados, rol ni proveedor (la excepción única es `limit` en RF-X1).
- Que cada código de `errors.md` tiene una prueba y que un id ajeno responde idéntico a uno inexistente.

## 5. Estado visible, impacto en el cupo y login (ADR-024)

- `Invoice.displayStatus`: `NEGOTIATED`, `RESERVED`, `BLOCKED`, `PAST_DUE`, `ELIGIBLE` o `NOT_ELIGIBLE` (precedencia en ese orden). Lo calcula el servidor; el cliente no lo recalcula. `GET /invoices?status=PAST_DUE` no devuelve negociadas ni bloqueadas. El parámetro `eligible` se retiró.
- `Negotiation.creditImpact` (solo en `QUOTED`; en `simulate` y `GET /negotiations/{id}`). Es informativo; `confirm` revalida (RN-11). La tasa y el cupo se muestran en solo lectura: no se eligen.
- Login: `POST /auth/login` con `email` y `password`. Si `roles` trae más de uno, el cliente muestra un modal y llama a `POST /auth/switch-role`. Más de 5 intentos por minuto dan `429 TOO_MANY_ATTEMPTS` con `Retry-After`.

```json
{ "creditImpact": { "asOf": "2026-03-02T10:00:00-05:00", "toReserve": "12500.00",
  "payer": { "availableBefore": "50000.00", "availableAfter": "37500.00", "shortfall": "0.00" },
  "supplier": { "limit": "20000.00", "availableBefore": "20000.00", "availableAfter": "7500.00", "shortfall": "0.00" },
  "sufficient": true, "shortfall": "0.00" } }
```

Cupo que no alcanza (ADR-028): `availableAfter` sale en `"0.00"`, nunca negativo, y `shortfall` dice cuánto falta. El cliente muestra `shortfall` y no resta.

```json
{ "creditImpact": { "asOf": "2026-03-02T10:00:00-05:00", "toReserve": "12500.00",
  "payer": { "availableBefore": "9000.00", "availableAfter": "0.00", "shortfall": "3500.00" },
  "supplier": null, "sufficient": false, "shortfall": "3500.00" } }
```

## 9. Resumen de la selección por POST (ADR-028)

`POST /api/v1/invoices/selection-summary` reemplaza al `GET ...?ids=` de ADR-027 (el GET se eliminó).

```http
POST /api/v1/invoices/selection-summary
Authorization: Bearer <JWT de SUPPLIER>
Content-Type: application/json

{ "invoiceIds": ["INV-007", "INV-012"] }
```

- Es lectura: no reserva, no escribe y no lleva `Idempotency-Key`. Se puede repetir.
- De 1 a 50 ids sin repetidos. Vacío, más de 50, repetidos u otra propiedad dan `400 VALIDATION_ERROR`. Un id ajeno o inexistente da `404 NOT_FOUND` idéntico.
- La respuesta `{ data, meta }` no cambió, salvo `creditImpact` con `shortfall` (ver arriba).

## 7. Descarga en PDF (ADR-025)

- Dos lecturas, sin cuerpo y sin `Idempotency-Key`. El 200 es `application/pdf` (sin sobre `{ data, meta }`) con `Content-Disposition: attachment`, `Cache-Control: no-store` y `X-Correlation-Id`. Los errores son JSON estándar.
- Nombres: `negociacion-<id>.pdf` y `negociaciones-<filtro>-<yyyy-MM-dd>.pdf`.
- El listado acepta solo `status`. Más de 100 negociaciones dan `422 EXPORT_TOO_LARGE`.
- El cliente envía `Authorization`, así que descarga con `fetch` o `HttpClient` como blob, no con un enlace directo.

```http
GET /api/v1/negotiations/3f2b8c1e-6a4d-4c8e-9b1a-0d5e7f9a1b2c/pdf
Authorization: Bearer <token>

HTTP/1.1 200 OK
Content-Type: application/pdf
Content-Disposition: attachment; filename="negociacion-3f2b8c1e-6a4d-4c8e-9b1a-0d5e7f9a1b2c.pdf"
Cache-Control: no-store
X-Correlation-Id: 7d1f0c6e2a9b4e58
```

```http
GET /api/v1/negotiations/pdf?status=DISBURSED
```

Nombre de archivo de ese pedido: `negociaciones-disbursed-2026-03-02.pdf`.
