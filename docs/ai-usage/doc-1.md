# Uso de IA: DOC-1

- **Herramienta y modelo**: Kiro Crew, agente `pp-solution-architect` (modelo seleccionado dinámicamente por el servidor; no se conoce el nombre exacto).
- **Prompt recibido (seed, anonimizado)**: rol `pp-solution-architect`, ítem DOC-1, 45 min. Entregables: README.md (requisitos, dos caminos de ejecución, `.env`, semilla, reloj fijo, usuarios, pruebas, supuestos, limitaciones, nota H-02 del volumen de PostgreSQL), BUSINESS_SUMMARY.md (máx. 2 páginas), revisión de `.env.example` y actualización de ARCHITECTURE.md con lo implementado. Prohibido tocar AI_USAGE.md.
- **Objetivo y contexto**: documentar para quien evalúa cómo ejecutar y entender la solución ya validada en VAL-1 (`release` @551ef47).
- **Resultado**: README.md y BUSINESS_SUMMARY.md nuevos. ARCHITECTURE.md: se quitó el estado de borrador y los restos de SQLite (tipos `INTEGER`, `is_active = 1`, triggers), se alineó con ADR-019 y Testcontainers. `.env.example` revisado contra `docker-compose.yml` y el backend: sin cambios, ya cubre todas las variables y solo trae marcadores.
- **Verificación hecha**: comandos, rutas, variables y puertos se contrastaron con `docker-compose.yml`, `Program.cs`, `appsettings.json`, `DatabaseSeeder`, `run-es.ps1`, `docs/test-results.md` y el Anexo A. Enlaces relativos comprobados con un script. No se ejecutó `docker compose up` ni las pruebas en este ítem (las cifras de pruebas son las de VAL-1).
- **Su decisión**: la escribe el candidato al consolidar en `AI_USAGE.md`.
