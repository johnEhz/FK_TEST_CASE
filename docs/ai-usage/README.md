# Borradores de uso de IA (uno por ítem)

Cada agente deja aquí `docs/ai-usage/<id-del-ítem>.md` antes de reportar `done`. El
candidato consolida estas entradas en `AI_USAGE.md`, completa "Decisión del candidato" y
"Cómo lo verificó (candidato)", y descarta lo que no refleje lo que realmente pasó.

Nadie inventa entradas ni resultados: si algo no se ejecutó, se escribe que no se ejecutó.

## Plantilla

```markdown
# <ID> — <título del ítem>

- Fecha y hora:
- Herramienta y modelo: Kiro Crew / <agente pp-*> / <modelo si se conoce>
- Prompt recibido (seed, anonimizado):
  > ...
- Objetivo y contexto entregado: (archivos leídos, reglas aplicadas)
- Resultado: (qué produjo; rutas y commit)
- Verificación hecha por el agente: (comandos ejecutados y resultado, revisiones)
- Dudas o errores detectados en el propio trabajo:
- Decisión del candidato: <lo completa el humano>
- Cómo lo verificó el candidato: <lo completa el humano>
```
