# AI_USAGE: borrador del ítem REV-BE-1

- **Ítem:** REV-BE-1, revisión de QA del backend base (BE-1, commit `39196aa`).
- **Herramienta y modelo:** Kiro Crew, agente `kirocrew-worker` con el rol `pp-qa-security`. Modelo: selección automática del servidor (no se conoce el nombre exacto).
- **Rama:** `test/rev-be-1`.

## Prompt recibido (seed, anonimizado)

Despachado por la sesión Conductor con presupuesto de 30 minutos: revisar sin cambiar el commit `39196aa` de `feature/backend-be-1`. Foco en RN-18 (atajo de guardar la respuesta fuera de la transacción, ADR-006 p.6), RN-19 y ES-11, `/dev` cerrado (R-05), cuerpos estrictos (R-08), CORS (R-10), formato de error, reloj, semilla, secretos y capas. No compilar ni correr la suite completa. Escribir solo `docs/reviews/be-1-review.md` y este archivo.

## Objetivo y contexto

Dar un veredicto independiente del autor antes de que Conductor acepte BE-1 y se abra BE-2.

## Resultado

`docs/reviews/be-1-review.md`: veredicto aprobado con observaciones, sin bloqueantes, un hallazgo alto (A-01, caída entre efecto y guardado de la respuesta), tres medios, cuatro bajos y una nota informativa.

## Verificación hecha por el agente

- Lectura con `git show` y `git grep` de los archivos de `Api/Http`, `Program.cs`, `EfIdempotencyStore`, opciones, reloj, JWT, semilla, migración (tabla de claves) y nombres de pruebas.
- Contraste con ADR-006, ADR-012, ADR-014, `errors.md` y `openapi.yaml`.
- No se compiló ni se ejecutó ninguna prueba. M-03 (cabeceras CORS en errores) queda como no verificado.
- Límite: no se leyó completo `PlatformTests.cs` ni `Pbkdf2PasswordHasher.cs`.

## Decisión del candidato

(Lo escribe el candidato al consolidar en `AI_USAGE.md`.)
