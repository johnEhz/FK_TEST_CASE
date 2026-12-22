<#
  Comprueba que cada solicitud de docs/requests/*.http (método + ruta) existe en docs/api/openapi.yaml.
  Uso (desde la raíz del repositorio): powershell -ExecutionPolicy Bypass -File docs/requests/check-routes.ps1
  Sale con código 1 si alguna ruta no existe.
#>
$spec = Get-Content docs/api/openapi.yaml
$ops = @()   # @{ Regex; Method }
$cur = $null
foreach ($l in $spec) {
  if ($l -match '^  (/\S*):\s*$') { $cur = $Matches[1]; continue }
  if ($l -match '^components:') { break }
  if ($cur -and $l -match '^    (get|post|put|delete|patch):\s*$') {
    $rx = '^' + ([regex]::Escape($cur) -replace '\\\{[^}]+\}', '[^/]+') + '$'
    $ops += [pscustomobject]@{ Rx = $rx; Method = $Matches[1].ToUpper(); Path = $cur }
  }
}
$bad = 0; $n = 0; $seen = @{}
foreach ($f in Get-ChildItem docs/requests/*.http) {
  foreach ($l in Get-Content $f) {
    if ($l -match '^(GET|POST|PUT|DELETE|PATCH) \{\{base\}\}(\S+)') {
      $n++
      $m = $Matches[1]; $p = ($Matches[2] -split '\?')[0] -replace '\{\{[^}]+\}\}', 'X'
      $hit = $ops | Where-Object { $_.Method -eq $m -and $p -match $_.Rx }
      if ($hit) { $seen["$m $($hit.Path)"] = 1 } else { "NO EXISTE: $($f.Name) $m $p"; $bad++ }
    }
  }
}
$missing = $ops | Where-Object { -not $seen["$($_.Method) $($_.Path)"] }
"operaciones en openapi: $($ops.Count); solicitudes .http: $n; no encontradas: $bad"
if ($missing) { "operaciones sin solicitud:"; $missing | ForEach-Object { "  $($_.Method) $($_.Path)" } }
if ($bad) { exit 1 }
