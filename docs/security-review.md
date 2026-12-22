# Revisión de seguridad (VAL-1)

Alcance: `release` @e6b4477 + `feature/frontend-fix-fe-2` @7bf410b (fusión local de prueba). Código evaluado `f7c1d06`. API en Docker (PostgreSQL 16). Reglas: RN-19, RN-20, RN-18, ES-11.

## Resultado

**Sin hallazgos críticos, altos ni medios.** Dos bajos y dos informativos.

## Pruebas ejecutadas (todas con `docs/requests/run-es.ps1`)

| Control | Prueba | Resultado |
|---|---|---|
| Autenticación | Sin token; token basura | 401 |
| JWT vencido | Reloj a 22:00, token emitido a 10:00 | 401 `UNAUTHENTICATED` |
| JWT alterado | Últimos caracteres de la firma cambiados | 401 |
| Rol falsificado | Payload con `SUPPLIER`→`OPERATOR`, firma original | 401 |
| `alg:none` | Sin firma; y con rol OPERATOR | 401 los dos |
| Firma de otra clave | HS256 con firma inventada | 401 |
| Rutas públicas | Solo `/health` responde sin token | 200 |
| Roles | OPERATOR simula: 403. SUPPLIER cierra: 403. SUPPLIER en `/dev/*`: 403/404 | Correcto |
| Aislamiento (ES-11) | Negociación ajena vs. inexistente: ambas 404 `NOT_FOUND`, mismo mensaje. Cancel/confirm ajenos 404. Listas e inventario de S-002 sin datos de S-001 | Correcto |
| Existencia de facturas | Factura ajena vs. inexistente al simular: misma respuesta (sin `correlationId`) | Correcto |
| Cuerpo con campos extra | `amount`, `rate`, `status`, `role`, `supplierId` | 400 `VALIDATION_ERROR` |
| Lista vacía / repetidas | `[]`; `["INV-003","INV-003"]` | 400; 422 |
| Idempotencia | Clave ausente; clave reutilizada con otro contenido; 20 paralelas | 400; 422; 20x200 con una sola negociación |
| Dinero cliente | El cliente envía solo ids; montos vienen del servidor | Correcto |
| Auditoría (RN-20) | Línea de tiempo con actor, estados, `correlationId`, movimientos de cupo | Presente |
| Dependencias | `npm audit --omit=dev`: 0. `dotnet list package --vulnerable`: ninguna | Correcto |
| Cabeceras web | CSP `script-src 'self'`; `X-Content-Type-Options: nosniff`; `X-Frame-Options: DENY`; `Referrer-Policy: no-referrer` | Presentes |

## Secretos en el historial

- Comando: `git log --all -p` filtrado con patrones de `password|secret|signing_key|api_key|token = valor`, `AKIA...`, `BEGIN PRIVATE KEY`, JWT `eyJ...eyJ...` sobre 108 commits.
- Resultado: solo constantes de pruebas (`Acceptance-Pass-1`, `Test-Password-1`, claves de firma `test-...`/`acceptance-...` en proyectos de prueba), contraseñas falsas de login negativo y los marcadores `CHANGE_ME_*` de `.env.example`.
- Los tres valores reales del `.env` local (contraseña de BD, clave JWT, contraseña semilla): `git log --all -S<valor>` devuelve 0 commits.
- `.env` está ignorado por git (`git check-ignore`) y no hay `.env`, `.pem`, `.key` ni `.pfx` versionados.

## Hallazgos

| Id | Sev. | Dónde | Descripción | Dueño |
|---|---|---|---|---|
| S-01 | Baja | API, `POST /api/v1/negotiations/simulate` sin `Content-Type` ni cuerpo | Responde 415 con el formato por defecto de ASP.NET (`type`, `title`, `traceId`), sin `code` ni `correlationId`. El formato estable de error no se cumple en ese borde. No filtra datos. | `pp-backend-engineer` |
| S-02 | Baja | `frontend/nginx-security-headers.conf:7` | `style-src` conserva `'unsafe-inline'`. Los scripts no. Quitarlo exige `ngCspNonce`. | `pp-frontend-engineer` |
| I-01 | Info | `docker-compose.yml` / README (DOC-1) | Si el volumen `pgdata` ya existe con otra contraseña, `seed` falla con `28P01`. README debe decir que se use `docker compose down -v` solo en un entorno nuevo o se sincronice la contraseña. | `pp-solution-architect` (DOC-1) |
| I-02 | Info | `backend/tests/ProntoPago.AcceptanceTests/Be4ScenarioTests.cs:259` y `:266` | 2 pruebas `Skip` con cobertura en integración. No hay pérdida de cobertura. | `pp-qa-security` |

## No verificado

- Navegador real (render visual): se comprobó la hoja de estilos servida y el HTML, no una captura.
- Corte de proceso en el instante exacto entre pago y registro: lo cubre la prueba de integración; el corte con `docker kill` es una carrera de tiempos.
- Carga sostenida o varias instancias de API.
- Detalle de hallazgos de REV-BE-4 no relacionados con esta validación.
