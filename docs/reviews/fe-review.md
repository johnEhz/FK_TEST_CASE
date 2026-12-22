# Revisión REV-FE: FE-2, FE-3 y FE-DOCKER

- Rama revisada: `feature/frontend-fe-docker` @ `f342d63` (contiene FE-2, FE-3 y FE-DOCKER). Base de comparación: `7ae2313` (FE-1).
- Alcance: `git diff 7ae2313..f342d63 -- frontend` (86 archivos). Referencias: `docs/api/openapi.yaml`, `docs/api/errors.md`, `docs/reviews/fe-1-review.md`, `docker-compose.yml` y `.env.example` de `origin/docs/infra-adr`.
- Método: lectura de código. **No se ejecutó** `npm install`, `ng build`, `ng test` ni `docker build`. Rutas con número de línea: archivos de `frontend/` en `f342d63`.

## Veredicto

**APROBADO CON CONDICIONES.** Sin hallazgos altos ni bloqueantes.

- La estructura pedida por el usuario se cumple: 0 `template:` o `styles:` en línea, `core/shared/features`, presentación sin `HttpClient`, pipes solo de formato.
- Los 2 medios y los 8 bajos de `fe-1-review.md` quedan resueltos, salvo B-03 (`.npmrc`), que sigue abierto.
- Hay 1 hallazgo medio (cabeceras de seguridad de nginx que no se aplican) y 8 bajos.

## Hallazgos

### Medios

**M-01. Las cabeceras de seguridad de nginx se pierden en todas las rutas.** `nginx.conf:10-12` declara `X-Content-Type-Options`, `X-Frame-Options` y `Referrer-Policy` en `server`. Cada `location` (`:15-18`, `:21-23`, `:26-29`, `:32-35`) define su propio `add_header`. En nginx, un `add_header` en un `location` anula todos los heredados del nivel superior. Resultado: ninguna respuesta lleva esas tres cabeceras. Efecto: la protección contra clickjacking y el `nosniff` que el archivo promete no existen. Tampoco hay `Content-Security-Policy`. Recomendación: repetir las tres cabeceras en cada `location`, o moverlas a un archivo con `include` y usarlo en cada bloque. Añadir una CSP (`default-src 'self'; connect-src 'self' <API>`). No se ejecutó nginx; la regla de herencia es la documentada de nginx.

### Bajos

**B-01. `.npmrc` con `legacy-peer-deps=true` sigue (antes B-03).** `frontend/.npmrc:1`, y el `Dockerfile:4` lo copia a la imagen. Oculta conflictos entre pares en `npm ci`. Recomendación: probar `npm ci` sin él y quitarlo; si hace falta, comentar por qué.

**B-02. Compose no pasa la URL de la API al arrancar.** `Dockerfile:13-14` toma `API_BASE_URL` como `ARG` y la deja como `ENV`; el comentario (`:11-12`) dice que se cambia al arrancar. El servicio `web` de `docker-compose.yml` solo la pasa como `build.args` (`API_BASE_URL: ${WEB_API_BASE_URL:-http://localhost:5080}`) y no define `environment`. Efecto: cambiar `WEB_API_BASE_URL` en `.env` y ejecutar `docker compose up` sin `--build` no cambia nada. El nombre del argumento, el de la variable y el script `docker-entrypoint-config.sh:7` coinciden; la parte coherente es la cadena de build. Recomendación: añadir `environment: API_BASE_URL: ${WEB_API_BASE_URL:-http://localhost:5080}` al servicio `web` (archivo del dueño de infraestructura) o decir en el README que hay que reconstruir.

**B-03. El diálogo de confirmación no gestiona el foco.** `action-confirm.html:1` usa `role="alertdialog"` sin `aria-modal`, sin mover el foco al abrir, sin Escape y sin devolver el foco al cerrar. Al confirmar, el diálogo desaparece y el foco se pierde. Además `negotiation-detail-page.ts:112,121`: si el sondeo cambia el estado mientras el diálogo está abierto, `pending` sigue y se puede ejecutar una acción que ya no aplica; el backend la rechaza (RN-13), así que el efecto es solo un error visible. Recomendación: enfocar el título al abrir, cerrar con Escape y limpiar `pending` si `canCancel()/canOperate()` pasan a falso.

**B-04. El sondeo no se detiene en `DISBURSEMENT_FAILED` ni con la pestaña oculta.** `negotiation-detail-page.ts:19` solo trata como finales `CANCELLED`, `EXPIRED`, `DISBURSED` y `CLOSED`. Una negociación en `DISBURSEMENT_FAILED` espera al operador y se consulta cada 5 s indefinidamente (`:167`). Es correcto para ver el reintento, pero puede pausarse con `document.hidden`. Cumple lo pedido: se detiene en estados finales, al salir de la vista (`:92-95`) y ante un error de carga (`:157`).

**B-05. El vencimiento de la cotización no se anuncia.** `quote-page.html:7-13`: el contador y el texto "Cotización vencida" están fuera de `aria-live`. Un lector de pantalla no se entera de que la cotización venció. El botón desaparece al llegar a 0 (`:24`), pero el backend decide al confirmar (`QUOTE_EXPIRED` en `quote-page.ts:30`). Recomendación: mover "Cotización vencida" a la región `aria-live` de `:40`. No anunciar cada segundo.

**B-06. Archivos con más de un tipo público.** El estándar pide un tipo público por archivo. Casos: `api-interceptor.ts:9,14,30` (interceptor, `MissingIdempotencyIntentError`, reexporta `IDEMPOTENCY_INTENT`), `idempotency-key.store.ts:8,18` (token y clase), `auth.service.ts:11,30,51` (`Session`, `sessionDeadline`, `AuthService`), `quote.store.ts:6,20`, `negotiation-detail-page.ts:16,19,21,23,45` (constantes, tipo, función y componente), `quote-page.ts:25`, `invoices-page.ts:20`, `app-config.service.ts:4`. `core/api/models.ts` agrupa unos 20 tipos; es aceptable como "contrato en un solo lugar", pero ningún ADR lo dice. Recomendación: mover constantes y funciones puras (`ACTION_TEXTS`, `FINAL_STATUSES`, `sessionDeadline`, `actionIntent`) a archivos propios, o dejar la excepción escrita.

**B-07. Quedan datos de la cotización en `sessionStorage` tras confirmar.** `quote-page.ts:106-110`: `finish()` solo se llama desde el enlace "Volver a facturas" (`quote-page.html:36`). Quien sale por el menú deja `pp.quote` y `pp.idem.confirm:<id>`. Es inocuo (misma negociación, misma clave) y el cierre de sesión los borra (`auth.service.ts:110-114`). Recomendación: llamar a `finish()` en `ngOnDestroy` cuando `confirmed()`.

**B-08. Casos de borde de configuración y sesión.** (a) `app-config.service.ts:27,32`: si `config.json` falta o es inválido en producción, la app usa `http://localhost:5080` sin avisar. Recomendación: registrar un `console.warn`. (b) `auth.service.ts:123`: `setTimeout` con más de ~24,8 días dispara de inmediato; con las sesiones del backend no ocurre. (c) `negotiations-page.html:9`: `$any($event.target).value` evita el tipado; usar `HTMLSelectElement`.

## Verificación

| Punto | Resultado | Evidencia |
|---|---|---|
| 0 `template:` / `styles:` en línea | Cumple | `git grep -E "template:\|styles:" frontend/src` sin resultados. Todos los componentes usan `templateUrl` y `styleUrl`; cada uno tiene `.html` y `.css`. |
| `core/shared/features` | Cumple | `core/{api,auth,config,guards,interceptors,services}`, `shared/{components,pipes}`, `features/<f>/{pages,components,services}`. |
| Presentación sin `HttpClient` | Cumple | `HttpClient` solo en `auth.service.ts:52`, `credit.service.ts:11`, `invoices.service.ts:11`, `negotiations.service.ts:17`, más `provideHttpClient` en `app.config.ts:15`. `items-table`, `timeline`, `action-confirm`, `credit-panel` y `error-alert` solo usan `input()` y `output()`. |
| Pipes solo de formato | Cumple | 8 pipes. `countdown-pipe.ts` convierte ms a `m:ss`; `rate-percent-pipe.ts:14` usa `Number()` solo para dar formato; el resto usa mapas de texto o `formatDate`. Sin sumas, redondeos ni tasas. Un `git grep` de `parseFloat`, `toFixed`, `reduce` no halla aritmética de dinero. |
| Un archivo por responsabilidad | Cumple con B-06 | Componente, plantilla y estilo separados; servicio por feature. Excepciones en B-06. |
| fe-1 M-01 (clave por intento obligatoria) | Resuelto | `api-interceptor.ts:47-50`: una escritura sin `IDEMPOTENCY_INTENT` falla con `MissingIdempotencyIntentError`; nunca inventa clave. La clave se guarda en `sessionStorage` (`idempotency-key.store.ts:19-26`). |
| fe-1 M-02 (`expiresAt`) | Resuelto | `auth.service.ts:30-35,65,73,123`: plazo propio desde la duración del token; vence en `isAuthenticated()` y por temporizador. No depende del reloj del navegador. |
| fe-1 B-01 (prefijo de URL) | Resuelto | `api-interceptor.ts:21-33` compara `new URL(...).origin`. |
| fe-1 B-02 (URL fija) | Resuelto | `app-config.service.ts:24-35` y `app.config.ts:13` leen `config.json` antes de arrancar; ver B-02 y B-08 de esta revisión. |
| fe-1 B-03 (`.npmrc`) | Abierto | Ver B-01. |
| fe-1 B-04 (detalle de error) | Resuelto | `error-alert.html:3-16` muestra `invoices[]` con `invoiceId` y `fields[]`, más `correlationId` (`:17-19`). Sin `role="alert"` dentro de `aria-live`. |
| fe-1 B-05 (`aria-live` y tabla) | Resuelto | `invoices-page.html:5-17` anuncia una línea de estado; las tablas quedan fuera. |
| fe-1 B-06 (encabezados y foco) | Resuelto | `invoices-page.html:2` `h1` antes de `h2`; `app.ts:23-26` enfoca `#main` tras cada navegación (omite la primera). |
| fe-1 B-07 (tabla con teclado) | Resuelto | `role="region" tabindex="0"` y `aria-label` en `invoices-page.html:36`, `items-table.html:1`, `negotiations-page.html:33`. |
| fe-1 B-08 (pruebas) | Resuelto en parte | 58 casos `it(` en 16 archivos de prueba (sesión, interceptor, guarda, config, páginas, pipes). No se ejecutaron. |
| RF-F3 desglose y vigencia | Cumple | `items-table.html` muestra valor, plazo, tasa, descuento, comisión y neto por factura y totales, todos del backend con `currency: 'USD'`. La cuenta regresiva usa `expiresAt - createdAt` del backend desde la recepción (`quote.store.ts:21-26`), sin comparar con el reloj del navegador. |
| RF-F3/RF-F4 vencimiento | Cumple con B-05 | `quote-page.ts:30,61-64`: `QUOTE_EXPIRED`, `INVOICES_NOT_ELIGIBLE` y `NOT_FOUND` llevan a "Simular de nuevo". El backend decide. |
| RF-F4 anti doble envío | Cumple | `quote-page.ts:81` sale si `confirming()`; botón deshabilitado (`quote-page.html:28`). Misma clave `confirm:<id>` por intento, en `sessionStorage`, tras doble clic, recarga o falla de red (`:85`, `:138` del detalle limpia solo con respuesta definitiva). |
| RF-F4 error por factura | Cumple | `error-alert.html:3-9` y `correlationId` (`api-error.ts:24-31`). |
| RF-F5 sondeo | Cumple con B-04 | `negotiation-detail-page.ts:163-168`: un solo sondeo en vuelo, se reprograma al llegar la respuesta, se detiene en estados finales, al destruir y ante error. |
| RF-F5 cancelar solo en `CONFIRMED` | Cumple | `negotiation-detail-page.ts:84`: rol `SUPPLIER` y estado `CONFIRMED`. |
| RF-08/RF-09 operador | Cumple | `:85` reintentar y cerrar solo con rol `OPERATOR` y `DISBURSEMENT_FAILED`; ambos piden confirmación (`ask`, `action-confirm`). `retry` usa clave por ciclo (`:45-47`). `negotiations-page.html:51-57` destaca los fallidos. El backend decide: los guards y los botones son comodidad (`auth-guard.ts:7-10`). |
| Línea de tiempo y pago sin confirmar | Cumple | `negotiation-detail-page.html:26-31`, `timeline.html:6,15-20` (ambigüedad con texto, no solo color). |
| RN-19 solo ids | Cumple | `simulate` envía `{ invoiceIds }` (`negotiations.service.ts:20-26`); confirmar, cancelar, reintentar y cerrar van con cuerpo `null` (`:58-63`). Ningún monto, tasa, estado ni rol sale del cliente. El rol sale de la respuesta del login (`auth.service.ts:91`). |
| Token | Cumple | `sessionStorage` (`auth.service.ts:22,121`); `Authorization` solo al origen de la API y no al login (`api-interceptor.ts:33,43`). |
| Docker: Dockerfile | Cumple | Dos etapas: `node:22-alpine` con `npm ci` y `ng build --configuration production`; `nginx:1.27-alpine` sirve `dist/frontend/browser`. `.dockerignore` excluye `node_modules`, `dist`, `.git`. `HEALTHCHECK` con `wget`. Atajo de root documentado (`:22-24`). No se construyó la imagen. |
| Docker: nginx SPA | Cumple con M-01 | `try_files $uri $uri/ /index.html` (`:34`), `config.json` y `index.html` sin caché, JS/CSS con hash en caché larga. |
| Docker: `config.json` en ejecución | Cumple | `docker-entrypoint-config.sh:7-17` escribe solo `apiBaseUrl`, exige `http(s)://` y rechaza caracteres fuera de una lista; sin secretos. `public/config.json` trae el valor de desarrollo. `.gitattributes` fija LF en `.sh`, `Dockerfile` y `nginx.conf`. |
| Docker: coherencia con compose | Parcial | Nombre del argumento y de la variable coinciden con `build.args.API_BASE_URL`; puerto 80 y mapeo `${WEB_PORT:-4200}:80` coinciden; origen CORS `http://localhost:4200`. Ver B-02. |
| Accesibilidad por código | Cumple con B-03, B-05 | `label for` en login y filtro, `scope`, `caption`, `aria-busy`, enlace "Saltar al contenido", foco visible (`styles.css:21`), `lang="es"`. Contraste de la paleta: textos oscuros sobre fondo claro; no se midió. |
| 360 px por código | Cumple | `viewport` en `index.html`, `flex-wrap`, tablas con `min-width: 640px` dentro de contenedor desplazable con foco, `.actions` con `flex-wrap`. No se midió en navegador. |

## No verificado

- Compilación, pruebas (58 casos), imagen Docker y comportamiento real de nginx: no se ejecutaron por la restricción de memoria.
- Contraste medido, lectura con lector de pantalla y diseño a 360 px en navegador.
- Archivos `.css` por componente (solo se vio su existencia y tamaño en el diff).
- Coincidencia campo a campo de `core/api/models.ts` con `openapi.yaml` para los tipos nuevos de negociación (se revisaron nombres y rutas usados, no cada campo opcional).
