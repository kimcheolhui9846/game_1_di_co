[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string] $Path
)

$ErrorActionPreference = 'Stop'
if (-not $PSBoundParameters.ContainsKey('Path')) {
    $Path = Join-Path $PSScriptRoot '../Assets/Reorder/Resources/Reorder'
}
$bodyNames = 'lucid.png', 'aria.png', 'raven.png', 'warden.png'
$requiredNames = $bodyNames + @('motion.png', 'platform.jpg')
$mode = 'PARTIAL'
$inspectedName = $null
$script:hadFailure = $false
$script:hadWarning = $false

function Write-Finding([string] $Level, [string] $Message) {
    if ($Level -eq 'FAIL') { $script:hadFailure = $true }
    if ($Level -eq 'WARN') { $script:hadWarning = $true }
    Write-Output "$Level $Message"
}

function Initialize-ImageChecks {
    if ('Reorder.ArtDelivery.ImageChecks' -as [type]) { return }

    Add-Type -ReferencedAssemblies 'System.Drawing' -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Reorder.ArtDelivery
{
    public sealed class AlphaCell
    {
        public bool HasClear;
        public bool HasVisible;
        public bool TouchesEdge;
        public int Bottom;
    }

    public static class ImageChecks
    {
        private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly byte[] PngEnd = { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 };

        public static bool HasExpectedEnd(Stream stream, bool jpeg)
        {
            // Leave format mismatches and unreadable files to the decoder.
            if (jpeg)
            {
                return stream.ReadByte() != 0xff || stream.ReadByte() != 0xd8 || HasJpegEnd(stream);
            }

            foreach (byte expected in PngSignature)
            {
                if (stream.ReadByte() != expected) { return true; }
            }

            if (stream.Length < PngSignature.Length + PngEnd.Length) { return false; }
            stream.Seek(-PngEnd.Length, SeekOrigin.End);
            foreach (byte expected in PngEnd)
            {
                if (stream.ReadByte() != expected) { return false; }
            }
            return true;
        }

        private static bool HasJpegEnd(Stream stream)
        {
            const int endOfImage = 0xd9;
            const int startOfScan = 0xda;
            const int defineNumberOfLines = 0xdc;
            bool inScan = false;
            bool sawScan = false;

            // Follow JPEG markers and skip their payloads, which may contain embedded JPEGs.
            // In scan data, FF 00 is a stuffed byte and FF D0 through FF D7 are restart markers.
            int prefix;
            while ((prefix = stream.ReadByte()) != -1)
            {
                if (prefix != 0xff)
                {
                    if (inScan) { continue; }
                    return false;
                }

                int marker;
                do { marker = stream.ReadByte(); } while (marker == 0xff);
                if (marker == endOfImage) { return sawScan; }
                if (marker == 0x01 || (inScan && (marker == 0 || (marker >= 0xd0 && marker <= 0xd7))))
                {
                    continue;
                }

                int high = stream.ReadByte();
                int low = stream.ReadByte();
                if (marker < 0 || low < 0) { return false; }
                int payloadLength = (high * 256 + low) - 2;
                if (payloadLength < 0 || payloadLength > stream.Length - stream.Position) { return false; }
                stream.Seek(payloadLength, SeekOrigin.Current);

                // DNL can appear within an entropy-coded scan and does not end it.
                if (marker != defineNumberOfLines) { inScan = marker == startOfScan; }
                if (inScan) { sawScan = true; }
            }
            return false;
        }

        public static AlphaCell[] Scan(Bitmap bitmap, int gridSize)
        {
            const int cellWidth = 640;
            const int cellHeight = 960;
            AlphaCell[] cells = new AlphaCell[gridSize * gridSize];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new AlphaCell();
            }

            Rectangle bounds = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            BitmapData data = bitmap.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[bitmap.Width * 4];
                for (int y = 0; y < bitmap.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    int cellY = y % cellHeight;
                    for (int column = 0; column < gridSize; column++)
                    {
                        AlphaCell cell = cells[(y / cellHeight) * gridSize + column];
                        // Windows stores Format32bppArgb in BGRA byte order.
                        int alphaIndex = column * cellWidth * 4 + 3;
                        for (int x = 0; x < cellWidth; x++, alphaIndex += 4)
                        {
                            byte alpha = row[alphaIndex];
                            if (alpha == 0) { cell.HasClear = true; }
                            if (alpha < 16) { continue; }

                            cell.HasVisible = true;
                            cell.Bottom = cellY;
                            if (x == 0 || x == cellWidth - 1 || cellY == 0 || cellY == cellHeight - 1)
                            {
                                cell.TouchesEdge = true;
                            }
                        }
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return cells;
        }
    }
}
'@
}

function Test-ArtImage([IO.FileInfo] $File) {
    $name = $File.Name
    $stream = $null
    $image = $null
    try {
        $stream = [IO.File]::Open($File.FullName, 'Open', 'Read', 'Read')
        $isJpeg = $name -ceq 'platform.jpg'
        Initialize-ImageChecks
        if (-not [Reorder.ArtDelivery.ImageChecks]::HasExpectedEnd($stream, $isJpeg)) {
            if ($isJpeg) { Write-Finding FAIL "${name}: missing JPEG end-of-image marker (EOI)." }
            else { Write-Finding FAIL "${name}: missing PNG end chunk (IEND)." }
            return
        }
        $stream.Position = 0
        $image = [Drawing.Image]::FromStream($stream, $false, $true)
        $width = $image.Width
        $height = $image.Height

        if ($isJpeg) {
            if ($image.RawFormat.Guid -ne [Drawing.Imaging.ImageFormat]::Jpeg.Guid) {
                Write-Finding FAIL "${name}: expected format JPEG."
                return
            }
            if (9L * $width -ne 16L * $height) {
                Write-Finding FAIL "${name}: expected 16:9, found ${width}x${height}."
                return
            }
            Write-Output "Checked $name (${width}x${height}, JPEG)."
            if ($width -lt 1280) {
                Write-Finding WARN "${name}: ${width}x${height} is below recommended 1280x720."
            }
            return
        }

        if ($image.RawFormat.Guid -ne [Drawing.Imaging.ImageFormat]::Png.Guid) {
            Write-Finding FAIL "${name}: expected format PNG."
            return
        }

        $gridSize = 1
        if ($name -ceq 'motion.png') { $gridSize = 4 }
        $expectedWidth = 640 * $gridSize
        $expectedHeight = 960 * $gridSize
        if ($width -ne $expectedWidth -or $height -ne $expectedHeight) {
            Write-Finding FAIL "${name}: expected ${expectedWidth}x${expectedHeight}, found ${width}x${height}."
            return
        }

        $cells = [Reorder.ArtDelivery.ImageChecks]::Scan($image, $gridSize)
        Write-Output "Checked $name (${width}x${height}, PNG)."
        for ($i = 0; $i -lt $cells.Length; $i++) {
            $label = $name
            if ($gridSize -eq 4) {
                $row = [Math]::Floor($i / $gridSize) + 1
                $column = ($i % $gridSize) + 1
                $label = "$name (row $row, column $column)"
            }
            $cell = $cells[$i]
            if (-not $cell.HasVisible) { Write-Finding FAIL "${label}: no visible pixel with alpha >= 16." }
            if (-not $cell.HasClear) { Write-Finding FAIL "${label}: no fully transparent pixel with alpha 0." }
            if ($cell.TouchesEdge) { Write-Finding WARN "${label}: visible pixels touch an edge." }
            if ($gridSize -eq 1 -and $cell.HasVisible -and [Math]::Abs($cell.Bottom - 940) -gt 8) {
                Write-Finding WARN "${label}: bottom pixel y=$($cell.Bottom) differs by more than 8 from y=940."
            }
        }
    }
    catch {
        Write-Finding FAIL "${name}: could not read, decode or inspect the image. $($_.Exception.GetBaseException().Message)"
    }
    finally {
        if ($null -ne $image) { $image.Dispose() }
        if ($null -ne $stream) { $stream.Dispose() }
    }
}

try {
    $item = Get-Item -LiteralPath $Path -Force
    if ($item -is [IO.DirectoryInfo]) {
        $mode = 'FULL'
        $files = @(Get-ChildItem -LiteralPath $item.FullName -File -Force)
        Add-Type -AssemblyName System.Drawing
        foreach ($name in $requiredNames) {
            $file = $files | Where-Object { [string]::Equals($_.Name, $name, 'Ordinal') }
            if ($null -ne $file) {
                Test-ArtImage $file
                continue
            }
            $caseVariants = @($files | Where-Object { [string]::Equals($_.Name, $name, 'OrdinalIgnoreCase') })
            if ($caseVariants.Count) {
                Write-Finding FAIL "Expected exact case '$name', found '$($caseVariants.Name -join ', ')'."
            }
            else {
                Write-Finding FAIL "Required file '$name' is missing."
            }
        }
        foreach ($extra in $files) {
            if ($extra.Extension -in '.png', '.jpg', '.jpeg' -and [Array]::IndexOf($requiredNames, $extra.Name) -lt 0) {
                Write-Finding WARN "Extra image '$($extra.Name)' was not checked."
            }
        }
    }
    elseif ($item -is [IO.FileInfo]) {
        # Get-Item can echo the casing of the argument instead of the directory entry.
        $peers = @(Get-ChildItem -LiteralPath $item.DirectoryName -File -Force |
            Where-Object { [string]::Equals($_.Name, $item.Name, 'OrdinalIgnoreCase') })
        $file = $peers | Where-Object { [string]::Equals($_.Name, $item.Name, 'Ordinal') }
        if ($null -eq $file -and $peers.Count -eq 1) { $file = $peers[0] }
        $canonicalName = $requiredNames | Where-Object { [string]::Equals($_, $item.Name, 'OrdinalIgnoreCase') }
        if ($null -eq $canonicalName) {
            Write-Finding FAIL "Unknown delivery file '$($item.Name)'."
        }
        elseif ($null -eq $file -or -not [string]::Equals($file.Name, $canonicalName, 'Ordinal')) {
            Write-Finding FAIL "Expected exact case '$canonicalName', found '$($peers.Name -join ', ')'."
        }
        else {
            Add-Type -AssemblyName System.Drawing
            $inspectedName = $canonicalName
            Test-ArtImage $file
        }
    }
    else {
        Write-Finding FAIL "Expected a file system folder or file at '$Path'."
    }
}
catch {
    Write-Finding FAIL "Could not inspect '$Path'. $($_.Exception.GetBaseException().Message)"
}

if ($mode -eq 'PARTIAL') {
    $untested = $requiredNames -cne $inspectedName
    Write-Output "Untested delivery items: $($untested -join ', ')."
}
if ($script:hadFailure) {
    Write-Output "$mode FAIL"
    exit 1
}
if ($script:hadWarning) {
    Write-Output "$mode WARN"
}
else {
    Write-Output "$mode PASS"
}
exit 0
