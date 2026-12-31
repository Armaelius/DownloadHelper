param(
    [switch]$SkipTests,
    [switch]$SkipInstaller,
    [string]$DotNetPath = '',
    [string]$IsccPath = '',
    [string]$NodePath = ''
)

$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$toolsDir = Join-Path $projectRoot 'tools'
$releaseDir = Join-Path $projectRoot 'release'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$ytDlpUrl = 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe'
$ytDlpSha = '4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6'
$ffmpegZipUrl = 'https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.zip'
$ffmpegZipSha = 'b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd'
$ffmpegExeSha = 'ed8f66cb877087a96f5bbb40a2944f0e764f2ad8870d5cb647360d912e62bc07'
$ffprobeExeSha = 'df0199f606faa88e9ad192732a7c3987acfb647663534c297772e17730611a08'
$denoZipUrl = 'https://github.com/denoland/deno/releases/download/v2.9.10/deno-x86_64-pc-windows-msvc.zip'
$denoZipSha = 'a450f28de01bcad49005eb4a1963883e871c19a0a1f642292882e5d079f3482d'
$denoExeSha = '428008ea031e5de664a50d321e1f628bde45d6d40d333e861868b1af412340b2'

function Get-Sha256 {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Assert-FileHash {
    param([string]$Path, [string]$Expected, [string]$Label)
    if (-not (Test-Path -LiteralPath $Path)) { throw "Не найден $Label`: $Path" }
    $actual = Get-Sha256 $Path
    if ($actual -ne $Expected) {
        throw "Контрольная сумма $Label не совпала. Ожидалось $Expected, получено $actual."
    }
}

function Get-RemoteFile {
    param([string]$Url, [string]$Destination)
    $directory = Split-Path -Parent $Destination
    if (-not (Test-Path -LiteralPath $directory)) { New-Item -ItemType Directory -Path $directory -Force | Out-Null }
    $part = $Destination + '.part'
    if (Test-Path -LiteralPath $part) { Remove-Item -LiteralPath $part -Force }
    Write-Host "Скачивание: $Url"
    try {
        Invoke-WebRequest -Uri $Url -OutFile $part -UseBasicParsing -Headers @{ 'User-Agent' = 'DownloadHelper-Build/1.0' }
        if (Test-Path -LiteralPath $Destination) { Remove-Item -LiteralPath $Destination -Force }
        Move-Item -LiteralPath $part -Destination $Destination -Force
    } finally {
        if (Test-Path -LiteralPath $part) { Remove-Item -LiteralPath $part -Force -ErrorAction SilentlyContinue }
    }
}

function Ensure-Tools {
    if (-not (Test-Path -LiteralPath $toolsDir)) { New-Item -ItemType Directory -Path $toolsDir -Force | Out-Null }

    $ytDlp = Join-Path $toolsDir 'yt-dlp.exe'
    if (-not (Test-Path -LiteralPath $ytDlp) -or (Get-Sha256 $ytDlp) -ne $ytDlpSha) {
        Get-RemoteFile $ytDlpUrl $ytDlp
        Assert-FileHash $ytDlp $ytDlpSha 'yt-dlp.exe'
    }

    $ffmpegDir = Join-Path $toolsDir 'ffmpeg\ffmpeg-9.1-essentials_build\bin'
    $ffmpegExe = Join-Path $ffmpegDir 'ffmpeg.exe'
    $ffprobeExe = Join-Path $ffmpegDir 'ffprobe.exe'
    $ffmpegOk = (Test-Path -LiteralPath $ffmpegExe) -and (Test-Path -LiteralPath $ffprobeExe) -and
        ((Get-Sha256 $ffmpegExe) -eq $ffmpegExeSha) -and ((Get-Sha256 $ffprobeExe) -eq $ffprobeExeSha)
    if (-not $ffmpegOk) {
        $temp = Join-Path ([IO.Path]::GetTempPath()) ('dh-ffmpeg-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $temp -Force | Out-Null
        try {
            $zip = Join-Path $temp 'ffmpeg.zip'
            Get-RemoteFile $ffmpegZipUrl $zip
            Assert-FileHash $zip $ffmpegZipSha 'ffmpeg-9.1-essentials_build.zip'
            $extract = Join-Path $temp 'unpack'
            Expand-Archive -LiteralPath $zip -DestinationPath $extract -Force
            $foundFfmpeg = Get-ChildItem -LiteralPath $extract -Recurse -Filter 'ffmpeg.exe' -File | Select-Object -First 1
            $foundFfprobe = Get-ChildItem -LiteralPath $extract -Recurse -Filter 'ffprobe.exe' -File | Select-Object -First 1
            if (-not $foundFfmpeg -or -not $foundFfprobe) { throw 'В архиве FFmpeg не найдены ffmpeg.exe/ffprobe.exe.' }
            Assert-FileHash $foundFfmpeg.FullName $ffmpegExeSha 'ffmpeg.exe'
            Assert-FileHash $foundFfprobe.FullName $ffprobeExeSha 'ffprobe.exe'
            New-Item -ItemType Directory -Path $ffmpegDir -Force | Out-Null
            Copy-Item -LiteralPath $foundFfmpeg.FullName -Destination $ffmpegExe -Force
            Copy-Item -LiteralPath $foundFfprobe.FullName -Destination $ffprobeExe -Force
        } finally {
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }

    $denoExe = Join-Path $toolsDir 'deno\deno.exe'
    $denoOk = (Test-Path -LiteralPath $denoExe) -and ((Get-Sha256 $denoExe) -eq $denoExeSha)
    if (-not $denoOk) {
        $temp = Join-Path ([IO.Path]::GetTempPath()) ('dh-deno-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $temp -Force | Out-Null
        try {
            $zip = Join-Path $temp 'deno.zip'
            Get-RemoteFile $denoZipUrl $zip
            Assert-FileHash $zip $denoZipSha 'deno-x86_64-pc-windows-msvc.zip'
            $extract = Join-Path $temp 'unpack'
            Expand-Archive -LiteralPath $zip -DestinationPath $extract -Force
            $foundDeno = Get-ChildItem -LiteralPath $extract -Recurse -Filter 'deno.exe' -File | Select-Object -First 1
            if (-not $foundDeno) { throw 'В архиве Deno не найден deno.exe.' }
            Assert-FileHash $foundDeno.FullName $denoExeSha 'deno.exe'
            $denoDir = Split-Path -Parent $denoExe
            New-Item -ItemType Directory -Path $denoDir -Force | Out-Null
            Copy-Item -LiteralPath $foundDeno.FullName -Destination $denoExe -Force
        } finally {
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
}

function Resolve-DotNet {
    if ($DotNetPath) {
        if (-not (Test-Path -LiteralPath $DotNetPath)) { throw "Не найден dotnet по пути: $DotNetPath" }
        return $DotNetPath
    }
    if ($env:DH_DOTNET -and (Test-Path -LiteralPath $env:DH_DOTNET)) { return $env:DH_DOTNET }
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $candidates = @()
    if ($env:ProgramFiles) { $candidates += (Join-Path $env:ProgramFiles 'dotnet\dotnet.exe') }
    if (${env:ProgramFiles(x86)}) { $candidates += (Join-Path ${env:ProgramFiles(x86)} 'dotnet\dotnet.exe') }
    if ($env:LOCALAPPDATA) { $candidates += (Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe') }
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) { return $candidate }
    }
    throw 'Не найден .NET SDK (dotnet). Установите .NET SDK 8.0 или новее: https://dotnet.microsoft.com/download'
}

function Resolve-Iscc {
    if ($IsccPath) {
        if (-not (Test-Path -LiteralPath $IsccPath)) { throw "Не найден ISCC.exe по пути: $IsccPath" }
        return $IsccPath
    }
    if ($env:DH_ISCC -and (Test-Path -LiteralPath $env:DH_ISCC)) { return $env:DH_ISCC }
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if (-not $command) { $command = Get-Command ISCC -ErrorAction SilentlyContinue }
    if ($command) { return $command.Source }
    $candidates = @()
    if (${env:ProgramFiles(x86)}) {
        $candidates += (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe')
        $candidates += (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')
    }
    if ($env:ProgramFiles) {
        $candidates += (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe')
        $candidates += (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    }
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) { return $candidate }
    }
    return $null
}

function Resolve-Node {
    if ($NodePath) {
        if (-not (Test-Path -LiteralPath $NodePath)) { throw "Не найден Node.js по пути: $NodePath" }
        return $NodePath
    }
    if ($env:DH_NODE -and (Test-Path -LiteralPath $env:DH_NODE)) { return $env:DH_NODE }
    $command = Get-Command node.exe -ErrorAction SilentlyContinue
    if (-not $command) { $command = Get-Command node -ErrorAction SilentlyContinue }
    if ($command) { return $command.Source }
    return $null
}

Write-Host 'Download Helper: автосборка из исходников'
Write-Host "Папка проекта: $projectRoot"

Ensure-Tools
Write-Host 'Инструменты готовы: yt-dlp 2026.12.12, FFmpeg 9.1, Deno 2.9.10.'

$dotnet = Resolve-DotNet
$env:DH_DOTNET = $dotnet
Write-Host "dotnet: $dotnet"

$iscc = Resolve-Iscc
if ($iscc) { $env:DH_ISCC = $iscc }
if (-not $SkipInstaller -and -not $iscc) {
    Write-Host 'ISCC.exe (Inno Setup 6/7) не найден — установщик будет пропущен, соберётся только portable ZIP.'
    $SkipInstaller = $true
}

$node = Resolve-Node

if (-not $SkipTests) {
    $csc = $null
    if ($env:WINDIR) {
        $cscCandidate = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
        if (Test-Path -LiteralPath $cscCandidate) { $csc = $cscCandidate }
    }
    if ($csc) {
        Write-Host 'Тесты C#...'
        & (Join-Path $projectRoot 'scripts\Test-Urls.ps1')
        if ($LASTEXITCODE -ne 0) { throw 'Тесты C# не прошли.' }
    } else {
        Write-Host 'Тесты C# пропущены: нет Windows .NET Framework csc.exe.'
    }
    if ($node) {
        Write-Host 'Тесты расширения (Node)...'
        & $node (Join-Path $projectRoot 'tests\Test-Extension.js')
        if ($LASTEXITCODE -ne 0) { throw 'Тесты расширения (Node) не прошли.' }
    } else {
        Write-Host 'Тесты расширения пропущены: Node.js не найден.'
    }
} else {
    Write-Host 'Тесты пропущены (-SkipTests).'
}

Write-Host 'Сборка релиза...'
if ($SkipInstaller) {
    & (Join-Path $projectRoot 'scripts\Build-Release.ps1') -SkipInstaller
} else {
    & (Join-Path $projectRoot 'scripts\Build-Release.ps1')
}
if ($LASTEXITCODE -ne 0) { throw 'Сборка релиза завершилась с ошибкой.' }

$sums = Join-Path $releaseDir 'SHA256SUMS.txt'
if (Test-Path -LiteralPath $sums) {
    Write-Host 'Готово. Файлы релиза:'
    Get-Content -LiteralPath $sums | ForEach-Object { Write-Host ('  ' + $_) }
} else {
    Write-Host 'Готово. Файлы сборки находятся в папке release.'
}
