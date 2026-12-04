# ResQ - first-time setup on a new computer.
# Right-click this file > "Run with PowerShell" (or run: powershell -ExecutionPolicy Bypass -File .\Setup_ResQ.ps1)
# It saves the settings in User Secrets on THIS computer only. Nothing secret is written in the project files.

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$api = Join-Path $PSScriptRoot 'ResQ.API'

Write-Host ''
Write-Host '=== ResQ setup ===' -ForegroundColor Cyan

# 1) .NET 10 is needed.
$sdks = (& dotnet --list-sdks 2>$null) -join "`n"
if ($sdks -notmatch '(^|\n)10\.') {
    Write-Host 'The .NET 10 SDK is not installed on this computer. Install it first (Visual Studio 2026 includes it).' -ForegroundColor Red
    Read-Host 'Press Enter to close'
    exit 1
}

# Passwords must follow the site rules: 8+ characters, a capital letter, a small letter, a number and a symbol.
function Read-Password([string]$who) {
    while ($true) {
        $p = Read-Host "Choose a password for $who (example style: Demo@1234)"
        if ($p.Length -ge 8 -and $p -cmatch '[A-Z]' -and $p -cmatch '[a-z]' -and $p -match '[0-9]' -and $p -match '[^A-Za-z0-9]') { return $p }
        Write-Host '  Not strong enough: 8+ characters, capital, small, number and a symbol like @' -ForegroundColor Yellow
    }
}

$admin = Read-Password 'admin@resq.local (admin)'
$team  = Read-Password 'team@resq.local (team)'
$demo  = Read-Password 'demo@resq.local (citizen with 3 ready reports)'
$gemini = Read-Host 'Gemini API key (paste it, or press Enter to skip - the AI will use keyword rules)'

# A new random key for the login tickets (JWT).
$bytes = New-Object byte[] 48
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$jwt = [Convert]::ToBase64String($bytes)

function Set-Secret([string]$name, [string]$value) {
    & dotnet user-secrets set $name $value --project $api | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Could not save $name" }
}

Write-Host 'Saving the settings...'
Set-Secret 'ConnectionStrings:ResQDb' 'Server=(localdb)\MSSQLLocalDB;Database=ResQDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True'
Set-Secret 'Jwt:Key' $jwt
Set-Secret 'Seed:AdminPassword' $admin
Set-Secret 'Seed:TeamPassword' $team
Set-Secret 'Seed:DemoPassword' $demo
if ($gemini.Trim()) { Set-Secret 'Ai:ApiKey' $gemini.Trim() }

Write-Host ''
Write-Host 'Done!' -ForegroundColor Green
Write-Host 'Now open ResQ.slnx in Visual Studio, start ResQ.API and ResQ.Web together.'
Write-Host 'The database and the accounts are created the first time the API starts.'
Read-Host 'Press Enter to close'
