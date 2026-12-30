[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$validator = Join-Path $PSScriptRoot 'Test-WindowsPlayer.ps1'
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Assert-Rejected([scriptblock] $Check, [string] $Case, [string] $ExpectedError) {
    try {
        & $Check | Out-Null
    }
    catch {
        if ($_.Exception.Message -notlike "*$ExpectedError*") { throw }
        return
    }
    throw "Package validator accepted $Case."
}

function Assert-PlayerPass([hashtable] $Arguments) {
    $output = @(& $validator @Arguments)
    if ($output.Count -ne 1 -or $output[0] -notlike 'PASS*') {
        throw 'Expected one PASS summary for a valid package.'
    }
}

$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$fixture = Join-Path $tempRoot ('reorder-package-test-' + [guid]::NewGuid().ToString('N'))
$player = Join-Path $fixture 'REORDER Windows'
$archive = Join-Path $fixture 'player.zip'
$data = Join-Path $player 'REORDER_Data'
$manager = Join-Path $data 'globalgamemanagers'
$exe = Join-Path $player 'REORDER.exe'
$nativeFiles = @(
    'REORDER.exe', 'UnityPlayer.dll', 'UnityCrashHandler64.exe',
    'MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll', 'D3D12/D3D12Core.dll',
    'concrt140.dll', 'dstorage.dll', 'dstoragecore.dll', 'msvcp140.dll',
    'msvcp140_1.dll', 'msvcp140_2.dll', 'msvcp140_atomic_wait.dll', 'msvcp140_codecvt_ids.dll',
    'vcruntime140.dll', 'vcruntime140_1.dll', 'vcruntime140_threads.dll'
)
$dataFiles = @(
    'app.info', 'boot.config', 'globalgamemanagers', 'globalgamemanagers.assets', 'globalgamemanagers.assets.resS',
    'level0', 'resources.assets', 'resources.assets.resS', 'resources.resource',
    'RuntimeInitializeOnLoads.json', 'ScriptingAssemblies.json', 'sharedassets0.assets', 'sharedassets0.assets.resS',
    'Managed/Assembly-CSharp.dll', 'Managed/UnityEngine.CoreModule.dll', 'Managed/UnityEngine.IMGUIModule.dll',
    'Managed/UnityEngine.AudioModule.dll', 'Managed/UnityEngine.InputLegacyModule.dll', 'Managed/UnityEngine.TextRenderingModule.dll'
)
# Only the DOS signature, PE offset, PE signature, and machine are needed for this fixture.
[byte[]] $pe = New-Object byte[] 88
$pe[0] = 0x4d
$pe[1] = 0x5a
$pe[60] = 0x40
$pe[64] = 0x50
$pe[65] = 0x45
$pe[68] = 0x64
$pe[69] = 0x86

try {
    New-Item -ItemType Directory -Path "$data\Managed", "$player\MonoBleedingEdge\EmbedRuntime", "$player\D3D12" | Out-Null
    foreach ($relative in $nativeFiles) {
        [IO.File]::WriteAllBytes((Join-Path $player $relative), $pe)
    }
    foreach ($relative in $dataFiles) {
        [IO.File]::WriteAllText((Join-Path $data $relative), 'fixture')
    }
    Assert-PlayerPass @{ PlayerDirectory = $player }

    foreach ($name in @('level0', 'resources.assets.resS')) {
        $requiredData = Join-Path $data $name
        Remove-Item -LiteralPath $requiredData
        Assert-Rejected { & $validator -PlayerDirectory $player } "missing $name" "REORDER_Data/$name"
        [IO.File]::WriteAllText($requiredData, 'fixture')
    }

    $runtime = Join-Path $player 'vcruntime140_1.dll'
    Remove-Item -LiteralPath $runtime
    Assert-Rejected { & $validator -PlayerDirectory $player } 'missing runtime DLL' 'vcruntime140_1.dll'
    [IO.File]::WriteAllBytes($runtime, $pe)

    $pe[69] = 0x01
    [IO.File]::WriteAllBytes($exe, $pe)
    Assert-Rejected { & $validator -PlayerDirectory $player } 'non-x64 PE' 'x64'
    $pe[69] = 0x86
    [IO.File]::WriteAllBytes($exe, $pe)

    [IO.File]::WriteAllText($manager, '')
    Assert-Rejected { & $validator -PlayerDirectory $player } 'empty required file' 'globalgamemanagers'
    Remove-Item -LiteralPath $manager
    Assert-Rejected { & $validator -PlayerDirectory $player } 'missing required file' 'globalgamemanagers'
    [IO.File]::WriteAllText($manager, 'fixture')

    foreach ($name in @('Symbols.PDB', 'Source.cs', 'Project.csproj')) {
        $stray = Join-Path $data $name
        [IO.File]::WriteAllText($stray, 'fixture')
        Assert-Rejected { & $validator -PlayerDirectory $player } "stray $name" $name
        Remove-Item -LiteralPath $stray
    }
    foreach ($name in @('REORDER_BackUpThisFolder_ButDontShipItWithYourGame', 'REORDER_BurstDebugInformation_DoNotShip')) {
        $stray = Join-Path $player $name
        New-Item -ItemType Directory -Path $stray | Out-Null
        Assert-Rejected { & $validator -PlayerDirectory $player } "stray $name" $name
        Remove-Item -LiteralPath $stray
    }

    [IO.Compression.ZipFile]::CreateFromDirectory($player, $archive, 'Optimal', $true)
    Assert-PlayerPass @{ PlayerDirectory = $player; Archive = $archive }

    [IO.File]::WriteAllText($manager, 'differs')
    Assert-Rejected { & $validator -PlayerDirectory $player -Archive $archive } 'different same-length contents' 'contents differ'
    [IO.File]::WriteAllText($manager, 'fixture')

    $archiveCases = [ordered] @{
        'extra' = 'Unexpected ZIP file'
        'duplicate' = 'Duplicate ZIP entry'
        'missing' = 'Missing ZIP files'
        'wrong root' = 'must be inside'
    }
    foreach ($case in $archiveCases.Keys) {
        $zip = [IO.Compression.ZipFile]::Open($archive, 'Update')
        try {
            $entryPath = 'REORDER Windows/REORDER_Data/globalgamemanagers'
            $entry = $zip.Entries | Where-Object { $_.FullName.Replace('\', '/') -ceq $entryPath }
            switch ($case) {
                'extra' { $zip.CreateEntry('REORDER Windows/extra.txt') | Out-Null }
                'duplicate' { [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $manager, $entry.FullName) | Out-Null }
                'missing' { $entry.Delete() }
                'wrong root' { $zip.CreateEntry('Wrong root/') | Out-Null }
            }
        }
        finally { $zip.Dispose() }
        Assert-Rejected { & $validator -PlayerDirectory $player -Archive $archive } "$case ZIP entry" $archiveCases[$case]
        Remove-Item -LiteralPath $archive
        [IO.Compression.ZipFile]::CreateFromDirectory($player, $archive, 'Optimal', $true)
    }
    Write-Output 'PASS Windows player validation fixture and negative cases.'
}
finally {
    if (Test-Path -LiteralPath $fixture -PathType Container) {
        $cleanup = (Resolve-Path -LiteralPath $fixture).ProviderPath
        if ((Split-Path -Parent $cleanup) -ne $tempRoot.TrimEnd('\') -or (Split-Path -Leaf $cleanup) -notlike 'reorder-package-test-*') {
            throw "Refusing to remove unexpected fixture directory '$cleanup'."
        }
        Remove-Item -LiteralPath $cleanup -Recurse -Force
    }
}
