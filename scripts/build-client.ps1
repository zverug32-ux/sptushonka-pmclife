param(
    [string]$GameRoot = $env:SPT_GAME_ROOT
)

if ([string]::IsNullOrWhiteSpace($GameRoot)) {
    $candidate = "C:\spspsps\SPT_Runtime"
    if (Test-Path (Join-Path $candidate "BepInEx")) {
        $GameRoot = $candidate
    }
}

if ([string]::IsNullOrWhiteSpace($GameRoot) -or !(Test-Path (Join-Path $GameRoot "BepInEx"))) {
    throw "Set SPT_GAME_ROOT or pass -GameRoot pointing to your SPT 5.0 installation."
}

$requiredFiles = @(
    "BepInEx\core\BepInEx.dll",
    "BepInEx\core\0Harmony.dll",
    "BepInEx\plugins\spt\spt-common.dll",
    "BepInEx\interop\Assembly-CSharp.dll",
    "BepInEx\interop\Comfort.dll",
    "BepInEx\interop\Comfort.Unity.dll",
    "BepInEx\interop\UnityEngine.dll",
    "BepInEx\interop\UnityEngine.CoreModule.dll",
    "BepInEx\interop\Newtonsoft.Json.dll"
)
$missingFiles = @($requiredFiles | Where-Object { !(Test-Path (Join-Path $GameRoot $_)) })
if ($missingFiles.Count -gt 0) {
    $missingList = $missingFiles -join [Environment]::NewLine + "  "
    throw "Missing SPT build references under '$GameRoot':" + [Environment]::NewLine + "  $missingList" + [Environment]::NewLine + "Check the SPT 5.0 installation and the BepInEx/interop folder."
}

$project = Join-Path $PSScriptRoot "..\src\PMC.Life.Client\PMC.Life.Client.csproj"
dotnet build $project --configuration Release "/p:GameRoot=$GameRoot"
if ($LASTEXITCODE -ne 0) {
    throw "PMC Life Client build failed."
}

$plugin = Join-Path (Split-Path $project -Parent) "bin\Release\netstandard2.1\PMC.Life.Client.dll"
$destination = Join-Path $GameRoot "BepInEx\plugins\PMC.Life.Client"
New-Item -ItemType Directory -Force -Path $destination | Out-Null
Copy-Item -Force $plugin (Join-Path $destination "PMC.Life.Client.dll")
Write-Host "Installed PMC Life Client to $destination"
