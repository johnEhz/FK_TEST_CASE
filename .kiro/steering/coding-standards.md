---
inclusion: fileMatch
fileMatchPattern: ["backend/**", "frontend/**", "docs/requests/**"]
---

# Estándares de desarrollo (C# y Angular)

Los agentes `pp-backend-engineer`, `pp-frontend-engineer` y `pp-qa-security` reciben
este archivo explícitamente en su configuración. En sesiones normales del IDE se
incluye al trabajar en `backend/`, `frontend/` o `docs/requests/`.

## Comunes

- Cambio mínimo y completo. Sin código "para después", sin dependencias nuevas para
  pocas líneas, sin refactors no pedidos.
- Nombres de dominio en inglés en el código (`Invoice`, `Negotiation`, `Quote`,
  `CreditLine`); textos visibles para el usuario en español.
- Ningún secreto en el código ni en archivos versionados. Configuración por variables
  de entorno; `.env.example` solo con valores ficticios evidentes.
- Ningún dato real. Solo los datos ficticios del Anexo A.
- Commits pequeños, en español o inglés, en modo imperativo, que digan qué y por qué
  (`feat(backend): reserva atómica de cupo con actualización condicional`). Prefijos:
  `feat`, `fix`, `test`, `docs`, `chore`, `refactor`. Nunca `git add -A` ni
  `git commit -a`: se agregan solo las rutas propias del ítem.
- Un atajo conocido lleva comentario: `// shortcut: <límite>, <cuándo mejorarlo>`.

## C# / .NET 8

- `net8.0`, `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`,
  `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` en proyectos de producción.
- **Dinero:** `decimal` siempre. Prohibido `double` y `float` en montos, tasas o
  cálculos financieros (también en DTO, columnas y pruebas). Redondeo con
  `Math.Round(x, 2, MidpointRounding.AwayFromZero)` sobre valores positivos, aplicado
  una sola vez por factura y por componente (descuento, comisión). Nunca el redondeo por
  defecto de `Math.Round` (es bancario).
- Tasas como `decimal` en fracción (`0.105m`), con el porcentaje solo para mostrar.
- Fechas de negocio con `DateOnly`; instantes con `DateTimeOffset`. Nunca
  `DateTime.Now` ni `DateTime.UtcNow`: usar el `TimeProvider`/`IClock` inyectado.
- Inyección de dependencias por constructor. Sin service locator. Registros agrupados
  por capa en métodos de extensión (`AddApplication`, `AddInfrastructure`).
- `async`/`await` de punta a punta, `CancellationToken` en toda operación de E/S. Nunca
  `.Result` ni `.Wait()`.
- Validación de entrada en el borde (DTO); reglas de negocio en el dominio. Las
  excepciones de dominio se traducen a la respuesta de error estable en un único
  manejador global; nunca se filtran trazas de pila al cliente.
- EF Core (si el ADR lo elige): migraciones versionadas; columnas de dinero con
  precisión explícita (`HasPrecision(18, 2)` o mayor para intermedios); concurrencia con
  token de fila o escritura condicional; consultas filtradas por proveedor en el
  servidor.
- Logs estructurados con plantilla (`logger.LogInformation("Negotiation {NegotiationId} ...", id)`),
  con `correlationId` en el ámbito. Nunca registrar tokens, contraseñas ni la clave de firma.
- Pruebas: xUnit. Nombre `Metodo_Condicion_Resultado`. Unitarias del dominio sin base
  de datos; integración con `WebApplicationFactory` y la base real del ADR. Los
  vectores del Anexo B son pruebas obligatorias.

### Estructura y EF Core (obligatorio, verificable en revisión)

- **EF Core es el único acceso a datos**: `DbContext`, `DbSet`, LINQ y
  `ExecuteUpdateAsync` con `Where` para escrituras condicionales. Sin Dapper ni ADO.NET
  directo. Las invariantes de `architecture.md` siguen iguales (reserva de cupo
  condicional y atómica en la base, dentro de la transacción).
- **Entidades de persistencia** en `Infrastructure/Persistence/Entities/`, una por
  archivo. No se mezclan con el modelo de dominio ni con los DTO.
- **Configuración** con `IEntityTypeConfiguration<T>` en
  `Infrastructure/Persistence/Configurations/`, una clase por archivo, aplicada con
  `modelBuilder.ApplyConfigurationsFromAssembly(...)`. Sin `OnModelCreating` con
  configuración en línea.
- **Enums** en su propio archivo (`Domain/Enums/` o la carpeta del agregado).
- **Mappers** en clases propias (`Mappers/`): entidad <-> dominio y dominio <-> DTO.
  Prohibido mapear dentro de controladores, endpoints o repositorios.
- **DTO** de request y response en `Api/Contracts/`, uno por archivo.
- **Un tipo público por archivo**, y el archivo se llama como el tipo.
- **Migraciones** generadas con `dotnet ef migrations add`. SQL crudo solo para lo que EF
  no expresa (triggers de auditoría, índices parciales), con comentario `// shortcut:`
  o justificación en el ADR.
- No mezclar responsabilidades: el controlador no contiene reglas ni acceso a datos; el
  dominio no conoce EF; la entidad de persistencia no tiene lógica de negocio.

## Angular 17+

### Estructura y generación (obligatorio, verificable en revisión)

- Componentes, servicios, guardas, interceptores y pipes se crean con Angular CLI:
  `ng g c`, `ng g s`, `ng g guard`, `ng g interceptor`, `ng g pipe`.
- **Prohibido `template:` y `styles:` en línea**. Cada componente usa `templateUrl` y
  `styleUrl` con archivos `.html` y `.css` aparte.
- Estructura de carpetas:
  - `core/`: `api/` (tipos y cliente del contrato), `auth/`, `interceptors/`, `guards/`.
  - `shared/`: `components/` y `pipes/` reutilizables.
  - `features/<feature>/`: `pages/`, `components/`, `services/`.
- Los componentes de presentación no usan `HttpClient`; reciben datos por `input()` o
  `@Input` y emiten por `output()` o `@Output`. Solo servicios (y páginas contenedoras)
  llaman a la API.
- **Pipes para conversiones de presentación**: estado de negociación a texto en español,
  motivo de no elegibilidad, porcentaje de tasa, fechas, cuenta regresiva. Solo
  formatean; nunca calculan dinero.

- Componentes standalone, `ChangeDetectionStrategy.OnPush`, señales o `async` pipe.
  TypeScript `strict: true`.
- **El frontend no calcula dinero.** Muestra los valores tal como los devuelve el
  backend (formateados con `CurrencyPipe` `'USD'`). No suma, no redondea, no aplica tasas.
- El cliente envía solo identificadores de facturas. Nunca montos, tasas, estados ni
  rol. La visibilidad de botones por rol es comodidad visual; la autorización la decide
  el backend.
- Tipos TypeScript del contrato en un solo lugar (`core/api/`), derivados de
  `docs/api/`. No se inventan campos ni rutas.
- Un `HttpInterceptor` agrega `Authorization`, `Idempotency-Key` (solo en escrituras) y
  `X-Correlation-Id`. La `Idempotency-Key` de una confirmación se genera una vez por
  intento lógico del usuario y se conserva (por ejemplo en `sessionStorage`) para
  reintentos y recargas.
- Anti doble envío: botón deshabilitado mientras hay una solicitud en curso, más la
  misma clave de idempotencia en el reintento.
- Cada vista tiene estado de carga, de error (con el mensaje del backend y el
  `correlationId`) y de vacío.
- Accesibilidad: `label` asociado a cada control, navegación por teclado, foco visible,
  contraste AA, regiones `aria-live="polite"` para cambios de estado y errores.
- Responsive: usable en 360 px de ancho y en escritorio.
- Token JWT en memoria o `sessionStorage`; nunca en `localStorage` junto con datos
  sensibles. Cierre de sesión limpia el estado.
- Pruebas: las que trae Angular CLI para servicios y componentes con lógica
  (interceptor, anti doble envío, guardas).
