---
name: financial-domain
description: Reglas financieras del pronto pago de facturas (RN-01 a RN-12) - aritmetica decimal exacta, redondeo mitad hacia arriba una vez por factura, descuento, comision, neto, tasa segun plazo, fecha valor con dias habiles y festivos, vigencia de cotizaciones y vectores del Anexo B. Usar al definir, implementar, probar o revisar cualquier calculo de dinero, fechas, elegibilidad o cotizacion.
---

# financial-domain

## Cuándo usar esta skill

- Al escribir o revisar requisitos, criterios de aceptación o supuestos sobre cálculo,
  fechas, elegibilidad o cupo.
- Al implementar el dominio (cotización, elegibilidad, cupo) o sus pruebas.
- Al revisar que el frontend no recalcula dinero.
- Ante cualquier duda de redondeo, plazo o tasa: aquí está el procedimiento y los
  vectores para comprobarlo.

Fuente de verdad: `.kiro/steering/business-rules.md` (texto literal). Si esta skill y
ese archivo difieren, manda el archivo de reglas.

## 1. Aritmética y redondeo (RN-01)

- Moneda única USD, 2 decimales. En C# todo es `decimal` (sufijo `m` en literales).
  Nunca `double`/`float`, ni siquiera para tasas o porcentajes intermedios.
- **Redondeo mitad hacia arriba, una vez por factura y por componente**: el descuento se
  calcula con precisión completa y se redondea una vez; la comisión igual. No se redondea
  ningún resultado intermedio.
- En .NET, para valores positivos, "mitad hacia arriba" es
  `Math.Round(x, 2, MidpointRounding.AwayFromZero)`.
  - `Math.Round(x, 2)` sin modo usa `ToEven` (bancario): 7,545 → 7,54. **Incorrecto.**
  - `MidpointRounding.ToPositiveInfinity` es techo, no mitad hacia arriba: 7,541 → 7,55. **Incorrecto.**
- Totales del lote = suma de los valores **ya redondeados** de cada factura.
- Neto por factura = valor − descuento redondeado − comisión redondeada (ya queda en 2
  decimales; no se vuelve a redondear).

## 2. Fórmulas (RN-03 a RN-07)

```
fechaValor  = hoy si es hábil; si no, siguiente día hábil           (RN-02)
plazo       = días calendario de fechaValor a vencimiento            (RN-03)  // vencimiento.DayNumber - fechaValor.DayNumber
tasaAnual   = tabla por plazo (abajo)                                (RN-04)
descuento   = Round( valor × tasaAnual × plazo / 360 )               (RN-05)  // multiplicar todo y dividir al final
comision    = Round( max(2,00 ; valor × 0,005) )                     (RN-06)
neto        = valor − descuento − comision ; debe ser > 0            (RN-07)
```

Tabla de tasas (Anexo A), límites inclusivos:

| Plazo (días) | Tasa anual | `decimal` |
|---|---:|---:|
| 10 a 30 | 9,00 % | `0.09m` |
| 31 a 60 | 10,50 % | `0.105m` |
| 61 a 90 | 12,00 % | `0.12m` |
| 91 a 120 | 13,50 % | `0.135m` |

Fuera de 10..120 no hay tasa: la factura no es elegible (RN-08), no es un error de cálculo.

Implementación de referencia (dominio puro, sin E/S):

```csharp
public static class Money
{
    public static decimal RoundHalfUp(decimal x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
}

public static decimal Discount(decimal value, decimal annualRate, int termDays)
    => Money.RoundHalfUp(value * annualRate * termDays / 360m);

public static decimal Commission(decimal value)
    => Money.RoundHalfUp(Math.Max(2.00m, value * 0.005m));
```

## 3. Fecha valor y días hábiles (RN-02)

- Día hábil: lunes a viernes que no sea festivo. Festivos del Anexo A: `2026-03-09`,
  `2026-05-01` (configurables).
- "Hoy" es la fecha local de negocio (UTC-5) del reloj inyectado, no la fecha UTC.
  2026-03-02 10:00 −05:00 es lunes → fecha valor 2026-03-02.
- Ejemplos: sábado 2026-03-07 → lunes 2026-03-09 es festivo → **martes 2026-03-10**.
  Lunes 2026-03-09 → 2026-03-10. Viernes 2026-05-01 (festivo) → lunes 2026-05-04.
- Usar `DateOnly` y aritmética de `DayNumber`; nunca restar `DateTime` con horas.

## 4. Elegibilidad (RN-08, RN-09)

Una factura es elegible si se cumplen todas; si no, se informa **cada** motivo aplicable
con un código estable:

| Condición | Código sugerido |
|---|---|
| estado `AVAILABLE` | `INVOICE_NOT_AVAILABLE` (BLOCKED, NEGOTIATED, ...) |
| pertenece al proveedor del token | `INVOICE_NOT_FOUND` (no revelar que existe, ES-11) o `INVOICE_NOT_OWNED` según ADR |
| 10 ≤ plazo ≤ 120 | `TERM_OUT_OF_RANGE` |
| valor ≥ 100,00 | `AMOUNT_BELOW_MINIMUM` |
| no está en negociación activa | `INVOICE_IN_ACTIVE_NEGOTIATION` |

Lote: 1 a 50 facturas, sin repetidas, todas del mismo proveedor. **Todo o nada**: con una
sola falla se rechaza el lote y la respuesta lista el motivo de cada factura fallida.

## 5. Cotización y vigencia (RN-10, RN-11)

- Simular **no reserva nada**. Guarda una cotización con: facturas, valores, fecha valor,
  plazo, tasa, descuento, comisión, neto por factura, totales, creada en, vence en.
- Vence a los **15 minutos** o **al cambiar el día hábil**, lo primero que ocurra.
  Recomendación para el ADR: `expiresAt = min(createdAt + 15 min, siguiente medianoche
  local UTC-5)` y, al confirmar, exigir además que la fecha valor calculada ahora sea la
  misma de la cotización. Una cotización de las 23:59 vence a las 00:00.
- Confirmar **revalida todo** (vigencia, elegibilidad, propiedad, estado, cupo) y usa los
  **valores guardados en la cotización**. Si la tabla de tasas cambió entre cotizar y
  confirmar, una cotización vigente conserva su tasa (RN-11).
- Cupo reservado = **suma del valor** de las facturas (no del neto). Disponible = límite −
  reservado − utilizado, nunca negativo (RN-12).

## 6. Vectores

### Obligatorios (Anexo B, fecha valor 2026-03-02) — deben dar exacto

| Factura | Valor | Vence | Plazo | Tasa | Descuento | Comisión | Neto |
|---|---:|---|---:|---:|---:|---:|---:|
| INV-001 | 10000.00 | 2026-04-16 | 45 | 10,50 % | 131.25 | 50.00 | 9818.75 |
| INV-002 | 2500.50 | 2026-04-01 | 30 | 9,00 % | 18.75 | 12.50 | 2469.25 |
| INV-004 | 200.00 | 2026-03-12 | 10 | 9,00 % | 0.50 | 2.00 | 197.50 |

### Derivados (calculados con las reglas; **no son del Anexo B**: verificarlos a mano antes de usarlos como prueba)

| Factura | Plazo | Tasa | Bruto descuento | Descuento | Comisión | Neto | Qué prueba |
|---|---:|---:|---:|---:|---:|---:|---|
| INV-003 (1006.00, 2026-04-01) | 30 | 9,00 % | 7.545 | **7.55** | 5.03 | 993.42 | Mitad hacia arriba; con bancario daría 7.54 |
| INV-010 (7500.00, 2026-04-20) | 49 | 10,50 % | 107.1875 | 107.19 | 37.50 | 7355.31 | Redondeo de 4 decimales |
| INV-008 (4200.00, 2026-05-29) | 88 | 12,00 % | 123.2 | 123.20 | 21.00 | 4055.80 | Tramo 61-90 |
| INV-009 (12000.00, 2026-06-10) | 100 | 13,50 % | 450 | 450.00 | 60.00 | 11490.00 | Tramo 91-120 |
| INV-011 / INV-012 (30000.00, 2026-04-15) | 44 | 10,50 % | 385 | 385.00 | 150.00 | 29465.00 | ES-05: 30000 + 30000 > 50000 |

No elegibles con fecha valor 2026-03-02: INV-005 (plazo 4), INV-006 (plazo 212),
INV-007 (`NEGOTIATED`), INV-013 (`BLOCKED`), y para S-001 las facturas de S-002.

Lote ES-01 sugerido (INV-001 + INV-002 + INV-004): valor 12700.50, descuento 150.50,
comisión 64.50, neto 12485.50, cupo reservado 12700.50.

## Errores que debe evitar

- Usar `double`, `float` o `Math.Round` sin `MidpointRounding.AwayFromZero`.
- Redondear el producto intermedio (`valor × tasa`) o dividir por 360 antes de multiplicar
  por el plazo y luego redondear varias veces.
- Redondear el total del lote en vez de sumar valores redondeados por factura.
- Calcular el plazo desde "hoy" en vez de desde la fecha valor, o con `DateTime` y horas.
- Tomar la fecha en UTC: a las 20:00 −05:00 en UTC ya es el día siguiente.
- Aceptar montos, tasas, plazos o estados enviados por el cliente.
- Recalcular la cotización al confirmar con la tasa vigente en vez de usar la guardada.
- Reservar cupo por el neto en vez de por el valor.
- Mostrar en el frontend un total calculado en el navegador.
