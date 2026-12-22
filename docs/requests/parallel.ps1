<#
  ProntoPago - escenarios con concurrencia real (ES-03 y ES-05). Requiere PowerShell 7+.
  La contraseña de la semilla se lee de PRONTOPAGO_SEED_PASSWORD. No hay secretos en este archivo.

  Uso:
    pwsh docs/requests/parallel.ps1 -Scenario ES03
    pwsh docs/requests/parallel.ps1 -Scenario ES05 -Rounds 5
  Cada ronda hace reset, fija el reloj de referencia, simula, confirma en paralelo y comprueba.
  Sale con código 1 si una comprobación falla.
#>
param(
  [Parameter(Mandatory)][ValidateSet('ES03', 'ES05')][string]$Scenario,
  [string]$Base = 'http://localhost:5080',
  [int]$Rounds = 1,
  [int]$Parallel = 20
)
$ErrorActionPreference = 'Stop'
$pwd0 = $env:PRONTOPAGO_SEED_PASSWORD
if (-not $pwd0) { throw 'Defina PRONTOPAGO_SEED_PASSWORD en el entorno.' }
$ref = '2026-03-02T10:00:00-05:00'

function Call($Method, $Path, $Token, $Key, $Body) {
  $h = @{}
  if ($Token) { $h.Authorization = "Bearer $Token" }
  if ($Key) { $h['Idempotency-Key'] = $Key }
  $p = @{ Method = $Method; Uri = "$Base$Path"; Headers = $h; SkipHttpErrorCheck = $true }
  if ($Body) { $p.Body = ($Body | ConvertTo-Json -Compress); $p.ContentType = 'application/json' }
  Invoke-WebRequest @p
}
function Login($Email) {
  $r = Call Post '/api/v1/auth/login' $null $null @{ email = $Email; password = $pwd0 }
  ($r.Content | ConvertFrom-Json).data.accessToken
}
function Check($Ok, $Msg) { if ($Ok) { "OK   $Msg" } else { "FALLA $Msg"; $script:failed = $true } }

$failed = $false
for ($round = 1; $round -le $Rounds; $round++) {
  "--- Ronda $round ($Scenario) ---"
  $op = Login 'operador@demo.test'
  [void](Call Post '/api/v1/dev/reset' $op "qa-par-reset-$([guid]::NewGuid().ToString('N'))" $null)
  $op = Login 'operador@demo.test'
  [void](Call Put '/api/v1/dev/clock' $op "qa-par-clock-$([guid]::NewGuid().ToString('N'))" @{ mode = 'Frozen'; instant = $ref })
  [void](Call Put '/api/v1/dev/treasury' $op "qa-par-tre-$([guid]::NewGuid().ToString('N'))" @{ mode = 'OK' })
  $s1 = Login 'proveedor1@demo.test'
  $s2 = Login 'proveedor2@demo.test'

  if ($Scenario -eq 'ES03') {
    $neg = ((Call Post '/api/v1/negotiations/simulate' $s1 "qa-par-sim-$([guid]::NewGuid().ToString('N'))" @{ invoiceIds = @('INV-001') }).Content | ConvertFrom-Json).data
    $key = "confirm-es03-$([guid]::NewGuid().ToString('N'))"
    $codes = 1..$Parallel | ForEach-Object -ThrottleLimit $Parallel -Parallel {
      $r = Invoke-WebRequest -SkipHttpErrorCheck -Method Post -Uri "$using:Base/api/v1/negotiations/$($using:neg.id)/confirm" `
        -Headers @{ Authorization = "Bearer $using:s1"; 'Idempotency-Key' = $using:key }
      [int]$r.StatusCode
    }
    $codes | Group-Object | ForEach-Object { "  HTTP $($_.Name): $($_.Count)" }
    Check (($codes | Where-Object { $_ -notin 200, 409 }).Count -eq 0) 'solo 200 o 409 REQUEST_IN_PROGRESS'
    Check (($codes | Where-Object { $_ -eq 200 }).Count -ge 1) 'al menos una 200'
    $list = (Call Get '/api/v1/negotiations?page=1&pageSize=20' $s1 $null $null).Content | ConvertFrom-Json
    Check (@($list.data).Count -eq 1 -and $list.meta.totalItems -eq 1) 'una sola negociación'
    Start-Sleep -Seconds 3
    $credit = (Call Get '/api/v1/credit' $op $null $null).Content
    "  cupo: $credit"
    $pays = (Call Get '/api/v1/dev/treasury/payments' $op $null $null).Content | ConvertFrom-Json
    Check (@($pays.data).Count -le 1) 'a lo sumo un pago en tesorería'
  }
  else {
    $n1 = ((Call Post '/api/v1/negotiations/simulate' $s1 "qa-par-sim1-$([guid]::NewGuid().ToString('N'))" @{ invoiceIds = @('INV-012') }).Content | ConvertFrom-Json).data
    $n2 = ((Call Post '/api/v1/negotiations/simulate' $s2 "qa-par-sim2-$([guid]::NewGuid().ToString('N'))" @{ invoiceIds = @('INV-011') }).Content | ConvertFrom-Json).data
    $jobs = @(
      @{ T = $s1; N = $n1.id; K = "confirm-es05-s1-$([guid]::NewGuid().ToString('N'))" },
      @{ T = $s2; N = $n2.id; K = "confirm-es05-s2-$([guid]::NewGuid().ToString('N'))" })
    $res = $jobs | ForEach-Object -ThrottleLimit 2 -Parallel {
      $r = Invoke-WebRequest -SkipHttpErrorCheck -Method Post -Uri "$using:Base/api/v1/negotiations/$($_.N)/confirm" `
        -Headers @{ Authorization = "Bearer $($_.T)"; 'Idempotency-Key' = $_.K }
      "{0} {1}" -f [int]$r.StatusCode, (($r.Content | ConvertFrom-Json).code)
    }
    $res | ForEach-Object { "  $_" }
    Check (($res | Where-Object { $_ -like '200*' }).Count -eq 1) 'exactamente una 200'
    Check (($res | Where-Object { $_ -like '409 INSUFFICIENT_CREDIT' }).Count -eq 1) 'exactamente una 409 INSUFFICIENT_CREDIT'
    $credit = ((Call Get '/api/v1/credit' $op $null $null).Content | ConvertFrom-Json).data
    "  cupo: $($credit | ConvertTo-Json -Compress -Depth 5)"
    # El disponible nunca debe ser negativo: se busca un número negativo en la respuesta.
    Check (($credit | ConvertTo-Json -Compress -Depth 5) -notmatch '"-\d') 'disponible no negativo'
  }
}
if ($failed) { exit 1 }

