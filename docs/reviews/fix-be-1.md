# Revision FIX-BE-1 contra REV-BE-4

- Revisor: `pp-qa-security` (autor distinto: `pp-backend-engineer`). Revision de codigo, sin compilar ni ejecutar pruebas.
- Objeto: `feature/backend-fix-be-1` @ `b84ca88` (3 commits sobre `release` @ `dca4743`): `86054b6`, `77cceb1`, `b84ca88`.

## Veredicto

**Se puede fusionar a `release`.** 0 criticos, 0 altos, 0 nuevos hallazgos medios. Solo 2 observaciones bajas.

## Estado de cada hallazgo

| Hallazgo | Estado | Evidencia |
|---|---|---|
| M-01 tesoreria traga cualquier `DbUpdateException` | Resuelto | `SimulatedTreasuryGateway.cs` (`InsertAsync`): `catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })`. Cualquier otro error sube. Igual en `RegisterTransientFailureAsync`. Pruebas: `PayAsync_SaveFailsWithNonUniqueError_ThrowsAndDoesNotReturnPaid` (interceptor que lanza `DbUpdateException` con `TimeoutException`; comprueba `NotFound`) y `PayAsync_SameReferenceTwice_ReturnsPaidAndRecordsOnce`. |
| B-01 cierre inconsistente sin salida | Resuelto como limite documentado | Comentario `// shortcut:` en `DisbursementProcessor.cs` (antes del `throw`) con el limite y cuando mejorar. Sin cambio de comportamiento, como pedia la recomendacion. |
| B-02 `close` consulta fuera de la transaccion | Resuelto como limite documentado | Comentario `// shortcut:` en `EfNegotiationOperations.cs` (metodo de cierre) que nombra el limite. |
| B-03 `Release` borra clave ajena | Resuelto | Nueva `IdempotencyKeyLostException` (`Application/Ports`), lanzada por `EfIdempotencyScope.CompleteAsync`; el `catch` del middleware usa `when (ex is not IdempotencyKeyLostException)`. Prueba en `TextAndScopeTests.cs` espera esa excepcion. Se agrego `ReleaseAsync_CompletedKey_IsNotDeleted`. |
| B-05 sin prueba de purga | Resuelto | `IdempotencyStoreTests.PurgeExpiredAsync_RemovesOnlyExpiredKeys`: una clave vencida y una vigente; purga 1 y deja la vigente. |
| B-07 `double` en paginas | Resuelto | `EfNegotiationOperations.cs`: `(totalItems + pageSize - 1) / pageSize`. Correcto para `pageSize >= 1`. |
| B-04 / B-06 | No eran de este item | B-04 (ADR-019) ya esta en `release` segun el seed. B-06 (`reason` en el contrato) sigue abierto; lo cubre INT-1 en pruebas de aceptacion. |

## Observaciones bajas

- **O-01.** `IdempotencyKeyLostException` hereda de `InvalidOperationException`, no de `ProntoPagoException`. El manejador global la respondera como error interno (500). Es aceptable: la solicitud se revierte y el cliente reintenta con la misma clave. Confirmar en la ejecucion que el cuerpo lleva `correlationId`.
- **O-02.** El resumen de pruebas del autor (79 unitarias, 110 de integracion) no se ejecuto aqui. Las pruebas nuevas no se compilaron en esta revision.

## No verificado

Compilacion y ejecucion de todas las pruebas. Se cubren en la ejecucion de INT-1 (`docs/test-results.md`).
