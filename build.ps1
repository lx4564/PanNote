param([switch]$Test, [switch]$Online, [switch]$WindowTest, [switch]$Package)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force out\v2.1 | Out-Null
$sources = (Get-ChildItem -Path src -Filter *.cs).FullName
$options = @('/nologo', '/codepage:65001','/optimize+', '/warn:4','/warnaserror+', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Core.dll')
& $csc @options /define:BUILD_ICON /out:out\v2.1\IconMaker.exe src\IconMaker.cs
if ($LASTEXITCODE) { throw 'Icon build failed' }
& .\out\v2.1\IconMaker.exe out\v2.1\PanNote.ico
if ($LASTEXITCODE) { throw 'Icon creation failed' }
& $csc @options /target:winexe /out:out\v2.1\PanNote.exe /win32manifest:app.manifest /win32icon:out\v2.1\PanNote.ico @sources
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test -or $Online -or $WindowTest) {
    & $csc @options /target:exe /main:PanNote.Tests /win32icon:out\v2.1\PanNote.ico /win32manifest:app.manifest /out:out\v2.1\Checks.exe @sources tests\Checks.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\out\v2.1\Checks.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
    if ($Online) {
        & .\out\v2.1\Checks.exe online
        if ($LASTEXITCODE) { throw 'Online test failed' }
    }
    if ($WindowTest) {
        & .\out\v2.1\Checks.exe window
        if ($LASTEXITCODE) { throw 'Window test failed' }
    }
}
if ($Package) {
    Compress-Archive -Path out\v2.1\PanNote.exe,README.md,LICENSE,docs -DestinationPath out\v2.1\PanNote-Windows.zip -Force
    Compress-Archive -Path src,tests,app.manifest,build.ps1,README.md,LICENSE,.gitignore,docs -DestinationPath out\v2.1\PanNote-source.zip -Force
    Get-FileHash out\v2.1\PanNote.exe,out\v2.1\PanNote-Windows.zip,out\v2.1\PanNote-source.zip |
        ForEach-Object { $_.Hash+'  '+(Split-Path $_.Path -Leaf) } |
        Set-Content -Encoding ascii -LiteralPath out\v2.1\SHA256SUMS.txt
    Get-Content -LiteralPath out\v2.1\SHA256SUMS.txt
}
} finally { Pop-Location }
