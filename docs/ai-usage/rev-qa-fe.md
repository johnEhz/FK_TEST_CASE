# Uso de IA: rev-qa-fe
- Herramienta y modelo: Kiro Crew, agente pp-qa-security, modelo Auto.
- Prompt recibido (anonimizado): revisar el diff de fix-quote-anim y fix-pdf-status contra release, buscar secretos, compilar (dotnet, ng, docker) y escribir informe corto.
- Objetivo: revisión mínima de dos ramas antes de fusionar.
- Resultado: `docs/reviews/rev-qa-fe.md`, aprobado, 3 hallazgos bajos.
- Verificación: tres builds ejecutados en el commit fusionado; sin pruebas ni navegador por instrucción.
- Decisión del candidato:
