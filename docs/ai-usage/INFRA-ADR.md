# Uso de IA: INFRA-ADR

- **Herramienta y modelo.** Kiro Crew, agente `kirocrew-worker` en rol `pp-solution-architect`; modelo elegido por el servidor (Auto).
- **Prompt recibido (anonimizado).** Pedido del usuario: "generar los dockerfiles e imágenes de la infraestructura, base de datos dockerizada, backend dockerizado, archivos .env-example y .env, claves privadas fuera del repositorio (gitignore)". El Conductor decidió pasar de SQLite a PostgreSQL 16 en contenedor y pidió: ADR-019 que reemplaza a ADR-001, `docker-compose.yml` (db, api, web, semilla), `.env.example`, `.gitignore` y un `.env` local no versionado.
- **Objetivo y contexto.** Cambiar el motor de datos a PostgreSQL 16 en Docker, cubrir M-02 de BE-3 (concurrencia entre instancias) y dejar la configuración fuera del repositorio.
- **Resultado.**
  - `docs/architecture-decisions.md`: ADR-019; ADR-001 marcado como reemplazado; ADR-005 ajustado.
  - `ARCHITECTURE.md`: textos de SQLite cambiados a PostgreSQL y nueva sección 2.9 (contenedores).
  - `docker-compose.yml`, `.env.example`, `.gitignore`.
  - `.env` local con valores aleatorios, ignorado por git (no se versiona).
- **Verificación.** `docker compose config -q` sin error. `docker compose up -d db` llegó a `healthy` (`pg_isready`) y `docker compose down` lo bajó. No se construyeron las imágenes de api ni web (sus Dockerfile los crean otros ítems). `git check-ignore -v .env` confirma que `.env` está ignorado.
- **Su decisión.** (lo escribe el candidato al consolidar en `AI_USAGE.md`)
