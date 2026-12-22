# AI_USAGE: borrador del ítem BE-2

- **Ítem:** BE-2, dominio financiero RN-01..RN-10, calendario y fecha valor, elegibilidad, cotización; RF-01, RF-02, RF-07; hallazgos de REV-BE-1.
- **Herramienta y modelo:** Kiro Crew, agente `kirocrew-worker` con el rol `pp-backend-engineer`. Modelo: selección automática del servidor (no se conoce el nombre exacto).
- **Rama:** `feature/backend-be-2` (sobre `feature/backend-be-1`).

## Prompt recibido (seed, anonimizado)

Despachado por la sesión Conductor: dominio financiero con `decimal` y redondeo mitad hacia arriba una vez por factura y componente; calendario hábil y fecha valor con festivos por configuración; plazo y tasa por tramo; elegibilidad con un motivo por elemento; cotización con vencimiento a 15 minutos o 00:00 UTC-5; simular sin reservar; rutas RF-01, RF-02 y RF-07 como el contrato; ítems con `is_active = 0`; pruebas con los vectores del Anexo B y 0,005 a 0,01. Después se añadió la revisión REV-BE-1: resolver A-01 (respuesta de idempotencia en la misma transacción que el efecto) y aplicar M, B si son baratos.

## Resultado

- Dominio: `Money`, `PricingCalculator`, `RateTable`, `BusinessCalendar`, `QuotePolicy`, `Eligibility`.
- Casos de uso: `InvoiceQueryService` (RF-01), `SimulateService` (RF-02), `CreditService` (RF-07).
- Migración `Quotes`: `negotiations`, `negotiation_items` e índice único parcial por `is_active = 1`.
- A-01 y M-01: `IIdempotencyScope`. El caso de uso guarda la respuesta como COMPLETED dentro de la transacción de los efectos. Se quitó el atajo de ADR-006 p.6.
- B-01: sin `sub`, el middleware falla cerrado.
- Pruebas nuevas: dominio (vectores del Anexo B, 0,005 a 0,01, tramos, calendario, elegibilidad, vencimiento) e integración (rutas, ES-01, ES-02, idempotencia atómica, `REQUEST_IN_PROGRESS`, CORS en errores).

## Verificación hecha por el agente

- `dotnet build backend/ProntoPago.sln` y `dotnet test backend/ProntoPago.sln` ejecutados en serie (totales en el informe final).
- Una prueba descarta la finalización del middleware y comprueba que la fila ya está COMPLETED y que el reintento repite la respuesta.
- Revisión del diff en busca de secretos antes de cada commit.

## Decisión del candidato

(Lo escribe el candidato al consolidar en `AI_USAGE.md`.)
