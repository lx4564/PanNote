# Optional codec integration check in Windows PowerShell 5.1.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Storage.StorageFile, Windows.Storage, ContentType=WindowsRuntime]
$null = [Windows.Media.Transcoding.MediaTranscoder, Windows.Media.Transcoding, ContentType=WindowsRuntime]
$null = [Windows.Media.MediaProperties.MediaEncodingProfile, Windows.Media.MediaProperties, ContentType=WindowsRuntime]
function Wait-MediaOperation($operation, [Type]$type) {
    $shape = if ($type) { 'IAsyncOperation`1' } else { 'IAsyncActionWithProgress`1'; $type=[double] }
    $method = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
        $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq $shape
    } | Select-Object -First 1
    $task=$method.MakeGenericMethod($type).Invoke($null,@($operation))
    try {
        if (!$task.Wait(30000)) { throw 'Encoding timeout' }
    } catch { throw $_.Exception.GetBaseException() }
    $task.Result
}
$folder=(Resolve-Path -LiteralPath "$PSScriptRoot\..\out\release").Path
$file=Join-Path $folder ([guid]::NewGuid().ToString())
$check=Join-Path $folder 'Checks.exe'
try {
    & $check wave "$file.wav"
    if ($LASTEXITCODE) { throw 'WAV synthesis failed' }
    $inputFile=Wait-MediaOperation ([Windows.Storage.StorageFile]::GetFileFromPathAsync("$file.wav")) ([Windows.Storage.StorageFile])
    [IO.File]::WriteAllBytes("$file.mp3",[byte[]]@())
    $outputFile=Wait-MediaOperation ([Windows.Storage.StorageFile]::GetFileFromPathAsync("$file.mp3")) ([Windows.Storage.StorageFile])
    $transcoder=New-Object Windows.Media.Transcoding.MediaTranscoder
    $profile=[Windows.Media.MediaProperties.MediaEncodingProfile]::CreateMp3('High')
    $job=Wait-MediaOperation ($transcoder.PrepareFileTranscodeAsync($inputFile,$outputFile,$profile)) ([Windows.Media.Transcoding.PrepareTranscodeResult])
    if (!$job.CanTranscode) { throw $job.FailureReason }
    Wait-MediaOperation ($job.TranscodeAsync())
    & $check audio "$file.mp3"
    if ($LASTEXITCODE) { throw 'MP3 recognition failed' }
} finally {
    Remove-Item -LiteralPath "$file.wav","$file.mp3" -Force -ErrorAction SilentlyContinue
}
