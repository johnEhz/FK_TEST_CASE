<#
  ProntoPago - ejecuta ES-01..ES-12 y las pruebas de seguridad contra la API en marcha (Windows PowerShell 5.1 o 7).
  Requiere la API con Development, Dev:EnableHooks=true, Worker:Enabled=true.
  La contrasena de la semilla se lee de PRONTOPAGO_SEED_PASSWORD. Los tokens alterados se fabrican sin la clave de firma.
  Uso: powershell -ExecutionPolicy Bypass -File docs/requests/run-es.ps1 [-Base http://localhost:5080] [-Rounds 3]
  Sale con 1 si alguna comprobacion falla.
#>
param([string]$Base = 'http://localhost:5080', [int]$Rounds = 3, [int]$Parallel = 20)
Add-Type -AssemblyName System.Net.Http
$ErrorActionPreference = 'Stop'
$pw = $env:PRONTOPAGO_SEED_PASSWORD
if (-not $pw) { throw 'Defina PRONTOPAGO_SEED_PASSWORD.' }
$http = New-Object System.Net.Http.HttpClient
$ref = '2026-03-02T10:00:00-05:00'
$script:fail = 0; $script:n = 0

function Call([string]$M, [string]$P, $Tok, [string]$Key, $Body, [string]$Raw) {
  $req = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::new($M)), "$Base$P"
  if ($Tok) { $req.Headers.TryAddWithoutValidation('Authorization', "Bearer $Tok") | Out-Null }
  if ($Key) { $req.Headers.TryAddWithoutValidation('Idempotency-Key', $Key) | Out-Null }
  $json = $Raw; if ($Body -ne $null) { $json = $Body | ConvertTo-Json -Compress -Depth 6 }
  if ($json) { $req.Content = New-Object System.Net.Http.StringContent ($json, [Text.Encoding]::UTF8, 'application/json') }
  $res = $http.SendAsync($req).GetAwaiter().GetResult()
  $txt = $res.Content.ReadAsStringAsync().GetAwaiter().GetResult()
  $j = $null; try { if ($txt) { $j = $txt | ConvertFrom-Json } } catch {}
  # ADR-020: el exito llega como { data, meta }. J = data (o el cuerpo de error, que no lleva sobre), M = meta, T = cuerpo crudo.
  $d = $j; $meta = $null
  if ($j -and $j.PSObject.Properties['data']) { $d = $j.data; $meta = $j.meta }
  [pscustomobject]@{ S = [int]$res.StatusCode; J = $d; M = $meta; T = $txt }
}
function K { "qa-val-$([guid]::NewGuid().ToString('N'))" }
function Ok($cond, $msg) { $script:n++; if ($cond) { "  OK    $msg" } else { "  FALLA $msg"; $script:fail++ } }
function Login($e) { (Call Post '/api/v1/auth/login' $null $null @{ email = $e; password = $pw }).J.accessToken }
function Reset($tre = 'OK') {
  $op = Login 'operador@demo.test'
  [void](Call Post '/api/v1/dev/reset' $op (K) $null)
  $script:op = Login 'operador@demo.test'
  [void](Call Put '/api/v1/dev/clock' $op (K) @{ mode = 'Frozen'; instant = $ref })
  [void](Call Put '/api/v1/dev/treasury' $op (K) @{ mode = $tre })
  $script:s1 = Login 'proveedor1@demo.test'; $script:s2 = Login 'proveedor2@demo.test'
}
function Sim($tok, $ids) { Call Post '/api/v1/negotiations/simulate' $tok (K) @{ invoiceIds = $ids } }
function Conf($tok, $id, $key) { Call Post "/api/v1/negotiations/$id/confirm" $tok $(if ($key) { $key } else { K }) $null }
function Get-Neg($tok, $id) { (Call Get "/api/v1/negotiations/$id" $tok).J }
function WaitStatus($tok, $id, $want, $secs = 40) {
  for ($i = 0; $i -lt $secs; $i++) { $g = Get-Neg $tok $id; if ($g.status -in $want) { return $g }; Start-Sleep 1 }
  Get-Neg $tok $id
}
function Pays { @((Call Get '/api/v1/dev/treasury/payments' $script:op).J) }
function Credit { (Call Get '/api/v1/credit' $script:op).J }

"=== ES-01 lote valido, tesoreria OK, Anexo B"
Reset
$q = Sim $s1 @('INV-001', 'INV-002', 'INV-004')
Ok ($q.S -eq 201 -and $q.J.status -eq 'QUOTED') "simular 201 QUOTED (HTTP $($q.S))"
"  cotizacion: $($q.T)"
$c = Conf $s1 $q.J.id
Ok ($c.S -eq 200 -and $c.J.status -eq 'CONFIRMED') "confirmar 200 CONFIRMED sin esperar desembolso (HTTP $($c.S) $($c.J.status))"
$g = WaitStatus $s1 $q.J.id @('DISBURSED')
Ok ($g.status -eq 'DISBURSED') "estado final $($g.status)"
Ok (@(Pays).Count -eq 1) "un solo pago en tesoreria"
"  cupo: $((Credit | ConvertTo-Json -Compress))"

"=== ES-02 rechazo total con motivo por factura"
Reset
$r = Sim $s1 @('INV-005', 'INV-010', 'INV-013')
Ok ($r.S -eq 422 -and $r.J.code -eq 'INVOICES_NOT_ELIGIBLE') "422 INVOICES_NOT_ELIGIBLE (HTTP $($r.S) $($r.J.code))"
"  detalle: $($r.T)"
$cr = Credit
Ok ($cr.payer.reserved -eq '0.00' -and $cr.payer.used -eq '0.00') "cupo sin reservar: reservado $($cr.payer.reserved), utilizado $($cr.payer.used)"

"=== ES-03 idempotencia: misma clave, secuencial y $Parallel en paralelo"
Reset
$q = Sim $s1 @('INV-001'); $key = K
$a = Conf $s1 $q.J.id $key; $b = Conf $s1 $q.J.id $key
Ok ($a.S -eq 200 -and $b.S -eq 200 -and $a.T -eq $b.T) "misma respuesta en el reintento (HTTP $($a.S)/$($b.S), cuerpos iguales=$($a.T -eq $b.T))"
for ($round = 1; $round -le $Rounds; $round++) {
  Reset
  $q = Sim $s1 @('INV-001'); $key = K
  $tasks = 1..$Parallel | % {
    $rq = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Post), "$Base/api/v1/negotiations/$($q.J.id)/confirm"
    $rq.Headers.TryAddWithoutValidation('Authorization', "Bearer $s1") | Out-Null
    $rq.Headers.TryAddWithoutValidation('Idempotency-Key', $key) | Out-Null
    $http.SendAsync($rq)
  }
  [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
  $codes = $tasks | % { [int]$_.Result.StatusCode }
  $grp = ($codes | Group-Object | % { "$($_.Name)x$($_.Count)" }) -join ' '
  Ok (-not ($codes | ? { $_ -notin 200, 409 }) -and ($codes -contains 200)) "ronda ${round}: solo 200/409, al menos una 200 [$grp]"
  Start-Sleep 4
  $list = (Call Get '/api/v1/negotiations?page=1&pageSize=50' $s1).J
  Ok (@($list).Count -eq 1) "ronda ${round}: una sola negociacion"
  Ok (@(Pays).Count -le 1) "ronda ${round}: a lo sumo un pago"
}

"=== ES-04 misma clave, contenido distinto"
Reset
$A = Sim $s1 @('INV-002'); $Bq = Sim $s1 @('INV-003'); $key = K
$x = Conf $s1 $A.J.id $key; $y = Conf $s1 $Bq.J.id $key
Ok ($x.S -eq 200) "A confirma 200"
Ok ($y.S -eq 422 -and $y.J.code -eq 'IDEMPOTENCY_KEY_REUSED') "B con misma clave: $($y.S) $($y.J.code)"
Ok ((Get-Neg $s1 $Bq.J.id).status -eq 'QUOTED') "B sigue QUOTED"
$nk = Call Post '/api/v1/negotiations/simulate' $s1 $null @{ invoiceIds = @('INV-003') }
Ok ($nk.S -eq 400 -and $nk.J.code -eq 'IDEMPOTENCY_KEY_REQUIRED') "sin clave: $($nk.S) $($nk.J.code)"

"=== ES-05 cupo: dos proveedores a la vez (rondas=$Rounds)"
for ($round = 1; $round -le $Rounds; $round++) {
  Reset
  $n1 = Sim $s1 @('INV-012'); $n2 = Sim $s2 @('INV-011')
  $ta = @(@($s1, $n1.J.id), @($s2, $n2.J.id)) | % {
    $rq = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Post), "$Base/api/v1/negotiations/$($_[1])/confirm"
    $rq.Headers.TryAddWithoutValidation('Authorization', "Bearer $($_[0])") | Out-Null
    $rq.Headers.TryAddWithoutValidation('Idempotency-Key', (K)) | Out-Null
    $http.SendAsync($rq)
  }
  [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$ta)
  $res = $ta | % { "$([int]$_.Result.StatusCode) $((($_.Result.Content.ReadAsStringAsync().GetAwaiter().GetResult()) | ConvertFrom-Json).code)" }
  Ok (@($res | ? { $_ -like '200*' }).Count -eq 1 -and @($res | ? { $_ -eq '409 INSUFFICIENT_CREDIT' }).Count -eq 1) "ronda ${round}: una 200 y una 409 INSUFFICIENT_CREDIT [$($res -join '; ')]"
  $cj = Credit | ConvertTo-Json -Compress
  Ok ($cj -notmatch '"-\d') "ronda ${round}: disponible no negativo $cj"
}
# Carga mayor: 20 negociaciones de 1 proveedor sobre el mismo cupo
Reset
$ids = @('INV-011', 'INV-012'); $ng = @()
$ng += (Sim $s1 @('INV-012')).J.id
$tasks = 1..$Parallel | % { $rq = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Post), "$Base/api/v1/negotiations/$($ng[0])/confirm"; $rq.Headers.TryAddWithoutValidation('Authorization', "Bearer $s1") | Out-Null; $rq.Headers.TryAddWithoutValidation('Idempotency-Key', (K)) | Out-Null; $http.SendAsync($rq) }
[System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
$codes = $tasks | % { [int]$_.Result.StatusCode }
Ok (@($codes | ? { $_ -eq 200 }).Count -le 1) "confirmaciones paralelas con claves distintas del mismo id: $((($codes | Group-Object | % { "$($_.Name)x$($_.Count)" }) -join ' '))"
Start-Sleep 4; Ok (@(Pays).Count -le 1) "a lo sumo un pago"

"=== ES-06 TRANSIENT_ERROR x2 -> DISBURSED, un pago"
Reset
[void](Call Put '/api/v1/dev/treasury' $op (K) @{ mode = 'TRANSIENT_ERROR'; transientFailures = 2 })
$q = Sim $s1 @('INV-002'); [void](Conf $s1 $q.J.id)
$g = WaitStatus $s1 $q.J.id @('DISBURSED', 'DISBURSEMENT_FAILED') 60
Ok ($g.status -eq 'DISBURSED') "estado $($g.status)"; Ok (@(Pays).Count -eq 1) "un pago"

"=== ES-07 TIMEOUT_AFTER_SUCCESS -> sin pago doble"
Reset
[void](Call Put '/api/v1/dev/treasury' $op (K) @{ mode = 'TIMEOUT_AFTER_SUCCESS' })
$q = Sim $s1 @('INV-002'); [void](Conf $s1 $q.J.id)
$g = WaitStatus $s1 $q.J.id @('DISBURSED', 'DISBURSEMENT_FAILED') 60
Ok ($g.status -eq 'DISBURSED') "estado $($g.status)"; Ok (@(Pays).Count -eq 1) "un pago"
Ok (($g | ConvertTo-Json -Depth 8 -Compress) -match '(?i)unknown|ambig|desconoc|query|consult') "linea de tiempo registra la ambiguedad"

"=== ES-08 PERMANENT_REJECTION -> FAILED, cupo reservado, operador cierra"
Reset
[void](Call Put '/api/v1/dev/treasury' $op (K) @{ mode = 'PERMANENT_REJECTION' })
$q = Sim $s1 @('INV-001'); [void](Conf $s1 $q.J.id)
$g = WaitStatus $s1 $q.J.id @('DISBURSEMENT_FAILED', 'DISBURSED') 40
Ok ($g.status -eq 'DISBURSEMENT_FAILED') "estado $($g.status)"
"  cupo con fallo: $((Credit | ConvertTo-Json -Compress))"
$cl = Call Post "/api/v1/negotiations/$($q.J.id)/close" $op (K) $null
Ok ($cl.S -eq 200 -and $cl.J.status -eq 'CLOSED') "operador cierra $($cl.S) $($cl.J.status)"
"  cupo tras cierre: $((Credit | ConvertTo-Json -Compress))"
Ok (@(Pays).Count -eq 0) "ningun pago registrado"
$rt = Call Post "/api/v1/negotiations/$($q.J.id)/retry" $op (K) $null
Ok ($rt.S -eq 409) "retry sobre CLOSED rechazado $($rt.S) $($rt.J.code)"

"=== ES-09 mensaje de desembolso repetido"
Reset
$q = Sim $s1 @('INV-002'); [void](Conf $s1 $q.J.id)
$g = WaitStatus $s1 $q.J.id @('DISBURSED') 40
$r1 = Call Post "/api/v1/dev/negotiations/$($q.J.id)/republish-disbursement" $op (K) $null
$r2 = Call Post "/api/v1/dev/negotiations/$($q.J.id)/republish-disbursement" $op (K) $null
Start-Sleep 4
Ok ($r1.S -eq 202 -and $r2.S -eq 202) "republicar 202/202 ($($r1.S)/$($r2.S))"
Ok ((Get-Neg $s1 $q.J.id).status -eq 'DISBURSED' -and @(Pays).Count -eq 1) "sigue DISBURSED con un pago"

"=== ES-10 transiciones no permitidas"
Reset
$q = Sim $s1 @('INV-002'); [void](Conf $s1 $q.J.id); [void](WaitStatus $s1 $q.J.id @('DISBURSED') 40)
$cr0 = Credit | ConvertTo-Json -Compress
$c1 = Call Post "/api/v1/negotiations/$($q.J.id)/cancel" $s1 (K) $null
$c2 = Call Post "/api/v1/negotiations/$($q.J.id)/retry" $op (K) $null
$c3 = Call Post "/api/v1/negotiations/$($q.J.id)/close" $op (K) $null
Ok ($c1.S -eq 409 -and $c2.S -eq 409 -and $c3.S -eq 409) "cancel/retry/close sobre DISBURSED: $($c1.S) $($c2.S) $($c3.S) [$($c1.J.code)]"
Ok ((Get-Neg $s1 $q.J.id).status -eq 'DISBURSED' -and ((Credit | ConvertTo-Json -Compress) -eq $cr0)) "estado y cupo sin cambios"
$q2 = Sim $s1 @('INV-003'); $cc = Call Post "/api/v1/negotiations/$($q2.J.id)/cancel" $s1 (K) $null
Ok ($cc.S -eq 409) "cancelar QUOTED rechazado ($($cc.S) $($cc.J.code))"

"=== ES-11 aislamiento y tokens"
$other = Get-Neg $s2 $q.J.id
$o1 = Call Get "/api/v1/negotiations/$($q.J.id)" $s2
$o2 = Call Get "/api/v1/negotiations/00000000-0000-0000-0000-000000000000" $s2
Ok ($o1.S -eq 404 -and $o2.S -eq 404 -and $o1.J.code -eq $o2.J.code -and $o1.J.message -eq $o2.J.message) "ajeno == inexistente: $($o1.S)/$($o2.S) $($o1.J.code)/$($o2.J.code)"
$o3 = Call Post "/api/v1/negotiations/$($q.J.id)/cancel" $s2 (K) $null
$o4 = Call Post "/api/v1/negotiations/$($q.J.id)/confirm" $s2 (K) $null
Ok ($o3.S -eq 404 -and $o4.S -eq 404) "cancel/confirm ajeno 404 ($($o3.S)/$($o4.S))"
$l2 = (Call Get '/api/v1/negotiations?page=1&pageSize=50' $s2).J
Ok (@($l2).Count -eq 0) "S2 no ve negociaciones de S1"
$i2 = (Call Get '/api/v1/invoices' $s2).J | ConvertTo-Json -Depth 8 -Compress
Ok ($i2 -notmatch 'INV-001' -and $i2 -match 'INV-011') "S2 solo ve sus facturas"
$inv = Call Get '/api/v1/invoices' $s2
Ok ((([datetime]$inv.M.valueDate).ToString('yyyy-MM-dd') -eq '2026-03-02') -and $inv.M.correlationId) "lista de facturas: meta.valueDate y meta.correlationId"
$pg = Call Get '/api/v1/negotiations?page=1&pageSize=50' $s2
Ok ($pg.M.page -eq 1 -and $pg.M.pageSize -eq 50 -and $pg.M.totalItems -eq 0) "lista paginada: meta.page, pageSize y totalItems"
$mx = Sim $s2 @('INV-003', 'INV-999')
$mo = Sim $s2 @('INV-003', 'INV-000')
Ok ($mx.S -eq 422 -and (($mx.T -replace 'INV-999', 'X') -replace '"correlationId":"\w+"', '') -eq (($mo.T -replace 'INV-000', 'X') -replace '"correlationId":"\w+"', '')) "factura ajena == inexistente en simular ($($mx.S))"
Ok ((Call Get '/api/v1/invoices' $null).S -eq 401) "sin token 401"
Ok ((Call Get '/api/v1/invoices' 'basura').S -eq 401) "token basura 401"
$ev = Call Post '/api/v1/negotiations/simulate' $s2 (K) $null; Ok ($ev.S -in 400, 415, 422) "cuerpo vacio rechazado (HTTP $($ev.S), codigo estable: $([bool]$ev.J.code))"
$op403 = Call Post '/api/v1/negotiations/simulate' $op (K) @{ invoiceIds = @('INV-001') }
Ok ($op403.S -eq 403) "OPERATOR no puede simular: $($op403.S)"
$s403 = Call Post "/api/v1/negotiations/$($q.J.id)/close" $s1 (K) $null
Ok ($s403.S -eq 403) "SUPPLIER no puede cerrar: $($s403.S)"
Ok ((Call Get '/api/v1/dev/treasury/payments' $s1).S -in 403, 404) "SUPPLIER sin acceso a /dev"
# vencido por reloj
$old = $s1
[void](Call Put '/api/v1/dev/clock' $op (K) @{ mode = 'Frozen'; instant = '2026-03-02T22:00:00-05:00' })
$ex = Call Get '/api/v1/invoices' $old
Ok ($ex.S -eq 401) "JWT vencido 401 ($($ex.J.code))"
[void](Call Put '/api/v1/dev/clock' $op (K) @{ mode = 'Frozen'; instant = $ref })

"=== Seguridad JWT: alterado, alg:none, firma ajena"
function B64($s) { [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($s)).TrimEnd('=').Replace('+', '-').Replace('/', '_') }
$parts = $s1.Split('.')
$payload = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String(($parts[1].Replace('-', '+').Replace('_', '/') + ('=' * ((4 - $parts[1].Length % 4) % 4)))))
$tam = $parts[0] + '.' + $parts[1] + '.' + ($parts[2].Substring(0, $parts[2].Length - 4) + 'AAAA')
Ok ((Call Get '/api/v1/invoices' $tam).S -eq 401) "firma alterada 401"
$forged = $payload -replace '"SUPPLIER"', '"OPERATOR"'
$tpl = $parts[0] + '.' + (B64 $forged) + '.' + $parts[2]
Ok ((Call Get '/api/v1/dev/treasury/payments' $tpl).S -eq 401) "payload alterado (rol) 401"
$none = (B64 '{"alg":"none","typ":"JWT"}') + '.' + (B64 $payload) + '.'
Ok ((Call Get '/api/v1/invoices' $none).S -eq 401) "alg:none 401"
$none2 = (B64 '{"alg":"none","typ":"JWT"}') + '.' + (B64 ($payload -replace '"SUPPLIER"', '"OPERATOR"')) + '.' + $parts[2]
Ok ((Call Get '/api/v1/negotiations' $none2).S -eq 401) "alg:none + rol OPERATOR 401"
$hs = (B64 '{"alg":"HS256","typ":"JWT"}') + '.' + (B64 $payload) + '.' + (B64 'firma-falsa')
Ok ((Call Get '/api/v1/invoices' $hs).S -eq 401) "firma de otra clave 401"
Ok ((Call Get '/health' $null).S -eq 200) "/health publica 200"

"=== ES-12 cotizacion vencida"
Reset
$q = Sim $s1 @('INV-004')
[void](Call Put '/api/v1/dev/clock' $op (K) @{ mode = 'Frozen'; instant = '2026-03-02T10:16:00-05:00' })
$s1b = Login 'proveedor1@demo.test'
$cf = Conf $s1b $q.J.id
Ok ($cf.S -eq 409 -and $cf.J.code -eq 'QUOTE_EXPIRED') "confirmar vencida: $($cf.S) $($cf.J.code)"
$cr = Credit | ConvertTo-Json -Compress
Ok (@(Pays).Count -eq 0) "sin pago; cupo $cr"
[void](Call Put '/api/v1/dev/clock' $op (K) @{ mode = 'Frozen'; instant = $ref })

"=== Campos extra en el cuerpo"
Reset
$ex = Call Post '/api/v1/negotiations/simulate' $s1 (K) @{ invoiceIds = @('INV-003'); amount = '1.00'; rate = '0.0100'; status = 'CONFIRMED'; role = 'OPERATOR'; supplierId = 'S-002' }
Ok ($ex.S -eq 400 -and $ex.J.code -eq 'VALIDATION_ERROR') "campos extra rechazados: $($ex.S) $($ex.J.code)"
$em = Sim $s1 @()
Ok ($em.S -eq 400) "lista vacia 400 ($($em.S))"
$du = Sim $s1 @('INV-003', 'INV-003')
Ok ($du.S -in 400, 422) "repetidas rechazadas ($($du.S))"

"=== RESUMEN: $($script:n - $script:fail)/$($script:n) comprobaciones OK, $($script:fail) fallas"
if ($script:fail) { exit 1 }



