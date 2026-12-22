# Revisión FIX-FE-2 (feature/frontend-fix-fe-2 @7bf410b)

Revisor: pp-qa-security (VAL-1). Base: release @e6b4477. Lectura del diff y comprobación en el contenedor real.

## Veredicto

**Aprobado.** Sin hallazgos críticos, altos ni medios. Cierra M-02 de REV-BE-4.

## Qué cambia

`frontend/angular.json`, configuración `production`: `optimization.styles.inlineCritical = false` (scripts y fuentes igual que antes). Más `docs/ai-usage/fix-fe-2.md`. 2 archivos, +15 -1.

## Causa que corrige

Con `inlineCritical` activo, Angular inserta `<link rel="stylesheet" media="print" onload="this.media='all'">`. La CSP `script-src 'self'` bloquea ese `onload`, y la página queda sin estilos.

## Evidencia

| Comprobación | Resultado |
|---|---|
| `ng build` (producción) con la fusión local | Correcto |
| `index.html` generado | `<link rel="stylesheet" href="styles-5X7YNRWU.css">`, sin `onload`, sin `<style>` |
| Imagen Docker `prontopago-web:local` reconstruida | `GET /` 200; `GET /styles-5X7YNRWU.css` 200, `text/css`, 3075 bytes |
| CSP servida | `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self' http://localhost:5080; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'` |
| Cabeceras | `X-Content-Type-Options: nosniff` presente |
| `ng test --watch=false` | 16 archivos, 58 pruebas, todas verdes |

## Observaciones (no bloquean)

- **Baja (informativa), `frontend/nginx-security-headers.conf:7`:** `style-src` conserva `'unsafe-inline'`. Los scripts no lo tienen, que era lo pedido. Angular escribe estilos de componentes en `<style>` en tiempo de ejecución; quitarlo exige `ngCspNonce`. Aceptable para esta entrega.
- Una captura visual no se tomó: la comprobación es por la hoja de estilos servida y el HTML sin `onload`, no por un navegador.

Dueño de cualquier ajuste: `pp-frontend-engineer`.
