# Criterios de aceptación y trazabilidad

- Ítem: P1-BA. Dueño: `pp-business-analyst`.
- Formato: Dado / Cuando / Entonces. Cada criterio tiene id `AC-xxx` y un nivel de verificación sugerido: U (unitaria de dominio), I (integración con API y base real), E (extremo a extremo con frontend), M (manual o revisión).
- Reloj de referencia en todos los criterios: lunes 2026-03-02 10:00 (UTC-5), fecha valor 2026-03-02, cupo 50.000,00 / reservado 0,00 / utilizado 0,00, salvo que se indique otro. Ids de datos: Anexo A. Valores del Anexo B marcados "Anexo B"; los demás son **derivados** y muestran el cálculo en `docs/requirements.md` sección 4.
- Los códigos de error (por ejemplo `INVOICE_NOT_FOUND`) son nombres de referencia. Los códigos finales los fija el contrato de `docs/api/`; el criterio exige que cada caso sea distinguible.
- Los criterios que dependen de un supuesto lo citan. Si el usuario no aprueba el supuesto en G1, el criterio se ajusta a la alternativa indicada en `docs/assumptions.md`.
- SUP-03 y SUP-10 están resueltos por el usuario. Los criterios AC-082 y AC-083 dependen de SUP-21 (extensión aprobada por el usuario, de prioridad menor).
- Estado de verificación de todos los criterios: **no verificado** (aún no hay código). QA registra la evidencia en `docs/test-results.md`.

## 1. Cálculo (RN-01..RN-07)

| Id | Criterio | Nivel |
|---|---|---|
| AC-001 | Dado fecha valor 2026-03-02, cuando se cotizan INV-001, INV-002 e INV-004, entonces los resultados son exactamente los del Anexo B: INV-001 plazo 45, tasa 10,50 %, descuento 131,25, comisión 50,00, neto 9.818,75; INV-002 plazo 30, tasa 9,00 %, descuento 18,75, comisión 12,50, neto 2.469,25; INV-004 plazo 10, tasa 9,00 %, descuento 0,50, comisión 2,00, neto 197,50. | U, I |
| AC-002 | Dado INV-003 (1.006,00, plazo 30, derivado), cuando se calcula el descuento (7,545 exacto), entonces el resultado es 7,55 (mitad hacia arriba) y no 7,54. La comisión es 5,03 y el neto 993,42. | U |
| AC-003 | Dado el lote INV-001 + INV-002 + INV-004, cuando se cotiza, entonces los totales suman los valores ya redondeados por factura: valor 12.700,50; descuento 150,50; comisión 64,50; neto 12.485,50 (derivado). Ningún total se redondea por separado. | U, I |
| AC-004 | Dado INV-010 (derivado), cuando se calcula, entonces el descuento bruto 107,1875 se redondea una sola vez a 107,19 y el neto es 7.355,31. | U |
| AC-005 | Dado cualquier cálculo, cuando se inspeccionan dominio, DTO y columnas de dinero, entonces no se usa punto flotante binario en montos, tasas ni cálculos y las columnas tienen escala 2 o más. | M |
| AC-006 | Dado el reloj de referencia (lunes hábil), cuando se calcula la fecha valor, entonces es 2026-03-02. Dado sábado 2026-03-07, es martes 2026-03-10 (el lunes 03-09 es festivo). Dado lunes 2026-03-09, es 2026-03-10. Dado viernes 2026-05-01 (festivo), es lunes 2026-05-04. (derivados) | U |
| AC-007 | Dado un instante 2026-03-03T02:00:00Z (que es 2026-03-02 21:00 en UTC-5), cuando se calcula "hoy", entonces es 2026-03-02 (fecha local del negocio, no UTC). | U |
| AC-008 | Dado el reloj fijado en sábado 2026-03-07 e INV-004 (vence 2026-03-12), cuando se calcula el plazo, entonces se cuenta desde la fecha valor 2026-03-10: plazo 2, y la factura no es elegible por plazo. El plazo no se cuenta desde "hoy". (derivado) | U, I |
| AC-009 | Dados plazos 10, 30, 31, 60, 61, 90, 91 y 120, cuando se busca la tasa, entonces son 9,00 %, 9,00 %, 10,50 %, 10,50 %, 12,00 %, 12,00 %, 13,50 % y 13,50 %. INV-008 (plazo 88) usa 12,00 % e INV-009 (plazo 100) usa 13,50 %. La tasa aplica a la factura completa. (derivado) | U |
| AC-010 | Dado el descuento = valor x tasa x plazo / 360 con todo en precisión completa y redondeo al final, cuando se calculan INV-008 (123,20) e INV-009 (450,00), entonces coinciden. (derivado) | U |
| AC-011 | Dada la comisión = el mayor entre 2,00 y valor x 0,5 %, cuando el valor es 200,00 entonces es 2,00; cuando es 400,00 entonces es 2,00 (igual); cuando es 10.000,00 entonces es 50,00; cuando es 2.500,50 entonces es 12,50 (12,5025 redondeado). (derivado) | U |
| AC-012 | Dado el neto = valor − descuento − comisión, cuando una factura elegible de 100,00 a 120 días da un neto de 93,50 (derivado), entonces es mayor que 0. Si un caso diera neto menor o igual a 0, entonces la factura no se cotiza y se informa. | U |

## 2. Elegibilidad y lote (RN-08, RN-09, RF-01)

| Id | Criterio | Nivel |
|---|---|---|
| AC-013 | Dado S-001 y el reloj de referencia, cuando lista sus facturas (RF-01), entonces son elegibles INV-001, INV-002, INV-003, INV-004, INV-008, INV-009 e INV-012, y no lo son INV-005 (plazo 4, fuera de rango), INV-006 (plazo 212, fuera de rango), INV-007 (`NEGOTIATED`) e INV-013 (`BLOCKED`), cada una con su motivo. No aparecen INV-010 ni INV-011. | I |
| AC-014 | Dados los límites (SUP-01), cuando el plazo es 9 o 121 o el valor 99,99, entonces no es elegible; cuando el plazo es 10 o 120 o el valor 100,00, entonces es elegible. (derivado, con facturas sintéticas) | U |
| AC-015 | Dada una factura con varias condiciones incumplidas, cuando se evalúa, entonces se informan todos los motivos aplicables con códigos estables, no solo el primero. | U, I |
| AC-016 | Dada INV-001 en una negociación `CONFIRMED`, cuando S-001 lista sus facturas, entonces INV-001 no es elegible por estar en una negociación activa (SUP-02). Dada una cotización `QUOTED` de INV-001, entonces sigue elegible. | I |
| AC-017 | Dado un lote de 0 facturas, de 51 o con una factura repetida, cuando se simula, entonces se rechaza por datos inválidos sin efectos. Un lote de 1 y uno de 50 son válidos. (derivado) | I |
| AC-018 | Dado un lote con facturas de dos proveedores, cuando S-001 lo simula, entonces la factura del otro proveedor se rechaza como no encontrada (SUP-04) y se rechaza todo el lote. | I |
| AC-019 | Dado un lote con una factura inválida, cuando se simula o se confirma, entonces se rechaza todo y la respuesta lista el motivo de cada factura fallida, no solo de la primera. No queda cotización, reserva ni cambio de cupo por ese intento. | I |
| AC-020 | Dado un cuerpo que incluya montos, tasas, estados, rol o proveedor, cuando se envía a cualquier ruta, entonces esos campos no se aceptan ni se usan. Solo cuentan los ids de facturas y la identidad del token. | I |

## 3. Cotización y confirmación (RN-10, RN-11, RN-12, RF-02, RF-03)

| Id | Criterio | Nivel |
|---|---|---|
| AC-021 | Dado un lote válido, cuando se simula, entonces se guarda una cotización `QUOTED` con detalle por factura, totales, fecha valor, plazo, tasa y vigencia, y no cambian el cupo ni el estado de las facturas (RN-10). | I |
| AC-022 | Dada una cotización creada a las 10:00, cuando se confirma a las 10:14:59, entonces es válida; cuando se confirma a las 10:15:00, entonces falla por vigencia (SUP-15). | I |
| AC-023 | Dada una cotización creada a las 23:59, cuando se confirma a las 00:00 del día siguiente, entonces falla por vigencia (SUP-03, sin corte a mediodía: una cotización creada a las 11:50 sigue vigente a las 12:00 y vence a las 12:05). Dada una cotización creada el sábado, cuando se confirma el lunes, entonces falla porque pasaron más de 15 minutos. | I |
| AC-024 | Dada una cotización vencida, cuando se confirma, entonces devuelve el error de vigencia y no cambia cupo ni facturas. La negociación se ve como `EXPIRED` (SUP-05). | I |
| AC-025 | Dada una cotización vigente y una factura que dejó de estar disponible desde que se cotizó (otra cotización ya confirmada), cuando se confirma, entonces falla la revalidación con el motivo por factura y no hay efectos. | I |
| AC-026 | Dada una cotización vigente, cuando cambia la tabla de tasas antes de confirmar, entonces la confirmación usa los valores guardados de la cotización (SUP-17). | I |
| AC-027 | Dada una confirmación válida, cuando se ejecuta, entonces en una sola operación atómica se reserva el cupo, se reservan las facturas, la negociación pasa a `CONFIRMED` y se audita. Si cualquier paso falla, no queda ningún efecto parcial. | I |
| AC-028 | Dado el lote de ES-01 confirmado, cuando se consulta el cupo, entonces reservado es 12.700,50 (suma del valor, no del neto 12.485,50) y disponible es 37.299,50. | I |
| AC-029 | Dado un cupo disponible de 30.000,00 y una confirmación por 30.000,00, cuando se confirma, entonces es válido y el disponible queda en 0,00. Con una por 30.000,01, entonces falla por cupo insuficiente. (derivado) | I |
| AC-030 | Dadas N confirmaciones simultáneas cuya suma excede el disponible, cuando se ejecutan en paralelo, entonces el disponible nunca es negativo y reservado + utilizado nunca supera el límite, también con varias instancias. | I |
| AC-031 | Dada una confirmación aceptada, cuando se mide la respuesta con tesorería lenta, entonces la respuesta devuelve `CONFIRMED` sin esperar el desembolso. | I |

## 4. Estados (RN-13, RN-14, RF-04, RF-06)

| Id | Criterio | Nivel |
|---|---|---|
| AC-032 | Dadas las 8 transiciones de la tabla de RN-13, cuando se ejecuta cada una con el actor indicado, entonces se aplica. | U, I |
| AC-033 | Dados todos los demás pares estado origen y destino, cuando se intenta una transición, entonces se rechaza con "transición no permitida" y no cambia estado, cupo, facturas ni auditoría. | U, I |
| AC-034 | Dada una negociación `CONFIRMED`, `DISBURSING` o `DISBURSEMENT_FAILED`, cuando se consulta el cupo y las facturas, entonces el cupo y las facturas siguen reservados. | I |
| AC-035 | Dada una negociación que pasa a `DISBURSED`, cuando termina, entonces el cupo reservado pasa a utilizado por la suma del valor y las facturas pasan a `NEGOTIATED`. | I |
| AC-036 | Dada una negociación que pasa a `CANCELLED`, `CLOSED` o `EXPIRED`, cuando termina, entonces el cupo se libera y las facturas vuelven a `AVAILABLE` y vuelven a ser elegibles. | I |
| AC-037 | Dada una negociación `CONFIRMED` del proveedor, cuando la cancela, entonces pasa a `CANCELLED` y se libera todo (RF-06). | I |
| AC-038 | Dada una negociación en `DISBURSING` (el trabajador ya la tomó), cuando el proveedor la cancela, entonces se rechaza sin cambios y solo gana una de las dos transiciones concurrentes (SUP-07). | I |
| AC-039 | Dado un proveedor y una negociación de otro proveedor, cuando intenta cancelarla, entonces la respuesta es la de un recurso inexistente (RN-19, ES-11). | I |
| AC-040 | Dada una negociación existente, cuando se consulta (RF-04), entonces devuelve estado, facturas, valores, totales y una línea de tiempo cronológica con instante, actor, estados origen y destino, `correlationId` y nota (SUP-08). | I |

## 5. Pago y asíncrono (RN-15..RN-17, RF-09, RF-10)

| Id | Criterio | Nivel |
|---|---|---|
| AC-041 | Dada cualquier negociación, cuando se ejecutan reintentos, mensajes repetidos o respuestas perdidas, entonces el registro de pagos de tesorería tiene como máximo un pago ejecutado por referencia, y la referencia es la misma entre intentos y reinicios. | I |
| AC-042 | Dado un error temporal repetido, cuando se agotan 3 intentos en un ciclo, entonces no se hace un cuarto intento y pasa a `DISBURSEMENT_FAILED`. La espera entre intentos crece y es configurable. | I |
| AC-043 | Dado un rechazo definitivo, cuando ocurre en el primer intento, entonces no se reintenta (1 intento) y pasa a `DISBURSEMENT_FAILED`. | I |
| AC-044 | Dado un intento sin respuesta, cuando ocurre, entonces el resultado se trata como desconocido y, antes de cualquier reintento de pago, se consulta el estado por referencia. La línea de tiempo registra la ambigüedad y su resolución. | I |
| AC-045 | Dado que el trabajador se detiene a mitad de un desembolso y arranca de nuevo, cuando retoma, entonces resuelve primero lo ambiguo y no paga dos veces. El estado y los mensajes pendientes sobreviven al reinicio. | I |
| AC-046 | Dado que el mismo mensaje de desembolso se entrega dos veces o en paralelo, cuando se procesa, entonces el consumidor verifica estado y referencia, no paga de nuevo y no cambia el estado. | I |
| AC-047 | Dada una `DISBURSEMENT_FAILED`, cuando el operador reintenta, entonces pasa a `DISBURSING` y se inicia un nuevo ciclo de hasta 3 intentos con la misma referencia; antes de pagar se consulta la referencia (SUP-13). | I |
| AC-048 | Dada una `DISBURSEMENT_FAILED` sin pago ejecutado, cuando el operador cierra, entonces pasa a `CLOSED` y se libera todo. Dada una con pago ejecutado o sin respuesta de tesorería, cuando cierra, entonces se rechaza sin cambios (SUP-13). | I |
| AC-049 | Dada una negociación que no está en `DISBURSEMENT_FAILED`, cuando el operador reintenta o cierra, entonces se rechaza sin cambios. | I |
| AC-050 | Dado el operador, cuando lista negociaciones (RF-08) sin filtro y con filtro de estado, entonces ve las de todos los proveedores, paginadas, y el filtro devuelve solo el estado pedido. Un estado inexistente da datos inválidos. | I |
| AC-051 | Dados los 4 modos de tesorería, cuando se configuran, entonces: `OK` paga y confirma; `TRANSIENT_ERROR` falla N veces y luego paga; `TIMEOUT_AFTER_SUCCESS` paga y la respuesta nunca llega; `PERMANENT_REJECTION` rechaza. Se puede consultar el estado por referencia y existe un registro persistente de pagos ejecutados. | I |

## 6. Idempotencia, seguridad y auditoría (RN-18..RN-20)

| Id | Criterio | Nivel |
|---|---|---|
| AC-052 | Dada cualquier escritura de negocio (simular, confirmar, cancelar, reintentar, cerrar), cuando se envía sin `Idempotency-Key`, entonces responde "falta de clave" y no hay efectos. | I |
| AC-053 | Dada una confirmación con clave K, cuando se repite con K y el mismo contenido, entonces devuelve la misma respuesta y no hay efectos nuevos. | I |
| AC-054 | Dadas 20 solicitudes idénticas en paralelo con la misma clave, cuando se envían, entonces hay una sola negociación y una sola reserva, y las respuestas son iguales (SUP-09). Una que no pueda esperar da "aún en proceso". | I |
| AC-055 | Dada una clave K ya usada, cuando se reutiliza con otro contenido, entonces responde "clave reutilizada con otro contenido" y no hay efectos. | I |
| AC-056 | Dada una clave guardada, cuando se repite 23 h 59 min después con el mismo contenido, entonces devuelve la respuesta guardada. La clave de otro usuario con el mismo valor no choca (SUP-09). | I |
| AC-057 | Dada cualquier ruta distinta de salud, ingreso y documentación (SUP-11), cuando se llama sin token, con token vencido o con token alterado, entonces responde "sin autenticar" sin pistas sobre recursos. | I |
| AC-058 | Dado un token de `SUPPLIER`, cuando llama una ruta de operador (RF-08, RF-09), entonces responde "sin permiso" sin cambios. Dado un token de `OPERATOR`, cuando llama simular, confirmar o cancelar, entonces responde "sin permiso" (SUP-12). | I |
| AC-059 | Dado S-001, cuando consulta, lista o cancela una negociación de S-002, entonces la respuesta es idéntica a la de un id que no existe (mismo código, mensaje y forma). | I |
| AC-060 | Dado cualquier cambio de estado o movimiento de cupo, cuando ocurre, entonces deja un registro con quién, cuándo, estado origen y destino, montos de cupo y `correlationId`. | I |
| AC-061 | Dada la auditoría, cuando se busca una forma de editar o borrar un registro por API o por el código de la aplicación, entonces no existe. | I, M |
| AC-062 | Dado cualquier response y cualquier línea de log de una solicitud, cuando se revisan, entonces llevan el mismo `correlationId`. No se registran tokens, contraseñas ni claves de firma. | I, M |
| AC-063 | Dados los errores, cuando ocurre cada uno de: datos inválidos, sin autenticar, sin permiso, no encontrado, factura no elegible, cupo insuficiente, cotización vencida, transición no permitida, falta de clave, clave reutilizada con otro contenido y solicitud idéntica aún en proceso, entonces cada uno tiene código legible propio, mensaje, detalle por campo o factura y `correlationId`, con la forma estable. Ningún error expone trazas de pila. | I |
| AC-125 | Dado `mixto@demo.test` (roles `SUPPLIER` y `OPERATOR`), cuando ingresa pidiendo un rol que tiene, entonces el token trae ese rol como activo (SUP-23). | I |
| AC-126 | Dado un usuario sin el rol pedido (por ejemplo `proveedor1@demo.test` pidiendo `OPERATOR`), cuando ingresa o cambia de rol, entonces se rechaza sin emitir token. | I |
| AC-127 | Dado un usuario con sesión y dos roles, cuando cambia de rol, entonces recibe un token nuevo con el nuevo rol activo, y el token anterior no cambia de rol; la solicitud no exige `Idempotency-Key` (SUP-23, SUP-11). | I |
| AC-128 | Dado `mixto@demo.test`, cuando el rol activo es `SUPPLIER`, entonces ve solo lo de S-001 y lo de S-002 responde como inexistente (ES-11); cuando es `OPERATOR`, ve todas las negociaciones y se aplica AC-058 al rol activo. | I |

## 7. Requisitos de API (RF-01..RF-11)

| Id | Criterio | Nivel |
|---|---|---|
| AC-064 | Dado RF-02, cuando se simula el lote de ES-01, entonces la respuesta incluye por factura valor, plazo, tasa, descuento, comisión y neto, y además totales, fecha valor, `expiresAt` y estado. | I |
| AC-065 | Dado RF-05, cuando un proveedor lista negociaciones sin parámetros, entonces recibe la página 1 con 20 elementos como máximo, orden descendente por creación y total (SUP-06). Pide tamaño 101 o página 0 y recibe datos inválidos. Solo ve las suyas. | I |
| AC-066 | Dado RF-07, cuando se consulta el cupo al inicio, entonces devuelve límite 50.000,00, reservado 0,00, utilizado 0,00 y disponible 50.000,00. El OPERATOR ve los cuatro valores del pagador. El SUPPLIER ve el límite y el disponible del pagador, y solo sus propios límite, reservado y utilizado (SUP-10, SUP-21); no ve el reservado ni el utilizado agregados. | I |
| AC-067 | Dado RF-11, cuando se abre la documentación, entonces está disponible, lista todas las rutas, el esquema de seguridad y el formato de error, y coincide con `docs/api/`. | I, M |
| AC-068 | Dada la semilla, cuando se ejecuta el comando de carga, entonces quedan P-001 (50.000,00 / 0,00 / 0,00), los 3 usuarios, los 2 proveedores, las 13 facturas con sus valores, vencimientos y estados, la tabla de tasas y los 2 festivos del Anexo A. Ejecutarlo dos veces no duplica datos. INV-007 queda `NEGOTIATED` y utilizado 0,00 (SUP-18). | I |
| AC-069 | Dado el reloj, cuando se configura el instante `2026-03-02T10:00:00-05:00`, entonces toda lectura de hora usa ese valor (cotización, vigencia, auditoría, token). Ninguna lectura usa el reloj del sistema directamente. | I, M |

## 8. Requisitos de frontend (RF-F1..RF-F6)

| Id | Criterio | Nivel |
|---|---|---|
| AC-070 | Dado RF-F1, cuando se ingresa con `proveedor1@demo.test`, `proveedor2@demo.test` u `operador@demo.test`, entonces se obtiene sesión con el rol de cada uno y credenciales erróneas muestran un error claro. Cerrar sesión limpia el token y el estado. | E |
| AC-071 | Dado RF-F2, cuando el proveedor ve la lista, entonces las facturas elegibles se pueden seleccionar y las no elegibles se muestran con su motivo y no se pueden seleccionar. No se pueden seleccionar más de 50. | E |
| AC-072 | Dado RF-F3, cuando se simula, entonces se muestran los valores del backend y la vigencia restante. El frontend no suma, no redondea y no aplica tasas. Al vencer la vigencia, Confirmar se deshabilita y se ofrece simular de nuevo. | E, M |
| AC-073 | Dado RF-F4, cuando el usuario hace doble clic, recarga la página durante el envío o reintenta tras una falla de red, entonces se usa la misma `Idempotency-Key` y resulta una sola negociación. El botón queda deshabilitado mientras hay solicitud en curso. Un intento lógico nuevo usa una clave nueva. | E |
| AC-074 | Dado RF-F5, cuando el proveedor abre una negociación en curso, entonces el estado y la línea de tiempo se actualizan sin recargar, con un intervalo de hasta 5 segundos, hasta un estado final (SUP-16). Los cambios se anuncian en una región `aria-live="polite"`. | E |
| AC-075 | Dado RF-F6, cuando se navega por lista, simulación y confirmación, entonces el cupo disponible es visible y se refresca tras confirmar. | E |
| AC-076 | Dada cualquier vista, cuando carga, falla o no tiene datos, entonces muestra estado de carga, error (mensaje del backend y `correlationId`) o vacío. La validación aparece junto al campo. El dinero tiene formato USD. | E, M |
| AC-077 | Dada una pantalla de 360 px y una de escritorio, cuando se usa el flujo completo, entonces es usable en ambas. Hay etiquetas asociadas, navegación por teclado, foco visible y contraste AA. | M |
| AC-078 | Dadas las llamadas del cliente, cuando se inspecciona el tráfico, entonces el cliente envía solo ids de facturas y no montos, tasas, estados ni rol. El token no se guarda en `localStorage`. | E, M |
| AC-079 | Privacidad entre proveedores (SUP-04). Dado S-001 y S-002 con actividad, cuando S-001 llama cualquier ruta (listas, detalle, simulación, confirmación, cancelación, errores, documentación), entonces ninguna respuesta contiene ids, montos, estados, fechas, nombres ni conteos de S-002. Las respuestas de S-001 son iguales antes y después de que S-002 simule o liste, salvo el cupo según SUP-10. Un id de S-002 da la misma respuesta que un id inexistente, también dentro de un lote. | I |
| AC-080 | La simulación no reserva cupo (RN-10, SUP-03, SUP-19). Dado el cupo en 50.000,00 / 0,00 / 0,00, cuando S-001 simula varias veces el mismo lote, o un lote de 60.000,00 que excede el disponible, entonces el reservado, el utilizado y el disponible no cambian, las facturas siguen `AVAILABLE` y no hay movimiento de cupo en la auditoría. Una cotización `QUOTED` o `EXPIRED` no cuenta en el cupo. El cupo se valida solo al confirmar. | I |
| AC-081 | Vista del cupo por rol (SUP-10, SUP-04). Dado S-001 con negociaciones y S-002 con otras, cuando S-001 consulta el cupo, entonces recibe el límite y el disponible del pagador y solo sus propios límite, reservado y utilizado. Cuando S-002 confirma un lote, el reservado y el utilizado de S-001 no cambian y la respuesta de S-001 no contiene ningún valor de S-002. El `OPERATOR` ve el cupo completo y los tres valores por proveedor. | I |
| AC-082 | Extensión SUP-21. Dado un `OPERATOR`, cuando asigna a S-001 un límite de 15.000,00 con `Idempotency-Key`, entonces queda registrado y auditado; repetir la misma clave y contenido no tiene efectos nuevos. Un `SUPPLIER` que intenta asignarlo recibe "sin permiso". Un límite menor que reservado + utilizado del proveedor se rechaza como datos inválidos. Sin límite asignado el proveedor solo depende del cupo del pagador. | I |
| AC-083 | Extensión SUP-21. Dado S-001 con límite 15.000,00 y reservado 10.000,00, cuando confirma un lote de 10.000,00, entonces falla con cupo insuficiente aunque el pagador tenga 40.000,00 disponibles, sin efectos, y el detalle indica que es el límite del proveedor. Con un lote de 5.000,00 se confirma y el disponible del proveedor queda en 0,00. | I |

## 9. Escenarios (ES-01..ES-12)

Los pasos y datos están en `docs/requirements.md` sección 7.

| Id | Criterio | Nivel |
|---|---|---|
| AC-101 | ES-01. Dado el lote INV-001 + INV-002 + INV-004 y tesorería `OK`, cuando se simula y se confirma, entonces la negociación llega a `DISBURSED`, el cupo queda reservado 0,00 / utilizado 12.700,50 / disponible 37.299,50, las facturas son `NEGOTIATED` y el registro de tesorería tiene un pago por 12.485,50. | I, E |
| AC-102 | ES-02. Dado S-001 con INV-005 (plazo 4), INV-010 (de S-002) e INV-013 (`BLOCKED`), cuando simula el lote, entonces se rechaza todo con un motivo por factura (plazo fuera de rango; no encontrada; no disponible) y no se reserva nada. | I |
| AC-103 | ES-03. Dada una confirmación de INV-001 con la misma clave, cuando se envía 2 veces y 20 en paralelo, entonces hay una sola negociación, una sola reserva (reservado 10.000,00), respuestas iguales y un solo pago al terminar. | I |
| AC-104 | ES-04. Dada una confirmación con clave K, cuando se envía K con otra cotización, entonces responde error de clave reutilizada con otro contenido y no hay efectos nuevos. | I |
| AC-105 | ES-05. Dadas INV-012 (S-001) e INV-011 (S-002), de 30.000,00 cada una, ambas cotizadas, cuando ambos proveedores confirman a la vez, entonces solo una queda `CONFIRMED`, la otra recibe cupo insuficiente sin efectos, reservado es 30.000,00 y disponible 20.000,00, nunca negativo. Se repite en bucle sin romperse. | I |
| AC-106 | ES-06. Dada tesorería `TRANSIENT_ERROR` con 2 fallas, cuando se confirma un lote válido, entonces llega a `DISBURSED` en el tercer intento, con un solo pago y los 3 intentos visibles en la línea de tiempo. | I |
| AC-107 | ES-07. Dada tesorería `TIMEOUT_AFTER_SUCCESS`, cuando se confirma un lote válido, entonces llega a `DISBURSED` sin segundo pago y la línea de tiempo muestra la ambigüedad y cómo se resolvió por consulta de referencia. | I |
| AC-108 | ES-08. Dada tesorería `PERMANENT_REJECTION`, cuando se confirma un lote válido, entonces queda `DISBURSEMENT_FAILED` con cupo reservado y sin reintentos; cuando el operador cierra, entonces queda `CLOSED`, el cupo se libera, las facturas vuelven a `AVAILABLE` y no hay pagos registrados. | I |
| AC-109 | ES-09. Dado el mismo mensaje de desembolso entregado dos veces, cuando se procesa, entonces no hay segundo pago ni cambio de estado por el duplicado. | I |
| AC-110 | ES-10. Dados (a) cancelar una `DISBURSED`, (b) reintentar una que no falló y (c) un proveedor en ruta de operador, cuando se hacen, entonces las tres se rechazan sin cambios y cada respuesta es distinguible de las otras (SUP-14). | I |
| AC-111 | ES-11. Dados (a) S-001 consultando algo de S-002, (b) un token vencido y (c) un token alterado, cuando se hacen, entonces (a) responde como un recurso inexistente y (b) y (c) responden sin autenticar, y ninguna respuesta revela si el recurso existe. | I |
| AC-112 | ES-12. Dada una cotización creada y un reloj más de 15 minutos después, cuando se confirma, entonces responde error de vigencia sin efectos en cupo ni facturas. | I |

## 10. Entregables evaluables (mínimos del enunciado)

| Id | Criterio | Nivel |
|---|---|---|
| AC-120 | Dado el repositorio, cuando otra persona sigue el `README.md`, entonces instala, carga la semilla y ejecuta backend y frontend sin ayuda. | M |
| AC-121 | Dados los vectores del Anexo B, cuando se ejecutan las pruebas, entonces dan exacto (AC-001). | U |
| AC-122 | Dado el repositorio y su historial, cuando se revisan, entonces no hay secretos ni datos reales y hay al menos 10 commits con mensajes comprensibles. | M |
| AC-123 | Dada la colección de `docs/requests/`, cuando se ejecuta, entonces reproduce ES-01..ES-12. | I, M |
| AC-124 | Dado el código de la aplicación, cuando se revisa, entonces no contiene SDK, cuentas ni credenciales de AWS y corre sin ellas. | M |

## 11. Matriz de trazabilidad

Requisito a criterios. Cada requisito tiene al menos un criterio. La columna "Prueba" la completa QA (`docs/test-plan.md`).

### 11.1 Reglas de negocio

| Requisito | Criterios | Escenarios | Prueba |
|---|---|---|---|
| RN-01 | AC-001, AC-002, AC-003, AC-004, AC-005 | ES-01 | pendiente |
| RN-02 | AC-006, AC-007 | ES-12 | pendiente |
| RN-03 | AC-008 | n/a | pendiente |
| RN-04 | AC-009 | n/a | pendiente |
| RN-05 | AC-001, AC-004, AC-010 | ES-01 | pendiente |
| RN-06 | AC-001, AC-011 | ES-01 | pendiente |
| RN-07 | AC-001, AC-012 | ES-01 | pendiente |
| RN-08 | AC-013, AC-014, AC-015, AC-016 | ES-02 | pendiente |
| RN-09 | AC-017, AC-018, AC-019 | ES-02 | pendiente |
| RN-10 | AC-021, AC-022, AC-023, AC-024, AC-080 | ES-12 | pendiente |
| RN-11 | AC-025, AC-026, AC-027, AC-031 | ES-03, ES-05, ES-12 | pendiente |
| RN-12 | AC-028, AC-029, AC-030 | ES-01, ES-05 | pendiente |
| RN-13 | AC-032, AC-033, AC-038 | ES-10 | pendiente |
| RN-14 | AC-034, AC-035, AC-036 | ES-01, ES-08 | pendiente |
| RN-15 | AC-041, AC-046 | ES-01, ES-06, ES-07, ES-09 | pendiente |
| RN-16 | AC-042, AC-043 | ES-06, ES-08 | pendiente |
| RN-17 | AC-044, AC-045 | ES-07 | pendiente |
| RN-18 | AC-052, AC-053, AC-054, AC-055, AC-056 | ES-03, ES-04 | pendiente |
| RN-19 | AC-020, AC-039, AC-057, AC-058, AC-059, AC-079 | ES-10, ES-11 | pendiente |
| RN-20 | AC-040, AC-060, AC-061, AC-062 | ES-07 | pendiente |

### 11.2 Requisitos de backend

| Requisito | Criterios | Escenarios | Prueba |
|---|---|---|---|
| RF-01 | AC-013, AC-015, AC-016 | ES-02 | pendiente |
| RF-02 | AC-021, AC-064 | ES-01, ES-02 | pendiente |
| RF-03 | AC-027, AC-031, AC-053 | ES-01, ES-03 | pendiente |
| RF-04 | AC-040, AC-059 | ES-07, ES-11 | pendiente |
| RF-05 | AC-065 | n/a | pendiente |
| RF-06 | AC-037, AC-038, AC-039 | ES-10 | pendiente |
| RF-07 | AC-028, AC-066, AC-081 | ES-01, ES-05 | pendiente |
| RF-08 | AC-050, AC-058 | ES-08, ES-10 | pendiente |
| RF-09 | AC-047, AC-048, AC-049 | ES-08, ES-10 | pendiente |
| RF-10 | AC-041, AC-042, AC-043, AC-044, AC-045, AC-046, AC-051 | ES-06, ES-07, ES-08, ES-09 | pendiente |
| RF-11 | AC-063, AC-067 | n/a | pendiente |
| Errores estables | AC-063 | ES-02, ES-04, ES-10, ES-11, ES-12 | pendiente |
| Reloj y semilla | AC-068, AC-069 | ES-12 | pendiente |
| RF-X1 (extensión, SUP-21) | AC-082, AC-083 | ES-05 | pendiente |
| Tesorería simulada | AC-051 | ES-06, ES-07, ES-08 | pendiente |

### 11.3 Requisitos de frontend

| Requisito | Criterios | Escenarios | Prueba |
|---|---|---|---|
| RF-F1 | AC-070 | ES-11 | pendiente |
| RF-F2 | AC-071 | ES-02 | pendiente |
| RF-F3 | AC-072 | ES-12 | pendiente |
| RF-F4 | AC-073 | ES-03 | pendiente |
| RF-F5 | AC-074 | ES-07 | pendiente |
| RF-F6 | AC-075 | ES-01, ES-05 | pendiente |
| Transversales de frontend | AC-076, AC-077, AC-078 | n/a | pendiente |

### 11.4 Escenarios

| Requisito | Criterios | Reglas | Prueba |
|---|---|---|---|
| ES-01 | AC-101 | RN-01..07, 11, 12, 14, 15 | pendiente |
| ES-02 | AC-102 | RN-08, 09 | pendiente |
| ES-03 | AC-103 | RN-18, 11, 12 | pendiente |
| ES-04 | AC-104 | RN-18 | pendiente |
| ES-05 | AC-105 | RN-11, 12 | pendiente |
| ES-06 | AC-106 | RN-15, 16 | pendiente |
| ES-07 | AC-107 | RN-15, 17, 20 | pendiente |
| ES-08 | AC-108 | RN-14, 16, RF-09 | pendiente |
| ES-09 | AC-109 | RN-15 | pendiente |
| ES-10 | AC-110 | RN-13, 19 | pendiente |
| ES-11 | AC-111, AC-079 | RN-19 | pendiente |
| ES-12 | AC-112 | RN-10, 11 | pendiente |

### 11.5 Entregables

AC-120, AC-121, AC-122, AC-123 y AC-124 cubren los mínimos de entrega (sección 8 del enunciado) y no se asignan a una regla. AC-121 repite AC-001; AC-123 reproduce ES-01..ES-12 (AC-101..AC-112).
