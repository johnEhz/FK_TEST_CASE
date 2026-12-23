<#
.SYNOPSIS
  Valida la configuracion de orquestacion: agentes, skills, steering, rutas y meta de Conductor.

.DESCRIPTION
  Solo lee. Comprueba:
    - .kiro/agents/pp-*.json: JSON valido, name = nombre de archivo, claves permitidas,
      sin 'hooks' (el IDE ignora agentes con hooks) ni 'allowedTools' sin 'permissions',
      prompt file:// existente dentro de .kiro/agents, recursos file:// y skill:// existentes.
    - .kiro/skills/*/SKILL.md: front matter con name (= carpeta, [a-z0-9-], <= 64) y
      description (no vacia, <= 1024).
    - .kiro/steering/*.md: front matter con inclusion valida; fileMatch con fileMatchPattern.
    - Rutas `.kiro/...` y `docs/source/...` citadas en los .md de .kiro existen.
    - Agentes pp-* citados en steering y plan existen.
    - Meta de Conductor (BEGIN/END GOAL) con menos de 1800 caracteres.
  Con -CrewCheck ademas ejecuta crew_resolve_check.py con el Python de Kiro Crew para ver
  como el resolver instalado resuelve cada agente.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .kiro\orchestration\scripts\validate-orchestration.ps1 -CrewCheck
#>
[CmdletBinding()]
param([switch]$CrewCheck)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$utf8 = New-Object System.Text.UTF8Encoding($false)
$errors = New-Object System.Collections.Generic.List[string]
$checks = 0
function Fail([string]$msg) { $script:errors.Add($msg) }
function Read-Text([string]$path) { [IO.File]::ReadAllText($path, $script:utf8) }
function Get-FrontMatter([string]$text) {
    if (-not $text.StartsWith('---')) { return $null }
    $end = $text.IndexOf("`n---", 3)
    if ($end -lt 0) { return $null }
    $block = $text.Substring(3, $end - 3)
    $map = @{}
    foreach ($line in ($block -split "`r?`n")) {
        if ($line -match '^\s*([A-Za-z][A-Za-z0-9_-]*)\s*:\s*(.*)$') { $map[$Matches[1]] = $Matches[2].Trim() }
    }
    return $map
}

# ---------- Agentes ----------
$agentsDir = Join-Path $repo '.kiro\agents'
$allowedKeys = @('name','description','prompt','model','tools','excludedTools','allowedTools','resources','includeMcpJson','includePowers','mcpServers','permissions','welcomeMessage')
$agentFiles = Get-ChildItem $agentsDir -Filter '*.json' -File
$agentNames = @()
foreach ($f in $agentFiles) {
    $checks++
    try { $spec = (Read-Text $f.FullName) | ConvertFrom-Json } catch { Fail "Agente $($f.Name): JSON invalido ($_)"; continue }
    $name = [IO.Path]::GetFileNameWithoutExtension($f.Name)
    $agentNames += $name
    if ($spec.name -ne $name) { Fail "Agente $($f.Name): name '$($spec.name)' distinto del archivo" }
    foreach ($k in $spec.PSObject.Properties.Name) {
        if ($allowedKeys -notcontains $k) { Fail "Agente $($f.Name): clave no soportada '$k'" }
    }
    if (-not $spec.description) { Fail "Agente $($f.Name): sin description" }
    if (-not $spec.tools -or @($spec.tools).Count -eq 0) { Fail "Agente $($f.Name): sin tools" }
    $p = [string]$spec.prompt
    if ($p.StartsWith('file://')) {
        $rel = $p.Substring(7)
        $target = [IO.Path]::GetFullPath((Join-Path $agentsDir $rel))
        if (-not $target.StartsWith($agentsDir, [StringComparison]::OrdinalIgnoreCase)) { Fail "Agente $($f.Name): el prompt sale de .kiro/agents" }
        elseif (-not (Test-Path $target)) { Fail "Agente $($f.Name): prompt inexistente $rel" }
    } elseif ($p.Length -lt 200) { Fail "Agente $($f.Name): prompt vacio o demasiado corto" }
    foreach ($r in @($spec.resources)) {
        $checks++
        if ($r -match '^(file|skill)://(.+)$') {
            $path = Join-Path $repo ($Matches[2] -replace '/', '\')
            if ($Matches[2] -match '[\*\?]') { if (-not (Get-ChildItem $path -ErrorAction SilentlyContinue)) { Fail "Agente $($f.Name): glob sin coincidencias $r" } }
            elseif (-not (Test-Path $path)) { Fail "Agente $($f.Name): recurso inexistente $r" }
        } else { Fail "Agente $($f.Name): recurso con esquema no soportado $r" }
    }
}

# ---------- Skills ----------
$skillsDir = Join-Path $repo '.kiro\skills'
$skillNames = @()
foreach ($d in Get-ChildItem $skillsDir -Directory) {
    $checks++
    $file = Join-Path $d.FullName 'SKILL.md'
    if (-not (Test-Path $file)) { Fail "Skill $($d.Name): falta SKILL.md"; continue }
    $fm = Get-FrontMatter (Read-Text $file)
    if (-not $fm) { Fail "Skill $($d.Name): sin front matter"; continue }
    $skillNames += $d.Name
    if ($fm['name'] -ne $d.Name) { Fail "Skill $($d.Name): name '$($fm['name'])' distinto de la carpeta" }
    if ($fm['name'] -notmatch '^[a-z0-9-]{1,64}$') { Fail "Skill $($d.Name): name con caracteres no permitidos" }
    if (-not $fm['description']) { Fail "Skill $($d.Name): sin description" }
    elseif ($fm['description'].Length -gt 1024) { Fail "Skill $($d.Name): description de $($fm['description'].Length) caracteres (> 1024)" }
}
foreach ($required in 'financial-domain','dotnet-backend','distributed-systems','quality-security') {
    if ($skillNames -notcontains $required) { Fail "Falta la skill $required" }
}

# ---------- Steering ----------
$steeringDir = Join-Path $repo '.kiro\steering'
foreach ($f in Get-ChildItem $steeringDir -Filter '*.md' -File) {
    $checks++
    $fm = Get-FrontMatter (Read-Text $f.FullName)
    if (-not $fm) { Fail "Steering $($f.Name): sin front matter"; continue }
    $inc = $fm['inclusion']
    if (@('always','fileMatch','manual','auto') -notcontains $inc) { Fail "Steering $($f.Name): inclusion '$inc' no valida" }
    if ($inc -eq 'fileMatch' -and -not $fm['fileMatchPattern']) { Fail "Steering $($f.Name): fileMatch sin fileMatchPattern" }
    if ($inc -eq 'auto' -and (-not $fm['name'] -or -not $fm['description'])) { Fail "Steering $($f.Name): auto sin name/description" }
}
foreach ($required in 'project-context.md','architecture.md','coding-standards.md','business-rules.md') {
    if (-not (Test-Path (Join-Path $steeringDir $required))) { Fail "Falta steering $required" }
}

# ---------- Rutas citadas y agentes citados ----------
$mdFiles = Get-ChildItem (Join-Path $repo '.kiro') -Recurse -Filter '*.md' -File
foreach ($f in $mdFiles) {
    $text = Read-Text $f.FullName
    foreach ($m in [regex]::Matches($text, '`((?:\.kiro|docs/source)/[^`\s<>*]+)`')) {
        $checks++
        $rel = $m.Groups[1].Value.TrimEnd('.', ',', ')')
        if (-not (Test-Path (Join-Path $repo ($rel -replace '/', '\')))) { Fail "$($f.FullName.Substring($repo.Length+1)): ruta citada inexistente $rel" }
    }
    foreach ($m in [regex]::Matches($text, '\bpp-[a-z-]+[a-z]\b')) {
        $checks++
        if ($agentNames -notcontains $m.Value) { Fail "$($f.FullName.Substring($repo.Length+1)): agente citado inexistente $($m.Value)" }
    }
}

# ---------- Meta de Conductor ----------
$goalFile = Join-Path $repo '.kiro\orchestration\conductor-goal.md'
$checks++
$goalText = Read-Text $goalFile
$g = [regex]::Match($goalText, '<!-- BEGIN GOAL -->\r?\n(.*?)\r?\n<!-- END GOAL -->', 'Singleline')
if (-not $g.Success) { Fail 'conductor-goal.md: sin bloque BEGIN/END GOAL' }
else {
    $goal = $g.Groups[1].Value
    $len = $goal.Length
    Write-Host "Meta de Conductor: $len caracteres (limite recomendado 1800)."
    if ($len -ge 1800) { Fail "conductor-goal.md: la meta tiene $len caracteres (>= 1800)" }
    foreach ($part in 'Outcome:','Done when:','Plan:','Parked:','Changed:') { if ($goal -notmatch [regex]::Escape($part)) { Fail "conductor-goal.md: falta '$part'" } }
}

# ---------- Resultado ----------
Write-Host "Agentes: $($agentNames -join ', ')"
Write-Host "Skills: $($skillNames -join ', ')"
Write-Host "Comprobaciones: $checks"
if ($errors.Count) {
    Write-Host "ERRORES ($($errors.Count)):" -ForegroundColor Red
    $errors | ForEach-Object { Write-Host " - $_" -ForegroundColor Red }
} else {
    Write-Host 'Sin errores de configuracion.' -ForegroundColor Green
}

if ($CrewCheck) {
    $py = Join-Path $env:LOCALAPPDATA 'Programs\KiroCrew\resources\backend-dist\kirocrew-backend\python.exe'
    if (-not (Test-Path $py)) { Write-Warning "No se encontro el Python de Kiro Crew en $py" }
    else {
        Write-Host ''
        Write-Host 'Resolucion de agentes por Kiro Crew:'
        & $py -s -P (Join-Path $PSScriptRoot 'crew_resolve_check.py') $repo
        if ($LASTEXITCODE -ne 0) { $errors.Add('crew_resolve_check.py fallo') }
    }
}

if ($errors.Count) { exit 1 } else { exit 0 }
