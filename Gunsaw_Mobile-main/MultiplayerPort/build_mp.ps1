# HGSoft Gunsaw Mobile - multiplayer build
# Builds the IL2CPP shims, GunsawWeaver and the GunsawMultiplayer fork, weaves a test
# pass against the editor assemblies, verifies the shims cover every reference and
# installs the plugins into Assets/GunsawMobile/Multiplayer/Plugins.
#
# Requires: .NET SDK 8, Unity 2021.1.23f1 (Library/ScriptAssemblies must be current:
# open the project once or run Unity -batchmode -quit before this script).
param(
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\2021.1.23f1\Editor"
)
$ErrorActionPreference = "Stop"
$mp = $PSScriptRoot
$project = Split-Path $mp -Parent
$mono = Join-Path $Unity "Data\MonoBleedingEdge\bin\mono.exe"
$game = Join-Path $mp ".game"
$managed = Join-Path $game "Gunsaw_Data\Managed"

function Step($m) { Write-Host "`n=== $m ===" -ForegroundColor Cyan }
function Run($exe, [string[]]$argv) {
    & $exe @argv
    if ($LASTEXITCODE -ne 0) { throw "$exe failed with exit code $LASTEXITCODE" }
}

Step "Refresh reference game directory"
New-Item -ItemType Directory -Force $managed, (Join-Path $game "BepInEx\core") | Out-Null
Copy-Item (Join-Path $Unity "Data\Managed\UnityEngine\*.dll") $managed -Force
foreach ($n in "Assembly-CSharp", "Unity.RenderPipelines.Universal.Runtime", "Unity.RenderPipelines.Core.Runtime", "UnityEngine.UI", "Unity.Mathematics") {
    Copy-Item (Join-Path $project "Library\ScriptAssemblies\$n.dll") $managed -Force
}
Copy-Item (Join-Path $project "Assets\Plugins\*.dll") $managed -Force
Copy-Item (Join-Path $mp "ThirdParty\BepInEx-core\*.dll") (Join-Path $game "BepInEx\core") -Force

Step "Build shims"
Run dotnet @("build", (Join-Path $mp "Shims\BepInEx\BepInEx.Shim.csproj"), "-c", "Release", "-nologo", "-v", "q")
Run dotnet @("build", (Join-Path $mp "Shims\Harmony\Harmony.Shim.csproj"), "-c", "Release", "-nologo", "-v", "q")

Step "Build GunsawWeaver"
Run dotnet @("build", (Join-Path $mp "Weaver\GunsawWeaver.csproj"), "-c", "Release", "-nologo", "-v", "q")

Step "Build GunsawMultiplayer (HG_MOBILE)"
Run dotnet @("build", (Join-Path $mp "GunsawMultiplayer\GunsawMultiplayer.csproj"), "-c", "Release", "-nologo", "-v", "q", "-p:GameDirectory=$game")

Step "Weave test pass (editor assemblies) + mod call-site redirects"
$modBuilt = Join-Path $mp "GunsawMultiplayer\bin\Release\netstandard2.0\GunsawMultiplayer.dll"
$stage = Join-Path $mp "out\stage-mod"
$test = Join-Path $mp "out\editor-weave"
Remove-Item $stage, $test -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $stage, $test | Out-Null
Copy-Item $modBuilt $stage
$weaver = Join-Path $mp "out\weaver\GunsawWeaver.exe"
Run $mono @($weaver, "--managed", $managed, "--mod", (Join-Path $stage "GunsawMultiplayer.dll"),
    "--out", $test, "--mod-out", (Join-Path $test "GunsawMultiplayer.dll"), "--report", (Join-Path $test "weave-report.txt"))

Step "Verify shims cover all BepInEx/0Harmony references"
$checkList = @((Join-Path $test "GunsawMultiplayer.dll"), (Join-Path $test "Assembly-CSharp.dll"), (Join-Path $test "UnityEngine.UI.dll")) -join ";"
Run $mono @($weaver, "--verify-shims", $checkList, "--shims", (Join-Path $mp "out\shims"))

Step "Install plugins + weaver tool into the Unity project"
$plugins = Join-Path $project "Assets\GunsawMobile\Multiplayer\Plugins"
New-Item -ItemType Directory -Force $plugins | Out-Null
Copy-Item (Join-Path $test "GunsawMultiplayer.dll") $plugins -Force
Copy-Item (Join-Path $mp "out\shims\BepInEx.dll") $plugins -Force
Copy-Item (Join-Path $mp "out\shims\0Harmony.dll") $plugins -Force
$tool = Join-Path $mp "Tools\GunsawWeaver"
New-Item -ItemType Directory -Force $tool | Out-Null
Copy-Item (Join-Path $mp "out\weaver\*") $tool -Force
Write-Host "`nDone. Plugins: $plugins`nWeaver: $tool" -ForegroundColor Green
