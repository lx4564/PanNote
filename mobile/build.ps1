param([string]$Jdk='D:\java',[string]$Sdk="$PSScriptRoot\..\out\android-sdk", [switch]$ApkOnly, [switch]$Test, [switch]$Package)
$ErrorActionPreference='Stop'
$bt="$Sdk\build-tools_r35_windows\android-15"
$android="$Sdk\platform-35_r02\android-35\android.jar"
if(Test-Path "$Sdk\platforms\android-35\android.jar"){
 $android="$Sdk\platforms\android-35\android.jar"
 $bt="$Sdk\build-tools\35.0.0"
}
$dir=Join-Path $PSScriptRoot '..\out\mobile'
$work=Join-Path $env:TEMP ('pannote-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $dir,$work,"$work\assets","$work\classes" | Out-Null
function Invoke-BuildTool($toolPath){
 & $toolPath @args
 if($LASTEXITCODE){throw "$toolPath failed"}
}
if($Test){
 Invoke-BuildTool 'node.exe' "$PSScriptRoot\test.cjs"
 $units=foreach($name in 'Layout','Transport','PanelState'){"$PSScriptRoot\$name.java";"$PSScriptRoot\$($name)Test.java"}
 New-Item -ItemType Directory "$work\test" | Out-Null
 Invoke-BuildTool "$Jdk\bin\javac.exe" -encoding UTF-8 --release 8 -d "$work\test" @units
 foreach($testName in 'LayoutTest','TransportTest','PanelStateTest'){
  Invoke-BuildTool "$Jdk\bin\java.exe" -cp "$work\test" "io.github.lx4564.pannote.$testName"
 }
}
$html=[IO.File]::ReadAllText("$PSScriptRoot\index.html")
foreach($js in 'core.js','app.js'){
 $html=$html.Replace('<script src="'+$js+'"></script>',"<script>"+[IO.File]::ReadAllText("$PSScriptRoot\$js")+"</script>")
}
[IO.File]::WriteAllText("$work\assets\index.html",$html)
if(!$ApkOnly){Copy-Item "$work\assets\index.html" "$dir\PanNote.html" -Force}
Copy-Item "$PSScriptRoot\res" "$work\res" -Recurse
Copy-Item "$PSScriptRoot\AndroidManifest.xml" $work
Push-Location $work
try {
 Invoke-BuildTool "$bt\aapt.exe" package -f -M AndroidManifest.xml -S res -A assets -I $android -F raw.apk
 Invoke-BuildTool "$Jdk\bin\javac.exe" -encoding UTF-8 --release 8 -classpath $android -d classes "$PSScriptRoot\Main.java" "$PSScriptRoot\Play.java" "$PSScriptRoot\Layout.java" "$PSScriptRoot\PanelState.java" "$PSScriptRoot\Transport.java"
 Invoke-BuildTool "$Jdk\bin\jar.exe" cf input.jar -C classes .
 Invoke-BuildTool "$Jdk\bin\java.exe" -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --min-api 26 --lib $android --output . input.jar
 Invoke-BuildTool "$bt\aapt.exe" add raw.apk classes.dex
 Invoke-BuildTool "$bt\zipalign.exe" -f 4 raw.apk unsigned.apk
 $key="$dir\local-test.p12"
 if(!(Test-Path $key)){
  Invoke-BuildTool "$Jdk\bin\keytool.exe" -genkeypair -keystore $key -alias androiddebugkey -keyalg RSA -keysize 2048 -validity 10000 -storepass android -keypass android -dname 'CN=PanNote Local Test'
 }
 Invoke-BuildTool "$Jdk\bin\java.exe" -jar "$bt\lib\apksigner.jar" sign --ks $key --ks-pass pass:android --out PanNote.apk unsigned.apk
 Invoke-BuildTool "$Jdk\bin\java.exe" -jar "$bt\lib\apksigner.jar" verify --verbose PanNote.apk
 Invoke-BuildTool "$bt\aapt.exe" dump badging PanNote.apk
 Copy-Item PanNote.apk $dir -Force
} finally {Pop-Location}
if($Package){
 $root=Split-Path -Parent $PSScriptRoot
 $bundle="$work\bundle"
 New-Item -ItemType Directory -Force "$bundle\mobile" | Out-Null
 # Stage only source and resources used by the APK, never the local signing key.
 Copy-Item "$PSScriptRoot\*.java","$PSScriptRoot\*.js","$PSScriptRoot\test.cjs","$PSScriptRoot\index.html","$PSScriptRoot\AndroidManifest.xml","$PSScriptRoot\build.ps1","$PSScriptRoot\README.md" "$bundle\mobile"
 Copy-Item "$PSScriptRoot\res" "$bundle\mobile" -Recurse
 Copy-Item "$root\LICENSE" "$bundle"
 Compress-Archive -Path "$bundle\mobile","$bundle\LICENSE" -DestinationPath "$dir\PanNote-Mobile-source.zip" -Force
 Compress-Archive -Path "$dir\PanNote.apk","$PSScriptRoot\README.md","$root\LICENSE" -DestinationPath "$dir\PanNote-Mobile.zip" -Force
 Get-FileHash "$dir\PanNote.apk","$dir\PanNote-Mobile.zip","$dir\PanNote-Mobile-source.zip" |
  ForEach-Object { $_.Hash+'  '+(Split-Path $_.Path -Leaf) } |
  Set-Content -Encoding ascii -LiteralPath "$dir\PanNote-Mobile-SHA256SUMS.txt"
 Get-Content -LiteralPath "$dir\PanNote-Mobile-SHA256SUMS.txt"
}
