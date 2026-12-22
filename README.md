# Pronto pago de facturas con cupo del pagador

Plataforma B2B de prueba técnica. Un proveedor cobra antes del vencimiento facturas ya aprobadas por su pagador. El banco adelanta el dinero con un descuento y una comisión. El cupo del pagador limita cuánto se puede adelantar.

La solución cubre el camino completo: el proveedor ve sus facturas, simula, confirma, el sistema desembolsa por una tesorería simulada, y el operador del banco atiende las fallas. Solo hay datos ficticios.

- **Backend**: .NET 8, ASP.NET Core, EF Core, PostgreSQL 16. Un solo proceso: API y trabajador de desembolso (`BackgroundService`).
- **Frontend**: Angular 21 (en `frontend/`), solo habla con la API.
- **AWS**: solo diseño, en [ARCHITECTURE.md](ARCHITECTURE.md) (vista 2). El código no usa AWS ni pide credenciales.

Documentos: [ARCHITECTURE.md](ARCHITECTURE.md) · [BUSINESS_SUMMARY.md](BUSINESS_SUMMARY.md) · [decisiones (ADR)](docs/architecture-decisions.md) · [contrato API](docs/api/README.md) · [supuestos](docs/assumptions.md) · [requisitos](docs/requirements.md) · [criterios de aceptación](docs/acceptance-criteria.md) · [plan de pruebas](docs/test-plan.md) · [resultados](docs/test-results.md) · [revisión de seguridad](docs/security-review.md).

## 1. Requisitos

| Herramienta | Versión | Para qué |
|---|---|---|
| .NET SDK | 8.0.x (`backend/global.json` fija 8.0.100 con avance a la última 8.0.x) | Compilar y probar el backend |
| Node.js y npm | Node 22 (la imagen del frontend usa `node:22-alpine`) | Compilar y probar Angular |
| Angular CLI | 21, viene en `devDependencies` (se usa con `npx ng`) | Frontend |
| Docker con Compose v2 | Reciente | Camino A. También lo usan las pruebas de integración y de aceptación (Testcontainers) |
| PostgreSQL | 16 | Base de datos. En el camino A va en contenedor (`postgres:16-alpine`) |
| PowerShell | 5.1 o 7 | Scripts de `docs/requests/` |

## 2. Configuración (`.env`)

La configuración sale de variables de entorno. La plantilla es `.env.example`: solo trae marcadores `CHANGE_ME_*`. El archivo `.env` real no se versiona (está en `.gitignore`).

```powershell
Copy-Item .env.example .env
```

Edite `.env` y cambie cada `CHANGE_ME_*`:

| Variable | Qué es |
|---|---|
| `POSTGRES_PASSWORD` | Contraseña de la base. Use solo letras y números: va dentro de la cadena de conexión. |
| `PRONTOPAGO_JWT_SIGNING_KEY` | Clave de firma del JWT, mínimo 32 caracteres. Sin ella la API no arranca. |
| `PRONTOPAGO_SEED_PASSWORD` | Contraseña de los tres usuarios de prueba (mínimo 8 caracteres). |

Para generar un secreto:

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); ($b | ForEach-Object { $_.ToString('x2') }) -join ''
```

Sirve en Windows PowerShell 5.1 y en PowerShell 7. Da 64 caracteres hexadecimales.

Las demás variables (`CLOCK_MODE`, `CLOCK_INSTANT`, `ASPNETCORE_ENVIRONMENT`, `DEV_ENABLE_HOOKS`, `WORKER_ENABLED`, puertos, CORS) traen un valor por defecto razonable y están explicadas en `.env.example`.

## 3. Camino A: todo con Docker Compose

`docker-compose.yml` define `db` (PostgreSQL 16), `api`, `web` (nginx con el Angular compilado) y `seed` (bajo demanda).

```powershell
docker compose up -d --build db api web
docker compose run --rm seed      # aplica migraciones y carga el Anexo A
```

Para ver facturas elegibles con los datos del Anexo A, ponga en `.env` `ASPNETCORE_ENVIRONMENT=Development`, `CLOCK_MODE=Frozen` y `CLOCK_INSTANT=2026-03-02T10:00:00-05:00`, y reinicie la API con `docker compose up -d api`. Con los valores por defecto (`Production`, reloj del sistema) todas las facturas salen no elegibles por plazo (`TERM_TOO_SHORT`). Ver la sección 6 (Reloj fijo).

| Servicio | Dirección |
|---|---|
| Frontend | http://localhost:4200 |
| API | http://localhost:5080 (salud: `/health`, Swagger: `/docs`) |
| PostgreSQL | `127.0.0.1:5432` (solo desde su equipo) |

### Script de arranque

`scripts/up.ps1` (PowerShell 5.1 o 7) y `scripts/up.sh` (bash) hacen el camino A en un paso: comprueban Docker, crean `.env` desde `.env.example` si falta (y paran para que usted cambie los `CHANGE_ME_*`), ejecutan `docker compose up -d --build db api web`, esperan a `/health` e imprimen las URLs.

```powershell
.\scripts\up.ps1            # levanta db, api y web
.\scripts\up.ps1 -Seed      # ademas carga el Anexo A
.\scripts\up.ps1 -Down      # docker compose down (sin -v, conserva los datos)
```

```bash
scripts/up.sh [--seed] [--down] [--timeout SEGUNDOS]
```

Para parar: `docker compose down`. Para parar y borrar los datos: `docker compose down -v`.

> **Aviso:** `down -v` borra el volumen de la base de datos del proyecto `prontopago` (`prontopago_prontopago-pgdata`) y todos sus datos, también los de otra corrida anterior en este equipo. No se puede deshacer. Para correr una copia aparte sin tocar ese volumen, use otro nombre de proyecto en todos los comandos: `docker compose -p <otro-nombre> up -d --build db api web`, `docker compose -p <otro-nombre> run --rm seed` y `docker compose -p <otro-nombre> down -v`. Los puertos del `.env` no cambian, así que pare la otra copia antes o cámbielos.

### Volumen de PostgreSQL con otra contraseña (H-02)

PostgreSQL guarda la contraseña en el volumen `prontopago-pgdata` la primera vez que arranca. Si el volumen ya existe y usted cambió `POSTGRES_PASSWORD`, la semilla falla con el error `28P01` (autenticación). El volumen conserva la contraseña vieja. Dos salidas:

1. Borrar el volumen y empezar de cero (se pierden los datos de prueba): `docker compose down -v`, y luego `docker compose up -d --build db api web` y la semilla.
2. Usar otro nombre de proyecto, que crea otro volumen: `docker compose -p prontopago-otro up -d --build db api web`. Use el mismo `-p` en los demás comandos.

## 4. Camino B: local, sin Docker para la aplicación

Necesita un PostgreSQL 16 que usted ya tenga instalado (la aplicación no usa SQLite). Cree la base y el usuario, y luego fije las variables en la terminal (ejemplo en PowerShell, con valores suyos):

```powershell
$env:ConnectionStrings__Default      = "Host=localhost;Port=5432;Database=prontopago;Username=prontopago;Password=<su contraseña>"
$env:PRONTOPAGO_JWT_SIGNING_KEY      = "<al menos 32 caracteres>"
$env:PRONTOPAGO_SEED_PASSWORD        = "<al menos 8 caracteres>"
$env:ASPNETCORE_ENVIRONMENT          = "Development"     # opcional: reloj fijo y rutas /dev

dotnet run --project backend/src/ProntoPago.Api -- seed   # migra y carga el Anexo A
dotnet run --project backend/src/ProntoPago.Api           # API en http://localhost:5080

cd frontend
npm ci
npx ng serve                                              # http://localhost:4200
```

Si solo quiere la base en Docker y el resto local, `docker compose up -d db` la levanta y la cadena de conexión usa `Host=localhost`.

## 5. Semilla (Anexo A)

Un solo comando, repetible (no duplica datos). Carga el pagador P-001 con cupo 50.000,00, las facturas INV-001 a INV-013, los dos proveedores y el operador.

| Camino | Comando |
|---|---|
| Docker | `docker compose run --rm seed` |
| Local | `dotnet run --project backend/src/ProntoPago.Api -- seed` |

### Usuarios de prueba

Todos usan la contraseña que usted puso en `PRONTOPAGO_SEED_PASSWORD`. El ingreso es `POST /api/v1/auth/login` o la pantalla de ingreso del frontend.

| Correo | Rol | Proveedor |
|---|---|---|
| `proveedor1@demo.test` | `SUPPLIER` | S-001 Proveedor Andino Demo S.A. |
| `proveedor2@demo.test` | `SUPPLIER` | S-002 Distribuciones Litoral Demo Cía. Ltda. |
| `operador@demo.test` | `OPERATOR` | Ninguno (ve todo) |

## 6. Reloj fijo

El enunciado fija el reloj de referencia en **lunes 2026-03-02 10:00 (UTC-5)**. El reloj de negocio tiene tres modos (`Clock:Mode`, ADR-004):

| Modo | Efecto |
|---|---|
| `System` | Hora real. Es el valor por defecto fuera de Development. |
| `Frozen` | Siempre `Clock:Instant`. Es el valor por defecto en Development. |
| `Running` | Parte de `Clock:Instant` y avanza con el tiempo real. |

Cómo cambiarlo:

- Con Docker, en `.env`: `CLOCK_MODE=Frozen` y `CLOCK_INSTANT=2026-03-02T10:00:00-05:00`, y luego `docker compose up -d api`.
- Local: `$env:Clock__Mode = "Frozen"` y `$env:Clock__Instant = "2026-03-02T10:00:00-05:00"`.
- En marcha, solo con las rutas de desarrollo: `PUT /api/v1/dev/clock` (rol `OPERATOR`).

Con el reloj congelado el JWT no vence mientras usted no mueva el reloj. Las rutas `/api/v1/dev/*` (reloj, modo de tesorería, reinicio) solo existen con `ASPNETCORE_ENVIRONMENT=Development` y `DEV_ENABLE_HOOKS=true`. Con la bandera activa en otro entorno, la API no arranca.

Para repetir los escenarios del enunciado en Docker use: `ASPNETCORE_ENVIRONMENT=Development`, `CLOCK_MODE=Frozen`, `DEV_ENABLE_HOOKS=true` en `.env`.

## 7. Pruebas

Ejecútelas en serie si el equipo tiene poca memoria.

| Suite | Comando | Requiere Docker |
|---|---|---|
| Unitarias (dominio y aplicación, sin base) | `dotnet test backend/tests/ProntoPago.UnitTests` | No |
| Integración (PostgreSQL real, dos instancias de la API) | `dotnet test backend/tests/ProntoPago.IntegrationTests` | Sí (Testcontainers) |
| Aceptación (ES-01..ES-12 por HTTP) | `dotnet test backend/tests/ProntoPago.AcceptanceTests` | Sí (Testcontainers) |
| Todo el backend | `dotnet test backend/ProntoPago.sln` | Sí |
| Frontend | `cd frontend; npx ng test --watch=false` | No |
| Escenarios ES-01..ES-12 contra una API en marcha | ver abajo | La API sí corre en Docker o local |

Las pruebas de integración y de aceptación arrancan su propia base `postgres:16-alpine` en un puerto aleatorio. No usan su `.env` ni sus datos.

Escenarios contra una API ya levantada (Development, `DEV_ENABLE_HOOKS=true`, `Worker:Enabled=true`, reloj `Frozen`, semilla cargada):

```powershell
$env:PRONTOPAGO_SEED_PASSWORD = "<la misma de .env>"
powershell -ExecutionPolicy Bypass -File docs/requests/run-es.ps1 -Base http://localhost:5080
```

Sale con código 1 si falla una comprobación. Los mismos pasos, para ir a mano, están en los archivos `.http` de `docs/requests/` (extensión REST Client).

Última corrida registrada (commit `f7c1d06`, ver [resultados](docs/test-results.md)): 79 unitarias, 110 de integración, 63 de aceptación con 2 omitidas, 58 del frontend, todas sin fallas.

## 8. Cómo está armado

```
backend/src/ProntoPago.Domain          reglas de cálculo, calendario, máquina de estados
backend/src/ProntoPago.Application     casos de uso y puertos
backend/src/ProntoPago.Infrastructure  EF Core y PostgreSQL, outbox, idempotencia, tesorería simulada, JWT
backend/src/ProntoPago.Api             controladores, middleware, trabajador, OpenAPI
backend/tests/                         unitarias, integración, aceptación
frontend/                              Angular
docs/                                  requisitos, ADR, contrato API, pruebas, solicitudes .http
```

Las razones de cada decisión están en [docs/architecture-decisions.md](docs/architecture-decisions.md) y los diagramas en [ARCHITECTURE.md](ARCHITECTURE.md).

## 9. Supuestos clave

La lista completa y sus razones están en [docs/assumptions.md](docs/assumptions.md). Los que más afectan el uso:

- **Cotización**: vence a los 15 minutos o al cambiar el día hábil, sin otro corte (SUP-03). Confirmar usa los valores congelados en la cotización (SUP-17).
- **Privacidad**: una factura o negociación de otro proveedor responde igual que una inexistente (SUP-04).
- **Rutas sin JWT**: solo salud, ingreso y documentación (SUP-11).
- **Cierre del operador**: no cierra una negociación si el pago pudo haberse aplicado; antes consulta a tesorería (SUP-13).
- **Cupo por proveedor**: además del cupo del pagador, el operador puede fijar un límite por proveedor (SUP-21, SUP-22). Es una extensión fuera del enunciado.
- **Semilla**: INV-007 queda `NEGOTIATED` con cupo utilizado 0,00, tal como pide el Anexo A (SUP-18).

## 10. Limitaciones

- El ingreso (`/auth/login`) es de desarrollo, con JWT firmado con clave simétrica. No hay proveedor de identidad real ni límite de intentos de ingreso.
- La tesorería es simulada y comparte la base con el negocio. Sus modos (`OK`, `TRANSIENT_ERROR`, `TIMEOUT_AFTER_SUCCESS`, `PERMANENT_REJECTION`) se cambian solo con las rutas `/dev`.
- Un solo rol de base de datos. La auditoría solo de inserción se protege con triggers, no con permisos separados.
- El pagador P-001 es una fila caliente: las confirmaciones se serializan en su actualización. Es correcto y suficiente para este caso.
- Sin detector de negociaciones atascadas en `DISBURSING`, sin correo simulado y sin CI (opcionales, no incluidos).
- `GET /invoices` y la línea de tiempo no paginan.
- Las pruebas de integración y de aceptación necesitan Docker.
- AWS es solo diseño; nada se desplegó.
