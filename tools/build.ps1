param([switch]$SkipBootstrap)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$SkipBootstrap) { & (Join-Path $PSScriptRoot 'bootstrap.ps1') }
Push-Location $root
try {
    dotnet run --project tests/GodotLocalization.Tests.csproj -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
    & (Join-Path $PSScriptRoot 'package-payload.ps1') -Root $root
    & (Join-Path $PSScriptRoot 'audit-payload.ps1') -Archive (Join-Path $root 'local/payload.zip')
    dotnet publish src/App/GodotLocalizationExtractor.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:BundleBuild=true -p:DebugType=None -o local/publish-single
    if ($LASTEXITCODE -ne 0) { throw 'Desktop build failed.' }
    [xml]$props = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw
    $version = $props.Project.PropertyGroup.Version
    $output = Join-Path $root ('release/v' + $version)
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    $executable = Join-Path $output 'GodotLocalizationExtractor.exe'
    Copy-Item -LiteralPath (Join-Path $root 'local/publish-single/GodotLocalizationExtractor.exe') -Destination $executable -Force
    $hash = (Get-FileHash -LiteralPath $executable -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText((Join-Path $root ('release/GodotLocalizationExtractor-' + $version + '.sha256')),$hash + '  GodotLocalizationExtractor.exe' + [Environment]::NewLine)
    Write-Host ('Single EXE ready: ' + $executable)
} finally { Pop-Location }
