# FIX-BE-R3 (pp-backend-engineer)

- Herramienta/modelo: Kiro Crew worker, modelo automatico.
- Seed: corregir R3-B1 de docs/reviews/rev-r3.md: mensaje de ?page=abc debe ser "The value 'abc' is not valid." sin cambiar JSON ni contrato.
- Resultado: ModelErrors.ToField quita " for <Propiedad>" con un regex generado; prueba de integracion para page=abc y pageSize=abc.
- Verificacion: dotnet build 0 advertencias; dotnet test 79 unit + 114 integration + 63 acceptance (2 omitidas), 0 fallos.
