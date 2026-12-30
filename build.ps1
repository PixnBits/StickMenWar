# Publishes a self-contained single-file screensaver.
# Run from the repository root on Windows:
#   powershell -ExecutionPolicy Bypass -File .\build.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

dotnet publish "$root\src\StickMenWar\StickMenWar.csproj" -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=embedded `
    -o "$root\publish"

Copy-Item "$root\publish\StickMenWar.exe" "$root\publish\StickMenWar.scr" -Force
Write-Host "Created $root\publish\StickMenWar.scr"
Write-Host "Double-click the .scr for settings, or copy it to C:\Windows\System32 and pick StickMenWar in screensaver settings."
