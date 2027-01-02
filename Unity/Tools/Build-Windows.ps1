# Build from a disposable copy. The Hub project can stay open.
[CmdletBinding()]
param([string] $EditorPath)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$version = (Get-Content -LiteralPath "$project\ProjectSettings\ProjectVersion.txt" -TotalCount 1).Split(' ')[-1]
if (-not $EditorPath) {
    $cli = Join-Path $env:LOCALAPPDATA 'Unity\bin\unity.exe'
    if (-not (Test-Path -LiteralPath $cli)) { throw "Specify -EditorPath for Unity $version." }
    $editors = & $cli editors -i --non-interactive --json | Out-String | ConvertFrom-Json
    $EditorPath = ($editors.data.items | Where-Object version -EQ $version | Select-Object -First 1).location
    if ($LASTEXITCODE -ne 0 -or -not $EditorPath) { throw "Unity $version not found. Specify -EditorPath." }
}
$editor = Get-Item -LiteralPath $EditorPath
if ($editor.Name -ne 'Unity.exe' -or $editor.VersionInfo.ProductVersion.Split('_')[0] -ne $version) {
    throw "Expected the Windows Unity $version editor."
}

$id = [guid]::NewGuid().ToString('N').Substring(0, 12)
$name = 'REORDER-Win64-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + $id
$builds = Join-Path (Split-Path -Parent $project) 'builds'
$destination = Join-Path $builds $name
$staging = Join-Path $builds ".staging-$id"
$temp = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path.TrimEnd('\')
$scratch = Join-Path $temp "ro-$id"
$log = Join-Path $scratch 'build.log'
$check = Join-Path $project 'Tests\Test-WindowsPlayer.ps1'
if (-not (Test-Path -LiteralPath $check -PathType Leaf)) { throw 'Missing Windows player validator.' }
if ((Test-Path -LiteralPath $destination) -or (Test-Path -LiteralPath "$destination.zip")) {
    throw "Output already exists: $destination"
}
[IO.Directory]::CreateDirectory($builds) | Out-Null
if ((Get-Item -LiteralPath $builds).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'The local builds folder must not be a link.'
}
New-Item -ItemType Directory -Path $scratch | Out-Null
try {
    foreach ($part in 'Assets', 'Packages', 'ProjectSettings') {
        Copy-Item -LiteralPath "$project\$part" -Destination $scratch -Recurse
    }
    Copy-Item -LiteralPath "$PSScriptRoot\WindowsPlayer.cs" -Destination "$scratch\Assets\Reorder\Editor"
    $arguments = @('-batchmode', '-nographics', '-quit', '-projectPath', ('"' + $scratch + '"'),
        '-buildTarget', 'Win64', '-executeMethod', 'Reorder.Editor.WindowsPlayer.Build',
        '-logFile', ('"' + $log + '"'))
    $process = Start-Process -FilePath $editor.FullName -ArgumentList $arguments -WindowStyle Hidden -PassThru
    if (-not $process.WaitForExit(600000)) {
        $process.Kill()
        $process.WaitForExit()
        throw 'Windows player build timed out after ten minutes.'
    }
    if ($process.ExitCode -ne 0 -or -not (Select-String -LiteralPath $log -Pattern '^PASS REORDER Windows x64 build' -Quiet)) {
        throw "Unity build did not pass (exit $($process.ExitCode))."
    }
    foreach ($file in 'manifest.json', 'packages-lock.json') {
        $original = [IO.File]::ReadAllText("$project\Packages\$file").Replace([string][char]13, '').TrimEnd()
        $resolved = [IO.File]::ReadAllText("$scratch\Packages\$file").Replace([string][char]13, '').TrimEnd()
        if ($original -cne $resolved) { throw "Unity changed $file during import." }
    }

    # Keep all player runtimes. The validator rejects unknown top-level items.
    New-Item -ItemType Directory -Path $staging | Out-Null
    $player = Join-Path $staging $name
    New-Item -ItemType Directory -Path $player | Out-Null
    $source = Join-Path $scratch 'Player'
    foreach ($file in Get-ChildItem -LiteralPath $source -Recurse -File -Force) {
        $relative = $file.FullName.Substring($source.Length + 1)
        if ($file.Extension -in '.pdb', '.mdb' -or
            $relative -match '^[^\\]+_(BackUpThisFolder_ButDontShipItWithYourGame|BurstDebugInformation_DoNotShip)\\') {
            continue
        }
        $out = Join-Path $player $relative
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out)) | Out-Null
        [IO.File]::Copy($file.FullName, $out)
    }
    & $check -PlayerDirectory $player
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($player, "$player.zip", [IO.Compression.CompressionLevel]::Optimal, $true)
    & $check -PlayerDirectory $player -Archive "$player.zip"

    [IO.Directory]::Move($player, $destination)
    [IO.File]::Move("$player.zip", "$destination.zip")
    [IO.Directory]::Delete($staging, $false)
}
catch {
    throw "Build failed. Inspect $log and any staged output at $staging. $($_.Exception.Message)"
}

Write-Output "Player: $destination\REORDER.exe"
Write-Output "Archive: $destination.zip"
# Clean only the unique temporary project created by this invocation.
try {
    $resolved = (Resolve-Path -LiteralPath $scratch).Path
    if ((Split-Path $resolved -Parent) -ne $temp -or (Split-Path $resolved -Leaf) -cne "ro-$id" -or
        ((Get-Item -LiteralPath $resolved).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-ChildItem -LiteralPath "\\?\$resolved" -Recurse -Force -Attributes ReparsePoint | Select-Object -First 1)) {
        throw 'Unexpected temporary path or link.'
    }
    Remove-Item -LiteralPath "\\?\$resolved" -Recurse -Force
}
catch {
    Write-Warning "Retained temporary project at $scratch. $($_.Exception.Message)"
}
