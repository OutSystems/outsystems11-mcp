#Requires -Version 7.3
<#
.SYNOPSIS
    Builds the release zip of the servicestudio-mcp-oml skill for a vX.Y.Z tag.

.DESCRIPTION
    Zips the skill folder as committed at the tag, minus what agents don't read, with the tag's
    version written into SKILL.md's metadata.version, and writes the zip's SHA-256 beside it. The
    files come from the tag, not the working tree, and entries are sorted and carry a fixed
    timestamp, so a tag gives the same content on any checkout. The compressed bytes can still
    differ between operating systems and .NET versions, so the GitHub Release must carry the one
    zip this script built: Service Studio builds download it and name its SHA-256.

.EXAMPLE
    ./release/build-release.ps1 v2.0.0 out
#>
param(
    [Parameter(Mandatory)] [string] $Tag,
    [Parameter(Mandatory)] [string] $OutDir
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$SkillFolder = 'servicestudio-mcp-oml'
$SkillMd = "$SkillFolder/SKILL.md"
$Excluded = @("$SkillFolder/generation/", "$SkillFolder/test_outputs/", "$SkillFolder/effectiveness.yml")
$VersionPlaceholder = [regex] '(?m)^  version: 0\.0\.0-dev(?=\r?$)'
$EntryTime = [DateTimeOffset]::new(1980, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
$Utf8 = [Text.UTF8Encoding]::new($false)

function Exit-WithError([string] $message) {
    $Host.UI.WriteErrorLine($message)
    exit 1
}

function Test-Excluded([string] $path) {
    foreach ($excluded in $Excluded) {
        if ($path -eq $excluded -or ($excluded.EndsWith('/') -and $path.StartsWith($excluded, [StringComparison]::Ordinal))) {
            return $true
        }
    }
    return $false
}

function Read-TarFiles([string] $tarPath) {
    $files = [Collections.Generic.SortedDictionary[string, byte[]]]::new([StringComparer]::Ordinal)
    $reader = [Formats.Tar.TarReader]::new([IO.File]::OpenRead($tarPath))
    try {
        while ($null -ne ($entry = $reader.GetNextEntry())) {
            $isFile = $entry.EntryType -in [Formats.Tar.TarEntryType]::RegularFile, [Formats.Tar.TarEntryType]::V7RegularFile
            if ($isFile -and -not (Test-Excluded $entry.Name)) {
                $content = [IO.MemoryStream]::new()
                if ($null -ne $entry.DataStream) {
                    $entry.DataStream.CopyTo($content)
                }
                $files[$entry.Name] = $content.ToArray()
            }
        }
    } finally {
        $reader.Dispose()
    }
    return , $files
}

if ($Tag -notmatch '^v(\d+\.\d+\.\d+)$') {
    Exit-WithError "Tag '$Tag' is not vX.Y.Z."
}
$version = $Matches[1]
$tagRef = "refs/tags/$Tag"

$repoRoot = Split-Path $PSScriptRoot -Parent
git -C $repoRoot rev-parse --verify --quiet "$tagRef^{commit}" | Out-Null
if ($LASTEXITCODE -ne 0) {
    Exit-WithError "Tag '$Tag' does not exist in $repoRoot."
}

$tarPath = [IO.Path]::GetTempFileName()
try {
    # Line-ending conversion off, so every machine reads the bytes git stores.
    git -C $repoRoot -c core.autocrlf=false -c core.eol=lf archive --format=tar -o $tarPath $tagRef -- $SkillFolder
    if ($LASTEXITCODE -ne 0) {
        Exit-WithError "git archive failed for $Tag."
    }
    $files = Read-TarFiles $tarPath
} finally {
    Remove-Item -Force $tarPath
}

if (-not $files.ContainsKey($SkillMd)) {
    Exit-WithError "$SkillMd is not in $Tag."
}
$skillMdText = $Utf8.GetString($files[$SkillMd])
if (-not $VersionPlaceholder.IsMatch($skillMdText)) {
    Exit-WithError "$SkillMd has no 'version: 0.0.0-dev' placeholder in its metadata."
}
$files[$SkillMd] = $Utf8.GetBytes($VersionPlaceholder.Replace($skillMdText, "  version: $version", 1))

$outPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
New-Item -ItemType Directory -Force $outPath | Out-Null
$zipName = "$SkillFolder-$version.zip"
$zipPath = Join-Path $outPath $zipName

$zip = [IO.Compression.ZipArchive]::new([IO.File]::Create($zipPath), [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $files.GetEnumerator()) {
        $entry = $zip.CreateEntry($file.Key, [IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime = $EntryTime
        $entryStream = $entry.Open()
        try {
            $entryStream.Write($file.Value, 0, $file.Value.Length)
        } finally {
            $entryStream.Dispose()
        }
    }
} finally {
    $zip.Dispose()
}

$hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$zipPath.sha256" -Value "$hash  $zipName" -Encoding ascii
Write-Output "$zipPath $hash"
