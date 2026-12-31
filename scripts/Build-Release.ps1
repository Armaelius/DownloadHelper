param(
    [switch]$SkipInstaller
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
$iscc = $env:DH_ISCC
if (-not $iscc) {
    $localIscc = Join-Path $projectRoot '..\..\.tools\InnoSetup\ISCC.exe'
    if (Test-Path -LiteralPath $localIscc) { $iscc = (Resolve-Path -LiteralPath $localIscc).Path }
}
if (-not $iscc) {
    $isccCandidates = @()
    if (${env:ProgramFiles(x86)}) {
        $isccCandidates += (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe')
        $isccCandidates += (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')
    }
    if ($env:ProgramFiles) {
        $isccCandidates += (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe')
        $isccCandidates += (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    }
    foreach ($candidate in $isccCandidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) { $iscc = $candidate; break }
    }
}
if (-not $iscc) {
    $isccCommand = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if (-not $isccCommand) { $isccCommand = Get-Command ISCC -ErrorAction SilentlyContinue }
    if ($isccCommand) { $iscc = $isccCommand.Source }
}
$appProject = Join-Path $projectRoot 'app\DownloadHelper.csproj'
$appOut = Join-Path $projectRoot 'app\bin\Release\net48'
$tools = Join-Path $projectRoot 'tools'
$release = Join-Path $projectRoot 'release'
$stage = Join-Path $release 'DownloadHelper'
$appInfoText = [IO.File]::ReadAllText((Join-Path $projectRoot 'app\AppInfo.cs'), [Text.Encoding]::UTF8)
if ($appInfoText -notmatch 'Version\s*=\s*"([^"]+)"') { throw 'Не удалось прочитать версию из app\AppInfo.cs' }
$version = $Matches[1]
$zip = Join-Path $release "DownloadHelper-$version-win64.zip"
$installer = Join-Path $release "DownloadHelper-Setup-$version.exe"
$readme = Join-Path $release 'README.txt'

$running = @(Get-Process 'DownloadHelper' -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    if (-not $SkipInstaller) {
        throw 'DownloadHelper запущен. Закройте его и повторите сборку (установщик обновляет установленный EXE).'
    }
    $busyPaths = @((Join-Path $appOut 'DownloadHelper.exe'), (Join-Path $stage 'DownloadHelper.exe'))
    foreach ($proc in $running) {
        $procPath = $null
        try { $procPath = $proc.Path } catch {}
        if ($procPath -and ($busyPaths -contains $procPath)) {
            throw "Собираемый EXE запущен: $procPath. Закройте его и повторите сборку."
        }
    }
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
& $dotnet build $appProject -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw "Сборка завершилась с кодом $LASTEXITCODE" }

if (-not (Test-Path -LiteralPath $release)) { New-Item -ItemType Directory -Path $release -Force | Out-Null }
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $stage 'bin'), (Join-Path $stage 'licenses') -Force | Out-Null

Copy-Item -LiteralPath (Join-Path $appOut 'DownloadHelper.exe') -Destination $stage -Force
if (Test-Path -LiteralPath (Join-Path $appOut 'DownloadHelper.exe.config')) {
    Copy-Item -LiteralPath (Join-Path $appOut 'DownloadHelper.exe.config') -Destination $stage -Force
}

$ffBin = Join-Path $tools 'ffmpeg\ffmpeg-9.1-essentials_build\bin'
$toolMap = @(
    @{ Src = (Join-Path $tools 'yt-dlp.exe'); Dst = (Join-Path $stage 'bin\yt-dlp.exe') }
    @{ Src = (Join-Path $ffBin 'ffmpeg.exe'); Dst = (Join-Path $stage 'bin\ffmpeg.exe') }
    @{ Src = (Join-Path $ffBin 'ffprobe.exe'); Dst = (Join-Path $stage 'bin\ffprobe.exe') }
    @{ Src = (Join-Path $tools 'deno\deno.exe'); Dst = (Join-Path $stage 'bin\deno.exe') }
)
foreach ($item in $toolMap) {
    if (-not (Test-Path -LiteralPath $item.Src)) { throw "Не найден инструмент: $($item.Src)" }
    Copy-Item -LiteralPath $item.Src -Destination $item.Dst -Force
}

Copy-Item -Path (Join-Path $projectRoot 'licenses\*') -Destination (Join-Path $stage 'licenses') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'README-USER.txt') -Destination (Join-Path $stage 'README.txt') -Force
$extensionSource = Join-Path $projectRoot 'extension'
if (-not (Test-Path -LiteralPath $extensionSource)) { throw "Не найдена папка расширения: $extensionSource" }
$extensionStage = Join-Path $stage 'extension'
New-Item -ItemType Directory -Path $extensionStage -Force | Out-Null
Copy-Item -Path (Join-Path $extensionSource '*') -Destination $extensionStage -Recurse -Force

if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal
Copy-Item -LiteralPath (Join-Path $projectRoot 'README-USER.txt') -Destination $readme -Force

if (-not $SkipInstaller) {
    if (-not $iscc -or -not (Test-Path -LiteralPath $iscc)) {
        throw 'Не найден ISCC.exe. Установите Inno Setup 6/7 или запустите сборку с -SkipInstaller.'
    }

    $iss = Join-Path $projectRoot 'installer\DownloadHelper.iss'
    $utf8Bom = New-Object System.Text.UTF8Encoding($true)
    $text = [IO.File]::ReadAllText($iss, [Text.Encoding]::UTF8)
    [IO.File]::WriteAllText($iss, $text, $utf8Bom)

    Push-Location (Join-Path $projectRoot 'installer')
    try {
        & $iscc $iss
        if ($LASTEXITCODE -ne 0) { throw "ISCC завершился с кодом $LASTEXITCODE" }
    } finally {
        Pop-Location
    }
}

$hashFiles = @($zip, $readme)
if (Test-Path -LiteralPath $installer) { $hashFiles += $installer }
$lines = foreach ($file in $hashFiles) {
    $h = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    "$h  $([IO.Path]::GetFileName($file))"
}
$lines | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ASCII

Get-ChildItem -LiteralPath $release -File |
    Where-Object { $_.Name -match ('^DownloadHelper-(Setup-)?' + [regex]::Escape($version) + '.*\.(exe|zip)$|^SHA256SUMS\.txt$') } |
    Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize

if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
