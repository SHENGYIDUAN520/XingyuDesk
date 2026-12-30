#requires -Version 5.1
param([switch]$Test, [switch]$Preview, [switch]$MeasureEffects, [switch]$MeasureRefresh, [switch]$Studio, [switch]$Island)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $net 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) {throw 'Windows x64 .NET Framework 4.8 compiler required.'}
$ref = @("/r:$net\System.Web.Extensions.dll","/r:$net\System.Drawing.dll","/r:$net\System.Windows.Forms.dll","/r:$net\Microsoft.CSharp.dll","/r:$net\System.Xaml.dll","/r:$net\WPF\WindowsBase.dll","/r:$net\WPF\PresentationCore.dll","/r:$net\WPF\PresentationFramework.dll")
$src = @('AudioSpectrum.cs','DockMotion.cs','ReleaseChecker.cs','BootTheme.cs','ColorPicker.cs','LaunchCue.cs','ThemeArt.cs','Catalog.cs','Desktop.cs','LoginTask.cs','Recovery.cs','Details.cs','Horizon.cs','Hub.cs','Glass.cs','Displays.cs','Effects.cs','EffectsCenter.cs','Prompt.cs','Icons.cs','Motion.cs','Appearance.cs','Library.cs','ViewportRows.cs','Model.cs','Storage.cs','Refresh.cs','Incremental.cs','Settings.cs','Shelf.cs','UI.cs')
$opt = @('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+','/win32icon:Xingyu.ico','/win32manifest:app.manifest','/resource:Theme.xaml,Theme.xaml','/resource:Xingyu.ico,Xingyu.ico','/resource:Mark.png,Mark.png')
$metadata=Join-Path $env:WINDIR 'System32\WinMetadata'
$ref+=@("/r:$net\System.Runtime.dll","/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll","/r:$metadata\Windows.Foundation.winmd","/r:$metadata\Windows.Media.winmd","/r:$metadata\Windows.Storage.winmd","/r:$metadata\Windows.Devices.winmd")
$src+=@('WindowsRead.cs','IslandSources.cs','IslandHardware.cs','IslandPower.cs','IslandModules.cs','IslandPanel.cs')
$src+=@('IslandFace.cs','IslandMedia.cs','IslandWindow.cs','IslandSeekBar.cs','IslandPalette.cs','Obsidian.cs','IllustratedArt.cs')
$opt+=@('/resource:Art\MoonGarden.jpg,Xingyu.MoonGarden.jpg','/resource:Art\VioletWings.jpg,Xingyu.VioletWings.jpg')
$src+=@('GpuCanvas.cs','SceneBatch.cs','SceneWorker.cs','SceneArt.cs')
$opt+='/resource:Scenes.hlsl,Scenes.hlsl'
New-Item -ItemType Directory -Path '..\build' -Force | Out-Null
& $csc @opt /target:winexe /out:..\build\XingyuDesk.exe /main:Xingyu.Bootstrap @ref @src
if ($LASTEXITCODE -ne 0){throw 'Compilation failed.'}
Get-Item -LiteralPath '..\build\XingyuDesk.exe' | Select-Object Name,Length
if ($Test -or $Preview -or $Studio -or $Island) {
    $suites = @('Preview','Regression','Showcase','StartupChecks','StoreChecks','EffectChecks','WatcherChecks','ShelfChecks') | ForEach-Object { "..\tests\$_.cs" }
    $suites+='..\tests\IslandChecks.cs'
    $suites+='..\tests\IslandV2Checks.cs'
    $suites+='..\tests\IslandThemes.cs'
    $suites+='..\tests\StudioChecks.cs'
    & $csc @opt /target:exe /out:..\build\Preview.exe /main:Xingyu.Preview @ref @src @suites
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    $mode = if ($Preview) { 'render' } elseif ($Studio -and !$Test) { 'studio-preview' } elseif ($Island -and !$Test) { 'island-themes' } else { 'test' }
    & '..\build\Preview.exe' $mode
    if ($LASTEXITCODE -ne 0) { throw 'Checks failed.' }
    if ($Island -and $mode -ne 'island-themes') {
        & '..\build\Preview.exe' island-themes
        if ($LASTEXITCODE -ne 0) { throw 'Island preview failed.' }
    }
}
if ($MeasureEffects -or $MeasureRefresh) {
    & $csc @opt /target:exe /out:..\build\FrameBench.exe /main:Xingyu.FrameBench @ref @src ..\tests\FrameBench.cs ..\tests\GpuReadback.cs
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark compilation failed.' }
    if ($MeasureRefresh) { & '..\build\FrameBench.exe' --gpu }
    else { & '..\build\FrameBench.exe' }
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark failed.' }
}
} finally {
    Pop-Location
}

