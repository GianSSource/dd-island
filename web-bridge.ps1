param([switch]$Remove)
$ErrorActionPreference='Stop'
$base=Join-Path $env:LOCALAPPDATA 'DDIsland\Bridge'
$manifest=Join-Path $base 'host.json'
$keys=@('HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.ddisland.alerts','HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\com.ddisland.alerts')
if($Remove){
    foreach($key in $keys){
        if((Test-Path -LiteralPath $key) -and ((Get-Item -LiteralPath $key).GetValue('') -eq $manifest)){Remove-Item -LiteralPath $key}
    }
    return
}
New-Item -ItemType Directory -Path $base -Force | Out-Null
$exe=Join-Path $base 'IslaBridge.exe'
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /r:System.Web.Extensions.dll /optimize+ /out:"$exe" "$PSScriptRoot\IslaBridge.cs"
if($LASTEXITCODE -ne 0){throw 'Error al compilar el puente'}
$json=@{name='com.ddisland.alerts';description='Isla';path=$exe;type='stdio';allowed_origins=@('chrome-extension://hbbchnjkobpjkgcaihbblbighbbkbgcb/')} | ConvertTo-Json
[IO.File]::WriteAllText($manifest,$json)
foreach($key in $keys){
    New-Item -Path $key -Force | Out-Null
    Set-Item -LiteralPath $key -Value $manifest
}
