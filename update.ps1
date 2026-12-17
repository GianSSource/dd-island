# Run with Windows PowerShell. Build before asking the current instance to exit.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$target = Join-Path $PSScriptRoot 'Isla.exe'
$next = Join-Path $PSScriptRoot 'IslaNext.exe'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 IslaNext.exe
if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación. Isla sigue abierta.' }

$session = (Get-Process -Id $PID).SessionId
$current = @(Get-Process -Name Isla -ErrorAction SilentlyContinue | Where-Object {
    $_.SessionId -eq $session -and $_.Path -eq $target
})
foreach ($instance in $current) {
    $signal = $null
    if (![Threading.EventWaitHandle]::TryOpenExisting("Local\DDIsland.Stop.$($instance.Id)", [ref]$signal)) {
        throw 'Esta versión aún no admite el cierre automático. Elige Salir en Isla y vuelve a ejecutar el actualizador.'
    }
    try { [void]$signal.Set() } finally { $signal.Dispose() }
    if (!$instance.WaitForExit(10000)) { throw 'Isla sigue abierta. Actualización cancelada sin forzar el cierre.' }
}
Copy-Item -LiteralPath $next -Destination $target -Force
if ((Get-FileHash $next).Hash -ne (Get-FileHash $target).Hash) { throw 'No se pudo verificar la copia.' }
Remove-Item -LiteralPath $next
if ($current.Count) {
    $updated = Start-Process -FilePath $target -PassThru
    if ($updated.WaitForExit(2500)) { throw 'La nueva instancia se cerró durante el inicio.' }
    Write-Output "Isla actualizada. PID $($updated.Id)"
}
