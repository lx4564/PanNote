param([switch]$Test, [switch]$Online, [switch]$WindowTest, [switch]$Package)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force out\release | Out-Null
$sources = (Get-ChildItem -Path src -Filter *.cs).FullName
$options = @('/nologo', '/codepage:65001','/optimize+', '/warn:4','/warnaserror+', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Core.dll')
& $csc @options /define:BUILD_ICON /out:out\release\IconMaker.exe src\IconMaker.cs
if ($LASTEXITCODE) { throw 'Icon build failed' }
& .\out\release\IconMaker.exe out\release\PanNote.ico
if ($LASTEXITCODE) { throw 'Icon creation failed' }
& $csc @options /target:winexe /out:out\release\PanNote.exe /win32manifest:app.manifest /win32icon:out\release\PanNote.ico @sources
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test -or $Online -or $WindowTest) {
    & $csc @options /target:exe /main:PanNote.Tests /win32icon:out\release\PanNote.ico /win32manifest:app.manifest /out:out\release\Checks.exe @sources tests\Checks.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\out\release\Checks.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
    if ($Online) {
        & .\out\release\Checks.exe online
        if ($LASTEXITCODE) { throw 'Online test failed' }
    }
    if ($WindowTest) {
        & .\out\release\Checks.exe window
        if ($LASTEXITCODE) { throw 'Window test failed' }
    }
}
if ($Package) {
    Compress-Archive -Path out\release\PanNote.exe,README.md,LICENSE,docs -DestinationPath out\release\PanNote-Windows.zip -Force
    Compress-Archive -Path src,tests,app.manifest,build.ps1,README.md,LICENSE,.gitignore,docs -DestinationPath out\release\PanNote-source.zip -Force
    Get-FileHash out\release\PanNote.exe,out\release\PanNote-Windows.zip,out\release\PanNote-source.zip |
        ForEach-Object { $_.Hash+'  '+(Split-Path $_.Path -Leaf) } |
        Set-Content -Encoding ascii -LiteralPath out\release\SHA256SUMS.txt
    Get-Content -LiteralPath out\release\SHA256SUMS.txt
}
} finally { Pop-Location }
