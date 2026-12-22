---
inclusion: always
---

# Reglas de negocio RN-01 a RN-20 (texto literal)

Copia literal de la sección 2 de `docs/source/prueba-tecnica.md`. **No se edita, no se
resume y no se reinterpreta.** Cualquier cambio de texto o de alcance de una regla
requiere aprobación explícita del usuario, registrada por Conductor en el ledger, y
se documenta como supuesto en `docs/assumptions.md` (nunca aquí).

Lo que una regla no defina se decide como **supuesto** (`docs/assumptions.md`, luego
`README.md`). Un supuesto nunca puede contradecir el texto de abajo.

## Cálculo

| Id | Regla |
|---|---|
| RN-01 | Solo USD, 2 decimales, aritmética decimal exacta. El descuento y la comisión se redondean **una vez por factura**, con **mitad hacia arriba** (0,005 sube a 0,01). Los totales suman valores ya redondeados. |
| RN-02 | **Fecha valor:** hoy si es día hábil. Si no, el siguiente día hábil (lunes a viernes, sin festivos del Anexo A). |
| RN-03 | **Plazo** = días calendario entre la fecha valor y el vencimiento. |
| RN-04 | **Tasa anual:** según el plazo, con la tabla del Anexo A. Aplica a la factura completa. |
| RN-05 | **Descuento** = valor × tasa × plazo / 360. |
| RN-06 | **Comisión** = el mayor entre 2,00 y valor × 0,5 %. |
| RN-07 | **Neto** = valor − descuento − comisión. Es lo que se paga al proveedor y debe ser mayor que 0. |

## Elegibilidad y cupo

| Id | Regla |
|---|---|
| RN-08 | Una factura es elegible si: está `AVAILABLE`, es del proveedor, su plazo está entre 10 y 120 días, vale 100,00 o más y no está en una negociación activa. |
| RN-09 | Una negociación tiene de 1 a 50 facturas del mismo proveedor, sin repetidas. Es **todo o nada**: si una falla, se rechaza todo y se explica el motivo de **cada** factura. |
| RN-10 | **Simular** no reserva nada. La cotización se guarda y vence a los 15 minutos o al cambiar el día hábil. |
| RN-11 | **Confirmar** revalida todo y, en **una sola operación atómica**, reserva el cupo y las facturas. Usa los valores de la cotización. |
| RN-12 | El cupo reservado es la **suma del valor de las facturas** (no del neto). Disponible = límite − reservado − utilizado, y **nunca es negativo**, ni con muchas confirmaciones simultáneas. |

## Estados

| Id | Regla |
|---|---|
| RN-13 | Solo se permiten las transiciones de la tabla. Las demás se rechazan sin cambiar nada. |
| RN-14 | Efectos: en `CONFIRMED`, `DISBURSING` y `DISBURSEMENT_FAILED` el cupo y las facturas siguen reservados. En `DISBURSED` el cupo pasa a utilizado y las facturas a `NEGOTIATED`. En `CANCELLED`, `CLOSED` y `EXPIRED` se libera todo. |

| Desde | Hacia | Quién |
|---|---|---|
| `QUOTED` | `CONFIRMED` | Proveedor |
| `QUOTED` | `EXPIRED` | Sistema |
| `CONFIRMED` | `DISBURSING` | Sistema |
| `CONFIRMED` | `CANCELLED` | Proveedor |
| `DISBURSING` | `DISBURSED` | Sistema (tesorería confirma) |
| `DISBURSING` | `DISBURSEMENT_FAILED` | Sistema (reintentos agotados o rechazo definitivo) |
| `DISBURSEMENT_FAILED` | `DISBURSING` | Operador reintenta |
| `DISBURSEMENT_FAILED` | `CLOSED` | Operador cierra |

## Pago, repeticiones y seguridad

| Id | Regla |
|---|---|
| RN-15 | El pago de una negociación ocurre **como máximo una vez**, aunque haya reintentos, mensajes repetidos o respuestas perdidas. |
| RN-16 | Hasta 3 intentos por ciclo, con espera creciente (configurable). Un rechazo definitivo no se reintenta. |
| RN-17 | Si tesorería no responde, el resultado es **desconocido**. Antes de reintentar hay que averiguar el estado real. |
| RN-18 | Toda escritura exige la cabecera `Idempotency-Key`. Misma clave y mismo contenido: misma respuesta, sin efectos nuevos, también en solicitudes paralelas. Misma clave y otro contenido: error. Sin clave: error. Vigencia mínima: 24 horas. |
| RN-19 | Toda ruta (salvo la de salud) exige un JWT válido. Roles: `SUPPLIER` y `OPERATOR`. Un proveedor solo ve lo suyo. El backend decide la autorización. El cliente envía solo identificadores de facturas, nunca montos, tasas ni estados. |
| RN-20 | Cada cambio de estado y cada movimiento de cupo deja un registro que no se edita ni se borra: quién, cuándo, de qué a qué estado y un identificador de correlación que también sale en los logs. |

## Datos de referencia que las reglas usan (Anexo A, literal)

- Pagador **P-001**, Corporación Ancla Demo S.A.: cupo límite 50.000,00. Reservado 0,00. Utilizado 0,00.
- Tasas por plazo: 10 a 30 días → 9,00 %; 31 a 60 → 10,50 %; 61 a 90 → 12,00 %; 91 a 120 → 13,50 %.
- Festivos: `2026-03-09` y `2026-05-01`.
- Reloj de referencia: **lunes 2026-03-02 10:00 (UTC-5)**, fijable por configuración.
- Facturas, proveedores y usuarios: tabla del Anexo A en `docs/source/prueba-tecnica.md`.

## Vectores obligatorios (Anexo B, literal; fecha valor 2026-03-02)

| Factura | Plazo | Tasa | Descuento | Comisión | Neto |
|---|---:|---:|---:|---:|---:|
| INV-001 | 45 | 10,50 % | 131,25 | 50,00 | 9.818,75 |
| INV-002 | 30 | 9,00 % | 18,75 | 12,50 | 2.469,25 |
| INV-004 | 10 | 9,00 % | 0,50 | 2,00 | 197,50 |
