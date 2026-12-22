# Orquestación con Kiro Crew: guía de activación

Este directorio configura el trabajo del proyecto para el **Conductor nativo de Kiro Crew**
(`kirocrew-conductor`, el agente que Kiro Crew usa en modo Conductor; en esta máquina
`~/.kiro/crew/crew-mode-conductor.json` lo confirma). No se crea ningún agente
"Conductor" propio.

| Archivo | Para qué |
|---|---|
| `conductor-goal.md` | Meta (< 1800 caracteres) que se pega en Conductor. |
| `execution-plan.md` | Fases, ítems, dueños, dependencias, puertas, aceptaciones y presupuestos. |
| `../steering/orchestration.md` | Reglas de coordinación. Conductor las recibe solo: su spec carga `file://.kiro/steering/**/*.md`. |
| `../agents/pp-*.json` + `../agents/prompts/*.md` | Los cinco especialistas. |
| `../skills/*/SKILL.md` | Skills `financial-domain`, `dotnet-backend`, `distributed-systems`, `quality-security`. |
| `scripts/validate-orchestration.ps1` | Validación de toda la configuración (solo lectura). |
| `scripts/install-user-agents.ps1` | Ruta A: instala los agentes a nivel de usuario. |
| `scripts/crew_resolve_check.py` | Pregunta al resolver instalado de Kiro Crew cómo resuelve cada agente. |

## Cómo resuelve Kiro Crew un agente (comprobado en la instalación local)

Conductor despacha con `session_create`/`work_dispatch` y un `agent` explícito. Kiro Crew
busca ese nombre primero en `~/.kiro/agents/` y, si no existe, en `<carpeta>/.kiro/agents/`.

- **Agente del repositorio** (`.kiro/agents/pp-*.json`): Kiro Crew lo trata como entrada no
  confiable y solo conserva `name`, `description`, `prompt`, `tools`, `excludedTools` y
  `model`. Ignora `resources`, `mcpServers`, `allowedTools` y `permissions`. Resultado: el
  agente arranca con su prompt, pero **no recibe** steering ni skills por `resources` y
  **no puede reportar** al work ledger (`work_brief`/`work_report` viven en el servidor
  `kirocrew-work`, que no se monta).
- **Agente de usuario** (`~/.kiro/agents/pp-*.json`): Kiro Crew respeta la spec completa:
  `resources`, `kirocrew-work` y permisos. Es la ruta que usa Conductor sin degradarse.

`scripts/crew_resolve_check.py` imprime esta diferencia por agente (`level`,
`kept_keys`, `ledger_reporting`).

## Rutas de activación

### Ruta A (recomendada): agentes de usuario con reporte al ledger

```powershell
powershell -ExecutionPolicy Bypass -File .kiro\orchestration\scripts\install-user-agents.ps1 -WhatIf
powershell -ExecutionPolicy Bypass -File .kiro\orchestration\scripts\install-user-agents.ps1
powershell -ExecutionPolicy Bypass -File .kiro\orchestration\scripts\validate-orchestration.ps1 -CrewCheck
```

Escribe `~/.kiro/agents/pp-*.json` con el prompt incrustado, `@kirocrew-work` en `tools`,
la entrada `mcpServers.kirocrew-work` copiada del `kirocrew-worker.json` que instaló Kiro
Crew, y permiso solo para `work_brief` y `work_report`. La comprobación final debe mostrar
`"level": "user"` y `"ledger_reporting": true` para los cinco. Se deshace con `-Uninstall`.
Tras editar un agente o prompt del repositorio, repetir con `-Force`.

### Ruta B: solo archivos del repositorio

Sin instalar nada. Sirve para usar los agentes directamente en Kiro IDE o Kiro CLI (que sí
cargan `resources`). Dentro de Kiro Crew funcionan sin `resources` (los prompts piden leer
steering y skills por ruta, así que el contexto llega igual) pero **sin reporte al ledger**:
Conductor tendría que seguir esos ítems con `session_read_message` y no podría cerrarlos con
`accept_eval`. No se recomienda para Conductor.

### Ruta C (respaldo sin instalar): trabajador nativo con rol por archivo

Si no se quiere escribir en `~/.kiro/agents`, Conductor despacha cada ítem con
`agent: "kirocrew-worker"` y `agent_kind: "template"` (trabajador nativo con `work_brief`,
`work_report` y todo `.kiro/steering/**/*.md` en contexto) y agrega al seed:

```
Rol: lee completo .kiro/agents/prompts/<rol>.md y actúa con ese rol, sus rutas propias y
sus prohibiciones. Lee también las skills que ese archivo lista.
```

El rol llega como instrucción de la tarea y no como prompt de sistema; el resto del plan no cambia.

## Arranque

1. **Commit inicial** de esta configuración, que el usuario autoriza y se hace en `release` una sola vez (`main` se crea desde `release` en la primera promoción aprobada); después se trabaja solo en ramas con base en `release`, según `../steering/git-policy.md` (sin él no hay `BASE` para las aceptaciones
   `git_commit`). Ver el comando en el informe de configuración o:
   `git add .gitignore AI_USAGE.md docs .kiro` y `git commit -m "chore: configura orquestación Kiro Crew y política Git release/main"`.
2. Elegir Ruta A (o C) y ejecutar la validación con `-CrewCheck`.
3. En Kiro Crew: abrir esta carpeta como carpeta de trabajo del chat y aceptar la confianza
   de skills del proyecto si la pide (`skills.project_skills_enabled` está activo; la
   confianza se otorga por carpeta desde la interfaz y no se puede escribir a mano).
4. Activar **modo Conductor** y pegar el bloque de `conductor-goal.md` con el mensaje sugerido.
5. Responder las puertas G1, G2 y G-FINAL cuando Conductor las pida.
6. Consolidar `AI_USAGE.md` a partir de `docs/ai-usage/` (lo hace el candidato).

## Qué no se puede configurar con archivos

| Capacidad | Mecanismo nativo |
|---|---|
| Activar modo Conductor | Interruptor del panel de Kiro Crew. |
| Registrar la meta en el ledger | Conductor la registra con `work_ledger_record action=goal` al recibir el texto. |
| Confianza de skills del proyecto | Consentimiento por carpeta en Kiro Crew (almacén protegido `trust/project-skills.json`). |
| Puertas humanas | `human_approval` en el ledger; el usuario responde en el chat de Conductor. |
| Límite de paralelismo | Conductor lo fija con `concurrency_cap` si el usuario lo pide; por defecto decide por `resource_status`. |
