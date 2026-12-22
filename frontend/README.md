# Frontend de Pronto pago (Angular 21)

Cliente de la API de `docs/api/`. No calcula dinero: muestra los valores del backend con `CurrencyPipe` USD.

## Comandos (desde `frontend/`)

```powershell
npm ci             # sin legacy-peer-deps; el lock está completo
npx ng build
npx ng test --watch=false   # Vitest con jsdom, sin navegador
npx ng serve       # http://localhost:4200 (la API en http://localhost:5080)
```

La base de la API está en `src/app/core/api/api-config.ts` (`API_BASE_URL`).

## Estructura

| Ruta | Qué tiene |
|---|---|
| `src/app/core/api/` | Tipos del contrato, cliente HTTP y lectura de errores |
| `src/app/core/auth/` | Sesión en `sessionStorage` y guardas por rol |
| `src/app/core/http/` | Interceptor (`Authorization`, `Idempotency-Key`, `X-Correlation-Id`) y almacén de claves por intento |
| `src/app/features/` | Ingreso, facturas (proveedor) y cupo (operador) |
| `src/app/shared/` | Panel de cupo y alerta de error |
