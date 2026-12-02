$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

if (-not (Test-Path (Join-Path $root 'Immortality.exe'))) {
    Add-Type -AssemblyName System.Windows.Forms
    $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
    $dialog.Description = 'Выберите папку с игрой IMMORTALITY (где лежит Immortality.exe)'
    if ($dialog.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { exit 1 }
    $root = $dialog.SelectedPath
}

$data = Join-Path $root 'Immortality_Data'
$res = Join-Path $data 'resources.assets'
$bak = Join-Path $data 'resources.assets.original'

$game = Get-Process -Name 'Immortality' -ErrorAction SilentlyContinue
if ($game) {
    Write-Host 'Игра запущена. Закройте её и повторите.' -ForegroundColor Red
    Read-Host 'Нажмите Enter, чтобы закрыть'
    exit 1
}

if (Test-Path $bak) {
    Copy-Item -LiteralPath $bak -Destination $res -Force
    Write-Host 'Оригинальный resources.assets восстановлен.' -ForegroundColor Green
} else {
    Write-Host 'Резервная копия resources.assets.original не найдена.' -ForegroundColor Yellow
    Write-Host 'Восстановите файл через проверку целостности GOG/Steam.'
}

$pluginDir = Join-Path $root 'BepInEx\plugins\ImmortalityRussianVoice'
if (Test-Path $pluginDir) {
    Remove-Item -LiteralPath $pluginDir -Recurse -Force
    Write-Host 'Плагин озвучки удалён.'
}

Write-Host 'Готово. BepInEx оставлен в папке игры.' -ForegroundColor Green
Write-Host 'Если он не нужен, удалите: BepInEx, winhttp.dll, doorstop_config.ini, .doorstop_version.'
Read-Host 'Нажмите Enter, чтобы закрыть'
