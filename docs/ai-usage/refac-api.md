# REFAC-API

- Herramienta: Kiro Crew, agente pp-backend-engineer (modelo: Auto).
- Prompt (seed, resumido): partir BusinessController por recurso; clases estándar PagedResponse<T>, ListResponse<T>, PaginationQuery y PagedResponseMapper; limpiar usings de DTOs; prueba de forma del JSON. El JSON del contrato no cambia.
- Resultado: InvoicesController, CreditController, Simulate en NegotiationsController; DTOs en Api/Contracts/Common; usings sobrantes quitados.
- Verificación: build 0 advertencias; unitarias 79/79; integración 112/112; aceptación 63 ok, 2 omitidas (ya omitidas). La validación de page/pageSize sigue en NegotiationService (mismo OUT_OF_RANGE, junto con status).
