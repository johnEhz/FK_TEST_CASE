# Requisitos funcionales: Pronto pago de facturas con cupo del pagador

- Ítem: P1-BA. Dueño: `pp-business-analyst`. Estado: borrador para la puerta G1 (aprobación del usuario).
- Fuentes: `docs/source/prueba-tecnica.md` (verificada contra el PDF original, ver `docs/assumptions.md`, sección "Hallazgos") y `.kiro/steering/business-rules.md`.
- Las reglas RN-01..RN-20 **no se copian ni se reinterpretan aquí**: se citan por id. El texto literal vive en `.kiro/steering/business-rules.md`.
- Los supuestos (`SUP-xx`) están en `docs/assumptions.md`. Los criterios (`AC-xxx`) y la matriz de trazabilidad están en `docs/acceptance-criteria.md`.
- Este documento es funcional. No elige tecnología ni diseño; eso es de P2-ARCH.

## 1. Objetivo y alcance

Un proveedor cobra sus facturas aprobadas antes del vencimiento. El banco le adelanta el dinero con descuento. El cupo del pagador (P-001) limita cuánto se puede adelantar y nunca queda en negativo. Se construye desde que el proveedor ve sus facturas hasta que el desembolso queda registrado, incluidas las fallas.

Dentro del alcance: RN-01..RN-20, RF-01..RF-11, RF-F1..RF-F6, ES-01..ES-12, tesorería simulada con registro de pagos, reloj fijable, semilla del Anexo A, vectores del Anexo B.
Opcional (solo tras VAL-1): pantalla de operador, detector de atascos en `DISBURSING`, correo simulado, CI.
Fuera de alcance: identidad real, firma electrónica, contabilidad, recaudo al vencimiento, reportes, multimoneda, nube real.

Prioridad (de `project-context.md`): P1 reglas financieras; P2 reserva atómica e idempotencia; P3 pagos y fallas; P4 seguridad; P5 API; P6 frontend; P7 pruebas y documentación.

## 2. Actores y roles

| Actor | Rol JWT | Identidad en el token | Qué hace |
|---|---|---|---|
| Proveedor | `SUPPLIER` | Id de usuario y id de proveedor (S-001 o S-002). Ambos salen del token, nunca del cuerpo. | Ve sus facturas, simula, confirma, consulta y cancela antes del desembolso. Consulta el cupo. |
| Operador del banco | `OPERATOR` | Id de usuario. Sin proveedor. | Ve todas las negociaciones. Reintenta o cierra las `DISBURSEMENT_FAILED`. Consulta el cupo. |
| Tesorería | Sistema externo simulado, sin rol JWT | Referencia de pago | Paga al proveedor. Se consulta por referencia. Modos `OK`, `TRANSIENT_ERROR`, `TIMEOUT_AFTER_SUCCESS`, `PERMANENT_REJECTION`. |
| Sistema (trabajador asíncrono) | Sin rol JWT; actor `SYSTEM` en la auditoría | n/a | Toma las `CONFIRMED`, ejecuta el desembolso, reintenta, resuelve lo ambiguo, expira cotizaciones. |
| Pagador P-001 | No es usuario | n/a | Dueño del cupo (límite 50.000,00). Solo aparece como dato. |

### 2.1 Matriz de permisos (RN-19, SUP-12)

`S` = permitido; `N` = denegado con "sin permiso"; `-` = no aplica. Todo recurso de otro proveedor responde igual que uno inexistente (ES-11).

| Acción | RF | SUPPLIER | OPERATOR | Sin token o token inválido |
|---|---|---|---|---|
| Consultar salud | n/a | S | S | S (única ruta pública, junto con las de SUP-11) |
| Ingresar (obtener token) | RF-F1 | S | S | S (ver SUP-11) |
| Listar facturas propias con elegibilidad | RF-01 | S (solo las suyas) | N | sin autenticar |
| Simular un lote | RF-02 | S | N | sin autenticar |
| Confirmar una cotización propia | RF-03 | S | N | sin autenticar |
| Consultar una negociación | RF-04 | S (solo las suyas) | S (todas) | sin autenticar |
| Listar negociaciones | RF-05 / RF-08 | S (solo las suyas) | S (todas, filtro por estado) | sin autenticar |
| Cancelar una `CONFIRMED` propia | RF-06 | S | N | sin autenticar |
| Consultar el cupo | RF-07 | S (vista propia, SUP-10) | S (vista completa) | sin autenticar |
| Asignar el límite de un proveedor (extensión) | RF-X1 | N | S | sin autenticar |
| Reintentar una `DISBURSEMENT_FAILED` | RF-09 | N | S | sin autenticar |
| Cerrar una `DISBURSEMENT_FAILED` | RF-09 | N | S | sin autenticar |
| Ver la documentación de la API | RF-11 | S | S | S (SUP-11) |

## 3. Flujo completo de punta a punta

### 3.1 Vista general

```mermaid
flowchart TD
    A["Proveedor ingresa"] --> B["Ve sus facturas y el cupo"]
    B --> C["Selecciona facturas elegibles"]
    C --> D["Simula el lote"]
    D -->|"Alguna factura no elegible"| D1["Rechazo total con motivo por factura. Nada se reserva"]
    D -->|"Todas elegibles"| E["Cotización QUOTED con vigencia de 15 min"]
    E -->|"Pasan 15 min o cambia el día hábil"| X["EXPIRED. No hay reserva que liberar"]
    E --> F["Confirma con Idempotency-Key"]
    F -->|"Revalidación falla o cupo insuficiente"| F1["Error. Rollback total. Sin efectos"]
    F -->|"Revalidación y reserva atómica OK"| G["CONFIRMED. Cupo y facturas reservados"]
    G -->|"Proveedor cancela antes del desembolso"| H["CANCELLED. Todo se libera"]
    G -->|"Sistema toma la negociación"| I["DISBURSING"]
    I -->|"Tesorería confirma"| J["DISBURSED. Cupo utilizado. Facturas NEGOTIATED"]
    I -->|"Reintentos agotados o rechazo definitivo"| K["DISBURSEMENT_FAILED. Cupo y facturas siguen reservados"]
    K -->|"Operador reintenta"| I
    K -->|"Operador cierra"| L["CLOSED. Todo se libera"]
```

### 3.2 Secuencia del proveedor: simular y confirmar

```mermaid
sequenceDiagram
    actor P as Proveedor SUPPLIER
    participant UI as Frontend
    participant API as API
    participant DB as Base de datos
    P->>UI: Ingresa con su usuario
    UI->>API: Login
    API-->>UI: JWT con rol y proveedor
    UI->>API: Listar facturas y consultar cupo (RF-01, RF-07)
    API-->>UI: Facturas con elegibilidad y motivo. Cupo disponible
    P->>UI: Selecciona facturas elegibles y pulsa Simular
    UI->>API: Simular, solo ids de facturas (RF-02)
    API->>DB: Guarda cotización QUOTED. No reserva nada
    API-->>UI: Detalle por factura, totales, fecha valor, plazo, tasa y vigencia
    P->>UI: Pulsa Confirmar
    UI->>API: Confirmar cotización con Idempotency-Key (RF-03)
    API->>DB: Una transacción: revalida, reserva cupo y facturas, pasa a CONFIRMED, audita
    API-->>UI: CONFIRMED. No espera el desembolso
    UI->>API: Consultar negociación periódicamente (RF-04)
    API-->>UI: Estado y línea de tiempo hasta un estado final
```

### 3.3 Secuencia del sistema: desembolso asíncrono, ambigüedad y fallas

```mermaid
sequenceDiagram
    participant W as Trabajador asíncrono
    participant DB as Base de datos
    participant T as Tesorería simulada
    W->>DB: Toma una CONFIRMED y la pasa a DISBURSING (condicional sobre el estado)
    loop Hasta 3 intentos por ciclo, con espera creciente
        W->>T: Pagar con referencia determinista de la negociación
        alt Tesorería responde OK
            T-->>W: Pagado
            W->>DB: DISBURSED. Cupo reservado pasa a utilizado
        else Error temporal
            T-->>W: Error temporal
            W->>DB: Registra el intento y espera
        else Sin respuesta (resultado desconocido)
            W->>DB: Registra la ambigüedad en la línea de tiempo
            W->>T: Consultar estado por referencia
            T-->>W: Pagado o no pagado
            W->>DB: Registra cómo se resolvió. Si pagado: DISBURSED. Si no: sigue el ciclo
        else Rechazo definitivo
            T-->>W: Rechazado
            W->>DB: DISBURSEMENT_FAILED. Sin más intentos
        end
    end
    Note over W,DB: Tres intentos sin éxito: DISBURSEMENT_FAILED con cupo y facturas reservados
    Note over W,DB: Mensaje repetido: se verifica estado y referencia. No hay segundo pago ni cambio de estado
```

### 3.4 Secuencia del operador: fallas

```mermaid
sequenceDiagram
    actor O as Operador OPERATOR
    participant API as API
    participant DB as Base de datos
    participant W as Trabajador asíncrono
    O->>API: Listar negociaciones filtradas por DISBURSEMENT_FAILED (RF-08)
    API-->>O: Lista paginada de todas las negociaciones con ese estado
    alt Reintentar
        O->>API: Reintentar con Idempotency-Key (RF-09)
        API->>DB: DISBURSEMENT_FAILED a DISBURSING, auditoría con el operador
        W->>W: Nuevo ciclo de hasta 3 intentos. Antes de pagar consulta la referencia
    else Cerrar
        O->>API: Cerrar con Idempotency-Key (RF-09)
        API->>DB: DISBURSEMENT_FAILED a CLOSED. Libera cupo y facturas
    end
    API-->>O: Negociación con su nueva línea de tiempo
```

### 3.5 Máquina de estados de la negociación (RN-13, RN-14)

```mermaid
stateDiagram-v2
    [*] --> QUOTED: Proveedor simula
    QUOTED --> CONFIRMED: Proveedor confirma
    QUOTED --> EXPIRED: Sistema
    CONFIRMED --> DISBURSING: Sistema
    CONFIRMED --> CANCELLED: Proveedor cancela
    DISBURSING --> DISBURSED: Sistema, tesorería confirma
    DISBURSING --> DISBURSEMENT_FAILED: Sistema, reintentos agotados o rechazo definitivo
    DISBURSEMENT_FAILED --> DISBURSING: Operador reintenta
    DISBURSEMENT_FAILED --> CLOSED: Operador cierra
    EXPIRED --> [*]
    CANCELLED --> [*]
    DISBURSED --> [*]
    CLOSED --> [*]
```

Efectos por estado (RN-14):

| Estado | Cupo | Facturas | Final |
|---|---|---|---|
| `QUOTED` | Sin efecto (RN-10) | Sin cambio | No |
| `CONFIRMED`, `DISBURSING`, `DISBURSEMENT_FAILED` | Reservado (suma del valor, RN-12) | Reservadas | No |
| `DISBURSED` | De reservado a utilizado | `NEGOTIATED` | Sí |
| `CANCELLED`, `CLOSED`, `EXPIRED` | Todo liberado | Vuelven a `AVAILABLE` | Sí |

Para `QUOTED`, `EXPIRED` y la creación de la negociación ver SUP-03, SUP-04 y SUP-05.

### 3.6 Casos del flujo

| Caso | Qué ocurre | Reglas |
|---|---|---|
| Vencimiento de cotización | A los 15 minutos o al cambiar de día (00:00 UTC-5) la cotización ya no se puede confirmar, lo que ocurra primero (SUP-03). Simular nunca reserva cupo. Confirmar devuelve error de vigencia y no cambia cupo ni facturas. La negociación queda `EXPIRED`. | RN-10, RN-13, ES-12, SUP-03, SUP-05 |
| Cancelación | Solo el proveedor dueño, solo desde `CONFIRMED`. Libera cupo y facturas. Si el trabajador ya la tomó (`DISBURSING`), la cancelación se rechaza sin cambios. | RN-13, RN-14, RF-06, SUP-07 |
| Desembolso con error temporal | Hasta 3 intentos con espera creciente. Si alguno paga, `DISBURSED`. | RN-16, ES-06 |
| Resultado desconocido | Se registra la ambigüedad, se consulta tesorería por referencia y se actúa según el estado real. Nunca se vuelve a pagar a ciegas. | RN-15, RN-17, ES-07 |
| Rechazo definitivo | Sin reintento. `DISBURSEMENT_FAILED` con cupo reservado. El operador decide reintentar o cerrar. | RN-16, ES-08 |
| Mensaje repetido | El consumidor verifica estado y referencia. No paga ni cambia estado. | RN-15, ES-09 |
| Reinicio a mitad de desembolso | Lo pendiente sigue en la base de datos. Al arrancar se retoma y primero se resuelve lo ambiguo. | RN-15, RN-17, RF-10 |
| Petición repetida | Misma clave y mismo contenido devuelve la misma respuesta sin efectos nuevos. | RN-18, ES-03, ES-04 |

## 4. Catálogo de reglas de negocio

El texto literal está en `.kiro/steering/business-rules.md`. Esta tabla solo da tema, actores, dependencias y prioridad (P1..P7 según sección 1). No sustituye a la regla.

| Id | Tema | Actores | Datos de entrada | Depende de | Prioridad |
|---|---|---|---|---|---|
| RN-01 | USD, 2 decimales, redondeo mitad hacia arriba una vez por factura | Sistema | Valores de factura | n/a | P1 |
| RN-02 | Fecha valor y día hábil | Sistema | Reloj, festivos | RN-01 (fechas) | P1 |
| RN-03 | Plazo en días calendario | Sistema | Fecha valor, vencimiento | RN-02 | P1 |
| RN-04 | Tasa anual por tramo | Sistema | Plazo, tabla Anexo A | RN-03 | P1 |
| RN-05 | Descuento | Sistema | Valor, tasa, plazo | RN-01, RN-03, RN-04 | P1 |
| RN-06 | Comisión | Sistema | Valor | RN-01 | P1 |
| RN-07 | Neto mayor que 0 | Sistema | Valor, descuento, comisión | RN-05, RN-06 | P1 |
| RN-08 | Elegibilidad de factura | Sistema | Estado, dueño, plazo, valor, negociación activa | RN-03 | P1 |
| RN-09 | Lote de 1 a 50, sin repetidas, un proveedor, todo o nada | Proveedor | Ids de facturas | RN-08 | P1 |
| RN-10 | Simular no reserva. Vigencia 15 min o cambio de día hábil | Proveedor, Sistema | Ids de facturas | RN-02, RN-09 | P1 |
| RN-11 | Confirmar revalida y reserva en una operación atómica con valores de la cotización | Proveedor | Id de cotización | RN-10, RN-12 | P2 |
| RN-12 | Cupo reservado = suma del valor. Disponible nunca negativo | Sistema | Límite, reservado, utilizado | RN-11 | P2 |
| RN-13 | Solo las transiciones de la tabla | Todos | Estado actual y acción | n/a | P3 |
| RN-14 | Efectos por estado | Sistema | Estado | RN-12, RN-13 | P3 |
| RN-15 | Pago como máximo una vez | Sistema, Tesorería | Referencia de pago | RN-13 | P3 |
| RN-16 | Hasta 3 intentos por ciclo con espera creciente. Rechazo definitivo no se reintenta | Sistema | Configuración de espera | RN-15 | P3 |
| RN-17 | Resultado desconocido: consultar antes de reintentar | Sistema, Tesorería | Referencia de pago | RN-15 | P3 |
| RN-18 | Idempotency-Key en toda escritura, 24 h como mínimo | Todos | Cabecera, contenido | n/a | P2 |
| RN-19 | JWT, roles, aislamiento por proveedor, el cliente envía solo ids | Todos | Token | n/a | P4 |
| RN-20 | Auditoría inmutable con correlación | Sistema | Cambios de estado y de cupo | RN-13 | P4 |

Dependencias entre grupos: cálculo (RN-01..07) alimenta elegibilidad y cotización (RN-08..10). La confirmación (RN-11, RN-12) alimenta los estados (RN-13, RN-14). Los estados alimentan el pago (RN-15..17). RN-18, RN-19 y RN-20 aplican a todo.

Datos derivados de las reglas (todos con fecha valor 2026-03-02; salvo la columna "Origen", son derivados, calculados aquí paso a paso):

| Factura | Origen | Valor | Plazo | Tasa | Descuento (cálculo) | Comisión (cálculo) | Neto |
|---|---|---:|---:|---:|---|---|---:|
| INV-001 | Anexo B | 10.000,00 | 45 | 10,50 % | 10.000 x 0,105 x 45 / 360 = 131,25 | max(2,00; 50,00) = 50,00 | 9.818,75 |
| INV-002 | Anexo B | 2.500,50 | 30 | 9,00 % | 2.500,50 x 0,09 x 30 / 360 = 18,75375, redondea a 18,75 | max(2,00; 12,5025) = 12,50 | 2.469,25 |
| INV-004 | Anexo B | 200,00 | 10 | 9,00 % | 200 x 0,09 x 10 / 360 = 0,50 | max(2,00; 1,00) = 2,00 | 197,50 |
| INV-003 | derivado | 1.006,00 | 30 | 9,00 % | 1.006 x 0,09 x 30 / 360 = 7,545, sube a 7,55 | max(2,00; 5,03) = 5,03 | 993,42 |
| INV-010 | derivado | 7.500,00 | 49 | 10,50 % | 7.500 x 0,105 x 49 / 360 = 107,1875, redondea a 107,19 | max(2,00; 37,50) = 37,50 | 7.355,31 |
| INV-008 | derivado | 4.200,00 | 88 | 12,00 % | 4.200 x 0,12 x 88 / 360 = 123,20 | max(2,00; 21,00) = 21,00 | 4.055,80 |
| INV-009 | derivado | 12.000,00 | 100 | 13,50 % | 12.000 x 0,135 x 100 / 360 = 450,00 | max(2,00; 60,00) = 60,00 | 11.490,00 |
| INV-011 e INV-012 | derivado | 30.000,00 | 44 | 10,50 % | 30.000 x 0,105 x 44 / 360 = 385,00 | max(2,00; 150,00) = 150,00 | 29.465,00 |

Lote de ES-01 (INV-001 + INV-002 + INV-004, derivado): valor 12.700,50; descuento 150,50; comisión 64,50; neto 12.485,50; cupo reservado 12.700,50 (suma del valor, no del neto). Disponible tras reservar: 50.000,00 - 12.700,50 = 37.299,50.

Nota de análisis: con las reglas de elegibilidad (valor mínimo 100,00 y plazo máximo 120) el neto más bajo posible es 93,50 (100 - 4,50 - 2,00), por lo que la condición "neto mayor que 0" de RN-07 no se activa con datos elegibles. Se conserva como protección.

## 5. Requisitos de backend (RF-01..RF-11)

| Id | Capacidad (enunciado 4.1) | Actor | Reglas | Entrada | Resultado observable |
|---|---|---|---|---|---|
| RF-01 | Listar facturas del proveedor con elegibilidad y motivo | SUPPLIER | RN-08, RN-02..04, RN-19 | Token | Solo las facturas del proveedor del token. Cada una con estado, valor, vencimiento, plazo calculado con la fecha valor vigente, elegible sí o no y un motivo por cada condición incumplida. |
| RF-02 | Cotizar un lote | SUPPLIER | RN-01..RN-10, RN-18, RN-19 | Solo ids de facturas (1 a 50) | Cotización guardada y no reservada, con detalle por factura (valor, plazo, tasa, descuento, comisión, neto), totales, fecha valor, vigencia (`expiresAt`) y estado `QUOTED`. Si alguna falla: rechazo total con motivo por factura. |
| RF-03 | Confirmar una cotización | SUPPLIER | RN-11, RN-12, RN-13, RN-18, RN-19 | Id de cotización, `Idempotency-Key` | Una transacción reserva cupo y facturas y deja `CONFIRMED`. Responde sin esperar el desembolso. Usa los valores de la cotización. |
| RF-04 | Consultar una negociación con su línea de tiempo | SUPPLIER (la suya), OPERATOR (cualquiera) | RN-20, RN-19 | Id | Estado actual, facturas, valores, totales y línea de tiempo cronológica (SUP-08). Ajena o inexistente: misma respuesta. |
| RF-05 | Listar negociaciones del proveedor, paginadas | SUPPLIER | RN-19 | Página, tamaño | Solo las del proveedor. Orden y tamaño por defecto según SUP-06. |
| RF-06 | Cancelar una negociación `CONFIRMED` | SUPPLIER | RN-13, RN-14, RN-18, RN-19 | Id, `Idempotency-Key` | `CANCELLED` y liberación de cupo y facturas. Otro estado: rechazo sin cambios. |
| RF-07 | Consultar el cupo | SUPPLIER, OPERATOR | RN-12, RN-14 | Token | `OPERATOR`: límite, reservado, utilizado y disponible del pagador P-001, y por proveedor su límite, reservado y utilizado. `SUPPLIER`: límite y disponible del pagador, y solo sus propios límite, reservado y utilizado (SUP-10, SUP-21). |
| RF-08 | Operador: listar y filtrar por estado | OPERATOR | RN-19 | Filtro de estado, página | Todas las negociaciones, paginadas, filtradas por estado. |
| RF-09 | Operador: reintentar o cerrar una `DISBURSEMENT_FAILED` | OPERATOR | RN-13, RN-14, RN-16, RN-17, RN-18, RN-19 | Id, acción, `Idempotency-Key` | Reintentar: `DISBURSING` y nuevo ciclo. Cerrar: `CLOSED` y liberación. Otro estado: rechazo sin cambios (SUP-13). |
| RF-10 | Desembolso asíncrono con reintentos y resultado ambiguo | Sistema, Tesorería | RN-14..RN-17, RN-20 | Negociaciones `CONFIRMED` o `DISBURSING` pendientes | Pago como máximo una vez. Hasta 3 intentos por ciclo. Resultado desconocido resuelto por consulta de referencia. Retoma tras reinicio. Tolera mensajes repetidos. |
| RF-11 | Documentación de la API | Todos | RN-19 | n/a | Documentación OpenAPI servida por la propia API, igual a `docs/api/` (SUP-11). |

Requisitos transversales de la API (enunciado 4.1, 4.4, RN-18..RN-20):

- **Formato de error estable**: código legible, mensaje, detalle por campo o por factura y `correlationId`. Debe distinguirse: datos inválidos, sin autenticar, sin permiso, no encontrado, factura no elegible, cupo insuficiente, cotización vencida, transición no permitida, falta de clave, clave reutilizada con otro contenido y solicitud idéntica aún en proceso.
- **Correlación**: todo response y todo log llevan `correlationId`.
- **Idempotencia**: toda escritura (simular, confirmar, cancelar, reintentar, cerrar) exige `Idempotency-Key` (SUP-09, SUP-11).
- **Reloj**: toda lectura de la hora pasa por un proveedor único, fijable por configuración. Referencia: lunes 2026-03-02 10:00 (UTC-5).
- **Semilla**: el Anexo A se carga con un comando.
- **Tesorería simulada** (enunciado 4.3): ejecuta un pago con referencia, consulta estado por referencia, cuatro modos por configuración y registro persistente de pagos realmente ejecutados para comprobar que no hubo pagos dobles.

### 5.1 Extensión aprobada: límite por proveedor (SUP-21)

| Id | Capacidad | Actor | Reglas | Resultado observable |
|---|---|---|---|---|
| RF-X1 | Asignar o cambiar el límite de cupo de un proveedor | OPERATOR | RN-12, RN-18, RN-19, RN-20 | El proveedor queda con un límite propio. Confirmar exige cumplir el disponible del proveedor y el del pagador. Sin límite asignado, solo cuenta el del pagador. Se audita. No es una capacidad del enunciado: aprobada por el usuario, con prioridad menor que lo obligatorio. |

## 6. Requisitos de frontend (RF-F1..RF-F6)

| Id | Capacidad (enunciado 4.2) | Reglas | Comportamiento esperado |
|---|---|---|---|
| RF-F1 | Ingreso con un usuario de cada rol | RN-19 | Ingreso con `proveedor1@demo.test`, `proveedor2@demo.test` u `operador@demo.test`. El rol llega del token. Cerrar sesión limpia el estado. La visibilidad por rol es comodidad; decide el backend. |
| RF-F2 | Lista de facturas con selección de las elegibles | RN-08, RF-01 | Las no elegibles se ven con su motivo y no se pueden seleccionar. Máximo 50 seleccionadas. |
| RF-F3 | Simulación con desglose del backend y vigencia restante | RN-01, RN-10, RF-02 | Muestra los valores tal como llegan. No suma, no redondea, no aplica tasas. Cuenta regresiva de la vigencia. Al vencer, deshabilita Confirmar y ofrece simular de nuevo. |
| RF-F4 | Confirmación que evita el doble envío | RN-18, RF-03 | Botón deshabilitado en curso. La misma `Idempotency-Key` en doble clic, recarga y reintento tras falla de red. Clave nueva solo en un intento lógico nuevo. |
| RF-F5 | Lista y detalle de negociaciones con línea de tiempo, con actualización sin recargar | RF-04, RF-05 | Se actualiza sin acción del usuario hasta un estado final (SUP-16). Cambios y errores anunciados en `aria-live="polite"`. |
| RF-F6 | Cupo disponible visible en el flujo | RF-07 | Visible en la lista de facturas, en la simulación y tras confirmar. Se refresca tras cada cambio. |

Requisitos transversales: estados de carga, error (mensaje del backend con `correlationId`) y vacío; validación junto al campo; formato de moneda USD; usable en 360 px y en escritorio; etiquetas, teclado, foco visible, contraste AA y `aria-live`. El cliente envía solo ids de facturas, nunca montos, tasas, estados ni rol.

Opcional (solo tras VAL-1): pantalla de operador para listar, reintentar y cerrar. Hasta entonces el operador usa la API.

## 7. Escenarios ES-01..ES-12

Todos con reloj lunes 2026-03-02 10:00 (UTC-5), fecha valor 2026-03-02 y cupo inicial 50.000,00 / 0,00 / 0,00, salvo que se indique otra cosa. "Pasos" asume usuario S-001 (`proveedor1@demo.test`) salvo que se indique.

| Id | Datos de entrada | Pasos | Resultado observable | Reglas |
|---|---|---|---|---|
| ES-01 | Lote INV-001, INV-002, INV-004. Tesorería `OK`. | 1. Simular. 2. Confirmar. 3. Esperar el desembolso. | Totales: valor 12.700,50, descuento 150,50, comisión 64,50, neto 12.485,50. Estado final `DISBURSED`. Cupo: reservado 0,00, utilizado 12.700,50, disponible 37.299,50. Facturas `NEGOTIATED`. Registro de tesorería con un pago por 12.485,50. | RN-01..07, 11, 12, 14, 15 |
| ES-02 | S-001 simula INV-005 (plazo 4), INV-010 (de S-002) e INV-013 (`BLOCKED`). | Simular el lote. | Rechazo total. Un motivo por factura: plazo fuera de rango, no encontrada (SUP-04) y no disponible. Ninguna cotización reservada, cupo igual. | RN-08, 09 |
| ES-03 | Una cotización de INV-001 confirmada con la misma clave: 2 veces en secuencia y 20 en paralelo. | Enviar las solicitudes. | Una sola negociación y una sola reserva (reservado 10.000,00). Todas las respuestas son la misma. Solo un pago. | RN-18, 11, 12 |
| ES-04 | Confirmación con clave K. Después, la misma K con otra cotización (contenido distinto). | Enviar ambas. | La segunda da el error de clave reutilizada con otro contenido. Sin efectos nuevos. | RN-18 |
| ES-05 | S-001 cotiza INV-012 y S-002 cotiza INV-011 (30.000,00 cada una; suman 60.000,00). Ambas cotizaciones vigentes. | Confirmar las dos a la vez, con claves distintas. | Solo una queda `CONFIRMED`. La otra recibe cupo insuficiente sin efectos. Reservado 30.000,00, disponible 20.000,00. Nunca negativo. Repetible en bucle. | RN-11, 12 |
| ES-06 | Lote válido. Tesorería `TRANSIENT_ERROR` con 2 fallas. | Confirmar y esperar. | Intentos 1 y 2 fallan, el 3 paga. `DISBURSED`. Un solo pago en el registro. La línea de tiempo muestra los intentos. | RN-15, 16 |
| ES-07 | Lote válido. Tesorería `TIMEOUT_AFTER_SUCCESS`. | Confirmar y esperar. | Tesorería paga pero la respuesta no llega. El sistema consulta por referencia, ve el pago y llega a `DISBURSED`. Un solo pago. La línea de tiempo muestra la ambigüedad y cómo se resolvió. | RN-15, 17 |
| ES-08 | Lote válido. Tesorería `PERMANENT_REJECTION`. | 1. Confirmar. 2. Esperar. 3. El operador cierra. | Sin reintentos. `DISBURSEMENT_FAILED` con cupo y facturas reservados. Tras cerrar: `CLOSED`, cupo liberado, facturas `AVAILABLE`. Cero pagos. | RN-14, 16, RF-09 |
| ES-09 | Negociación `CONFIRMED` y el mismo mensaje de desembolso entregado dos veces. | Entregar el mensaje duplicado. | Un solo pago. Sin cambio de estado por el duplicado. | RN-15, 4.4 |
| ES-10 | (a) Negociación `DISBURSED`. (b) Negociación que no está en `DISBURSEMENT_FAILED`. (c) Token `SUPPLIER`. | (a) El proveedor cancela. (b) El operador reintenta. (c) El proveedor llama una ruta de operador. | Tres rechazos distintos y sin cambios: (a) transición no permitida (acción cancelar), (b) transición no permitida (acción reintentar), (c) sin permiso (SUP-14). | RN-13, 19 |
| ES-11 | (a) S-001 pide una negociación de S-002. (b) Token vencido. (c) Token alterado. | Llamadas con cada caso. | (a) Misma respuesta que un recurso inexistente. (b) y (c) sin autenticar, sin dar pistas. Nunca se revela si el recurso existe. | RN-19 |
| ES-12 | Cotización creada y reloj más de 15 minutos después (o día hábil distinto). | Confirmar. | Error de vigencia. Sin efectos en cupo ni facturas. | RN-10, 11 |

## 8. Ambigüedades tratadas

Cada una tiene su supuesto, alternativa elegida y razón en `docs/assumptions.md`:
límites inclusivos de 10/120 días y 100,00 (SUP-01); negociación activa (SUP-02); cambio de día hábil y cotización de las 23:59 (SUP-03); factura ajena en un lote (SUP-04); expiración de `QUOTED` (SUP-05); paginación (SUP-06); cancelación frente al trabajador (SUP-07); línea de tiempo (SUP-08); más las decisiones técnicas de la sección 7 del enunciado, delegadas al ADR.
