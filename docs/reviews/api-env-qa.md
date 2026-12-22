# Revisión API-ENV-QA

Rama `test/api-env-qa` @(ver `git log`), sobre `release` @64e86b5 con cuatro fusiones locales sin conflictos: `docs/api-env-arch` @07308cf, `feature/backend-api-env` @198d140, `feature/frontend-api-env` @b0b93f3, `docs/ops-up` @278a331. Revisor: `pp-qa-security` (distinto de los autores).

## Veredicto

**Fusionar las cuatro ramas en `release`: sí.** Sin hallazgos altos. Un hallazgo medio (M-01) y tres bajos, ninguno bloquea. Las pruebas de aceptación y los requests ya están ajustados en `test/api-env-qa`; esa rama debe fusionarse junto con las otras cuatro, porque sin ella 55 de 65 pruebas de aceptación fallan.

## Pruebas

| Suite | Resultado |
|---|---|
| Unitarias | 79/79 |
| Integración (incluye la comparación contrato/API de `OpenApiSpec`) | 117/117 |
| Aceptación | 63 superadas, 2 omitidas (cubiertas en integración), 0 fallidas |
| Frontend `ng test --watch=false` | 88/88 |
| Docker: `scripts/up.ps1 -Seed`, login de 3 usuarios, `run-es.ps1`, `scripts/up.ps1 -Down` | login OK (`data.accessToken` y `meta.correlationId`); 67/67; `-Down` sin `-v`, exit 0 |

## Hallazgos

| Id | Sev. | Dónde | Hallazgo |
|---|---|---|---|
| M-01 | Media | `backend/tests/ProntoPago.AcceptanceTests/PostgresServer.cs:12-17`; equivalente en `ProntoPago.IntegrationTests/PostgresServer.cs` | Las pruebas no liberan su contenedor. `Lazy<PostgreSqlContainer>` nunca se dispone; solo cuenta con el reaper (Ryuk). Tras tres ejecuciones (integración, aceptación x2) quedaron 6 contenedores `postgres:16-alpine` y 1 Ryuk vivos varios minutos después de terminar, con `docker ps -a --filter label=org.testcontainers=true`. Consumen memoria en un equipo justo. Los retiré con `docker rm -f` (solo los de esta sesión). Arreglo (dueño backend): disponer el contenedor al final de la corrida (fixture de colección con `IAsyncLifetime` o `AppDomain.ProcessExit`). |
| L-01 | Baja | `docs/requests/run-es.ps1` (corregido aquí) | Las pruebas ES-01..ES-12 y los `.http` leían el éxito en la raíz. Ajustados a `data`/`meta`. En PowerShell 7 `ConvertFrom-Json` convierte `meta.valueDate` en fecha; el script compara con `([datetime]...).ToString('yyyy-MM-dd')`. Un error de mi primera versión (la variable `$m` pisaba el parámetro `[string]$M`) lo detectó la corrida real. |
| L-02 | Baja | `docs/requests/parallel.ps1` | Ajustado a `data`/`meta` pero **no ejecutado**: pide PowerShell 7 y el equipo tiene 5.1. `run-es.ps1` cubre ES-03 y ES-05 en paralelo. |
| L-03 | Baja | `backend/tests/ProntoPago.AcceptanceTests` (registro de la corrida) | Durante el cierre de cada `AcceptanceApp` el worker sigue consultando la base ya borrada y registra `42P01 relation "outbox" does not exist`. No hace fallar pruebas; ensucia el registro. |
| I-01 | Info | `backend/src/ProntoPago.Api/Controllers/DevController.cs:4` | El controlador de desarrollo usa `ProntoPago.Infrastructure.Dev.DevHooksService` directamente (el resto usa servicios de `Application`). Aceptable: es un gancho solo de Development. |
| I-02 | Info | `backend/src/ProntoPago.Api/Controllers/NegotiationsController.cs:46-47` | Falta una línea en blanco entre `Close` y el comentario de `Get`. Estilo. |
| I-03 | Info | `backend/tests/ProntoPago.IntegrationTests/ProntoPago.IntegrationTests.csproj:10` | `YamlDotNet` 18.1.2 existe en nuget.org (comprobado). Solo está en el proyecto de pruebas de integración; ningún proyecto de producción lo referencia. Licencia MIT según el conocimiento del autor; no la verifiqué en el paquete. |

## Comprobaciones pedidas

1. **Controladores.** Los seis (`Auth`, `Credit`, `Dev`, `Invoices`, `Negotiations`, `Suppliers`) solo reciben la solicitud, llaman a un servicio, pasan por un mapper y devuelven `ApiResult`. Sin lambdas de dominio, sin clases ni métodos privados, sin clases abstractas, sin acceso a datos. Único cuerpo con instrucciones: `DevController.Reset` (`await hooks.ResetAsync(ct); return ApiResult.NoContent();`), que no contiene lógica.
2. **Paginación.** `GET /negotiations` devuelve `data` (lista) y `meta` con `page`, `pageSize`, `totalItems`, `totalPages`, `correlationId` (verificado en Docker: `{"data":[],"meta":{"page":1,"pageSize":50,"totalItems":0,"totalPages":0,...}}`). Los límites los valida `NegotiationService.cs:56-61` con `OUT_OF_RANGE`. La lista de facturas no se pagina y lleva `meta.valueDate` (decisión del ADR).
3. **Frontend.** Ningún `template:` ni `styles:` en línea en `frontend/src` (búsqueda con `git grep`). `HttpClient` solo aparece en archivos `.spec.ts`, no en componentes ni páginas. Servicios leen `data`/`meta` mediante `core/api/api-envelope.ts`.
4. **Scripts.** `scripts/up.ps1` y `up.sh` usan `docker compose down` sin `-v` (líneas 31 y 28). No imprimen secretos: solo avisan de los `CHANGE_ME_*` y las URLs. La semilla usa el servicio `seed` del compose.
5. **Contrato y API.** `OpenApiSpec` (integración) compara `/openapi/v1.json` con `docs/api/openapi.yaml` y pasa. En ejecución real: login, facturas, lista paginada y pagos de tesorería devuelven el sobre `{ data, meta }`; los errores no se envuelven.
6. **RN-18.** La repetición con la misma clave devuelve el sobre idéntico byte a byte (aserciones `Assert.Equal(first.Raw, second.Raw)` intactas, incluidas las 20 solicitudes paralelas de `run-es.ps1`). Dos GET distintos solo difieren en `meta.correlationId`, por eso 2 pruebas comparan `data`.

## Cambios de QA en esta rama

- `backend/tests/ProntoPago.AcceptanceTests/Support.cs`: `Resp.Json` devuelve `data` (o la raíz si es un error); `Resp.Meta` devuelve `meta`; `LoginAsync` lee `data.accessToken`.
- `Be2ScenarioTests.cs`, `Be3ScenarioTests.cs`, `Be4ScenarioTests.cs`: lista de facturas y pagos como arreglo, `totalItems` y `valueDate` de la lista desde `Meta`, y dos comparaciones de dos GET distintos sobre `data`.
- `docs/requests/*.http`, `run-es.ps1`, `parallel.ps1`: lectura de `data`/`meta`; `run-es.ps1` añade dos comprobaciones de `meta`.

No ejecutado: `parallel.ps1`, los `.http`, `ng build`, `dotnet build` de la solución completa (falla por el proyecto de aceptación desde antes, según el registro del proyecto, aunque aquí cada proyecto compiló al probarse).