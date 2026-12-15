param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$Root = [IO.Path]::GetFullPath($Root)
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$files = @()
foreach ($directory in @('web','runtime','vendor/gdre','vendor/keydot','licenses')) { $files += Get-ChildItem -LiteralPath (Join-Path $Root $directory) -Recurse -File }
foreach ($name in (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'public-documents.json') | ConvertFrom-Json)) { $files += Get-Item -LiteralPath (Join-Path $Root $name) }
foreach ($name in @('README.md','README.en.md','LICENSE','THIRD_PARTY.md','dependencies.lock.json')) { $files += Get-Item -LiteralPath (Join-Path $Root $name) }
New-Item -ItemType Directory -Force -Path (Join-Path $Root 'local') | Out-Null
$archivePath = Join-Path $Root 'local/payload.zip'
$manifest = [ordered]@{}
$stream = [IO.File]::Open($archivePath,[IO.FileMode]::Create,[IO.FileAccess]::ReadWrite)
$zip = New-Object IO.Compression.ZipArchive($stream,[IO.Compression.ZipArchiveMode]::Create,$false)
try {
    foreach ($file in ($files | Sort-Object FullName)) {
        $relative = $file.FullName.Substring($Root.Length + 1).Replace('\','/')
        if ($relative.StartsWith('../') -or $relative.Contains(':')) { throw 'Invalid payload path.' }
        $manifest[$relative] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$relative,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    $entry = $zip.CreateEntry('manifest.json')
    $writer = New-Object IO.StreamWriter($entry.Open(),(New-Object Text.UTF8Encoding($false)))
    try { $writer.Write(($manifest | ConvertTo-Json -Depth 5)) } finally { $writer.Dispose() }
} finally { $zip.Dispose(); $stream.Dispose() }
Write-Host ('Embedded components: ' + $manifest.Count)
