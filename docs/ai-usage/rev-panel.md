# Uso de IA: rev-panel

- Herramienta y modelo: Kiro Crew, agente pp-qa-security (modelo Auto).
- Prompt recibido (anonimizado): revisar en el worktree de QA la rama test/rev-panel desde origin/release, fusionando en local los fixes de login-btn y panel-shift. Revisar solo el diff (login, panel, cortes 860/1024 px, secretos). Compilar ng build y docker compose build web, uno a la vez. Sin capturas ni pruebas.
- Objetivo: decidir si los dos fixes se pueden fusionar.
- Resultado: `docs/reviews/rev-panel.md`. Un hallazgo medio (hueco de 68 px y solape con la barra lateral entre 861 y 1023 px) y dos bajos.
- Verificación: lectura del diff y de los CSS con corte en 860 px; `ng build` OK; `docker compose build web` OK. El hallazgo medio no se vio en pantalla.

## Decisión del candidato

