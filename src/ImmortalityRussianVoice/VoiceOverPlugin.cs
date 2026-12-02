using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace ImmortalityRussianVoice
{
    [BepInPlugin(Guid, "IMMORTALITY Russian Voice Over", "1.0.0")]
    public class VoiceOverPlugin : BaseUnityPlugin
    {
        public const string Guid = "ru.funnyrain.immortality.voice";

        internal static VoiceOverPlugin Instance;

        private AudioSource _audio;
        private Harmony _harmony;
        private string _voiceDir;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly HashSet<string> _loading = new HashSet<string>();
        private string _lastKey;
        private System.Reflection.FieldInfo _dataField;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> Volume;
        internal static ConfigEntry<KeyboardShortcut> ToggleKey;
        internal static ConfigEntry<bool> DebugLog;

        private void Awake()
        {
            Instance = this;

            Enabled = Config.Bind("General", "Enabled", true, "Включить русскую озвучку.");
            Volume = Config.Bind("General", "Volume", 1.0f, new ConfigDescription("Громкость озвучки (0-1).", new AcceptableValueRange<float>(0f, 1f)));
            ToggleKey = Config.Bind("General", "ToggleKey", new KeyboardShortcut(KeyCode.F8), "Клавиша включения/выключения озвучки.");
            DebugLog = Config.Bind("General", "DebugLog", false, "Писать в лог, какая реплика озвучивается (для диагностики).");

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.loop = false;
            _audio.spatialBlend = 0f;
            _audio.volume = Volume.Value;

            _voiceDir = Path.Combine(Paths.PluginPath, "ImmortalityRussianVoice", "voice");
            _dataField = AccessTools.Field(typeof(VideoSubtitleManager), "_data");

            _harmony = new Harmony(Guid);
            _harmony.PatchAll(typeof(VoiceOverPlugin).Assembly);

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
            Logger.LogInfo($"Russian voice over loaded. Voice files: {count}. Dir: {_voiceDir}");
        }

        private void Update()
        {
            if (ToggleKey.Value.IsDown())
            {
                Enabled.Value = !Enabled.Value;
                if (!Enabled.Value) Stop();
                Logger.LogInfo("Russian voice over: " + (Enabled.Value ? "ON" : "OFF"));
            }
            if (_audio != null)
                _audio.volume = Volume.Value;
        }

        private void OnDestroy()
        {
            if (_harmony != null) _harmony.UnpatchSelf();
        }

        internal static void OnTime(VideoSubtitleManager manager, double time)
        {
            var self = Instance;
            if (self == null) return;
            if (!Enabled.Value) { self.Stop(); return; }

            VideoData data;
            try { data = self._dataField != null ? (VideoData)self._dataField.GetValue(manager) : null; }
            catch { return; }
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
            if (self == null || data == null || data.Titles == null) return;
            self.Stop();
            self._lastKey = null;
            self._clips.Clear();
            self._loading.Clear();
            foreach (var s in data.Titles)
            {
                if (s == null || string.IsNullOrEmpty(s.Key)) continue;
                if (!self._clips.ContainsKey(s.Key) && !self._loading.Contains(s.Key))
                    self.StartCoroutine(self.LoadClip(s.Key));
            }
        }

        private void Play(string key)
        {
            Stop();
            if (DebugLog.Value) Logger.LogInfo("Play: " + key);
            AudioClip clip;
            if (_clips.TryGetValue(key, out clip) && clip != null)
            {
                _audio.clip = clip;
                _audio.Play();
                return;
            }
            if (!_loading.Contains(key) && File.Exists(Path.Combine(_voiceDir, key + ".ogg")))
                StartCoroutine(LoadClip(key));
        }

        private IEnumerator LoadClip(string key)
        {
            if (_loading.Contains(key)) yield break;
            _loading.Add(key);

            string path = Path.Combine(_voiceDir, key + ".ogg");
            if (!File.Exists(path))
            {
                _loading.Remove(key);
                yield break;
            }

            var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS);
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip != null)
                {
                    clip.name = key;
                    _clips[key] = clip;
                    if (_lastKey == key)
                    {
                        _audio.clip = clip;
                        _audio.Play();
                    }
                }
            }
            else
            {
                Logger.LogWarning($"Failed to load voice {key}: {req.error}");
            }

            req.Dispose();
            _loading.Remove(key);

            if (_clips.Count > 200)
            {
                // Keep memory bounded. The current video is normally < 100 lines.
                var keep = new Dictionary<string, AudioClip>();
                if (_lastKey != null && _clips.TryGetValue(_lastKey, out var current))
                    keep[_lastKey] = current;
                _clips.Clear();
                foreach (var kv in keep) _clips[kv.Key] = kv.Value;
            }
        }

        private void Stop()
        {
            if (_audio == null) return;
            _audio.Stop();
            _audio.clip = null;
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
}
