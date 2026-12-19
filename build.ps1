param([string]$Output = "Isla.exe",[switch]$RustCore,[switch]$VisualCheck)
if(($RustCore -or $VisualCheck) -and !$PSBoundParameters.ContainsKey("Output")){throw 'Especifica una ruta de salida independiente con -Output.'}
$extra=@()
if($RustCore){$extra+='/define:RUST_CORE';$extra+='/platform:x64';$extra+='rust-lab\WpfCore.cs'}
if($VisualCheck){$extra+='/define:VISUAL_CHECK';$extra+='rust-lab\VisualCheck.cs'}
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$f = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if($RustCore){
    $name=[IO.Path]::GetFileNameWithoutExtension($Output)
    $viewDir=Join-Path ([IO.Path]::GetTempPath()) ('isla-views-'+[guid]::NewGuid().ToString('N'))
    & "$f\MSBuild.exe" Views.proj /nologo /v:q /p:ViewName="$name" /p:ViewDir="$viewDir"
    if($LASTEXITCODE){throw 'No se pudieron compilar las vistas.'}
    $extra+="/resource:$viewDir\views.resources,$name.g.resources"
}else{
    $extra+='/resource:Isla.xaml,Isla.xaml'
    $extra+='/resource:Panel.xaml,Panel.xaml'
}
& "$f\csc.exe" /nologo /target:winexe /win32icon:Isla.ico /resource:Isla.ico,Isla.ico /optimize+ /out:"$Output" /r:"$f\WPF\PresentationCore.dll" /r:"$f\WPF\PresentationFramework.dll" /r:"$f\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:"$f\System.Runtime.WindowsRuntime.dll" /r:"$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll" /r:"$env:windir\System32\WinMetadata\Windows.Media.winmd" /r:"$env:windir\System32\WinMetadata\Windows.Foundation.winmd" /r:"$env:windir\System32\WinMetadata\Windows.Storage.winmd" /r:"$env:windir\System32\WinMetadata\Windows.Devices.winmd" /r:"$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Runtime.InteropServices.WindowsRuntime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"$env:windir\System32\WinMetadata\Windows.UI.winmd" /r:"$env:windir\System32\WinMetadata\Windows.ApplicationModel.winmd" Placement.cs /r:System.Web.Extensions.dll /r:System.Management.dll Displays.cs /resource:Lucide.xml,Lucide.xml /resource:LICENSE-Lucide.txt,LICENSE-Lucide.txt /resource:Agents.xml,Agents.xml /resource:LICENSE-LobeIcons.txt,LICENSE-LobeIcons.txt Agents.cs Usage.cs Activity.cs Visuals.cs Profiles.cs Productivity.cs Hub.cs Premium.cs Motion.cs Themes.cs Widgets.cs Brightness.cs VolumeHud.cs Panel.cs FullScreen.cs History.cs Warmth.cs Modes.cs IconSources.cs WebInbox.cs Notifications.cs Alerts.cs Isla.cs Desktop.cs Player.cs OutputAudio.cs @extra
exit $LASTEXITCODE
