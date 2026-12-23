# Uso de IA: REV-N2

- Herramienta y modelo: Kiro (agente pp-qa-security), modelo seleccionado por el servidor (Auto).
- Prompt recibido (anonimizado): revisar FIX-N2 (tooltip en flujo) en `test/rev-n2`: N-04 a 1280 px, N-05 a 360 px, regresiones, estructura; ng test de tooltip y facturas; capturas; compose aparte con reloj Frozen; informe y borrador de IA.
- Objetivo: confirmar que el tooltip ya no tapa texto sin romper hover, foco, toque ni Escape.
- Resultado: `docs/reviews/rev-n2.md`. Veredicto no concluyente. 28 de 28 pruebas ng OK. Las capturas no se hicieron por memoria baja; se sospecha un parpadeo con hover (R-01).
- Verificación: ng test ejecutado; compose levantado y apagado con `down -v`; revisión estática del diff.
- Decisión del candidato:
