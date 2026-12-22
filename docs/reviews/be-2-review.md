# Revisión REV-BE-2: dominio financiero e idempotencia

- Objeto: `feature/backend-be-2` @ `fad40b3` (diff `39196aa..fad40b3`, 26 archivos, +1379/-25).
- Revisor: `pp-qa-security` (autor distinto: `pp-backend-engineer`). Revisión estática: no se compiló ni se ejecutó ninguna prueba.
- Fecha: 2026-12-21.

## Veredicto

**APROBADO CON CONDICIONES.** El cálculo, la elegibilidad, la cotización y la idempotencia de *simular* cumplen RN-01..RN-10, RN-18 y RN-19. No hay hallazgos bloqueantes ni de severidad alta en las reglas financieras. Hay un hallazgo **medio que conviene corregir antes de fusionar** (texto con codificación rota en mensajes visibles al cliente, M-01) y el comentario `shortcut` de A-01 es falso para *simular* (M-02).

## A-01 de be-1-review: ¿el código o el comentario está mal?

**El comentario está mal (obsoleto); el código es correcto para simular.**

- `SimulateService.cs:63-70` pasa un `beforeCommit` a `CreateQuoteAsync`. Ese delegado llama a `idempotency.CompleteAsync(...)` (`EfIdempotencyStore.cs:79-80` → `CompleteAsync` en `EfIdempotencyStore.cs:49-55`).
- `EfStores.cs:51-78`: `BeginTransaction` → inserta negociación, ítems y auditoría → `beforeCommit` → `CommitAsync`. `EfIdempotencyScope` usa el mismo `AppDbContext` (DI: `DependencyInjection.cs`, `EfIdempotencyStore` scoped y `IIdempotencyStore` apunta a la misma instancia). `ExecuteUpdateAsync` participa en la transacción abierta del contexto. Por tanto `COMPLETED` y el efecto confirman o revierten juntos.
- Después, `IdempotencyMiddleware.cs:177` vuelve a llamar a `CompleteAsync`. El filtro `Status == InProgress` (`EfIdempotencyStore.cs:51`) lo deja en una operación sin efecto. Es inofensivo.
- Prueba: `BusinessTests.cs:249-269` (`Simulate_ResponseSavedInSameTransaction_SurvivesMiddlewareCompletionFailure`) sustituye el almacén del middleware por uno que descarta `Complete` y comprueba `COMPLETED:201` y el replay idéntico. Cubre el caso. No se ejecutó (revisión estática).
- Lo que sigue siendo cierto: toda escritura que **no** use `IIdempotencyScope` (hoy ninguna de negocio; mañana confirmar/cancelar/reintentar si BE-3 no lo llama) sigue guardando la respuesta al final del middleware. Ahí el comentario describe el comportamiento real.

## Hallazgos

### Medios

**M-01. Codificación doble (mojibake) en texto visible al cliente y en la auditoría.**
- Archivos: `IdempotencyMiddleware.cs:72,102,106,129,130`; `BusinessController.cs:59`; `EfStores.cs:73` (`Note = "CotizaciÃ³n creada"` se **guarda** en `audit_log`); también comentarios en `IdempotencyMiddleware.cs:12-16,67,83,212`, `BusinessController.cs:72`, `DependencyInjection.cs:20`, `BusinessTests.cs:72,111,251-252,373`, `TestApp.cs:109`.
- Evidencia: lectura de bytes de `fad40b3`: 19 secuencias `Ã?` en `IdempotencyMiddleware.cs` (0 en `39196aa`, que tenía 18 tildes correctas). El commit regrabó 22 archivos de `backend/` con BOM UTF-8 (`EF BB BF`); en 6 de ellos (los citados arriba) los acentos quedaron re-codificados.
- Efecto: mensajes de error como "La clave ya se usÃ³ con otro contenido." llegan al usuario con texto roto; el campo `Note` de la tabla de auditoría inmutable (RN-20) queda con datos corruptos que no se pueden corregir (solo inserción). El `INVALID_FORMAT` y el 403 también.
- Recomendación: re-guardar los archivos como UTF-8 sin BOM, restaurar los textos y añadir `.editorconfig` con `charset = utf-8`. Prioridad: antes de que se acumulen filas de auditoría con el texto roto (la semilla de pruebas no lo guarda, pero cualquier simulación sí).

**M-02. Comentario `shortcut` de A-01 desactualizado.**
- Archivo: `IdempotencyMiddleware.cs:14-16`.
- Efecto: afirma que la respuesta no se guarda en la transacción de los efectos y que BE-2 debe mejorarlo; para simular ya lo hace. Un revisor o el candidato puede concluir que RN-18 está incumplido, o dar por resuelto confirmar sin que lo esté.
- Recomendación: reescribirlo: "Las operaciones que usan `IIdempotencyScope` guardan `COMPLETED` dentro de su transacción; el guardado final de este middleware es el respaldo para el resto (shortcut: confirmar/cancelar de BE-3 deben llamar a `scope.CompleteAsync`)". Y en BE-3 exigir una prueba equivalente a `BusinessTests.cs:249` para confirmar.

### Bajos

**B-01. Pruebas con `double` para dinero y tasas.** `DomainTests.cs:16` (parámetros `double amount/rate/discount/commission/net`) y `DomainTests.cs:70` (`double rate`). El estándar (`dev-standards.md`) prohíbe `double` en montos y tasas "también en pruebas". Hoy pasa porque `(decimal)double` redondea a 15 cifras, pero un vector con más dígitos podría pasar o fallar por la razón equivocada. Recomendación: `string` + `decimal.Parse` o `[InlineData]` con `decimal` vía `MemberData`. Los vectores son correctos: INV-001 131,25/50,00/9.818,75; INV-002 (2.500,50) 18,75/12,50/2.469,25; INV-004 0,50/2,00/197,50.

**B-02. `render` puede no ejecutarse y devolver cuerpo nulo.** `BusinessController.cs:79-85` y `SimulateService.cs:65`: si `idempotency.IsActive` fuera falso, `body` queda `null` y se responde 201 vacío tras confirmar la cotización. Hoy el middleware siempre activa el ámbito (falla cerrado, `IdempotencyMiddleware.cs:40-45`), así que no ocurre. Recomendación: lanzar si `body is null`, o serializar siempre fuera del `if`.

**B-03. `CompleteAsync` del ámbito no verifica filas afectadas.** `EfIdempotencyStore.cs:49-55`. Si otro proceso tomó la clave por expiración de `LockSeconds` (60 s) mientras simular seguía, la actualización afecta 0 filas y la transacción confirma sin `COMPLETED`. Probabilidad muy baja en simular (milisegundos). Recomendación: que devuelva el conteo y que el ámbito falle (rollback) si es 0.

**B-04. `InvalidOperationException` si neto ≤ 0.** `PricingCalculator.cs:17-21` → 500 genérico. Es inalcanzable con RN-08 (valor ≥ 100, tasa ≤ 13,5 %, plazo ≤ 120: neto mínimo ≈ 100 − 4,50 − 2,00). La protección es correcta; el motivo declarado en el comentario es veraz. Solo se anota que no hay error de dominio estable si algún día cambia la configuración de tasas.

**B-05. BOM UTF-8 añadido en 22 archivos** (ver M-01). Ruido de diff y riesgo de fusión con `feature/backend-be-3` (que ya sale de `fad40b3`). Se corrige con M-01.

## Verificación por regla

| Regla | Resultado | Evidencia (archivo:línea) |
|---|---|---|
| RN-01 decimal / redondeo | Cumple | `Money.cs:6` (`AwayFromZero`); `PricingCalculator.cs:14-15` redondea descuento y comisión una vez; `net` no se redondea (resta de valores de 2 decimales). Sin `double` en `src`. Columnas en centavos (`AppDbContext`, conversor `Cents`) y `0.00`/`0.0000` como texto (`BusinessController.cs:18-23`). |
| RN-01 totales | Cumple | `SimulateService.cs:60` suma componentes ya redondeados. Prueba `BusinessTests.cs:105-109` (12.700,50 / 150,50 / 64,50 / 12.485,50). |
| RN-05/06/07 | Cumple | `PricingCalculator.cs:14,15,16`. Comisión = max(2,00; redondeo(valor×0,5 %)) equivale a redondear el mayor. Neto > 0 en código (`:17`) y en `CHECK net_cents > 0` (migración). Pruebas `DomainTests.cs:36-53`. |
| Anexo B | Cumple | `DomainTests.cs:12-15` (INV-001, INV-002, INV-004 y INV-003 extra) y `BusinessTests.cs:99-104`. |
| RN-02 | Cumple | `BusinessCalendar.cs:8-21`; festivos desde configuración (`appsettings.json`, `DependencyInjection.cs`). Pruebas `DomainTests.cs:84-89` (sábado→martes 10 por festivo 9, festivo en viernes 1-may→lunes 4). Fecha de negocio con offset -05:00 (`BusinessClock.cs:30`). |
| RN-03 | Cumple | `BusinessCalendar.cs:24`, días calendario; prueba `:96-97`. |
| RN-04 | Cumple | `RateTable.cs:20-21`; tabla en configuración; bordes 10, 30, 31, 60, 61, 90, 91, 120 y fuera 9 y 121 en `DomainTests.cs:62-76`. |
| RN-08 | Cumple | `Eligibility.cs:36-63`: un elemento por motivo; orden de precedencia de `errors.md`. Cubierto por `DomainTests.cs:106-145`. |
| RN-09 | Cumple | `SimulateService.cs:74-88` (1..50, vacíos); duplicados `DUPLICATE_IN_BATCH` (`:38-41`); todo o nada y una entrada por factura y motivo (`:44-48`); pruebas `BusinessTests.cs:121-174`. |
| R-02 | Cumple | `EfStores.cs:63` (`IsActive = false`); índice único parcial `WHERE is_active = 1` (migración, línea del índice `ux_negotiation_items_active_invoice`); prueba `BusinessTests.cs:114-115`. |
| RN-10 / SUP-03 | Cumple | `QuotePolicy.cs:9-14` (mínimo entre +15 min y próxima 00:00 con el mismo offset); TTL configurable y validado (`QuoteOptions`, rango 1-1440). Pruebas `BusinessTests.cs:95` (10:15) y `:272-280` (23:59 → 00:00 del día siguiente); `DomainTests.cs:146-152`. Simular no toca facturas ni cupo: `BusinessTests.cs:112-118`. |
| RN-19 / ES-11 | Cumple | Proveedor sale del claim `supplier_id` (`BusinessController.cs:58`), nunca del cuerpo; `FindBySupplierAsync` filtra en servidor (`EfStores.cs:12-14`) y ajeno e inexistente dan `NOT_FOUND` igual (`SimulateService.cs:31-35`; prueba `:137-149`). El DTO solo acepta `invoiceIds`; campos prohibidos → 400 (`BusinessTests.cs:176-196`). El operador recibe 403 en facturas y simular. |
| RF-07 / SUP-10 | Cumple | `CreditService.cs:25-32`: proveedor ve `payerLimit`, `payerAvailable` y lo propio; el operador ve pagador (con reservado/utilizado) y todos. Un proveedor sin fila → 404. El proveedor no recibe reservado ni utilizado del pagador. Pruebas `BusinessTests.cs:309-345`. |
| RN-18 (simular) | Cumple | Clave atómica antes del efecto; misma clave y mismo contenido repite la respuesta (`:206-219`); otra ruta → `IDEMPOTENCY_KEY_REUSED` (`:221-234`); paralelo → una sola cotización (`:236-246`); en proceso → 409 con `Retry-After` (`:282-307`). `sub` ausente falla cerrado (`IdempotencyMiddleware.cs:40-45`). |

## No verificado

- Ninguna prueba se ejecutó (restricción de memoria del ítem). Los resultados de arriba son lectura estática del código y de las aserciones. Falta evidencia de `dotnet test` en `fad40b3`; el autor debe aportarla.
- Conversión `Cents` del `AppDbContext` (se heredó de BE-1; no se revisó el redondeo del conversor con valores de más de 2 decimales, que no se producen aquí).
- Alcance de BE-3 (confirmar, cancelar, expiración efectiva al confirmar): fuera de este ítem.
- Concordancia literal de `openapi.yaml` con `NegotiationDto` y `InvoiceDto` (campos como `ineligibleReasons`): solo se leyeron los DTO; la verificación contra el contrato queda para la prueba de contrato de QA.
