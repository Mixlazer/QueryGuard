$ErrorActionPreference = 'Stop'
$ollama = Join-Path $env:LOCALAPPDATA 'Programs\Ollama\ollama.exe'
if (-not (Test-Path $ollama)) { $ollama = (Get-Command ollama.exe -ErrorAction SilentlyContinue).Source }
if (-not $ollama -or -not (Test-Path -LiteralPath $ollama)) { throw 'Ollama was not found after installation.' }

$tags = 'http://127.0.0.1:11434/api/tags'
$model = 'qwen3.5:4b'
try { $available = Invoke-RestMethod $tags -TimeoutSec 4 }
catch {
    $app = Join-Path (Split-Path $ollama) 'ollama app.exe'
    if (Test-Path $app) { Start-Process -FilePath $app -WindowStyle Hidden }
    else { Start-Process -FilePath $ollama -ArgumentList 'serve' -WindowStyle Hidden }
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    do {
        Start-Sleep -Seconds 1
        try { $available = Invoke-RestMethod $tags -TimeoutSec 4; break }
        catch { if ([DateTime]::UtcNow -ge $deadline) { throw 'Local Ollama failed to start.' } }
    } while ($true)
}
if ($available.models.name -contains $model) {
    Write-Output "$model is already installed."
    return
}
$env:OLLAMA_HOST = '127.0.0.1:11434'
& $ollama pull $model
if ($LASTEXITCODE -ne 0) { throw "Could not download $model." }
