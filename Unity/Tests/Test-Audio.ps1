$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

function Assert-Audio([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}
function Get-Tag([byte[]]$Bytes, [int]$Offset) {
    return [Text.Encoding]::ASCII.GetString($Bytes, $Offset, 4)
}

try {
    $dir = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Assets\Reorder\Resources\Reorder\Audio'))
    # Allowed duration per file, in milliseconds: minimum, maximum
    $limits = [ordered]@{ confirm = 55, 150; block = 90, 210; cut = 90, 210; rescue = 150, 500; lock = 150, 500 }
    $seen = @{}
    $report = @()
    foreach ($name in $limits.Keys) {
        $file = "$name.wav"
        $path = Join-Path $dir $file
        Assert-Audio (Test-Path -LiteralPath $path -PathType Leaf) "${file}: missing at $path"
        $b = [IO.File]::ReadAllBytes($path)
        Assert-Audio ($b.Length -gt 44) "${file}: too short for header plus data ($($b.Length) bytes)"
        Assert-Audio ((Get-Tag $b 0) -ceq 'RIFF' -and (Get-Tag $b 8) -ceq 'WAVE') "${file}: bad RIFF/WAVE signature"
        Assert-Audio ((Get-Tag $b 12) -ceq 'fmt ' -and (Get-Tag $b 36) -ceq 'data') "${file}: bad fmt/data chunk layout"
        Assert-Audio ([BitConverter]::ToUInt32($b, 4) -eq $b.Length - 8) "${file}: RIFF length mismatch"
        $size = [BitConverter]::ToUInt32($b, 40)
        Assert-Audio ($size -eq $b.Length - 44 -and $size % 2 -eq 0) "${file}: data length mismatch"
        Assert-Audio ([BitConverter]::ToUInt32($b, 16) -eq 16 -and [BitConverter]::ToUInt16($b, 20) -eq 1) "${file}: not 16-byte PCM fmt"
        Assert-Audio ([BitConverter]::ToUInt16($b, 22) -eq 1) "${file}: not mono"
        Assert-Audio ([BitConverter]::ToUInt32($b, 24) -eq 48000) "${file}: sample rate is not 48000"
        Assert-Audio ([BitConverter]::ToUInt16($b, 34) -eq 16) "${file}: not 16-bit"
        Assert-Audio ([BitConverter]::ToUInt32($b, 28) -eq 96000 -and [BitConverter]::ToUInt16($b, 32) -eq 2) "${file}: bad byte rate or block align"
        $count = [int]($size / 2)
        $ms = $count / 48.0
        $min, $max = $limits[$name]
        Assert-Audio ($ms -ge $min -and $ms -le $max) "${file}: duration $ms ms outside $min..$max ms"
        $peak = 0.0
        $energy = 0.0
        for ($i = 44; $i -lt $b.Length; $i += 2) {
            $v = [BitConverter]::ToInt16($b, $i) / 32768.0
            $peak = [Math]::Max($peak, [Math]::Abs($v))
            $energy += $v * $v
        }
        Assert-Audio ($peak -ge 0.08 -and $peak -le 0.72) "${file}: peak $peak outside 0.08..0.72"
        Assert-Audio ([Math]::Sqrt($energy / $count) -gt 0.001) "${file}: signal energy is effectively empty"
        $first = [Math]::Abs([BitConverter]::ToInt16($b, 44) / 32768.0)
        $last = [Math]::Abs([BitConverter]::ToInt16($b, $b.Length - 2) / 32768.0)
        Assert-Audio ($first -le 0.001 -and $last -le 0.001) "${file}: endpoints not near zero (first $first, last $last)"
        $hash = (Get-FileHash -LiteralPath $path).Hash
        Assert-Audio (-not $seen.ContainsKey($hash)) "${file}: duplicate audio of $($seen[$hash])"
        $seen[$hash] = $file
        $report += '{0} {1:F0}ms peak={2:F3}' -f $name, $ms, $peak
    }
    Write-Output ('PASS audio: ' + ($report -join '; '))
} catch {
    Write-Output "FAIL audio: $($_.Exception.Message)"
    exit 1
}
