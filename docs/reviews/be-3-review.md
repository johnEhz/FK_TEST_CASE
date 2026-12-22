# Revisión REV-BE-3: confirmación atómica, estados, auditoría y consultas

- Objeto: `feature/backend-be-3` @ `9d05e25` (BE-3 = `git diff fad40b3..9d05e25`, 54 archivos, +1472/-91; incluye los arreglos de be-2-review).
- Revisor: `pp-qa-security` (autor distinto: `pp-backend-engineer`). Revisión estática: no se compiló ni se ejecutó ninguna prueba (restricción de memoria del ítem).
- Fecha: 2026-12-21.
- Rutas citadas: `EfNegotiationOperations.cs` = `backend/src/ProntoPago.Infrastructure/Persistence/EfNegotiationOperations.cs` (en adelante `Ops`).

## Veredicto

**APROBADO CON CONDICIONES. Sin hallazgos bloqueantes ni altos.**

La confirmación cumple RN-11 y RN-12: cada escritura es condicional, la transacción empieza con una escritura y las filas afectadas se comprueban. Cupo, facturas, ítems activos, auditoría, outbox y respuesta idempotente se confirman o se revierten juntos. Los cinco arreglos de be-2-review están hechos. Quedan tres hallazgos medios, todos de evidencia de pruebas, no de código.

## Arreglos de be-2-review

| Id | Estado | Evidencia |
|---|---|---|
| M-01 / B-05 mojibake y BOM | **Resuelto** | Escaneo de bytes de los 84 archivos `.cs/.csproj/.json/.sln/.md/.http` de `backend/` y `docs/` en `9d05e25`: 0 con BOM, 0 con secuencias `Ã?`, `Â?`, `ǟ` o U+FFFD. Diff de `IdempotencyMiddleware.cs`, `BusinessController.cs`: tildes restauradas. Prueba nueva `TextAndScopeTests.cs:15-23` y `:25-47` (mensajes y `audit_log.note`). |
| M-02 comentario `shortcut` | **Resuelto** | `IdempotencyMiddleware.cs:12-18` ahora describe `IIdempotencyScope` y el respaldo del middleware. |
| B-01 `double` en pruebas | **Resuelto** | `git grep "\b(double\|float)\b"` en `backend/tests`: 0 resultados. Único `double` en `src`: `Ops:365` (`Math.Ceiling` de páginas, no es dinero). |
| B-02 `render` nulo | **Resuelto** | `SimulateService.cs` renderiza siempre; `NegotiationService.cs:66-73` renderiza antes de mirar `IsActive`. |
| B-03 `CompleteAsync` sin conteo | **Resuelto** | `EfIdempotencyStore.cs`: `TryCompleteAsync` devuelve `== 1` y el ámbito lanza si es falso (rollback). Prueba `TextAndScopeTests.cs:49-57`. |

## Hallazgos

### Altos / bloqueantes

Ninguno.

### Medios

**M-01. Falta la prueba de "cae el middleware tras el efecto" para confirmar y cancelar.**
- be-2-review M-02 pidió, para BE-3, "una prueba equivalente a `BusinessTests.cs:249`" (`Simulate_ResponseSavedInSameTransaction_SurvivesMiddlewareCompletionFailure`). `git grep MiddlewareCompletion 9d05e25 -- backend/tests` devuelve solo la de simular.
- El código es correcto: `NegotiationService.cs:19,26,66-73` llama a `CompleteAsync` dentro de `beforeCommit` (`Ops:152`, `:246`), antes de `CommitAsync`. Pero `Confirm_SameKeyTwice_ReplaysAndReservesOnce` (`NegotiationTests.cs:84-97`) pasa también si la respuesta se guardara solo al final del middleware. Nada impide que un cambio futuro reabra el riesgo A-01 de be-1-review (efecto aplicado, clave huérfana, segundo efecto) sin que una prueba falle.
- Recomendación: copiar el patrón de `BusinessTests.cs:249` (almacén del middleware que descarta `Complete`) para confirmar y para cancelar, y comprobar `COMPLETED:200` y repetición idéntica sin segundo cupo reservado.

**M-02. Las pruebas de concurrencia son de un solo proceso; ADR-001 y `architecture.md` exigen corrección con varias instancias.**
- `TestApp.cs` levanta una API en proceso sobre un archivo SQLite temporal; `NegotiationTests.cs:117-131,134-149,152-181,184-206` lanzan `Task.WhenAll` de solicitudes HTTP. Hay contención real entre conexiones del mismo pool (el trabajo corre en hilos distintos y la escritura se serializa en el bloqueo de escritura de SQLite), así que **no corren en serie**. Pero no hay dos procesos.
- Además, con SQLite el bloqueo de escritura único serializa a los escritores; una lectura-comparación-escritura **dentro de una transacción que empieza escribiendo** también pasaría estas pruebas. Estas pruebas demuestran el invariante (cupo no negativo, un solo ganador), no que se use la escritura condicional. Lo que sí lo demuestra es el `CHECK` de `payers` (`Initial.cs:21`) más el conteo de filas de `Ops:98-106`, que se ve en el código.
- Efecto: el requisito "correcto con varias instancias" queda sin evidencia ejecutable. En SQLite con WAL, `busy_timeout=5000` (`SqlitePragmaInterceptor.cs:11`) y primera sentencia de escritura (`Ops:60`, `:224`, `:294`), el diseño es correcto por lectura del código; falta la prueba.
- Recomendación: una prueba (puede ser del ítem de QA/aceptación) que lance dos procesos `dotnet` contra el mismo archivo, o dos `WebApplicationFactory` con la misma ruta de archivo y conexiones distintas, y repita ES-05. Si no se hace, documentarlo como "no verificado" en `docs/test-results.md`.

**M-03. ES-03 con muchas cotizaciones solo comprueba cotas, no el resultado exacto.**
- `NegotiationTests.cs:175`: `ok >= 1 && ok < quotes.Count` y `reserved <= 5000000`. No afirma cuántas debían ganar ni que el cupo quede aprovechado. Una implementación que rechazara de más (falsos `INSUFFICIENT_CREDIT` bajo `SQLITE_BUSY`) pasaría.
- Las invariantes que sí afirma son buenas (`:177-180`: reservado = suma de facturas reservadas = suma de proveedores = número de confirmadas = filas de outbox).
- Recomendación: calcular en la prueba el conjunto de ganadores posibles (suma ≤ 50.000,00) y afirmar que `reserved + min(valor de las rechazadas) > 50.000,00` (no quedó cupo útil sin usar).

### Bajos

**B-01. `SQLITE_BUSY` agotado responde 500 genérico.** `Ops:27-40` reintenta 3 veces (50 ms, 100 ms) y luego relanza `SqliteException`, que llega como `INTERNAL_ERROR`. Con `busy_timeout` de 5 s el caso es raro, pero un 503 con `Retry-After` indicaría al cliente que reintente con la misma clave. El middleware libera la clave en ese camino (`IdempotencyMiddleware.cs:184,189`), así que el reintento es seguro.

**B-02. Vencimiento forzado al confirmar sin reintento propio de error de dominio.** `Ops:171-176`: si `ExpireAsync` falla por `SQLITE_BUSY` agotado, el cliente recibe 500 en lugar de `QUOTE_EXPIRED` (ES-12). Recomendación: capturar y devolver `QuoteExpired` igualmente (el estado se corregirá en la próxima consulta).

**B-03. Las consultas (GET) escriben.** `Ops:327` y `:347` ejecutan `ExpireDueAsync` en `GetAsync` y `ListAsync`, con auditoría `SYSTEM`. Es correcto y atómico (`Ops:298` evita doble auditoría), pero un GET toma el bloqueo de escritura y no existe un vencedor de fondo: una cotización que nadie consulta sigue `QUOTED` en la base. No afecta cupo ni facturas (simular no reserva). Anotar como atajo con `// shortcut:` o dejar al detector de atascos opcional.

**B-04. El mensaje `DISBURSE` pendiente de una negociación cancelada se marca `DONE` (`Ops:238-239`), pero el consumidor de BE-4 debe seguir verificando el estado.** Si el trabajador ya tomó el mensaje con arrendamiento (`lease_owner`) antes de cancelar, el `UPDATE ... status = 'PENDING'` no lo toca. La transición `CONFIRMED→DISBURSING` condicional lo protege (RN-13), así que no es un defecto de BE-3. Se anota para el revisor de BE-4: el consumidor debe iniciar con el `UPDATE` condicional `CONFIRMED→DISBURSING` y abandonar si afecta 0 filas.

**B-05. Doble movimiento de auditoría de cupo aunque el proveedor no tenga límite propio.** `Ops:138-139` y `:242-243` escriben `PAYER` y `SUPPLIER` siempre. Con `limit_cents` nulo el movimiento de `SUPPLIER` es ruido para la línea de tiempo del operador. Sin efecto en integridad.

## Verificación por regla

| Regla | Resultado | Evidencia (archivo:línea) |
|---|---|---|
| RN-11 atomicidad | Cumple | `Ops:57` abre transacción; `:60-66` primera sentencia es el `UPDATE` condicional de estado, vigencia (`expires_at > now`) y fecha valor; `:81-85` reserva facturas con `status='AVAILABLE' AND amount_cents = cotizado`; `:98-102` cupo del pagador; `:109-112` cupo del proveedor; `:121-122` activa ítems; `:137-139` auditoría; `:142-145` outbox; `:152-153` respuesta idempotente y `CommitAsync`. Cualquier excepción sale sin `CommitAsync` y `await using` revierte. Se usan los valores de la cotización (`items` leídos de la base, `:73`), no se recalcula. |
| RN-12 cupo nunca negativo | Cumple | `Ops:98-102`: `UPDATE payers SET reserved = reserved + total WHERE limit - reserved - used >= total`, sin lectura previa, y se exige `== 1` (`:103`). Barrera extra: `CHECK (reserved >= 0 AND used >= 0 AND reserved + used <= limit)` (`Initial.cs:21,32-33`). Cupo = suma del **valor** (`:74`), no del neto; prueba `NegotiationTests.cs:73` (1.270.050 centavos). |
| RN-08 una negociación activa | Cumple | Reserva condicional por factura (`Ops:81-90`) y segunda barrera: índice único parcial `ux_negotiation_items_active_invoice ... WHERE is_active = 1` (`Quotes.cs`); la violación (código 19) se traduce a `INVOICES_NOT_ELIGIBLE` con `IN_ACTIVE_NEGOTIATION` (`Ops:128-134`). Prueba `NegotiationTests.cs:231-250`. |
| RN-09 todo o nada y motivo por factura | Cumple | Se recorren **todas** las facturas y se acumulan las fallidas (`Ops:78-95`); `NotEligibleAsync` (`:182-207`) devuelve un `InvoiceError` por factura y motivo con `Eligibility.Evaluate`; si no hay motivo, `NOT_AVAILABLE` con texto explícito. Rollback total probado en `:231-250` y `:253-270`. |
| RN-10 / ES-12 cotización vencida | Cumple | `expires_at > now` y `value_date = hoy` en la condición (`Ops:64-65`); `DiagnoseConfirmAsync` (`:157-180`) responde siempre `QUOTE_EXPIRED`, tanto si estaba `QUOTED` (la pasa a `EXPIRED`, `:173`) como si ya estaba `EXPIRED`; sin efectos de cupo (`NegotiationTests.cs:209-228`). |
| RN-13 una máquina de estados | Cumple | Tabla única `NegotiationStateMachine.cs:40-50` con las 8 transiciones de RN-13 y su actor. `Ops` toma `From/To` de `NegotiationStateMachine.For(...)` (`:51,218,289`) y los pone en `WHERE status = {From}`. `StateMachineTests` cubre las listadas y **todo par no listado**. Transición no permitida: 0 filas, rollback, `TRANSITION_NOT_ALLOWED` con `action` y `currentStatus` (`Ops:179,232`). |
| RN-14 efectos por estado | Cumple (BE-3) | Confirmar: facturas `RESERVED`, ítems activos, cupo reservado (`Ops:81-122`). Cancelar/expirar liberan: `ReleaseReservationAsync` (`:255-274`) restaura facturas, desactiva ítems y resta cupo, con `Expect` de filas (`:276-282`) y `reserved >= total` en el `WHERE`. Expirar no toca cupo ni facturas porque `QUOTED` no reserva. `HoldsReservation` (`NegotiationStateMachine.cs:59-60`) coincide con RN-14. `DISBURSED`, `CLOSED` y reintento son de BE-4. |
| RN-20 auditoría | Cumple | Solo `INSERT` (`Ops:390-396`, `EfStores.cs:65`); trigger `trg_audit_log_no_update` y `trg_audit_log_no_delete` con `RAISE(ABORT)` (`Initial.cs:78-79`). Cada fila lleva actor, instante, estados, `credit_scope`, `credit_movement`, `amount_cents` y `correlation_id` (`Ops:391-394`), y la línea de tiempo lo expone (`:338-340`). Auditoría en la misma transacción. No hay `UPDATE` ni `DELETE` de `audit_log` en `src`. |
| RF-03 confirmar | Cumple | Responde sin esperar desembolso (outbox, `Ops:142-149`); referencia determinista `PAY-<id sin guiones>` (`NegotiationService.cs:18`) y `payment_reference UNIQUE` (`Quotes.cs`). Solo `SUPPLIER` (`NegotiationsController.cs:39`); operador recibe 403 (`NegotiationTests.cs:296-303`). |
| RF-06 cancelar | Cumple | `CONFIRMED→CANCELLED` condicional (`Ops:224-227`); libera todo y cierra el mensaje pendiente (`:237-239`); 10 cancelaciones paralelas con claves distintas liberan una vez (`NegotiationTests.cs:351-362`); liberación inconsistente aborta y revierte (`:365-380`). |
| RF-04 / RF-05 / RF-08 consultas | Cumple | `GetAsync` y `ListAsync` filtran en el servidor por proveedor (`Ops:329,349`); el operador (`scope = null`) ve todo (`NegotiationService.cs:63-64`); validación de `status`, `page` y `pageSize` (`:36-55`). Pruebas `NegotiationTests.cs:385-401,441-467,469-483`. |
| ES-11 | Cumple | Confirmar y cancelar filtran por `supplier_id` en el `UPDATE` y en el diagnóstico (`Ops:64,160,226,231`): ajena = inexistente = id mal formado (`NegotiationService.cs:61`), mismo código y mismo texto, sin `context` (`NegotiationTests.cs:273-293,404-423`). `Scope` lanza `NOT_FOUND` si un proveedor no trae `supplier_id` (`:64`). |
| RN-18 en confirmar/cancelar | Cumple | `COMPLETED` y respuesta se guardan dentro de la transacción (`Ops:152,246`); misma clave → misma respuesta y un solo efecto (`NegotiationTests.cs:84-97`); 20 solicitudes con la misma clave → un cupo, un outbox, una auditoría (`:117-131`). Falta la prueba de caída del middleware: ver M-01. |
| RN-19 | Cumple | `supplier_id` y rol salen del token (`NegotiationsController.cs:31-33`); confirmar y cancelar no reciben cuerpo; `[Authorize(Roles = Supplier)]`. |
| RN-01 | Cumple | `Cents(decimal)` con `decimal` (`Ops:22`); sin `double` en dinero. |

## Pruebas de ES-03 y ES-05: ¿concurrencia real?

| Prueba | Qué hace | ¿Concurrencia real? | Qué afirma |
|---|---|---|---|
| `Confirm_Es03_TwentyParallelWithSameKey` (`:117`) | 20 POST paralelos, misma clave | Sí (hilos del servidor de pruebas, conexiones distintas) | 1 cupo, 1 outbox, 1 auditoría de `CONFIRMED`, 1 negociación |
| `Confirm_TwentyParallelWithDifferentKeys` (`:134`) | 20 POST, claves distintas | Sí | Exactamente un 200; el resto `TRANSITION_NOT_ALLOWED` |
| `Confirm_Es03_ManyQuotesAtOnce` (`:152`) | 9 cotizaciones de 2 proveedores | Sí | Solo cotas (M-03) más invariantes de cuadre |
| `Confirm_Es05_TwoSuppliersCompeteForLastCredit` (`:184`) | 2 proveedores, 30.000 + 30.000 sobre 50.000; 5 rondas con base nueva | Sí | Exactamente un 200, el otro `INSUFFICIENT_CREDIT` con `scope=PAYER`, reservado 3.000.000 |
| `Cancel_ParallelWithDifferentKeys` (`:351`) | 10 cancelaciones | Sí | Una libera, cupo 0, 2 movimientos `RELEASE` |

Conclusión: no corren en serie. Son de un solo proceso (M-02) y las cotas de la prueba con muchas cotizaciones son débiles (M-03). El autor declara tres ejecuciones seguidas sin fallo (`docs/ai-usage/BE-3.md`); QA no las reprodujo.

## Concurrencia sobre SQLite (revisado por lectura)

- WAL + `busy_timeout = 5000` + `foreign_keys = ON` en cada conexión abierta: `SqlitePragmaInterceptor.cs:11`, conforme a ADR-001.
- Regla ADR-001 "toda transacción de escritura empieza con escritura": cumple en confirmar (`Ops:60`), cancelar (`:224`) y vencer (`:294`). No hay lectura antes dentro de la transacción, así que no se da la mejora de lectura a escritura que falla con `SQLITE_BUSY` en WAL.
- Reintento de `SQLITE_BUSY`/`SQLITE_LOCKED` máximo 3 veces (`Ops:27-40`), como pide ADR-001. No usa `BEGIN IMMEDIATE`; el ADR no lo exige.
- Con varias instancias sobre el mismo archivo (mismo host) el diseño sigue siendo correcto. No se puede ejecutar contra un archivo en red; eso es una limitación de SQLite documentada en el ADR.

## No verificado

- No se ejecutó ninguna prueba ni se compiló (restricción de memoria). Las cifras de pruebas del autor (79 unitarias, 83 de integración) no fueron reproducidas por QA.
- Correspondencia literal de los DTO de `NegotiationsController.cs` con `docs/api/openapi.yaml` (nombres de campos, código HTTP 200 de confirmar/cancelar, forma de `timeline`): se leyeron los DTO y las pruebas, pero la prueba de contrato queda para QA-ACC.
- Reinicio a mitad de desembolso, reintento, cierre y `DISBURSED`: fuera de alcance (BE-4).
- Rendimiento de `ListAsync` (subconsulta `COUNT` por fila): sin medir; con 100 filas por página es aceptable.
