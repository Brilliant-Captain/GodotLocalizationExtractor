param([Parameter(Mandatory=$true)][string]$Archive,[string]$DenyFile='')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$expected = @(Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'public-documents.json') | ConvertFrom-Json)
$denied = @()
if ($DenyFile) { $denied = @(Get-Content -Raw -LiteralPath $DenyFile | ConvertFrom-Json) }
$zip = [IO.Compression.ZipFile]::OpenRead([IO.Path]::GetFullPath($Archive))
try {
    $actual = @($zip.Entries | Where-Object { $_.FullName.StartsWith('docs/') } | ForEach-Object { $_.FullName })
    if (@(Compare-Object ($actual | Sort-Object) ($expected | Sort-Object)).Count) { throw 'Release documentation allowlist mismatch.' }
    foreach ($entry in $zip.Entries) {
        $name = $entry.FullName
        if ($name -match '^(local/|tests/|docs/plans/)' -or $name.Contains('verification-')) { throw ('Private artifact: ' + $name) }
        if ($name.StartsWith('licenses/') -or $name -notmatch '\.(md|html|js|gd|css|json)$') { continue }
        $reader = New-Object IO.StreamReader($entry.Open(),[Text.Encoding]::UTF8)
        try { $text = $reader.ReadToEnd() } finally { $reader.Dispose() }
        if ($text -match '[A-Z]:[/\\](Users|SteamLibrary|tool)[/\\]') { throw ('Private content: ' + $name) }
        foreach ($phrase in $denied) { if ($text.IndexOf([string]$phrase,[StringComparison]::OrdinalIgnoreCase) -ge 0) { throw ('Excluded content: ' + $name) } }
    }
    Write-Host ('Release content verified: ' + $zip.Entries.Count + ' files, public documents: ' + $expected.Count)
} finally { $zip.Dispose() }
