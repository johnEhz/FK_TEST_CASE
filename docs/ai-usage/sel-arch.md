# AI usage: sel-arch

- Herramienta y modelo: Kiro (pp-solution-architect), modelo Auto del servidor.
- Prompt recibido (anonimizado): escribir un ADR y el contrato de una lectura GET de resumen de la selección de facturas (total, plazos, elegibilidad por factura, impacto en el cupo), sin efectos, sin Idempotency-Key, con tope de 50 ids y sin fuga de existencia.
- Objetivo: contrato congelable para el panel lateral y el modal Simular.
- Resultado: ADR-027 (el 026 ya estaba usado por rutas del frontend), ruta `GET /api/v1/invoices/selection-summary` en openapi.yaml, fila en docs/api/README.md y caso en errors.md.
- Verificación: el YAML parsea con PyYAML (24 rutas); revisión manual de Markdown y de codificación UTF-8. No se ejecutaron dotnet, ng ni Docker (memoria baja). Importes de ejemplo contrastados con el Anexo A.
- Decisión del candidato:
