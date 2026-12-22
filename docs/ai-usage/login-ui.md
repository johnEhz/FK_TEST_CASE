# login-ui

- **Herramienta y modelo:** Kiro Crew, agente pp-frontend-engineer (modelo seleccionado por el servidor).
- **Prompt (seed, anonimizado):** login en tarjeta centrada (máx. ~1040 px, alto ≤ 640 px) con panel verde y formulario dentro; reemplazar el `<select>` nativo por un selector propio de cuentas con avatar, correo e insignia de rol; preparar el componente para cuentas con varios roles ("Entrar como"). Sin llamar rutas nuevas ni cambiar servicios o contrato.
- **Resultado:** componente `shared/components/account-picker` (radiogroup con teclado), `RolePipe`, login en tarjeta (`features/login`). `ng build` OK; `ng test --watch=false` 102/102.
- **Verificación:** build y pruebas ejecutadas. No se revisó visualmente en navegador ni con lector de pantalla.
- **Su decisión:** (la completa el candidato).
