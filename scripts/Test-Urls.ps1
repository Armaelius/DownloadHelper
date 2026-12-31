param(
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$dotnet = $env:DH_DOTNET
if (-not $dotnet) {
    $localDotnet = Join-Path $projectRoot '..\..\.tools\dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $localDotnet) { $dotnet = (Resolve-Path -LiteralPath $localDotnet).Path }
}
if (-not $dotnet) {
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($dotnetCommand) { $dotnet = $dotnetCommand.Source }
}
if (-not $dotnet -or -not (Test-Path -LiteralPath $dotnet)) {
    throw 'Не найден .NET SDK (dotnet). Установите .NET SDK 8.0 или новее: https://dotnet.microsoft.com/download'
}
$appProject = Join-Path $projectRoot 'app\DownloadHelper.csproj'
$appExe = Join-Path $projectRoot 'app\bin\Release\net48\DownloadHelper.exe'
$testSource = Join-Path $projectRoot 'tests\DownloadHelper.Tests.cs'
$testExe = Join-Path $env:TEMP 'DownloadHelper.Tests.exe'

if (-not $SkipBuild) {
    & $dotnet build $appProject -c Release --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "Сборка завершилась с кодом $LASTEXITCODE" }
}
if (-not (Test-Path -LiteralPath $appExe)) { throw "Не найден собранный DownloadHelper.exe: $appExe" }

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "Не найден csc.exe: $csc" }
& $csc /nologo /target:exe "/out:$testExe" $testSource
if ($LASTEXITCODE -ne 0) { throw "Сборка тестов завершилась с кодом $LASTEXITCODE" }

& $testExe $appExe
$exitCode = $LASTEXITCODE
Remove-Item -LiteralPath $testExe -Force -ErrorAction SilentlyContinue
exit $exitCode
