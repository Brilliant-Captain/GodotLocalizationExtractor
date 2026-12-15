param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$lock = Get-Content -LiteralPath (Join-Path $Root 'dependencies.lock.json') -Raw | ConvertFrom-Json
$component = $lock.gdre
$destination = Join-Path $Root 'vendor\gdre'
$ready = $true
foreach ($property in $component.files.PSObject.Properties) {
    $file = Join-Path $destination $property.Name
    if (!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $property.Value) { $ready = $false }
}
if ($ready) { Write-Host 'GDRE verified.' }
if (!$ready) {
$archive = Join-Path ([IO.Path]::GetTempPath()) ('gloc-gdre-' + [guid]::NewGuid().ToString('N') + '.zip')
try {
    Invoke-WebRequest -Uri $component.url -OutFile $archive
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $component.archiveSha256) { throw 'GDRE archive checksum mismatch.' }
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        foreach ($entry in $zip.Entries) {
            if ($entry.FullName -ne $entry.Name -or !$component.files.PSObject.Properties[$entry.Name]) { throw 'Unexpected dependency archive entry.' }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $destination $entry.Name), $true)
        }
    } finally { $zip.Dispose() }
    foreach ($property in $component.files.PSObject.Properties) {
        if ((Get-FileHash -LiteralPath (Join-Path $destination $property.Name) -Algorithm SHA256).Hash -ne $property.Value) { throw 'GDRE component checksum mismatch.' }
    }
} finally { if (Test-Path -LiteralPath $archive) { Remove-Item -LiteralPath $archive } }
Write-Host 'GDRE downloaded and verified.'

}
$keydot = $lock.keydot
$keydotPath = Join-Path $Root 'vendor/keydot/keydot.exe'
if (!(Test-Path -LiteralPath $keydotPath) -or (Get-FileHash -LiteralPath $keydotPath -Algorithm SHA256).Hash -ne $keydot.sha256) {
    $keydotTemp = Join-Path ([IO.Path]::GetTempPath()) ('gloc-keydot-' + [guid]::NewGuid().ToString('N') + '.exe')
    try {
        Invoke-WebRequest -Uri $keydot.url -OutFile $keydotTemp
        if ((Get-FileHash -LiteralPath $keydotTemp -Algorithm SHA256).Hash -ne $keydot.sha256) { throw 'KeyDot checksum mismatch.' }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $keydotPath) | Out-Null
        Copy-Item -LiteralPath $keydotTemp -Destination $keydotPath -Force
    } finally { if (Test-Path -LiteralPath $keydotTemp) { Remove-Item -LiteralPath $keydotTemp } }
}
Write-Host 'KeyDot verified.'
