<#
.SYNOPSIS
  Levanta db, api y web de Pronto pago en Docker.
.PARAMETER Seed
  Carga la semilla del Anexo A (servicio seed, perfil tools).
.PARAMETER Down
  Para los contenedores con "docker compose down" (sin -v: conserva los datos).
.PARAMETER TimeoutSeconds
  Espera maxima a que la API responda en /health (por defecto 120).
#>
[CmdletBinding()]
param(
    [switch]$Seed,
    [switch]$Down,
    [int]$TimeoutSeconds = 120
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Fail($msg) { Write-Host "ERROR: $msg" -ForegroundColor Red; exit 1 }

# 1. Docker responde
$ErrorActionPreference = 'Continue'
docker info 2>&1 | Out-Null
$dockerExit = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
if ($dockerExit -ne 0) { Fail 'Docker no responde. Inicie Docker Desktop (o el servicio) y reintente.' }

if ($Down) {
    docker compose down
    if ($LASTEXITCODE -ne 0) { Fail 'docker compose down fallo.' }
    Write-Host 'Contenedores detenidos. Los datos se conservan (no se uso -v).'
    exit 0
}

# 2. .env (nunca se imprime su contenido)
if (-not (Test-Path '.env')) {
    Copy-Item '.env.example' '.env'
    Write-Host 'Se creo .env desde .env.example.' -ForegroundColor Yellow
    Write-Host 'Edite .env y cambie cada valor CHANGE_ME_* (contrasenas y clave JWT); luego ejecute este script otra vez.' -ForegroundColor Yellow
    exit 1
}
if (Select-String -Path '.env' -Pattern 'CHANGE_ME_' -Quiet) {
    Write-Host 'Aviso: .env aun tiene valores CHANGE_ME_*. Cambielos antes de usar algo mas que una prueba local.' -ForegroundColor Yellow
}

# Puertos publicados (solo se leen API_PORT y WEB_PORT)
function Get-EnvValue($name, $default) {
    $line = Select-String -Path '.env' -Pattern "^\s*$name\s*=\s*(.+?)\s*$" | Select-Object -Last 1
    if ($line) { return $line.Matches[0].Groups[1].Value.Trim('"', "'") }
    return $default
}
$apiPort = Get-EnvValue 'API_PORT' '5080'
$webPort = Get-EnvValue 'WEB_PORT' '4200'

# 3. Levantar
docker compose up -d --build db api web
if ($LASTEXITCODE -ne 0) { Fail 'docker compose up fallo.' }

# 4. Esperar la salud de la API
$healthUrl = "http://localhost:$apiPort/health"
Write-Host "Esperando a la API en $healthUrl ..."
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$ok = $false
while ((Get-Date) -lt $deadline) {
    try {
        $r = Invoke-WebRequest -Uri $healthUrl -UseBasicParsing -TimeoutSec 5
        if ($r.StatusCode -eq 200) { $ok = $true; break }
    } catch { }
    Start-Sleep -Seconds 3
}
if (-not $ok) { Fail "La API no respondio en $TimeoutSeconds s. Revise: docker compose logs api" }

# 5. Semilla opcional
if ($Seed) {
    docker compose run --rm seed
    if ($LASTEXITCODE -ne 0) { Fail 'La semilla fallo. Revise: docker compose logs db' }
}

Write-Host ''
Write-Host 'Listo.' -ForegroundColor Green
Write-Host "  Web:  http://localhost:$webPort"
Write-Host "  API:  http://localhost:$apiPort"
Write-Host "  Docs: http://localhost:$apiPort/docs"
if (-not $Seed) { Write-Host '  Sin datos? Ejecute de nuevo con -Seed.' }
