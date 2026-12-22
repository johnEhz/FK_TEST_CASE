# REV-MR: multi-rol, ingreso, listas e INVOICE_PAST_DUE

Rama `test/rev-mr` (base `origin/release` ef38fbb). Fusionadas con `--no-ff`, sin conflictos: `feature/backend-invoice-list` (5898fb1), `feature/frontend-lists` (4de5c54), `docs/mr-ba2` (894c9e6).

## Veredicto

**Aprobado para fusionar en `release`, con una condicion media (M-01, solo visual).** No hay hallazgos altos. El backend cumple ADR-021, ADR-022 y ADR-023; AC-125..AC-128 tienen pruebas de aceptacion.

## Pruebas (en serie, con 2,5 GB libres o mas)

| Comando | Resultado |
|---|---|
| `dotnet test backend/tests/ProntoPago.AcceptanceTests` | 83 correctas, 0 fallidas, 2 omitidas (Es07 y Restart, ya omitidas antes, motivo en el atributo) |
| `dotnet test backend/tests/ProntoPago.IntegrationTests` | 161 correctas, 0 fallidas |
| `dotnet test backend/tests/ProntoPago.UnitTests` | 91 correctas, 0 fallidas |
| `ng test --watch=false` (frontend) | 41 archivos, 153 correctas |

Al final no quedaba ningun contenedor Testcontainers (solo los de la app del usuario, intactos). `dotnet build` de las pruebas sin errores.

Antes del ajuste fallaban 5 pruebas de `FoundationTests`; ahora pasan sin debilitar ninguna asercion: se cambio lo que el contrato movio (4 usuarios, `activeRole`, `roles`, y `role` ya es una propiedad valida del ingreso, asi que el caso de "propiedad extra" usa `roles`).

## Cambios de mis pruebas

- `FoundationTests`: 4 usuarios, 5 filas en `user_roles`, `activeRole` y `roles` en el ingreso.
- `Support.cs`: `LoginAsync(email, role)` y `AcceptanceApp.Mixed`.
- Nuevo `MultiRoleScenarioTests` (AC-125..AC-128): rol por defecto SUPPLIER, rol pedido, rol no asignado 403 `ROLE_NOT_ASSIGNED` sin token, clave mala con rol ajeno 401, rol desconocido 400, switch-role sin `Idempotency-Key` con token nuevo y token viejo sin cambio, mixto proveedor no ve S-002 (404 igual que inexistente) ni rutas de operador, mixto operador ve todo y recibe 403 en rutas de proveedor, cuerpo con `supplierId` rechazado.
- Nuevo `InvoiceListScenarioTests`: barrido de cada dia habil de 2026-03-02 a 2026-06-30 que compara el filtro `eligible` (SQL) con una regla RN-08 escrita aparte en la prueba (AVAILABLE, plazo 10..120, valor >= 100,00). Cubre plazos 9, 10, 120, 121 y negativos, monto 99,99 y 100,00 y estado RESERVED. Tambien: RESERVED con `IN_ACTIVE_NEGOTIATION`, `INVOICE_PAST_DUE` el viernes 2026-03-13 (y simular una vencida da 422), y paginacion sin perdida ni repetidos.
- `docs/requests/00-setup.http` (lista paginada) y nuevo `13-multirol-listas.http`.

## Revision de codigo

**ADR-021.** Un rol activo por token (`role` y `supplier_id` solo con SUPPLIER). Los roles se leen de la base en `switch-role`, no del token. `ROLE_NOT_ASSIGNED` se evalua despues de verificar la clave. `switch-role` y `login` quedan fuera del middleware de idempotencia; el resto de escrituras no. `demo-users` solo existe con Development y `Dev:EnableHooks` (probado en `MultiRoleTests`). El token anterior sigue valido tras cambiar de rol: es lo que pide AC-127.

**ADR-022.** Proveedor del token filtra primero en la base; el conteo y la pagina salen de la misma consulta; orden estable por vencimiento e id. El filtro SQL y `Eligibility.Evaluate` coinciden (barrido arriba). Parametros invalidos dan 400 con el campo.

**ADR-023.** `INVOICE_PAST_DUE` reemplaza a `TERM_TOO_SHORT` cuando el plazo es negativo; sigue no elegible.

**Frontend.** Sin `template:` ni `styles:` en linea (solo el anfitrion de `tooltip.spec.ts`). Sin calculo de dinero ni de elegibilidad (solo `Number()` para paginas y porcentaje). `package.json`, lock, `nginx.conf` e `index.html` sin cambios, asi que CSP y dependencias igual. La sesion sigue en `sessionStorage`; `switchRole` limpia claves de idempotencia y cotizacion. El interceptor no pone `Idempotency-Key` en login ni switch-role. `select-field` es combobox con teclado completo, `aria-activedescendant` y escribir para buscar; `skeleton` es decorativo y la pagina anuncia el estado con `aria-live` y `aria-busy`.

## Hallazgos

| Id | Sev. | Hallazgo |
|---|---|---|
| M-01 | Media | Ingreso a 1280x800 con un usuario de dos roles: la tarjeta blanca no crece y el boton "Ingresar" queda fuera de ella, sobre el fondo verde (`1280-02-login-mixto-selector.png`). Es de presentacion, pero es el primer paso de la demo. Dejar que la tarjeta crezca (alto minimo en vez de fijo). |
| L-01 | Baja | Tooltip: con el raton encima el panel ya esta abierto por hover o foco, y un clic lo cierra (`aria-expanded=false` tras el clic). En tactil, `focus` abre y el clic cierra. Ignorar el clic si el panel se abrio hace instantes, o abrir solo por clic en tactil. |
| L-02 | Baja | El panel del tooltip tapa la etiqueta "Por pagina" (`1280-06-tooltip-hover.png`). |
| L-03 | Baja | `select-field` pone `aria-controls` apuntando a una lista que no existe mientras esta cerrado. |
| L-04 | Baja | No ejecute `run-es.ps1` ni la coleccion `.http` contra la API en vivo; las pruebas de aceptacion cubren lo mismo con el contrato nuevo. |
| L-05 | Baja | A 360 px solo capture login, facturas, selector y tooltip. El script no encontro el selector de rol (el menu lateral esta plegado), asi que "cambio a Operador" y Negociaciones a 360 px no tienen captura. Si hay captura a 1280 px de ambos. |

## Recorrido (compose `prontopago-rev`, puertos 55080/54200/55432, `CLOCK_MODE=Frozen`, Development con hooks)

Capturas en `docs/reviews/rev-mr/`: `1280-01..08` y `360-01..06b`. Vi: login con 4 cuentas e insignias de rol y "Entrar como"; mixto entra como Proveedor (11 facturas, S-001) y cambia a Operador con el selector "Rol" (llega a Cupo; Negociaciones muestra las 24 negociaciones creadas, 2 paginas); facturas con "Filtrar por estado", "Solo elegibles", insignias (Elegible, No elegible, Bloqueada, Negociada), pagina 2 de 2 con tamano 10 y tooltip "El plazo es mayor a 120 dias". Bajado con `docker compose -p prontopago-rev down -v`; imagenes `prontopago-rev-*` borradas. No toque la app del usuario ni sus imagenes (use nombres de imagen distintos).

No verificado: filtro de estado en Negociaciones con captura, y contraste AA medido.