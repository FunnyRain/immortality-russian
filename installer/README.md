# Сборка EXE-установщика

Установщик — это WPF-приложение под .NET Framework 4.7.2. Внутрь EXE
встраивается `payload.zip` — обычный портативный архив мода.

## Подготовка

1. Скачайте портативный архив мода (например, `immortality-russian-v1.2.0-portable.zip`).
2. Положите его рядом с проектом под именем `payload.zip`:

```
installer/IMMORTALITY_Russian_Setup/payload.zip
```

3. Установите .NET SDK 8+.

## Сборка

```powershell
dotnet build .\installer\IMMORTALITY_Russian_Setup\IMMORTALITY_Russian_Setup.csproj -c Release
```

Готовый файл:

```
installer\IMMORTALITY_Russian_Setup\bin\Release\net472\IMMORTALITY_Russian_Setup.exe
```

Файл `.exe.config` можно удалить — установщику он не нужен.

## Что умеет установщик

- Автоматически ищет игру в GOG/Steam и по типовым путям.
- Позволяет выбрать папку вручную.
- Делает резервную копию `resources.assets`.
- Устанавливает текст, BepInEx, плагин озвучки и голосовые файлы.
- Умеет удалять перевод и возвращать оригинальные файлы.
- Имеет тихий режим для тестов:

```powershell
IMMORTALITY_Russian_Setup.exe --silent-install "D:\Games\IMMORTALITY"
IMMORTALITY_Russian_Setup.exe --silent-uninstall "D:\Games\IMMORTALITY"
```

## Важно

Установщик запрашивает права администратора, потому что игра может лежать
в `Program Files`. EXE не подписан, поэтому SmartScreen может показать
предупреждение.
