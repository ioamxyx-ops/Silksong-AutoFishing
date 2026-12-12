param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $m = Join-Path $GameDir 'Hollow Knight Silksong_Data\Managed'
    $b = Join-Path $GameDir 'BepInEx\core'
    $csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $refs = 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','Unity.InputSystem','Assembly-CSharp','PlayMaker','TeamCherry.SharedUtils','UnityEngine.TextRenderingModule' | ForEach-Object {"/r:$m\$_.dll"}
    New-Item -ItemType Directory -Force -Path build | Out-Null
    & $csc /nologo /nostdlib /noconfig /target:library /optimize+ /out:build\AutoFishing.dll @refs "/r:$b\0Harmony.dll" "/r:$b\BepInEx.dll" AutoFishing.cs
    if ($LASTEXITCODE) {throw 'Plugin build failed'}
    & $csc /nologo /out:build\Verify.exe Verify.cs
    if ($LASTEXITCODE) {throw 'Test runner build failed'}
    & .\build\Verify.exe
    if ($LASTEXITCODE) {throw 'Tests failed'}
} finally { Pop-Location }
