param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
[Environment]::CurrentDirectory=$PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Drawing
if (!(Test-Path -LiteralPath 'lib\qrcoder.1.7.0.nupkg')) {
    New-Item -ItemType Directory -Path 'lib' -Force | Out-Null
    Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/qrcoder/1.7.0/qrcoder.1.7.0.nupkg' -OutFile 'lib\qrcoder.1.7.0.nupkg'
}
$package=Get-Item 'lib\qrcoder.1.7.0.nupkg'
if((Get-FileHash -LiteralPath $package.FullName).Hash -ne 'B2CB124014C77F571458D418144109F0F44BB38F3A7220EC5EDAF02FEA336485'){throw 'QRCoder checksum mismatch'}
$zip=[IO.Compression.ZipFile]::OpenRead($package.FullName)
try { [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry('lib/net40/QRCoder.dll'),(Join-Path $PSScriptRoot 'lib\QRCoder.dll'),$true) } finally { $zip.Dispose() }
$img=[Drawing.Bitmap]::new(128,128)
$g=[Drawing.Graphics]::FromImage($img)
$g.SmoothingMode='AntiAlias'
$box=[Drawing.Drawing2D.GraphicsPath]::new()
$box.AddArc(2,2,56,56,180,90)
$box.AddArc(70,2,56,56,270,90)
$box.AddArc(70,70,56,56,0,90)
$box.AddArc(2,70,56,56,90,90)
$box.CloseFigure()
$fill=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(128,128),[Drawing.Color]::FromArgb(46,125,250),[Drawing.Color]::FromArgb(26,56,186))
$g.FillPath($fill,$box)
$pen=[Drawing.Pen]::new([Drawing.Color]::White,9)
$pen.StartCap='Round'
$pen.EndCap='Round'
$g.DrawArc($pen,10,25,108,108,227,86)
$g.DrawArc($pen,30,45,68,68,228,84)
$g.DrawLine($pen,64,66,64,100)
$g.DrawLine($pen,48,85,64,101)
$g.DrawLine($pen,80,85,64,101)
$img.Save((Join-Path $PSScriptRoot 'logo.png'),[Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$img.Dispose()
$bytes=[IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'logo.png'))
$ico=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'logo.ico')))
$ico.Write([byte[]](0,0,1,0,1,0,128,128,0,0,1,0,32,0))
$ico.Write([int]$bytes.Length)
$ico.Write([int]22)
$ico.Write($bytes)
$ico.Close()
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$opts=@('/nologo','/codepage:65001','/optimize+','/win32icon:logo.ico','/r:System.Xaml.dll',"/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll",'/r:lib\QRCoder.dll','/res:lib\QRCoder.dll,QRCoder.dll','/res:Window.xaml,Window.xaml','/res:logo.png,logo.png','/res:LICENSE-QRCoder.txt,LICENSE-QRCoder.txt','App.cs','Share.cs','Secure.cs','Transfers.cs','/res:Mobile.html,Mobile.html','/r:System.IO.Compression.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
& "$fx\csc.exe" /target:winexe /out:WiFiPaylas.exe @opts
if ($LASTEXITCODE -ne 0) {throw "Build failed"}
if ($Test) {
 & "$fx\csc.exe" /target:exe /out:Check.exe /main:Check @opts Check.cs
 if ($LASTEXITCODE -ne 0) {throw "Test build failed"}
}
