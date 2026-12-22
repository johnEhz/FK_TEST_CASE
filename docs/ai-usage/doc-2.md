# Uso de IA: DOC-2 (revisión de README desde un clon limpio)

| Campo | Contenido |
|---|---|
| Ítem | DOC-2, rama `test/doc-2` |
| Herramienta y modelo | Kiro Crew, agente `pp-qa-security` (modelo elegido por el servidor: "Auto"; no se conoce el modelo exacto) |
| Prompt recibido (seed, resumido) | Seguir el README de `docs/doc-1` @`bb24185` en un clon limpio (camino Docker, comandos locales y de pruebas), comprobar resumen de negocio, ARCHITECTURE/ADR-019, `.env.example`, solicitudes ES-01..ES-12, migraciones, semilla, conteo de commits y secretos en el historial; revisar `AI_USAGE.md` sin inventar; escribir solo `docs/delivery-checklist.md` y este archivo. Presupuesto 45 min. |
| Objetivo y contexto | Dejar evidencia de que un tercero puede levantar el sistema con el README y listar lo que falla. |
| Resultado | `docs/delivery-checklist.md` con cada punto OK/falla y hallazgos H-01..H-06. |
| Verificación hecha | Clon desde GitHub, `docker compose -p prontopago-doc2 up -d --build db api web`, semilla (y repetida), `/health`, frontend, `/docs`, login de los tres usuarios, `GET /invoices`; `down -v` solo del proyecto propio. Comprobaciones por archivo y `git log -p` con patrones. No se ejecutaron `dotnet`, `npm` ni `ng` por memoria baja. |
| Errores propios | El primer `compose up` se lanzó sin `-p` y con el `.env` sin editar (el comando de secreto falló en PowerShell 5.1). Se paró con `down` sin `-v` y se repitió con `-p`. |
| Decisión del candidato | *(pendiente: la escribe el candidato)* |
| Commit | Ver `git log test/doc-2` |
