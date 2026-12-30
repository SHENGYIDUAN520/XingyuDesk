#requires -Version 5.1
# Run against trusted local source snapshots. Keep the same sampler for each.
param(
    [string[]]$Root=@((Split-Path $PSScriptRoot -Parent)),
    [ValidateRange(5,300)][int]$Seconds=15,
    [string]$Output=(Join-Path $PSScriptRoot '..\build\island-budget')
)
$ErrorActionPreference='Stop'
$folder=(New-Item -ItemType Directory -Force -Path $Output).FullName
$net="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$metadata="$env:windir\System32\WinMetadata"
$compiler=Join-Path $net 'csc.exe'
$refs=@('System.Web.Extensions','System.Drawing','System.Windows.Forms','Microsoft.CSharp','System.Xaml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','System.Runtime','System.Runtime.InteropServices.WindowsRuntime')|ForEach-Object {"/r:$net\$_.dll"}
$refs+=@('Foundation','Media','Storage','Devices')|ForEach-Object {"/r:$metadata\Windows.$_.winmd"}
$all=foreach($tree in $Root){
    Push-Location -LiteralPath (Join-Path $tree 'src')
    try {
        $id=[guid]::NewGuid().ToString('N').Substring(0,8)
        $exe="$folder\IslandBudget-$id.exe"
        $arguments=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+','/target:exe','/main:Xingyu.IslandBudget',"/out:$exe",
            '/win32icon:Xingyu.ico','/win32manifest:app.manifest','/resource:Theme.xaml,Theme.xaml','/resource:Xingyu.ico,Xingyu.ico','/resource:Mark.png,Mark.png',
            '/resource:Art\MoonGarden.jpg,Xingyu.MoonGarden.jpg','/resource:Art\VioletWings.jpg,Xingyu.VioletWings.jpg','/resource:Scenes.hlsl,Scenes.hlsl')
        if(Test-Path -LiteralPath 'IslandModules.cs'){$arguments+='/define:MODULAR'}
        $source=Get-ChildItem -File -Filter '*.cs'|Select-Object -ExpandProperty Name
        & $compiler @arguments @refs @source "$PSScriptRoot\IslandBudget.cs"|Out-Host
        if($LASTEXITCODE -ne 0){throw 'Could not compile the budget probe.'}
        $proc=Start-Process -FilePath $exe -ArgumentList $Seconds -WindowStyle Hidden -PassThru -RedirectStandardOutput "$folder\$id.csv" -RedirectStandardError "$folder\$id.error"
        $gpu=[Collections.Generic.List[object]]::new()
        try {
            # PDH expands wildcard instances when it opens a query. A WPF process
            # acquires its GPU context only after its first frame has appeared.
            $null=$proc.WaitForExit(2750)
            $until=[datetime]::UtcNow.AddSeconds(5*$Seconds+60)
            while(!$proc.HasExited -and [datetime]::UtcNow -lt $until){
                $before=$gpu.Count
                Get-Counter '\GPU Engine(*)\Utilization Percentage' -SampleInterval 1 -MaxSamples 12 -ErrorAction SilentlyContinue|ForEach-Object {
                    if($proc.HasExited){throw 'Probe ended'}
                    $match=@($_.CounterSamples|Where-Object {$_.InstanceName -like "pid_$($proc.Id)_*" -and $_.Status -in 0,1})
                    if($match.Count -gt 0){
                        $gpu.Add([pscustomobject]@{At=$_.Timestamp.ToUniversalTime().Ticks;Load=($match.CookedValue|Measure-Object -Maximum).Maximum})
                    }
                }
                if($gpu.Count -eq $before){$null=$proc.WaitForExit(1000)}
            }
        }catch{if(!$proc.HasExited){Write-Warning 'GPU process counters unavailable.'}}
        if(!$proc.WaitForExit(1000*(5*$Seconds+60))){$proc.Kill();throw 'Test island timeout.'}
        $proc.WaitForExit()
        if($proc.ExitCode -ne 0){throw "Probe exited $($proc.ExitCode). $(Get-Content "$folder\$id.error" -Raw)"}
        if(!$gpu.Count){Write-Warning "No valid GPU counters for PID $($proc.Id)."}
        foreach($row in (Import-Csv -LiteralPath "$folder\$id.csv")){
            $active=@($gpu|Where-Object {$_.At -ge ([long]$row.Begin+10000000) -and $_.At -le [long]$row.End})
            $row|Add-Member -NotePropertyName GpuSamples -NotePropertyValue $active.Count
            $avg=if($active.Count -gt 0){[math]::Round(($active|Measure-Object Load -Average).Average,4)}else{$null}
            $row|Add-Member -NotePropertyName GpuPct -NotePropertyValue $avg
            $row
        }
        $proc.Dispose()
    }finally{Pop-Location}
}
$all|Export-Csv -LiteralPath "$folder\summary.csv" -NoTypeInformation -Encoding UTF8
$all|Format-Table Version,State,Seconds,CpuPct,MCyclesSec,GpuPct,GpuSamples,WorkingMiB,PrivateMiB,Handles
