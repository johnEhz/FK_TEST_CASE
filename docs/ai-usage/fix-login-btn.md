# fix-login-btn

- Herramienta: Kiro, modelo Auto.
- Prompt: arreglar el boton Ingresar del login (estaba en la fila del checkbox).
- Resultado: el checkbox ocupa su fila; el boton va debajo, ancho del campo (max 420 px), alto 40 px, radio 12 px como los inputs, margen superior 18 px. El tamano no cambia al deshabilitar. Sin cambios de logica.
- Verificacion: ng build OK; ng test --include login: 17/17. Sin prueba visual en navegador.

## Decision del candidato

