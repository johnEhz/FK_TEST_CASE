# Uso de IA

Registro cronológico de las interacciones relevantes con IA (sección 6 del enunciado).
Los borradores por ítem que dejan los agentes están en `docs/ai-usage/`; el candidato los
consolida aquí y completa sus decisiones y verificaciones.

---

## 1. Configuración de la orquestación de agentes (antes de implementar)

| Campo | Contenido |
|---|---|
| Fecha | 2026-12-21 |
| Herramienta | Kiro IDE, agente Kiro (modelo Claude Opus 5.5), sobre una instalación local de Kiro Crew. |
| Prompt | "MISIÓN: Crear y configurar toda la orquestación de Kiro Crew". Pedía: inspeccionar repositorio y configuración de Kiro sin inventar propiedades; usar el Conductor nativo; crear cinco agentes (Business Analyst, Solution Architect, Backend .NET 8, Frontend Angular 17+, QA & Security) con responsabilidades, entregables y prohibiciones; cuatro skills (`financial-domain`, `dotnet-backend`, `distributed-systems`, `quality-security`); cuatro steering (`project-context`, `architecture`, `coding-standards`, `business-rules` con RN-01..RN-20 literales); un plan de siete fases con dependencias; doce reglas de coordinación; prioridades de tiempo; validación final; **no implementar todavía la aplicación**. Se adjuntó el PDF del enunciado. (Resumen; el texto completo lo conserva el candidato.) |
| Objetivo y contexto | Preparar agentes, skills, steering y plan de Conductor para desarrollar la prueba con IA de forma controlada. Contexto entregado: el PDF del enunciado (datos ficticios), el stack obligatorio, las reglas de coordinación y las prioridades. No se entregaron credenciales ni datos reales. |
| Resultado | Transcripción del enunciado en `docs/source/prueba-tecnica.md`; steering en `.kiro/steering/` (los cuatro pedidos más `orchestration.md` con las reglas de coordinación, porque el Conductor nativo solo recibe archivos de `.kiro/steering/`); skills en `.kiro/skills/`; agentes `pp-*` en `.kiro/agents/` con prompts en `.kiro/agents/prompts/`; plan, meta y guía en `.kiro/orchestration/`; scripts de instalación y validación; `.gitignore`. |
| Decisión del candidato | *(pendiente: completar por el candidato — qué aceptó, qué modificó, qué descartó y por qué)* |
| Cómo se verificó | El agente leyó la especificación instalada de `kirocrew-conductor` y `kirocrew-worker` y el código del resolver de Kiro Crew; ejecutó `crew_resolve_check.py` con el Python de Kiro Crew (los cinco agentes resuelven desde el repositorio con su prompt; sin `resources` ni ledger); probó la instalación de usuario en una carpeta temporal (los cinco resuelven con `resources` y `kirocrew-work`); ejecutó `validate-orchestration.ps1` (sin errores); recalculó con `decimal` de .NET los vectores del Anexo B y los derivados de la skill financiera. *(El candidato debe agregar su propia revisión.)* |

---

## Errores de la IA

Detectados durante la interacción 1 (se completan con los de las siguientes):

1. **Supuesto de configuración que no se cumple en Kiro Crew.** Lo natural era declarar
   steering y skills en `resources` de los agentes del repositorio. Al leer el resolver
   instalado (`PROJECT_SPEC_HONOURED_KEYS`) y ejecutarlo se comprobó que Kiro Crew descarta
   `resources`, `mcpServers` y permisos de agentes definidos en un checkout. Corrección: los
   prompts piden leer steering y skills por ruta, y se agregó la instalación a nivel de
   usuario (Ruta A) para tener `resources` y reporte al ledger.
2. **Documentación contradictoria.** La documentación oficial dice en un lugar que los
   agentes personalizados heredan el steering y en otro que no. Se resolvió declarándolo
   explícitamente en cada agente y verificando con el resolver real.
3. **Errores del propio script, detectados al ejecutarlo:** salida con caracteres no
   representables en la consola de Windows (`UnicodeEncodeError`), acentos mal leídos por
   PowerShell 5.1 en un script sin BOM, y un falso positivo del validador (`pp-verify`).
   Los tres se corrigieron y se volvió a ejecutar.

## Protección de información

- Solo datos ficticios del Anexo A. No se pegaron credenciales, tokens ni datos reales.
- Al inspeccionar `~/.kiro/crew` no se leyeron archivos de secretos (`.local_secret`,
  `token_signing.key`, almacenes de confianza); de `config.json` solo se listaron claves
  no sensibles.
- `.gitignore` excluye `.env`, bases locales y artefactos; los secretos de desarrollo
  irán por variables de entorno y `.env.example` solo tendrá marcadores.

## Reflexión

*(pendiente: completar por el candidato al final, con ejemplos concretos de este trabajo)*
