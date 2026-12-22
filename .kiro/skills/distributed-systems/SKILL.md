---
name: distributed-systems
description: Patrones de consistencia para el pronto pago - idempotencia con Idempotency-Key incluso en solicitudes paralelas, reserva concurrente del cupo sin quedar negativo, transacciones todo o nada, entrega al menos una vez, outbox transaccional, reintentos con espera creciente, resultados ambiguos de tesoreria, recuperacion tras reinicio y prevencion de pagos duplicados. Usar al disenar, implementar, probar o revisar confirmacion, cancelacion, desembolso, worker asincrono o tesoreria simulada.
---

# distributed-systems

## Cuándo usar esta skill

- Diseño (ADR) o implementación de: confirmar, cancelar, cerrar, reintentar, el worker de
  desembolso, la tesorería simulada, la tabla de idempotencia o el outbox.
- Pruebas de ES-03, ES-04, ES-05, ES-06, ES-07, ES-08, ES-09 y de reinicio.
- Revisión de cualquier cambio que toque cupo, estados o pagos.

## 1. Idempotencia de escrituras (RN-18, ES-03, ES-04)

Tabla `idempotency_keys`: `key`, `scope` (identidad del llamador, p. ej. `sub` del JWT),
`request_hash`, `status` (`IN_PROGRESS` | `COMPLETED`), `response_status`,
`response_body`, `created_at`, `expires_at` (≥ 24 h). **Unicidad en (`scope`, `key`)**.

Algoritmo (middleware o filtro de las rutas de escritura):

1. Sin cabecera → error `IDEMPOTENCY_KEY_REQUIRED`. Nada más ocurre.
2. `request_hash` = SHA-256 de método + ruta + cuerpo canónico (JSON normalizado: claves
   ordenadas, sin espacios; listas de ids ordenadas si el orden no tiene significado).
3. **Insertar** la fila `IN_PROGRESS` (sin leer antes). La unicidad decide quién gana:
   - Insert OK → ejecutar el caso de uso; guardar respuesta y `COMPLETED`.
   - Violación de unicidad → leer la fila existente:
     - hash distinto → `IDEMPOTENCY_KEY_REUSED` (sin efectos).
     - `COMPLETED` y mismo hash → devolver la respuesta guardada, byte a byte en lo relevante.
     - `IN_PROGRESS` y mismo hash → `REQUEST_IN_PROGRESS` (409), sin efectos.
4. Si el caso de uso falla con error de negocio, guardar también esa respuesta (misma
   clave + mismo contenido devuelve el mismo error). Si falla por excepción inesperada,
   borrar o marcar la fila para permitir el reintento (decisión del ADR).
5. Guardar la respuesta **en la misma transacción** que los efectos del caso de uso cuando
   sea posible, para que no exista "efecto sin respuesta" ni "respuesta sin efecto".

Las 20 solicitudes paralelas de ES-03 deben producir: 1 negociación, 1 reserva, 1 fila de
auditoría de reserva, y 19 respuestas iguales o `REQUEST_IN_PROGRESS`.

## 2. Reserva concurrente del cupo (RN-11, RN-12, ES-05)

En **una transacción**:

1. Validar cotización vigente y que pertenece al proveedor.
2. Reservar facturas con escritura condicional:
   `UPDATE invoices SET status='RESERVED', negotiation_id=@n WHERE id IN (...) AND status='AVAILABLE' AND supplier_id=@s`
   y comprobar que las filas afectadas = número de facturas (si no, rollback y motivo por factura).
   Alternativa: restricción única de "factura en negociación activa".
3. Reservar cupo con escritura condicional:
   `UPDATE credit_lines SET reserved = reserved + @total WHERE payer_id=@p AND limit_amount - reserved - used >= @total`
   → 0 filas = `INSUFFICIENT_CREDIT`, rollback.
4. Insertar negociación `CONFIRMED`, movimientos de cupo y auditoría, y el mensaje de
   outbox de desembolso.
5. Commit.

Esto es correcto con varias instancias porque la decisión la toma la base de datos.
SQLite serializa escritores (correcto pero sin paralelismo real); PostgreSQL bloquea la
fila del cupo en el `UPDATE`. Lo que **no** es correcto: `SELECT` disponible, comparar en
C#, luego `UPDATE` sin condición; o un `lock` en memoria (no sirve con varias instancias).

## 3. Máquina de estados y transiciones condicionales (RN-13, RN-14)

- Toda transición en base de datos es `UPDATE negotiations SET status=@to, version=version+1 WHERE id=@id AND status=@from`.
  0 filas → `TRANSITION_NOT_ALLOWED` (o alguien ganó la carrera): no cambia nada.
- Efectos de RN-14 en la misma transacción:
  `DISBURSED` → cupo reservado pasa a utilizado; facturas a `NEGOTIATED`.
  `CANCELLED`/`CLOSED`/`EXPIRED` → se libera cupo reservado y facturas a `AVAILABLE`.
- Cada transición y movimiento de cupo inserta su fila de auditoría con `correlationId`.

## 4. Entrega al menos una vez y outbox

- Confirmar escribe un mensaje `DisbursementRequested(negotiationId)` en la tabla
  `outbox` **dentro de la misma transacción**. Así no hay negociación sin mensaje ni
  mensaje sin negociación.
- Un `BackgroundService` sondea mensajes pendientes, los toma con arrendamiento
  (`locked_until`, `attempts`) o `FOR UPDATE SKIP LOCKED` (PostgreSQL) y los procesa.
- El consumidor es **idempotente**: antes de actuar relee la negociación; si ya está en
  `DISBURSED`, `CLOSED` o en otro estado que no corresponde, marca el mensaje procesado
  sin efectos (ES-09). Un mensaje duplicado nunca paga dos veces.

## 5. Desembolso, reintentos y resultado desconocido (RN-15, RN-16, RN-17)

Referencia de pago **determinista** por negociación (p. ej. `PAY-{negotiationId}`), la
misma en todos los intentos, ciclos y reinicios. La tesorería simulada:

- `Pay(reference, amount)` y `GetStatus(reference)`.
- Registra en su tabla `treasury_payments` cada pago **realmente ejecutado**, con unicidad
  por referencia: pagar dos veces la misma referencia devuelve el pago existente.
- Modos por configuración: `OK`, `TRANSIENT_ERROR` (falla N veces), `TIMEOUT_AFTER_SUCCESS`
  (registra el pago y luego lanza timeout), `PERMANENT_REJECTION`.

Algoritmo del worker por ciclo (máximo 3 intentos, espera creciente configurable):

```
CONFIRMED → DISBURSING (transición condicional + auditoría)
para intento 1..3:
    si el intento anterior terminó en DESCONOCIDO:
        estado = tesoreria.GetStatus(ref)          // RN-17: averiguar antes de reintentar
        si PAID  → DISBURSED (registrar "ambigüedad resuelta por consulta"); fin
        si REJECTED → DISBURSEMENT_FAILED; fin
        si NOT_FOUND → continuar con Pay
    resultado = tesoreria.Pay(ref, neto)
    OK                → DISBURSED; fin
    RECHAZO DEFINITIVO → DISBURSEMENT_FAILED (sin reintento); fin
    ERROR TRANSITORIO → registrar intento; esperar backoff(intento)
    TIMEOUT           → registrar "resultado desconocido"; marcar DESCONOCIDO; esperar backoff
agotado → si quedó DESCONOCIDO consultar una última vez; si no se resuelve → DISBURSEMENT_FAILED con motivo
```

Cada intento, la ambigüedad y su resolución quedan en la línea de tiempo (ES-07).
El operador puede reintentar `DISBURSEMENT_FAILED → DISBURSING` (nuevo ciclo, **misma
referencia**) o cerrar `→ CLOSED` (libera todo).

## 6. Recuperación tras reinicio

- Todo estado vive en la base de datos: negociación, intentos, mensajes con arrendamiento.
- Al iniciar, el worker toma mensajes cuyo arrendamiento venció y negociaciones en
  `DISBURSING`; para ellas el **primer paso es `GetStatus(ref)`**, nunca `Pay` directo.
- La tesorería simulada persiste sus pagos, así que sobrevive al reinicio y la consulta
  dice la verdad.

## Errores que debe evitar

- Comprobar la clave de idempotencia con "leer y luego insertar" (carrera en paralelo).
- Reservar cupo con lectura previa sin condición en el `UPDATE`, o con `lock` en memoria.
- Publicar el mensaje de desembolso fuera de la transacción que confirma.
- Generar una referencia de pago nueva por intento: rompe la deduplicación.
- Reintentar `Pay` tras un timeout sin consultar antes (`TIMEOUT_AFTER_SUCCESS` pagaría dos veces).
- Reintentar un rechazo definitivo.
- Contar éxitos por respuestas HTTP en vez de por filas de `treasury_payments`.
- Esperas con `Thread.Sleep` o tiempos fijos no configurables en pruebas (usar el
  `TimeProvider` y valores cortos en configuración de prueba).
