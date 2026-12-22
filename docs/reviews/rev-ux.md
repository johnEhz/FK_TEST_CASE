# REV-UX: revisión de ADR-024 (backend UX-BE + frontend UX-FE + FIX-N2)

Rama `test/rev-ux`. Base `origin/feature/backend-ux` 65fb9d1, con fusión local (solo para probar) de `origin/feature/frontend-ux` d8d9c66 y `origin/test/rev-n2` c8ae9a1. Comparado con `origin/release` 7d132eb.

## Veredicto

**Aprobado con condiciones.** 0 críticos, 0 altos, 2 medios (DEF-UX-01, DEF-UX-02), 6 bajos. Las reglas financieras, el cupo, la autorización y la política de entrada del diff están bien. Los dos medios son del frontend y se corrigen con `FIX-*`.

## Qué se ejecutó (commit 6ec4768 más cambios sin confirmar de `UxScenarioTests.cs`)

Antes de la instrucción de acelerar:

| Comando | Resultado |
|---|---|
| `dotnet test AcceptanceTests --filter InvoiceListScenarioTests, CreditImpactScenarioTests, LoginRateLimitScenarioTests` | 14 de 14 |
| `dotnet test AcceptanceTests` (todo) | 92 correctas, 0 falladas, 2 omitidas (ES-07 y reinicio, ya omitidas antes) |
| `dotnet test UnitTests --filter AuthService, CreditImpactService, InMemoryLoginRateLimiter, InvoiceDisplay` | 38 de 38 |
| `dotnet test IntegrationTests --filter CreditImpact, InvoiceDisplayStatus, InvoiceList, Login` | 48 de 48 |
| `dotnet test IntegrationTests --filter Negotiation, Simulate, Contract, OpenApi` y UnitTests `Negotiation, Simulate, Quote` | 58 de 58 y 4 de 4 |
| `ng test --watch=false` con 27 specs cambiados | 27 archivos, 139 de 139 |
| Recorrido en Chrome (1280 y 360 px, claro y oscuro) contra compose aparte `prontopago-revux` | Hecho y apagado con `down -v`. **Las capturas se borraron** por instrucción: no hay evidencia gráfica en el repositorio. |

Después de la instrucción:

| Comando | Resultado |
|---|---|
| `dotnet build backend/ProntoPago.sln` | 0 advertencias, 0 errores |
| `ng build` (frontend) | correcto |
| `docker compose build api web` (imágenes con nombre propio `prontopago-revux-*`, borradas después) | las dos imágenes se generaron |

No se tocaron contenedores ni imágenes del usuario (`prontopago-api/web/db` siguen arriba). No quedan contenedores de Testcontainers ni de `prontopago-revux`.

## Pruebas de aceptación ajustadas (punto 2)

- `InvoiceListScenarioTests`: las dos pruebas que usaban `eligible=` ahora usan `status` (estado visible). La primera calcula el estado esperado de cada fila con su propia regla (RN-08 más precedencia NEGOTIATED, RESERVED, BLOCKED, PAST_DUE, ELIGIBLE, NOT_ELIGIBLE) y exige que cada fila y cada filtro coincidan día a día de marzo a junio, que los seis conjuntos sean disjuntos y sumen todo. Es más estricta que antes. La segunda comprueba que una reservada solo aparece en `status=RESERVED`.
- Nueva `RemovedEligibleParameterAndUnknownStatus_...`: `eligible=*`, `status=AVAILABLE`, `status=eligible`, `status=PAST` devuelven 400 `VALIDATION_ERROR`.
- Nuevas en `UxScenarioTests.cs`: `creditImpact` (valor y no neto, cupo en base sin cambios al simular, ignora montos y tasas enviados, recálculo en cada lectura de QUOTED, ausente tras confirmar, `sufficient=false` sin rechazar al simular y 409 al confirmar, límite del proveedor, ES-11 sobre la cotización) y 429 (límite, `Retry-After`, `correlationId`, correo inexistente igual que real, correo normalizado, ráfaga paralela de 40: exactamente 5 pasan y 35 reciben 429).
- `Support.cs`: `Auth:LoginRateLimit:PermitLimit=1000` por defecto, porque las pruebas ingresan cientos de veces con el mismo correo. Las pruebas de 429 lo bajan con `extra`.

## Hallazgos

### Medios

| Id | Hallazgo | Evidencia | Dueño |
|---|---|---|---|
| DEF-UX-01 | Tras `INSUFFICIENT_CREDIT` el frontend conserva la `Idempotency-Key` (`confirmIntent`, solo se borra al éxito o al re-simular) y `INSUFFICIENT_CREDIT` no está en `RESIMULATE_CODES`. Con cupo ya repuesto, "Confirmar" reenvía la misma clave y el servidor repite el 409 guardado (RN-18, correcto en el servidor). El proveedor queda atascado hasta volver a simular, y nada se lo dice. | Recorrido en 4 pasadas: el aviso de reintento repite la misma `Referencia` (correlationId) del primero, y la negociación sigue QUOTED con 50.000,00 disponibles. Prueba `ConfirmRejectedForCredit_..._AndTheSameKeyReplaysTheStoredError` (con clave nueva responde 200). | frontend: borrar la clave al recibir un 4xx definitivo (o añadir el código a re-simular) |
| DEF-UX-02 | A 360 px la tabla "Impacto en el cupo" de la ventana de confirmar parte las cifras y la etiqueta: `$47,499.5` / `0`, `$1,006.` / `00`, `Pagad` / `or`. Se lee mal justo donde se decide. | Pantalla 360 px, claro y oscuro (captura borrada). Tabla `.pp-impact-table` en `styles.css`. | frontend: `white-space: nowrap` en cifras o apilar filas bajo 480 px |

### Bajos

| Id | Hallazgo |
|---|---|
| L-01 | La ventana de confirmar usa el `creditImpact` guardado al simular (sessionStorage). No relee `GET /negotiations/{id}`, así que tras bajar el cupo sigue diciendo "Disponible después $47.499,50". Confirmar revalida en el servidor, por eso es bajo. |
| L-02 | Login a 1280 px: el botón "Ingresar" queda pegado al texto "Recordar mi correo" (casi sin espacio). |
| L-03 | Modal de rol: la sesión ya existe con el rol por defecto (SUPPLIER) cuando se abre; detrás se ve el menú de la aplicación (a 360 px) y recargar la página entra sin elegir. No hay riesgo de privilegio (es el rol menor), pero la elección "obligatoria" es solo visual. Escape, clic fuera y botón de cerrar sí están bloqueados (comprobado). |
| L-04 | Límite de login (ADR-024): cuenta también los ingresos correctos y bloquea antes de mirar la clave, así que cualquiera puede dejar sin ingreso a un correo ajeno 60 s repitiendo 5 intentos (confirmado en prueba: clave correcta tras 3 fallos con límite 3 da 429). Sin `ForwardedHeaders`: tras un proxy todos comparten la IP de la proxy. Estado en memoria por instancia (ya marcado `shortcut`). Aceptable para esta entrega; documentar en el ADR. |
| L-05 | Tooltip a 1280 px: al abrir, el icono sube 8 px porque la fila crece y se centra. No parpadea (sigue abierto tras 1 s con el puntero quieto), no tapa texto (N-04 resuelto) y a 360 px no se mueve (N-05 resuelto). R-01 de REV-N2: sin parpadeo. |
| L-06 | `?status=` vacío se trata como sin filtro (200). Es inocuo; se anota por si el contrato lo quiere 400. |

### Informativo

- "Recordar mi correo" guarda `pp.email` en sessionStorage y se borra al cerrar sesión; solo sirve para recargas y reintentos dentro de la pestaña.
- Versión `sweetalert2` 11.26.28 exacta en `package.json` y lock, con `sha512` del registro. En `dist/sweetalert2.esm.all.js` instalado: 0 coincidencias con textos de protesta (ukrain, peace, russia, cyrillic, putin), sin `fetch`, sin `XMLHttpRequest`, sin `localStorage`, sin `document.cookie`. `new Function` aparece una vez, solo para la opción `template`, que la app no usa y que la CSP `script-src 'self'` bloquearía. El paquete no tiene scripts de instalación.
- CSP: en los cuatro recorridos la consola no mostró ninguna violación de CSP (solo los 401 y 409 esperados). La CSP ya permitía `style-src 'unsafe-inline'`, que SweetAlert2 necesita.

## Revisión de código del diff (punto 1)

| Tema | Resultado |
|---|---|
| `displayStatus` y filtro en base | `InvoiceDisplay.Compute` y el LINQ de `EfInvoiceStore` son el mismo predicado; la prueba de aceptación los cruza día a día. `eligible` se rechaza con 400. |
| `creditImpact` | Calculado en el servidor desde saldos de la base, sobre el valor (RN-12). Solo en cotización y en QUOTED. No reserva ni rechaza al simular (RN-10). Una cotización ajena responde 404 igual que una inexistente (ES-11). Se calcula fuera de la transacción de simular: informativo, confirmar revalida. |
| Login por correo | Correo normalizado, hash señuelo (`Verify` siempre corre PBKDF2, y devuelve `false` si no hay usuario), mismo código y mensaje para correo inexistente y clave errónea, rol evaluado después de la credencial. 429 con `Retry-After` y `correlationId`. Logs con correo enmascarado (`p***@dominio`) y sin clave. Sin hallazgo de seguridad alto. |
| Frontend no envía montos, tasas ni estados | `POST simulate` solo `{invoiceIds}`; `confirm`, `cancel`, `retry`, `close` sin cuerpo; login `{email,password,role?}`; `switch-role` `{role}`; `GET invoices` solo `status`, `page`, `pageSize`. Correcto. |
| Estructura (coding-standards) | Sin `template:` ni `styles:` en línea (0 coincidencias fuera de specs). `templateUrl` y `styleUrl` en todo componente nuevo; carpetas `core/ui`, `core/auth`, `shared/components`, `features/*`; un tipo por archivo en backend nuevo (`CreditImpact`, `CreditProjectionData`, `ILoginRateLimiter`, `InvoiceFilter`, etc.). `dialog-content.ts` agrupa funciones de contenido y una interfaz: se acepta. |
| DialogService | Único punto de acceso a SweetAlert2; el contenido se arma con `textContent` (nada del backend se interpreta como HTML). |
| Secretos | Barrido del diff contra `release`: sin claves, contraseñas ni tokens. |
| Codificación | Los textos con tildes del código fuente están bien en disco (UTF-8); los símbolos raros que se ven en la terminal de Windows son del visor, no del archivo. |

## No verificado

- Capturas: se tomaron y revisaron, pero no se entregan (borradas por instrucción). Lo visual de este informe queda como observación sin evidencia gráfica.
- Fuera del diff, no ejecutado: unitarias e integración completas, `ng test` completo, `run-es.ps1`.
- Login: el contenido de los logs del contenedor no se leyó; el enmascarado del correo se revisó en código y en pruebas unitarias, no en la salida real.
- Varias instancias del limitador de login, y comportamiento tras un proxy: solo revisión de código.

## Defectos para Conductor

`FIX-*` para frontend: DEF-UX-01 y DEF-UX-02 (más L-01, L-02 y L-03 si se quiere). L-04: nota en el ADR (arquitecto).
