# sum-fe: resumen de selección (ADR-028), carreras, carga al simular y cupo insuficiente

- **Herramienta y modelo**: Kiro Crew, agente pp-frontend-engineer, modelo Auto.
- **Prompt recibido (anonimizado)**: rama feature/frontend-sum desde release, fusión local de fix-tip-float y docs/sum-arch. Pasar selection-summary a POST con `{invoiceIds}` sin Idempotency-Key; cancelar peticiones viejas; modal ¿Simular? con skeleton hasta que llegue el resumen; modal abierto con botón cargando hasta la cotización; quitar el skeleton de la lista; aviso de cupo insuficiente (diseño A) con `shortfall` del backend y Confirmar deshabilitado.
- **Objetivo**: corregir tres defectos vistos en capturas del usuario (disponible negativo con texto confuso, modal sin cifras, skeleton dentro de la lista) sin calcular dinero en el cliente.
- **Resultado**: servicio POST, interceptor sin clave para esa ruta, tipos con `shortfall`, `hasShortfall` y `limitingProjection` solo comparan. El modal usa `preConfirm` de SweetAlert2 (spinner, botones deshabilitados, error con correlationId sin cerrar). Aviso verde/rojo en cotización, modal y panel. Confirmar queda deshabilitado con shortfall > 0.
- **Verificación**: `npx ng build` sin errores; `npx ng test --watch=false`: 58 archivos, 276 pruebas verdes. No se probó en navegador real ni con red lenta real.

## Decisión del candidato

