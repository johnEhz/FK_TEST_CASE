# Revisión REV-FE-1: frontend base

- Objeto: `feature/frontend-fe-1` @ `7ae2313` (`git diff origin/release...7ae2313 -- frontend`, 36 archivos).
- Revisor: `pp-qa-security` (autor distinto: `pp-frontend-engineer`). Revisión estática: no se ejecutó `npm install`, `ng build` ni `ng test`.
- Fecha: 2026-12-21. Estándares: `.kiro/steering/coding-standards.md`; contrato: `docs/api/openapi.yaml` y `errors.md`; RF-F1, RF-F2, RF-F6, SUP-10.

## Veredicto

**APROBADO CON CONDICIONES.** Sin hallazgos altos ni bloqueantes. El frontend no calcula dinero, no envía montos ni roles, los tipos coinciden con el contrato y SUP-10 se respeta. Hay 2 hallazgos medios que conviene resolver antes de que FE-2 añada escrituras (M-01 clave de idempotencia opcional, M-02 caducidad del token ignorada) y 8 bajos.

## Hallazgos

### Medios

**M-01. La clave de idempotencia por intento es opcional; sin ella cada reintento usa una clave nueva.**
- `api.interceptor.ts:13,33-36`: si la solicitud no lleva `IDEMPOTENCY_INTENT`, se genera `crypto.randomUUID()` por solicitud.
- Efecto: una confirmación (FE-2) que olvide el contexto, o un doble clic/reintento por red, envía claves distintas y rompe RN-18/RF-F4 (el backend la trataría como solicitud nueva). Hoy no hay escrituras salvo el ingreso, así que no se manifiesta. La prueba `Post_SinIntento_AgregaClaveNuevaEnCadaEscritura` fija ese comportamiento como correcto.
- Recomendación: exigir el intento en toda escritura distinta del ingreso (lanzar error de desarrollo si falta) o que `ApiService` reciba el intento como parámetro obligatorio. `IdempotencyKeyStore.clear(intent)` (`idempotency-key.store.ts:21`) hoy no tiene llamadores: FE-2 debe llamarlo al terminar el intento (éxito o error definitivo), y probar que no se reutiliza una clave con otro contenido.

**M-02. `expiresAt` de la sesión no se usa.**
- `auth.service.ts:26,69-76` restaura la sesión de `sessionStorage` sin comprobar `expiresAt`; `authGuard` (`auth.guard.ts:15`) solo mira que exista.
- Efecto: tras una recarga con token vencido el usuario ve la pantalla como autenticado y falla en la primera llamada; se recupera por el 401 (`api.interceptor.ts:41`), así que no hay riesgo de seguridad (el backend decide), pero la experiencia es confusa y una escritura podría gastar una clave.
- Recomendación: en `readStored()` y en `isAuthenticated` descartar la sesión si `Date.parse(expiresAt) <= Date.now()`.

### Bajos

**B-01. Prefijo de URL del interceptor.** `api.interceptor.ts:20` usa `req.url.startsWith(base)`. `http://localhost:5080.otro.dominio` también coincide y recibiría el `Authorization`. Mitigación: comparar con `base + '/'` o con `new URL(...).origin`. Hoy solo se llama a rutas fijas de `ApiService`, así que no es explotable.

**B-02. URL de la API fija en código.** `api-config.ts:6` (`http://localhost:5080`). Sin `environment` ni configuración por despliegue. Aceptable para la prueba; documentarlo en el README.

**B-03. `.npmrc` con `legacy-peer-deps=true`.** `frontend/.npmrc:1`. Oculta conflictos de dependencias entre pares. Con Angular 21 y las versiones del `package.json` probablemente no hace falta; probar `npm ci` sin él.

**B-04. Detalle de error por campo y por factura no se muestra.** `error-alert.ts:11-14` solo pinta `message` y `correlationId`. `ApiErrorBody.fields` e `invoices` (`models.ts:47-48`) no se muestran. Para FE-2 (motivo por factura en RN-09) hará falta. `role="alert"` dentro de un `div aria-live="polite"` (`login.ts:35`, `credit-page.ts:20`) puede anunciar dos veces; basta uno de los dos.

**B-05. Región `aria-live` envuelve la tabla completa.** `invoices-page.ts:44` y `credit-page.ts:20`. Un lector de pantalla puede leer toda la tabla en cada recarga. Mejor una línea de estado ("12 facturas cargadas") dentro de `aria-live`.

**B-06. Orden de encabezados y foco al navegar.** En `invoices-page.ts:31` el `h2` "Cupo" va antes del `h1` "Facturas"; `credit-panel.ts:28` pone un `h3` bajo un `h1`. `app.html:18` define `main tabindex="-1"` pero nada le da foco tras el cambio de ruta.

**B-07. Contenedor de tabla con desplazamiento sin foco por teclado.** `styles.css:51-52` (`.table-wrap` con `overflow-x:auto`, tabla `min-width: 640px`): a 360 px se desplaza, pero sin `tabindex="0"` y `role="region"` con nombre, quien navega con teclado no puede desplazarla.

**B-08. Cobertura de pruebas.** Hay 14 pruebas (interceptor 7, guardas 5, lista de facturas 2) y la de la página de facturas solo cubre dos casos. Faltan: límite de 50 selecciones (`invoices-page.ts:12,118,153`), cierre de sesión que limpia `pp.session` y `pp.idem.*` (`auth.service.ts:52-56`, `idempotency-key.store.ts:25`), estados de carga, error y vacío, y la vista del operador. No se ejecutaron.

## Verificación

| Punto | Resultado | Evidencia |
|---|---|---|
| El frontend no calcula dinero | Cumple | Sin sumas, redondeos ni tasas en `src/app`. Los montos son `string` (`models.ts:4-5`) y solo pasan por `currency: 'USD'` (`invoices-page.ts:83`, `credit-panel.ts:18-51`). El pipe convierte a número solo para mostrar; no hay `parseFloat`, `Number()` ni aritmética. |
| Solo identificadores (RN-19) | Cumple por ahora | `ApiService` (`api.service.ts:14-24`) solo envía `email`/`password` y GET sin cuerpo. La selección guarda ids (`invoices-page.ts:116`). Aún no hay simulación: confirmar en FE-2. |
| Interceptor | Cumple con M-01 | `Authorization` (`:29-30`), `X-Correlation-Id` (`:27`), `Idempotency-Key` solo en `POST/PUT/PATCH/DELETE` y no en el ingreso (`:33`, SUP-11); clave por intento conservada en `sessionStorage` (`idempotency-key.store.ts:12-19`); URL ajena sin cabeceras (prueba `UrlAjena_NoAgregaCabeceras`). |
| Token y cierre de sesión | Cumple | `sessionStorage`, nunca `localStorage` (`auth.service.ts:18,64`). `logout()` borra la sesión, las claves de idempotencia y navega a `/login` (`:52-56`); un 401 con token también lo dispara. El rol sale de la respuesta del backend (`:42`), no del cliente. |
| Tipos iguales al contrato | Cumple | `core/api/models.ts` contra `openapi.yaml`: `ErrorCode` (12 códigos), `Error`, `LoginRequest/Response`, `Invoice`, `InvoiceList`, `InvoiceReason`, `PayerCredit`, `SupplierCredit`, `SupplierCreditView`, `OperatorCreditView` coinciden en nombres, opcionalidad y nulabilidad. Rutas `/api/v1/auth/login`, `/api/v1/invoices`, `/api/v1/credit` existen en el contrato. Sin campos inventados. |
| SUP-10 / RF-F6 | Cumple | El proveedor ve límite y disponible del pagador y su límite, reservado, utilizado y disponible (`credit-panel.ts:16-26`); no se muestra reservado/utilizado del pagador. El operador ve el pagador completo y todos los proveedores (`:27-57`). Cupo visible en la lista de facturas (`invoices-page.ts:30-37`) y se refresca con "Actualizar". |
| RF-F2 | Cumple | No elegibles muestran el motivo del backend y la casilla queda deshabilitada (`invoices-page.ts:77,91-95`); máximo 50 (`:12,118,153`); tras recargar se conserva solo lo elegible (`:131-133`). |
| RF-F1 | Cumple | Ingreso con los 3 usuarios del Anexo A (`login.ts:48-52`), sin contraseña en código; `guestGuard`/`authGuard` solo como comodidad (`auth.guard.ts:8-9`). Una lista de usuarios fija es solo para desarrollo. |
| Accesibilidad | Cumple, con B-04..B-07 | `label for` en ingreso (`login.ts:19,27`) y etiqueta oculta por casilla (`invoices-page.ts:80`), `caption`, `scope`, enlace "Saltar al contenido", foco visible (`styles.css:21`), `aria-live`, `lang="es"`, botones deshabilitados durante la carga. |
| 360 px | Cumple | `meta viewport`, `flex-wrap`, rejilla `auto-fit`, tabla con desplazamiento horizontal (ver B-07). No se midió en navegador. |
| Estados carga, error, vacío | Cumple | `invoices-page.ts:45-51` (carga, error con `correlationId` vía `error-alert.ts:12-14`, vacío); `credit-page.ts:21-29`. |
| `package.json` | Cumple | Dependencias: Angular 21.2 (`common, compiler, core, forms, platform-browser, router`), `rxjs`, `tslib`; dev: `@angular/build`, `cli`, `compiler-cli`, `jsdom`, `prettier`, `typescript`, `vitest`. Sin paquetes raros ni secretos; 571 `resolved` del lockfile, todos `registry.npmjs.org`. Ver B-03. |

## No verificado

- `npm ci`, `ng build`, `ng test`: no se ejecutaron (memoria). No hay evidencia de que compile ni de que las 14 pruebas pasen; el autor debe aportarla.
- Contraste AA real y desbordamiento a 360 px: solo lectura del CSS, sin navegador.
- Que el backend exponga `X-Correlation-Id` por CORS (`Access-Control-Expose-Headers`): el frontend cae al `correlationId` del cuerpo (`api-error.ts:29`), así que no depende de ello.
- Flujos de simulación y confirmación (FE-2): fuera de este ítem.
