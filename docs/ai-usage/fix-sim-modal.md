# FIX-SIM-MODAL

- Herramienta y modelo: Kiro Crew (pp-frontend-engineer), modelo Auto.
- Prompt recibido (anonimizado): Conductor pidio corregir el modal "Simular" (barra sin titulo, leyenda ni aviso de cupo; boton pegado al borde) y subir el panel "Elegidas" al nivel de la tarjeta "Sus facturas", sticky.
- Objetivo: modal con titulo "Cupo del pagador", barra, leyenda con cifras de la API y aviso de faltante; pie con margen; panel alineado.
- Resultado: causa real: el commit 1a3775e (main, no esta en release) quito de shortfallNotice las lineas que agregan barra, leyenda y mensajes al aviso; la imagen Docker se construyo desde esa copia. Se restauraron, se agrego titulo y leyenda (Disponible, Estas facturas, Libre despues) en ambos casos; pie de modales con padding 16/24 px; panel con position sticky dentro de .layout.
- Verificacion: ng build OK; ng test de dialog-content y selection-panel 20/20. Sin navegador ni Docker.
- Decision del candidato:
