# REV-PDF2: revisión de feature/backend-fix-pdf (ca36a54)

Rama `test/rev-pdf2` = `test/rev-pdf` (78a4e43) + merge `--no-ff` de ca36a54. Diff revisado: 17caf2e..ca36a54.

**Veredicto: aprobado. 0 altos, 0 medios, 0 bajos.**

## Resolución de hallazgos de REV-PDF

| Id | Estado | Evidencia |
|---|---|---|
| M-01 | Resuelto | `Program.cs`: `WithExposedHeaders` ahora lista `X-Correlation-Id`, `Idempotent-Replayed`, `Retry-After` y `Content-Disposition`. Se conservan las tres anteriores. |
| B-02 | Resuelto | `ErrorWriter.cs`: `Cache-Control: no-store` solo si la ruta termina en `/pdf` (cubre `/negotiations/pdf` y `/negotiations/{id}/pdf`). Otras rutas no cambian. |
| B-01 | Resuelto por M-01 | El nombre de archivo ya llega al navegador. |

## Pruebas nuevas (`NegotiationPdfTests.cs`), revisadas por lectura
- CORS con origen permitido, en ambas rutas: exige las 4 cabeceras expuestas.
- Errores 404, 400, 401 (x2) en ambas rutas: exigen JSON y `no-store`.

No ejecutadas por instrucción del usuario (sin `dotnet test`).

## Compilaciones
| Comando | Resultado |
|---|---|
| `dotnet build backend/ProntoPago.sln` | 0 advertencias, 0 errores |
| `ng build` (frontend/) | correcto |
| `docker compose -p prontopago-revpdf build api web` | api y web construidas |

Commit base de la verificación: adecce8.

No probé: las pruebas nuevas, ni la cabecera real en un navegador. Riesgo: que la prueba falle en ejecución.
