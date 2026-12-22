# INV-ARCH

- Herramienta: Kiro Crew, agente pp-solution-architect (modelo seleccionado por el servidor).
- Seed: pedido del usuario (aprobado) de filtro por estado y paginación en GET /invoices; ADR-022 y contrato.
- Resultado: ADR-022, openapi.yaml (parámetros status, eligible, page, pageSize; InvoicePagedEnvelope), README de api y ARCHITECTURE.
- Verificación: openapi.yaml parsea (PyYAML); validate-orchestration.ps1 sin errores. Sin pruebas de código.
- Incidente: una primera escritura fue a la copia principal por ruta relativa; se revirtió con git checkout de esos 3 archivos y se rehízo en el worktree.
