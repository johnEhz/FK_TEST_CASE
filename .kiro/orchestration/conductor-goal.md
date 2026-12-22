# Meta para el Conductor de Kiro Crew

Copie el bloque de abajo (entre las líneas `BEGIN GOAL` y `END GOAL`, sin incluirlas) como
primer mensaje en un chat de Kiro Crew en **modo Conductor**, con la carpeta de este
repositorio como espacio de trabajo. Conductor lo registra como `action=goal` (límite de la
herramienta: 2000 caracteres; Conductor exige menos de 1800). `validate-orchestration.ps1`
comprueba la longitud.

<!-- BEGIN GOAL -->
Outcome: Prueba "Pronto pago" (.NET 8 + Angular 17+) que cumple RN-01..RN-20, RF-01..RF-11, RF-F1..RF-F6 y ES-01..ES-12, según .kiro/orchestration/execution-plan.md y .kiro/steering/orchestration.md.
Done when:
- G1 y G2 aprobados por el usuario (human_approval).
- Cada ítem del plan (P1-BA..DOC-2 y todo FIX-*) cerrado accepted con su evidencia.
- docs/test-results.md muestra ES-01..ES-12 y Anexo B ejecutados en verde sobre el último commit, escrito por pp-qa-security.
- DOC-2 confirma README reproducible desde clon limpio, >=10 commits y sin secretos en el historial.
- G-FINAL aprobado por el usuario.
Plan:
1. Revisor del plan (kirocrew-worker, template) y P1-BA (pp-business-analyst), budget: 30m.
2. G1 human_approval de requisitos y supuestos.
3. P2-ARCH (pp-solution-architect) 60m; P2-REV (pp-qa-security) 20m; G2 congela docs/api.
4. Tras G2, tres líneas en paralelo: BE-1..BE-4 (pp-backend-engineer), FE-1..FE-3 (pp-frontend-engineer), P3-QA y QA-ACC (pp-qa-security).
5. INT-1, VAL-1, DOC-1, DOC-2, G-FINAL.
Parked: opcionales (pantalla operador completa, detector de DISBURSING atascadas, correo simulado, CI) hasta VAL-1 aceptado; solo el usuario los mueve.
Changed: 2026-12-21 plan inicial desde .kiro/orchestration.
<!-- END GOAL -->

## Mensaje sugerido para arrancar

> Eres el Conductor de este repositorio. Lee `.kiro/orchestration/README.md`,
> `.kiro/orchestration/execution-plan.md` y `.kiro/steering/orchestration.md`. Registra la meta
> de `.kiro/orchestration/conductor-goal.md` y ejecuta la Ronda 0. Despacha cada ítem con
> `agent` explícito según la tabla de agentes. No despaches la Fase 4 antes de G2.
