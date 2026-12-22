# AI usage: REV-UI

- **Herramienta y modelo:** Kiro Crew, agente `pp-qa-security`, modelo elegido por el servidor (Auto).
- **Prompt recibido (anonimizado):** revisar las ramas `feature/frontend-ui-redesign` y `feature/backend-fix-json` sobre `release`: fusionar en local, correr `ng test` y las pruebas de aceptación, verificar que no queden contenedores postgres, recorrer la app en Docker a 1280 px y 360 px, comprobar con `curl` la `á` literal y escribir la revisión con veredicto.
- **Objetivo y contexto:** decidir si el rediseño H+I y el arreglo de JSON UTF-8 se pueden fusionar en `release`.
- **Resultado:** `docs/reviews/rev-ui.md` y capturas en `docs/reviews/rev-ui/`. Aprobado, sin altos; 1 media y 5 bajas.
- **Verificación hecha por el agente:** `ng test` 92 de 92; aceptación 63 correctas y 2 omitidas; 0 postgres tras la corrida; recorrido en Docker con proyecto `prontopago-rev` (el stack del usuario no se tocó); `curl` con `Credenciales inválidas.` literal; contraste calculado con la fórmula WCAG. Lo no ejecutado está marcado en la revisión.
- **Decisión del candidato:**
