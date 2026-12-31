param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path $compiler)) { throw 'Requires Windows x64 with .NET Framework 4.8.' }
    New-Item -ItemType Directory -Force bin | Out-Null
    $sources = (Get-ChildItem src\*.cs).FullName
    & $compiler /nologo /warnaserror /optimize+ /platform:x64 /target:winexe /win32icon:assets\Hiljainen.ico /out:bin\Hiljainen.exe @sources
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($Test) {
        & $compiler /nologo /warnaserror /platform:x64 /main:Checks /out:bin\HiljainenChecks.exe @sources tests\Checks.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        & .\bin\HiljainenChecks.exe
        if ($LASTEXITCODE) { throw 'Audio checks failed' }
    }
} finally {
    Pop-Location
}
