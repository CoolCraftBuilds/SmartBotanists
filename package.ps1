# Release packaging for a Schedule I MelonLoader mod.
#
# Vortex reads the archive layout literally: a bare dll lands in the game root
# and nothing loads, so the zip has to carry the Mods\ folder itself.
#
#   pwsh -File package.ps1

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$name = 'SmartBotanist'

dotnet build -c Release "$root\$name.csproj"

$dll = "$root\bin\Release\net6.0\$name.dll"
if (-not (Test-Path $dll)) { throw "no build output at $dll" }

# Version comes from the MelonInfo attribute, so the archive name can never drift
# from what the game reports -- and from what the Nexus page must say, since the
# update check compares those two as plain text.
$src = Get-Content "$root\Main.cs" -Raw
if ($src -notmatch 'MelonInfo\(.*?,\s*"[^"]*",\s*"([0-9][^"]*)"') { throw "no version in MelonInfo" }
$version = $Matches[1]

$zip = "$root\bin\$name-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
# Not Compress-Archive: Windows PowerShell writes the entry with a backslash, and some
# unpackers then create a file called "Mods\name.dll" instead of a folder.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
[System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $dll, "Mods/$name.dll") | Out-Null
$archive.Dispose()

Write-Output "packaged $zip"
