# AI_USAGE: borrador del ítem BE-3

- **Ítem:** BE-3, confirmación atómica, máquina de estados, auditoría, cancelación, consultas y outbox; concurrencia ES-03 y ES-05.
- **Herramienta y modelo:** Kiro Crew, agente `kirocrew-worker` con el rol `pp-backend-engineer`. Modelo: selección automática del servidor (no se conoce el nombre exacto).
- **Rama:** `feature/backend-be-3` (sobre `feature/backend-be-2`).

## Prompt recibido (seed, anonimizado)

Despachado por la sesión Conductor: confirmar revalida y, en una transacción, reserva cupo con escritura condicional, reserva facturas (`is_active = 1`), crea la negociación, audita, escribe el outbox y guarda la respuesta idempotente; todo o nada con motivo por factura; una máquina de estados en el dominio con transiciones condicionales en la base; auditoría de solo inserción; cancelación RF-06; consultas RF-03..RF-05 y RF-08 con aislamiento por proveedor; pruebas de concurrencia ES-03 y ES-05 con SQLite real. Antes, la revisión REV-BE-2 pidió corregir la codificación (BOM y doble codificación), el comentario del middleware, `double` en pruebas y la verificación de filas de `CompleteAsync`.

## Resultado

- Dominio: `NegotiationStateMachine` (tabla RN-13, efectos RN-14) y `NegotiationErrors`.
- `EfNegotiationOperations`: confirmar, cancelar, vencimiento perezoso, detalle con línea de tiempo y listado paginado. Cada escritura empieza con un UPDATE condicional y comprueba las filas afectadas. Reintento de SQLITE_BUSY hasta 3 veces.
- Migración `Outbox` y mensaje `DISBURSE` con referencia de pago determinista `PAY-<id sin guiones>`.
- Rutas: `POST /negotiations/{id}/confirm`, `POST /negotiations/{id}/cancel`, `GET /negotiations/{id}`, `GET /negotiations`.
- Correcciones de REV-BE-2: UTF-8 sin BOM y texto sin doble codificación, comentario del middleware, `decimal` en pruebas, `CompleteAsync` falla si no actualiza la fila, `render` siempre se ejecuta.

## Verificación hecha por el agente

- `dotnet build backend/ProntoPago.sln --no-incremental` y `dotnet test backend/ProntoPago.sln` en serie (totales en el informe final).
- Las pruebas de concurrencia se repitieron tres veces seguidas sin fallos. ES-05 se repite cinco veces por ejecución con una base nueva cada vez.
- Se forzó una liberación inconsistente (cupo reservado en 0) y se comprobó el rollback completo.
- Revisión del diff en busca de secretos antes de cada commit.

## Decisión del candidato

(Lo escribe el candidato al consolidar en `AI_USAGE.md`.)
