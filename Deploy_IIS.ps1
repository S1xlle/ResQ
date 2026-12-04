# ResQ - publish to IIS on this computer.
# Right-click > Run with PowerShell. It asks for admin rights (IIS needs them).
# Result:  Web  https://localhost:44380      API  https://localhost:44381
# The secret settings are read from this computer's User Secrets and stored only in IIS (not in the project files).

param([switch]$Elevated)
$ErrorActionPreference = 'Stop'

# 0) Run as admin (Windows shows a Yes/No box).
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Elevated"
    exit
}

$log = Join-Path $PSScriptRoot 'Deploy_IIS.log'
Start-Transcript -Path $log -Force | Out-Null
try {
    $src  = $PSScriptRoot
    $root = 'C:\inetpub\ResQ'
    $apiDir = Join-Path $root 'api'; $webDir = Join-Path $root 'web'
    $webPort = 44380; $apiPort = 44381
    $apiPool = 'ResQApi'; $webPool = 'ResQWeb'

    Write-Host '=== ResQ -> IIS ===' -ForegroundColor Cyan

    # 1) Check IIS and the ASP.NET Core Module.
    if (-not (Test-Path "$env:windir\System32\inetsrv\appcmd.exe")) { throw 'IIS is not turned on. Windows Features > Internet Information Services.' }
    if (-not (Test-Path "$env:ProgramFiles\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll")) { throw 'Install the ASP.NET Core Hosting Bundle (.NET 10) first, then run this again.' }

    # 2) Read the settings from User Secrets (same as Visual Studio uses).
    $secrets = @{}
    foreach ($l in (& dotnet user-secrets list --project (Join-Path $src 'ResQ.API'))) {
        $i = $l.IndexOf(' = '); if ($i -gt 0) { $secrets[$l.Substring(0, $i)] = $l.Substring($i + 3) }
    }
    foreach ($k in 'ConnectionStrings:ResQDb', 'Jwt:Key') { if (-not $secrets[$k]) { throw "User Secret $k is missing. Run Setup_ResQ.ps1 first." } }
    $conn = $secrets['ConnectionStrings:ResQDb']
    if ($conn -match '(?i)localdb') { Write-Warning 'LocalDB does not work well with IIS. Use SQL Server Express, or run the project from Visual Studio.' }

    # 3) Stop the old sites (files are in use), then publish.
    Import-Module WebAdministration
    foreach ($p in $apiPool, $webPool) { if (Test-Path "IIS:\AppPools\$p") { if ((Get-WebAppPoolState $p).Value -eq 'Started') { Stop-WebAppPool $p } } }
    Start-Sleep -Seconds 2
    Write-Host 'Publishing the API...'
    & dotnet publish (Join-Path $src 'ResQ.API\ResQ.API.csproj') -c Release -o $apiDir --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'API publish failed.' }
    Write-Host 'Publishing the Web site...'
    & dotnet publish (Join-Path $src 'ResQ.Web\ResQ.Web.csproj') -c Release -o $webDir --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Web publish failed.' }

    # 4) App pools (no .NET Framework: ASP.NET Core runs by itself) and sites.
    foreach ($p in $apiPool, $webPool) {
        if (-not (Test-Path "IIS:\AppPools\$p")) { New-WebAppPool $p | Out-Null }
        Set-ItemProperty "IIS:\AppPools\$p" -Name managedRuntimeVersion -Value ''
        Set-ItemProperty "IIS:\AppPools\$p" -Name processModel.loadUserProfile -Value $true
        Set-ItemProperty "IIS:\AppPools\$p" -Name startMode -Value 'AlwaysRunning'
    }
    function Set-Site($name, $dir, $pool, $port) {
        if (-not (Test-Path "IIS:\Sites\$name")) { New-Website -Name $name -PhysicalPath $dir -ApplicationPool $pool -Port $port -Ssl | Out-Null }
        else { Set-ItemProperty "IIS:\Sites\$name" -Name physicalPath -Value $dir; Set-ItemProperty "IIS:\Sites\$name" -Name applicationPool -Value $pool }
        # HTTPS certificate: the trusted "IIS Express Development Certificate" for localhost.
        $cert = Get-ChildItem Cert:\LocalMachine\My | Where-Object { $_.Subject -eq 'CN=localhost' -and $_.NotAfter -gt (Get-Date) } | Sort-Object NotAfter -Descending | Select-Object -First 1
        if (-not $cert) { throw 'No localhost certificate found (install IIS Express / Visual Studio).' }
        # The Web site calls the API over HTTPS, so the IIS sites must trust this localhost certificate too.
        if (-not (Get-ChildItem Cert:\LocalMachine\Root | Where-Object { $_.Thumbprint -eq $cert.Thumbprint })) {
            $store = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root', 'LocalMachine')
            $store.Open('ReadWrite'); $store.Add($cert); $store.Close()
            Write-Host 'The localhost certificate is now trusted on this computer.'
        }
        $show = & netsh http show sslcert ipport=0.0.0.0:$port 2>$null
        if (-not ($show -match $cert.Thumbprint)) {
            & netsh http delete sslcert ipport=0.0.0.0:$port 2>$null | Out-Null
            & netsh http add sslcert ipport=0.0.0.0:$port certhash=$($cert.Thumbprint) appid='{214124cd-d05b-4309-9af9-9caa44b2b74a}' | Out-Null
        }
    }
    Set-Site 'ResQ-API' $apiDir $apiPool $apiPort
    Set-Site 'ResQ-Web' $webDir $webPool $webPort

    # 5) Settings for each site, stored in IIS (applicationHost.config), not in the project.
    function Set-Env($pool, $vars) {
        $path = 'system.applicationHost/applicationPools'
        Clear-WebConfiguration -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter "$path/add[@name='$pool']/environmentVariables" -ErrorAction SilentlyContinue
        foreach ($k in $vars.Keys) {
            if ($vars[$k]) { Add-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter "$path/add[@name='$pool']/environmentVariables" -Name '.' -Value @{ name = $k; value = $vars[$k] } }
        }
    }
    Set-Env $apiPool ([ordered]@{
        'ASPNETCORE_ENVIRONMENT'   = 'Production'
        'ConnectionStrings__ResQDb' = $conn
        'Jwt__Key'                 = $secrets['Jwt:Key']
        'Ai__ApiKey'               = $secrets['Ai:ApiKey']
        'Email__ApiKey'            = $secrets['Email:ApiKey']
        'Email__FromAddress'       = $secrets['Email:FromAddress']
        'Seed__AdminPassword'      = $secrets['Seed:AdminPassword']
        'Seed__TeamPassword'       = $secrets['Seed:TeamPassword']
        'Seed__DemoPassword'       = $secrets['Seed:DemoPassword']
        'Cors__Origins__2'         = "https://localhost:$webPort"
    })
    Set-Env $webPool ([ordered]@{
        'ASPNETCORE_ENVIRONMENT' = 'Production'
        'Api__BaseUrl'           = "https://localhost:$apiPort"
    })

    # 6) Let the API save uploaded photos.
    & icacls $apiDir /grant "IIS AppPool\$($apiPool):(OI)(CI)M" /T /Q | Out-Null

    # 7) Database: give the API's IIS identity access (SQL Server Express).
    if ($conn -notmatch '(?i)localdb') {
        $server = ([regex]::Match($conn, '(?i)(Server|Data Source)=([^;]+)')).Groups[2].Value
        $db = ([regex]::Match($conn, '(?i)(Database|Initial Catalog)=([^;]+)')).Groups[2].Value
        $login = "IIS APPPOOL\$apiPool"
        $sql = "IF SUSER_ID(N'$login') IS NULL CREATE LOGIN [$login] FROM WINDOWS; " +
               "USE [$db]; IF USER_ID(N'$login') IS NULL CREATE USER [$login] FOR LOGIN [$login]; ALTER ROLE db_owner ADD MEMBER [$login];"
        $cs = "Server=$server;Database=master;Integrated Security=True;TrustServerCertificate=True"
        $c = New-Object System.Data.SqlClient.SqlConnection $cs; $c.Open()
        $cmd = $c.CreateCommand(); $cmd.CommandText = $sql; [void]$cmd.ExecuteNonQuery(); $c.Close()
        Write-Host "Database access given to $login."
    }

    # 8) Start everything.
    foreach ($p in $apiPool, $webPool) { Start-WebAppPool $p -ErrorAction SilentlyContinue }
    Start-Website 'ResQ-API' -ErrorAction SilentlyContinue; Start-Website 'ResQ-Web' -ErrorAction SilentlyContinue

    Write-Host ''
    Write-Host 'Done!' -ForegroundColor Green
    Write-Host "Open:  https://localhost:$webPort"
    Start-Process "https://localhost:$webPort"
}
catch {
    Write-Host ('ERROR: ' + $_.Exception.Message) -ForegroundColor Red
}
finally {
    Stop-Transcript | Out-Null
    if ($Elevated) { Read-Host 'Press Enter to close' }
}
