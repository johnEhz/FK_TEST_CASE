# REV-SUM: revisión de ADR-028 (selection-summary por POST, shortfall)

Rama `test/rev-sum` desde `origin/release` 666df26 con fusión `--no-ff` de `feature/backend-sum` (f4b7c69) y `feature/frontend-sum` (d9fe85e). Sin conflictos. Solo revisión del diff, sin navegador, sin `dotnet test`, `ng test` ni `run-es.ps1` (por instrucción del usuario).

## Compilaciones

| Comando | Resultado |
|---|---|
| `dotnet build backend/ProntoPago.sln` | OK, 0 advertencias, 0 errores |
| `ng build` (frontend/) | OK |
| `docker compose -p prontopago-rev build api web` | OK, imágenes `prontopago-api:local` y `prontopago-web:local` |

## Verificado en el diff

- Backend: `[HttpPost]` con `InvoiceSelectionRequest(invoiceIds)`; GET eliminado (hay prueba `Summary_GetIsNoLongerSupported`). 1 a 50 ids, vacíos y repetidos dan 400 con campo `invoiceIds`. Propiedad extra da 400 por `UnmappedMemberHandling.Disallow` (Program.cs) y hay prueba. El id ajeno o inexistente da el mismo 404 sin datos parciales (ES-11). JWT y rol: sigue `[Authorize]` de proveedor; hay prueba 401/403. `IdempotencyMiddleware` excluye la ruta. Se agrega `Cache-Control: no-store`.
- Cupo: `Project()` calcula `AvailableAfter = max(0, antes - toReserve)` y `Shortfall = max(0, toReserve - antes)`; el global es el mayor de pagador y proveedor; `sufficient = shortfall == 0`. Todo `decimal`, formateado con `Fmt.Money`. La reserva real (RN-12) no se tocó.
- Frontend: `credit-shortfall.ts` solo compara; no calcula dinero. El efecto cancela la petición vieja (`summarySub.unsubscribe()`). Simular queda deshabilitado hasta que el resumen está `ready`. `preConfirm` mantiene el modal abierto con spinner y muestra el error si falla. `QuoteActions` deshabilita Confirmar con `blocked()`. El interceptor no pone `Idempotency-Key` en `SELECTION_SUMMARY_PATH`.

## Cambios de QA

- `backend/tests/ProntoPago.AcceptanceTests/UxScenarioTests.cs`: dos aserciones esperaban `availableAfter` negativo (-5000.00 y -2000.00). Ahora esperan `0.00` y `shortfall` 5000.00 y 2000.00 (ADR-028). Compila; no se ejecutó.
- Ningún uso del GET viejo en pruebas de aceptación ni en `docs/requests/**`.

## Hallazgos

| Nivel | Id | Hallazgo |
|---|---|---|
| Alto | | Ninguno |
| Medio | | Ninguno |
| Bajo | L-01 | Ninguna prueba comprueba la cabecera `Cache-Control: no-store` de la respuesta. |
| Bajo | L-02 | `limitingProjection` identifica el cupo limitante comparando textos de `shortfall`. Funciona, pero es frágil si el formato cambia. Mejor que el backend indique cuál limita. |
| Bajo | L-03 | `docs/requests/**` no tiene una solicitud de ejemplo para `selection-summary` (no es un ES obligatorio). |
| Bajo | L-04 | Cuerpo nulo o `null`: la prueba `Summary_BadBody_...` lo cubre en teoría. No se ejecutó; sin verificación en vivo. |

## Veredicto

Aprobado para fusionar en `release`. Sin hallazgos altos ni medios.

No probado: ejecución de pruebas unitarias, de integración, de aceptación y de `ng test`; comportamiento real del modal en navegador. Riesgo: una regresión de comportamiento que solo esas pruebas verían. Se recomienda que Conductor las corra una vez tras la fusión.