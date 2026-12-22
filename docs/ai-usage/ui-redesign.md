# UI-REDESIGN: rediseño de la interfaz (diseños H e I)

- **Herramienta y modelo:** Kiro Crew, agente `pp-frontend-engineer` (modelo seleccionado dinámicamente por el servidor).
- **Prompt recibido (anonimizado):** aplicar a toda la interfaz el diseño H "cupo arriba" y el diseño I "flujo en pasos"; tokens de color y fuente Manrope empaquetada sin CDN; solo presentación; el frontend no calcula dinero; rama `feature/frontend-ui-redesign` desde `release`.
- **Objetivo y contexto:** cambiar la presentación sin tocar servicios, rutas, `core/api` ni lógica.
- **Resultado:**
  - Tokens globales y Manrope en `frontend/src/assets/fonts` (con `OFL.txt`); la CSP de nginx no cambia (`default-src 'self'`).
  - Barra superior blanca con navegación por rol y menú compacto en móvil (`<details>`).
  - Componentes nuevos con `ng g c`: `credit-strip` (franja de cupo y barra fija móvil), `steps` (indicador de pasos), `quote-totals` (totales con "Recibes").
  - Facturas como lista con filas-tarjeta; cotización en dos columnas con aviso ámbar de vencimiento; estados de negociación como etiquetas con borde de su color.
- **Decisiones y límites:**
  - La barra de cupo usa el valor decimal del backend como `flex-grow`: CSS reparte las proporciones, el código no suma ni divide.
  - La barra móvil muestra solo el conteo de elegidas: el backend no entrega un total de valor para la selección.
  - No hay ruta "Cupo" para el proveedor ni "Proveedores" para el operador (las rutas no se tocan): el proveedor ve el cupo en la franja; el operador ve el cupo por proveedor en `/credit`.
  - El paso 3 es el estado confirmado de la página de cotización.
  - Fuente en `src/assets` (pedido); el bundler la copia con hash.
- **Verificación:** `ng build` correcto; `ng test --watch=false`: 29 archivos, 92 pruebas en verde. Spec de `quote-header` ajustado al texto "vence en". Contraste calculado a mano por par (ver cabecera de `styles.css`). No se probó en navegador real ni con lector de pantalla.
- **Decisión del candidato:**
