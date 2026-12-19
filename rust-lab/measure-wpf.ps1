param([Parameter(Mandatory)][string]$TestDirectory,[switch]$Static)
$ErrorActionPreference='Stop'
$test=(Resolve-Path -LiteralPath $TestDirectory).Path
$arg=if($Static){'--measure'}else{'--measure-wave'}
$cases=@(
    @{Label='Original';Folder='reference';Options=$arg},
    @{Label='Hybrid-auto';Folder='hybrid';Options="$arg --wpf-auto"},
    @{Label='Hybrid-software';Folder='hybrid';Options=$arg}
)
foreach($case in $cases){
    $dir=Join-Path $test $case.Folder
    $p=Start-Process -FilePath (Join-Path $dir 'verify.exe') -WorkingDirectory $dir -ArgumentList $case.Options -WindowStyle Hidden -PassThru
    if($p.WaitForExit(2300)){throw "Inicio interrumpido en $dir"}
    $p.Refresh()
    $cpu=$p.TotalProcessorTime.TotalSeconds
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $data=foreach($i in 1..10){
        Start-Sleep -Milliseconds 500
        $p.Refresh()
        if($p.HasExited){throw "Salida prematura en $dir"}
        [pscustomobject]@{Resident=$p.WorkingSet64/1MB;Private=$p.PrivateMemorySize64/1MB}
    }
    $cpuPercent=100*($p.TotalProcessorTime.TotalSeconds-$cpu)/$clock.Elapsed.TotalSeconds/[Environment]::ProcessorCount
    if(!$p.WaitForExit(10000) -or $p.ExitCode){throw "Error en $dir"}
    $ticks=if(!$Static){
        $file=if($case.Options.Contains('--wpf-auto')){'auto.txt'}else{'software.txt'}
        Get-Content (Join-Path $dir $file)
    }
    [pscustomobject]@{
        Variant=$case.Label
        ResidentMiB=[Math]::Round(($data.Resident|Measure-Object -Average).Average,2)
        PrivateMiB=[Math]::Round(($data.Private|Measure-Object -Average).Average,2)
        CpuPercent=[Math]::Round($cpuPercent,3)
        WaveUpdates=$ticks
    }
}
