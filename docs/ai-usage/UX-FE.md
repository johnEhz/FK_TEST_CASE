# UX-FE: mejoras de interfaz (ADR-024)

- **Herramienta y modelo:** Kiro Crew, agente `pp-frontend-engineer`; modelo seleccionado dinámicamente por el servidor (Auto).
- **Rama:** `feature/frontend-ux`, desde `origin/feature/frontend-fix-n2` (b644544).

## Prompt recibido (anonimizado)

Tarea UX-FE en el worktree del frontend, solo `frontend/**` y este borrador. Contrato: ADR-024 y `docs/api/openapi.yaml` de `origin/docs/ux-arch` (e22d6fe); el backend ya lo implementa en `origin/feature/backend-ux`. Pedidos: (1) tamaños coherentes y objetivo táctil de 40 px o más; (2) paginador arriba de la tabla en Facturas y Negociaciones; (3) SweetAlert2 con versión fija, solo desde un servicio en `core/ui/`, para confirmar antes de simular y de confirmar (tasa y `creditImpact` en solo lectura) y para avisos con `correlationId`; (4) login por correo, casilla "Recordar mi correo" en `pp.email`, elección de rol en ventana, 429 con `Retry-After`; (5) insignia con `displayStatus` y filtro `status`; (6) línea de tiempo compacta; (7) tema claro y oscuro con `pp.theme`; (8) hallazgo R-01 del tooltip. Reglas: el frontend no calcula dinero ni envía montos, tasas ni estados; CSP sin cambios.

## Resultado

- Tema: variables CSS con un juego por tema (`:root[data-theme]`), `ThemeService` (`pp.theme` en localStorage, primera vez `prefers-color-scheme`), botón en la barra y en el login. Pares de contraste calculados con script (todos AA, incluida la tarjeta verde de cupo).
- `displayStatus`: la insignia solo traduce el valor del backend; el filtro envía `status` con los seis valores; se quitó la casilla "Solo elegibles" y el parámetro `eligible`. Una factura negociada no ofrece motivo de vencida.
- `DialogService` (`core/ui/dialog.service.ts`) con SweetAlert2 11.26.28 (versión exacta, importada desde su build ESM). El contenido se arma con nodos DOM (`textContent`), nunca con HTML del backend. Colores desde variables del tema (clase `pp-swal`).
- Confirmar antes de simular y antes de confirmar; el segundo muestra tasas por factura (agrupadas) y `creditImpact`. La página de cotización muestra además el bloque "Impacto en el cupo" (componente `credit-impact`).
- Login: correo y contraseña, sin `demo-users`; se eliminaron `AccountPicker`, `DemoUsersService` y `LoginUser`. 401 con mensaje único; 429 con texto y cuenta atrás del botón desde `Retry-After`.
- Paginador movido sobre la tabla; línea de tiempo con `<details>` por evento; botones y controles de 40 a 44 px.
- R-01: el host del tooltip pasa a `display: contents`; el icono ya no cambia de lugar al abrir.

## Decisiones de criterio

- El enunciado pide borrar `pp.email` al cerrar sesión; ADR-024 dice conservarlo si la casilla sigue marcada. Se siguió el enunciado (se borra siempre al cerrar sesión).
- Antes de simular no hay tasa ni impacto (los calcula el backend al simular), así que esa ventana solo muestra los ids y lo avisa.

## Verificación

- `npx ng build`: sin errores ni avisos.
- `npx ng test --watch=false`: 47 archivos, 196 pruebas, todas verdes.
- No se probó en navegador real (hover del tooltip, apariencia de SweetAlert2 en claro y oscuro, foco atrapado) ni en Docker.

## Decisión del candidato

(vacío)
