param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$solutionRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$processes = @()
Push-Location $solutionRoot
try {
    if (-not $NoBuild) {
        dotnet build MeridianSso.sln --configuration Release
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    foreach ($port in @(5100, 5101, 5102)) {
        $occupied = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
        if ($occupied) { throw "Port $port is already in use. Stop the existing demo first." }
    }
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    foreach ($name in @('IdentityHost', 'Atlas.Projects', 'Beacon.Benefits')) {
        $project = Join-Path $solutionRoot "src/$name"
        $runtime = Join-Path $project 'App_Data'
        New-Item -ItemType Directory -Force -Path $runtime | Out-Null
        $processes += Start-Process -FilePath 'dotnet' -ArgumentList "bin/Release/net10.0/$name.dll" -WorkingDirectory $project -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runtime 'stdout.log') -RedirectStandardError (Join-Path $runtime 'stderr.log')
    }
    foreach ($port in @(5100, 5101, 5102)) {
        $ready = $false
        for ($attempt = 0; $attempt -lt 100; $attempt++) {
            if ($processes | Where-Object { $_.HasExited }) { throw 'A service exited. Check src/*/App_Data/*.log.' }
            try { $ready = (Invoke-WebRequest "http://localhost:$port/health" -TimeoutSec 2).StatusCode -eq 200 } catch { }
            if ($ready) { break }
            Start-Sleep -Milliseconds 200
        }
        if (-not $ready) { throw "Service on port $port did not become ready." }
    }
    Write-Host 'Demo ready. Atlas: http://localhost:5101 | Beacon: http://localhost:5102 | Identity: http://localhost:5100'
    Write-Host 'Demo account: alice@meridian.example / Meridian!Demo2026'
    Write-Host 'Press Ctrl+C to stop all three services. Logs: src/*/App_Data/*.log'
    while ($true) {
        if ($processes | Where-Object { $_.HasExited }) { throw 'A service stopped. Check src/*/App_Data/*.log.' }
        Start-Sleep -Seconds 1
    }
}
finally {
    foreach ($process in $processes) {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    }
    Pop-Location
}
