# P1-BA — Requisitos, flujos por rol, criterios de aceptación y supuestos

- Fecha y hora: 2026-12-21, entre 19:27 y 20:00 (America/Bogota). Reloj del equipo, no el reloj de referencia del proyecto.
- Herramienta y modelo: Kiro Crew / `pp-business-analyst` (sesión `kirocrew-worker`) / modelo "Auto" (selección dinámica del servidor; no se conoce el modelo exacto).
- Prompt recibido (seed, anonimizado):
  > Rol: lee completo `.kiro/agents/prompts/business-analyst.md` y actúa con ese rol. Ítem P1-BA, análisis funcional. "Vamos a iniciar a plantear el flujo completo, la arquitectura y la interacción de los diferentes usuarios/roles en la plataforma." Lee la política Git, el plan, el enunciado y el PDF original; compáralo con la transcripción y anota las diferencias en `docs/assumptions.md`. Escribe `docs/requirements.md` (actores, flujo con Mermaid, RF y RF-F con su RN), `docs/acceptance-criteria.md` (criterios verificables y matriz sin huecos), `docs/assumptions.md` (SUP-xx, con los que requieren aprobación) y `docs/ai-usage/P1-BA.md`. Rama `docs/p1-ba` desde `release`; commit con rutas explícitas; push de la rama; sin merge. Aceptación: commit sobre la base `84fb68a` que solo toca esas cuatro rutas.
  > Mensaje posterior del Conductor: la decisión "budget 20m, solo informa en %TEMP%" era de otra tarea; vale el seed original (30 min, commit y push).
- Objetivo y contexto entregado: convertir el enunciado en requisitos verificables para que P2-ARCH diseñe sobre ellos. Archivos leídos: `business-analyst.md`, `.kiro/skills/financial-domain/SKILL.md`, `.kiro/orchestration/execution-plan.md` (ficha P1-BA), `docs/source/prueba-tecnica.md`, `docs/ai-usage/README.md`, el PDF original, y las reglas de `.kiro/steering/` ya presentes en el contexto.
- Resultado: `docs/requirements.md`, `docs/acceptance-criteria.md`, `docs/assumptions.md` y este archivo en la rama `docs/p1-ba`. Contienen: 5 diagramas Mermaid (flujo general, tres secuencias, máquina de estados), matriz de permisos, catálogo RN/RF/RF-F/ES, 20 supuestos SUP-01..SUP-20 (6 marcados "requiere aprobación"), 95 criterios AC y la matriz de trazabilidad. Commit: ver informe final del ítem.
- Verificación hecha por el agente:
  - PDF frente a transcripción: extracción del texto con `pypdf` (instalado solo en una carpeta temporal fuera del repositorio) y comparación palabra por palabra con `difflib` tras normalizar formato. Sin diferencias de contenido; solo de forma. Solo se comparó texto, no el diseño visual.
  - Cálculos de los datos derivados: recalculados a mano con las fórmulas de RN-05 y RN-06 y cotejados con la skill `financial-domain` (INV-001, 002, 004 contra el Anexo B; INV-003, 008, 009, 010 y 011/012 derivados). Plazos recalculados a partir de las fechas del Anexo A. No se ejecutó código de cálculo.
  - Trazabilidad: script que comprueba que todos los AC de la matriz existen, que todos los AC definidos aparecen en ella y que cada RN, RF, RF-F y ES tiene fila. Resultado: sin ids indefinidos ni huecos tras el ajuste de la sección 11.5. Todas las referencias SUP-xx de los documentos existen en `docs/assumptions.md`.
  - No se ejecutaron `validate-orchestration.ps1` ni `dotnet`/`ng`: el ítem no toca `.kiro/` ni código. Los diagramas Mermaid no se renderizaron; solo se revisó su sintaxis a mano.
- Dudas o errores detectados en el propio trabajo:
  - El PDF no es de solo lectura para la verificación: no hay forma de comparar su aspecto visual con herramientas de texto.
  - El `work_brief` trajo una decisión de otra tarea (budget 20m, solo %TEMP%); la aclaró el Conductor. No se actuó sobre ella.
  - Los supuestos SUP-03, SUP-04, SUP-05, SUP-10, SUP-11 y SUP-13 son interpretaciones mías; el usuario debe decidirlos en G1.
- Decisión del candidato: <lo completa el humano>
- Cómo lo verificó el candidato: <lo completa el humano>
