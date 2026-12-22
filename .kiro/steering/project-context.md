---
inclusion: always
---

# Contexto del proyecto: Pronto pago de facturas con cupo del pagador

## Qué es

Prueba técnica Full Stack Senior. Una plataforma B2B donde un proveedor cobra sus
facturas aprobadas antes del vencimiento; el banco adelanta el dinero con descuento y
el cupo del pagador limita cuánto se puede adelantar. Se construye desde que el
proveedor ve sus facturas hasta que el desembolso queda registrado, incluidas las
fallas.

**Fuente de verdad de los requisitos:** `docs/source/prueba-tecnica.md` (transcripción
literal del PDF). Las reglas RN-01 a RN-20 están copiadas sin cambios en
`.kiro/steering/business-rules.md`.

## Actores

| Actor | Rol JWT | Qué hace |
|---|---|---|
| Proveedor | `SUPPLIER` | Ve sus facturas, simula, confirma, consulta y cancela antes del desembolso. |
| Operador del banco | `OPERATOR` | Ve todas las negociaciones; reintenta o cierra las `DISBURSEMENT_FAILED`. |
| Tesorería | (sistema externo simulado) | Paga al proveedor; modos `OK`, `TRANSIENT_ERROR`, `TIMEOUT_AFTER_SUCCESS`, `PERMANENT_REJECTION`. |

## Stack obligatorio

- Backend: **.NET 8 / C# / ASP.NET Core Web API**. Un solo lenguaje de backend.
- Frontend: **Angular 17 o superior**.
- Base de datos relacional **local y sin costo** (la elige Solution Architect en un ADR).
- Procesamiento asíncrono **local** con entrega **al menos una vez**.
- AWS: **solo diseño y documentación** en `ARCHITECTURE.md`. Ningún SDK, cuenta,
  credencial ni despliegue de AWS. La aplicación corre sin credenciales de AWS.
- Docker es opcional. Si se usa, la solución debe poder ejecutarse igual siguiendo el README.

## Alcance

Obligatorio: RN-01..RN-20, RF-01..RF-11, RF-F1..RF-F6, escenarios ES-01..ES-12,
tesorería simulada con registro de pagos reales, reloj fijable por configuración,
datos semilla del Anexo A cargables con un comando, vectores del Anexo B exactos.

Opcional (solo cuando lo obligatorio esté aceptado): pantalla de operador, detector
de negociaciones atascadas en `DISBURSING`, notificación simulada por correo, CI.

Fuera de alcance: proveedores de identidad reales, firma electrónica, contabilidad,
recaudo al vencimiento, reportes, multimoneda, despliegues reales en la nube.

## Restricciones

- Plazo: **48 horas calendario**; esfuerzo esperado **8 a 12 horas efectivas**.
- Sin secretos ni datos reales en el código, en los prompts ni en el historial de git.
  Un secreto que llegue al historial se considera expuesto.
- Invalidan la entrega: secretos expuestos, pagos duplicados reproducibles, acceso a
  datos de otro proveedor, reglas críticas solo en el frontend, registro de IA falso,
  no poder explicar el código.
- Se valora la simplicidad. Más componentes o servicios no suman puntos.

## Prioridades (en este orden)

1. Reglas financieras (RN-01..RN-07, vectores del Anexo B).
2. Reserva atómica del cupo e idempotencia (RN-11, RN-12, RN-18).
3. Procesamiento de pagos y fallas (RN-15..RN-17, RF-10).
4. Seguridad (RN-19, RN-20).
5. API (RF-01..RF-11).
6. Frontend (RF-F1..RF-F6).
7. Pruebas y documentación.

## Entregables y dueño de cada uno

| Entregable | Dueño (agente) |
|---|---|
| `docs/requirements.md`, `docs/acceptance-criteria.md`, `docs/assumptions.md` | `pp-business-analyst` |
| `ARCHITECTURE.md`, `docs/architecture-decisions.md`, `docs/api/` (contratos) | `pp-solution-architect` |
| `/backend` (código, migraciones, semilla, pruebas unitarias e integración) | `pp-backend-engineer` |
| `/frontend` | `pp-frontend-engineer` |
| `docs/test-plan.md`, `docs/test-results.md`, `docs/security-review.md`, `docs/requests/`, `backend/tests/ProntoPago.AcceptanceTests/` | `pp-qa-security` |
| `README.md`, `BUSINESS_SUMMARY.md`, `.env.example` | Ítem de documentación de la Fase 7 (ver plan) |
| `AI_USAGE.md` | El candidato (humano); los agentes solo proponen entradas (ver `orchestration.md`) |

## Mapa del repositorio

```
/backend                 API .NET 8 (dueño: backend)
/frontend                Angular 17+ (dueño: frontend)
/docs/source             Enunciado original (solo lectura)
/docs/api                Contratos API aprobados (dueño: arquitecto)
/docs/requests           Colección .http ES-01..ES-12 (dueño: QA)
/docs/ai-usage           Borradores de entradas para AI_USAGE.md (uno por ítem)
/.kiro/steering          Este contexto, arquitectura, estándares, reglas, orquestación
/.kiro/skills            Skills: financial-domain, dotnet-backend, distributed-systems, quality-security
/.kiro/agents            Los cinco agentes especialistas
/.kiro/orchestration     Plan de Conductor, meta, guía de activación y validación
```

## Usuarios y datos de prueba

Solo los ficticios del Anexo A (`proveedor1@demo.test`, `proveedor2@demo.test`,
`operador@demo.test`). Nunca usar datos reales. Las contraseñas o claves de firma de
desarrollo se leen de variables de entorno; `.env.example` solo lleva nombres y
valores ficticios evidentes.
