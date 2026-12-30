[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PlayerDirectory,
    [ValidateNotNullOrEmpty()] [string] $Archive
)

$ErrorActionPreference = 'Stop'

function Assert-WindowsX64([IO.FileInfo] $File) {
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($File.FullName))
    try {
        if ($reader.BaseStream.Length -lt 64 -or $reader.ReadUInt16() -ne 0x5a4d) {
            throw "Expected a Windows x64 PE header in '$($File.FullName)'."
        }
        $reader.BaseStream.Position = 60
        $peOffset = $reader.ReadInt32()
        if ($peOffset -lt 64 -or $peOffset -gt ($reader.BaseStream.Length - 6)) {
            throw "Invalid Windows x64 PE header offset in '$($File.FullName)'."
        }
        $reader.BaseStream.Position = $peOffset
        if ($reader.ReadUInt32() -ne 0x00004550 -or $reader.ReadUInt16() -ne 0x8664) {
            throw "Expected a Windows x64 PE header in '$($File.FullName)'."
        }
    }
    finally { $reader.Dispose() }
}

$player = Get-Item -LiteralPath $PlayerDirectory -Force
if ($player -isnot [IO.DirectoryInfo] -or ($player.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw "Expected a Windows player directory at '$PlayerDirectory'."
}

# The pinned Windows editor ships these native binaries with this Mono player.
$rootNativeFiles = @(
    'REORDER.exe', 'UnityPlayer.dll', 'UnityCrashHandler64.exe',
    'concrt140.dll', 'dstorage.dll', 'dstoragecore.dll', 'msvcp140.dll',
    'msvcp140_1.dll', 'msvcp140_2.dll', 'msvcp140_atomic_wait.dll', 'msvcp140_codecvt_ids.dll',
    'vcruntime140.dll', 'vcruntime140_1.dll', 'vcruntime140_threads.dll'
)
$nativeFiles = $rootNativeFiles + @('MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll', 'D3D12/D3D12Core.dll')
# Required by the packaged scene, resources, and managed modules for this project.
$dataFiles = @(
    'app.info', 'boot.config', 'globalgamemanagers', 'globalgamemanagers.assets', 'globalgamemanagers.assets.resS',
    'level0', 'resources.assets', 'resources.assets.resS', 'resources.resource',
    'RuntimeInitializeOnLoads.json', 'ScriptingAssemblies.json', 'sharedassets0.assets', 'sharedassets0.assets.resS',
    'Managed/Assembly-CSharp.dll', 'Managed/UnityEngine.CoreModule.dll', 'Managed/UnityEngine.IMGUIModule.dll',
    'Managed/UnityEngine.AudioModule.dll', 'Managed/UnityEngine.InputLegacyModule.dll', 'Managed/UnityEngine.TextRenderingModule.dll'
)
$requiredFiles = $nativeFiles + @($dataFiles | ForEach-Object { "REORDER_Data/$_" })
$topLevel = $rootNativeFiles + @('REORDER_Data', 'MonoBleedingEdge', 'D3D12')
$files = [Collections.Generic.Dictionary[string, IO.FileInfo]]::new([StringComparer]::Ordinal)
$directories = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$pending = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
$pending.Push($player)
while ($pending.Count -gt 0) {
    $directory = $pending.Pop()
    foreach ($item in Get-ChildItem -LiteralPath $directory.FullName -Force) {
        $relative = $item.FullName.Substring($player.FullName.Length + 1).Replace('\', '/')
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            ($item.PSIsContainer -and $item.Name -match 'BackUpThisFolder|DoNotShip') -or
            (-not $item.PSIsContainer -and $item.Extension -in @('.pdb', '.cs', '.csproj'))) {
            throw "Unexpected player item '$relative'."
        }
        if ($directory -eq $player -and $item.Name -cnotin $topLevel) {
            throw "Unexpected top-level player item '$relative'."
        }
        if ($item.PSIsContainer) {
            [void] $directories.Add($relative + '/')
            $pending.Push($item)
        }
        else { $files.Add($relative, $item) }
    }
}

foreach ($relative in $requiredFiles) {
    if (-not $files.ContainsKey($relative) -or $files[$relative].Length -eq 0) {
        throw "Missing or empty required player file '$relative'."
    }
}
foreach ($relative in $nativeFiles) {
    Assert-WindowsX64 $files[$relative]
}

if ($Archive) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zipPath = (Get-Item -LiteralPath $Archive -Force).FullName
    $zip = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $prefix = $player.Name + '/'
        $entries = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        $fileCount = 0
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName.Replace('\', '/')
            if (-not $name.StartsWith($prefix, [StringComparison]::Ordinal)) {
                throw "ZIP entry '$name' must be inside '$prefix'."
            }
            if (-not $entries.Add($name)) { throw "Duplicate ZIP entry '$name'." }
            $relative = $name.Substring($prefix.Length)
            if ($name.EndsWith('/', [StringComparison]::Ordinal)) {
                if ($entry.Length -ne 0 -or ($relative -and -not $directories.Contains($relative))) {
                    throw "Unexpected ZIP directory '$name'."
                }
                continue
            }
            if (-not $files.ContainsKey($relative)) { throw "Unexpected ZIP file '$name'." }
            if ($entry.Length -ne $files[$relative].Length) { throw "ZIP file size differs for '$name'." }
            $stream = $entry.Open()
            try {
                $zipHash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
                $fileHash = (Get-FileHash -LiteralPath $files[$relative].FullName -Algorithm SHA256).Hash
                if ($zipHash -ne $fileHash) { throw "ZIP file contents differ for '$name'." }
            }
            finally { $stream.Dispose() }
            $fileCount++
        }
        if ($fileCount -ne $files.Count) {
            $missing = $files.Keys | Where-Object { -not $entries.Contains($prefix + $_) }
            throw "Missing ZIP files: $($missing -join ', ')."
        }
    }
    finally { $zip.Dispose() }
}

Write-Output "PASS Windows x64 player validation ($($files.Count) files)."
