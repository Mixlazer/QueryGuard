$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$publishDir = [IO.Path]::GetFullPath((Join-Path $root 'dist\QueryGuard'))
$distDir = [IO.Path]::GetFullPath((Join-Path $root 'dist'))
if ([IO.Path]::GetDirectoryName($publishDir) -ne $distDir) { throw 'Небезопасный путь публикации.' }

Set-Location $root
dotnet run --project '.\QueryGuard.Checks\QueryGuard.Checks.csproj' -c Release
if (Test-Path $publishDir) { Remove-Item -LiteralPath $publishDir -Recurse -Force }
dotnet publish '.\QueryGuard.WinUI\QueryGuard.WinUI.csproj' -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $publishDir

$iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $candidate = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
    if (Test-Path $candidate) { $iscc = $candidate }
}
if ($iscc) { & $iscc '.\installer.iss' }
else { Write-Warning 'Приложение собрано. Для setup.exe установите Inno Setup 6 и повторите build.ps1.' }
