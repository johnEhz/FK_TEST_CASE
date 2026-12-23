# fix-pdf-st: pastilla de estado y etiqueta del neto en el PDF

- Herramienta y modelo: Kiro Crew, pp-backend-engineer, modelo Auto.
- Prompt recibido (resumen): corregir en backend/src/ProntoPago.Infrastructure/Pdf la pastilla de estado rota (bloque morado fuera de la cabecera), revisar el color de cada estado con contraste AA y estilo "Banca moderna", usar "Neto pagado" solo en DISBURSED y evitar que el id y la pastilla se pisen.
- Objetivo: PDF de negociación legible en todos los estados, sin cambiar contrato ni cifras.
- Resultado: la pastilla es una tabla interior de una fila (17 pt, fondo suave, texto oscuro, sin bordes). PdfStatus tiene Color, Background y NetLabel. Etiqueta: DISBURSED "Neto pagado"; CANCELLED, CLOSED y EXPIRED "Neto"; el resto "Neto a recibir". La lista ya usaba "Neto". Columnas de cabecera 9.6 / 4.4 / 4.0 cm.
- Verificación: dotnet build backend/ProntoPago.sln 0 advertencias; dotnet test (UnitTests, filtro MigraDoc|Pdf) 42/42. PDF de prueba por estado en %TEMP%\prontopago-pdf-status. No se abrió ningún PDF en un visor.

## Decisión del candidato

