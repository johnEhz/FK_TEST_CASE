# Uso de IA: OPS-UP (script de arranque con Docker)

| Campo | Contenido |
|---|---|
| Ítem | OPS-UP, rama `docs/ops-up` |
| Herramienta y modelo | Kiro Crew, rol `pp-solution-architect` (modelo elegido por el servidor: "Auto"; no se conoce el modelo exacto) |
| Prompt recibido (seed, resumido) | Crear `scripts/up.ps1` y `scripts/up.sh` que comprueban Docker, preparan `.env` sin imprimir secretos, levantan `db api web`, esperan `/health`, cargan la semilla solo con `-Seed`/`--seed`, ofrecen `-Down`/`--down` sin `-v`, e imprimen URLs; añadir sección al README. Sin construir imágenes. Presupuesto 30 min. |
| Objetivo y contexto | Levantar backend y frontend con un comando. |
| Resultado | Dos scripts y una sección «Script de arranque» en el README. `docker-compose.yml` sin cambios. |
| Verificación hecha | Ver el informe del ítem: sintaxis de PowerShell, `bash -n` si hay bash, `docker compose config -q` si Docker responde, revisión del diff. No se construyeron imágenes ni se ejecutaron los scripts. |
| Errores propios | Un primer comando con los scripts en un heredoc fue bloqueado por una política del host; se reescribió creando los archivos con la herramienta de escritura. |
| Decisión del candidato | *(pendiente: la escribe el candidato)* |
