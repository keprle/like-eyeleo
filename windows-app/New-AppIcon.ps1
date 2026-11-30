param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Destination,
    [switch]$Portrait
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function Write-IconBitmap([System.Drawing.Bitmap]$Bitmap, [IO.Stream]$Stream) {
    $size = $Bitmap.Width
    $writer = [IO.BinaryWriter]::new($Stream, [Text.Encoding]::UTF8, $true)
    try {
        # A 32-bit ICO bitmap includes color rows and a one-bit transparency mask.
        $writer.Write([int]40)
        $writer.Write([int]$size)
        $writer.Write([int](2 * $size))
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        for ($field = 0; $field -lt 6; $field++) { $writer.Write([int]0) }

        $rect = [Drawing.Rectangle]::new(0, 0, $size, $size)
        $bits = $Bitmap.LockBits($rect, [Drawing.Imaging.ImageLockMode]::ReadOnly, $Bitmap.PixelFormat)
        try {
            $colorRow = [byte[]]::new($size * 4)
            $maskStride = [int][Math]::Ceiling($size / 32.0) * 4
            $mask = [byte[]]::new($maskStride * $size)
            for ($y = 0; $y -lt $size; $y++) {
                $rowAddress = [IntPtr]::Add($bits.Scan0, ($size - $y - 1) * $bits.Stride)
                [Runtime.InteropServices.Marshal]::Copy($rowAddress, $colorRow, 0, $colorRow.Length)
                $writer.Write($colorRow)
                for ($x = 0; $x -lt $size; $x++) {
                    if ($colorRow[4 * $x + 3] -ne 0) { continue }
                    $index = $y * $maskStride + ($x -shr 3)
                    $mask[$index] = $mask[$index] -bor (128 -shr ($x -band 7))
                }
            }
            $writer.Write($mask)
        } finally { $Bitmap.UnlockBits($bits) }
    } finally { $writer.Dispose() }
}

$sizes = @(16, 20, 24, 28, 32, 36, 40, 48, 56, 64, 72, 80, 96, 128, 256)
$frames = [System.Collections.Generic.List[byte[]]]::new()
$art = [System.Drawing.Image]::FromFile($Source)
try {
    $bounds = [Drawing.Rectangle]::new(0, 0, $art.Width, $art.Height)
    if ($Portrait) {
        # Crop upper-left.png around the headdress, glasses, and shoulders.
        $bounds = [Drawing.Rectangle]::new(60, 0, 1028, 1028)
    }
    foreach ($size in $sizes) {
        $frame = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $graphics = [System.Drawing.Graphics]::FromImage($frame)
            try {
                $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
                $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $scale = ($size - 2) / [Math]::Max($bounds.Width, $bounds.Height)
                $width = [int][Math]::Round($bounds.Width * $scale)
                $height = [int][Math]::Round($bounds.Height * $scale)
                $destinationRect = [Drawing.Rectangle]::new([int][Math]::Floor(($size - $width) / 2),
                    [int][Math]::Floor(($size - $height) / 2), $width, $height)
                $graphics.DrawImage($art, $destinationRect, $bounds, [Drawing.GraphicsUnit]::Pixel)
            } finally { $graphics.Dispose() }

            $buffer = [System.IO.MemoryStream]::new()
            try {
                Write-IconBitmap $frame $buffer
                $frames.Add($buffer.ToArray())
            } finally { $buffer.Dispose() }
        } finally { $frame.Dispose() }
    }
} finally { $art.Dispose() }

$writer = [System.IO.BinaryWriter]::new([System.IO.File]::Create($Destination))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($index = 0; $index -lt $sizes.Count; $index++) {
        # The ICO directory represents 256 pixels with a zero-valued byte.
        $dimension = [byte]($sizes[$index] % 256)
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$index].Length)
        $writer.Write([uint32]$offset)
        $offset += $frames[$index].Length
    }
    foreach ($frameBytes in $frames) { $writer.Write($frameBytes) }
} finally { $writer.Dispose() }
