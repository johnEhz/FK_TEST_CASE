---
inclusion: always
---

# Principios arquitectónicos (obligatorios para todos los agentes)

Estos principios acotan el diseño. Las decisiones concretas (motor de base de datos,
nombres de rutas, esquema) las toma `pp-solution-architect` en la Fase 2 y quedan en
`docs/architecture-decisions.md` (ADR) y en los contratos de `docs/api/`. Una vez
aprobados en la puerta G2 del plan, **son vinculantes** para backend, frontend y QA.

## 1. Forma de la solución

- **Un solo desplegable backend**: un proceso ASP.NET Core (.NET 8) que expone la API
  y hospeda el trabajador asíncrono (`BackgroundService`). Sin microservicios.
- Capas con dependencias hacia adentro: `Api` → `Application` → `Domain`;
  `Infrastructure` implementa los puertos de `Application`. Máximo cuatro proyectos de
  producción más los de pruebas. El dominio no referencia EF Core, ASP.NET ni el reloj
  del sistema.
- Frontend Angular separado en `/frontend`, que solo habla con la API.
- La tesorería simulada es un **adaptador detrás de un puerto** (`ITreasuryGateway` o
  equivalente) con su propio registro persistente de pagos ejecutados.
- Nada de AWS en el código. AWS existe solo como vista 2 de `ARCHITECTURE.md`.

## 2. Invariantes que el diseño debe garantizar (y cómo, como mínimo)

| Invariante | Regla | Mecanismo mínimo exigido |
|---|---|---|
| Dinero exacto | RN-01 | `decimal` en todo el camino (dominio, DTO, columna con escala 2 o más). Redondeo una vez por factura con mitad hacia arriba. |
| Cupo nunca negativo | RN-12 | La reserva se hace con una **escritura condicional atómica en la base de datos** (actualización con condición de disponible, bloqueo de fila o equivalente) dentro de la misma transacción que reserva facturas, crea la negociación y escribe auditoría. Nunca "leer, comparar en memoria y escribir" sin bloqueo. Debe seguir siendo correcto con varias instancias. |
| Todo o nada | RN-09, RN-11 | Una transacción por confirmación. Si una factura falla, rollback total y motivo por factura. |
| Factura en una sola negociación activa | RN-08 | Restricción de unicidad o reserva condicional en base de datos, no solo validación previa. |
| Idempotencia de escrituras | RN-18 | Tabla de claves con unicidad sobre (clave, identidad del llamador), hash canónico del contenido, estado `IN_PROGRESS`/`COMPLETED`, respuesta guardada y expiración de al menos 24 h. La clave se registra de forma atómica antes del efecto, para cubrir solicitudes paralelas. |
| Pago como máximo una vez | RN-15 | Referencia de pago determinista por negociación (estable entre intentos y reinicios). La tesorería simulada deduplica por referencia. El trabajador toma el trabajo con un bloqueo o arrendamiento en base de datos. |
| Resultado desconocido | RN-17 | Tras timeout o error sin respuesta, el siguiente paso es **consultar el estado por referencia**, nunca volver a pagar a ciegas. La línea de tiempo registra la ambigüedad y su resolución. |
| Mensajes repetidos | 4.4, ES-09 | El consumidor es idempotente: verifica estado y referencia antes de actuar. Un duplicado no paga ni cambia estado. |
| Reinicio a mitad de desembolso | Decisión 5 | El estado y los mensajes pendientes viven en la base de datos (outbox o tabla de trabajos). Al arrancar, el trabajador retoma lo pendiente y resuelve primero lo ambiguo. |
| Transiciones válidas | RN-13 | Una sola máquina de estados en el dominio. Una transición no listada devuelve error y no cambia nada. Las transiciones en base de datos son condicionales sobre el estado esperado. |
| Auditoría inmutable | RN-20 | Tabla solo de inserción para cambios de estado y movimientos de cupo: actor, instante, estado origen y destino, montos de cupo, `correlationId`. El código no expone actualización ni borrado de esa tabla. |
| Autorización en backend | RN-19 | JWT validado en cada ruta salvo salud. El rol y el proveedor salen del token, nunca del cuerpo. El cliente envía solo identificadores de facturas. |
| Sin fuga de existencia | ES-11 | Un recurso de otro proveedor responde igual que uno inexistente. |

## 3. Reloj y calendario

- Toda lectura de la hora pasa por un único proveedor (`TimeProvider` de .NET 8 o un
  puerto `IClock`). La hora se puede **fijar por configuración**; el valor de
  referencia es `2026-03-02T10:00:00-05:00`.
- El calendario hábil (lunes a viernes, festivos del Anexo A) y la zona horaria del
  negocio (UTC-5) son configuración, no constantes dispersas.
- La hora exacta de cambio de día hábil y el trato de una cotización de las 23:59 son
  decisiones obligatorias del ADR (sección 7 del enunciado).

## 4. Asíncrono

- Mecanismo local con entrega al menos una vez. Valor por defecto recomendado: tabla de
  outbox o de trabajos en la misma base de datos, escrita en la misma transacción que
  confirma, consumida por un `BackgroundService`. Un broker externo solo si el ADR
  justifica que aporta algo que esta opción no da.
- Reintentos: hasta 3 intentos por ciclo con espera creciente configurable (RN-16).
  Un rechazo definitivo no se reintenta.
- Confirmar responde sin esperar el desembolso (RF-03).

## 5. Contratos API

- Los contratos aprobados viven en `docs/api/` (OpenAPI 3 y una guía de errores). La
  documentación generada en tiempo de ejecución (RF-11) debe coincidir con ellos.
- Formato de error estable: código legible, mensaje, detalle por campo o por factura,
  y `correlationId`. Debe distinguir, como mínimo: datos inválidos, sin autenticar, sin
  permiso, no encontrado, factura no elegible, cupo insuficiente, cotización vencida,
  transición no permitida, falta de clave, clave reutilizada con otro contenido y
  solicitud idéntica aún en proceso.
- Toda escritura recibe `Idempotency-Key`. Toda respuesta y todo log llevan el
  identificador de correlación.
- **Cambiar un contrato aprobado requiere un pedido a Conductor** (estado `question`)
  y la aprobación registrada. Ni backend ni frontend lo cambian por su cuenta.

## 6. Simplicidad

- Elegir la opción más simple que cumpla la invariante y justificarla en un ADR.
- Sin capas genéricas "por si acaso" (repositorios genéricos, buses internos, CQRS
  completo, event sourcing) salvo que un ADR muestre la regla que lo exige.
- Toda decisión arquitectónica relevante queda en `docs/architecture-decisions.md` con:
  contexto, opciones consideradas, decisión, consecuencias y regla RN/ES que atiende.
