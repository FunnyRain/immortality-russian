# Сборка плагина озвучки

Плагин написан на C# под BepInEx 5 (Unity Mono x64).

1. Установите .NET SDK 8+.
2. Распакуйте `third_party/BepInEx_win_x64_5.4.23.2.zip` в любую папку.
3. Соберите проект, указав пути к игре и к распакованному BepInEx:

```powershell
dotnet build .\src\ImmortalityRussianVoice\ImmortalityRussianVoice.csproj -c Release `
  -p:GameDir="D:\Games\IMMORTALITY" `
  -p:BepInExDir="C:\BepInEx\core"
```

Готовый файл:

```
src\ImmortalityRussianVoice\bin\Release\net472\ImmortalityRussianVoice.dll
```

Его нужно положить в:

```
BepInEx\plugins\ImmortalityRussianVoice\ImmortalityRussianVoice.dll
```

Голосовые файлы (`*.ogg`) кладутся в соседнюю папку `voice`.

## Настройки

После первого запуска создаётся файл:

```
BepInEx\config\ru.funnyrain.immortality.voice.cfg
```

- `Enabled` — включена ли озвучка;
- `Volume` — громкость (0–1);
- `ToggleKey` — клавиша включения/выключения (по умолчанию F8).
