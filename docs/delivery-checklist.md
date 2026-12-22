# Lista de entrega (DOC-2)

Revisor: `pp-qa-security`. Rama revisada: `docs/doc-1` @`bb24185` sobre `release` @`551ef47`. Clon limpio desde GitHub, sin tocar el código. El README se siguió tal cual, salvo lo anotado.

## 1. Camino Docker del README (clon limpio)

| Paso | Línea README | Resultado |
|---|---|---|
| `Copy-Item .env.example .env` y cambiar `CHANGE_ME_*` | 30-40 | OK |
| Generar secreto con `[Convert]::ToHexString(...GetBytes(32))` | 41-44 | **Falla en Windows PowerShell 5.1** (`GetBytes(int)` no existe; es .NET 6+). Funciona solo en PowerShell 7. Ver H-01 |
| `docker compose up -d --build db api web` | 53-54 | OK (db sana, api y web arriba) |
| `docker compose run --rm seed` | 55 | OK ("Semilla del Anexo A cargada"). Repetida: "no se cambió nada" |
| `GET /health`, frontend `:4200`, Swagger `/docs` | 57-61 | OK (Healthy, 200, 200) |
| Login `proveedor1@demo.test`, `proveedor2@demo.test`, `operador@demo.test` | 101-108 | OK. Roles SUPPLIER/SUPPLIER/OPERATOR; `supplierId` S-001/S-002/null |
| `GET /api/v1/invoices` con el JWT de proveedor1 | n/a | OK, responde. Con el valor por defecto (`System`, Production) todas las facturas salen no elegibles por `TERM_TOO_SHORT`. Esperado: README 6 explica el reloj fijo. Ver H-03 |
| `docker compose down -v` | 63 | OK, con `-p prontopago-doc2` (ver H-02) |

Camino local y pruebas (solo verificados como existentes, no ejecutados por la memoria baja del equipo):

| Comando del README | Existe |
|---|---|
| `dotnet run --project backend/src/ProntoPago.Api -- seed` (misma semilla que en Docker, probada con Docker) | OK (el proyecto y el comando de semilla existen) |
| `dotnet test backend/tests/ProntoPago.{UnitTests,IntegrationTests,AcceptanceTests}` y `backend/ProntoPago.sln` | OK, las rutas existen |
| `backend/global.json`, `frontend/package.json` y `package-lock.json` (`npm ci`) | OK. Angular `^21.2.0`, como dice el README |
| `docs/requests/run-es.ps1` | OK, existe |
| `npx ng test --watch=false` | No ejecutado |

Pasos pesados NO corridos: `dotnet build/test`, `npm ci`, `ng build/test`. Motivo: memoria del equipo baja (orden del Conductor). Docker reutilizó capas ya construidas. Las suites de pruebas tienen su evidencia en `docs/test-results.md` (commit `f7c1d06`), no repetida aquí.

## 2. Comprobaciones de entrega

| Punto | Resultado |
|---|---|
| `BUSINESS_SUMMARY.md` ≤ 2 páginas | OK. 51 líneas, 884 palabras, 4.966 caracteres (unas 1,5 páginas) |
| `ARCHITECTURE.md` coherente con ADR-019 | OK. PostgreSQL 16 en contenedor, EF Core con Npgsql, ADR-001 (SQLite) declarado reemplazado, tablas citan ADR-019 |
| `.env.example` solo con marcadores | OK. Tres `CHANGE_ME_*`; el resto son valores de configuración no secretos. `.env` no está versionado |
| `docs/requests/` cubre ES-01..ES-12 | OK. Cada ES aparece en los `.http` y en `run-es.ps1` (`es-01-04`, `es-05-09`, `es-10-12`, `00-setup`, `parallel.ps1`) |
| Migraciones y semilla presentes | OK. `Initial` y `AuditImmutability` en `backend/`; semilla probada en Docker |
| `git rev-list --count origin/release` ≥ 10 | OK. 112 commits, mensajes Conventional Commits comprensibles |
| Sin secretos en el historial | OK con salvedad. Patrones de clave, token, JWT, `AKIA`, llave privada: solo los marcadores `CHANGE_ME_*` y dos constantes de pruebas (`Acceptance-Pass-1`, claves de firma de pruebas). Sí hay una ruta local con nombre de usuario en el historial. Ver H-04 |
| `AI_USAGE.md` | **Incompleto**. Trae la interacción 1 con "Decisión del candidato" pendiente. Hay 30 borradores en `docs/ai-usage/`. Lo consolida el candidato; no se inventó nada. Ver H-05 |

## 3. Hallazgos

| Id | Severidad | Dueño | Hallazgo |
|---|---|---|---|
| H-01 | Media | arquitecto | `README.md` línea 43: el comando de secreto falla en Windows PowerShell 5.1, y la tabla de requisitos (línea 22) declara 5.1 como válido. Usar una forma que sirva en 5.1 y 7, por ejemplo `$b=New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); ($b|%{$_.ToString('x2')}) -join ''`, o pedir PowerShell 7 |
| H-02 | Media | arquitecto | `docker-compose.yml:6` fija `name: prontopago`. Quien tenga un volumen `prontopago_prontopago-pgdata` de otra corrida lo reutiliza, y `docker compose down -v` (README 63) lo borra. En este equipo ya existía ese volumen y por eso la revisión usó `-p prontopago-doc2`. Avisar en el README antes de `down -v`, o recomendar `-p` desde el principio. Efecto lateral de mi revisión: un primer `up` sin `-p` corrió unos segundos con los marcadores sin cambiar (la api arrancó con la clave de ejemplo) y se paró con `docker compose down` sin `-v` |
| H-03 | Baja | arquitecto | `README.md` líneas 53-61: con el `.env` por defecto (Production, reloj del sistema) todas las facturas salen no elegibles. El usuario ve una lista vacía de opciones. Añadir al camino A una nota: "para ver facturas elegibles use `ASPNETCORE_ENVIRONMENT=Development` y `CLOCK_MODE=Frozen`" justo tras la semilla |
| H-04 | Baja | candidato | El historial de `release` contiene una ruta local con el nombre de usuario de la máquina (texto sobre la extracción del PDF, ya quitado de los archivos actuales: `git grep` sobre `origin/release` no lo encuentra, solo `git log -S`). Quitarla requiere reescribir historia (prohibido sin orden del usuario). Si se publica, decidirlo con el usuario |
| H-05 | Media | candidato | `AI_USAGE.md` trae solo la interacción 1; faltan las demás y todas las "Decisión del candidato". Es entregable obligatorio. Los borradores están en `docs/ai-usage/` |
| H-06 | Info | n/a | El README (línea 160) cita 79/110/63/58 pruebas con commit `f7c1d06`. No se repitieron aquí; coincide con `docs/test-results.md` solo si ese archivo dice lo mismo (no se cotejó línea a línea) |

## 4. Veredicto

Camino Docker de punta a punta: **pasa**, con los fallos H-01 y H-02 en el texto del README. Ninguna severidad alta ni crítica. Bloquea la entrega final solo H-05 (`AI_USAGE.md`), que no es del README.

Limpieza: `docker compose -p prontopago-doc2 down -v` ejecutado (volumen propio borrado). No se tocaron los volúmenes `prontopago_prontopago-pgdata` ni `prontopago-int_prontopago-pgdata`.

