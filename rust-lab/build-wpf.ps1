param(
    [string]$Destination = "$PSScriptRoot\target\isla-wpf",
    [switch]$Verify
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dest=[IO.Path]::GetFullPath($Destination)
$null=New-Item -ItemType Directory -Path $dest -Force
Push-Location $PSScriptRoot
try {
    cargo build --release --lib --locked
    if($LASTEXITCODE){throw 'No se pudo compilar el núcleo de Rust.'}
    $target=(cargo metadata --locked --format-version 1 --no-deps | ConvertFrom-Json).target_directory
    $dll=Join-Path $target 'release\isla_core.dll'
    Copy-Item -LiteralPath $dll -Destination $dest -Force
    foreach($file in 'LICENSE-Lucide.txt','LICENSE-LobeIcons.txt'){
        Copy-Item -LiteralPath (Join-Path $root $file) -Destination $dest -Force
    }
    & "$root\build.ps1" -RustCore -Output (Join-Path $dest 'Isla-WPF.exe')
    if($LASTEXITCODE){throw 'No se pudo compilar la interfaz.'}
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
        if($images.Count -ne 29){throw 'Faltan vistas de referencia.'}
        foreach($image in $images){
            $other=Join-Path "$test\hybrid" $image.Name
            if((Get-FileHash $image.FullName).Hash -ne (Get-FileHash $other).Hash){
                throw "Diferencia visual en $other"
            }
        }
        Write-Output "29 vistas idénticas en $test"
    }
    Write-Output "Compilación en $dest"
} finally {
    Pop-Location
}
