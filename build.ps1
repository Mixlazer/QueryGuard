$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$publishDir = [IO.Path]::GetFullPath((Join-Path $root 'dist\QueryGuard'))
$distDir = [IO.Path]::GetFullPath((Join-Path $root 'dist'))
if ([IO.Path]::GetDirectoryName($publishDir) -ne $distDir) { throw 'Unsafe publish path.' }

Set-Location $root
dotnet run --project '.\QueryGuard.Checks\QueryGuard.Checks.csproj' -c Release
if ($LASTEXITCODE -ne 0) { throw "QueryGuard checks failed ($LASTEXITCODE)." }
if (Test-Path $publishDir) { Remove-Item -LiteralPath $publishDir -Recurse -Force }
dotnet publish '.\QueryGuard.WinUI\QueryGuard.WinUI.csproj' -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "QueryGuard publish failed ($LASTEXITCODE)." }

$iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $candidate = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
    if (Test-Path $candidate) { $iscc = $candidate }
}
if ($iscc) {
    & $iscc '.\installer.iss'
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed ($LASTEXITCODE)." }
}
else { Write-Warning 'App published. Install Inno Setup 6 and rerun build.ps1 to build setup.exe.' }
