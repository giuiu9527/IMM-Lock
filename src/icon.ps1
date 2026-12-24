$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$icon = [Windows.Markup.XamlReader]::Parse(@'
<Viewbox xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
 <Grid Width="100" Height="100">
  <Border CornerRadius="26">
   <Border.Background>
    <LinearGradientBrush StartPoint="0.12,0" EndPoint="0.84,1">
     <GradientStop Color="#A798FF" Offset="0" />
     <GradientStop Color="#8067F7" Offset=".55" />
     <GradientStop Color="#5945DC" Offset="1" />
    </LinearGradientBrush>
   </Border.Background>
  </Border>
  <Path Data="M33,47 L33,37 A17,17 0 0 1 67,37 L67,47" Stroke="White" StrokeThickness="8"/>
  <Path Fill="White" Data="M31,41 H69 Q79,41 79,51 V71 Q79,81 69,81 H31 Q21,81 21,71 V51 Q21,41 31,41 Z M46.5,61 A6,6 0 1 1 53.5,61 L53.5,67 A3.5,3.5 0 1 1 46.5,67 Z"/>
 </Grid>
</Viewbox>
'@)
$sizes = @(16,24,32,48,64,128,256)
$frames = foreach ($size in $sizes) {
    $icon.Measure([Windows.Size]::new($size,$size))
    $icon.Arrange([Windows.Rect]::new(0,0,$size,$size))
    $icon.UpdateLayout()
    $render = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $render.Render($icon)
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($render))
    $stream = [IO.MemoryStream]::new()
    $png.Save($stream)
    ,$stream.ToArray()
    $stream.Dispose()
}
$out = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\..\assets\app.ico"))
try {
    $out.Write([uint16]0)
    $out.Write([uint16]1)
    $out.Write([uint16]$sizes.Length)
    $offset = 6 + $sizes.Length * 16
    for ($i = 0; $i -lt $sizes.Length; $i++) {
        $out.Write([byte]($sizes[$i] % 256))
        $out.Write([byte]($sizes[$i] % 256))
        $out.Write([uint16]0)
        $out.Write([uint16]1)
        $out.Write([uint16]32)
        $out.Write([uint32]$frames[$i].Length)
        $out.Write([uint32]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $out.Write([byte[]]$frame) }
} finally { $out.Dispose() }
