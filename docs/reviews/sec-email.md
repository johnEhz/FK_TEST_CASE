# SEC-EMAIL: recordar el correo en el login

Alcance: solo diseño. Base: `origin/release` 7d132eb. Leído: `frontend/src/app/core/auth/**` (el token y el correo ya viven en `sessionStorage`, clave `pp.session`), `docs/security-review.md`, `AuthService.cs` (backend).

## Opciones

| Opción | XSS | Equipo compartido | Enumeración de cuentas | Privacidad |
|---|---|---|---|---|
| Nada | Sin dato nuevo | Sin riesgo | Sin riesgo | Mejor |
| `sessionStorage` (pestaña) | Un XSS lee el correo. Ya lee el token, el riesgo no crece. | Se borra al cerrar la pestaña | Bajo | Bueno |
| `localStorage` | Igual, pero dura meses | El siguiente usuario ve el correo | Medio: revela quién usó el equipo | Peor |
| Cookie | Sin `HttpOnly` es igual a `localStorage`. Con `HttpOnly` Angular no la lee. | Igual a `localStorage` | Viaja en cada petición | Peor, y exige tratar la cookie en el backend |

## Recomendación

**Guardar el correo en `sessionStorage`, clave propia `pp.email`, separada de `pp.session`.**

- Guardar solo el correo. Nunca contraseña ni token en esta clave.
- Casilla "Recordar mi correo": **desmarcada** por defecto. El usuario decide.
- Se borra al cerrar sesión, al desmarcar la casilla y al enviar el login con la casilla desmarcada. `logout()` ya limpia `pp.session`, `pp.idem.*` y `pp.quote`: agregar `pp.email` solo si la casilla está desmarcada.
- Al abrir el login se rellena el campo con `pp.email`. No se muestra si el correo existe.
- Campos: `autocomplete="username"` en el correo y `autocomplete="current-password"` en la contraseña. Así el gestor de contraseñas del navegador hace el trabajo de recordar la clave, no la app.
- Mensaje de error único para fallo de login: "Correo o contraseña incorrectos". Sin distinguir causa. Mensaje distinto solo para 429 ("Demasiados intentos, espera un momento").
- No usar `localStorage` ni cookie: dan persistencia que la prueba no pide y suben el riesgo en equipo compartido.

## Reglas para el backend del login

1. **Mismo mensaje y mismo código** (`401 INVALID_CREDENTIALS` o el que defina el contrato) para correo inexistente, contraseña mala y usuario inactivo.
2. **Mismo tiempo.** `AuthService.cs` ya llama `hasher.Verify(password, user?.PasswordHash)` con hash nulo. Verificar con una prueba que `Verify` con hash nulo ejecuta un PBKDF2 completo (hash ficticio fijo). Medir ambos casos: la diferencia debe ser pequeña frente al costo del hash.
3. **Límite de intentos.** Hoy no hay limitador en el código (búsqueda de `RateLimiter` y `Lockout` en `backend/src`: sin resultados). Agregar `AddRateLimiter` de ASP.NET Core en `POST /auth/login`: ventana fija, por IP y por correo normalizado (por ejemplo 5 intentos por minuto). Respuesta `429` con `Retry-After`, mismo formato de error, con `correlationId`.
4. **Sin bloqueo permanente de la cuenta.** Un bloqueo largo deja que un tercero deje fuera a un proveedor. Usar retardo creciente o ventana corta.
5. **Auditoría y logs.** Registrar el fallo con `correlationId`, sin la contraseña. El correo en el log va enmascarado (`p***@demo.test`).
6. **El 429 no depende de que el correo exista.** Se cuenta igual para correos inexistentes.
7. **Pruebas** para el ítem que lo implemente: mismo cuerpo y estado para ambos fallos; 6.º intento seguido devuelve 429; sin contraseña ni token en `sessionStorage` tras el login con casilla marcada (solo `pp.email` y `pp.session`).

## Riesgo residual

Un XSS lee el correo y el token por igual. La defensa es la CSP de nginx ya aprobada, no esta decisión. Esta revisión no se ejecutó contra código nuevo: es de diseño.
