# REV-UI-V2B: re-verificación de `feature/frontend-fix-ui-v2` (485b1c8)

**Veredicto: aprobada. Sin hallazgos altos ni medios.** Se puede fusionar en `release`. Los seis hallazgos de REV-UI-V2 (R-01 a R-06) quedan cerrados. Hay 2 observaciones bajas. No se fusionó nada.

Rama revisada: 6 commits sobre `c78fed7` (`8443288`, `82b4f97`, `83fc003`, `fef5141`, `f8d400f`, `485b1c8`); 7 archivos, solo `frontend/` y una nota de IA.

## Pruebas ejecutadas

| Prueba | Método | Resultado |
|---|---|---|
| Pruebas del frontend | `ng test --watch=false` en `frontend/` @485b1c8 | 30 archivos, **96 de 96 pasan** (se cambió una prueba del interceptor por otra) |
| Build | `docker build` de `web` (hace `ng build`) | Correcto |
| Recorrido visual | Chrome headless, compose `prontopago-rev` (puertos 14200/15080/15432, reloj `Frozen`), `walk.mjs` a 1280 y 360 px | login, facturas, cotización, confirmación, negociaciones, detalle, operador (negociaciones, detalle, cupo). Capturas en `docs/reviews/rev-ui-v2b/` |
| Foco | `focus-strip.mjs` + captura | Ver R-04 |
| Limpieza | `docker compose -p prontopago-rev down -v`, imagen y archivos temporales borrados | Los contenedores `prontopago-*` del usuario siguen intactos |

## Hallazgos previos

| Id | Resultado | Evidencia |
|---|---|---|
| R-01 Neto entero | **Cerrado.** El resumen baja bajo la tabla hasta 1500 px. A 1280 px la tabla mide 935 px, sin desplazamiento horizontal (scroll = client = 935) y el borde derecho de «Neto» queda en 1232 de 1280 | `d1280-04b-cotizacion-completa.png`, `recorrido-1280.log.txt` |
| R-01 a 360 px | Las filas pasan a tarjetas y caben (334 px, sin desbordar) | `m360-04b-cotizacion-completa.png` |
| R-02 Etiquetas en totales móviles | **Cerrado.** «Totales» muestra Valor, Descuento, Comisión y Neto con su etiqueta | `m360-10b-operador-detalle-completo.png` (12.500,50 / 150,00 / 62,50 / 12.288,00) |
| R-03 Textos de portada | **Cerrado.** «Reciba el dinero antes del vencimiento» y «Cupo disponible a la vista» | `d1280-01-login.png`, texto en el log |
| R-04 Anillo de foco | **Cerrado.** `outline 3px #b35c00` más `box-shadow 0 0 0 2px #fff` en `:focus-visible`. Sobre la tarjeta verde el anillo naranja queda contra un aro blanco (4,7:1) y se ve claro en el botón «Simular» | `d1280-11-foco-simular-strip.png` |
| R-05 BOM | **Cerrado.** `index.html` empieza con `<!d` (3C 21 64), sin `EF BB BF` | lectura de bytes |
| R-06 401 al cerrar sesión | **Cerrado.** Tras «Cerrar sesión» no hay respuestas HTTP 4xx en la red ni en la consola, a 1280 ni a 360 px. El único 4xx del recorrido es el 409 de cupo esperado (ver observaciones) | `recorrido-*.log.txt` |

## Corte del interceptor (R-06)

`api-interceptor.ts`: una petición al origen de la API sin token y que no sea el login termina en un `HttpErrorResponse` 401 local, sin salir a la red y sin llamar a `logout()`.

- **Rutas públicas:** `git grep` en `frontend/src` (sin specs) muestra solo `HttpClient` en `auth.service` (login), `credit.service` (`/api/v1/credit`), `invoices.service` (`/api/v1/invoices`) y los servicios de negociaciones, todos con token. No hay llamada a `/health` ni a otra ruta pública. `config.json` se lee con `fetch`, que no pasa por el interceptor.
- **Login:** funciona (ambos roles, redirección a `/invoices` y `/credit`). Sigue excluido del corte y sin `Idempotency-Key`.
- **Recarga con sesión:** `Page.navigate` a `/negotiations` y `/credit` con la sesión activa cargó los datos. `AuthService` restaura la sesión de `sessionStorage` en el constructor, antes de cualquier petición.
- **Expiración:** `token()` devuelve `null` si venció; la petición se corta y el temporizador `armExpiry` ya cierra la sesión. Un 401 real con token sigue llamando a `logout()` (prueba existente `…401…`). No se esperó un vencimiento real en el recorrido; se cubre por código y por las pruebas.
- **Prueba:** `Get_SinSesion_NoEnviaLaPeticion` (nueva) comprueba `expectNone`, estado 401 y que `logout` no se llama. Se eliminó `SinSesion_NoAgregaAuthorization`, que ya no aplica.

## No se perdió nada

UI-01 a UI-07 y el rediseño siguen: desglose por tarjetas a 360 px, detalle con una sola lectura de «Estado», barras fijas sin tapar contenido, fuente Manrope (`document.fonts.check` = true), `viewport-fit=cover`, menú lateral, miga, pasos, tarjeta verde, insignias. Sin desborde horizontal en ninguna vista (`overflow-x=0`). Cifras del Anexo B exactas a 360 px: INV-001 131,25 / 50,00 / 9.818,75 e INV-002 18,75 / 12,50 / 2.469,25. Orígenes de red: solo `localhost:14200` y la API. Sin `template:`/`styles:` en línea; CSP y dependencias sin cambios.

## Hallazgos

### Altos y medios
Ninguno.

### Bajos (observaciones)

- **V2B-01. Cualquier llamada nueva al origen de la API sin token se corta.** Hoy nadie llama a una ruta pública. Si se agrega una (por ejemplo `/health` desde el frontend), el interceptor la bloqueará con un 401 local. Conviene un comentario o una lista de rutas públicas entonces. Sin acción ahora.
- **V2B-02. Con el cierre de 1500 px el resumen queda debajo de la tabla también en pantallas anchas.** Es la solución pedida y el Neto se ve entero; en monitores muy anchos queda espacio libre a la derecha. Solo estética.

## Observaciones

- A 360 px el proveedor 1 (cotización de 12.500,50 con disponible 12.500,00) recibe 409 «El cupo disponible no alcanza» al confirmar. Es correcto (RN-12), y el recorrido móvil del proveedor no llegó al detalle propio; el detalle a 360 px se verificó con la vista del operador (misma pantalla).
- A 1280 px se usó el proveedor 2 (cotización 37.500,00, desembolsada) y a 360 px el proveedor 1.

## No verificado

Safari, Firefox, iPhone real, lector de pantalla, zoom al 200 %, vencimiento real de la sesión en el navegador.

## Evidencia

Capturas, bitácoras `recorrido-*.log.txt` y guiones `walk.mjs` y `focus-strip.mjs` en `docs/reviews/rev-ui-v2b/`. Los guiones reciben la clave de la semilla por argumento y no la guardan.
