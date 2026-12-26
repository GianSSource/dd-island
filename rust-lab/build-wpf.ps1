param(
    [string]$Destination = "$PSScriptRoot\target\isla-wpf",
    [switch]$Verify
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dest=[IO.Path]::GetFullPath($Destination)
if($dest.TrimEnd('\','/') -eq $root){throw 'Usa una carpeta de salida separada para conservar el ejecutable original.'}
$null=New-Item -ItemType Directory -Path $dest -Force
Push-Location $PSScriptRoot
try {
    cargo build --release --lib --bin isla --locked
    if($LASTEXITCODE){throw 'No se pudo compilar el núcleo de Rust.'}
    $target=(cargo metadata --locked --format-version 1 --no-deps | ConvertFrom-Json).target_directory
    Copy-Item -LiteralPath (Join-Path $target 'release\isla.exe') -Destination (Join-Path $dest 'Isla.exe') -Force
    $dll=Join-Path $target 'release\isla_core.dll'
    Copy-Item -LiteralPath $dll -Destination $dest -Force
    foreach($file in 'LICENSE-Lucide.txt','LICENSE-LobeIcons.txt'){
        Copy-Item -LiteralPath (Join-Path $root $file) -Destination $dest -Force
    }
    & "$root\build.ps1" -RustCore -Output (Join-Path $dest 'Isla-WPF.exe')
    if($LASTEXITCODE){throw 'No se pudo compilar la interfaz.'}
    $atlas=Join-Path $target 'compact-assets.exe'
    & "$root\build.ps1" -Output $atlas -VisualCheck
    if($LASTEXITCODE){throw 'No se pudo compilar el generador.'}
    $proc=Start-Process $atlas -ArgumentList ('"'+$dest+'" --atlas') -WorkingDirectory $target -PassThru -WindowStyle Hidden
    if(!$proc.WaitForExit(60000) -or $proc.ExitCode -ne 0){throw 'Error al generar la cápsula.'}
    if($Verify){
        $test=Join-Path $target ('visual-'+[guid]::NewGuid().ToString('N'))
        foreach($variant in 'reference','hybrid'){
            $folder=Join-Path $test $variant
            $null=New-Item -ItemType Directory -Path $folder -Force
            $rust=$variant -eq 'hybrid'
            if($rust){Copy-Item -LiteralPath $dll -Destination $folder}
            $exe=Join-Path $folder 'verify.exe'
            & "$root\build.ps1" -Output $exe -RustCore:$rust -VisualCheck
            if($LASTEXITCODE){throw 'No se pudo compilar la prueba visual.'}
            $p=Start-Process -FilePath $exe -ArgumentList ('"'+$folder+'"') -WorkingDirectory $folder -WindowStyle Hidden -PassThru
            if(!$p.WaitForExit(30000) -or $p.ExitCode -ne 0){throw "Falló la comparación en $folder"}
            $scan=Start-Process -FilePath $exe -ArgumentList '--scan' -WorkingDirectory $folder -WindowStyle Hidden -PassThru
            if(!$scan.WaitForExit(30000) -or $scan.ExitCode -ne 0){throw "Falló la lectura del registro de prueba en $folder"}
            Write-Output "$variant · $(Get-Content (Join-Path $folder 'scan.txt'))"
        }
        $images=@(Get-ChildItem "$test\reference" -Filter '*.png')
        if($images.Count -ne 30){throw 'Faltan vistas de referencia.'}
        foreach($image in $images){
            $other=Join-Path "$test\hybrid" $image.Name
            if((Get-FileHash $image.FullName).Hash -ne (Get-FileHash $other).Hash){
                throw "Diferencia visual en $other"
            }
        }
        $preview=Join-Path $test 'native.png'
        $native=Start-Process (Join-Path $dest 'Isla.exe') -ArgumentList ('--preview "'+$preview+'"') -WindowStyle Hidden -PassThru
        if(!$native.WaitForExit(10000) -or $native.ExitCode -ne 0){throw 'Falló el render nativo.'}
        Add-Type -AssemblyName System.Drawing
        $a=[Drawing.Bitmap]::new((Join-Path $test 'reference\compact.png'))
        $b=[Drawing.Bitmap]::new($preview)
        try {
            if($b.Width -ne 264 -or $b.Height -ne 54){throw 'Tamaño incorrecto'}
            $changed=0
            foreach($x in 0..263){foreach($y in 0..53){
                $p=$a.GetPixel(($x+198),$y)
                $q=$b.GetPixel($x,$y)
                if($p.ToArgb() -eq $q.ToArgb()){continue}
                $changed++
                # WPF and PNG round premultiplied edge pixels differently.
                if($p.A -ne $q.A -or $p.A -eq 255 -or
                    [Math]::Abs([int]$p.R-$q.R) -gt 1 -or
                    [Math]::Abs([int]$p.G-$q.G) -gt 1 -or
                    [Math]::Abs([int]$p.B-$q.B) -gt 1){throw "Diferencia nativa en $x, $y"}
            }}
            Write-Output "Cápsula Rust · $changed diferencias de redondeo en bordes"
        }finally{$a.Dispose();$b.Dispose()}
        Write-Output "30 vistas idénticas en $test"
    }
    Write-Output "Compilación en $dest"
} finally {
    Pop-Location
}
