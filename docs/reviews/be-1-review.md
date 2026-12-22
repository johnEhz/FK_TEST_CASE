# Revisión REV-BE-1: backend base (BE-1)

- **Revisado:** commit `39196aa`, rama `feature/backend-be-1` (diff `7f13b03..39196aa`, 45 archivos).
- **Revisor:** `pp-qa-security` (distinto del autor).
- **Método:** lectura estática de código y contratos (ADR-006, ADR-012, ADR-014, `errors.md`, `openapi.yaml`). **No se compiló ni se ejecutó ninguna prueba** (límite de memoria del equipo). Todo lo marcado "no verificado" necesita una ejecución.

## Veredicto

**APROBADO CON OBSERVACIONES. No hay hallazgos bloqueantes.** BE-1 no expone ninguna escritura con efectos (solo `login`), así que el atajo de idempotencia aún no produce daño. Hay un hallazgo **alto** (A-01) que debe resolverse en BE-2 antes de aceptar la confirmación. Sin esa condición, ES-03 y RN-18 no se cumplen ante una caída del proceso.

| Id | Severidad | Tema |
|---|---|---|
| A-01 | Alta | Atajo ADR-006 p.6: caída entre efecto y guardado reejecuta el efecto |
| M-01 | Media | Liberar la clave en 5xx o cancelación puede repetir un efecto ya confirmado |
| M-02 | Media | Bloqueo de 60 s sin renovación: una solicitud lenta se ejecuta dos veces |
| M-03 | Media | Cabeceras CORS en respuestas de error: no verificado (`response.Clear()`) |
| B-01 | Baja | Sin `sub` en el token, el middleware deja pasar sin idempotencia |
| B-02 | Baja | Nadie llama a `PurgeExpiredAsync`; la tabla crece |
| B-03 | Baja | Faltan pruebas: `REQUEST_IN_PROGRESS`, expiración 24 h, CORS en error |
| B-04 | Baja | `AllowedHosts: "*"` |
| B-05 | Info | ES-11 y `supplier_id` aún sin recursos que probar |

## Hallazgos

### A-01 (Alta). El atajo de ADR-006 p.6 rompe la garantía de p.8

- **Dónde:** `backend/src/ProntoPago.Api/Http/IdempotencyMiddleware.cs:14-16, 81-91, 155-176`; `EfIdempotencyStore.cs:37-55`. ADR-006 p.6 y p.8.
- **Qué pasa:** ADR-006 p.6 exige pasar la fila a `COMPLETED` **en la misma transacción** de los efectos, y p.8 se apoya en eso ("los efectos tampoco se duplicaron"). El código guarda la respuesta después (`CompleteAsync`, línea 176), en otra operación. Si el proceso cae entre el commit del efecto y `CompleteAsync`, la fila queda `IN_PROGRESS`. Pasados 60 s, otra solicitud idéntica la toma (`TryTakeOverAsync`) y **ejecuta el caso de uso otra vez**.
- **Efecto por endpoint (con las reglas del contrato):**
  - `simulate`: crea una segunda cotización (no hay reserva que lo impida). Efecto duplicado.
  - `confirm`: la reserva condicional (RN-08, RN-12) debería impedir la doble reserva, pero el cliente recibe `INVOICES_NOT_ELIGIBLE` o `TRANSITION_NOT_ALLOWED` en vez de la respuesta original. No cumple "misma clave y mismo contenido: misma respuesta" (RN-18).
  - `cancel`, `retry`, `close`: el segundo intento da `TRANSITION_NOT_ALLOWED`. Mismo incumplimiento.
- **Lo que sí cumple el código:** solicitudes paralelas (la unicidad `(caller_id, key)` con `ON CONFLICT DO NOTHING` decide un solo ganador, `EfIdempotencyStore.cs:18-23`), misma clave con otro contenido (`IDEMPOTENCY_KEY_REUSED`, líneas 70-73, hash de método, ruta y cuerpo canónico), `IN_PROGRESS` con espera de 5 s y `REQUEST_IN_PROGRESS` con `Retry-After: 1` (líneas 93-106, `ErrorWriter.cs:58-61`), y retención de 24 h (`RetentionHours` con `[Range(24, ...)]`, `Options.cs:58`). La toma de una clave huérfana es atómica (`UPDATE ... WHERE locked_until < ahora`), así que solo un perdedor la gana.
- **Recomendación:** en BE-2, guardar la respuesta dentro de la transacción de confirmar (el propio comentario del autor ya lo plantea). Como mínimo: (1) el caso de uso devuelve su respuesta al middleware y ambos escriben en una sola transacción, o (2) `CompleteAsync` se ejecuta con la misma conexión y transacción que los efectos. Mientras tanto, añadir una prueba que simule la caída (efecto confirmado, fila `IN_PROGRESS` con bloqueo vencido) y exija la respuesta original. Registrar el atajo en `docs/assumptions.md` o en el ADR como desviación aceptada hasta BE-2, para que no pase por cumplida.

### M-01 (Media). Liberar la clave tras un fallo que ocurre después del commit

- **Dónde:** `IdempotencyMiddleware.cs:172-187`.
- **Qué pasa:** 400, 404, 5xx y cualquier excepción (incluida una cancelación del cliente) borran la fila. ADR-006 p.9 lo permite porque, con p.6, la transacción se revierte con el error. Con el atajo no es cierto: una excepción **después** del commit (serialización de la respuesta, cancelación del cliente) libera la clave y el reintento repite un efecto ya confirmado.
- **Recomendación:** se resuelve junto con A-01. Si no, liberar solo cuando el caso de uso no llegó a confirmar nada.

### M-02 (Media). Bloqueo de 60 s sin renovación

- **Dónde:** `Options.cs:62`; `IdempotencyMiddleware.cs:81`.
- **Qué pasa:** si una solicitud legítima dura más de `LockSeconds` (base lenta, pausa de proceso), otra idéntica toma la clave y ejecuta el efecto en paralelo. Las dos pueden completar; la segunda `CompleteAsync` no cambia nada. Además, si la primera falla, `ReleaseAsync` borra la fila que ahora pertenece a la segunda.
- **Recomendación:** documentar el límite con `// shortcut:` y exigir que el trabajo dentro del bloqueo sea muy inferior a 60 s, o renovar `locked_until` durante la ejecución. Con A-01 resuelto, la reejecución queda cubierta por las restricciones de BD.

### M-03 (Media, no verificado). Cabeceras CORS en respuestas de error

- **Dónde:** `ErrorWriter.cs:50` (`response.Clear()`); `Program.cs:116-127` (CORS corre antes de la autorización).
- **Qué pasa:** `UseCors` agrega `Access-Control-Allow-Origin` antes de que el error se escriba. Si `Clear()` borra cabeceras además del cuerpo, los 401, 403, 409 y 422 llegarían al navegador sin esa cabecera y Angular no podría leer el `code` ni el `correlationId`. No lo pude confirmar sin ejecutar. La prueba `Cors_ListedOrigin_GetsHeadersAndUnlistedDoesNot` solo cubre el preflight.
- **Recomendación:** una prueba puntual: `GET` a una ruta protegida con `Origin: http://localhost:4200` y sin token; esperar 401 con `Access-Control-Allow-Origin`. Si falla, volver a poner las cabeceras tras `Clear()` o no usar `Clear()`.

### B-01 (Baja). Falla abierta sin `sub`

- **Dónde:** `IdempotencyMiddleware.cs:40-45`.
- **Qué pasa:** si el usuario autenticado no trae `sub`, el middleware deja pasar la escritura sin clave. Hoy el emisor siempre pone `sub` y la firma impide forjarlo, así que no es explotable.
- **Recomendación:** fallar cerrado (`UNAUTHENTICATED`) en vez de saltar.

### B-02 (Baja). Sin barrido de claves vencidas

- **Dónde:** `EfIdempotencyStore.cs:62` no tiene llamadores en `backend/src`.
- **Efecto:** la tabla crece, y una clave vencida sigue repitiendo su respuesta hasta que se barra (ADR-006 p.10 prevé el barrido). No viola las 24 h mínimas.
- **Recomendación:** conectarlo al trabajador de BE-3 y anotar el ítem.

### B-03 (Baja). Pruebas que faltan

`IdempotencyTests.cs` cubre: misma clave y cuerpo, otro cuerpo, sin clave, paralelas, error de negocio guardado, 400 libera, 500 libera, otros llamadores, huérfana tomada, formato inválido, sin token. No cubre: `REQUEST_IN_PROGRESS` tras 5 s de espera, expiración a 24 h, caída tras el commit (A-01), cabeceras CORS en error (M-03) ni la clave repetida con otra ruta (ES-04).

### B-04 (Baja). `AllowedHosts: "*"`

- **Dónde:** `backend/src/ProntoPago.Api/appsettings.json:5`. Aceptable en local. Anotar para el README de despliegue.

### B-05 (Info). No verificable todavía

ES-11 (mismo `404` para recurso ajeno e inexistente) y el uso de `supplier_id` del token no se pueden revisar: BE-1 no tiene recursos por proveedor. Quedan para REV-BE-2.

## Lo revisado y conforme

| Control | Resultado | Evidencia |
|---|---|---|
| JWT en cada ruta salvo salud | Conforme | `Program.cs:69-70` `FallbackPolicy` autenticada; `/health` y `login` con `AllowAnonymous`. `/openapi/v1.json` y `/docs` son públicos, como pide `openapi.yaml` (`security: []`) |
| Validación del token | Conforme | HS256 fijo, emisor, audiencia, firma, `exp` obligatorio, `ClockSkew` cero (`Program.cs:38-57`). Clave de 32 bytes o más validada al arrancar (`ValidateOnStart`) |
| Rol y proveedor solo del token | Conforme | `role` y `supplier_id` salen de claims (`JwtTokenIssuer.cs:19-28`). El cliente envía solo `email` y `password` |
| 401 sin pista de la causa | Conforme | `OnChallenge` único con `WWW-Authenticate: Bearer` sin descripción (`ErrorWriter.cs:53-56`); login con tiempos iguales (`AuthService.cs:13-17`) |
| `/dev` cerrado fuera de Development (R-05) | Conforme | No hay rutas `/dev` en BE-1. Arranque falla si `Dev:EnableHooks=true` fuera de Development (`Program.cs:102-105`); `appsettings.json` lo deja en `false`. Pruebas `DevRoutes_DoNotExistWithoutHooks` y `Startup_HooksEnabledOutsideDevelopment_Fails`. Falta la condición doble para las rutas futuras (BE-2/BE-3) |
| Cuerpos estrictos (R-08) | Conforme | `UnmappedMemberHandling = Disallow` (`Program.cs:23`); prueba `Login_UnknownProperty_ReturnsValidationError` |
| CORS sin comodines (R-10) | Conforme | Lista exacta, falla al arrancar con `*`, sin `AllowCredentials`; métodos, cabeceras y expuestas como ADR-012 p.10 (`Program.cs:72-86`). Ver M-03 |
| Formato de error y `correlationId` | Conforme | `ErrorWriter` con `code`, `message`, `correlationId`, `fields`, `invoices`, `context`; los 12 códigos de `errors.md` con su HTTP; sin trazas (`ErrorHandlingMiddleware.cs:23-28`); 401, 403 y 404 vacíos se reescriben; `X-Correlation-Id` siempre presente y en el ámbito de logs |
| Orden de decisiones | Conforme | Autenticación, rol, clave, cuerpo, caso de uso. Un 401 o 403 no consume la clave; falta de clave gana al cuerpo inválido (ADR-006 p.4) |
| Reloj fijable | Conforme | `IClock` sobre `TimeProvider`, modos `System`, `Frozen`, `Running`, UTC-5, instante de referencia `2026-03-02T10:00:00-05:00`, `Frozen` en `appsettings.Development.json`. El JWT usa el mismo reloj |
| Semilla del Anexo A | Conforme | Pagador P-001 con 50.000,00; 2 proveedores; 3 usuarios; 13 facturas con los valores y estados `NEGOTIATED` (INV-007) y `BLOCKED` (INV-013); comando `-- seed`, idempotente, contraseña desde `PRONTOPAGO_SEED_PASSWORD`. No se contrastó cada fecha con `docs/source/prueba-tecnica.md` |
| Sin secretos ni rutas locales | Conforme | `git grep` de rutas de unidad, `/Users/` y `secret` sin hallazgos fuera de pruebas con valores ficticios evidentes (`TestApp.cs:23`) |
| Capas | Conforme | `Domain.csproj` sin referencias; `Application` solo referencia `Domain` y la abstracción de DI; EF Core, SQLite y JWT solo en `Infrastructure`; `Api` solo referencia `Infrastructure`. Cuatro proyectos de producción |
| Dinero y fechas | Conforme | `decimal` en `Limit` y `Amount`; `DateOnly` en vencimientos; sin `DateTime.Now`/`UtcNow` en el código revisado (el middleware usa `TimeProvider` para vigencias de clave) |

## Límites de esta revisión

- No se compiló ni se ejecutó nada. Los "en verde" del autor (`docs/ai-usage/BE-1.md`) no están contrastados por mí.
- No se revisaron línea a línea la migración SQL (solo la tabla de claves y los índices) ni `Pbkdf2PasswordHasher`.
- No se probó concurrencia real con varias instancias; el análisis sale de la unicidad de la tabla.
