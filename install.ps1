param([string]$GameDir = "")
$ErrorActionPreference = 'Stop'
$modRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$gameRoot = $modRoot
if ($GameDir -ne "") { $gameRoot = $GameDir }

function Fail($message) {
    Write-Host ""
    Write-Host $message -ForegroundColor Red
    exit 1
}

if (-not (Test-Path (Join-Path $gameRoot 'Immortality.exe'))) {
    Add-Type -AssemblyName System.Windows.Forms
    $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
    $dialog.Description = 'Выберите папку с игрой IMMORTALITY (где лежит Immortality.exe)'
    if ($dialog.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) {
        Fail 'Установка отменена.'
    }
    $gameRoot = $dialog.SelectedPath
}

if (-not (Test-Path (Join-Path $gameRoot 'Immortality.exe'))) {
    Fail 'В выбранной папке нет Immortality.exe. Установка отменена.'
}

$data = Join-Path $gameRoot 'Immortality_Data'
$res = Join-Path $data 'resources.assets'
$bak = Join-Path $data 'resources.assets.original'
$newRes = Join-Path $modRoot 'files\resources.assets.russian'

if (-not (Test-Path $res)) {
    Fail 'Не найден Immortality_Data\resources.assets. Проверьте папку игры.'
}
if (-not (Test-Path $newRes)) {
    Fail 'Не найден files\resources.assets.russian. Распакуйте архив полностью.'
}

$game = Get-Process -Name 'Immortality' -ErrorAction SilentlyContinue
if ($game) {
    Fail 'Игра запущена. Закройте её и запустите установку снова.'
}

Write-Host 'Резервная копия оригинального resources.assets...'
if (-not (Test-Path $bak)) {
    Copy-Item -LiteralPath $res -Destination $bak -Force
    Write-Host "  сохранено: $bak"
} else {
    Write-Host '  резервная копия уже существует, оставляю её без изменений.'
}

Write-Host 'Установка русского текста...'
Copy-Item -LiteralPath $newRes -Destination $res -Force

$bepInEx = Join-Path $gameRoot 'BepInEx'
$winhttp = Join-Path $gameRoot 'winhttp.dll'
if (-not (Test-Path $bepInEx) -or -not (Test-Path $winhttp)) {
    Write-Host 'Установка BepInEx...'
    $zip = Join-Path $modRoot 'third_party\BepInEx_win_x64_5.4.23.2.zip'
    if (-not (Test-Path $zip)) {
        Fail 'Не найден архив BepInEx. Распакуйте архив мода полностью.'
    }
    Expand-Archive -LiteralPath $zip -DestinationPath $gameRoot -Force
} else {
    Write-Host 'BepInEx уже установлен.'
}

$pluginDir = Join-Path $gameRoot 'BepInEx\plugins\ImmortalityRussianVoice'
$voiceDir = Join-Path $pluginDir 'voice'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
New-Item -ItemType Directory -Force -Path $voiceDir | Out-Null

Write-Host 'Установка плагина озвучки...'
Copy-Item -LiteralPath (Join-Path $modRoot 'plugin\ImmortalityRussianVoice.dll') -Destination $pluginDir -Force

Write-Host 'Распаковка голосовых файлов...'
$voiceZips = Get-ChildItem -LiteralPath (Join-Path $modRoot 'voice') -Filter '*.zip' -ErrorAction SilentlyContinue
if ($voiceZips) {
    foreach ($z in $voiceZips) {
        Expand-Archive -LiteralPath $z.FullName -DestinationPath $voiceDir -Force
    }
    $count = (Get-ChildItem -LiteralPath $voiceDir -Filter '*.ogg' -File | Measure-Object).Count
    Write-Host "  голосовых файлов: $count"
} else {
    Write-Host '  ВНИМАНИЕ: папка voice с архивами не найдена, будет только текст.' -ForegroundColor Yellow
}

Write-Host ''
Write-Host 'Готово!' -ForegroundColor Green
Write-Host 'Запустите игру и выберите: Настройки -> Язык -> Русский.'
Write-Host 'Озвучка включается/выключается клавишей F8.'
Write-Host ''
Read-Host 'Нажмите Enter, чтобы закрыть'
