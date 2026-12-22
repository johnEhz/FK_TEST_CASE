# Plan de pruebas: ProntoPago (pronto pago con cupo del pagador)

Dueño: `pp-qa-security`. Ítem: P3-QA. Base: `release` @ `7f13b03` (contratos aprobados en G2).
Este plan **no ejecuta código** (aún no existe). Las pruebas se escriben en QA-ACC y en las pruebas de cada ítem BE/FE.
`docs/test-results.md` guardará la evidencia (comando, totales, commit).

Fuentes: `docs/source/prueba-tecnica.md` (ES, Anexos A y B), `docs/requirements.md`, `docs/acceptance-criteria.md` (AC),
`docs/assumptions.md` (SUP), `docs/api/openapi.yaml`, `docs/api/errors.md`, `docs/architecture-decisions.md` (ADR),
`docs/reviews/architecture-review.md` (R-nn).

## 1. Estrategia

| Nivel | Qué prueba | Herramienta | Dónde | Dueño |
|---|---|---|---|---|
| U (unitaria) | Dominio sin base de datos: cálculo, calendario, tasas, elegibilidad, máquina de estados | xUnit | `backend/tests/*.UnitTests` | `pp-backend-engineer` |
| I (integración) | API real con `WebApplicationFactory` y SQLite del ADR, reloj fijo, tesorería configurable | xUnit | `backend/tests/*.IntegrationTests` | `pp-backend-engineer` |
| A (aceptación) | ES-01..ES-12 de extremo a extremo contra la API en proceso | xUnit | `backend/tests/ProntoPago.AcceptanceTests` | `pp-qa-security` (QA-ACC) |
| E (frontend) | Servicios, interceptor, guardas, anti doble envío, componentes con lógica | Angular CLI (`ng test`) | `frontend/` | `pp-frontend-engineer` |
| M (manual / colección) | Escenarios reproducibles por un evaluador; concurrencia con script | `docs/requests/*.http`, `parallel.ps1` | `docs/requests/` | `pp-qa-security` |
| S (seguridad) | Autorización, aislamiento, tokens, entradas, ganchos de desarrollo, secretos | xUnit + revisión | `AcceptanceTests` + `docs/security-review.md` | `pp-qa-security` |

Reglas del plan:

1. Reloj de referencia en todas las pruebas: **lunes 2026-03-02T10:00:00-05:00** (`PUT /dev/clock` o `TimeProvider` falso). Los casos que lo mueven lo dicen.
2. Datos solo del Anexo A. La contraseña de la semilla sale de `PRONTOPAGO_SEED_PASSWORD`. No hay secretos en pruebas ni en `.http`.
3. Cada caso parte de la semilla (`POST /dev/reset` o base nueva por prueba). Las pruebas no dependen del orden.
4. Una prueba que espera el desembolso asíncrono sondea con tiempo máximo (no `Sleep` fijo). La espera del trabajador se reduce por configuración en pruebas.
5. Una prueba crítica sin evidencia (comando, totales, commit) no cuenta (regla 6 de orquestación).
6. Un criterio no verificado se informa como no verificado (regla 12).

Ítems que vuelven verde una prueba: **BE-1** fundaciones (login, JWT, error estable, idempotencia, reloj, semilla), **BE-2** dominio y cotización, **BE-3** confirmación atómica y consultas, **BE-4** desembolso, tesorería y operador, **FE-1..FE-3** frontend, **QA-ACC** pruebas de aceptación.

Nomenclatura de casos: `TC-<área>-<n>`. Áreas: `CAL` cálculo, `ELI` elegibilidad, `COT` cotización, `CUP` cupo, `EST` estados, `PAG` pago, `IDE` idempotencia, `SEG` seguridad, `API` contrato, `FE` frontend, `ES` escenario.

## 2. Matriz de trazabilidad

### 2.1 Reglas de negocio (RN)

| RN | Qué se prueba | Casos | Tipo | AC | Lo hace verde |
|---|---|---|---|---|---|
| RN-01 | Decimal exacto, mitad hacia arriba una vez por factura, totales suman valores redondeados | TC-CAL-01, 02, 03, 04, 05 | U | AC-001..005 | BE-2 |
| RN-02 | Fecha valor: hoy hábil; sábado, domingo y festivo pasan al siguiente hábil | TC-CAL-06, 07, 08 | U | AC-006, 007 | BE-2 |
| RN-03 | Plazo desde la fecha valor, no desde hoy | TC-CAL-09 | U | AC-008 | BE-2 |
| RN-04 | Tasa por tramo en 10, 30, 31, 60, 61, 90, 91, 120 | TC-CAL-10 | U | AC-009 | BE-2 |
| RN-05 | Descuento = valor x tasa x plazo / 360, sin redondeo intermedio | TC-CAL-02, 11 | U | AC-010 | BE-2 |
| RN-06 | Comisión = mayor entre 2,00 y 0,5 % | TC-CAL-12 | U | AC-011 | BE-2 |
| RN-07 | Neto = valor - descuento - comisión; debe ser mayor que 0 | TC-CAL-13 | U | AC-012 | BE-2 |
| RN-08 | Elegibilidad: `AVAILABLE`, del proveedor, plazo 10..120, valor >= 100,00, sin negociación activa | TC-ELI-01..06 | U, I | AC-013..016 | BE-2 |
| RN-09 | 1 a 50 facturas, sin repetidas, todo o nada, motivo por factura | TC-ELI-07..10, TC-ES-02 | I | AC-017..019 | BE-2 |
| RN-10 | Simular no reserva; vigencia 15 min o cambio de día hábil | TC-COT-01..06 | I | AC-021..024, 080 | BE-2, BE-3 |
| RN-11 | Confirmar revalida y es atómico; usa valores de la cotización | TC-COT-07, 08, 09, TC-CUP-01 | I | AC-025..027 | BE-3 |
| RN-12 | Cupo = suma del valor; disponible nunca negativo con concurrencia | TC-CUP-02..06, TC-ES-05 | I | AC-028..030 | BE-3 |
| RN-13 | Solo las 8 transiciones; las demás se rechazan sin cambios | TC-EST-01..03 | U, I | AC-032, 033 | BE-3, BE-4 |
| RN-14 | Efectos por estado: reservado, utilizado, liberado | TC-EST-04..07 | I | AC-034..038 | BE-3, BE-4 |
| RN-15 | Pago como máximo una vez (reintentos, duplicados, respuestas perdidas) | TC-PAG-01..04, TC-ES-07, TC-ES-09 | I, A | AC-041 | BE-4 |
| RN-16 | Hasta 3 intentos por ciclo; rechazo definitivo no se reintenta | TC-PAG-05..07, TC-ES-06, TC-ES-08 | I, A | AC-042, 043 | BE-4 |
| RN-17 | Tesorería sin respuesta: consultar la referencia antes de reintentar | TC-PAG-08..11 | I | AC-044, 045 | BE-4 |
| RN-18 | `Idempotency-Key` obligatoria; misma clave y contenido, misma respuesta; otro contenido, error; 24 h; paralelo | TC-IDE-01..08, TC-ES-03, TC-ES-04 | I, A, M | AC-052..056 | BE-1, BE-3 |
| RN-19 | JWT en todas las rutas salvo salud, ingreso y documentación; roles; aislamiento; el cliente envía solo ids | TC-SEG-01..14, TC-ES-10, TC-ES-11 | I, S, A | AC-020, 057..059, 078, 079 | BE-1, BE-3, BE-4 |
| RN-20 | Auditoría inmutable con actor, instante, estados, cupo y `correlationId` | TC-SEG-15..18 | I, S | AC-060..062 | BE-3, BE-4 |

### 2.2 Requisitos funcionales de backend (RF)

| RF | Capacidad | Casos | Tipo | AC | Lo hace verde |
|---|---|---|---|---|---|
| RF-01 | Listar facturas con elegibilidad y motivo | TC-ELI-01..06, TC-SEG-06 | I | AC-013..016 | BE-2 |
| RF-02 | Cotizar un lote | TC-COT-01..05, TC-ES-01 | I, A | AC-021, 064 | BE-2 |
| RF-03 | Confirmar sin esperar el desembolso | TC-COT-07, TC-CUP-01, TC-PAG-12 | I | AC-027, 031 | BE-3 |
| RF-04 | Negociación con línea de tiempo | TC-EST-08, TC-PAG-09 | I | AC-040 | BE-3, BE-4 |
| RF-05 | Listar negociaciones, paginadas | TC-API-01, 02 | I | AC-065 | BE-3 |
| RF-06 | Cancelar una `CONFIRMED` | TC-EST-05, TC-ES-10 | I, A | AC-037..039 | BE-3 |
| RF-07 | Consultar el cupo (vista por rol) | TC-CUP-07, 08 | I | AC-066, 081 | BE-2, BE-3 |
| RF-08 | Operador lista y filtra por estado | TC-API-03, TC-SEG-07 | I | AC-050 | BE-3 |
| RF-09 | Operador reintenta o cierra una `DISBURSEMENT_FAILED` | TC-PAG-13..16, TC-ES-08, TC-ES-10 | I, A | AC-047..049 | BE-4 |
| RF-10 | Desembolso asíncrono, reintentos, resultado ambiguo | TC-PAG-01..12, TC-ES-06, 07, 09 | I, A | AC-041..046, 051 | BE-4 |
| RF-11 | Documentación OpenAPI igual a `docs/api/` | TC-API-04, 05 | I | AC-067 | BE-4 |
| RF-X1 | Límite por proveedor (solo `OPERATOR`) | TC-CUP-09..12, TC-SEG-08 | I | AC-082, 083 | BE-3 |

### 2.3 Requisitos de frontend (RF-F)

| RF-F | Capacidad | Casos | Tipo | AC | Lo hace verde |
|---|---|---|---|---|---|
| RF-F1 | Ingreso por rol | TC-FE-01, 02 | E, M | AC-070 | FE-1 |
| RF-F2 | Lista de facturas, selección de elegibles | TC-FE-03, 04 | E, M | AC-071 | FE-1 |
| RF-F3 | Simulación con desglose del backend y vigencia restante | TC-FE-05, 06 | E, M | AC-072 | FE-2 |
| RF-F4 | Confirmación sin doble envío (doble clic, recarga, red) | TC-FE-07, 08, 09 | E | AC-073 | FE-2 |
| RF-F5 | Lista y detalle con línea de tiempo y actualización sin recargar | TC-FE-10, 11 | E, M | AC-074 | FE-3 |
| RF-F6 | Cupo disponible visible en el flujo | TC-FE-12 | E, M | AC-075 | FE-1, FE-2 |
| (transversal) | Carga, error con `correlationId`, vacío; 360 px; accesibilidad; solo ids al backend | TC-FE-13..16 | E, M | AC-076..078 | FE-1..FE-3 |

### 2.4 Escenarios del enunciado (ES)

| ES | Caso | Aceptación | Colección | Lo hace verde |
|---|---|---|---|---|
| ES-01 | TC-ES-01 | AC-101 | `es-01-04.http` | BE-2, BE-3, BE-4 |
| ES-02 | TC-ES-02 | AC-102 | `es-01-04.http` | BE-2 |
| ES-03 | TC-ES-03 | AC-103 | `es-01-04.http` + `parallel.ps1` | BE-3 |
| ES-04 | TC-ES-04 | AC-104 | `es-01-04.http` | BE-1, BE-3 |
| ES-05 | TC-ES-05 | AC-105 | `es-05-09.http` + `parallel.ps1` | BE-3 |
| ES-06 | TC-ES-06 | AC-106 | `es-05-09.http` | BE-4 |
| ES-07 | TC-ES-07 | AC-107 | `es-05-09.http` | BE-4 |
| ES-08 | TC-ES-08 | AC-108 | `es-05-09.http` | BE-4 |
| ES-09 | TC-ES-09 | AC-109 | `es-05-09.http` | BE-4 |
| ES-10 | TC-ES-10 | AC-110 | `es-10-12.http` | BE-3, BE-4 |
| ES-11 | TC-ES-11 | AC-111 | `es-10-12.http` | BE-1, BE-3 |
| ES-12 | TC-ES-12 | AC-112 | `es-10-12.http` | BE-3 |

## 3. Casos por escenario (ES-01..ES-12)

Todos con reloj `2026-03-02T10:00:00-05:00`, semilla del Anexo A y los tres usuarios de la semilla. Ingreso por `POST /api/v1/auth/login`.
Los códigos HTTP salen de `openapi.yaml` y los códigos de error de `errors.md`.

| Caso | Datos | Reloj | Tesorería | Pasos | Resultado esperado |
|---|---|---|---|---|---|
| **TC-ES-01** | S-001: INV-001, INV-002, INV-004 | referencia | `OK` | Simular (201). Confirmar (200). Sondear la negociación. | Cotización: valor 12.700,50; descuento 150,50; comisión 64,50; neto 12.485,50. Por factura, Anexo B: neto 9.818,75 / 2.469,25 / 197,50. Estado final `DISBURSED`. Cupo: reservado 0,00, utilizado 12.700,50, disponible 37.299,50. Facturas `NEGOTIATED`. `dev/treasury/payments`: una fila de 12.485,50. |
| **TC-ES-02** | S-001: INV-005 (plazo 4), INV-010 (de S-002), INV-013 (`BLOCKED`) | referencia | cualquiera | Simular (422). Consultar cupo y lista. | `INVOICES_NOT_ELIGIBLE` con tres motivos: INV-005 `TERM_TOO_SHORT`, INV-010 `NOT_FOUND`, INV-013 `INVOICE_NOT_AVAILABLE`. No se crea negociación. Cupo 50.000,00 / 0,00 / 0,00. El motivo de INV-010 es idéntico al de un id inexistente. |
| **TC-ES-03** | S-001: INV-001 (10.000,00) | referencia | `OK` | Simular. Confirmar 2 veces con la misma clave (2.ª con `Idempotent-Replayed: true`). Repetir con 20 solicitudes en paralelo (`parallel.ps1 -Scenario ES03`). | Una sola negociación. Una sola reserva (reservado 10.000,00, o utilizado tras pagar). Respuestas iguales. Solo 200 o 409 `REQUEST_IN_PROGRESS`. Un solo pago al terminar. |
| **TC-ES-04** | S-001: INV-002 (cotización A) e INV-003 (cotización B) | referencia | `OK` | Confirmar A con clave K (200). Confirmar B con K. | 422 `IDEMPOTENCY_KEY_REUSED`. B sigue `QUOTED`, sin reserva. Cupo solo con A. |
| **TC-ES-05** | S-001 INV-012 y S-002 INV-011 (30.000,00 c/u) | referencia | `OK` | Simular ambas. Confirmar a la vez con claves distintas (`parallel.ps1 -Scenario ES05 -Rounds 20`). | Una 200 y una 409 `INSUFFICIENT_CREDIT` (`context.scope = PAYER`). Reservado 30.000,00, disponible 20.000,00, nunca negativo. La perdedora queda `QUOTED`, sin efectos. Se repite sin romperse. |
| **TC-ES-06** | S-001: INV-002 | referencia | `TRANSIENT_ERROR`, `transientFailures = 2` | Confirmar. Sondear. | `DISBURSED` al tercer intento. Línea de tiempo con 3 intentos (2 fallidos). Una fila en `dev/treasury/payments`. |
| **TC-ES-07** | S-001: INV-002 | referencia | `TIMEOUT_AFTER_SUCCESS` | Confirmar. Sondear. | `DISBURSED`. Una sola fila de pago. Línea de tiempo con `AMBIGUITY_DETECTED` y `AMBIGUITY_RESOLVED`; la resolución fue por consulta de la referencia, no por un segundo pago. |
| **TC-ES-08** | S-001: INV-001 | referencia | `PERMANENT_REJECTION` | Confirmar. Esperar `DISBURSEMENT_FAILED`. Operador cierra (200). | Un solo intento (sin reintentos). En `DISBURSEMENT_FAILED`: reservado 10.000,00. Tras cerrar: `CLOSED`, reservado 0,00, INV-001 `AVAILABLE`, cero pagos. |
| **TC-ES-09** | S-001: INV-002 | referencia | `OK` (con espera inicial del trabajador en la variante previa al pago) | Confirmar. `POST /dev/negotiations/{id}/republish-disbursement` dos veces (202). | Un solo pago. Estado y línea de tiempo sin eventos duplicados. El segundo mensaje no cambia nada. |
| **TC-ES-10** | S-001: INV-002 (`DISBURSED`) y otra `QUOTED` | referencia | `OK` | (a) S-001 cancela la `DISBURSED`. (b) Operador reintenta una que no falló. (c) S-001 llama `retry`/`close`. | (a) 409 `TRANSITION_NOT_ALLOWED` `action=CANCEL`, `currentStatus=DISBURSED`. (b) 409 `TRANSITION_NOT_ALLOWED` `action=RETRY`. (c) 403 `FORBIDDEN`. Tres respuestas distinguibles. Sin cambios de estado ni de cupo. |
| **TC-ES-11** | Negociación de S-001; S-002 como intruso; reloj +12 h | referencia y luego `2026-03-02T22:00:00-05:00` | `OK` | (a) S-002 consulta, cancela y confirma la de S-001 y un UUID inexistente. (b) Token emitido, reloj adelantado, repetir. (c) Token con un carácter cambiado. | (a) 404 `NOT_FOUND` idéntico (código, mensaje, forma, estado HTTP) en ambos. (b) 401 `UNAUTHENTICATED`. (c) 401 `UNAUTHENTICATED`. Ninguna respuesta revela si el recurso existe. |
| **TC-ES-12** | S-001: INV-004 | referencia, luego `10:16:00-05:00` | `OK` | Simular. Mover el reloj 16 min. Confirmar. | 409 `QUOTE_EXPIRED`. Cupo 50.000,00 / 0,00 / 0,00. INV-004 `AVAILABLE`. La negociación se ve `EXPIRED`. Complemento: a 10:14:59 es válida; a 10:15:00 vence (AC-022). A las 23:59 vence a las 00:00 (AC-023). |

## 4. Catálogo de casos

Tipos: U unitaria, I integración, A aceptación, E frontend, M manual, S seguridad. "Ítem" es el que lo vuelve verde.

### 4.1 Cálculo (RN-01..RN-07)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-CAL-01 | Vectores del Anexo B: INV-001, INV-002, INV-004, fecha valor 2026-03-02 | Plazo 45/30/10, tasa 10,50/9,00/9,00 %, descuento 131,25/18,75/0,50, comisión 50,00/12,50/2,00, neto 9.818,75/2.469,25/197,50 | U | BE-2 |
| TC-CAL-02 | INV-003 (1.006,00, plazo 30) | Descuento bruto 7,545 se redondea a 7,55 (mitad hacia arriba, no bancario) | U | BE-2 |
| TC-CAL-03 | Totales del lote ES-01 | Suma de valores ya redondeados: 12.700,50 / 150,50 / 64,50 / 12.485,50 | U | BE-2 |
| TC-CAL-04 | INV-010 (7.500,00, plazo 49) | Descuento bruto 107,1875 redondea una sola vez a 107,19; neto 7.355,31 | U | BE-2 |
| TC-CAL-05 | Inspección de código y columnas | Sin `double` ni `float` en montos y tasas (análisis estático o prueba de reflexión) | U, S | BE-2 |
| TC-CAL-06 | Lunes 2026-03-02 | Fecha valor 2026-03-02 | U | BE-2 |
| TC-CAL-07 | Sábado 2026-03-07; domingo 2026-03-08; festivo 2026-03-09 | Sábado y domingo pasan al lunes 2026-03-09, que es festivo, así que la fecha valor es martes 2026-03-10 | U | BE-2 |
| TC-CAL-08 | Instante `2026-03-03T02:00:00Z` | "Hoy" es 2026-03-02 (zona UTC-5); no 2026-03-03 | U | BE-2 |
| TC-CAL-09 | Reloj sábado 2026-03-07 e INV-004 (vence 2026-03-12) | Plazo desde la fecha valor (2026-03-10): 2 días, factura no elegible por plazo corto | U | BE-2 |
| TC-CAL-10 | Plazos 10, 30, 31, 60, 61, 90, 91, 120 | 9,00; 9,00; 10,50; 10,50; 12,00; 12,00; 13,50; 13,50 % | U | BE-2 |
| TC-CAL-11 | INV-008 e INV-009 (descuento con redondeo al final) | Descuento calculado en precisión completa y redondeado una vez (AC-010) | U | BE-2 |
| TC-CAL-12 | Valores 200,00 / 400,00 / 1.000,00 | Comisión 2,00 / 2,00 / 5,00 | U | BE-2 |
| TC-CAL-13 | Factura de 100,00 a 120 días | Neto 93,50, mayor que 0; un caso con neto <= 0 se rechaza | U | BE-2 |

### 4.2 Elegibilidad y cotización (RN-08..RN-10)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-ELI-01 | `GET /invoices` como S-001 | Elegibles: INV-001, 002, 003, 004, 008, 009, 012. No elegibles con motivo: INV-005 (plazo 4), INV-006 (plazo 212), INV-007 (`NEGOTIATED`), INV-013 (`BLOCKED`). No aparecen INV-010 ni INV-011 | I | BE-2 |
| TC-ELI-02 | Límites: plazo 9, 10, 120, 121; valor 99,99 y 100,00 | 9 y 121 y 99,99 no elegibles; 10, 120 y 100,00 elegibles | U | BE-2 |
| TC-ELI-03 | Factura con varios incumplimientos | Un elemento por motivo (mismo `invoiceId` repetido) con códigos estables | U | BE-2 |
| TC-ELI-04 | INV-001 en una negociación `CONFIRMED` | `IN_ACTIVE_NEGOTIATION`; vuelve a elegible al cancelar | I | BE-3 |
| TC-ELI-05 | Lote de 51 ids; lote de 0 ids | 400 `VALIDATION_ERROR`, sin efectos | I | BE-2 |
| TC-ELI-06 | Lote de 1 factura (API) y de 50 facturas (dominio, con datos sintéticos; la semilla tiene solo 13) | Aceptado | U, I | BE-2 |
| TC-ELI-07 | Id repetido en el lote | 422 `DUPLICATE_IN_BATCH` | I | BE-2 |
| TC-ELI-08 | Lote con ids de dos proveedores | El ajeno se rechaza como `NOT_FOUND`, igual que un id inexistente | I | BE-2 |
| TC-ELI-09 | Lote con una factura inválida | Se rechaza todo; la respuesta lista el motivo de cada factura enviada | I | BE-2 |
| TC-ELI-10 | Cuerpo con `amount`, `rate`, `status`, `role`, `supplierId` (R de la revisión) | 400 `VALIDATION_ERROR`; ningún campo se acepta ni se ignora en silencio | I, S | BE-2 |
| TC-COT-01 | Simular lote válido | 201 `QUOTED` con detalle por factura, totales, fecha valor, plazo, tasa y `expiresAt` | I | BE-2 |
| TC-COT-02 | Simular varias veces el mismo lote | Cupo y facturas sin cambios; varias `QUOTED` coexisten | I | BE-2 |
| TC-COT-03 | Confirmar a las 10:14:59 y a las 10:15:00 | Válida; vencida (`QUOTE_EXPIRED`) | I | BE-3 |
| TC-COT-04 | Cotizar 23:59, confirmar 00:00 del día siguiente | `QUOTE_EXPIRED` (corte a 00:00 UTC-5, SUP-03) | I | BE-3 |
| TC-COT-05 | Cotización vencida consultada | Se devuelve `EXPIRED`, sin efectos; confirmar siempre da `QUOTE_EXPIRED` | I | BE-3 |
| TC-COT-06 | Barrido de vencimiento del sistema | `QUOTED` vencida pasa a `EXPIRED` por el sistema, libera nada porque no reservó | I | BE-3 |
| TC-COT-07 | Confirmar con cotización vigente | 200 `CONFIRMED` en una transacción: reserva facturas y cupo, auditoría y mensaje de outbox | I | BE-3 |
| TC-COT-08 | Cambia la tabla de tasas entre cotizar y confirmar | Se usan los valores guardados (decisión 6 del enunciado, AC-026) | I | BE-3 |
| TC-COT-09 | Dos `QUOTED` de la misma factura (revisión de P2) | Confirma la primera; la segunda da 422 `INVOICES_NOT_ELIGIBLE` (`IN_ACTIVE_NEGOTIATION`); una sola reserva | I | BE-3 |

### 4.3 Cupo (RN-11, RN-12, RF-07, RF-X1)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-CUP-01 | Confirmación con fallo de una factura a mitad de la transacción (inyectado) | Rollback total: cupo, facturas y auditoría sin cambios | I | BE-3 |
| TC-CUP-02 | Cupo disponible 30.000,00 y confirmar 30.000,00 | Válido; disponible 0,00 (no negativo) | I | BE-3 |
| TC-CUP-03 | Confirmar un valor mayor al disponible | 409 `INSUFFICIENT_CREDIT` `context.scope=PAYER`, sin efectos | I | BE-3 |
| TC-CUP-04 | N confirmaciones paralelas (más de las que caben) | Disponible nunca negativo; las que no caben dan `INSUFFICIENT_CREDIT` | I | BE-3 |
| TC-CUP-05 | Reservado = suma del valor (12.700,50), no del neto (12.485,50) | Verificado tras ES-01 antes del pago | I | BE-3 |
| TC-CUP-06 | 0 filas afectadas en una liberación o en el paso a `DISBURSED` | La transacción aborta con error interno (revisión de P2) | I | BE-3, BE-4 |
| TC-CUP-07 | Vista del cupo como `SUPPLIER` | Límite y disponible del pagador y los propios límite, reservado y utilizado; sin datos de otros proveedores | I | BE-3 |
| TC-CUP-08 | Vista del cupo como `OPERATOR` | Pagador completo y todos los proveedores. Inicio: 50.000,00 / 0,00 / 0,00 / 50.000,00 | I | BE-2 |
| TC-CUP-09 | Operador asigna 15.000,00 a S-001 | Registrado y auditado (200) | I | BE-3 |
| TC-CUP-10 | S-001 con límite 15.000,00 y reservado 10.000,00 confirma 10.000,00 | 409 `INSUFFICIENT_CREDIT` `context.scope=SUPPLIER` | I | BE-3 |
| TC-CUP-11 | Límite menor que reservado + utilizado | 400 `VALIDATION_ERROR` en el campo `limit` | I | BE-3 |
| TC-CUP-12 | `limit` nulo | Quita el límite; solo cuenta el del pagador | I | BE-3 |

### 4.4 Estados (RN-13, RN-14)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-EST-01 | Las 8 transiciones de la tabla con su actor | Todas se aplican | U | BE-3 |
| TC-EST-02 | Todos los demás pares (origen, destino) | Rechazo `TRANSITION_NOT_ALLOWED` sin cambios | U | BE-3 |
| TC-EST-03 | Transición condicional en la base de datos sobre el estado esperado (competencia entre dos actores) | Solo una gana; la otra recibe error sin cambios | I | BE-3 |
| TC-EST-04 | `CONFIRMED`, `DISBURSING`, `DISBURSEMENT_FAILED` | Cupo y facturas siguen reservados | I | BE-3, BE-4 |
| TC-EST-05 | Proveedor cancela una `CONFIRMED` | `CANCELLED`, se libera cupo y facturas | I | BE-3 |
| TC-EST-06 | Proveedor cancela una `DISBURSING` (el trabajador ya la tomó) | `TRANSITION_NOT_ALLOWED`, sin cambios; gana la primera transición | I | BE-4 |
| TC-EST-07 | `DISBURSED`, `CANCELLED`, `CLOSED`, `EXPIRED` | Utilizado, o libera todo; facturas `NEGOTIATED` o `AVAILABLE` | I | BE-3, BE-4 |
| TC-EST-08 | Consultar una negociación | Estado, facturas, valores, totales y línea de tiempo cronológica | I | BE-3 |

### 4.5 Pago asíncrono (RN-15..RN-17)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-PAG-01 | Referencia de pago | Determinista por negociación; estable entre intentos y reinicios | U | BE-4 |
| TC-PAG-02 | Tesorería simulada pagada dos veces con la misma referencia | Deduplica: una sola fila | I | BE-4 |
| TC-PAG-03 | Mensaje de desembolso entregado dos veces o en paralelo | Un pago; el consumidor verifica estado y referencia | I | BE-4 |
| TC-PAG-04 | Entrega real repetida: liberar el arrendamiento y reprocesar el mismo `message_id` (revisión de P2) | Sin segundo pago ni cambio de estado | I | BE-4 |
| TC-PAG-05 | `TRANSIENT_ERROR` con 3 o más fallas | 3 intentos, no hay cuarto, `DISBURSEMENT_FAILED` | I | BE-4 |
| TC-PAG-06 | `PERMANENT_REJECTION` | 1 intento, `DISBURSEMENT_FAILED` | I | BE-4 |
| TC-PAG-07 | Espera creciente entre intentos | Configurable; se prueba con valores pequeños | U | BE-4 |
| TC-PAG-08 | `TIMEOUT_AFTER_SUCCESS` | Resultado desconocido; se consulta la referencia; no se paga a ciegas; `DISBURSED` | I | BE-4 |
| TC-PAG-09 | Línea de tiempo tras ambigüedad | `AMBIGUITY_DETECTED` y `AMBIGUITY_RESOLVED` con instantes | I | BE-4 |
| TC-PAG-10 | Tesorería que no responde a la consulta (`ITreasuryGateway` falso, revisión de P2) | Queda desconocido; `paymentUnconfirmed = true`; no se paga otra vez | I | BE-4 |
| TC-PAG-11 | Reinicio del trabajador a mitad de desembolso (proceso detenido y arrancado de nuevo) | Resuelve primero lo ambiguo; un solo pago | I | BE-4 |
| TC-PAG-12 | Confirmar con tesorería lenta | La respuesta de confirmar vuelve `CONFIRMED` sin esperar el pago | I | BE-3 |
| TC-PAG-13 | Operador reintenta una `DISBURSEMENT_FAILED` | `DISBURSING`, nuevo ciclo de 3 intentos, misma referencia | I | BE-4 |
| TC-PAG-14 | Operador cierra una `DISBURSEMENT_FAILED` sin pago ejecutado | `CLOSED`, libera todo | I | BE-4 |
| TC-PAG-15 | Cerrar con pago ya aplicado o consulta sin respuesta | 409 `TRANSITION_NOT_ALLOWED` `context.reason` = `PAYMENT_APPLIED` o `PAYMENT_UNCONFIRMED`; sin cambios | I | BE-4 |
| TC-PAG-16 | Reintentar o cerrar una que no está en `DISBURSEMENT_FAILED` | Rechazo sin cambios (`action` = `RETRY` o `CLOSE`) | I | BE-4 |

### 4.6 Idempotencia (RN-18)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-IDE-01 | Cada escritura sin `Idempotency-Key` (simular, confirmar, cancelar, retry, close, límite, ganchos `/dev`) | 400 `IDEMPOTENCY_KEY_REQUIRED` | I | BE-1 |
| TC-IDE-02 | Formato de clave inválido (7 y 129 caracteres, símbolos) | 400 `VALIDATION_ERROR` | I | BE-1 |
| TC-IDE-03 | Misma clave y mismo contenido | Misma respuesta, `Idempotent-Replayed: true`, sin efectos nuevos | I | BE-3 |
| TC-IDE-04 | 20 solicitudes iguales en paralelo | Una sola ejecución; el resto repite o da `REQUEST_IN_PROGRESS` con `Retry-After` | I, M | BE-3 |
| TC-IDE-05 | Misma clave con otro contenido o ruta | 422 `IDEMPOTENCY_KEY_REUSED`, sin efectos | I | BE-3 |
| TC-IDE-06 | Clave a 23 h 59 min con el mismo contenido | Devuelve la guardada; la de 24 h o más puede expirar (reloj movido) | I | BE-3 |
| TC-IDE-07 | La clave de un usuario usada por otro | No se cruzan (unicidad por clave e identidad) | I, S | BE-1 |
| TC-IDE-08 | Falla de negocio con la clave | La respuesta de error también se guarda y se repite igual | I | BE-3 |

### 4.7 Seguridad (RN-19, RN-20)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-SEG-01 | Cada ruta salvo `/health`, `/openapi/v1.json`, `/docs` y `login` sin token | 401 `UNAUTHENTICATED` con `WWW-Authenticate: Bearer` | I | BE-1 |
| TC-SEG-02 | Token vencido (reloj movido) | 401 | I | BE-1 |
| TC-SEG-03 | Token alterado (firma, carga, `alg=none`, otra clave) | 401 | I, S | BE-1 |
| TC-SEG-04 | Login con correo inexistente y con contraseña errónea | Mismo 401 y mismo mensaje | I, S | BE-1 |
| TC-SEG-05 | Rol y proveedor salen del token, nunca del cuerpo ni de parámetros | Un cuerpo con `supplierId` o `role` no cambia el actor | I, S | BE-3 |
| TC-SEG-06 | `OPERATOR` llama `GET /invoices` o `POST /simulate` (rutas de proveedor) | 403 `FORBIDDEN` | I | BE-2 |
| TC-SEG-07 | `SUPPLIER` llama `retry`, `close` y filtro de operador | 403 `FORBIDDEN`, sin cambios | I | BE-4 |
| TC-SEG-08 | `SUPPLIER` llama `PUT /suppliers/{id}/credit-limit` con cualquier cuerpo | 403 `FORBIDDEN` | I, S | BE-3 |
| TC-SEG-09 | S-002 consulta, lista, cancela y confirma lo de S-001 | Respuesta idéntica a la de un id inexistente (código, mensaje, forma, estado HTTP) | I, S | BE-3 |
| TC-SEG-10 | `GET /negotiations` y `GET /credit` como S-002 | Sin rastro de S-001 (ni conteos ni totales) | I, S | BE-3 |
| TC-SEG-11 | Rutas `/dev/*` con `ASPNETCORE_ENVIRONMENT=Production` | 404, la ruta no existe (revisión de P2) | I | BE-4 |
| TC-SEG-12 | `Development` con `Dev:EnableHooks=false` | 404 en `/dev/*` | I | BE-4 |
| TC-SEG-13 | La app arranca con ganchos activos y entorno distinto de Development | No arranca (falla de configuración) | I | BE-4 |
| TC-SEG-14 | Rutas `/dev/*` como `SUPPLIER` | 403 | I | BE-4 |
| TC-SEG-15 | Cada cambio de estado y movimiento de cupo | Fila de auditoría con actor, instante, origen, destino, montos y `correlationId` | I | BE-3 |
| TC-SEG-16 | Intentar editar o borrar la auditoría (SQL directo y código) | Los disparadores lo impiden; el código no expone actualizar ni borrar | I, S | BE-3 |
| TC-SEG-17 | `correlationId` | Mismo valor en el cuerpo de error, la cabecera y los logs; se genera uno si falta o es inválido | I | BE-1 |
| TC-SEG-18 | Logs | Sin tokens, contraseñas ni clave de firma | S | BE-1 |
| TC-SEG-19 | Repositorio e historial | Sin secretos ni datos reales; `.env.example` con marcadores (AC-122) | S | QA-ACC |
| TC-SEG-20 | Código | Sin SDK ni credenciales de AWS (AC-124) | S | QA-ACC |

### 4.8 Contrato y errores (RF-05, RF-08, RF-11)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-API-01 | `GET /negotiations` sin parámetros | Página 1, hasta 20, orden de creación descendente y desempate por id | I | BE-3 |
| TC-API-02 | `page=0`, `pageSize=101` | 400 `VALIDATION_ERROR` por campo | I | BE-3 |
| TC-API-03 | Operador con y sin `status` | Todas las negociaciones, filtro correcto | I | BE-3 |
| TC-API-04 | `GET /openapi/v1.json` en Development | Rutas, métodos, esquemas y códigos coinciden con `docs/api/openapi.yaml` | I | BE-4 |
| TC-API-05 | `/dev/*` en la documentación fuera de Development | No aparecen | I | BE-4 |
| TC-API-06 | Un caso por cada código de `errors.md` | Forma estable: `code`, `message`, `correlationId`, y `fields`, `invoices` o `context` donde aplica | I | BE-1..BE-4 |
| TC-API-07 | Error interno forzado | 500 `INTERNAL_ERROR` sin traza de pila ni detalles | I, S | BE-1 |
| TC-API-08 | Importes y tasas | Texto decimal: montos con 2 decimales, tasas con 4 | I | BE-2 |

### 4.9 Frontend (RF-F1..RF-F6)

| Caso | Entrada | Esperado | Tipo | Ítem |
|---|---|---|---|---|
| TC-FE-01 | Ingreso con los tres usuarios | Sesión con el rol correcto; el token no queda en `localStorage` | E, M | FE-1 |
| TC-FE-02 | Cierre de sesión y guarda de ruta | Limpia el estado; sin token redirige al ingreso | E | FE-1 |
| TC-FE-03 | Lista de facturas | Elegibles seleccionables; no elegibles con motivo y sin selección | E, M | FE-1 |
| TC-FE-04 | Estados carga, error con `correlationId`, vacío | Cada vista los muestra | E | FE-1 |
| TC-FE-05 | Simulación | Valores tal como llegan (sin sumar ni redondear en el cliente) y vigencia restante | E | FE-2 |
| TC-FE-06 | Vigencia agotada | La confirmación se bloquea y se pide simular de nuevo | E | FE-2 |
| TC-FE-07 | Doble clic en Confirmar | Un solo envío; botón deshabilitado en curso | E | FE-2 |
| TC-FE-08 | Recarga durante el envío | La misma `Idempotency-Key` (en `sessionStorage`) en el reintento | E | FE-2 |
| TC-FE-09 | Falla de red y reintento | Misma clave; un solo efecto | E | FE-2 |
| TC-FE-10 | Detalle de negociación en curso | Estado y línea de tiempo se actualizan sin recargar | E, M | FE-3 |
| TC-FE-11 | Lista de negociaciones | Paginada con estado y vacío | E | FE-3 |
| TC-FE-12 | Cupo | Visible en la lista, la simulación y tras confirmar, y se refresca | E | FE-1, FE-2 |
| TC-FE-13 | Tráfico del cliente | Solo ids de facturas; nunca montos, tasas, estados ni rol (AC-078) | E, S | FE-2 |
| TC-FE-14 | Interceptor | Agrega `Authorization`, `X-Correlation-Id` y `Idempotency-Key` solo en escrituras | E | FE-1 |
| TC-FE-15 | Accesibilidad | Etiquetas asociadas, teclado, foco visible, contraste AA, `aria-live="polite"` | M | FE-3 |
| TC-FE-16 | Responsive | Usable a 360 px y en escritorio | M | FE-3 |

## 5. Pruebas pedidas por la revisión de arquitectura (`docs/reviews/architecture-review.md`)

| Prueba | Caso |
|---|---|
| Tesorería que no responde a la consulta de referencia | TC-PAG-10 |
| `/dev/*` bloqueado fuera de Development y con `Dev:EnableHooks=false` | TC-SEG-11..13 |
| Cuerpo con campos de dinero, estado, rol o proveedor | TC-ELI-10, TC-SEG-05 |
| `SUPPLIER` recibe 403 en RF-X1 con cualquier cuerpo | TC-SEG-08 |
| Dos `QUOTED` sobre una factura | TC-COT-09 |
| 0 filas afectadas aborta la transacción | TC-CUP-06 |
| Entrega repetida real con el mismo `message_id` | TC-PAG-04 |
| ES-05 con dos procesos de la API sobre el mismo archivo y el trabajador apagado en uno (límite: misma máquina) | TC-ES-05 (variante), `parallel.ps1` contra dos puertos |
| Escrituras `/dev` sin clave dan `IDEMPOTENCY_KEY_REQUIRED` | TC-IDE-01 |

## 6. Ejecución de la colección `docs/requests/`

| Archivo | Contenido |
|---|---|
| `00-setup.http` | Salud, documentación, ingreso de los tres usuarios, ganchos (reset, reloj, tesorería), consultas, RF-X1 |
| `es-01-04.http` | ES-01..ES-04 y extras (campos extra, lote vacío, id repetido, sin clave, dos `QUOTED`) |
| `es-05-09.http` | ES-05..ES-09 (ES-05 usa `parallel.ps1`) |
| `es-10-12.http` | ES-10..ES-12, aislamiento entre proveedores, token alterado y vencido, ganchos como `SUPPLIER` |
| `parallel.ps1` | ES-03 (20 en paralelo) y ES-05 (dos proveedores a la vez, en bucle). Requiere PowerShell 7 |
| `check-routes.ps1` | Comprueba que cada método y ruta de los `.http` existe en `openapi.yaml` |

Cliente: extensión REST Client (variables `{{...}}` y `# @name`). La contraseña de la semilla se toma de `PRONTOPAGO_SEED_PASSWORD`.
Las claves `Idempotency-Key` son fijas y con nombre para poder repetir una solicitud con la misma clave; si se repite un escenario sin `reset`, cambie el sufijo.
La colección es la evidencia manual de AC-123; la automática es `AcceptanceTests`.

## 7. Entrada y salida

| | Criterio |
|---|---|
| Entrada a QA-ACC | BE-1 aceptado (esqueleto de `AcceptanceTests`, login, reloj, semilla, ganchos). Las pruebas de BE-2..BE-4 se vuelven verdes a medida que aterrizan |
| Salida de VAL-1 | ES-01..ES-12 en verde; vectores del Anexo B exactos; sin secretos; cero pagos dobles en 20 rondas de ES-03 y ES-05 |
| Defecto | Lo encontrado se registra como `FIX-*` para el dueño de la ruta; QA lo verifica de nuevo |
| Evidencia | `docs/test-results.md`: comando exacto, totales, fallidas, `git rev-parse --short HEAD` |

## 8. Riesgos y límites conocidos

| Riesgo | Mitigación |
|---|---|
| El .http no ejercita concurrencia | `parallel.ps1` y pruebas de integración en proceso (TC-CUP-04, TC-IDE-04) |
| SQLite con dos procesos solo vale en una máquina (ADR) | Se declara; TC-ES-05 variante de dos procesos |
| El reloj movido invalida tokens | Las pruebas de ES-11 y ES-12 vuelven a ingresar y restauran el reloj |
| `Worker:InitialDelaySeconds` necesario para observar `CONFIRMED` y duplicados previos al pago | Configuración de prueba documentada en `docs/api/README.md` |
| PowerShell 7 no está instalado en todas las máquinas | `parallel.ps1` se validó solo por sintaxis; el `curl` del README sirve de respaldo |
| Los casos TC-* se derivan de contratos sin código | Cuando exista código, QA ajusta los nombres de prueba y deja el id TC en cada una |

