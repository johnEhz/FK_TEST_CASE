# list-fe

- **Herramienta y modelo:** Kiro Crew, agente pp-frontend-engineer (modelo seleccionado por el servidor).
- **Prompt (seed, anonimizado):** revisar tamaños y escala de los controles; crear un select propio accesible (`select-field`), loaders (`skeleton`, `spinner`) y un `paginator`; filtro por estado (y "Solo elegibles" en facturas) con paginación en Facturas y Negociaciones, con el estado en query params. Contrato: ADR-022 (`GET /invoices` paginado con `status`, `eligible`, `page`, `pageSize`). Sin dependencias, sin estilos en línea, sin calcular dinero.
- **Resultado:** componentes nuevos en `shared/components`, utilidades en `shared/utils`, `InvoicesService.list(query)`, páginas de Facturas y Negociaciones con filtro, paginador y URL con estado. No se hicieron los chips de estado (opcionales).
- **Verificación:** ver el informe de la tarea (build y pruebas con HttpTestingController).
- **Su decisión:** (la completa el candidato).
