param(
    [Parameter(Mandatory = $true)][string]$TemplatePath,
    [Parameter(Mandatory = $true)][string]$SpriteDirectory,
    [Parameter(Mandatory = $true)][string]$PreviewPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$template = [System.Drawing.Bitmap]::new($TemplatePath)
try {
    $samples = @{
        o = @(44, 50); b = @(41, 144); g = @(45, 70); h = @(45, 120)
        p = @(50, 53); c = @(90, 50); i = @(69, 108); n = @(83, 77)
        r = @(134, 88); s = @(130, 129)
    }
    $palette = @{}
    foreach ($key in $samples.Keys) {
        $sample = $samples[$key]
        $color = $template.GetPixel($sample[0], $sample[1])
        $palette[$key] = [System.Drawing.Color]::FromArgb(255, $color.R, $color.G, $color.B)
    }
} finally {
    $template.Dispose()
}

function Set-Pixel($bitmap, [int]$x, [int]$y, [string]$key) {
    $bitmap.SetPixel($x, $y, $palette[$key])
}

function Fill-Region($bitmap, [int]$x, [int]$y, [int]$width, [int]$height, [string]$key) {
    for ($row = $y; $row -lt $y + $height; $row++) {
        for ($column = $x; $column -lt $x + $width; $column++) {
            Set-Pixel $bitmap $column $row $key
        }
    }
}

function Draw-Pattern($bitmap, [int]$x, [int]$y, [string[]]$rows) {
    for ($row = 0; $row -lt $rows.Count; $row++) {
        for ($column = 0; $column -lt $rows[$row].Length; $column++) {
            $key = $rows[$row].Substring($column, 1)
            if ($key -ne '.') { Set-Pixel $bitmap ($x + $column) ($y + $row) $key }
        }
    }
}

$inventory = [System.Drawing.Bitmap]::new(27, 27, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$loot = [System.Drawing.Bitmap]::new(16, 16, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
try {
    Fill-Region $inventory 4 4 19 19 'o'
    Fill-Region $inventory 5 4 17 19 'p'
    Fill-Region $inventory 6 5 15 17 'c'
    Fill-Region $inventory 7 6 13 14 'i'
    Fill-Region $inventory 5 5 1 17 'g'
    Fill-Region $inventory 21 5 1 17 'g'
    Fill-Region $inventory 6 6 1 14 'p'
    Fill-Region $inventory 20 6 1 15 'p'
    Fill-Region $inventory 7 20 13 1 'c'
    Fill-Region $inventory 6 22 15 1 'g'

    # Separate gold rollers, warm paper folds and seals retain the template silhouette.
    Fill-Region $inventory 5 2 17 1 'o'
    Fill-Region $inventory 5 3 17 1 'h'
    Fill-Region $inventory 5 4 17 1 'b'
    Fill-Region $inventory 7 5 13 1 'p'
    Fill-Region $inventory 8 6 11 1 'c'
    Fill-Region $inventory 5 22 17 1 'o'
    Fill-Region $inventory 5 23 17 1 'h'
    Fill-Region $inventory 5 24 17 1 'g'
    Fill-Region $inventory 5 25 17 1 'o'
    $leftRoll = @('.ooo.', 'oghbo', 'ohgbo', 'ogbbo', '.ooo.')
    $rightRoll = @('.ooo.', 'obgho', 'obgho', 'obggo', '.ooo.')
    Draw-Pattern $inventory 2 1 $leftRoll
    Draw-Pattern $inventory 20 1 $rightRoll
    Draw-Pattern $inventory 2 21 $leftRoll
    Draw-Pattern $inventory 20 21 $rightRoll

    Set-Pixel $inventory 8 7 'g'
    Set-Pixel $inventory 7 8 'g'
    Set-Pixel $inventory 8 8 'h'
    Set-Pixel $inventory 9 8 'g'
    Set-Pixel $inventory 8 9 'g'
    Fill-Region $inventory 11 7 7 1 'p'
    Fill-Region $inventory 8 19 4 1 'p'
    Fill-Region $inventory 15 20 3 1 'p'

    Draw-Pattern $inventory 8 9 @(
        '.....g.....', '.ggggngggg.', 'gnnnnhnnnng', 'gnhhhhhhhng',
        'gngnnhnngng', 'gnhnnhnnhng', 'ghhhnhnhhhg', 'gngnnhnngng',
        '.gnnhhhnng.', '..gnnnnng..', '...ggggg...'
    )
    Draw-Pattern $inventory 3 12 @('.oo.', 'osro', '.rro', '.gh.', '.g..', 'g...')
    Draw-Pattern $inventory 20 12 @('.oo.', 'osro', 'orr.', '.hg.', '..g.', '...g')
    Draw-Pattern $inventory 6 19 @('.o.', 'oso', '.r.')
    Draw-Pattern $inventory 18 19 @('.o.', 'oso', '.r.')

    # Draw the ground version independently in a small, slanted paper grid.
    $groundRows = @(
        'obhhhhhhhbo', 'ogggggggggo', 'opcccccccpo', 'ogciiiiccgo',
        'orpgggggpro', 'orpgnhngpro', 'ogpghhhpggo', 'ogcpgnpgcgo',
        'ogrcpppcrgo', 'obhhhhhhhbo', 'oobgggggboo'
    )
    for ($v = 0; $v -lt $groundRows.Count; $v++) {
        for ($u = 0; $u -lt $groundRows[$v].Length; $u++) {
            $x = 1 + $u + [int][Math]::Floor((10 - $v) / 4.0)
            $y = 3 + $v - [int][Math]::Floor($u / 4.0)
            Set-Pixel $loot $x $y $groundRows[$v].Substring($u, 1)
        }
    }
    $inventory.Save((Join-Path $SpriteDirectory 's_inv_bounty_shop_contract.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    $loot.Save((Join-Path $SpriteDirectory 's_loot_bounty_shop_contract.png'), [System.Drawing.Imaging.ImageFormat]::Png)

    $preview = [System.Drawing.Bitmap]::new(640, 320)
    $graphics = [System.Drawing.Graphics]::FromImage($preview)
    $font = [System.Drawing.Font]::new('Segoe UI', 11)
    $backgroundBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(85, 89, 73))
    try {
        $graphics.Clear([System.Drawing.Color]::FromArgb(37, 39, 43))
        $graphics.FillRectangle($backgroundBrush, 340, 43, 270, 245)
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
        $graphics.DrawString('Inventory 27 x 27', $font, [System.Drawing.Brushes]::White, 25, 12)
        $graphics.DrawString('Ground 16 x 16', $font, [System.Drawing.Brushes]::White, 355, 12)
        $graphics.DrawImage($inventory, [System.Drawing.Rectangle]::new(38, 49, 216, 216), 0, 0, 27, 27, [System.Drawing.GraphicsUnit]::Pixel)
        $graphics.DrawImage($loot, [System.Drawing.Rectangle]::new(380, 57, 192, 192), 0, 0, 16, 16, [System.Drawing.GraphicsUnit]::Pixel)
        $graphics.DrawImageUnscaled($inventory, 276, 150)
        $graphics.DrawImageUnscaled($loot, 580, 150)
        $preview.Save($PreviewPath, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $font.Dispose()
        $backgroundBrush.Dispose()
        $graphics.Dispose()
        $preview.Dispose()
    }
} finally {
    $inventory.Dispose()
    $loot.Dispose()
}
