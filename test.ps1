$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$dir = Join-Path $env:TEMP "scm-tests"
$url = "http://localhost:18090"
$script:failed = 0
$a = $null; $b = $null

function Check($name, $expected, $actual) {
    if ("$expected" -eq "$actual") { Write-Host "  PASS  $name ($actual)" -ForegroundColor Green }
    else { Write-Host "  FAIL  $name (expected $expected, got $actual)" -ForegroundColor Red; $script:failed++ }
}
function Status($method, $path, $token, $json) {
    $c = @("-s", "-o", "NUL", "-w", "%{http_code}", "--max-time", "15", "-X", $method, "$url$path")
    if ($token) { $c += @("-H", "Authorization: Bearer $token") }
    if ($json) {
        [IO.File]::WriteAllText("$dir\body.json", $json)
        $c += @("-H", "Content-Type: application/json", "--data-binary", "@$dir\body.json")
    }
    & curl.exe @c
}
function Body($qty, $days, $renter = "test") {
    '{"resourceId":"4359-R1","renter":"' + $renter + '","quantity":' + $qty + ',"days":' + $days + '}'
}
function NewRental($qty, $days) {
    [IO.File]::WriteAllText("$dir\body.json", (Body $qty $days))
    (& curl.exe -s "$url/api/rentals" -H "Authorization: Bearer $admin" -H "Content-Type: application/json" --data-binary "@$dir\body.json" | ConvertFrom-Json).id
}
function Soap($id) {
    [IO.File]::WriteAllText("$dir\soap.xml", '<s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/"><s:Body><GetAvailability xmlns="urn:rental"><resourceId>' + $id + '</resourceId></GetAvailability></s:Body></s:Envelope>')
    (& curl.exe -s --max-time 15 "$url/soap" -H "Content-Type: text/xml; charset=utf-8" -H "SOAPAction: urn:rental/GetAvailability" --data-binary "@$dir\soap.xml") -join ""
}
function Credits {
    if ((Soap "4359-R1") -match '>(\d+)<') { $Matches[1] } else { "none" }
}
function WaitForCapacityService {
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        $client = [System.Net.Sockets.TcpClient]::new()
        try {
            $connect = $client.ConnectAsync("localhost", 15001)
            if ($connect.Wait(500) -and $client.Connected) { return $true }
        }
        catch { }
        finally { $client.Dispose() }
        Start-Sleep -Milliseconds 250
    }
    return $false
}
function Receive($ws) {
    $buf = New-Object byte[] 4096
    $task = $ws.ReceiveAsync((New-Object "System.ArraySegment[byte]" -ArgumentList @(,$buf)), [Threading.CancellationToken]::None)
    if (-not $task.Wait(5000)) { return "timeout" }
    [Text.Encoding]::UTF8.GetString($buf, 0, $task.Result.Count)
}

$oldSecret = $env:JWT_SECRET
try {
    New-Item $dir -ItemType Directory -Force | Out-Null
    dotnet build RentalCredits -o "$dir\B"
    if ($LASTEXITCODE -ne 0) { throw "B did not build" }
    dotnet build RentalTransactions -o "$dir\A"
    if ($LASTEXITCODE -ne 0) { throw "A did not build" }

    $env:JWT_SECRET = "wrong-secret-wrong-secret-wrong-secret"
    $forged = .\new-token.ps1 -Role admin
    $env:JWT_SECRET = "test-secret-test-secret-test-secret"
    $admin = .\new-token.ps1 -Role admin
    $user = .\new-token.ps1 -Role user
    $expired = .\new-token.ps1 -Role user -Minutes -5

    $env:Kestrel__Endpoints__Grpc__Url = "http://localhost:15001"
    $b = Start-Process dotnet -ArgumentList "RentalCredits.dll" -WorkingDirectory "$dir\B" -PassThru -WindowStyle Hidden
    Remove-Item Env:Kestrel__Endpoints__Grpc__Url
    $env:CapacityUrl = "http://localhost:15001"
    $env:ASPNETCORE_URLS = $url
    $a = Start-Process dotnet -ArgumentList "RentalTransactions.dll" -WorkingDirectory "$dir\A" -PassThru -WindowStyle Hidden
    Remove-Item Env:CapacityUrl, Env:ASPNETCORE_URLS
    Start-Sleep 8

    Write-Host "`nREST CRUD"
    Check "reset" 204 (Status POST "/api/reset" $admin)
    $id = NewRental 5 3
    Check "POST reserves 15" 4364 (Credits)
    Check "GET" 200 (Status GET "/api/rentals/$id" $admin)
    Check "PUT" 200 (Status PUT "/api/rentals/$id" $admin (Body 2 4))
    $updatedRental = (& curl.exe -s "$url/api/rentals/$id" -H "Authorization: Bearer $admin" | ConvertFrom-Json)
    Check "GET after PUT quantity" 2 $updatedRental.quantity
    Check "GET after PUT days" 4 $updatedRental.days
    Check "GET after PUT credits" 8 $updatedRental.credits
    Check "PUT adjusts to 8" 4371 (Credits)
    Check "DELETE" 200 (Status DELETE "/api/rentals/$id" $admin)
    Check "DELETE releases" 4379 (Credits)
    Check "second DELETE" 409 (Status DELETE "/api/rentals/$id" $admin)
    Check "state unchanged" 4379 (Credits)
    Check "GET unknown" 404 (Status GET "/api/rentals/banana" $admin)

    Write-Host "`nBusiness rule and validation"
    Check "days 0" 422 (Status POST "/api/rentals" $admin (Body 1 0))
    Check "days 5" 422 (Status POST "/api/rentals" $admin (Body 1 5))
    Check "quantity 0" 400 (Status POST "/api/rentals" $admin (Body 0 2))
    Check "empty renter" 400 (Status POST "/api/rentals" $admin (Body 1 2 ""))
    Check "state unchanged" 4379 (Credits)
    Check "days 1" 201 (Status POST "/api/rentals" $admin (Body 1 1))
    Check "days 4" 201 (Status POST "/api/rentals" $admin (Body 1 4))

    Write-Host "`nInsufficient capacity"
    Status POST "/api/reset" $admin | Out-Null
    Check "too many credits" 409 (Status POST "/api/rentals" $admin (Body 4380 1))
    Check "state unchanged" 4379 (Credits)

    Write-Host "`nSOAP"
    Check "valid response" $true ((Soap "4359-R1") -match "4379")
    Check "fault for invalid ID" $true ((Soap "banana") -match "Invalid resource ID")

    Write-Host "`nJWT and roles"
    $id = NewRental 1 1
    Check "missing token" 401 (Status GET "/api/rentals/$id")
    Check "garbage token" 401 (Status GET "/api/rentals/$id" "garbage")
    Check "wrong signature" 401 (Status GET "/api/rentals/$id" $forged)
    Check "expired token" 401 (Status GET "/api/rentals/$id" $expired)
    Check "user GET" 200 (Status GET "/api/rentals/$id" $user)
    Check "user PUT" 403 (Status PUT "/api/rentals/$id" $user (Body 2 2))
    Check "user DELETE" 403 (Status DELETE "/api/rentals/$id" $user)
    Check "state unchanged" 4378 (Credits)

    Write-Host "`nWebSocket"
    Status POST "/api/reset" $admin | Out-Null
    $ws = New-Object System.Net.WebSockets.ClientWebSocket
    $ws.Options.SetRequestHeader("Authorization", "Bearer $user")
    $none = [Threading.CancellationToken]::None
    [void]$ws.ConnectAsync([Uri]"ws://localhost:18090/ws", $none).GetAwaiter().GetResult()
    $subscribe = [Text.Encoding]::UTF8.GetBytes('{"resourceId":"4359-R1"}')
    $segment = New-Object "System.ArraySegment[byte]" -ArgumentList @(,$subscribe)
    [void]$ws.SendAsync($segment, [Net.WebSockets.WebSocketMessageType]::Text, $true, $none).GetAwaiter().GetResult()
    $ack = Receive $ws
    Check "WebSocket subscription ack" $true ($ack -match '"type":"ack"')
    NewRental 1 1 | Out-Null
    $event = Receive $ws | ConvertFrom-Json
    Check "WebSocket capacity notification" $true ($event.eventType -eq "created" -and $event.remainingCapacity -eq 4378)

    Write-Host "`nService B outage"
    Check "reset before outage" 204 (Status POST "/api/reset" $admin)
    Check "capacity before outage" 4379 (Credits)
    Stop-Process -Id $b.Id -Force
    $b.WaitForExit()
    try {
        Check "POST while Service B is stopped" 503 (Status POST "/api/rentals" $admin (Body 1 1 "outage-test"))
    }
    finally {
        $env:Kestrel__Endpoints__Grpc__Url = "http://localhost:15001"
        $b = Start-Process dotnet -ArgumentList "RentalCredits.dll" -WorkingDirectory "$dir\B" -PassThru -WindowStyle Hidden
        Remove-Item Env:Kestrel__Endpoints__Grpc__Url -ErrorAction SilentlyContinue
    }
    $serviceBReady = WaitForCapacityService
    Check "Service B restarted" $true $serviceBReady
    if ($serviceBReady) { $recoveredCapacity = Credits } else { $recoveredCapacity = "unavailable" }
    Check "capacity unchanged after recovery" 4379 $recoveredCapacity
    Check "failed POST created no transaction event" "timeout" (Receive $ws)

    Write-Host "`nResults"
    if ($script:failed -eq 0) { Write-Host "All checks passed" -ForegroundColor Green }
    else { Write-Host "$script:failed check(s) failed" -ForegroundColor Red }
}
catch {
    Write-Host "FAIL  $($_.Exception.Message)" -ForegroundColor Red
    $script:failed++
}
finally {
    if ($ws) { $ws.Abort(); $ws.Dispose() }
    foreach ($process in @($a, $b)) {
        if ($process -and -not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    }
    if ($null -eq $oldSecret) { Remove-Item Env:JWT_SECRET -ErrorAction SilentlyContinue }
    else { $env:JWT_SECRET = $oldSecret }
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
}

if ($script:failed -gt 0) { exit 1 }
exit 0
