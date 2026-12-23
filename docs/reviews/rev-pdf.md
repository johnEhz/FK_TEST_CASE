# REV-PDF: PDF de negociaciones, ingreso por rol y rutas por rol

Rama `test/rev-pdf` (base `origin/release` d3072cf). Fusiones locales `--no-ff` solo para probar: `docs/pdf-arch` c7f049d, `feature/backend-pdf` 17caf2e, `feature/frontend-pdf` e381d70 (incluye `feature/frontend-role-routes` 438e7f5). Sin conflictos. Revisión estática del diff. Sin capturas ni navegador.

## Veredicto

**Aprobado con condiciones.** Sin hallazgos altos. Un hallazgo medio (cabecera `Content-Disposition` no expuesta por CORS) y tres bajos.

## Compilaciones

| Paso | Comando | Resultado |
|---|---|---|
| Backend | `dotnet build backend/ProntoPago.sln` | 0 advertencias, 0 errores |
| Frontend | `ng build` (desde `frontend/`) | correcto |
| Imágenes | `docker compose -p prontopago-revpdf build api web` | `api` y `web` construidas |

No ejecutado por instrucción del usuario: `dotnet test`, `ng test`, `run-es.ps1`, pruebas con la API en marcha. Por eso los puntos 404 de ES-11 y 422 `EXPORT_TOO_LARGE` están revisados en código, no probados en ejecución. La compilación de Docker reetiquetó las imágenes `prontopago-api:local` y `prontopago-web:local`; no se tocó ningún contenedor.

## Hallazgos

### Medio

- **M-01. El navegador no puede leer `Content-Disposition`.** La web llama a la API en otro origen: `docker-compose.yml` publica la API en 5080 y la web en 4200, y `frontend/public/config.json` apunta a `http://localhost:5080`. nginx no hace proxy de la API (`frontend/nginx.conf` solo sirve estáticos). `backend/src/ProntoPago.Api/Program.cs:97` expone solo `X-Correlation-Id`, `Idempotent-Replayed` y `Retry-After`. El cliente lee la cabecera en `frontend/src/app/features/negotiations/services/negotiations.service.ts:18`. Resultado: siempre llega `null` y se usa el nombre de respaldo. Corrección: añadir `"Content-Disposition"` a `WithExposedHeaders` (dueño: backend). Alternativa: proxy de nginx al mismo origen (cambia ADR-019 y B-02).

### Bajo

- **B-01. El nombre de respaldo del PDF global usa la fecha local del navegador.** `negotiations.service.ts:23-27` y `:55`. El backend usa la fecha de negocio (`NegotiationPdfService.cs`, `clock.BusinessDate`). Con M-01 abierto, el archivo sale con una fecha que puede no ser la del reloj fijado. Se resuelve solo al cerrar M-01.
- **B-02. Los errores del PDF no llevan `Cache-Control: no-store`.** `backend/src/ProntoPago.Api/Controllers/NegotiationsController.cs`, método `Download`: solo la respuesta 200 fija la cabecera. Los errores JSON salen sin ella. No hay datos de negociación en el error; riesgo mínimo.
- **B-03. `ExportAllAsync` hace una lectura de detalle por negociación** (hasta 100). No hay riesgo funcional por el tope; se anota como costo.

## Seguridad de los PDF

| Punto | Estado | Evidencia |
|---|---|---|
| JWT obligatorio | Cumple | `Program.cs:82` `FallbackPolicy` autenticado; ambas rutas con `[Authorize(Roles=...)]`. |
| Rol y proveedor del token | Cumple | `User.Role()` y `User.SupplierId()` en `NegotiationsController.cs`. Sin parámetros de proveedor. |
| Ajena = inexistente (ES-11) | Cumple en código | `NegotiationPdfService.ExportOneAsync`: id no UUID, ajena o inexistente lanzan el mismo `NegotiationErrors.NotFound()`. Proveedor sin `supplierId` también da 404. |
| Sin montos del cliente ni recálculo | Cumple | Solo `status` se acepta; `page` y `pageSize` dan 422 `VALIDATION_ERROR`. Los totales globales suman valores ya redondeados (RN-01). |
| `Cache-Control: no-store` | Cumple en 200 | Ver B-02. También `nosniff`. |
| Errores JSON con `correlationId` | Cumple | Ruta común de `ErrorWriter`; `EXPORT_TOO_LARGE` mapeado a 422 en `ErrorWriter.cs`. |
| Tope de 100 | Cumple en código | `PdfOptions.MaxNegotiations = 100`, comparación con `TotalItems` antes de generar. |
| Licencias | Cumple | PDFsharp-MigraDoc 6.2.4: MIT (ADR-025). Liberation Sans: SIL OFL; `LICENSE.txt` y `AUTHORS.txt` están junto a las fuentes. |
| Secretos | Sin hallazgos | Sin credenciales en el diff de `Pdf/`, opciones ni pruebas. |

## Frontend

| Punto | Estado | Evidencia |
|---|---|---|
| Cancelar el modal no deja sesión | Cumple | `login.ts` `finish`: con `chosen === null` retorna sin llamar a `auth.start`. |
| Token del primer ingreso solo en memoria | Cumple | `authenticate` no guarda nada; `start` guarda solo la sesión final. |
| `switch-role` reemplaza el segundo ingreso | Cumple | `switchRoleWith` usa el token con `BEARER_OVERRIDE`; no reenvía ni guarda la contraseña. |
| El token en memoria no se filtra | Cumple | `BEARER_OVERRIDE` solo se fija en esa llamada; el interceptor solo actúa si el origen es el de la API; un 401 con override no cierra la sesión. |
| `rolePrefixGuard`, `/provider`, `/operation`, 404 | Cumple | `app.routes.ts`: guardas `authGuard` y `rolePrefixGuard` con `data.role`; comodín `**` a `NotFound`. |
| Sin enlaces viejos sin prefijo | Cumple | Búsqueda en `frontend/src/app` (sin specs): todos los `routerLink` y `navigate` usan `/provider`, `/operation`, constantes o rutas relativas. |
| Selección de facturas sin dinero en cliente | Cumple | Sin `reduce`, `parseFloat`, `toFixed` ni `Number(` en `features/invoices` (sin specs). El cliente envía solo `invoiceIds`. |
| Componentes sin plantilla ni estilos en línea | Cumple | Sin `template:` ni `styles:` en `.ts` (sin specs). |
| Errores del PDF | Cumple | `blob-error.ts` lee el JSON del Blob; se muestran mensaje y `correlationId`. |

## Estructura (coding-standards)

Un tipo por archivo en `Application/Pdf`, `Infrastructure/Pdf` y `Api/Contracts`. Componentes nuevos con `templateUrl` y `styleUrl`, en `features/` y `core/`. Sin incumplimientos.

## Qué no probé y riesgo

No probé en ejecución el 404 de ES-11, el 422 del tope ni la apertura del PDF con tildes en Docker. Riesgo: un error de cableado que solo se ve con la API en marcha. M-01 sí se confirma por lectura del CORS y de `config.json`.
