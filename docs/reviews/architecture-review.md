# Revisión del diseño P2-ARCH (ítem P2-REV)

- Revisor: `pp-qa-security` (no es el autor del diseño). Fecha: 2026-12-21.
- Material revisado: rama `docs/p2-arch`, commit `d7a61b1`: `ARCHITECTURE.md`, `docs/architecture-decisions.md` (ADR), `docs/api/openapi.yaml`, `docs/api/errors.md`, `docs/api/README.md`. Se leyó con `git show`; no se cambió su rama.
- Comparado con: `docs/source/prueba-tecnica.md` (sección 7, RN, ES), `.kiro/steering/architecture.md`, `docs/requirements.md`, `docs/acceptance-criteria.md`, `docs/assumptions.md` (SUP-03, 04, 05, 10, 11, 13, 21; rama `docs/p1-ba`).
- Alcance: revisión de documentos. **No se ejecutó código ni pruebas** (no existe aún). El YAML de `openapi.yaml` **no se validó con un parser** (NO EJECUTADO: el entorno no tiene PyYAML ni js-yaml); la lectura fue manual.
- Referencias `archivo:línea` son de la rama `docs/p2-arch`. Abreviaturas: ADR = `docs/architecture-decisions.md`, ARQ = `ARCHITECTURE.md`, OAS = `docs/api/openapi.yaml`, ERR = `docs/api/errors.md`, APIR = `docs/api/README.md`.

## 1. Veredicto

**Aprobable para G2 con condiciones.** No hay hallazgos bloqueantes. Hay 2 altos que conviene corregir antes de congelar los contratos (R-01, R-02), 10 medios y 10 bajos. Ningún hallazgo cambia una regla RN-01..RN-20.

| Severidad | Cantidad | Ids |
|---|---|---|
| Bloqueante | 0 | |
| Alta | 2 | R-01, R-02 |
| Media | 10 | R-03 a R-12 |
| Baja | 10 | R-13 a R-22 |

## 2. Hallazgos

### Altos

**R-01 (Alta). `POST /dev/reset` borra la auditoría, pero la auditoría tiene triggers que abortan todo `DELETE`.**
- Evidencia: ADR:227 (triggers `BEFORE DELETE` con `RAISE(ABORT)`); OAS:631 ("Borra negocio, auditoria, claves, outbox y pagos"); ADR:257; APIR:145 y APIR:153 (ES-05 "repetir en bucle con `dev/reset`").
- Efecto: o el reset falla con 500 (los escenarios en bucle no se pueden repetir), o el implementador desactiva los triggers y la inmutabilidad (RN-20) queda en duda.
- Recomendación: definir en el ADR que el reset recrea el archivo de base (o ejecuta migraciones desde cero) solo en Development, sin quitar triggers en una base viva.

**R-02 (Alta). No queda definido cuándo `negotiation_items.is_active` vale 1, y de eso depende la barrera de unicidad de RN-08.**
- Evidencia: ADR:56 y ARQ:84 (índice único parcial `WHERE is_active = 1`); ADR:113 ("Inserta `negotiation_items.is_active = 1`" al confirmar); ADR:190 (los ítems se guardan al simular, con valores congelados).
- Efecto: si los ítems se insertan al simular con `is_active = 1`, dos cotizaciones `QUOTED` de la misma factura chocan (contradice SUP-02: `QUOTED` no bloquea). Si se insertan al confirmar, el congelamiento de ADR-010 queda sin lugar donde vivir.
- Recomendación: escribir en ADR-005 que simular inserta con `is_active = 0` y confirmar hace `UPDATE ... SET is_active = 1` en la misma transacción, y añadir una prueba de dos `QUOTED` sobre una factura.

### Medios

**R-03 (Media). La rama "tesorería no responde a la consulta" (RN-17, SUP-13) no se puede reproducir.**
- Evidencia: ADR:290 ("`GetPaymentAsync` nunca falla en los cuatro modos"); ADR:165 y ADR:169 (rutas `PAYMENT_UNCONFIRMED`, `payment_unconfirmed`); ERR:45; ARQ:284.
- Efecto: `paymentUnconfirmed = true` y el rechazo de cierre por `PAYMENT_UNCONFIRMED` no los activa ningún modo de ES-07/ES-08. Código sin prueba de extremo a extremo.
- Recomendación: exigir pruebas de integración con un `ITreasuryGateway` falso cuya consulta no responde (o un modo `/dev/treasury` extra) y listarlas en el plan de pruebas.

**R-04 (Media). El contrato no dice qué hacer con una factura que incumple varias condiciones en el mismo lote.**
- Evidencia: ERR:63 ("Una factura puede tener más de un motivo") frente a ERR:27 y ERR:42 ("un elemento por cada factura"); OAS:887-897 (`InvoiceError` con un solo `code`); OAS:975-977 (`GET /invoices` sí devuelve varios motivos).
- Efecto: RN-09 pide "el motivo de cada factura". Dos implementaciones válidas darán respuestas distintas y la prueba de ES-02 será ambigua.
- Recomendación: fijar una regla: un elemento por motivo (mismo `invoiceId` repetido) o un orden de precedencia, y reflejarlo en el esquema y en un ejemplo.

**R-05 (Media). Los ganchos `/dev` dependen de una sola barrera (el nombre del entorno) y uno de ellos es destructivo.**
- Evidencia: ADR:251-257; ARQ:311; OAS:14; OAS:626-644 (`reset` borra datos). El OpenAPI incluye las rutas `/dev` como parte del contrato.
- Efecto: una variable `ASPNETCORE_ENVIRONMENT=Development` olvidada en un despliegue expone `reset` y el cambio de reloj. Hoy no hay prueba que lo impida.
- Recomendación: añadir una segunda condición (`Dev:EnableHooks=true`, por defecto falso fuera de la semilla local), que la app no arranque con ganchos activos y entorno distinto de Development, y una prueba de integración en `Production` que exija 404 en `/dev/*` y ausencia en `/openapi/v1.json`.

**R-06 (Media). Los ganchos `/dev` quedan exentos de `Idempotency-Key`, y eso no está aprobado.**
- Evidencia: ADR:129 ("No llevan clave... los ganchos `/dev`"); ADR:252; OAS:26; APIR:22. RN-18 y `architecture.md` §5 dicen "toda escritura". SUP-11 (aprobado) exime solo el ingreso.
- Efecto: una prueba que recorra todas las escrituras sin clave y espere `IDEMPOTENCY_KEY_REQUIRED` falla en Development.
- Recomendación: que Conductor lo registre como supuesto nuevo y lo apruebe el usuario, o exigir la clave también en `/dev`.

**R-07 (Media). RF-X1 envía un monto (`limit`). Juicio: no viola el propósito de RN-19, pero sí su texto literal y necesita un registro explícito.**
- Evidencia: RN-19 ("El cliente envía solo identificadores de facturas, nunca montos, tasas ni estados"); OAS:1268-1277; OAS:451-502; ADR:119 y ADR:217; SUP-21 (aprobado por el usuario, el operador asigna el límite).
- Análisis: RN-19 protege el flujo del proveedor contra valores manipulados. `limit` es un parámetro administrativo solo del `OPERATOR` (ruta con rol, `additionalProperties: false`, validación `>= reservado + utilizado`, clave de idempotencia, auditoría, sin tocar el cálculo ni los estados). Ningún proveedor puede enviarlo. El riesgo es solo de lectura estricta de la regla.
- Recomendación: que ADR-012 punto 7 pase a `docs/assumptions.md` (entrada citada en SUP-21) y que la puerta G2 lo confirme por escrito; QA prueba que `SUPPLIER` recibe 403 en esa ruta con cualquier cuerpo.

**R-08 (Media). "Propiedades extra se rechazan" exige configuración que no figura en el diseño.**
- Evidencia: OAS:995 y OAS:1271 (`additionalProperties: false`); ERR:38 (propiedades extra, por ejemplo montos o estados, dan `VALIDATION_ERROR`).
- Efecto: por defecto `System.Text.Json` ignora los miembros desconocidos. Un cliente que envía `{"invoiceIds":[...],"amount":1}` recibiría 201 en vez de 400.
- Recomendación: anotar en ADR-014 que se activa `JsonUnmappedMemberHandling.Disallow` (o equivalente) y que el error pasa por el manejador estable; añadir prueba con cuerpo con `amount`, `rate`, `status`, `role`, `supplierId`.

**R-09 (Media). El estado de los ganchos de reloj y de tesorería no dice dónde vive, y rompe "varias instancias".**
- Evidencia: ADR:88-89 y ADR:95 (`/dev/clock` cambia el reloj de negocio); ADR:253-254 y ADR:288 (`/dev/treasury` cambia el modo); ADR:65 (modo solo-API o solo-trabajador).
- Efecto: si el modo vive en memoria, una instancia (o el trabajador separado) no ve el cambio de la otra. ES-07 o ES-12 darían resultados distintos según la instancia.
- Recomendación: guardar reloj y modo de tesorería en una tabla de configuración de la base (solo Development) o declarar que los escenarios se ejecutan con una sola instancia.

**R-10 (Media). No hay decisión de CORS entre el frontend Angular y la API.**
- Evidencia: búsqueda de "CORS" sin resultados en los cinco documentos; ARQ:10 y ARQ:26-47 (frontend separado, origen distinto); OAS:16 (`http://localhost:5080`).
- Efecto: sin política, el navegador bloquea toda llamada del frontend (RF-F1..RF-F6). Con una política abierta (`AllowAnyOrigin`) se debilita la seguridad.
- Recomendación: añadir al ADR-012 o ADR-014 un `Cors:AllowedOrigins` por configuración (origen del `ng serve`), sin comodines y con `Authorization`, `Idempotency-Key` y `X-Correlation-Id` permitidas y expuestas (`Idempotent-Replayed`, `Retry-After`).

**R-11 (Media). Las opciones de SQLite que sostienen las invariantes son por conexión y el ADR no lo dice.**
- Evidencia: ADR:50 (`busy_timeout` 5000 ms, `PRAGMA foreign_keys = ON`, WAL).
- Efecto: `foreign_keys` y `busy_timeout` se pierden en cada conexión nueva del pool. Sin ellos hay `SQLITE_BUSY` inmediato con 20 solicitudes en paralelo (ES-03) y claves foráneas sin aplicar.
- Recomendación: indicar que se fijan en cada apertura de conexión (interceptor de EF Core o cadena `Foreign Keys=True;Default Timeout=5`) y probarlo con una conexión nueva.

**R-12 (Media). Las liberaciones de cupo no dicen qué pasa si el `UPDATE` afecta 0 filas.**
- Evidencia: ADR:118 (`... WHERE reserved_cents >= @total`).
- Efecto: si el código ignora el conteo, una liberación fallida deja facturas liberadas y cupo reservado (o al revés) sin error, y RN-12/RN-14 se rompen en silencio.
- Recomendación: exigir en ADR-005 que 0 filas en una liberación o en el paso a `DISBURSED` aborta la transacción con error interno, con una prueba.

### Bajos

**R-13 (Baja). Confirmar una cotización que el barrido ya pasó a `EXPIRED` puede dar `TRANSITION_NOT_ALLOWED` en vez de `QUOTE_EXPIRED`.**
- Evidencia: ADR:109 (diagnóstico lista `QUOTE_EXPIRED` o `TRANSITION_NOT_ALLOWED`); ADR:202 (devuelve `QUOTE_EXPIRED` "si aún no estaba"); ERR:44.
- Recomendación: decir en ERR y OAS que `confirm` sobre `EXPIRED` siempre devuelve `QUOTE_EXPIRED`, y probarlo con el barrido ya ejecutado (ES-12 no debe depender de si corrió).

**R-14 (Baja). El arrendamiento del trabajador (30 s) no se renueva.**
- Evidencia: ADR:149, ADR:180.
- Efecto: una llamada lenta a tesorería puede superar 30 s y otra instancia retoma el mensaje. No hay doble pago porque la tesorería deduplica por referencia (ADR:163), pero el contador de intentos puede contarse dos veces.
- Recomendación: anotar el atajo (`// shortcut`) o fijar un tiempo de espera de tesorería menor que el arrendamiento.

**R-15 (Baja). No se fija el valor por defecto de `Clock:Mode`, y con el reloj congelado el JWT nunca vence.**
- Evidencia: ADR:89, ADR:95, ADR:212 (`ClockSkew` en cero, vigencia 60 min).
- Recomendación: declarar el modo por defecto (por ejemplo `Frozen` solo en Development) y avisar en el README que fuera de Development se usa `System`.

**R-16 (Baja). El gancho de ES-09 publica otro `message_id`; no es el "mismo mensaje" del enunciado.**
- Evidencia: ADR:154; OAS:595-602.
- Recomendación: aceptarlo y dejar escrito en el plan de pruebas que una entrega real repetida se prueba con una prueba de integración que libera el arrendamiento y reprocesa el mismo `message_id`.

**R-17 (Baja). El barrido de expiración puede duplicar filas de auditoría con varias instancias.**
- Evidencia: ADR:200 ("`UPDATE` ... inserta una fila de auditoría por negociación").
- Recomendación: auditar solo las filas realmente cambiadas (`UPDATE ... RETURNING id`) dentro de la misma transacción.

**R-18 (Baja). Dos bordes de idempotencia sin definir.**
- Evidencia: ADR:136 (la fila se borra en 400/5xx) frente a ADR:134 (un perdedor espera en `IN_PROGRESS`); ERR:70-71 (validación antes que la clave) frente a ADR:129 y ADR:131.
- Efecto: un perdedor que espera cuando la fila desaparece no tiene camino definido; y una solicitud con cuerpo inválido y sin clave devuelve `VALIDATION_ERROR`, no `IDEMPOTENCY_KEY_REQUIRED`.
- Recomendación: que el perdedor vuelva a intentar el `INSERT`; y fijar un orden (clave ausente primero) en ERR.

**R-19 (Baja). La línea de tiempo del proveedor no dice qué eventos se ocultan.**
- Evidencia: APIR:115-116 (la secuencia salta del 3 al 5); ADR:226 (8 tipos de auditoría); OAS:1140-1149 (7 tipos visibles).
- Recomendación: documentar qué filas ve cada rol (SUP-04) y que `sequence` es por negociación, sin huecos visibles.

**R-20 (Baja). "Valor sin cambios" al confirmar no es parte del `UPDATE` atómico.**
- Evidencia: ADR:110 (el `UPDATE` filtra por id, proveedor y estado) frente a ADR:191 (revalida valor).
- Recomendación: añadir `AND amount_cents = <valor cotizado>` al `UPDATE` de facturas, o declarar que ninguna ruta cambia el valor.

**R-21 (Baja). No hay prueba prevista con dos procesos reales sobre el mismo archivo.**
- Evidencia: ADR:57 y ADR:116 ("correcto con varias instancias"); ARQ:319.
- Recomendación: incluir en el plan de pruebas ES-05 con dos procesos de la API y un trabajador apagado en uno de ellos; límite conocido: solo vale en la misma máquina (ya anotado en ADR:57).

**R-22 (Baja). El ingreso no tiene limitación de intentos ni protección contra diferencia de tiempos.**
- Evidencia: ARQ:312, ARQ:408 (limitación aceptada); ADR:211.
- Recomendación: verificar un hash ficticio cuando el correo no existe para igualar tiempos; el resto ya está declarado como mejora.

## 3. Cobertura de cada invariante de `architecture.md`

| Invariante | Mecanismo en el diseño | Resultado |
|---|---|---|
| Dinero exacto (RN-01) | `decimal`, centavos enteros en SQLite, texto decimal en la API, redondeo por componente (ADR:70-82). Vectores del Anexo B reproducidos: INV-004 = 200 × 0,09 × 10 / 360 = 0,50. | Cumple |
| Cupo nunca negativo (RN-12) | `UPDATE` condicional, transacción única y `CHECK` en la tabla (ADR:100-121, ARQ:79). | Cumple. Ver R-11, R-12 |
| Todo o nada (RN-09, RN-11) | Rollback total, motivo por factura (ADR:110, ADR:114). | Cumple. Ver R-04 |
| Una factura, una negociación activa (RN-08) | `UPDATE ... WHERE status='AVAILABLE'` más índice único parcial (ADR:56). | Parcial. Ver R-02 |
| Idempotencia (RN-18) | Tabla con unicidad (`caller_id`, `key`), hash canónico, `IN_PROGRESS`/`COMPLETED`, 24 h, registro antes del efecto (ADR:123-140). | Cumple. Ver R-06, R-18 |
| Pago una vez (RN-15) | Referencia `PAY-<id>`, `UNIQUE` en tesorería, consulta antes de pagar (ADR:158-173). | Cumple. Ver R-14 |
| Resultado desconocido (RN-17) | Consultar por referencia tras timeout, nunca pagar a ciegas (ADR:165). | Cumple en papel. Ver R-03 |
| Mensajes repetidos (ES-09) | Consumidor verifica estado y referencia (ARQ:282). | Cumple. Ver R-16 |
| Reinicio a mitad de desembolso | Outbox, arrendamiento y retoma consultando primero (ADR:175-185). | Cumple |
| Transiciones válidas (RN-13) | Máquina en el dominio y `UPDATE ... WHERE status = @esperado` (ARQ:112, ADR:170). | Cumple |
| Auditoría inmutable (RN-20) | Solo `AppendAsync` más triggers (ADR:227). | Cumple salvo R-01 |
| Autorización en backend (RN-19) | JWT en cada ruta salvo salud, ingreso y documentación (SUP-11); rol y proveedor del token (ADR:207-220). | Cumple. Ver R-07, R-08 |
| Sin fuga de existencia (ES-11) | Filtro por `supplier_id`, `NOT_FOUND` idéntico, `FORBIDDEN` antes del recurso (ADR:214, ERR:76-82). | Cumple |

## 4. Respuestas a las preguntas del ítem

1. **SQLite y RN-12 con varias instancias.** La reserva es correcta con varias instancias en la misma máquina: el bloqueo de escritura del archivo serializa los `UPDATE` condicionales, y el `CHECK` es la última barrera (ADR:116-117). Límite ya reconocido: solo en un equipo (ADR:57). El arrendamiento del trabajador es un `UPDATE` condicional y es correcto (ADR:149). Faltan las precisiones de R-11 y la prueba de R-21.
2. **Idempotencia en paralelo.** Correcta: la unicidad decide quién gana sin lectura previa, y los efectos y `COMPLETED` van en un mismo `COMMIT` (ADR:132-135). Pendientes menores: R-18.
3. **Pago una sola vez y resultado desconocido.** Correcto para los cuatro modos. La rama de consulta sin respuesta no es reproducible (R-03).
4. **Privacidad SUP-04.** Se cumple en rutas y errores: mismo código, mensaje, forma y HTTP para ajeno e inexistente; los errores de lote repiten solo ids enviados; `FORBIDDEN` no incluye el recurso. Excepción aceptada por el usuario: `payerAvailable` (SUP-10).
5. **Montos, tasas, estados y rol del cliente.** Ningún esquema de solicitud los declara. Excepción: `limit` en RF-X1 (R-07). Depende de que el deserializador rechace propiedades extra (R-08).
6. **Los 11 tipos de error.** Están los 11 en ERR:36-48 y OAS:832-846, más `INTERNAL_ERROR`. Se distinguen `INSUFFICIENT_CREDIT` por `scope` y los tres casos de ES-10 por `context` (ERR:146-152).
7. **Ganchos solo-Development.** Suficientes para un entorno local, no endurecidos (R-05, R-06, R-09, R-01).
8. **ES-03 y ES-05 reproducibles.** Sí: el diseño exige scripts en paralelo (APIR:164, APIR:168-211) y los datos del Anexo A coinciden (INV-011 y INV-012 valen 30.000,00; el cupo es 50.000,00). ES-01..ES-12 tienen ruta de reproducción en APIR:147-160.
9. **ADR de la sección 7.** Las 8 decisiones están en ADR-001, 004, 005, 006, 008, 009, 010 y 015 (ADR:9-18). La hora de cambio de día (00:00 UTC-5) y la cotización de las 23:59 coinciden con SUP-03 (ADR:90-92).

## 5. Qué no se revisó

- Validez sintáctica del YAML de `openapi.yaml` (NO EJECUTADO, sin parser disponible).
- Coherencia fina entre `ARCHITECTURE.md` vista 2 (AWS) y costos; solo se revisó que no haya AWS en el código.
- `docs/acceptance-criteria.md` y `docs/requirements.md` no se leyeron completos; solo se usaron los supuestos y las referencias que citan los ADR (por ejemplo, la matriz de roles y los valores derivados de INV-003 e INV-010, esto último sin verificar INV-003). Cruce de AC contra contrato: NO EJECUTADO.

Riesgo que queda: los hallazgos R-01 y R-02 pueden dar un defecto en BE-* si no se corrigen en el ADR antes de G2.
