param([switch]$SkipInstall)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Push-Location (Join-Path $PSScriptRoot 'ai-ui')
try {
    if (!$SkipInstall) {
        npm ci --ignore-scripts --no-audit --no-fund
        if ($LASTEXITCODE -ne 0) { throw 'AI UI dependency installation failed.' }
    }
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'AI UI build failed.' }
} finally { Pop-Location }
