# Compila StockApp.exe con el compilador integrado de .NET Framework 4.8 (no requiere Visual Studio).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$lib = Join-Path $root 'lib'
$dist = Join-Path $root 'dist'
$sqlite = Join-Path $lib 'System.Data.SQLite.dll'

if (-not (Test-Path $sqlite)) {
    Write-Host 'Descargando System.Data.SQLite...'
    $pkg = Join-Path $lib 'sqlite.zip'
    $tmp = Join-Path $lib '_pkg'
    Invoke-WebRequest -UseBasicParsing -OutFile $pkg `
        -Uri 'https://api.nuget.org/v3-flatcontainer/stub.system.data.sqlite.core.netframework/1.0.119/stub.system.data.sqlite.core.netframework.1.0.119.nupkg'
    Expand-Archive -Path $pkg -DestinationPath $tmp -Force
    New-Item -ItemType Directory -Force -Path "$lib\x86", "$lib\x64" | Out-Null
    Copy-Item "$tmp\lib\net46\System.Data.SQLite.dll" $sqlite -Force
    Copy-Item "$tmp\build\net46\x86\SQLite.Interop.dll" "$lib\x86\SQLite.Interop.dll" -Force
    Copy-Item "$tmp\build\net46\x64\SQLite.Interop.dll" "$lib\x64\SQLite.Interop.dll" -Force
    Remove-Item $pkg, $tmp -Recurse -Force
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'No se encontró csc.exe (.NET Framework 4.x)' }

New-Item -ItemType Directory -Force -Path $dist, "$dist\x86", "$dist\x64" | Out-Null
$sources = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object FullName

& $csc /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ `
    "/out:$dist\StockApp.exe" "/win32icon:$root\src\app.ico" "/reference:$sqlite" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Data.dll `
    $sources
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Copy-Item $sqlite $dist -Force
Copy-Item "$lib\x86\SQLite.Interop.dll" "$dist\x86\" -Force
Copy-Item "$lib\x64\SQLite.Interop.dll" "$dist\x64\" -Force

$check = Start-Process -FilePath "$dist\StockApp.exe" -ArgumentList '--selftest' -Wait -PassThru -WindowStyle Hidden
if ($check.ExitCode -ne 0) { Write-Error "Autochequeo falló (código $($check.ExitCode))"; exit 1 }
Write-Host "Compilado: $dist\StockApp.exe (autochequeo OK)"
