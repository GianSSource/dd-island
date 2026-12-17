param([string]$Binary = "$PSScriptRoot\target\release\isla-lab.exe", [switch]$Expanded)
$ErrorActionPreference = 'Stop'
$stable = @(Get-Process -Name Isla | Where-Object { $_.SessionId -eq (Get-Process -Id $PID).SessionId })
if ($stable.Count -ne 1) { throw 'Abre una instancia de Isla.' }
$options = @('--bench')
if ($Expanded) { $options += '--expanded' }
$lab = Start-Process -FilePath $Binary -ArgumentList $options -WindowStyle Hidden -PassThru
if ($lab.WaitForExit(2000)) { throw "Error de inicio $($lab.ExitCode)" }
$apps = @($stable[0], $lab)
$initial = @{}
foreach ($p in $apps) {
    $p.Refresh()
    $initial[$p.Id] = $p.TotalProcessorTime.TotalSeconds
}
$timer = [Diagnostics.Stopwatch]::StartNew()
$samples = foreach ($i in 1..30) {
    Start-Sleep -Seconds 1
    foreach ($p in $apps) {
        $p.Refresh()
        if ($p.HasExited) { throw 'Medicion interrumpida.' }
        [pscustomobject]@{ Id=$p.Id; Resident=$p.WorkingSet64/1MB; Private=$p.PrivateMemorySize64/1MB }
    }
}
$elapsed = $timer.Elapsed.TotalSeconds
foreach ($p in $apps) {
    $rows = $samples | Where-Object { $_.Id -eq $p.Id }
    $used = $p.TotalProcessorTime.TotalSeconds - $initial[$p.Id]
    [pscustomobject]@{
        App=$p.ProcessName
        Seconds=[math]::Round($elapsed,2)
        CpuSeconds=$used
        CpuPercent=[math]::Round(100*$used/$elapsed/[Environment]::ProcessorCount,4)
        ResidentMiB=[math]::Round(($rows | Measure-Object Resident -Average).Average,2)
        PrivateMiB=[math]::Round(($rows | Measure-Object Private -Average).Average,2)
        Window=($p.MainWindowHandle -ne 0)
    }
}
if (!$lab.WaitForExit(8000)) { throw 'El prototipo sigue abierto.' }
