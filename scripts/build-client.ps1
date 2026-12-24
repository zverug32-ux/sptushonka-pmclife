param(
    [string]$GameRoot = $env:SPT_GAME_ROOT
)

if ([string]::IsNullOrWhiteSpace($GameRoot)) {
    throw "Set SPT_GAME_ROOT to your SPT 5.0 installation. Example: SPT_GAME_ROOT = C:\spspsps"
}
if (!(Test-Path (Join-Path $GameRoot "BepInEx"))) {
    throw "SPT_GAME_ROOT does not contain a BepInEx folder: $GameRoot"
}
$GameRoot = (Resolve-Path $GameRoot).Path

$requiredFiles = @(
    "BepInEx\core\BepInEx.Core.dll",
    "BepInEx\core\BepInEx.Unity.IL2CPP.dll",
    "BepInEx\core\0Harmony.dll",
    "BepInEx\core\Il2CppInterop.Runtime.dll",
    "BepInEx\interop\Assembly-CSharp.dll",
    "BepInEx\interop\UnityEngine.CoreModule.dll",
    "BepInEx\plugins\sptushonka\SPTushonka.Common.dll",
    "BepInEx\plugins\sptushonka\SPTushonka.Core.dll",
    "BepInEx\plugins\sptushonka\SPTushonka.Reflection.dll"
)
$missingFiles = @($requiredFiles | Where-Object { !(Test-Path (Join-Path $GameRoot $_)) })
if ($missingFiles.Count -gt 0) {
    $missingList = $missingFiles -join [Environment]::NewLine + "  "
    throw "This does not look like a complete SPT 5.0 IL2CPP install. Missing:" + [Environment]::NewLine + "  $missingList"
}

$project = Join-Path $PSScriptRoot "..\src\PMC.Life.Client\PMC.Life.Client.csproj"
dotnet build $project --configuration Release
if ($LASTEXITCODE -ne 0) { throw "PMC Life Client build failed." }

$output = Join-Path (Split-Path $project -Parent) "bin\Release\net10.0"
$plugin = Join-Path $output "PMC.Life.Client.dll"
$symbols = Join-Path $output "PMC.Life.Client.pdb"
if (!(Test-Path $plugin)) { throw "Build completed but PMC.Life.Client.dll was not found at $plugin" }

$destination = Join-Path $GameRoot "BepInEx\plugins\PMC.Life.Client"
New-Item -ItemType Directory -Force -Path $destination | Out-Null
Copy-Item -Force $plugin (Join-Path $destination "PMC.Life.Client.dll")
if (Test-Path $symbols) { Copy-Item -Force $symbols (Join-Path $destination "PMC.Life.Client.pdb") }

Write-Host ""
Write-Host "PMC Life Client installed successfully:"
Write-Host (Join-Path $destination "PMC.Life.Client.dll")
