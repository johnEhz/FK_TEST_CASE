# Prueba técnica: Desarrollador Full Stack Senior (transcripción)

> **Fuente.** Transcripción literal del PDF original entregado por el evaluador
> (9 páginas). El PDF no estaba en el repositorio al iniciar; se adjuntó en el chat
> de Kiro. Si se agrega el PDF, guárdelo como `docs/source/prueba-tecnica.pdf`; ante
> cualquier diferencia, **manda el PDF**. Ningún agente puede editar este archivo
> salvo para corregir una diferencia de transcripción contra el PDF.

**Caso:** Pronto pago de facturas con cupo del pagador
**Plazo:** 48 horas calendario desde que recibe este documento
**Esfuerzo esperado:** 8 a 12 horas efectivas
**Uso de IA:** obligatorio y evaluado (ver sección 6)

> Todos los datos son ficticios. No necesita cuenta de AWS ni pagar nada. Todo debe correr en su máquina.

## 1. El caso

Una plataforma B2B permite que un **proveedor** cobre sus facturas aprobadas **antes** del vencimiento. Un **banco** le adelanta el dinero con un descuento. Al vencimiento, el **pagador** (la empresa grande) paga la factura completa al banco.

El pagador tiene un **cupo** con el banco. Cada factura adelantada consume cupo, y el cupo **nunca** puede quedar en negativo.

**Su tarea:** construir una versión reducida de este proceso, desde que el proveedor ve sus facturas hasta que el desembolso queda registrado. Incluya lo que pasa cuando algo falla.

| Actor | Qué hace |
|---|---|
| **Proveedor** | Ve sus facturas, simula, confirma, consulta y cancela antes del desembolso. |
| **Operador** (banco) | Ve todas las negociaciones. Reintenta o cierra las que fallaron en el desembolso. |
| **Tesorería** | Sistema externo que paga al proveedor. Usted lo simula (sección 4.3). |

## 2. Reglas de negocio

Son obligatorias. Lo que no esté definido lo decide usted y lo anota como supuesto en el `README.md`.

### Cálculo

| Id | Regla |
|---|---|
| RN-01 | Solo USD, 2 decimales, aritmética decimal exacta. El descuento y la comisión se redondean **una vez por factura**, con **mitad hacia arriba** (0,005 sube a 0,01). Los totales suman valores ya redondeados. |
| RN-02 | **Fecha valor:** hoy si es día hábil. Si no, el siguiente día hábil (lunes a viernes, sin festivos del Anexo A). |
| RN-03 | **Plazo** = días calendario entre la fecha valor y el vencimiento. |
| RN-04 | **Tasa anual:** según el plazo, con la tabla del Anexo A. Aplica a la factura completa. |
| RN-05 | **Descuento** = valor × tasa × plazo / 360. |
| RN-06 | **Comisión** = el mayor entre 2,00 y valor × 0,5 %. |
| RN-07 | **Neto** = valor − descuento − comisión. Es lo que se paga al proveedor y debe ser mayor que 0. |

### Elegibilidad y cupo

| Id | Regla |
|---|---|
| RN-08 | Una factura es elegible si: está `AVAILABLE`, es del proveedor, su plazo está entre 10 y 120 días, vale 100,00 o más y no está en una negociación activa. |
| RN-09 | Una negociación tiene de 1 a 50 facturas del mismo proveedor, sin repetidas. Es **todo o nada**: si una falla, se rechaza todo y se explica el motivo de **cada** factura. |
| RN-10 | **Simular** no reserva nada. La cotización se guarda y vence a los 15 minutos o al cambiar el día hábil. |
| RN-11 | **Confirmar** revalida todo y, en **una sola operación atómica**, reserva el cupo y las facturas. Usa los valores de la cotización. |
| RN-12 | El cupo reservado es la **suma del valor de las facturas** (no del neto). Disponible = límite − reservado − utilizado, y **nunca es negativo**, ni con muchas confirmaciones simultáneas. |

### Estados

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

### Pago, repeticiones y seguridad

| Id | Regla |
|---|---|
| RN-15 | El pago de una negociación ocurre **como máximo una vez**, aunque haya reintentos, mensajes repetidos o respuestas perdidas. |
| RN-16 | Hasta 3 intentos por ciclo, con espera creciente (configurable). Un rechazo definitivo no se reintenta. |
| RN-17 | Si tesorería no responde, el resultado es **desconocido**. Antes de reintentar hay que averiguar el estado real. |
| RN-18 | Toda escritura exige la cabecera `Idempotency-Key`. Misma clave y mismo contenido: misma respuesta, sin efectos nuevos, también en solicitudes paralelas. Misma clave y otro contenido: error. Sin clave: error. Vigencia mínima: 24 horas. |
| RN-19 | Toda ruta (salvo la de salud) exige un JWT válido. Roles: `SUPPLIER` y `OPERATOR`. Un proveedor solo ve lo suyo. El backend decide la autorización. El cliente envía solo identificadores de facturas, nunca montos, tasas ni estados. |
| RN-20 | Cada cambio de estado y cada movimiento de cupo deja un registro que no se edita ni se borra: quién, cuándo, de qué a qué estado y un identificador de correlación que también sale en los logs. |

## 3. Reloj y datos

- El **Anexo A** trae los datos semilla. Cárguelos con un comando.
- La hora debe poder fijarse por configuración. Los ejemplos suponen **lunes 2026-03-02 10:00 (UTC-5)**. El escenario ES-12 y el cálculo de fechas deben poder reproducirse con ese reloj.

## 4. Qué debe construir

### 4.1 Backend (API)

Elija **.NET 8 o superior** o **NestJS**. Las rutas las define usted. Debe cubrir:

| Id | Capacidad |
|---|---|
| RF-01 | Listar facturas del proveedor con su elegibilidad y el motivo si no es elegible. |
| RF-02 | Cotizar un lote: detalle por factura, totales, fecha valor, plazo, tasa y vigencia. |
| RF-03 | Confirmar una cotización. Responde sin esperar el desembolso. |
| RF-04 | Consultar una negociación con su línea de tiempo de estados. |
| RF-05 | Listar negociaciones del proveedor, paginadas. |
| RF-06 | Cancelar una negociación `CONFIRMED`. |
| RF-07 | Consultar el cupo: límite, reservado, utilizado, disponible. |
| RF-08 | Operador: listar negociaciones y filtrar por estado. |
| RF-09 | Operador: reintentar o cerrar una `DISBURSEMENT_FAILED`. |
| RF-10 | Proceso asíncrono de desembolso con reintentos y manejo de resultado ambiguo. |
| RF-11 | Documentación de la API (OpenAPI u otra). |

Los errores tienen un formato estable: código legible, mensaje, detalle por campo o factura y correlación. Debe poder distinguirse: datos inválidos, sin autenticar, sin permiso, no encontrado, factura no elegible, cupo insuficiente, cotización vencida, transición no permitida, falta de clave, clave reutilizada con otro contenido y solicitud idéntica aún en proceso.

### 4.2 Frontend (Angular 17 o superior)

| Id | Capacidad |
|---|---|
| RF-F1 | Ingreso con un usuario de cada rol (mecanismo simple, a su elección). |
| RF-F2 | Lista de facturas con selección de las elegibles. |
| RF-F3 | Simulación con el desglose que entrega el backend y la vigencia restante. |
| RF-F4 | Confirmación que evita el doble envío (doble clic, recarga, reintento tras falla de red). |
| RF-F5 | Lista y detalle de negociaciones con línea de tiempo. El estado se actualiza sin recargar. |
| RF-F6 | Cupo disponible visible en el flujo. |

Se espera: estados de carga y de error claros, validación junto al campo, formato de moneda, vista móvil y de escritorio, y accesibilidad básica (etiquetas, teclado, foco visible, contraste, `aria-live`). **El frontend muestra lo que calcula el backend y no recalcula dinero.** No se pide un diseño sofisticado.

### 4.3 Tesorería simulada

Un adaptador local que ejecuta un pago con una referencia y permite consultar su estado por esa referencia. Debe poder comportarse así (por configuración):

| Modo | Comportamiento |
|---|---|
| `OK` | Paga y confirma. |
| `TRANSIENT_ERROR` | Falla N veces con error temporal y luego paga. |
| `TIMEOUT_AFTER_SUCCESS` | **Paga**, pero la respuesta nunca llega. |
| `PERMANENT_REJECTION` | Rechaza de forma definitiva. |

Debe llevar un registro de los pagos realmente ejecutados, para comprobar que no hubo pagos dobles.

### 4.4 Persistencia y procesamiento asíncrono

Use la base de datos que prefiera, siempre que corra local y sin costo. Para el procesamiento asíncrono use un mecanismo local con **entrega al menos una vez** (puede haber mensajes repetidos). Docker es bienvenido, no obligatorio.

### 4.5 Arquitectura y AWS (solo diagrama)

No despliega nada. En `ARCHITECTURE.md` entregue dos vistas separadas: **(1)** lo que implementó y corre en su máquina, y **(2)** cómo lo operaría en producción en AWS. Elija solo los servicios que le sirvan y justifique cada uno. Más servicios no suman puntos. La vista 2 debe mostrar: despliegue, comunicación entre componentes, datos, flujo síncrono y asíncrono, reintentos y duplicados, fallas parciales, seguridad y secretos, observabilidad, escalabilidad y trazabilidad. Incluya una tabla de **al menos 5 fallas** y cómo responde la solución a cada una.

## 5. Escenarios que se ejecutarán

Su solución debe comportarse así. Entregue una colección de solicitudes (`.http`, Postman o `curl`) que los reproduzca.

| Id | Escenario | Resultado esperado |
|---|---|---|
| ES-01 | Lote válido con tesorería `OK`. | `DISBURSED`. Cupo pasa a utilizado. Un solo pago. |
| ES-02 | Lote con una factura de plazo menor a 10 días, una de otro proveedor y una bloqueada. | Rechazo total con un motivo por factura. Nada se reserva. |
| ES-03 | Misma confirmación, misma clave: dos veces y 20 en paralelo. | Una sola negociación y una sola reserva. |
| ES-04 | Misma clave con contenido distinto. | Error. Sin efectos. |
| ES-05 | Dos proveedores confirman a la vez lotes que juntos superan el cupo. | Solo uno se confirma. El disponible nunca es negativo. |
| ES-06 | Tesorería `TRANSIENT_ERROR` (2 fallas). | `DISBURSED` al tercer intento. Un pago. |
| ES-07 | Tesorería `TIMEOUT_AFTER_SUCCESS`. | Sin pago doble. Termina en `DISBURSED`. La línea de tiempo muestra la ambigüedad y cómo se resolvió. |
| ES-08 | Tesorería `PERMANENT_REJECTION`. | `DISBURSEMENT_FAILED` con cupo reservado. El operador cierra y todo se libera. |
| ES-09 | El mismo mensaje de desembolso llega dos veces. | Sin segundo pago ni cambios de estado. |
| ES-10 | Cancelar una `DISBURSED`. Reintentar una que no falló. Un proveedor usa una ruta de operador. | Rechazo sin cambios, con un error distinto para cada caso. |
| ES-11 | Un proveedor ve algo de otro. Token vencido. Token alterado. | Acceso denegado, sin revelar si el recurso existe. |
| ES-12 | Confirmar una cotización vencida. | Error de vigencia. Sin efectos. |

## 6. Uso de IA: parte evaluada (10 de 100 puntos)

**Debe usar IA** (Kiro, Copilot, ChatGPT, Claude, Cursor u otra) y **demostrarlo**. No se evalúa la herramienta. Se evalúa cómo la dirige, cómo verifica lo que produce y qué decide usted.

### Qué entregar: `AI_USAGE.md`

Documéntelo **mientras trabaja**, no al final. Para cada interacción relevante:

| Campo | Qué escribir |
|---|---|
| Herramienta | Cuál usó. |
| Prompt | El texto (puede anonimizarlo), en orden cronológico. |
| Objetivo y contexto | Qué quería lograr y qué información dio a la IA. |
| Resultado | Qué le devolvió. |
| Su decisión | Qué aceptó, qué modificó y qué descartó, y por qué. |
| Cómo lo verificó | Prueba, lectura, ejecución, revisión de seguridad. |

Además, al final del archivo:

1. **Errores de la IA:** respuestas incorrectas, inseguras o inventadas que encontró y cómo las detectó. Si no encontró ninguna, explique cómo comprobó que no las había.
2. **Protección de información:** qué no pegó en la herramienta y cómo cuidó credenciales y datos.
3. **Reflexión:** ventajas y límites que encontró, con ejemplos concretos de este trabajo.

### Cómo se evaluará

| Se mira | Qué es una buena señal |
|---|---|
| **Calidad del contexto** | Prompts que incluyen reglas, restricciones y criterios de aceptación, no pedidos vagos. |
| **Pensamiento crítico** | Errores de la IA detectados y corregidos. Propuestas descartadas con razón técnica. |
| **Verificación** | Pruebas, vectores y lectura del código generado antes de aceptarlo. |
| **Seguridad y privacidad** | Sin secretos ni datos reales en prompts, código o historial. |
| **Coherencia** | `AI_USAGE.md` coincide con los commits y con el código entregado. |
| **Dominio del código** | En la sustentación puede explicar y modificar cualquier parte, la haya escrito usted o la IA. |

**No se evalúa** la cantidad de prompts ni la cantidad de código generado. Un registro inventado, que no coincida con el código, o prompts con datos sensibles pueden invalidar la entrega.

## 7. Decisiones que usted debe tomar

No hay una única respuesta correcta. Decida, justifique en el `README.md` o `ARCHITECTURE.md`, y esté listo para defenderlo:

1. La base de datos y cómo garantiza la atomicidad de la reserva y la unicidad de las negociaciones.
2. El mecanismo de idempotencia y cuánto tiempo guarda las claves.
3. Cómo protege el cupo contra concurrencia y qué pasa con varias instancias.
4. Cómo asegura que el pago ocurra una sola vez y cómo resuelve el resultado desconocido.
5. Qué pasa si el sistema se reinicia a mitad de un desembolso.
6. Qué ocurre si cambia la tasa entre cotizar y confirmar.
7. A qué hora cambia el día hábil y qué se hace con una cotización de las 23:59.
8. Qué servicios de AWS elegiría y cuáles descartaría.

## 8. Qué entregar

Repositorio **público** en GitHub con este contenido (se aceptan variantes justificadas):

| Entregable | Contenido |
|---|---|
| `/frontend` y `/backend` | Código fuente. |
| `README.md` | Cómo instalar, configurar, cargar datos, ejecutar backend y frontend, con versiones, usuarios de prueba, ejemplos de uso, **supuestos** y limitaciones. Otra persona debe poder ejecutarlo sin ayuda. |
| `ARCHITECTURE.md` | Las dos vistas (sección 4.5), decisiones, justificación de la persistencia, seguridad, idempotencia, errores, trazabilidad, riesgos y mejoras para producción. Mermaid, Draw.io, SVG, PNG o PDF. |
| `AI_USAGE.md` | Sección 6. |
| `BUSINESS_SUMMARY.md` | Máximo 2 páginas, sin tecnicismos, para una persona de negocio: qué problema se resuelve, quién gana, cómo funciona, qué reglas garantiza, qué riesgos evita, qué límites tiene y qué falta para operar de verdad. |
| `.env.example` | Variables sin valores reales. |
| `/docs/requests` | Colección de solicitudes para los escenarios ES-01 a ES-12. |
| Base de datos | Scripts o migraciones y datos semilla. |

**Mínimos para que se evalúe:** se ejecuta con el `README.md`; los vectores del Anexo B dan exacto; no hay secretos reales en el repositorio ni en su historial (si uno llegó al historial, se considera expuesto); hay al menos 10 commits con mensajes comprensibles que muestren la evolución.

### Entrega

1. Cree el repositorio público con un nombre neutro (por ejemplo, `prueba-pronto-pago`).
2. Haga commits pequeños y frecuentes.
3. Dentro de las 48 horas, envíe el enlace y el hash del último commit al correo de quien le envió la prueba. Los commits posteriores no se evalúan.
4. Si algo es ambiguo, **no espere respuesta**: decida, y anótelo como supuesto.
5. Después será citado a una **sustentación de 30 a 45 minutos**: demostración, decisiones, una regla en el código, un escenario de falla, la idempotencia, el uso de IA y un cambio pequeño de requerimiento.

### Restricciones

Un solo lenguaje de backend. Sin costos ni cuentas privadas. La aplicación corre sin credenciales de AWS. Sin datos reales ni información propietaria. Puede hacer el repositorio privado o borrarlo 5 días hábiles después de la decisión del proceso.

## 9. Cómo se evalúa

| Competencia | Puntos |
|---|---:|
| Comprensión del problema y reglas financieras | 15 |
| Backend y lógica de programación | 20 |
| Frontend y experiencia de usuario | 10 |
| Arquitectura y diseño en AWS | 15 |
| Integridad de datos, seguridad, idempotencia y fallas | 15 |
| Calidad del código y pruebas | 10 |
| **Uso efectivo y responsable de IA** | **10** |
| Documentación y comunicación de negocio | 5 |
| **Total** | **100** |

Se valora la simplicidad, la seguridad y el criterio. No se premia la cantidad de código, de componentes ni de servicios. Pueden invalidar la entrega, sin importar el puntaje: secretos expuestos, pagos duplicados reproducibles, acceso a datos de otro proveedor, reglas críticas solo en el frontend, registro de IA falso o no poder explicar el código entregado.

**Opcional** (solo suma si lo obligatorio está sólido): pantalla de operador, tarea que detecta negociaciones atascadas en `DISBURSING`, notificación simulada por correo, CI que ejecute las pruebas.

**Fuera de alcance:** proveedores de identidad reales, firma electrónica, contabilidad, recaudo al vencimiento, reportes, multimoneda y despliegues reales en la nube.

## Anexo A. Datos semilla (ficticios)

**Pagador P-001**, Corporación Ancla Demo S.A.: cupo límite 50.000,00. Reservado 0,00. Utilizado 0,00.

| Proveedor | Nombre | Usuario | Rol |
|---|---|---|---|
| S-001 | Proveedor Andino Demo S.A. | `proveedor1@demo.test` | `SUPPLIER` |
| S-002 | Distribuciones Litoral Demo Cía. Ltda. | `proveedor2@demo.test` | `SUPPLIER` |
| n/a | Operador del banco | `operador@demo.test` | `OPERATOR` |

| Plazo (días) | Tasa anual |
|---|---:|
| 10 a 30 | 9,00 % |
| 31 a 60 | 10,50 % |
| 61 a 90 | 12,00 % |
| 91 a 120 | 13,50 % |

**Festivos:** `2026-03-09` y `2026-05-01`.

| Factura | Proveedor | Valor (USD) | Vencimiento | Estado |
|---|---|---:|---|---|
| INV-001 | S-001 | 10.000,00 | 2026-04-16 | AVAILABLE |
| INV-002 | S-001 | 2.500,50 | 2026-04-01 | AVAILABLE |
| INV-003 | S-001 | 1.006,00 | 2026-04-01 | AVAILABLE |
| INV-004 | S-001 | 200,00 | 2026-03-12 | AVAILABLE |
| INV-005 | S-001 | 8.000,00 | 2026-03-06 | AVAILABLE |
| INV-006 | S-001 | 5.000,00 | 2026-09-30 | AVAILABLE |
| INV-007 | S-001 | 3.000,00 | 2026-05-15 | NEGOTIATED |
| INV-008 | S-001 | 4.200,00 | 2026-05-29 | AVAILABLE |
| INV-009 | S-001 | 12.000,00 | 2026-06-10 | AVAILABLE |
| INV-010 | S-002 | 7.500,00 | 2026-04-20 | AVAILABLE |
| INV-011 | S-002 | 30.000,00 | 2026-04-15 | AVAILABLE |
| INV-012 | S-001 | 30.000,00 | 2026-04-15 | AVAILABLE |
| INV-013 | S-001 | 1.500,00 | 2026-04-10 | BLOCKED |

## Anexo B. Vectores de referencia

Con fecha valor 2026-03-02. Su implementación debe dar exactamente estos valores. Quien evalúe usará además otros casos de borde.

| Factura | Plazo | Tasa | Descuento | Comisión | Neto |
|---|---:|---:|---:|---:|---:|
| INV-001 | 45 | 10,50 % | 131,25 | 50,00 | 9.818,75 |
| INV-002 | 30 | 9,00 % | 18,75 | 12,50 | 2.469,25 |
| INV-004 | 10 | 9,00 % | 0,50 | 2,00 | 197,50 |
