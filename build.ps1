param([string]$Output = "Isla.exe")
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$f = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /target:winexe /optimize+ /out:"$Output" /resource:Isla.xaml,Isla.xaml /r:"$f\WPF\PresentationCore.dll" /r:"$f\WPF\PresentationFramework.dll" /r:"$f\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:"$f\System.Runtime.WindowsRuntime.dll" /r:"$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll" /r:"$env:windir\System32\WinMetadata\Windows.Media.winmd" /r:"$env:windir\System32\WinMetadata\Windows.Foundation.winmd" /r:"$env:windir\System32\WinMetadata\Windows.Storage.winmd" /r:"$env:windir\System32\WinMetadata\Windows.Devices.winmd" /r:"$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Runtime.InteropServices.WindowsRuntime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"$env:windir\System32\WinMetadata\Windows.UI.winmd" /r:"$env:windir\System32\WinMetadata\Windows.ApplicationModel.winmd" Notifications.cs Alerts.cs Isla.cs Desktop.cs Player.cs OutputAudio.cs
exit $LASTEXITCODE
