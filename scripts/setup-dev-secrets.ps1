# Creates the local development secrets: the JWT signing key and the first admin account, and the
# demo customer that has a completed stay.
# Secrets that already exist are kept. Show them with:
#   dotnet user-secrets list --project src/HotelBooking.API
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../src/HotelBooking.API'

function New-RandomHex([int]$byteCount) {
    $bytes = New-Object byte[] $byteCount
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $generator.GetBytes($bytes)
    $generator.Dispose()
    return -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

$existing = dotnet user-secrets list --project $project

function Set-SecretIfMissing([string]$name, [string]$value) {
    if ($existing -match "^$([regex]::Escape($name)) = ") {
        Write-Host "Kept $name"
        return
    }
    dotnet user-secrets set $name $value --project $project | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Could not save $name" }
    Write-Host "Created $name"
}

Set-SecretIfMissing 'Jwt:Key' (New-RandomHex 48)
Set-SecretIfMissing 'SeedAdmin:Email' 'admin@hotelbooking.local'
Set-SecretIfMissing 'SeedAdmin:Password' ('Aa1!' + (New-RandomHex 8))
Set-SecretIfMissing 'SeedDemo:Email' 'customer@hotelbooking.local'
Set-SecretIfMissing 'SeedDemo:Password' ('Aa1!' + (New-RandomHex 8))
