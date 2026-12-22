# FIX-DOC-1: correcciones H-01, H-02 y H-03 en README

- **Herramienta y modelo:** Kiro Crew, agente `pp-solution-architect`, modelo elegido por el servidor (Auto).
- **Prompt recibido (seed, resumido):** corregir en `README.md` los hallazgos H-01, H-02 y H-03 de `docs/delivery-checklist.md` (rama `test/doc-2`). Escribir solo `README.md` y este archivo.
- **Objetivo y contexto:** el checklist de entrega encontró un comando de secreto que falla en Windows PowerShell 5.1, un `docker compose down -v` sin aviso y una lista vacía de facturas elegibles con el `.env` por defecto.
- **Resultado:**
  - H-01: el comando usa `New-Object byte[] 32` y `RandomNumberGenerator.Create().GetBytes($b)`, con conversión a hexadecimal.
  - H-02: aviso antes de `down -v` sobre el volumen del proyecto `prontopago`, y uso de `-p <otro-nombre>` para una copia aparte. `docker-compose.yml` no cambió.
  - H-03: nota tras la semilla con `ASPNETCORE_ENVIRONMENT=Development`, `CLOCK_MODE=Frozen` y `CLOCK_INSTANT` (nombres de `.env.example`).
- **Verificación hecha por el agente:** el comando de H-01 se ejecutó en `powershell.exe` 5.1.26100 desde un archivo `.ps1` temporal (ya borrado): devolvió 64 caracteres hexadecimales y coincidió con `^[0-9a-f]{64}$`. `pwsh` (PowerShell 7) no está instalado en este equipo, así que no se probó allí. Se revisaron los enlaces internos y el diff sin secretos.
- **Su decisión:** la escribe el candidato al consolidar en `AI_USAGE.md`.
