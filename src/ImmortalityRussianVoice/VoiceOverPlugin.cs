using BepInEx;
using BepInEx.Configuration;
using FMOD;
using FMODUnity;
using HarmonyLib;
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ImmortalityRussianVoice
{
    [BepInPlugin(Guid, "IMMORTALITY Russian Voice Over", "1.1.0")]
    public class VoiceOverPlugin : BaseUnityPlugin
    {
        public const string Guid = "ru.funnyrain.immortality.voice";

        internal static VoiceOverPlugin Instance;

        private Harmony _harmony;
        private string _voiceDir;
        private string _lastKey;
        private System.Reflection.FieldInfo _dataField;
        private int _calls;

        private FMOD.Sound _sound;
        private FMOD.Channel _channel;
        private FMOD.Sound _oldSound;
        private FMOD.Channel _oldChannel;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> Volume;
        internal static ConfigEntry<KeyboardShortcut> ToggleKey;
        internal static ConfigEntry<bool> DebugLog;

        private void Awake()
        {
            Instance = this;

            Enabled = Config.Bind("General", "Enabled", true, "Включить русскую озвучку.");
            Volume = Config.Bind("General", "Volume", 0.70f, new ConfigDescription("Громкость озвучки (0-1).", new AcceptableValueRange<float>(0f, 1f)));
            ToggleKey = Config.Bind("General", "ToggleKey", new KeyboardShortcut(KeyCode.F8), "Клавиша включения/выключения озвучки.");
            DebugLog = Config.Bind("General", "DebugLog", false, "Писать в лог, какая реплика озвучивается (для диагностики).");

            _voiceDir = Path.Combine(Paths.PluginPath, "ImmortalityRussianVoice", "voice");
            _dataField = AccessTools.Field(typeof(VideoSubtitleManager), "_data");

            _harmony = new Harmony(Guid);
            _harmony.PatchAll(typeof(VoiceOverPlugin).Assembly);
            var patched = _harmony.GetPatchedMethods().Select(m => m.DeclaringType.Name + "." + m.Name).ToArray();
            Logger.LogInfo("Harmony patched: " + string.Join(", ", patched));

            int count = 0;
            try
            {
                if (Directory.Exists(_voiceDir))
                    count = Directory.GetFiles(_voiceDir, "*.ogg").Length;
            }
            catch (Exception e)
            {
                Logger.LogWarning("Voice dir check failed: " + e.Message);
            }

            bool fmodOk = false;
            try { fmodOk = RuntimeManager.CoreSystem.handle != IntPtr.Zero; }
            catch (Exception e) { Logger.LogWarning("FMOD check failed: " + e.Message); }
            Logger.LogInfo($"Russian voice over loaded. Voice files: {count}. FMOD: {fmodOk}. Dir: {_voiceDir}");
        }

        private void Update()
        {
            if (ToggleKey.Value.IsDown())
            {
                Enabled.Value = !Enabled.Value;
                if (!Enabled.Value) Stop();
                Logger.LogInfo("Russian voice over: " + (Enabled.Value ? "ON" : "OFF"));
            }

            if (_oldChannel.hasHandle())
            {
                try
                {
                    var res = _oldChannel.isPlaying(out bool oldPlaying);
                    if (res != RESULT.OK || !oldPlaying)
                    {
                        _oldChannel.stop();
                        _oldChannel.clearHandle();
                        _oldSound.release();
                        _oldSound.clearHandle();
                    }
                }
                catch { }
            }
        }

        private void OnDestroy()
        {
            Stop();
            if (_harmony != null) _harmony.UnpatchSelf();
        }

        internal static void OnTime(VideoSubtitleManager manager, double time)
        {
            var self = Instance;
            if (self == null) return;
            if (!Enabled.Value) { self.Stop(); return; }

            VideoData data;
            try { data = self._dataField != null ? (VideoData)self._dataField.GetValue(manager) : null; }
            catch (Exception e)
            {
                if (DebugLog.Value) self.Logger.LogWarning("OnTime data error: " + e.Message);
                return;
            }
            if (DebugLog.Value && (self._calls < 10 || self._calls % 500 == 0))
                self.Logger.LogInfo($"OnTime #{self._calls}: t={time:F2}, data={(data != null)}, titles={(data != null && data.Titles != null ? data.Titles.Count : -1)}, field={(self._dataField != null)}");
            self._calls++;
            if (data == null || data.Titles == null) { self.Stop(); return; }

            SubtitleData current = null;
            for (int i = data.Titles.Count - 1; i >= 0; i--)
            {
                var s = data.Titles[i];
                if (s.StartTime <= time && s.EndTime >= time)
                {
                    current = s;
                    break;
                }
            }

            if (current == null || string.IsNullOrEmpty(current.Key))
            {
                // Let the current line finish naturally in the pause; the next
                // subtitle will stop it and start a new clip.
                self._lastKey = null;
                return;
            }

            if (current.Key == self._lastKey) return;
            self._lastKey = current.Key;
            self.Play(current.Key);
        }

        internal static void Preload(VideoData data)
        {
            var self = Instance;
            if (self == null) return;
            if (DebugLog.Value && data != null && data.Titles != null)
                self.Logger.LogInfo($"Preload: {data.Titles.Count} subtitles");
            self.Stop();
            self._lastKey = null;
        }

        private void Play(string key)
        {
            // Release the previous short tail, then let the current line fade
            // out under the new one for 0.25s instead of cutting it abruptly.
            StopOldTail();
            bool playing = false;
            try
            {
                if (_channel.hasHandle()) _channel.isPlaying(out playing);
            }
            catch { }
            if (playing)
            {
                _oldChannel = _channel;
                _oldSound = _sound;
                _channel.clearHandle();
                _sound.clearHandle();
                try { _oldChannel.setVolume(Volume.Value * 0.20f); } catch { }
            }
            else
            {
                Stop();
            }

            string path = Path.Combine(_voiceDir, key + ".ogg");
            if (!File.Exists(path))
            {
                if (DebugLog.Value) Logger.LogInfo($"No voice file: {key}");
                return;
            }

            try
            {
                FMOD.System system = RuntimeManager.CoreSystem;
                if (system.handle == IntPtr.Zero)
                {
                    Logger.LogWarning("FMOD core system is not initialized");
                    return;
                }

                var mode = MODE.DEFAULT | MODE._2D | MODE.CREATESTREAM;
                var result = system.createSound(path, mode, out _sound);
                if (result != RESULT.OK)
                {
                    Logger.LogWarning($"FMOD createSound failed for {key}: {result}");
                    _sound.clearHandle();
                    return;
                }

                system.getMasterChannelGroup(out var master);
                result = system.playSound(_sound, master, false, out _channel);
                if (result != RESULT.OK)
                {
                    Logger.LogWarning($"FMOD playSound failed for {key}: {result}");
                    _sound.release();
                    _sound.clearHandle();
                    return;
                }

                _channel.setVolume(Volume.Value);
                if (DebugLog.Value)
                {
                    _sound.getLength(out uint lengthMs, TIMEUNIT.MS);
                    Logger.LogInfo($"Play FMOD: {key}, length={lengthMs / 1000f:F2}s");
                }
            }
            catch (Exception e)
            {
                Logger.LogWarning("Play error: " + e);
                Stop();
            }
        }

        private void StopOldTail()
        {
            try
            {
                if (_oldChannel.hasHandle())
                {
                    _oldChannel.stop();
                    _oldChannel.clearHandle();
                }
                if (_oldSound.hasHandle())
                {
                    _oldSound.release();
                    _oldSound.clearHandle();
                }
            }
            catch { }
        }

        private void Stop()
        {
            StopOldTail();
            try
            {
                if (_channel.hasHandle())
                {
                    _channel.stop();
                    _channel.clearHandle();
                }
                if (_sound.hasHandle())
                {
                    _sound.release();
                    _sound.clearHandle();
                }
            }
            catch (Exception e)
            {
                if (DebugLog.Value) Logger.LogWarning("Stop error: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(VideoSubtitleManager), nameof(VideoSubtitleManager.SetTargetTime))]
    internal static class SetTargetTimePatch
    {
        private static void Postfix(VideoSubtitleManager __instance, double targetTime)
        {
            VoiceOverPlugin.OnTime(__instance, targetTime);
        }
    }

    [HarmonyPatch(typeof(VideoSubtitleManager), nameof(VideoSubtitleManager.Setup))]
    internal static class SetupPatch
    {
        private static void Postfix(VideoData data)
        {
            VoiceOverPlugin.Preload(data);
        }
    }

    [HarmonyPatch(typeof(LanguageManager), nameof(LanguageManager.GetDate))]
    internal static class GetDatePatch
    {
        private static bool Prefix(DateTime dt, ref string __result)
        {
            var current = LanguageManager.CurrentLoadedLanguage;
            if (current != null && current.Language == SystemLanguage.Russian)
            {
                __result = dt.ToString("dd.MM.yyyy");
                return false;
            }
            return true;
        }
    }
}
