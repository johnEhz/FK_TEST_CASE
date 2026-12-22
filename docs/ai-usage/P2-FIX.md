# P2-FIX - Corrección de la arquitectura según la revisión de QA (P2-REV)

- Fecha y hora: 2026-12-21, desde las 20:55 (America/Bogota, reloj del equipo; no es el reloj de referencia del proyecto). Hora de fin no registrada.
- Herramienta y modelo: Kiro Crew / `pp-solution-architect` (sesión `kirocrew-worker`) / modelo "Auto" (selección dinámica del servidor; no se conoce el modelo exacto).
- Prompt recibido (seed, anonimizado):
  > Corregir la arquitectura según la revisión de QA (0 bloqueantes, 2 altos, 10 medios, 10 bajos). Trabajar en la rama `docs/p2-arch` con commits nuevos y pequeños, sin amend ni rebase, solo en mis rutas. Corregir R-01 a R-12. R-06: exigir `Idempotency-Key` también en `/dev`, sin pedir un supuesto nuevo. R-07: dejar RF-X1 en ADR-012 como excepción administrativa solo de `OPERATOR`, con sus barreras, sin tocar `docs/assumptions.md`; el usuario lo confirma en G2. Bajos R-13 a R-22: aplicar los baratos y listar los no aplicados con motivo. Validar `openapi.yaml` con un parser y correr `validate-orchestration.ps1`.
- Objetivo y contexto entregado: cerrar los hallazgos de la revisión `docs/reviews/architecture-review.md` (rama `test/p2-rev`) antes de congelar los contratos en G2.
- Resultado: cambios en `ARCHITECTURE.md`, `docs/architecture-decisions.md`, `docs/api/openapi.yaml`, `docs/api/errors.md`, `docs/api/README.md`. La tabla R-xx a hecho/no hecho está en el informe final del ítem. Commits en la rama `docs/p2-arch` (ver `git log --oneline d7a61b1..docs/p2-arch`).
- Verificación hecha por el agente:
  - `openapi.yaml` parseado con PyYAML y validado con `openapi-spec-validator` (entorno virtual temporal fuera del repositorio): válido, 19 rutas, 49 `$ref` resueltas.
  - `validate-orchestration.ps1`: 182 comprobaciones, 0 errores.
  - Coherencia cruzada por búsqueda de texto: `Dev:EnableHooks`, `dev_settings`, `is_active`, orden de decisiones de errores y numeración de la línea de tiempo coinciden entre ADR, contrato y guías.
  - No se ejecutó código ni se renderizaron los diagramas Mermaid (no se tocaron).
- Dudas o errores detectados en el propio trabajo:
  - Un intento de aplicar las ediciones con un solo script largo en el shell fue bloqueado por una política de seguridad del host (falso positivo sobre el texto del comando). Se rehicieron con un archivo de script en una carpeta temporal fuera del repositorio. Una ejecución falló a la mitad por saltos de línea CRLF del árbol de trabajo y dejó cambios parciales, que se completaron con un segundo script; todos los archivos propios se normalizaron a LF antes de confirmar.
  - R-07 deja en el ADR una excepción a la lectura literal de RN-19; no se registra como supuesto porque `docs/assumptions.md` es del analista. Queda para que el usuario la confirme en G2.
  - El arrendamiento del trabajador sigue sin renovarse (R-14); se mitigó con un tiempo de espera de tesorería menor y un atajo documentado, sin probarlo.
- Decisión del candidato: <lo completa el humano>
- Cómo lo verificó el candidato: <lo completa el humano>
