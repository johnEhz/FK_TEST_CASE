# FIX-N

- Herramienta y modelo: Kiro (pp-frontend-engineer), modelo Auto.
- Prompt recibido (anonimizado): corregir hallazgos bajos N-01, N-02 y N-03 de REV-MR2 en la rama feature/frontend-fix-n.
- Objetivo: el tooltip no debe tapar la fila de su icono ni salirse; formato limpio; nombre claro del estado de clic.
- Resultado: en >=600 px el panel se abre hacia arriba (tooltip.css); pinned pasa a closesOnNextClick con comentario ajustado; se corrigen los cierres });}); de los dos specs y la linea en blanco de tooltip.ts.
- Verificacion: ng build ok; ng test --watch=false 156/156 en 41 archivos (incluye L-01 y L-03). No se midio en navegador real el solape a 1280 px ni en la primera fila cerca del borde superior.
- Decision del candidato:
