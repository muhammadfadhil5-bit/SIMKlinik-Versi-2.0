param(
    [int]$Port = 5180
)

$ErrorActionPreference = 'Stop'
$serverRoot = Join-Path $PSScriptRoot 'backend'
$project = Join-Path $serverRoot 'ServerCloud.Api.csproj'

$listener = Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue
if ($listener) {
    throw "Port $Port sedang dipakai oleh PID $($listener[0].OwningProcess). Tutup proses tersebut terlebih dahulu."
}

Push-Location $serverRoot
try {
    dotnet build $project -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build backend C# gagal.' }
    $env:ASPNETCORE_URLS = "http://localhost:$Port"
    Write-Host "Cloud ERP C# berjalan di http://localhost:$Port"
    dotnet .\bin\Release\net10.0\ServerCloud.Api.dll
}
finally {
    Pop-Location
}
