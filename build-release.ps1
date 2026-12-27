# SPDX-License-Identifier: MIT
param()
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force -Path 'work' | Out-Null
    .\build.ps1 'work\Astra.exe'
    Push-Location 'work'
    try {
        .\Astra.exe --test | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Application test failed ($LASTEXITCODE)" }
    } finally { Pop-Location }
    $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /optimize+ /out:work\SwitchPaintCheck.exe SwitchPaintCheck.cs
    if ($LASTEXITCODE) {throw 'Switch test compilation failed'}
    .\work\SwitchPaintCheck.exe .\work\Astra.exe
    if ($LASTEXITCODE) {throw 'Switch rendering failed'}
    & $compiler /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:Astra.ico /out:work\Uninstall.exe Remove.cs
    if ($LASTEXITCODE) {throw 'Uninstaller build failed'}
    python package.py
    if ($LASTEXITCODE -ne 0) { throw 'MSI build failed' }
    New-Item -ItemType Directory -Force -Path dist | Out-Null
    & $compiler /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:Astra.ico /resource:work\Astra.msi,Astra.msi /out:dist\Astra-Studio-Setup-1.2.2.exe Setup.cs
    if ($LASTEXITCODE) {throw 'Setup build failed'}
    Get-FileHash dist\Astra-Studio-Setup-1.2.2.exe
} finally { Pop-Location }
