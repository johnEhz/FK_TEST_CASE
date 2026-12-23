# Guía de errores de la API

- Ítem: P2-ARCH. Borrador para la puerta G2. Complementa `docs/api/openapi.yaml`.
- Un único manejador global traduce las excepciones de dominio a este formato. Nunca se devuelve una traza de pila.

## 1. Formato estable

Todo error, sin excepción, tiene este cuerpo (`Content-Type: application/json`). **El error no se envuelve** en `{ data, meta }` (ADR-020): el sobre es solo para éxitos, y el `correlationId` del error va en el propio cuerpo.

```json
{
  "code": "INSUFFICIENT_CREDIT",
  "message": "El cupo disponible no alcanza para confirmar esta negociación.",
  "correlationId": "7d1f0c6e2a9b4e58",
  "fields": [],
  "invoices": [],
  "context": { "scope": "PAYER" }
}
```

| Campo | Tipo | Cuándo aparece |
|---|---|---|
| `code` | texto de la lista de la sección 2 | Siempre. Es el dato que usa el código cliente. |
| `message` | texto en español | Siempre. Para personas. No contiene datos de otros proveedores. |
| `correlationId` | texto | Siempre. Es el mismo de la cabecera `X-Correlation-Id` y de los logs. |
| `fields` | lista de `{ field, code, message }` | `VALIDATION_ERROR`. Un elemento por campo inválido. |
| `invoices` | lista de `{ invoiceId, code, message }` | `INVOICES_NOT_ELIGIBLE`. Cada factura enviada aparece al menos una vez, con **un elemento por motivo** (el mismo `invoiceId` se repite si incumple varias condiciones). Solo repite ids que el llamador envió. |
| `context` | mapa de texto a texto | Datos estables que distinguen casos: `scope`, `action`, `currentStatus`, `reason`. |

Las listas y el mapa se omiten cuando no aplican.

## 2. Tabla de códigos

Los 11 tipos que exige el enunciado (sección 4.1) más uno para lo inesperado.

| # | Código | HTTP | Cuándo ocurre | Escenario que lo prueba |
|---|---|---|---|---|
| 1 | `VALIDATION_ERROR` | 400 | Cuerpo mal formado o con propiedades desconocidas (por ejemplo `amount`, `rate`, `status`, `role`, `supplierId`; se rechazan salvo `role` en login y switch-role (ADR-021); con `JsonUnmappedMemberHandling.Disallow`), lote vacío o de más de 50 ids, id vacío, `page` o `pageSize` fuera de rango, clave con formato inválido, límite de proveedor menor que reservado + utilizado, `invoiceIds` vacío, con más de 50 elementos, con repetidos o con un elemento vacío en `POST /invoices/selection-summary` (ADR-027, ADR-028; mismo cuerpo estricto: otras propiedades también dan 400), modo de tesorería desconocido. | ES-02 (lote sin ids), AC de validación |
| 2 | `UNAUTHENTICATED` | 401 | Sin `Authorization`, token vencido, token alterado, firma o emisor inválidos, credencial de login incorrecta. Mismo cuerpo en todos los casos, sin pista de la causa. Lleva `WWW-Authenticate: Bearer`. | ES-11 (b) y (c) |
| 3 | `FORBIDDEN` | 403 | Token válido con un rol que no puede usar la ruta. Se decide antes de mirar el recurso, así que no revela si existe. | ES-10 (c) |
| 4 | `NOT_FOUND` | 404 | El recurso no existe **o** es de otro proveedor. Código, mensaje, forma y estado idénticos en ambos casos. También es el motivo por factura de un id ajeno o inexistente dentro de un lote. | ES-11 (a), ES-02 |
| 5 | `INVOICES_NOT_ELIGIBLE` | 422 | Al simular o al confirmar, una o más facturas no cumplen RN-08/RN-09. Rechazo total, con los motivos de cada factura en `invoices` (un elemento por motivo). No se crea ni reserva nada. | ES-02 |
| 6 | `INSUFFICIENT_CREDIT` | 409 | La reserva excede el disponible. `context.scope` indica `PAYER` (cupo del pagador) o `SUPPLIER` (límite del proveedor, SUP-21). Rollback total. | ES-05 |
| 7 | `QUOTE_EXPIRED` | 409 | Confirmar una cotización con `ahora >= expiresAt` (15 minutos o cambio de día, SUP-03). Sin efectos en cupo ni facturas. La negociación queda `EXPIRED`. Siempre da `QUOTE_EXPIRED`, esté la negociación aún en `QUOTED` o ya en `EXPIRED` por el barrido; nunca `TRANSITION_NOT_ALLOWED`. | ES-12 |
| 8 | `TRANSITION_NOT_ALLOWED` | 409 | La acción no está en la tabla RN-13 para el estado actual. `context.action` (`CONFIRM`, `CANCEL`, `RETRY`, `CLOSE`) y `context.currentStatus` distinguen los casos de ES-10. En el cierre, `context.reason` = `PAYMENT_APPLIED` o `PAYMENT_UNCONFIRMED` (SUP-13). Sin cambios. | ES-10 (a) y (b), ES-08 |
| 9 | `IDEMPOTENCY_KEY_REQUIRED` | 400 | Escritura sin cabecera `Idempotency-Key` o en blanco, incluidas las escrituras de `/dev`. Se evalúa antes que la validación del cuerpo: sin clave y con cuerpo inválido da este código. Sin efectos. | ES-03 (variante sin clave) |
| 10 | `IDEMPOTENCY_KEY_REUSED` | 422 | La misma clave del mismo llamador con otro método, ruta o cuerpo. Sin efectos. | ES-04 |
| 11 | `REQUEST_IN_PROGRESS` | 409 | La solicitud idéntica anterior sigue ejecutándose y no terminó dentro de la espera acotada (5 s). Lleva `Retry-After: 1`. Sin efectos. | ES-03 (paralelas) |
| 12 | `INTERNAL_ERROR` | 500 | Error inesperado. Mensaje genérico. El detalle queda solo en logs, con el `correlationId`. La clave de idempotencia se libera. | n/a |
| 13 | `ROLE_NOT_ASSIGNED` | 403 | Solo en `POST /auth/login` y `POST /auth/switch-role` (ADR-021): el usuario ya está autenticado y pide un `role` que no tiene. En login se evalúa **después** de verificar la credencial, así que no revela nada a quien no se autenticó. Distinto de `FORBIDDEN` (rol del token que no puede usar la ruta). No emite token. | ADR-021 |
| 14 | `TOO_MANY_ATTEMPTS` | 429 | Solo en `POST /auth/login` (ADR-024): más de 5 intentos por minuto desde la misma IP o para el mismo correo normalizado, exista o no la cuenta. Lleva `Retry-After` en segundos. Sin bloqueo permanente de la cuenta. Mismo formato que los demás, con `correlationId`. | ADR-024 (prueba de integración del ítem que lo implemente) |
| 15 | `EXPORT_TOO_LARGE` | 422 | Solo en `GET /negotiations/pdf` (ADR-025): el listado con los filtros dados tiene más de 100 negociaciones (`Pdf:MaxNegotiations`). No se genera ningún archivo. `context.limit` y `context.count` llevan el tope y el total. Con exactamente 100 responde 200. | Prueba de tope de ADR-025 (f); sin escenario ES propio |

### 2.1 Motivos por factura (`invoices[].code`)

| Código | Cuándo |
|---|---|
| `NOT_FOUND` | El id no existe o es de otro proveedor. Mismo texto en ambos casos. |
| `INVOICE_NOT_AVAILABLE` | Estado `BLOCKED` o `NEGOTIATED`. |
| `IN_ACTIVE_NEGOTIATION` | La factura está `RESERVED` por una negociación `CONFIRMED`, `DISBURSING` o `DISBURSEMENT_FAILED`. |
| `INVOICE_PAST_DUE` | El vencimiento es anterior a la fecha valor. Texto: "La factura ya venció." Se informa en lugar de `TERM_TOO_SHORT`. |
| `TERM_TOO_SHORT` | Plazo menor a 10 días (la factura no está vencida). |
| `TERM_TOO_LONG` | Plazo mayor a 120 días. |
| `AMOUNT_BELOW_MINIMUM` | Valor menor a 100,00. |
| `DUPLICATE_IN_BATCH` | El id aparece más de una vez en el lote (RN-09). |

Una factura puede tener más de un motivo y se informa **un elemento por motivo**, en este orden de precedencia: `NOT_FOUND`, `INVOICE_NOT_AVAILABLE`, `IN_ACTIVE_NEGOTIATION`, `INVOICE_PAST_DUE`, `TERM_TOO_SHORT`, `TERM_TOO_LONG`, `AMOUNT_BELOW_MINIMUM`, `DUPLICATE_IN_BATCH`. Un id `NOT_FOUND` no lleva más motivos (no se sabe nada de la factura). En `GET /invoices` los motivos salen en `ineligibleReasons` con los mismos códigos (menos `NOT_FOUND` y `DUPLICATE_IN_BATCH`).

## 3. Reglas de decisión (orden en que se evalúa una solicitud)

1. Correlación: se toma o se genera el `X-Correlation-Id`.
2. Autenticación: sin token válido, `UNAUTHENTICATED`.
3. Autorización por rol: `FORBIDDEN`. Se decide antes de mirar el recurso.
4. Presencia de la clave de idempotencia (solo escrituras): `IDEMPOTENCY_KEY_REQUIRED`.
5. Validación de la forma de la solicitud (incluye propiedades desconocidas y formato de la clave): `VALIDATION_ERROR`.
6. Registro de la clave: `IDEMPOTENCY_KEY_REUSED`, `REQUEST_IN_PROGRESS` o respuesta guardada.
7. Caso de uso: `NOT_FOUND`, `INVOICES_NOT_ELIGIBLE`, `QUOTE_EXPIRED`, `TRANSITION_NOT_ALLOWED`, `INSUFFICIENT_CREDIT`.

Una respuesta de negocio (409 o 422 de los pasos 5 y 6) se guarda con la clave y se repite igual con la misma clave y el mismo contenido. `VALIDATION_ERROR` e `INTERNAL_ERROR` liberan la clave.

## 4. Privacidad en los errores (SUP-04, ES-11)

- Un id de otro proveedor produce la misma respuesta que un id inexistente: mismo código, mensaje, forma y estado HTTP. Solo cambia `correlationId`.
- Los errores de un lote repiten únicamente los ids que envió el llamador.
- `FORBIDDEN` nunca incluye el id ni el estado del recurso.
- `UNAUTHENTICATED` no distingue vencido de alterado ni de ausente.
- El mensaje de `NOT_FOUND` no sugiere que el recurso exista ("no encontrada").

## 5. Ejemplos

`VALIDATION_ERROR` (HTTP 400):

```json
{
  "code": "VALIDATION_ERROR",
  "message": "La solicitud tiene datos inválidos.",
  "correlationId": "7d1f0c6e2a9b4e58",
  "fields": [
    { "field": "invoiceIds", "code": "OUT_OF_RANGE", "message": "Debe enviar entre 1 y 50 facturas." }
  ]
}
```

`INVOICES_NOT_ELIGIBLE` (HTTP 422, ES-02: plazo corto, id ajeno, factura bloqueada que además tiene plazo corto):

```json
{
  "code": "INVOICES_NOT_ELIGIBLE",
  "message": "Una o más facturas no son elegibles. No se creó ninguna negociación.",
  "correlationId": "7d1f0c6e2a9b4e58",
  "invoices": [
    { "invoiceId": "INV-005", "code": "TERM_TOO_SHORT", "message": "El plazo es menor a 10 días." },
    { "invoiceId": "INV-010", "code": "NOT_FOUND", "message": "La factura no fue encontrada." },
    { "invoiceId": "INV-013", "code": "INVOICE_NOT_AVAILABLE", "message": "La factura no está disponible." },
    { "invoiceId": "INV-013", "code": "TERM_TOO_SHORT", "message": "El plazo es menor a 10 días." }
  ]
}
```

`TRANSITION_NOT_ALLOWED` (HTTP 409, ES-10 a: cancelar una `DISBURSED`):

```json
{
  "code": "TRANSITION_NOT_ALLOWED",
  "message": "La acción no está permitida en el estado actual.",
  "correlationId": "7d1f0c6e2a9b4e58",
  "context": { "action": "CANCEL", "currentStatus": "DISBURSED" }
}
```

`TRANSITION_NOT_ALLOWED` en un cierre rechazado (HTTP 409, SUP-13):

```json
{
  "code": "TRANSITION_NOT_ALLOWED",
  "message": "No se puede cerrar: el pago pudo haberse ejecutado. Reintente el desembolso.",
  "correlationId": "7d1f0c6e2a9b4e58",
  "context": { "action": "CLOSE", "currentStatus": "DISBURSEMENT_FAILED", "reason": "PAYMENT_UNCONFIRMED" }
}
```

`IDEMPOTENCY_KEY_REUSED` (HTTP 422, ES-04):

```json
{
  "code": "IDEMPOTENCY_KEY_REUSED",
  "message": "La clave ya se usó con otro contenido.",
  "correlationId": "7d1f0c6e2a9b4e58"
}
```

## 6. Distinción de los tres casos de ES-10

| Caso | Código | HTTP | Distintivo |
|---|---|---|---|
| (a) Proveedor cancela una `DISBURSED` | `TRANSITION_NOT_ALLOWED` | 409 | `context.action` = `CANCEL`, `currentStatus` = `DISBURSED` |
| (b) Operador reintenta una que no falló | `TRANSITION_NOT_ALLOWED` | 409 | `context.action` = `RETRY`, `currentStatus` = estado real |
| (c) Proveedor llama una ruta de operador | `FORBIDDEN` | 403 | Código y estado HTTP distintos |

Se mantiene un solo código de transición (SUP-14) y los casos se distinguen por `context`. Si G2 prefiere códigos separados, el cambio es de contrato y se tramita como ítem de cambio.

## 7. Cambios de ADR-024

- Login: correo desconocido y contraseña incorrecta dan el mismo `UNAUTHENTICATED` (cuerpo y tiempo). `ROLE_NOT_ASSIGNED` solo aparece después de verificar la credencial y solo si el cliente envía `role`; la pantalla normal no lo envía.
- `GET /invoices?status=` acepta los valores de `displayStatus` (`NEGOTIATED`, `RESERVED`, `BLOCKED`, `PAST_DUE`, `ELIGIBLE`, `NOT_ELIGIBLE`). `AVAILABLE` o `eligible=` dan 400 `VALIDATION_ERROR` con el parámetro en `details`.
- `creditImpact` no agrega códigos: un cupo insuficiente se informa con `sufficient=false` y `shortfall > 0` al simular y como `INSUFFICIENT_CREDIT` solo al confirmar (RN-11). `availableAfter` nunca es negativo (ADR-028).

## 9. Cambios de ADR-028 (resumen de selección por POST)

- `POST /invoices/selection-summary` es una lectura: no devuelve `IDEMPOTENCY_KEY_REQUIRED` ni `IDEMPOTENCY_KEY_REUSED`, y ignora una `Idempotency-Key` enviada.
- Un id ajeno o inexistente da `NOT_FOUND` idéntico (ES-11). Vacío, más de 50, repetidos o propiedades extra dan `VALIDATION_ERROR`.

## 8. Cambios de ADR-025 (descarga en PDF)

- Las dos rutas PDF son lecturas: no llevan `Idempotency-Key` ni devuelven `IDEMPOTENCY_KEY_REQUIRED`.
- Los errores siempre son JSON con el formato de la secci'+[char]0xF3+'n 1 y `correlationId`, aunque la solicitud env'+[char]0xED+'e `Accept: application/pdf`. Solo el 200 es `application/pdf`.
- `GET /negotiations/{id}/pdf` con una negociaci'+[char]0xF3+'n ajena o inexistente da `NOT_FOUND` id'+[char]0xE9+'ntico (ES-11). Sin token: `UNAUTHENTICATED`.
- `GET /negotiations/pdf` con `page` o `pageSize` o un `status` desconocido da `VALIDATION_ERROR`. M'+[char]0xE1+'s de 100 negociaciones da `EXPORT_TOO_LARGE` (fila 15).
