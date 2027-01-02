[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$validator = Join-Path (Split-Path -Parent $PSScriptRoot) 'Tools/Test-ArtDelivery.ps1'
if (-not (Test-Path -LiteralPath $validator -PathType Leaf)) {
    throw 'Art delivery validator is missing.'
}

Add-Type -AssemblyName System.Drawing

function Assert-Result($Path, $Mode, $Status, $Code, $Detail) {
    $output = (& $validator $Path) -join "`n"
    $actualCode = $LASTEXITCODE
    if ($actualCode -ne $Code -or $output -notmatch "(?m)^$Mode $Status\b" -or
        ($Detail -and $output -notmatch $Detail)) {
        throw "Expected $Mode $Status (exit $Code, detail '$Detail') for '$Path'. Got exit $actualCode.`n$output"
    }
}

function Write-FixtureImage($Path, $Width, $Height, $Format, [scriptblock] $Paint,
    $PixelFormat = [Drawing.Imaging.PixelFormat]::Format32bppArgb) {
    $bitmap = [Drawing.Bitmap]::new($Width, $Height, $PixelFormat)
    try {
        & $Paint $bitmap
        $bitmap.Save($Path, $Format)
    }
    finally {
        $bitmap.Dispose()
    }
}

function Write-Body($Path, $X = 320, $Y = 940, $Alpha = 255) {
    Write-FixtureImage $Path 640 960 $png {
        param($bitmap)
        $bitmap.SetPixel($X, $Y, [Drawing.Color]::FromArgb($Alpha, 255, 255, 255))
    }
}

function Write-Atlas($Path, [switch] $BlankLast, [switch] $OpaqueLast, [switch] $EdgeLast) {
    Write-FixtureImage $Path 2560 3840 $png {
        param($bitmap)
        for ($row = 0; $row -lt 4; $row++) {
            for ($column = 0; $column -lt 4; $column++) {
                if ($BlankLast -and $row -eq 3 -and $column -eq 3) { continue }
                $bitmap.SetPixel(640 * $column + 320, 960 * $row + 400, [Drawing.Color]::White)
            }
        }
        if ($OpaqueLast) {
            $graphics = [Drawing.Graphics]::FromImage($bitmap)
            try { $graphics.FillRectangle([Drawing.Brushes]::Black, 1920, 2880, 640, 960) }
            finally { $graphics.Dispose() }
        }
        if ($EdgeLast) { $bitmap.SetPixel(2559, 3600, [Drawing.Color]::White) }
    }
}

$png = [Drawing.Imaging.ImageFormat]::Png
$jpeg = [Drawing.Imaging.ImageFormat]::Jpeg
$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$fixture = Join-Path $tempRoot ('reorder-art-' + [guid]::NewGuid().ToString('N'))
# Use code points so Windows PowerShell reads this source without a BOM.
$deliveryName = 'art [' + [char]0xD55C + [char]0xAE00 + '] delivery'
$delivery = Join-Path $fixture $deliveryName
$single = Join-Path $fixture 'single'
[void] [IO.Directory]::CreateDirectory($delivery)
try {
    [void] [IO.Directory]::CreateDirectory($single)
    $bodyNames = 'lucid.png', 'aria.png', 'raven.png', 'warden.png'
    foreach ($name in $bodyNames) { Write-Body (Join-Path $delivery $name) }
    $body = Join-Path $delivery 'lucid.png'
    $motion = Join-Path $delivery 'motion.png'
    $background = Join-Path $delivery 'platform.jpg'
    Write-Atlas $motion
    Write-FixtureImage $background 1920 1080 $jpeg { param($bitmap) }

    $before = @(Get-ChildItem -LiteralPath $delivery -File | Get-FileHash)

    $defaultTools = Join-Path $fixture 'Tools'
    $defaultDelivery = Join-Path $fixture 'Assets/Reorder/Resources/Reorder'
    [void] [IO.Directory]::CreateDirectory($defaultTools)
    [void] [IO.Directory]::CreateDirectory($defaultDelivery)
    $defaultValidator = Join-Path $defaultTools 'Test-ArtDelivery.ps1'
    Copy-Item -LiteralPath $validator -Destination $defaultValidator
    foreach ($file in $before) { Copy-Item -LiteralPath $file.Path -Destination $defaultDelivery }
    $defaultResult = (& powershell.exe -NoProfile -File $defaultValidator) -join "`n"
    if ($LASTEXITCODE -ne 0 -or $defaultResult -notmatch '(?m)^FULL PASS$') {
        throw "Expected FULL PASS for the no-argument command. Exit $LASTEXITCODE.`n$defaultResult"
    }

    Assert-Result $delivery FULL PASS 0 'platform\.jpg.*1920x1080'
    Assert-Result $body PARTIAL PASS 0 '(?s)lucid\.png[^\r\n]*640x960.*untested.*platform\.jpg'
    $after = @(Get-ChildItem -LiteralPath $delivery -File | Get-FileHash)
    if (Compare-Object $before $after -Property Path, Hash) { throw 'Validator changed the input files.' }
    foreach ($file in $after) {
        # An exclusive read in the same process detects handles left by the script.
        $stream = [IO.File]::Open($file.Path, 'Open', 'Read', 'None')
        $stream.Dispose()
    }

    [IO.File]::WriteAllText((Join-Path $delivery 'ignored.png.meta'), '')
    [IO.File]::WriteAllText((Join-Path $delivery 'notes.txt'), '')
    Assert-Result $delivery FULL PASS 0
    $extra = Join-Path $delivery 'alternate.JPEG'
    [IO.File]::WriteAllText($extra, '')
    Assert-Result $delivery FULL WARN 0 'alternate\.JPEG'
    Remove-Item -LiteralPath $extra

    $warden = Join-Path $delivery 'warden.png'
    $uppercase = Join-Path $single 'Warden.PNG'
    [IO.File]::Move($warden, $uppercase)
    Assert-Result $delivery FULL FAIL 1 'warden\.png'
    [IO.File]::Move($uppercase, (Join-Path $delivery 'Warden.PNG'))
    Assert-Result $delivery FULL FAIL 1 'case'
    Assert-Result $warden PARTIAL FAIL 1 'case'
    $unknown = Join-Path $single 'another.png'
    [IO.File]::Copy($body, $unknown)
    Assert-Result $unknown PARTIAL FAIL 1 'another\.png'
    Assert-Result (Join-Path $single 'missing.png') PARTIAL FAIL 1 '(?s)missing\.png.*untested.*platform\.jpg'
    Assert-Result '' PARTIAL FAIL 1 'Path'

    $badBody = Join-Path $single 'lucid.png'
    [IO.File]::WriteAllText($badBody, 'Invalid image bytes')
    Assert-Result $badBody PARTIAL FAIL 1 'decod'
    Write-FixtureImage $badBody 639 960 $png { param($bitmap) }
    Assert-Result $badBody PARTIAL FAIL 1 '640\s*x\s*960'
    Write-FixtureImage $badBody 640 960 $jpeg { param($bitmap) }
    Assert-Result $badBody PARTIAL FAIL 1 'format.*PNG'
    Write-Body $badBody -Alpha 15
    Assert-Result $badBody PARTIAL FAIL 1 'alpha.*16'
    Write-Body $badBody -Alpha 16
    Assert-Result $badBody PARTIAL PASS 0
    Write-FixtureImage $badBody 640 960 $png { param($bitmap) } -PixelFormat Format24bppRgb
    Assert-Result $badBody PARTIAL FAIL 1 'alpha.*0'
    Write-FixtureImage $badBody 640 960 $png {
        param($bitmap)
        $palette = $bitmap.Palette
        $palette.Entries[0] = [Drawing.Color]::Transparent
        $palette.Entries[1] = [Drawing.Color]::White
        $bitmap.Palette = $palette
        $bounds = [Drawing.Rectangle]::new(0, 0, 640, 960)
        $data = $bitmap.LockBits($bounds, 'ReadWrite', 'Format8bppIndexed')
        try { [Runtime.InteropServices.Marshal]::WriteByte($data.Scan0, 940 * $data.Stride + 320, 1) }
        finally { $bitmap.UnlockBits($data) }
    } -PixelFormat Format8bppIndexed
    Assert-Result $badBody PARTIAL PASS 0
    Write-Body $badBody -X 0
    Assert-Result $badBody PARTIAL WARN 0 'edge'
    Write-Body $badBody -Y 932
    Assert-Result $badBody PARTIAL PASS 0
    Write-Body $badBody -Y 931
    Assert-Result $badBody PARTIAL WARN 0 '940'

    $badAtlas = Join-Path $single 'motion.png'
    Write-Atlas $badAtlas -BlankLast
    Assert-Result $badAtlas PARTIAL FAIL 1 'row 4, column 4.*alpha.*16'
    Write-Atlas $badAtlas -OpaqueLast
    Assert-Result $badAtlas PARTIAL FAIL 1 'row 4, column 4.*alpha.*0'
    Write-Atlas $badAtlas -EdgeLast
    Assert-Result $badAtlas PARTIAL WARN 0 'row 4, column 4.*edge'

    $badBackground = Join-Path $single 'platform.jpg'
    Write-FixtureImage $badBackground 1280 720 $png { param($bitmap) }
    Assert-Result $badBackground PARTIAL FAIL 1 'format.*JPEG'
    Write-FixtureImage $badBackground 1280 721 $jpeg { param($bitmap) }
    Assert-Result $badBackground PARTIAL FAIL 1 '16:9'
    Write-FixtureImage $badBackground 1264 711 $jpeg { param($bitmap) }
    Assert-Result $badBackground PARTIAL WARN 0 '1280\s*x\s*720'
    Write-FixtureImage $badBackground 1280 720 $jpeg { param($bitmap) }
    Assert-Result $badBackground PARTIAL PASS 0

    $jpegBytes = [IO.File]::ReadAllBytes($badBackground)
    [IO.File]::WriteAllBytes($badBackground, [byte[]] ($jpegBytes + 65 + 66 + 67))
    Assert-Result $badBackground PARTIAL PASS 0
    Write-Body $badBody
    $pngBytes = [IO.File]::ReadAllBytes($badBody)
    [IO.File]::WriteAllBytes($badBody, [byte[]] $pngBytes[0..($pngBytes.Length - 13)])
    Assert-Result $badBody PARTIAL FAIL 1 'PNG.*(end|IEND)'

    [IO.File]::WriteAllBytes($badBackground, [byte[]] $jpegBytes[0..([int] ($jpegBytes.Length / 2) - 1)])
    Assert-Result $badBackground PARTIAL FAIL 1 'JPEG.*end'
    # An APP15 payload can contain the same bytes as EOI without ending the image.
    $metadata = [byte[]] @(255, 239, 0, 6, 65, 255, 217, 66)
    $jpegWithMetadata = [byte[]] ($jpegBytes[0..1] + $metadata + $jpegBytes[2..($jpegBytes.Length - 1)])
    [IO.File]::WriteAllBytes($badBackground, $jpegWithMetadata)
    Assert-Result $badBackground PARTIAL PASS 0
    [IO.File]::WriteAllBytes($badBackground, [byte[]] $jpegWithMetadata[0..([int] ($jpegWithMetadata.Length / 2) - 1)])
    Assert-Result $badBackground PARTIAL FAIL 1 'JPEG.*end'

    Write-Output 'PASS standalone default-path invocation and folder, file, JPEG, PNG, atlas, and read-only validation fixtures'
}
finally {
    $resolvedFixture = (Get-Item -LiteralPath $fixture).FullName
    if ($resolvedFixture -ne $fixture -or (Split-Path -Parent $resolvedFixture) -ne $tempRoot.TrimEnd('\')) {
        throw "Refusing to remove unexpected fixture directory '$resolvedFixture'."
    }
    Remove-Item -LiteralPath $resolvedFixture -Recurse -Force
}
