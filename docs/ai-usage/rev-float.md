# Uso de IA: REV-FLOAT

- Herramienta y modelo: Kiro Crew, agente pp-qa-security, modelo Auto (selección del servidor).
- Prompt recibido (anonimizado): revisar el diff de `feature/frontend-panel-float` (selection-panel.css, invoices-page.css, styles.css). Verificar que el panel no tape la tabla en ningún ancho, que la regla `:has()` no afecte otras páginas, el riesgo de `100vw`, `prefers-reduced-motion` y secretos. Sin capturas ni tests. Presupuesto 15 min.
- Objetivo: revisión estática corta con veredicto.
- Resultado: `docs/reviews/rev-float.md`. Aprobado con condiciones, 0 altos, 0 medios, 3 bajos.
- Verificación: calculé la geometría a mano con el CSS y busqué usos de `has-panel` y `z-index`. Los builds no se ejecutaron: Conductor pidió esperar 2,5 GB libres y había 1,5 GB.
- Decisión del candidato:
