# REV-R3: revisión de REFAC-API y REFAC-FE

Revisor: pp-qa-security (Kiro Crew, modelo Auto). Rama `test/rev-r3` desde `origin/release` @d033758.
**Fusión local solo para probar** (no se empuja a release): `feature/backend-refac-api` @909b0ec y `feature/frontend-refac-fe` @bc74166 se fusionaron con `--no-ff` en `test/rev-r3` (sin conflictos).

## Veredicto

**Se pueden fusionar las dos ramas a release.** Sin hallazgos altos ni medios. Tres bajos.

## Pruebas ejecutadas (commit base de la fusión 33e4deb)

| Comando | Resultado |
|---|---|
| `dotnet test backend/tests/ProntoPago.AcceptanceTests` | 65 total, 63 superadas, 0 fallidas, 2 omitidas (omitidas ya en release) |
| `dotnet test backend/tests/ProntoPago.IntegrationTests` (incluye `ContractShapeTests`) | 112 de 112 |
| `ng test --watch=false` (frontend) | 25 archivos, 85 de 85 |
| `docker compose build api web`, `up -d db api web`, `run --rm seed` | build ok; seed: "La base ya tenía datos" (volumen existente); luego `POST /dev/reset` 204 |

## 1. REFAC-API (backend)

Comparado con `docs/api/openapi.yaml` y con release @d033758:

- Rutas: `GET /invoices`, `POST /negotiations/simulate`, `GET /credit` iguales (`[Route("api/v1/invoices")]`, `credit`, y `simulate` dentro de `negotiations`).
- Roles: `invoices` SUPPLIER; `simulate` SUPPLIER; `credit` SUPPLIER+OPERATOR; `negotiations` GET ambos. Probado en vivo: sin token 401 UNAUTHENTICATED, operador en `/invoices` 403 FORBIDDEN, operador en `simulate` 403.
- Idempotency-Key: sin cabecera en `simulate` responde 400 IDEMPOTENCY_KEY_REQUIRED, igual que antes.
- JSON: `PagedResponse<T>` y `ListResponse<T>` serializan `items,page,pageSize,totalItems,totalPages` e `items`; `GET /dev/treasury/payments` devuelve `{"items":[...]}`. `ContractShapeTests` pasa.
- pageSize fuera de rango: `pageSize=0` y `101` dan 400 VALIDATION_ERROR con `{"field":"pageSize","code":"OUT_OF_RANGE","message":"pageSize debe estar entre 1 y 100."}`; `page=0` da OUT_OF_RANGE en `page`. Idéntico a release @d033758 (medido arrancando release en otro puerto).
- Usings: `GlobalUsings.cs` añade `Contracts.Common`; compila sin advertencias.

### Hallazgos backend

| Id | Sev. | Dónde | Detalle | Dueño |
|---|---|---|---|---|
| R3-B1 | Baja | `backend/src/ProntoPago.Api/Controllers/NegotiationsController.cs:72-74` (`[FromQuery] PaginationQuery paging`) | Con valor no numérico (`?page=abc`) el campo y el código no cambian (`page`, `INVALID_VALUE`), pero el texto del mensaje pasó de `The value 'abc' is not valid.` a `The value 'abc' is not valid for Page.` (mensaje por defecto de MVC al enlazar una propiedad). El contrato no fija el texto. | pp-backend-engineer (opcional) |
| R3-B2 | Info | `backend/src/ProntoPago.Api/Contracts/Common/PaginationQuery.cs:3` | El comentario dice que el caso de uso valida el rango; es correcto (`NegotiationService`). Sin acción. | n/a |

## 2. REFAC-FE (frontend)

Estándares (`coding-standards.md`):

- Los 8 componentes nuevos (`invoice-table`, `login-form`, `negotiation-actions`, `negotiation-summary`, `negotiations-filter`, `negotiations-table`, `quote-actions`, `quote-header`) tienen `.ts/.html/.css/.spec.ts` separados, `templateUrl`/`styleUrl`, `OnPush`, `input()`/`output()`, standalone. No hay `template:` ni `styles:` en línea ni `HttpClient` en componentes (búsqueda por texto sin resultados).
- Pipe `amountOrText` (`frontend/src/app/shared/pipes/amount-or-text-pipe.ts`): solo da formato con `CurrencyPipe` USD o devuelve el texto de reserva. No calcula ni redondea.
- Accesibilidad: cada casilla tiene `label` oculto asociado; login con `label for`; filtro con `label`; tablas con `caption`, `scope`; región desplazable con `tabindex="0"` y `aria-label`; las regiones `aria-live="polite"` siguen en las páginas; `action-confirm` mantiene foco al título y devuelve el foco al cerrar. El foco visible se comprobó (outline `solid`).
- Los dos ternarios: `action-confirm.html:7` (`busy() ? 'Enviando…' : confirmLabel()`) y `quote-page.html:22` (`canRetry() ? 'Reintentar' : null`) solo eligen texto o una etiqueta; no calculan dinero. Aceptables.

### Hallazgos frontend

| Id | Sev. | Dónde | Detalle | Dueño |
|---|---|---|---|---|
| R3-F1 | Baja | `frontend/src/app/features/negotiations/components/quote-actions/quote-actions.ts:25` | Cambio de comportamiento: el texto del botón mientras confirma pasó de `Confirmando…` a `Confirmando.` (release `quote-page.html`). Probablemente un error al copiar. | pp-frontend-engineer |
| R3-F2 | Baja | `frontend/src/app/features/negotiations/components/negotiation-actions/negotiation-actions.ts:4` | El componente importa el tipo `NegotiationAction` desde `pages/negotiation-detail-page/`; un componente depende de una página. Mejor mover el tipo a `components/` o `core/`. | pp-frontend-engineer |
| R3-F3 | Info | `quote-page.html:22`, `action-confirm.html:7` | Ternarios de texto; se podrían pasar a `computed()` por uniformidad. Sin riesgo. | pp-frontend-engineer (opcional) |

## 3. Recorrido en Docker (Chrome headless con playwright-core, 1280 px y 360 px)

Estado: reloj `Frozen` 2026-03-02, Development, hooks activos, `.env` local (ignorado por git). Usuarios del Anexo A.

| Paso | Resultado |
|---|---|
| Login (3 usuarios) | Ok; proveedor entra a `/invoices`, operador a `/credit`. Etiquetas Usuario y Contraseña. |
| Facturas proveedor1 | 11 filas; elegibles con casilla, no elegibles deshabilitadas con motivo del backend. |
| Simular INV-001 | Cotización: plazo 45, tasa 10,50 %, descuento 131,25, comisión 50,00, neto 9.818,75 (vector Anexo B). Cuenta regresiva 15:00. |
| Confirmar | "Negociación confirmada. El desembolso sigue en curso." |
| Detalle | Estado Desembolsada, referencia de pago `PAY-...`, 7 eventos en la línea de tiempo (cupo reservado y utilizado). |
| Lista y filtro | 1 fila; filtro DISBURSED 1 fila. |
| proveedor2 | 2 facturas propias. |
| Operador | Cupo, lista y detalle cargan. |
| 360 px | Sin desbordamiento horizontal (scrollWidth 360). |
| Estilos | Capturas revisadas (cotización, facturas, detalle operador): estilos aplicados. |
| Consola y red | 0 errores y 0 advertencias de consola, 0 respuestas HTTP >= 400 durante el recorrido. |

Al final: `docker compose down` (volumen `prontopago_prontopago-pgdata` conservado) y `dotnet build-server shutdown`.

## No verificado

Botones cancelar, reintentar y cerrar (`action-confirm`) en el navegador (cubiertos por pruebas de componente); lector de pantalla real; modos de tesorería con falla.
