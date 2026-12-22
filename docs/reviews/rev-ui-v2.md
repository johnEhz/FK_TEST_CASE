# REV-UI-V2: revisión de `feature/frontend-ui-v2` (c78fed7)

**Veredicto: aprobada con condiciones. Sin hallazgos altos.** Se puede fusionar en `release`. Hay 1 medio (columna Neto cortada a 1280 px en la cotización) y 5 bajos, que conviene corregir en un ítem `FIX-UI-V2`.

Rama revisada: 5 commits sobre `feature/frontend-fix-ui-01` (f7ed7d6), 18 archivos, solo `frontend/`. Revisión en `test/rev-ui-v2`. No se fusionó nada.

## Pruebas ejecutadas

| Prueba | Comando / método | Resultado |
|---|---|---|
| Pruebas del frontend | `ng test --watch=false` en `frontend/` @c78fed7 | 30 archivos, **96 de 96 pasan** (antes 92; +4 en `app.spec` y `route-title-pipe.spec`) |
| `ng build` | Lo hace el `docker build` de `web` en compose | Correcto (la imagen se construyó y sirvió con 200) |
| Recorrido visual | Chrome headless + CDP, compose `prontopago-rev` (puertos 14200/15080/15432, reloj `Frozen`), `walk.mjs` | 1280 y 360 px: login, facturas, cotización, confirmación, negociaciones, detalle, operador (negociaciones, detalle, cupo). 40 capturas en `docs/reviews/rev-ui-v2/` |
| Cifras | Leídas del texto de la página | Anexo B exacto: INV-001 131,25 / 50,00 / 9.818,75; INV-002 18,75 / 12,50 / 2.469,25 |
| Contraste | Cálculo con las fórmulas WCAG sobre los tokens del CSS | Ver tabla de contraste |
| Limpieza | `docker compose -p prontopago-rev down -v` | Hecho. Los contenedores `prontopago-*` del usuario no se tocaron |

## Lista de comprobación pedida

| Punto | Resultado | Evidencia |
|---|---|---|
| No inventa datos ni tendencias | Cumple | Sin gráficos, variaciones, búsqueda ni tarjetas de relleno de las referencias. Saludo genérico «Hola, proveedor/operador» (no hay nombre en el token). Todas las cifras vienen del backend |
| No calcula dinero | Cumple | Los archivos nuevos (`icon`, `route-title-pipe`, `app`, `login`) no tienen aritmética. Valores del recorrido iguales a la API |
| Sin `template:` / `styles:` en línea | Cumple | `git grep` sin resultados; `icon` usa `templateUrl` y `styleUrl` |
| Sin dependencias ni CDN | Cumple | `package.json` y lock sin cambios. Orígenes de red en el recorrido: solo `localhost:14200` y la API. Íconos SVG propios |
| CSP igual | Cumple | `nginx.conf` sin cambios; cabecera servida idéntica (`default-src 'self'`, `script-src 'self'`, `connect-src 'self' <api>`, `frame-ancestors 'none'`) |
| Rutas y servicios sin cambio | Cumple | Ningún `*.routes.ts`, `*.service.ts` ni `core/` en el diff. Operador en `/invoices` redirige a `/credit` |
| Contraste AA | Cumple con una excepción (R-04) | Tabla de contraste |
| Foco visible | Cumple, con matiz (R-04) | Anillo `3px solid #b35c00` en todos los controles del Tab, incluidos menú, pestañas y botón de salida |
| Arreglos UI-01..06 siguen | Cumple | UI-01 desglose por factura en tarjetas a 360 px (`m360-04b`); UI-02/03 detalle con una sola lectura «Estado:» y cabecera Valor alineada (`m360-10b`); UI-05 contenido sobre las barras fijas (`m360-02c`); UI-06 `document.fonts.check('16px Manrope')` = true |
| UI-07 `viewport-fit=cover` | Cerrado | `index.html` lo trae |
| Estructura | Cumple | `Icon` y `RouteTitlePipe` con un tipo por archivo; sin `OnPush` faltante en `Icon`; componentes con `templateUrl` |

### Contraste (calculado)

| Par | Relación |
|---|---|
| Texto `#12261f` sobre `#f6f8f7` | 14,9:1 |
| Secundario `#52675f` sobre blanco / sobre `#f6f8f7` | 6,1:1 / 5,7:1 |
| Blanco sobre `#0e5a43` / `#0b3d2e` | 8,2:1 / 12,2:1 |
| Esmeralda de texto `#0b7a5c` sobre blanco / `#f6f8f7` | 5,3:1 / 5,0:1 |
| Ámbar `#7a4b00` sobre `#fff4e0`; error `#8a1c1c` sobre `#fdecec` | 6,8:1; 8,1:1 |
| Borde de control `#6f857e` sobre blanco / `#f3f6f5` | 3,9:1 / 3,6:1 |
| Foco `#b35c00` sobre blanco / `#f6f8f7` | 4,7:1 / 4,4:1 |
| Foco `#b35c00` sobre la tarjeta verde de cupo | 1,1 a 2,1:1 (ver R-04) |

Las cifras del comentario del CSS son algo más bajas que las medidas; son correctas como mínimos.

## Hallazgos

### Altos
Ninguno.

### Medios

**R-01. A 1280 px la tabla de la cotización corta la columna Neto.** En `/quote` la tabla (mín. 560 px) queda en la columna izquierda junto al resumen y la barra de desplazamiento horizontal oculta «Neto» y parte de «Comisión» (`d1280-04b-cotizacion-completa.png`). El neto es lo que el proveedor recibe por factura; el total «Recibes» sí se ve. La causa es el diseño de dos columnas con el menú lateral de 264 px. No hay pérdida de datos ni de seguridad, pero es un paso atrás respecto de ver el desglose completo. Sugerencia: poner el resumen debajo de la tabla hasta un ancho mayor, o reducir el mínimo de la tabla. Dueño: frontend.

### Bajos

- **R-02. Totales sin etiqueta en el detalle a 360 px.** En «Totales» salen cuatro importes en columna sin decir cuál es descuento, comisión o neto (`m360-10b-operador-detalle-completo.png`). El archivo no cambió en esta rama, así que ya existía; el rediseño no lo corrigió.
- **R-03. Textos de la portada que prometen más que el sistema.** «Cupo del pagador en tiempo real» (el cupo se lee al cargar y con «Actualizar») y «Reciba el dinero hoy» (la fecha valor puede ser el siguiente día hábil y el desembolso es asíncrono). Sugerencia: «Vea el cupo disponible antes de simular» y «Reciba el dinero antes del vencimiento».
- **R-04. Foco con poco contraste sobre la tarjeta verde.** El botón «Simular» (blanco) en la tarjeta verde recibe el anillo `#b35c00`, que contra el verde mide entre 1,1 y 2,1:1, menos de 3:1 (1.4.11). Se ve (`d1280-11-foco-simular-strip.png`), pero poco. Sugerencia: anillo blanco o `outline-offset` con un segundo anillo claro dentro de `.strip`.
- **R-05. `index.html` ahora empieza con BOM** (`EF BB BF`; antes no). Inofensivo para el navegador, pero ya hubo hallazgos de BOM en BE-2. Sugerencia: guardar sin BOM. Varios archivos del diff terminan sin salto de línea final.
- **R-06. Error 401 en consola al cerrar sesión.** Al salir desde la lista de negociaciones queda una petición `GET /api/v1/negotiations` que responde 401 (`recorrido-*.log.txt`). No se vio en la interfaz. No se comprobó si ya existía antes de esta rama.

## Observaciones

- En el recorrido a 360 px el proveedor 1 (cotización de 12.500,50 con disponible 12.500,00) recibió 409 «El cupo disponible no alcanza» al confirmar. Es el comportamiento correcto (RN-12) y sirvió para ver el estado de error con identificador de correlación en la interfaz nueva (`m360-06-detalle-arriba.png`, que en realidad muestra la cotización con el error).
- Comparación con las referencias: se tomó el login dividido, el menú lateral, la miga y el saludo, la tarjeta verde, las insignias con punto y las pestañas móviles. Se dejó fuera, con razón, todo lo que necesita datos que el backend no da (gráficos, variaciones porcentuales, tarjeta VISA, metas de ahorro, búsqueda, notificaciones).
- A 360 px la portada del login muestra solo título y subtítulo, sin la lista de beneficios. Es una decisión de diseño aceptable.
- Pestañas móviles y barra de acción: a 360 px, la barra de acción (68 px) y las pestañas (65 px) no se tapan entre sí ni tapan el final de la lista.

## No verificado

Safari y Firefox; iPhone real (safe-area y `viewport-fit=cover` solo por código); lector de pantalla; zoom al 200 %; el foco del menú lateral con teclado en navegadores distintos de Chrome; `ng build` por separado (solo el de Docker); el detalle del proveedor a 1280 px con una negociación en estado fallido.

## Evidencia

Capturas y bitácoras en `docs/reviews/rev-ui-v2/` (`d1280-*`, `m360-*`, `recorrido-*.log.txt`, `walk.mjs`, `focus-strip.mjs`). Los guiones reciben la clave de la semilla como argumento y no la guardan.
