# AI usage: FIX-BE-1

- Herramienta y modelo: Kiro Crew, agente `pp-backend-engineer` (modelo seleccionado dinamicamente por el servidor).
- Prompt recibido (anonimizado): corregir los hallazgos de backend de `docs/reviews/rev-be-4.md`: M-01 (la tesoreria simulada solo captura `PostgresException` 23505, con prueba) y los bajos de backend (B-01, B-02, B-03, B-05, B-07).
- Objetivo y contexto: evitar que un error distinto de la unicidad de referencia devuelva `Paid` sin fila en `treasury_payments` (RN-15, RN-17).
- Resultado: filtro `23505` en `SimulatedTreasuryGateway`; `IdempotencyKeyLostException` para que el middleware no libere una clave ya retomada (B-03); comentarios `// shortcut:` (B-01, B-02); calculo de paginas sin `double` (B-07); pruebas nuevas de pasarela y de idempotencia (purga, release).
- No hecho: B-04, B-06 (documentacion y contrato), B-08, B-09 (frontend), M-02 (frontend). B-06 requiere revisar `docs/api/` y no se puede tocar aqui.
- Verificacion: `dotnet test` de unitarias (79 verdes) e integracion (110 verdes) contra PostgreSQL 16 en Testcontainers.
