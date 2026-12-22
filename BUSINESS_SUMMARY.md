# Resumen para negocio: Pronto pago de facturas

## Qué resuelve

Un proveedor vende a una gran empresa (el pagador) y la factura vence en semanas o meses. Con Pronto pago, el proveedor puede cobrar hoy una factura ya aprobada. El banco le adelanta el dinero y descuenta un costo por el tiempo que falta. Al vencimiento, el banco cobra al pagador.

El banco fija un **cupo** para cada pagador: el máximo que está dispuesto a adelantar por sus facturas. La plataforma cuida ese tope.

## Cómo se usa

1. **El proveedor entra** y ve sus facturas. Cada una dice si se puede adelantar y, si no, por qué.
2. **Simula**: elige una o varias facturas (hasta 50) y ve cuánto recibiría. No se reserva nada. La oferta vale 15 minutos y se cancela sola si cambia el día hábil.
3. **Confirma**: el sistema vuelve a revisar todo y reserva el cupo y las facturas en un solo paso. O se acepta todo, o no se acepta nada, y se explica el motivo de cada factura.
4. **El banco paga** al proveedor por un sistema de tesorería. El proveedor ve el avance y puede cancelar mientras el pago no haya empezado.
5. **Si algo falla**, un operador del banco reintenta el pago o cierra el caso.

## Cuánto cuesta el adelanto

Para cada factura, con el valor en dólares:

| Concepto | Regla |
|---|---|
| Fecha de pago | Hoy si es día hábil (lunes a viernes, sin festivos). Si no, el siguiente día hábil. |
| Plazo | Días entre esa fecha y el vencimiento. Debe estar entre 10 y 120 días. |
| Descuento | Valor × tasa anual × plazo ÷ 360. La tasa sube con el plazo: 9,00 % (10 a 30 días), 10,50 % (31 a 60), 12,00 % (61 a 90), 13,50 % (91 a 120). |
| Comisión | La mayor entre 2,00 y el 0,5 % del valor. |
| Lo que recibe el proveedor | Valor − descuento − comisión. Debe ser mayor que cero. |

Ejemplo: una factura de 10.000,00 que vence en 45 días paga 131,25 de descuento y 50,00 de comisión. El proveedor recibe 9.818,75. Las cifras se redondean una sola vez por factura, y el valor mínimo de una factura es 100,00.

## Qué protege la plataforma

- **El cupo nunca se pasa.** Aunque muchas personas confirmen al mismo tiempo, el cupo disponible no baja de cero. El cupo reservado cuenta el valor de las facturas, no lo que se paga.
- **Nadie cobra dos veces.** Un pago ocurre como máximo una vez, aunque haya reintentos, mensajes repetidos o respuestas perdidas. Si el banco no responde, el sistema primero averigua si el pago ya se hizo. Nunca paga a ciegas.
- **Un doble clic no duplica nada.** Repetir la misma solicitud devuelve la misma respuesta y no crea efectos nuevos.
- **Cada proveedor ve solo lo suyo.** Pedir una factura ajena se responde igual que pedir una que no existe.
- **Todo deja huella.** Cada cambio de estado y cada movimiento de cupo queda en un registro que nadie puede editar ni borrar.
- **El cliente no manda cifras.** La pantalla solo envía qué facturas quiere; los montos, tasas y estados los calcula el servidor.

## Ciclo de una negociación

| Estado | Significa | Cupo y facturas |
|---|---|---|
| Cotizada | Oferta simulada, vigente 15 minutos | No se reservan |
| Confirmada | El proveedor aceptó | Reservados |
| Desembolsando | El banco está pagando | Reservados |
| Desembolsada | Pago hecho | El cupo pasa a "utilizado"; las facturas quedan negociadas |
| Falló el desembolso | Reintentos agotados o rechazo | Siguen reservados hasta que el operador decida |
| Cancelada, cerrada o vencida | No hubo pago | Se libera todo |

## Qué pasa cuando el banco falla

- **Error pasajero**: el sistema reintenta hasta 3 veces, esperando más cada vez.
- **Rechazo definitivo**: no se reintenta. El caso queda para el operador.
- **Sin respuesta**: el resultado es desconocido. Se consulta al banco con la referencia del pago y se actúa según lo que diga.
- **Caída del sistema a mitad del pago**: al volver, el sistema retoma el trabajo pendiente y consulta primero si el pago ya salió.
- **Operador**: puede reintentar o cerrar. No puede cerrar un caso si el pago pudo haberse aplicado, para no liberar cupo de un dinero que ya salió.

## Qué incluye esta entrega

Cubre las reglas de negocio, la API, la pantalla del proveedor y la vista de cupo del operador. Tiene tesorería simulada con registro de pagos, datos de ejemplo ficticios y pruebas automáticas de los casos del enunciado: cálculo exacto, cupo bajo concurrencia, repeticiones, fallas del banco y reinicios.

## Qué no incluye

- Identidad real de usuarios: el ingreso es de demostración.
- Cobro al pagador al vencimiento, contabilidad, reportes, otras monedas, firma electrónica.
- Despliegue en la nube. Hay un diseño propuesto para AWS, sin código.
- Mejoras para producción ya identificadas: límite de intentos de ingreso, alarma de pagos atascados, paginación de listas.

## Dónde seguir leyendo

Para ejecutarlo: [README.md](README.md). Para el detalle técnico: [ARCHITECTURE.md](ARCHITECTURE.md). Para los supuestos que se tomaron donde el enunciado no decía: [docs/assumptions.md](docs/assumptions.md).
