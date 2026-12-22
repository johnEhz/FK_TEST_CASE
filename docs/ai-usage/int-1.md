# AI usage: INT-1

- Herramienta y modelo: Kiro Crew, agente `pp-qa-security` (modelo seleccionado dinamicamente por el servidor).
- Prompt recibido (anonimizado): revisar FIX-BE-1 contra REV-BE-4 (M-01, B-01, B-02, B-03, B-05, B-07); fusionar localmente solo para probar; levantar Docker de punta a punta (simular, confirmar, desembolso OK); comprobar la CSP de nginx (M-02); reactivar las pruebas de aceptacion saltadas y escribir `docs/test-results.md`; bajar compose al final.
- Objetivo y contexto: cerrar la integracion de BE-2, BE-3, BE-4, FIX-BE-1 y Docker antes de promover a `main`.
- Resultado: `docs/reviews/fix-be-1.md` (se puede fusionar); aceptacion 63 superadas, 0 fallidas, 2 omitidas con motivo; flujo Docker con vectores del Anexo B; M-02 confirmado; hallazgos H-01..H-04.
- Verificacion hecha: `dotnet test backend/tests/ProntoPago.AcceptanceTests` (63/0/2), curl de `/health`, login de 3 usuarios, flujo completo por HTTP, Edge sin interfaz para el DOM. Dos pruebas fallaron al reactivarlas; se analizo la causa antes de cambiarlas (token vencido por el reloj movido; evento TREASURY_QUERY no emitido cuando la consulta confirma el pago).
- No hecho: pruebas unitarias e integracion (memoria baja), pruebas del frontend.
