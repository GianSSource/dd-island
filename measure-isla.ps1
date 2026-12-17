param([ValidateRange(1,3600)][int]$Seconds = 60)
$ErrorActionPreference = 'Stop'
$target = Join-Path $PSScriptRoot 'Isla.exe'
$session = (Get-Process -Id $PID).SessionId
$instances = @(Get-Process -Name Isla | Where-Object {
    $_.SessionId -eq $session -and $_.Path -eq $target
})
if ($instances.Count -ne 1) { throw 'Abre una instancia de Isla desde esta carpeta.' }
$process = $instances[0]
$version = $process.FileVersion
$cores = [Environment]::ProcessorCount
$process.Refresh()
$cpu = $process.TotalProcessorTime.TotalSeconds
$clock = [Diagnostics.Stopwatch]::StartNew()
$samples = for ($i = 0; $i -lt $Seconds; $i++) {
    Start-Sleep -Seconds 1
    $process.Refresh()
    if ($process.HasExited) { throw 'Isla se cerro durante la medicion.' }
    [pscustomobject]@{
        Resident = $process.WorkingSet64 / 1MB
        Private = $process.PrivateMemorySize64 / 1MB
        Handles = $process.HandleCount
    }
}
$used = $process.TotalProcessorTime.TotalSeconds - $cpu
$elapsed = $clock.Elapsed.TotalSeconds
$memory = $samples | Measure-Object Resident -Average -Maximum
[pscustomobject]@{
    Version = $version
    PID = $process.Id
    Seconds = [math]::Round($elapsed, 2)
    LogicalProcessors = $cores
    CpuTotalPercent = [math]::Round(100 * $used / $elapsed / $cores, 3)
    ResidentMeanMiB = [math]::Round($memory.Average, 1)
    ResidentPeakMiB = [math]::Round($memory.Maximum, 1)
    PrivateMeanMiB = [math]::Round(($samples | Measure-Object Private -Average).Average, 1)
    HandlesPeak = ($samples | Measure-Object Handles -Maximum).Maximum
}
