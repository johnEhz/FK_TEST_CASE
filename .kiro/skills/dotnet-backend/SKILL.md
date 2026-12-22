---
name: dotnet-backend
description: Buenas practicas para la API .NET 8 / C# / ASP.NET Core Web API del pronto pago - arquitectura por capas, separacion de responsabilidades, inyeccion de dependencias, manejo global de errores con formato estable, validacion, configuracion, OpenAPI, migraciones y pruebas unitarias y de integracion con xUnit y WebApplicationFactory. Usar al crear, modificar, revisar o probar codigo en backend/.
---

# dotnet-backend

## Cuándo usar esta skill

- Al crear la solución, un endpoint, un servicio de aplicación, una entidad o una migración.
- Al escribir pruebas unitarias o de integración del backend.
- Al revisar código backend (QA, arquitecto).

Complementa `.kiro/steering/coding-standards.md` (reglas de estilo) y
`.kiro/steering/architecture.md` (invariantes). Para concurrencia, idempotencia y
desembolso usar también la skill `distributed-systems`; para cálculos, `financial-domain`.

## 1. Estructura recomendada (ajustar a lo que apruebe el ADR)

```
backend/
  ProntoPago.sln
  src/
    ProntoPago.Domain/          entidades, value objects, máquina de estados, cálculos. Sin dependencias externas.
    ProntoPago.Application/     casos de uso, puertos (IClock, ITreasuryGateway, repositorios), DTO internos.
    ProntoPago.Infrastructure/  EF Core/DbContext, migraciones, semilla, tesorería simulada, outbox, idempotencia.
    ProntoPago.Api/             Program.cs, endpoints/controladores, auth, middleware, OpenAPI, BackgroundService.
  tests/
    ProntoPago.UnitTests/         dominio y aplicación sin base de datos.
    ProntoPago.IntegrationTests/  WebApplicationFactory + base real del ADR.
    ProntoPago.AcceptanceTests/   escenarios ES-01..ES-12 (dueño: QA; backend solo crea el esqueleto).
```

Reglas: `Domain` no referencia nada; `Application` referencia `Domain`;
`Infrastructure` referencia `Application`; `Api` compone todo. Una clase por archivo.
Sin repositorio genérico: un repositorio o consulta por necesidad real.

## 2. Program.cs y DI

- Registrar por capa con extensiones: `builder.Services.AddApplication().AddInfrastructure(builder.Configuration)`.
- Opciones tipadas con validación al inicio:
  `services.AddOptions<TreasuryOptions>().Bind(cfg.GetSection("Treasury")).ValidateDataAnnotations().ValidateOnStart();`
- Reloj: registrar un `TimeProvider` (en .NET 8 existe `TimeProvider.System`); con
  `Clock:FixedNow` configurado, registrar una subclase mínima de `TimeProvider` que
  sobrescribe `GetUtcNow()` (en pruebas sirve `FakeTimeProvider` del paquete
  `Microsoft.Extensions.TimeProvider.Testing`). Nada llama a `DateTime.Now`.
- `Program` debe ser accesible para pruebas: `public partial class Program { }` al final.
- Ruta de salud anónima (`/health`) y todo lo demás con `RequireAuthorization()` por
  defecto (`FallbackPolicy` autenticada).

## 3. Endpoints

- Minimal APIs agrupadas (`app.MapGroup("/api/...")`) o controladores; elegir uno y
  mantenerlo. Rutas, verbos y cuerpos exactamente como en `docs/api/`.
- Los DTO de entrada solo traen identificadores (`invoiceIds`, `quoteId`). El proveedor
  y el rol salen de los claims.
- Respuesta 202 o 201 en confirmar sin esperar el desembolso (RF-03).
- Paginación de listados con `page`/`pageSize` acotados y orden estable.

## 4. Errores con formato estable

- Un único manejador (`IExceptionHandler` de .NET 8 o middleware) que traduce
  excepciones de dominio/aplicación a `ProblemDetails` con extensiones: `code`,
  `correlationId`, `errors` (por campo) o `invoices` (motivo por factura).
- Tabla de códigos en `docs/api/errors.md`; el código no inventa códigos fuera de ella.
- Mapeo típico: validación 400; sin token o token inválido/vencido 401; rol incorrecto
  403; no encontrado o ajeno 404 (sin revelar existencia); no elegible / cupo
  insuficiente / cotización vencida / transición no permitida 409 o 422 según ADR; falta
  de `Idempotency-Key` 400; clave reutilizada con otro contenido 422 o 409; solicitud
  idéntica en proceso 409. Cada caso con **código distinto**.
- Nunca devolver `exception.Message` de infraestructura ni trazas de pila.

## 5. Validación

- Validar forma en el borde (tamaño del lote 1..50, ids no vacíos, sin repetidos)
  con validación propia o FluentValidation si el ADR la acepta.
- Reglas de negocio en el dominio, que devuelve un resultado con motivos por factura,
  no excepciones genéricas.

## 6. Persistencia

- Migraciones versionadas en `Infrastructure`. Semilla del Anexo A cargable con un comando
  documentado (por ejemplo `dotnet run --project src/ProntoPago.Api -- seed`), idempotente.
- Columnas de dinero `decimal(18,2)`; tasas `decimal(9,6)`.
- Restricciones en base de datos para lo que no puede romperse: unicidad de clave de
  idempotencia, de referencia de pago, de factura en negociación activa (o reserva
  condicional), cupo con chequeo no negativo cuando el motor lo permita.
- Transacción explícita en confirmar, cancelar, cerrar y en cada transición del worker.

## 7. Pruebas

- xUnit + FluentAssertions (o `Assert` nativo). Nombre `Metodo_Condicion_Resultado`.
- Unitarias: vectores del Anexo B y derivados, días hábiles, tasas por tramo, máquina de
  estados (todas las transiciones válidas y una muestra de inválidas).
- Integración: `WebApplicationFactory<Program>` con reloj fijo `2026-03-02T10:00:00-05:00`,
  base aislada por prueba o por clase, token generado con la clave de prueba.
- Concurrencia: lanzar N solicitudes con `Task.WhenAll` sobre el `HttpClient` de la
  fábrica y comprobar en base de datos (no solo en respuestas).
- Ejecutar con `dotnet test backend/ProntoPago.sln` y adjuntar el resumen (totales,
  fallidas, commit) como evidencia.

## 8. Estructura y EF Core (obligatorio)

- EF Core es el único acceso a datos: `DbContext`, `DbSet`, LINQ y `ExecuteUpdateAsync`
  con `Where` para escrituras condicionales. La reserva de cupo sigue siendo condicional
  y atómica en la base.
- Entidades, configuraciones, enums, mappers y DTO van separados, un tipo público por
  archivo, con el nombre del tipo. No se mezclan entidades ni responsabilidades.
- Configuración con `IEntityTypeConfiguration<T>` aplicada con `ApplyConfigurationsFromAssembly`.
- Mappers entidad <-> dominio y dominio <-> DTO en clases propias; nunca en controladores
  ni repositorios.
- Migraciones con `dotnet ef migrations add`; SQL crudo solo para triggers de auditoría
  o índices parciales, con `// shortcut:` o ADR.

```
src/
  ProntoPago.Domain/
    Enums/            NegotiationStatus.cs
    Negotiations/     Negotiation.cs, NegotiationStateMachine.cs
  ProntoPago.Application/
    Ports/            IClock.cs, ITreasuryGateway.cs
    Mappers/          NegotiationDtoMapper.cs
  ProntoPago.Infrastructure/
    Persistence/
      AppDbContext.cs
      Entities/         NegotiationEntity.cs, InvoiceEntity.cs
      Configurations/   NegotiationEntityConfiguration.cs
      Mappers/          NegotiationEntityMapper.cs
      Migrations/
  ProntoPago.Api/
    Contracts/        QuoteRequest.cs, QuoteResponse.cs
    Controllers/      NegotiationsController.cs
```

## Errores que debe evitar

- Lógica de negocio en controladores o en `DbContext`.
- `DateTime.Now`/`UtcNow`, `double`/`float`, `Math.Round` sin modo.
- Capturar `Exception` y continuar en silencio; `async void`; `.Result`/`.Wait()`.
- Confiar en `[Authorize]` sin comprobar que el recurso pertenece al proveedor del token.
- Devolver 403 a un proveedor que pide un recurso ajeno (revela que existe): usar la
  misma respuesta que para inexistente.
- Registrar el cuerpo completo de solicitudes con tokens o claves.
- Cambiar rutas o campos respecto de `docs/api/` sin aprobación.
- Pruebas que pasan por casualidad: comprobar el estado en base de datos, no solo el código HTTP.
