param(
    [Parameter(Mandatory)][string]$Baseline,
    [string]$Binary = "$PSScriptRoot\target\release\isla-lab.exe",
    [switch]$Compact
)
$ErrorActionPreference = 'Stop'
$arguments = @('--bench')
if (!$Compact) { $arguments += '--expanded' }
$apps = [ordered]@{}
$apps['baseline'] = Start-Process $Baseline -ArgumentList $arguments -WindowStyle Hidden -PassThru
$apps['direct2d'] = Start-Process $Binary -ArgumentList ($arguments + '--direct2d') -WindowStyle Hidden -PassThru
$apps['optimized'] = Start-Process $Binary -ArgumentList $arguments -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 3
$initial = @{}
foreach ($p in $apps.Values) {
    $p.Refresh()
    if ($p.HasExited) { throw "Startup failed $($p.ExitCode)" }
    $initial[$p.Id] = $p.TotalProcessorTime.TotalSeconds
}
$clock = [Diagnostics.Stopwatch]::StartNew()
$samples = foreach ($i in 1..28) {
    Start-Sleep -Seconds 1
    foreach ($p in $apps.Values) {
        $p.Refresh()
        if ($p.HasExited) { throw "Interrupted measurement $($p.Id)" }
        [pscustomobject]@{Id=$p.Id;Resident=$p.WorkingSet64/1MB;Private=$p.PrivateMemorySize64/1MB}
    }
}
$elapsed=$clock.Elapsed.TotalSeconds
foreach ($entry in $apps.GetEnumerator()) {
    $p=$entry.Value
    $rows=$samples | Where-Object {$_.Id -eq $p.Id}
    $cpu=$p.TotalProcessorTime.TotalSeconds-$initial[$p.Id]
    [pscustomobject]@{
        Variant=$entry.Key
        Seconds=[math]::Round($elapsed,2)
        CpuPercent=[math]::Round(100*$cpu/$elapsed/[Environment]::ProcessorCount,4)
        ResidentMiB=[math]::Round(($rows | Measure-Object Resident -Average).Average,2)
        PrivateMiB=[math]::Round(($rows | Measure-Object Private -Average).Average,2)
    }
}
foreach ($p in $apps.Values) {
    if (!$p.WaitForExit(8000) -or $p.ExitCode -ne 0) {throw "Abnormal exit $($p.Id)"}
}
