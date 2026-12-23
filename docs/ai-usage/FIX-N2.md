# FIX-N2

- Herramienta y modelo: Kiro (pp-frontend-engineer), modelo Auto.
- Prompt recibido (anonimizado): corregir N-04 y N-05 de VAL-2: el panel del tooltip no debe tapar texto (cabecera, vencimiento) a 1280 px ni bajo 600 px; sin regresion de N-01 y L-01..L-03.
- Objetivo: que el panel no tape texto en ningun ancho.
- Resultado: el panel deja de flotar. Abierto, el host ocupa la linea completa de `.inv-state` y el panel baja en el flujo, empujando el contenido. Se elimina `shift`/`fit` (ya no hay desplazamiento horizontal). Archivos: `frontend/src/app/shared/components/tooltip/**`.
- Verificacion: `ng build` ok; `ng test --watch=false` con los specs del tooltip y de facturas: 4 archivos, 28/28. Nueva prueba: panel en el flujo (display none/block, sin position absolute) y clase `is-open`. Pruebas de hover, foco, toque, Escape y closesOnNextClick sin cambios y en verde. No verificado en navegador real (ni capturas a 360/1280): jsdom no calcula layout. Riesgo: al abrir, las filas de abajo se desplazan.
- Decision del candidato:
