# REV-SEL: revisión de ADR-027, selection-summary, PDF y modales

Rama `test/rev-sel` (release 5e33140 + docs/sel-arch d11b029 + feature/backend-sel 2f555fb + feature/frontend-modal-ui 0b216a3, fusiones --no-ff sin conflictos). Revisión estática del diff. No se ejecutaron `dotnet test`, `ng test` ni el navegador, por instrucción.

## Veredicto

Aprobado. 0 altos, 0 medios, 2 bajos.

## Verificado en el código

- `GET /invoices/selection-summary`: `[Authorize(Roles = Supplier)]`, el proveedor sale del token (`RequiredSupplierId`), sin escritura ni `Idempotency-Key`.
- ES-11: `FindBySupplierAsync` filtra por `SupplierId`. Si falta cualquier id (ajeno o inexistente) lanza el mismo `NotFound` sin id ni datos parciales.
- Validación de ids: vacío, blancos, más de 50 y repetidos dan 400 con detalle por campo. Los ids se recortan.
- Dinero: `decimal` en servicio, vistas y `Fmt.Money`. El total lo suma el backend. El impacto de cupo reutiliza `CreditImpactService`.
- Frontend: no suma dinero. Muestra `totalAmount`, plazos y saldos de la API. `Number(s.value)` solo da el `flex-grow` de las barras. Un test cubre que el texto de la API se inserta como texto (sin XSS).
- PDF: sin `double` en montos. El único `double` es el ancho de página en cm. Sin cambios en la ruta de autorización del PDF.
- Secretos: ninguno en el diff.

## Hallazgos

Bajos:
- L-01: `InvoiceSelectionService` tiene mensajes con tildes mal codificadas en el diff de consola (`invǭlidos`, `Env��e`). Si el archivo no está en UTF-8, el usuario verá texto roto. Revisar la codificación del archivo y que un test la fije.
- L-02: `ids` por query string con `Split(',')`: la longitud de URL limita la selección. 50 ids caben, sin riesgo real.

## Builds (commit de la rama)

| Paso | Resultado |
|---|---|
| `dotnet build backend/ProntoPago.sln` | 0 advertencias, 0 errores |
| `ng build` (frontend/) | correcto |
| `docker compose -p prontopago-revsel build api web` | api y web construidas |

No probado: PDF y selection-summary en ejecución, ES-11 con datos reales. Riesgo: bajo, las pruebas del autor no se corrieron.
