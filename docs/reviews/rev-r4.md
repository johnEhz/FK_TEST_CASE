# REV-R4: revisión de FIX-BE-R3 y FIX-FE-R3

Base: `origin/release` 0acc9a6. Ramas fusionadas localmente en `test/rev-r4`:
`feature/backend-fix-be-r3` @57c5457 y `feature/frontend-fix-fe-r3` @d62c327 (merge 05afa42).

## Veredicto de fusión

**Aprobado. Sin hallazgos críticos, altos ni medios.** Se pueden fusionar las dos ramas en `release`.

## Hallazgos

| Id | Sev. | Archivo:línea | Hallazgo |
|---|---|---|---|
| R4-01 | Baja | `docs/ai-usage/fix-be-r3.md` (y `int-1.md`, `refac-fe.md`, `rev-r3.md`) | Archivo con BOM UTF-8. Es documentación; el código (`.ts`, `.cs`) no tiene BOM. Los borradores de IA no son código y no afectan nada. |
| R4-02 | Info | `backend/src/ProntoPago.Api/Http/ModelErrors.cs:9` | El `.` del regex no cruza saltos de línea. Un valor con `\n` conserva el " for Propiedad". Solo cambia el texto, no el contrato. |
| R4-03 | Info | `ModelErrors.cs:9` | Sin tiempo límite en el regex. Ver análisis de ReDoS: sin riesgo real. |

## R3-B1 (backend)

- **JSON y contrato**: solo cambia el `message` de errores `INVALID_VALUE`. Campos, códigos y estructura iguales. `docs/api/` no tiene el texto " for ..." (`git grep` sin resultados), así que no hay contradicción. La rama no toca `docs/api/`.
- **Otros mensajes**: el regex está anclado (`^...$`) y exige `The value '...' is not valid for \w+.`. Cualquier otro mensaje (p. ej. `The JSON value ...`, `A value is required.`) no coincide y pasa igual. La ruta de errores JSON (`key` con `$`) no usa el regex (`ModelErrors.cs:19`).
- **ReDoS**: `.*` voraz entre comillas, con anclas y texto fijo. El retroceso es lineal por candidato, como mucho cuadrático en la longitud del valor. No hay cuantificadores anidados. El valor lo limita el tamaño de la URL o del cuerpo de Kestrel. Es un `[GeneratedRegex]` (compilado). Riesgo bajo; no exige `matchTimeout`.
- **Prueba nueva**: `List_NonNumericPaging_KeepsMessageWithoutPropertyName` (2 casos) pasa.
- Estructura: una clase por archivo, `partial` correcto; sin BOM.

## R3-F1 / R3-F2 (frontend)

- **R3-F1**: `Confirmando…` en `quote-actions.ts:25` y su prueba (`quote-actions.spec.ts:26`). Bytes `E2 80 A6` (UTF-8 correcto), sin BOM.
- **R3-F2**: `negotiation-action.ts` se movió con `git mv` (100 % similar) a `components/negotiation-actions/`. Importes actualizados en 2 componentes, 2 specs y 3 archivos de la página. La página importa de `components/` (dirección permitida).
- **Ningún componente importa de `pages/`**: `git grep "pages/"` en `components/`, `shared/` y `core/` da 0 resultados.
- Codificación: ningún archivo `.ts` ni `.cs` cambiado tiene BOM.

## Pruebas ejecutadas (commit 05afa42, `test/rev-r4`)

| Comando | Resultado |
|---|---|
| `dotnet test backend/tests/ProntoPago.IntegrationTests --filter NegotiationTests` | 27 total, 27 superadas, 0 fallidas |
| `ng test --watch=false` (desde `frontend/`, Vitest) | 25 archivos, 85 pruebas superadas, 0 fallidas |

`dotnet build-server shutdown` ejecutado al terminar.

## No ejecutado

Suite completa de backend, `AcceptanceTests`, Docker, pruebas manuales en navegador (memoria limitada y el ítem lo excluía). Riesgo: bajo; los cambios son de texto, un tipo movido y un regex acotado.
