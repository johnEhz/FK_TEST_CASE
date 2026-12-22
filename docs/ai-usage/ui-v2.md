# UI-V2 (pp-frontend-engineer)

- Herramienta: Kiro Crew, modelo automático.
- Seed: rediseño verde de login y plataforma según 4 imágenes de referencia del usuario; sin datos inventados, sin cálculo de dinero, sin dependencias ni CDN; sumada la baja UI-07 (viewport-fit=cover).
- Resultado: login dividido, menú lateral y pestañas móviles, migas y saludo por rol, tarjeta de cupo en degradado verde, insignias con punto, íconos SVG propios (app-icon), pipe routeTitle.
- Verificación: `ng build` sin advertencias; `ng test --watch=false` 30 archivos, 96 pruebas en verde. No se revisó visualmente en navegador ni se midió contraste con herramienta; los pares AA están calculados a mano en styles.css.
