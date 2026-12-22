---
name: quality-security
description: Estrategia de pruebas y revision de seguridad del pronto pago - trazabilidad RN/RF/ES a pruebas, pruebas unitarias, de integracion, de aceptacion y de concurrencia, JWT, autorizacion por roles SUPPLIER/OPERATOR, aislamiento de datos entre proveedores, auditoria inmutable, correlacion, revision de secretos y registro honesto de evidencias. Usar al planificar, escribir, ejecutar o reportar pruebas, y al revisar seguridad, auditoria o autorizacion.
---

# quality-security

## Cuándo usar esta skill

- Al escribir `docs/test-plan.md`, `docs/test-results.md` o `docs/security-review.md`.
- Al implementar pruebas de aceptación ES-01..ES-12 o la colección `docs/requests/`.
- Al revisar diseño, contratos o código en busca de defectos.

## 1. Estrategia (pirámide corta)

| Nivel | Qué cubre | Dónde |
|---|---|---|
| Unitarias | RN-01..RN-10, máquina de estados RN-13 | `backend/tests/ProntoPago.UnitTests` (backend) |
| Integración | Persistencia, transacciones, idempotencia, auth, worker | `backend/tests/ProntoPago.IntegrationTests` (backend) |
| Aceptación | ES-01..ES-12 de punta a punta sobre la API, con reloj fijo y modo de tesorería por prueba | `backend/tests/ProntoPago.AcceptanceTests` (QA) |
| Manual reproducible | ES-01..ES-12 con `.http` | `docs/requests/` (QA) |
| Frontend | Interceptor, anti doble envío, guardas, estados de carga/error/vacío | `frontend` (frontend) + verificación QA |

Matriz de trazabilidad obligatoria en `docs/test-plan.md`: cada RN, RF, RF-F y ES con
su(s) caso(s) de prueba, nivel, dueño y estado. Ninguna fila sin prueba o sin la razón
de por qué no se prueba.

## 2. Pruebas de concurrencia

- ES-03: 2 secuenciales + 20 paralelas con la misma clave y el mismo cuerpo
  (`Task.WhenAll`). Verificar **en base de datos**: 1 negociación, reservado = valor del
  lote, 1 movimiento de cupo, 1 mensaje de outbox.
- ES-05: S-001 confirma INV-012 (30000) y S-002 confirma INV-011 (30000) a la vez contra
  un límite de 50000. Exactamente uno `CONFIRMED`, el otro `INSUFFICIENT_CREDIT`;
  disponible ≥ 0 en todo momento. Repetir el par varias veces (p. ej. 20 rondas,
  reiniciando datos) para no aprobar por suerte.
- ES-09: entregar dos veces el mismo mensaje al consumidor (o reencolarlo) y verificar
  1 fila en `treasury_payments` y ningún cambio de estado extra.

## 3. Fallas de tesorería y reinicio

- ES-06 `TRANSIENT_ERROR` N=2 → `DISBURSED` al 3.er intento, 1 pago.
- ES-07 `TIMEOUT_AFTER_SUCCESS` → `DISBURSED`, 1 pago, la línea de tiempo muestra
  "resultado desconocido" y "resuelto por consulta".
- ES-08 `PERMANENT_REJECTION` → `DISBURSEMENT_FAILED`, cupo sigue reservado; el operador
  cierra → `CLOSED`, cupo y facturas liberados.
- Reinicio: detener el host con una negociación en `DISBURSING` tras un pago con timeout,
  arrancar de nuevo y verificar que termina `DISBURSED` con 1 pago.

## 4. Seguridad: lista de verificación

**JWT (RN-19, ES-11)**
- Toda ruta salvo salud responde 401 sin token, con token vencido, con firma alterada,
  con `alg: none`, con emisor o audiencia incorrectos.
- La clave de firma viene de configuración/entorno, tiene al menos 256 bits y no está en
  el repositorio ni en el historial (`git log -p` y búsqueda de patrones).
- Validación de `exp` con desfase de reloj acotado.

**Autorización y aislamiento**
- `SUPPLIER` en ruta de operador → 403 con código distinto (ES-10).
- Proveedor A pidiendo factura, cotización o negociación de B → misma respuesta que un id
  inexistente (ES-11). Probar por id directo, en listados y en confirmaciones con ids ajenos.
- El cuerpo no puede cambiar proveedor, montos, tasas ni estados: enviar campos extra
  (`amount`, `rate`, `status`, `supplierId`) y verificar que se ignoran o se rechazan.

**Auditoría y correlación (RN-20)**
- Cada transición y movimiento de cupo tiene fila: actor, instante, de/a, monto,
  `correlationId`.
- El mismo `correlationId` aparece en la respuesta, en la fila de auditoría y en el log.
- No existe ruta ni método de repositorio que actualice o borre auditoría.

**Entrada y errores**
- Lote vacío, >50, ids repetidos, ids con formato inválido → errores de validación con
  detalle por campo.
- Ninguna respuesta expone trazas, SQL ni rutas internas.

**Frontend**
- Sin cálculos de dinero en el código del navegador (buscar operaciones aritméticas sobre
  montos en `frontend/src`).
- Token no persistido en `localStorage`; sin secretos en `environment*.ts`.

## 5. Reporte honesto de resultados

`docs/test-results.md` registra por ejecución: fecha, commit (`git rev-parse --short HEAD`),
comando exacto, totales (pasadas/fallidas/omitidas), y por escenario: resultado, evidencia
(extracto de salida, ids, conteo de pagos) y defectos abiertos. Un escenario no ejecutado
se marca **NO EJECUTADO** con la razón. Nunca se copia un resultado esperado como
obtenido.

Formato de defecto: `DEF-nn | severidad | regla/escenario | pasos | esperado | obtenido | dueño`.

## 6. Alcance de pruebas: solo lo nuevo (obligatorio)

1. **Alcance = el diff.** `git diff --name-only <base>..<head>` de la rama revisada. La revisión estática se limita a esos archivos y a lo que los llama directamente.
2. **Backend:** corre solo las pruebas de las áreas tocadas y las pruebas nuevas, con `dotnet test <proyecto> --filter` (por clase o namespace). Aceptación: solo los ES/AC de las rutas tocadas.
3. **Frontend:** `ng build` y `ng test --watch=false --include <spec>` con los `.spec.ts` cambiados y los de los componentes, servicios o pipes cambiados.
4. **Capturas y Docker:** solo si el diff cambia pantallas (solo esas pantallas, a 1280 y 360 px) o cambia Dockerfile, compose o nginx.
5. **Suite completa** (todas las unitarias, integración, aceptación, `ng test` entero, `run-es.ps1`) solo en: la validación antes de promover a `main`; cuando el diff toca infraestructura compartida (`Program.cs`, middleware, `DbContext`, migraciones, `ApiJson`, interceptores, `app.config.ts`, `angular.json`, `package.json`); o cuando el Conductor lo pide en el seed.
6. **El informe** lista lo que corrió (comando exacto y totales) y lo que no corrió y por qué ("fuera del diff"). Sin evidencia no cuenta (regla 6 de orquestación).

Esta regla no debilita nada más: la revisión de seguridad, el barrido de secretos, la independencia del autor y la conversión de cada defecto en un ítem `FIX-*` siguen igual.
## Errores que debe evitar

- Declarar una prueba en verde sin haberla ejecutado en el commit actual.
- Probar concurrencia con solicitudes secuenciales o una sola ronda.
- Verificar solo el código HTTP y no el estado en base de datos o el registro de pagos.
- Aceptar un 403 donde debía haber "no encontrado" para recursos ajenos.
- Arreglar el código de producción uno mismo: QA reporta el defecto al dueño vía Conductor.
- Usar datos reales o pegar secretos en prompts, logs o reportes.
