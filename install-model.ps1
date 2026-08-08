$ErrorActionPreference = 'Stop'
$ollama = Join-Path $env:LOCALAPPDATA 'Programs\Ollama\ollama.exe'
if (-not (Test-Path $ollama)) { $ollama = (Get-Command ollama.exe -ErrorAction SilentlyContinue).Source }
if (-not (Test-Path $ollama)) { throw 'Ollama не найдена после установки.' }

try { Invoke-RestMethod 'http://127.0.0.1:11434/api/tags' -TimeoutSec 2 | Out-Null }
catch {
    $app = Join-Path (Split-Path $ollama) 'ollama app.exe'
    if (Test-Path $app) { Start-Process $app -WindowStyle Hidden } else { Start-Process $ollama -ArgumentList 'serve' -WindowStyle Hidden }
    Start-Sleep -Seconds 4
}
& $ollama pull qwen3.5:4b
if ($LASTEXITCODE -ne 0) { throw 'Не удалось загрузить qwen3.5:4b.' }
