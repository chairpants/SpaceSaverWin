# Builds a self-contained, single-file SpaceSaver.exe for Windows x64.
# Output: publish\win-x64\SpaceSaver.exe  (no .NET install required to run it)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish SpaceSaver\SpaceSaver.csproj -p:PublishProfile=win-x64
$exe = Join-Path $PSScriptRoot 'publish\win-x64\SpaceSaver.exe'
if (Test-Path $exe) {
    $mb = [Math]::Round((Get-Item $exe).Length / 1MB, 1)
    Write-Host "`nBuilt $exe ($mb MB)" -ForegroundColor Green
} else {
    Write-Host "Publish finished but SpaceSaver.exe was not found." -ForegroundColor Yellow
}
