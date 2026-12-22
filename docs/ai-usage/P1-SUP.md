# P1-SUP - Registro de RF-X1 (SUP-22) y nota de PostgreSQL

- Fecha: 2026-12-21 (America/Bogota, reloj del equipo).
- Herramienta y modelo: Kiro Crew / `pp-business-analyst` (`kirocrew-worker`) / modelo "Auto" (selección dinámica; modelo exacto desconocido).
- Prompt recibido (seed, anonimizado):
  > Rol pp-business-analyst. Ítem P1-SUP. En `docs/assumptions.md` agrega un supuesto nuevo enlazado desde SUP-21: RF-X1 deja que un OPERATOR envíe el límite de cupo de un proveedor; excepción administrativa al texto literal de RN-19, aprobada por el usuario en G2 el 2026-12-21 ("Aprueba G2 con la excepción RF-X1"). Barreras: ruta solo OPERATOR, additionalProperties false, límite >= reservado + utilizado, Idempotency-Key, auditoría. Prueba: SUPPLIER recibe 403 con cualquier cuerpo. No cambies RN-19. Agrega nota: la base local pasa de SQLite a PostgreSQL 16 en Docker (ADR-019, en curso). Escribe solo `docs/assumptions.md` y este archivo.
  > Corrección posterior del Conductor: trabajar en un worktree propio (`FK_TEST_CASE-wt/ba`), no en el repo principal.
- Resultado: nuevo SUP-22 (enlazado desde SUP-21 y desde la tabla de la sección 1) y una nota en la fila 1 de la sección 3 sobre PostgreSQL 16.
- Verificación: leí ADR-012 punto 7 y R-07 y copié las barreras de ahí. Ningún supuesto citaba SQLite (búsqueda sin resultados), así que no hubo nada que actualizar. Texto de RN-19 intacto. Ids SUP-01..SUP-22 existen. No se renderizó Markdown ni se ejecutó código. Sin ADR-019 publicado: la nota solo dice "en curso".