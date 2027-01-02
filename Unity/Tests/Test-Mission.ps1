# Run the pure C# rules with the compiler shipped with the pinned Windows editor.
[CmdletBinding()]
param([string] $EditorPath)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$version = (Get-Content -LiteralPath "$project\ProjectSettings\ProjectVersion.txt" -TotalCount 1).Split(' ')[-1]
if (-not $EditorPath) {
    $cli = Join-Path $env:LOCALAPPDATA 'Unity\bin\unity.exe'
    if (-not (Test-Path -LiteralPath $cli)) {
        throw 'Pass -EditorPath with the full path to the Unity Editor executable.'
    }
    $response = & $cli editors -i --non-interactive --json | Out-String | ConvertFrom-Json
    $install = $response.data.items | Where-Object version -EQ $version | Select-Object -First 1
    if ($LASTEXITCODE -ne 0 -or -not $install.location) {
        throw "Unity $version not found. Pass -EditorPath explicitly."
    }
    $EditorPath = $install.location
}
$monoRoot = Join-Path (Split-Path -Parent $EditorPath) 'Data\MonoBleedingEdge'
$mono = Join-Path $monoRoot 'bin\mono.exe'
$compiler = Join-Path $monoRoot 'lib\mono\4.5\csc.exe'
$testExe = Join-Path ([IO.Path]::GetTempPath()) ("reorder-tests-" + [guid]::NewGuid().ToString('N') + ".exe")
try {
    $sources = @(
        "$project\Assets\Reorder\Mission.cs"
        "$project\Assets\Reorder\OperationCatalog.cs"
        "$project\Assets\Reorder\OperationMenu.cs"
        "$project\Assets\Reorder\ChallengeRun.cs"
        "$project\Assets\Reorder\PracticeBranch.cs"
        "$project\Assets\Reorder\ChallengeBest.cs"
        "$project\Assets\Reorder\OperationProgress.cs"
        "$project\Assets\Reorder\OperationRatings.cs"
        "$project\Assets\Reorder\GameSettings.cs"
        "$project\Assets\Reorder\FirstPlayGuide.cs"
        "$project\Assets\Reorder\CombatMotion.cs"
        "$project\Assets\Reorder\CombatCues.cs"
        "$project\Assets\Reorder\OverloadText.cs"
        "$project\Assets\Reorder\BattleGuidance.cs"
        "$PSScriptRoot\MissionTests.cs"
        "$PSScriptRoot\BattleGuidanceTests.cs"
        "$PSScriptRoot\SecondOperationTests.cs"
        "$PSScriptRoot\ThirdOperationTests.cs"
        "$PSScriptRoot\FourthOperationTests.cs"
        "$PSScriptRoot\FifthOperationTests.cs"
        "$PSScriptRoot\SixthOperationTests.cs"
        "$PSScriptRoot\OperationCatalogTests.cs"
        "$PSScriptRoot\MenuTests.cs"
        "$PSScriptRoot\GuideTests.cs"
        "$PSScriptRoot\ProgressTests.cs"
        "$PSScriptRoot\RatingTests.cs"
        "$PSScriptRoot\SettingsTests.cs"
        "$PSScriptRoot\ReviewTests.cs"
        "$PSScriptRoot\ChallengeBestTests.cs"
        "$PSScriptRoot\ChallengeRunTests.cs"
        "$PSScriptRoot\PracticeBranchTests.cs"
    )
    & $mono $compiler /nologo /warnaserror+ "/out:$testExe" @sources
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
    & $mono $testExe
    if ($LASTEXITCODE -ne 0) { throw "Mission tests failed ($LASTEXITCODE)." }
}
finally {
    if (Test-Path -LiteralPath $testExe -PathType Leaf) {
        Remove-Item -LiteralPath $testExe
    }
}
