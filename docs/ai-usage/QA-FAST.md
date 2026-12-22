# QA-FAST: uso de IA

- Herramienta y modelo: Kiro Crew, agente kirocrew-worker, modelo Auto.
- Prompt recibido (anonimizado): editar las instrucciones del agente de pruebas para que pruebe solo lo nuevo (diff contra la base), con suite completa solo antes de `main`, con infraestructura compartida tocada o por pedido del Conductor.
- Objetivo: acelerar las pruebas de QA sin debilitar seguridad, secretos, independencia ni FIX-*.
- Resultado: sección "Alcance de pruebas: solo lo nuevo" en el prompt y en la skill de QA; fila de QA en la política Git.
- Verificación: `validate-orchestration.ps1` y revisión del diff.
- Decisión del candidato:
