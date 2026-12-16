param(
    [ValidateSet("user", "admin")] [string]$Role = "user",
    [int]$Minutes = 60
)

if (-not $env:JWT_SECRET) { throw "Set `$env:JWT_SECRET first" }

function ConvertTo-Base64Url([byte[]]$bytes) {
    [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

$utf8 = [Text.Encoding]::UTF8
$header = '{"alg":"HS256","typ":"JWT"}'
$payload = @{
    sub  = "dummy-$Role"
    role = $Role
    iss  = "rental-auth"
    aud  = "rental-api"
    exp  = [DateTimeOffset]::UtcNow.AddMinutes($Minutes).ToUnixTimeSeconds()
} | ConvertTo-Json -Compress

$unsigned = (ConvertTo-Base64Url $utf8.GetBytes($header)) + "." + (ConvertTo-Base64Url $utf8.GetBytes($payload))
$hmac = New-Object System.Security.Cryptography.HMACSHA256
$hmac.Key = $utf8.GetBytes($env:JWT_SECRET)
"$unsigned." + (ConvertTo-Base64Url $hmac.ComputeHash($utf8.GetBytes($unsigned)))