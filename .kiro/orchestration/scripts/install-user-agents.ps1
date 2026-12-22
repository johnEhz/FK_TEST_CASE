<#
.SYNOPSIS
  Ruta A: instala los cinco agentes pp-* a nivel de usuario para que Kiro Crew les dé
  los recursos (steering y skills) y el servidor kirocrew-work (work_brief/work_report).

.DESCRIPTION
  Kiro Crew solo respeta name, description, prompt, tools, excludedTools y model de un
  agente declarado en <repo>/.kiro/agents (un checkout es entrada no confiable). Sin
  instalar a nivel de usuario, los agentes pp-* se pueden despachar pero no reciben
  `resources` ni pueden reportar al work ledger.

  Este script lee cada .kiro/agents/pp-*.json del repositorio y escribe una copia en
  -Destination (por defecto ~/.kiro/agents) con:
    - prompt: el texto del archivo .kiro/agents/prompts/<rol>.md incrustado
      (un prompt file:// relativo se resolvería contra la carpeta de destino).
    - tools: + "@kirocrew-work".
    - mcpServers.kirocrew-work: copiado tal cual del kirocrew-worker.json que Kiro Crew
      instaló en esta máquina (no se inventa ninguna ruta).
    - allowedTools y permissions: solo kirocrew-work/work_brief y kirocrew-work/work_report,
      igual que el kirocrew-worker de Kiro Crew.
  Los recursos file:// y skill:// quedan relativos: se resuelven contra la carpeta de
  trabajo de la sesión, que es este repositorio.

.PARAMETER Destination
  Carpeta de agentes de usuario. Por defecto "$env:USERPROFILE\.kiro\agents".
.PARAMETER Force
  Sobrescribe archivos pp-*.json existentes en el destino.
.PARAMETER Uninstall
  Borra del destino los pp-*.json que este repositorio declara.
.PARAMETER WhatIf
  Muestra lo que haría sin escribir nada.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .kiro\orchestration\scripts\install-user-agents.ps1 -WhatIf
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .kiro\orchestration\scripts\install-user-agents.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .kiro\orchestration\scripts\install-user-agents.ps1 -Uninstall
#>
[CmdletBinding()]
param(
    [string]$Destination = (Join-Path $env:USERPROFILE '.kiro\agents'),
    [switch]$Force,
    [switch]$Uninstall,
    [switch]$WhatIf
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$agentsDir = Join-Path $repo '.kiro\agents'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

$specFiles = Get-ChildItem -Path $agentsDir -Filter 'pp-*.json' -File
if (-not $specFiles) { throw "No hay agentes pp-*.json en $agentsDir" }

if ($Uninstall) {
    foreach ($f in $specFiles) {
        $target = Join-Path $Destination $f.Name
        if (Test-Path $target) {
            if ($WhatIf) { Write-Host "[WhatIf] Borraría $target" }
            else { Remove-Item -LiteralPath $target; Write-Host "Borrado $target" }
        }
    }
    return
}

# Entrada del servidor kirocrew-work tal como la instaló Kiro Crew.
$workerSpecPath = Join-Path $env:USERPROFILE '.kiro\agents\kirocrew-worker.json'
if (-not (Test-Path $workerSpecPath)) {
    throw "No se encontró $workerSpecPath. Abra Kiro Crew una vez para que instale sus agentes."
}
$workerSpec = Get-Content -LiteralPath $workerSpecPath -Raw -Encoding UTF8 | ConvertFrom-Json
$workServer = $workerSpec.mcpServers.'kirocrew-work'
if (-not $workServer -or -not $workServer.command) {
    throw "kirocrew-worker.json no declara mcpServers.kirocrew-work; no se puede montar el work ledger."
}

if (-not (Test-Path $Destination)) {
    if ($WhatIf) { Write-Host "[WhatIf] Crearía $Destination" }
    else { New-Item -ItemType Directory -Path $Destination | Out-Null }
}

foreach ($f in $specFiles) {
    $spec = Get-Content -LiteralPath $f.FullName -Raw -Encoding UTF8 | ConvertFrom-Json

    $prompt = [string]$spec.prompt
    if ($prompt.StartsWith('file://')) {
        $rel = $prompt.Substring('file://'.Length)
        $promptPath = Join-Path $agentsDir $rel
        if (-not (Test-Path $promptPath)) { throw "Prompt inexistente para $($spec.name): $promptPath" }
        $prompt = [IO.File]::ReadAllText((Resolve-Path $promptPath).Path, $utf8NoBom)
    }

    $tools = @($spec.tools) + @('@kirocrew-work') | Select-Object -Unique

    $out = [ordered]@{
        name           = $spec.name
        description    = $spec.description
        prompt         = $prompt
        tools          = @($tools)
        allowedTools   = @('@kirocrew-work/work_brief', '@kirocrew-work/work_report')
        resources      = @($spec.resources)
        includeMcpJson = $false
        mcpServers     = [ordered]@{ 'kirocrew-work' = $workServer }
        permissions    = [ordered]@{
            rules = @(
                [ordered]@{
                    capability = 'mcp'
                    match      = @('kirocrew-work/work_brief', 'kirocrew-work/work_report')
                    effect     = 'allow'
                }
            )
        }
    }

    $target = Join-Path $Destination $f.Name
    if ((Test-Path $target) -and -not $Force) {
        Write-Warning "Ya existe $target. Use -Force para sobrescribir. Se omite."
        continue
    }
    $json = $out | ConvertTo-Json -Depth 10
    # Comprobación: el JSON generado vuelve a leerse.
    $null = $json | ConvertFrom-Json
    if ($WhatIf) {
        Write-Host "[WhatIf] Escribiría $target ($($json.Length) caracteres; tools: $($tools -join ', '))"
    }
    else {
        [IO.File]::WriteAllText($target, $json, $utf8NoBom)
        Write-Host "Instalado $target"
    }
}

Write-Host ""
Write-Host "Listo. Las copias de usuario tienen prioridad sobre las del repositorio."
Write-Host "Vuelva a ejecutar este script con -Force después de cambiar un agente o un prompt."
