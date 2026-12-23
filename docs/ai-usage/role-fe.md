# ROLE-FE: rutas por rol, login con rol, 404, selección y pulido visual

- **Herramienta y modelo:** Kiro (pp-frontend-engineer), modelo seleccionado por el servidor (Auto).
- **Prompt recibido (anonimizado):** seis puntos del usuario en la misma tarea: (1) no continuar en el login sin elegir rol; (2) URL por rol `/provider/...` y `/operation/...` con guard de prefijo; (3) página 404; (4) seleccionar facturas con clic en la fila, teclado y "seleccionar todas" con estado intermedio; (5) pulido visual (impacto en el cupo sin scroll, botón volver arriba, sin textos de refresco, escala de botones, íconos SVG); (6) botón flotante "Simular (N)", bandeja de elegidas y tabla en el modal.
- **Objetivo:** que la URL diga el rol activo, que no exista sesión a medias, y que elegir y simular facturas sea cómodo, sin calcular dinero en el cliente.
- **Resultado:**
  - `AuthService.authenticate` no guarda sesión; `start` la guarda. El login con varios roles solo guarda al elegir. Cancelar, cerrar o Escape deja en `/login`. Si se elige otro rol se vuelve a llamar a `POST /auth/login` con `role`.
  - `rolePrefixGuard` y `core/auth/role-routes.ts`. La 404 es el componente `NotFound`. Las rutas antiguas sin prefijo (`/invoices`) caen en la 404.
  - Facturas: clic y teclado en la fila, casilla de cabecera con `indeterminate`, bandeja `SelectionTray`, botón `SimulateFab`, tabla en el modal.
  - Pulido: lista etiqueta/valor en "Impacto en el cupo" (página y modal), nota en tooltip, botón "Volver" pequeño con ícono arriba junto al título, sin textos "se actualiza sola", escala `--btn-h-sm` 32 px y `--btn-h-md` 40 px, íconos back, play, check, download, refresh.
- **Verificación:** `npx ng build` sin errores. `npx ng test --watch=false`: 53 archivos, 242 pruebas en verde (antes de añadir `relative-links.spec.ts`, que pasa 2/2 por separado). No se probó en navegador ni contra el backend real, ni los temas claro/oscuro ni 360 px.
- **Decisión del candidato:**