# Supuestos y hallazgos

- Ítem: P1-BA. Dueño: `pp-business-analyst`.
- El enunciado dice: "Lo que no esté definido lo decide usted y lo anota como supuesto en el `README.md`". Este archivo es la fuente; el ítem de documentación de la Fase 7 los consolida en `README.md`.
- Ningún supuesto cambia el texto ni el alcance de RN-01..RN-20 (`.kiro/steering/business-rules.md`). Los marcados **requiere aprobación** rozan el texto de una regla o un comportamiento visible y esperan la puerta G1. Si el usuario no aprueba, se aplica la "Alternativa si no se aprueba".
- Estado: `propuesto` hasta que el usuario apruebe en G1; luego `aprobado`.
- Decisiones del usuario (mensaje posterior a la entrega de P1-BA): SUP-04 ajustado y aprobado; SUP-05, SUP-11 y SUP-13 aprobados; SUP-03 y SUP-10 resueltos en una segunda respuesta (RN-10 al pie de la letra; cupo según la recomendación (b) más un límite por proveedor, SUP-21, aprobado por el usuario).

## 1. Supuestos que requieren aprobación del usuario

| Id | Resumen | Estado tras la respuesta del usuario |
|---|---|---|
| SUP-03 | Vencimiento de la cotización: 15 minutos o cambio de día | **Resuelto**: se sigue RN-10 al pie de la letra. Sin corte a mediodía |
| SUP-04 | Privacidad total entre proveedores; factura ajena como "no encontrada" | **Aprobado y endurecido** |
| SUP-05 | La simulación crea la negociación en `QUOTED`; `EXPIRED` por el sistema | **Aprobado** |
| SUP-10 | Quién ve qué del cupo compartido | **Resuelto**: opción (b) de la recomendación, con límite, reservado y utilizado por proveedor (SUP-21) |
| SUP-11 | Rutas sin JWT: salud, ingreso y documentación; el ingreso y el cambio de rol activo sin `Idempotency-Key` | **Aprobado** (ampliado por decisión del conductor, informada al usuario) |
| SUP-13 | Cierre del operador bloqueado si el pago podría haberse ejecutado | **Aprobado** (pago aplicado: no se cierra) |
| SUP-21 | Límite, reservado y utilizado por proveedor, asignable por el operador | **Aprobado** por el usuario ("Si procede, con tus recomendaciones"). Extensión fuera del enunciado, de prioridad menor |
| SUP-22 | RF-X1: un `OPERATOR` envía el límite de cupo de un proveedor (excepción al texto literal de RN-19) | **Aprobado** por el usuario en G2 (2026-12-21) |
| SUP-23 | Un usuario con varios roles actúa con un rol activo por sesión; usuario demo `mixto@demo.test` | **Aprobado** por el usuario (ADR-021) |

## 2. Supuestos

### SUP-01. Límites inclusivos de elegibilidad
- Ambigüedad: RN-08 dice "entre 10 y 120 días" y "100,00 o más".
- Opciones: (a) inclusivos; (b) exclusivos.
- Decisión propuesta: plazo 10 y 120 son elegibles; 9 y 121 no. Valor 100,00 es elegible; 99,99 no. Coincide con la tabla de tasas (10 a 30 ... 91 a 120) y con el vector INV-004 (plazo 10).
- Razón: el vector INV-004 de Anexo B tiene plazo 10 y debe cotizarse.
- Regla: RN-08, RN-04. Estado: propuesto.

### SUP-02. Qué es una "negociación activa"
- Ambigüedad: RN-08 excluye facturas "en una negociación activa". RN-10 dice que simular no reserva nada.
- Opciones: (a) activa = cualquier estado no final, incluido `QUOTED`; (b) activa = la que tiene facturas reservadas o desembolsadas.
- Decisión propuesta: (b). Activa = `CONFIRMED`, `DISBURSING`, `DISBURSEMENT_FAILED` (RN-14: facturas reservadas). Una factura `NEGOTIATED` (tras `DISBURSED`) ya no es `AVAILABLE`. `QUOTED` no bloquea: varias cotizaciones pueden incluir la misma factura. La que se confirma primero gana; las demás fallan al revalidar con "no elegible: en negociación activa".
- Razón: con (a) simular reservaría de hecho, contra RN-10.
- Regla: RN-08, RN-10, RN-11, RN-14. Estado: propuesto.

### SUP-03. Vencimiento de la cotización — **resuelto por el usuario**
- Texto de RN-10: la cotización "vence a los 15 minutos o al cambiar el día hábil". No dice a qué hora cambia el día ni qué pasa con una de las 23:59.
- Respuesta del usuario: aplicar RN-10 de forma explícita. La simulación vence a los 15 minutos o al cambiar de día. **No hay corte a mediodía** (se descarta la lectura de los dos horarios).
- Decisión: la cotización vence en `min(creación + 15 min, siguiente 00:00 UTC-5)`. Una cotización de las 23:59 vence a las 00:00 (a 1 minuto). El cambio de día se cuenta en la hora local del negocio (UTC-5), no en UTC. Al confirmar se revalida además que la fecha valor sea la misma que la de la cotización.
- Efecto en fin de semana y festivos: una cotización creada el sábado a las 23:59 vence a las 00:00 del domingo. Es más estricto que "día hábil" (la fecha valor del sábado y del domingo es la misma), pero siempre dentro de los 15 minutos. Se acepta por dar un instante único y reproducible.
- La hora exacta de cambio y su implementación se fijan en el ADR (sección 7, punto 7 del enunciado).
- Regla: RN-10, RN-02, RN-11. Estado: aprobado por el usuario.

### SUP-04. Privacidad entre proveedores y factura ajena en un lote — **aprobado por el usuario**
- Ambigüedad: ES-02 exige "un motivo por factura" para una factura de otro proveedor. ES-11 exige no revelar si un recurso ajeno existe.
- Opciones: (a) motivo "no pertenece al proveedor" (revela que existe); (b) motivo "no encontrada", igual al de un id inexistente.
- Decisión propuesta: (b). El detalle de esa factura tiene el mismo código y mensaje que un id que no existe. Sigue habiendo un motivo por cada factura y el rechazo es total.
- Razón: cumple ES-02 y ES-11 a la vez. RN-19 pide que un proveedor solo vea lo suyo.
- Decisión del usuario: la información de un proveedor es privada y no se comparte bajo ningún concepto con otro proveedor.
- Alcance exacto:
  1. Ninguna respuesta, error, lista, línea de tiempo, documentación o log visible a un proveedor contiene datos de otro: ids de facturas o negociaciones, montos, estados, fechas, nombres, conteos ni totales.
  2. Un id ajeno se trata igual que uno inexistente en toda ruta: mismo código, mensaje, forma y estado HTTP. En un lote, esa factura recibe el motivo "no encontrada" y el mensaje no sugiere que exista.
  3. Los errores de un lote solo repiten los ids que el propio proveedor envió.
  4. Un proveedor no puede deducir la actividad de otro por la paginación, los totales o el orden de sus propias listas.
  5. El cupo compartido es el único dato agregado que roza esta regla: ver SUP-10.
  6. Solo el `OPERATOR` ve datos de todos los proveedores (RF-08).
- Regla: RN-08, RN-09, RN-19, ES-02, ES-11. Estado: aprobado.

### SUP-05. Expiración de `QUOTED` y negociación creada al simular — **aprobado por el usuario**
- Ambigüedad: RN-13 incluye `QUOTED` en la máquina de estados y `QUOTED` a `EXPIRED` es del "Sistema". No dice si la cotización es ya una negociación, ni cuándo se escribe `EXPIRED`. ES-12 pide "sin efectos".
- Opciones: (a) la cotización es una entidad aparte y `QUOTED`/`EXPIRED` no existen en la negociación; (b) simular crea la negociación en `QUOTED`.
- Decisión propuesta: (b). Simular crea la negociación en `QUOTED`, sin reservar. `EXPIRED` la escribe el sistema, ya sea por un barrido o al primer acceso posterior a la vigencia; el resultado observable es el mismo: una `QUOTED` vencida se muestra y se trata como `EXPIRED`. Confirmarla da el error de vigencia. Pasar a `EXPIRED` no cambia cupo ni facturas y se considera parte de "sin efectos" de ES-12. Se audita (RN-20).
- Razón: respeta RN-13 tal como está. Confirmar con el estado `QUOTED` es la única transición posible hacia `CONFIRMED`.
- Regla: RN-10, RN-13, RN-14, RN-20. Estado: aprobado por el usuario.

### SUP-06. Paginación
- Ambigüedad: RF-05 y RF-08 piden paginación sin valores.
- Decisión propuesta: página base 1, tamaño por defecto 20, máximo 100, orden de creación descendente (desempate por id). La respuesta incluye total, página y tamaño. Un tamaño o página fuera de rango da "datos inválidos".
- Razón: valores comunes y verificables. Regla: RF-05, RF-08. Estado: propuesto.

### SUP-07. Cancelar una negociación que el trabajador ya tomó
- Ambigüedad: la cancelación es solo desde `CONFIRMED` y el trabajador la pasa a `DISBURSING` sin intervención humana.
- Decisión propuesta: gana la primera transición, que es condicional sobre el estado esperado. Si el trabajador ya la pasó a `DISBURSING`, cancelar devuelve "transición no permitida" y no cambia nada. Para poder observar `CONFIRMED` (ES-10, cancelación) el trabajador debe poder retrasarse o detenerse por configuración. No se exige un retraso por defecto.
- Razón: RN-13 y RN-15. Cancelar una negociación en pago podría dejar un pago hecho sin cupo.
- Regla: RN-13, RN-14, RN-15, RF-06. Estado: propuesto.

### SUP-08. Qué muestra la línea de tiempo
- Decisión propuesta: lista cronológica ascendente de eventos de la negociación. Cada evento: instante, tipo, estado origen y destino (si es un cambio), actor (`SUPPLIER:<id>`, `OPERATOR:<id>` o `SYSTEM`), `correlationId` y una nota legible. Tipos mínimos: cambio de estado, movimiento de cupo (reserva, liberación, paso a utilizado, con monto), intento de pago (número, resultado), ambigüedad detectada y su resolución, consulta de estado a tesorería, mensaje duplicado ignorado.
- Los eventos de estado y de cupo salen de la auditoría inmutable (RN-20). Un duplicado ignorado (ES-09) no cambia estado y puede quedar solo en logs.
- Razón: ES-07 exige ver la ambigüedad y su resolución. RF-F5 la muestra.
- Regla: RF-04, RN-17, RN-20, ES-07, ES-09. Estado: propuesto.

### SUP-09. Alcance de la idempotencia
- Decisión propuesta:
  - Toda escritura exige `Idempotency-Key`: simular, confirmar, cancelar, reintentar y cerrar. Sin clave: error de falta de clave, sin efectos.
  - La clave es única por llamador (usuario del token). Dos llamadores con la misma clave no chocan.
  - "Mismo contenido" = misma operación (método y ruta con ids) y mismo cuerpo canónico.
  - Solicitudes idénticas en paralelo: las repetidas esperan un tiempo acotado el resultado de la primera y devuelven la misma respuesta (RN-18, ES-03). Si la primera no termina a tiempo, responden "solicitud idéntica aún en proceso".
  - Las claves se guardan al menos 24 horas, y el mismo tiempo se conserva la respuesta guardada. Pasadas las 24 h no hay garantía.
  - Confirmar otra vez una cotización ya confirmada con una clave distinta no es un reintento: da "transición no permitida" sin cambios.
- Razón: RN-18 literal más ES-03. Cómo se implementa (tabla, hash) es del ADR (sección 7, punto 2).
- Regla: RN-18. Estado: propuesto.

### SUP-10. El cupo es compartido: quién ve qué — **resuelto por el usuario**
- "Ambos roles" son `SUPPLIER` y `OPERATOR`. El cupo es de un solo pagador (P-001) que comparten S-001 y S-002, y por eso su valor agregado delata la actividad del otro proveedor (SUP-04).
- Respuesta del usuario: proceder con la recomendación y poder asignar a los proveedores un límite, un reservado y un utilizado.
- Decisión (opción (b)):
  - `OPERATOR` ve el cupo del pagador completo (límite, reservado, utilizado, disponible) y, por proveedor, su límite, reservado y utilizado.
  - `SUPPLIER` ve: el límite del pagador, el disponible del pagador, y **sus propios** límite, reservado y utilizado (SUP-21). No ve reservado ni utilizado agregados, ni nada de otro proveedor.
  - El disponible del pagador sigue revelando que otro proveedor consumió cupo, pero no cuánto ni qué. Es el mínimo que necesita RF-07 y RF-F6.
- Regla: RF-07, RF-F6, RN-12, RN-19. Estado: aprobado por el usuario.

### SUP-11. Rutas sin JWT — **aprobado por el usuario**
- Ambigüedad: RN-19 dice que toda ruta salvo la de salud exige JWT. RF-F1 exige ingreso, y sin JWT previo no se puede obtener uno. RF-11 pide documentar la API. RN-18 exige `Idempotency-Key` en "toda escritura".
- Decisión propuesta: son públicas solo tres rutas: salud, ingreso (emite el JWT) y la documentación de la API (OpenAPI y su visor). Ingreso no lleva `Idempotency-Key` porque no cambia datos de negocio. Lo mismo vale para el cambio de rol activo (`POST /auth/switch-role`, ADR-021): exige JWT vigente, no escribe datos de negocio y solo emite un token nuevo; guardar su respuesta en la tabla de claves de RN-18 guardaría un JWT. Todo lo demás exige JWT, y toda otra escritura (simular, confirmar, cancelar, reintentar, cerrar) sigue exigiendo `Idempotency-Key` (RN-18).
- Razón: sin esta excepción RF-F1 no se puede cumplir. La alternativa de emitir tokens fuera de la API con un comando de desarrollo es peor para quien evalúa.
- Regla: RN-19, RN-18, RF-F1, RF-11. Estado: aprobado.

### SUP-12. Roles y matriz de permisos
- Decisión propuesta: la matriz de `docs/requirements.md` sección 2.1. El `OPERATOR` solo lee negociaciones y cupo, y reintenta o cierra. No simula, no confirma, no cancela, no lista facturas del proveedor. El `SUPPLIER` no usa rutas de operador. El token trae rol, id de usuario y, para `SUPPLIER`, id de proveedor (S-001 o S-002). Nada de eso se toma del cuerpo ni de la URL.
- Razón: tabla de actores del enunciado (sección 1). Regla: RN-19. Estado: propuesto.

### SUP-13. Reintentar y cerrar por el operador — **aprobado por el usuario**
- Ambigüedad: RN-17 pide averiguar el estado real antes de reintentar. Un ciclo puede terminar en `DISBURSEMENT_FAILED` con el último resultado aún desconocido (todos los intentos sin respuesta y la consulta tampoco responde). Cerrar libera el cupo: si el pago sí ocurrió, el banco pagó sin cupo consumido.
- Decisión propuesta:
  - Reintentar crea un nuevo ciclo de hasta 3 intentos con la **misma referencia de pago**. Antes de pagar se consulta esa referencia.
  - Un ciclo cuyo resultado siguió desconocido termina en `DISBURSEMENT_FAILED` marcado en la línea de tiempo como "pago sin confirmar".
  - Cerrar exige averiguar antes por referencia. Si tesorería informa que el pago se ejecutó, o no responde, el cierre se rechaza y se indica reintentar (que al consultar llevará a `DISBURSED`). Si informa que no se ejecutó, se cierra.
- Razón: protege contra liberar cupo de un pago hecho. No agrega transiciones: usa `DISBURSEMENT_FAILED` a `CLOSED` y a `DISBURSING` tal como están. Lo que cambia es una condición extra para cerrar.
- Decisión del usuario: "si el pago fue aplicado, la negociación no puede eliminarse en el momento". Se interpreta así: con pago aplicado el cierre se rechaza y la negociación sigue su camino (reintentar lleva a `DISBURSED`). El caso "tesorería no responde" también se rechaza por prudencia; es una extensión mía que el usuario no mencionó.
- Regla: RN-13, RN-14, RN-15, RN-17, RF-09. Estado: aprobado (la extensión de "sin respuesta" queda propuesta).

### SUP-14. Errores distintos en ES-10
- Ambigüedad: ES-10 pide "un error distinto para cada caso", pero la lista del enunciado solo tiene un tipo "transición no permitida" y uno "sin permiso".
- Decisión propuesta: cancelar una `DISBURSED` y reintentar una que no falló dan el mismo código (transición no permitida) y se distinguen por el detalle (acción pedida y estado actual). Un proveedor en ruta de operador da "sin permiso". Son tres respuestas distinguibles. El arquitecto puede crear códigos separados en el contrato.
- Regla: RN-13, RN-19, ES-10. Estado: propuesto.

### SUP-15. Reloj y vigencia en las pruebas
- Decisión propuesta: el reloj se fija por configuración al instante de referencia (`2026-03-02T10:00:00-05:00`). Se pide un modo que parte de ese instante y avanza (para ver la vigencia restante) y un modo congelado. La vigencia de 15 minutos es configurable (por defecto 15) para reproducir ES-12 sin esperar. La validez del JWT usa el mismo reloj, para poder generar un token vencido.
- Razón: ES-12 y ES-11 deben poder reproducirse. Regla: Sección 3 del enunciado, RN-10. Estado: propuesto.

### SUP-16. "Se actualiza sin recargar"
- Decisión propuesta: el frontend consulta periódicamente la negociación mientras no esté en estado final, con un intervalo de hasta 5 segundos. Alternativas push quedan a criterio del ADR si no suman complejidad.
- Regla: RF-F5. Estado: propuesto.

### SUP-17. Tasa y valores congelados en la cotización
- Decisión propuesta: confirmar usa los valores de la cotización (tasa, descuento, comisión, neto, fecha valor), aunque la tabla de tasas haya cambiado entre cotizar y confirmar. El cupo se reserva por la suma de los valores de las facturas. Es la respuesta a la decisión 6 de la sección 7.
- Regla: RN-11, RN-12. Estado: propuesto.

### SUP-18. Semilla: INV-007 `NEGOTIATED` y cupo utilizado 0,00
- Hallazgo: el Anexo A deja INV-007 (3.000,00) en `NEGOTIATED` con el cupo utilizado en 0,00 y sin negociación que la respalde.
- Decisión propuesta: la semilla se carga tal como está. No se crea una negociación para INV-007 ni se ajusta el cupo. Los vectores y escenarios se calculan con utilizado 0,00. INV-007 solo prueba "no elegible por estado".
- Regla: Anexo A, RN-08. Estado: propuesto.

### SUP-19. Bordes del cupo y de la confirmación
- Decisión propuesta:
  - Se puede reservar hasta dejar el disponible exactamente en 0,00. Una reserva mayor al disponible falla con "cupo insuficiente".
  - Varias cotizaciones vigentes sobre la misma factura son posibles (SUP-02). Se confirma una; las otras fallan al revalidar.
  - Una cotización vencida o rechazada no deja reservas parciales (RN-11).
- La simulación nunca reserva ni descuenta cupo (RN-10), aunque el lote sea mayor al disponible. El cupo se valida solo al confirmar. Una cotización `QUOTED` no cuenta en reservado ni en disponible.
- Regla: RN-10, RN-11, RN-12. Estado: propuesto.

### SUP-20. Valores por defecto de reintentos
- Decisión propuesta: 3 intentos por ciclo; espera creciente configurable, por defecto 1 s, 2 s y 4 s, y valores menores para pruebas; `TRANSIENT_ERROR` falla N veces con N configurable, por defecto 2 (ES-06). Un ciclo agotado pasa a `DISBURSEMENT_FAILED`.
- Regla: RN-16, 4.3 del enunciado. Estado: propuesto.

### SUP-21. Límite, reservado y utilizado por proveedor — **aprobado por el usuario**
- Origen: respuesta del usuario a SUP-10: "quiero que se les pueda asignar un límite, reservado y utilizado". El enunciado solo define el cupo del pagador (RN-12). Esto es una extensión.
- Interpretación: cada proveedor tiene su propio límite, reservado y utilizado.
  - Reservado y utilizado del proveedor se derivan de sus propias negociaciones, con las mismas reglas de RN-12 y RN-14 (suma del valor de las facturas). La suma por proveedor coincide con el agregado del pagador.
  - El límite del proveedor es opcional y lo asigna un `OPERATOR`. Sin límite asignado (valor inicial de la semilla para S-001 y S-002) el proveedor solo está limitado por el cupo del pagador. Así se conservan RN-12 y ES-05.
  - Con límite asignado, confirmar exige las dos condiciones en la misma operación atómica: valor del lote menor o igual al disponible del proveedor (límite − reservado − utilizado) y al disponible del pagador. Si falla cualquiera, error de cupo insuficiente sin efectos; el detalle indica cuál. Un límite nunca puede ser menor a reservado + utilizado del proveedor.
  - Asignar o cambiar un límite es una escritura del operador: exige `Idempotency-Key`, queda en la auditoría inmutable (RN-20) y no toca negociaciones en curso.
  - La respuesta del proveedor solo incluye lo suyo (SUP-04, SUP-10).
- Alcance: capacidad nueva, de prioridad menor que RN-01..RN-20 y RF-01..RF-11. Es la extensión `RF-X1` de `docs/requirements.md`. El usuario la aprobó con las recomendaciones de este supuesto (asigna el operador; sin límite asignado rige solo el cupo del pagador). Se implementa después de lo obligatorio y el arquitecto decide el contrato.
- Excepción a RN-19: ver SUP-22 (aprobada por el usuario en G2).
- Regla: RN-12 (sin cambiarla), RN-19, RN-20. Estado: aprobado.

### SUP-22. RF-X1: el operador envía el límite de un proveedor - **aprobado por el usuario en G2**
- Origen: ADR-012, punto 7, y revisión de arquitectura R-07. El usuario aprobó la puerta G2 el 2026-12-21 con el mensaje "Aprueba G2 con la excepción RF-X1".
- Qué es: RF-X1 (SUP-21) deja que un `OPERATOR` envíe en el cuerpo el monto `limit` de un proveedor. Es una excepción administrativa al texto literal de RN-19 ("El cliente envía solo identificadores de facturas, nunca montos, tasas ni estados"). No se cambia el texto de RN-19: el propósito de la regla (que un proveedor no manipule montos, tasas ni estados del flujo de pronto pago) se conserva.
- Barreras:
  - Ruta solo de `OPERATOR`. Ningún `SUPPLIER` puede enviar el monto.
  - El cuerpo rechaza propiedades extra (`additionalProperties: false`); el único campo es `limit`.
  - Validación en el servidor: `limit` mayor o igual a reservado + utilizado del proveedor (SUP-21), y formato de monto válido.
  - Exige `Idempotency-Key` (RN-18).
  - Queda en la auditoría inmutable (RN-20): actor, valor anterior y nuevo.
  - No toca el cálculo (RN-01..RN-07), los estados (RN-13, RN-14) ni las negociaciones en curso.
- Cómo se prueba: un `SUPPLIER` recibe 403 (`FORBIDDEN`) en esa ruta con cualquier cuerpo, antes de leerlo.
- Regla: RN-19 (excepción registrada, texto intacto), RN-18, RN-20. Estado: aprobado.

### SUP-23. Un usuario con varios roles y un rol activo por sesión - **aprobado por el usuario**
- Origen: pedido del usuario: "un usuario puede ser tanto proveedor como operador". Decisión de diseño: ADR-021 (lo escribe `pp-solution-architect`).
- Qué se asume:
  - Un usuario tiene uno o más roles de `SUPPLIER` y `OPERATOR`.
  - En cada sesión actúa con **un solo rol activo**. Lo elige al ingresar y puede cambiarlo después.
  - Con rol activo `SUPPLIER` ve solo lo de su proveedor (RN-19, ES-11, SUP-04). Con `OPERATOR` ve todo.
  - El rol activo sale del token, nunca del cuerpo. Pedir un rol que el usuario no tiene se rechaza. Cambiar de rol emite un token nuevo, sin `Idempotency-Key` (SUP-11).
  - Las reglas de SUP-12 se aplican al rol activo: con `SUPPLIER` activo no se llaman rutas de operador, y con `OPERATOR` activo no se simula, confirma ni cancela.
- Datos de demostración: el Anexo A no cambia. Se agrega el usuario ficticio `mixto@demo.test` con ambos roles, ligado al proveedor S-001. Es solo un dato de prueba; su contraseña de desarrollo va por variable de entorno, como las demás.
- Regla: RN-19 (sin cambiar su texto), RN-20 (el rol activo queda como actor en la auditoría). RN-01..RN-20 no se reinterpretan. Estado: aprobado.
## 3. Decisiones de la sección 7 del enunciado

Se deciden en `docs/architecture-decisions.md` por `pp-solution-architect`. Aquí queda la restricción funcional que deben cumplir.

| Punto | Decisión pedida | Restricción funcional desde el análisis | Quién decide |
|---|---|---|---|
| 1 | Base de datos y atomicidad de reserva y unicidad de negociaciones | Una factura no está en dos negociaciones activas ni con muchas peticiones simultáneas (RN-08, RN-11). Nota: por pedido del usuario la base local pasa de SQLite a PostgreSQL 16 en Docker (ADR-019, en curso). Ningún supuesto SUP-01..SUP-22 cita SQLite; no cambia ninguna regla | Arquitecto en ADR |
| 2 | Mecanismo de idempotencia y tiempo de claves | SUP-09: al menos 24 h, ES-03, ES-04 | Arquitecto en ADR |
| 3 | Concurrencia del cupo y varias instancias | ES-05, RN-12: nunca negativo | Arquitecto en ADR |
| 4 | Pago una sola vez y resultado desconocido | RN-15, RN-17, ES-07 | Arquitecto en ADR |
| 5 | Reinicio a mitad de un desembolso | Retomar lo pendiente, resolver primero lo ambiguo (RF-10) | Arquitecto en ADR |
| 6 | Cambio de tasa entre cotizar y confirmar | SUP-17: manda la cotización | Propuesto aquí; el ADR lo confirma |
| 7 | Hora de cambio de día hábil y cotización de las 23:59 | SUP-03 (aprobado: 00:00 UTC-5) | Usuario en G1; el ADR lo implementa |
| 8 | Servicios de AWS elegidos y descartados | Solo diseño en `ARCHITECTURE.md`, sin código AWS | Arquitecto en ADR |

## 4. Hallazgos

### H-01. PDF frente a la transcripción
- Se extrajo el texto de las 9 páginas del PDF original (archivo `Prueba_TecnicaFullStackSenior.pdf` adjuntado por el usuario en el chat de Kiro) y se comparó con `docs/source/prueba-tecnica.md` palabra por palabra, normalizando formato de Markdown, signos y los saltos de tabla.
- Resultado: **sin diferencias de contenido**. Reglas, tablas, anexos y escenarios coinciden.
- Diferencias solo de forma: la transcripción agrega el título "(transcripción)" y el recuadro de fuente; usa el signo "−" donde el PDF usa "-"; el PDF repite el encabezado de las tablas que continúan en otra página.
- No se editó `docs/source/`. Esta ruta es de solo lectura para los agentes, y el PDF no está guardado en el repositorio. Si el usuario quiere conservarlo como `docs/source/prueba-tecnica.pdf`, debe agregarlo él o pedirlo en otro ítem.
- Limitación: la comprobación fue de texto. No se comparó el diseño visual del PDF.

### H-02. Tensiones internas del enunciado
| Id | Tensión | Tratamiento |
|---|---|---|
| H-02a | RN-19 (toda ruta con JWT) frente a RF-F1 (ingreso) y RF-11 (documentación) | SUP-11 |
| H-02b | ES-02 (motivo por factura ajena) frente a ES-11 (no revelar existencia) | SUP-04 |
| H-02c | RF-07 y RF-F6 (cupo compartido) frente a RN-19 (solo lo suyo) | SUP-10 |
| H-02d | ES-10 pide un error distinto por caso, y la lista de errores tiene solo un tipo de transición | SUP-14 |
| H-02e | RN-18 pide la misma respuesta en solicitudes paralelas y la lista de errores incluye "aún en proceso" | SUP-09 |
| H-02f | Anexo A: INV-007 `NEGOTIATED` con utilizado 0,00 | SUP-18 |
| H-02g | RN-07 (neto mayor que 0) nunca se activa con datos elegibles (neto mínimo 93,50) | Se conserva como protección; sin supuesto |
