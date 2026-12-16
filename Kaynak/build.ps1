$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $compiler)) {$compiler=Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"}
$wpf=Join-Path (Split-Path $compiler) 'WPF'
& $compiler /nologo /reference:"$wpf\PresentationCore.dll" /reference:"$wpf\WindowsBase.dll" /resource:rest.png,rest.png /resource:sheet4.png,sheet4.png /resource:gait.png,gait.png /resource:moves.png,moves.png /resource:call.wav,call.wav /resource:little.wav,little.wav /resource:soft.wav,soft.wav /resource:meow.wav,meow.wav /resource:answer.wav,answer.wav /resource:chirp.wav,chirp.wav /resource:purr.wav,purr.wav /resource:trill.wav,trill.wav /codepage:65001 /target:winexe /optimize+ /out:..\Tobi-Ofis.exe /resource:..\Tobi-Masa.png,office.png /win32icon:Tobi.ico /resource:tobi.png,cat.png /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Variety.cs Walk.cs Ledges.cs Paw.cs DragImage.cs Behavior.cs Carry.cs StudioPanel.cs Poses.cs Overlay.cs Art.cs Tobi.cs Room.cs Shelves.cs Shell.cs Office.cs
if($LASTEXITCODE -ne 0){throw 'Derleme hatası'}
