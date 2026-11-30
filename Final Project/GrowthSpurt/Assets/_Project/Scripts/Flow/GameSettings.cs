using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;

namespace GrowthSpurt
{
    /// <summary>
    /// Settings menu values. These (and ONLY these) are saved in PlayerPrefs under "GS.Settings.*". Nothing about
    /// runs (times, deaths, completion) is ever saved.
    /// Volumes go to the AudioMixer in Resources (exposed MasterVolume / MusicVolume / SFXVolume); mouse
    /// sensitivity and invert Y become processors on the player's Look action; fullscreen sets Screen.fullScreenMode.
    /// </summary>
    public static class GameSettings
    {
        public const string MixerResource = "GS_AudioMixer";
        public const string MasterParam = "MasterVolume";
        public const string MusicParam = "MusicVolume";
        public const string SfxParam = "SFXVolume";

        public const string KeyPrefix = "GS.Settings.";
        private const string KMaster = KeyPrefix + "Master";
        private const string KMusic = KeyPrefix + "Music";
        private const string KSfx = KeyPrefix + "SFX";
        private const string KSensitivity = KeyPrefix + "LookSensitivity";
        private const string KInvertY = KeyPrefix + "InvertY";
        private const string KFullscreen = KeyPrefix + "Fullscreen";

        public static readonly string[] AllKeys = { KMaster, KMusic, KSfx, KSensitivity, KInvertY, KFullscreen };

        public const float MinSensitivity = 0.25f;
        public const float MaxSensitivity = 3f;

        public static float MasterVolume { get; private set; } = 1f;
        public static float MusicVolume { get; private set; } = 0.8f;
        public static float SfxVolume { get; private set; } = 0.8f;
        public static float LookSensitivity { get; private set; } = 1f;
        public static bool InvertY { get; private set; }
        public static bool Fullscreen { get; private set; } = true;

        /// <summary>Raised after any value changes (the player's look settings listen to this).</summary>
        public static event Action Changed;

        private static bool _loaded;
        private static AudioMixer _mixer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _mixer = null;
            Changed = null;
        }

        public static AudioMixer Mixer
        {
            get
            {
                if (_mixer == null) _mixer = Resources.Load<AudioMixer>(MixerResource);
                return _mixer;
            }
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            MasterVolume = PlayerPrefs.GetFloat(KMaster, 1f);
            MusicVolume = PlayerPrefs.GetFloat(KMusic, 0.8f);
            SfxVolume = PlayerPrefs.GetFloat(KSfx, 0.8f);
            LookSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KSensitivity, 1f), MinSensitivity, MaxSensitivity);
            InvertY = PlayerPrefs.GetInt(KInvertY, 0) == 1;
            Fullscreen = PlayerPrefs.GetInt(KFullscreen, Screen.fullScreen ? 1 : 0) == 1;
        }

        /// <summary>Push the saved values to the mixer and the screen. Called by each scene's flow controller in Start.</summary>
        public static void ApplyAll()
        {
            EnsureLoaded();
            ApplyVolumes();
            ApplyFullscreen();
        }

        public static void SetMaster(float v) { MasterVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KMaster, MasterVolume); ApplyVolumes(); Save(); }
        public static void SetMusic(float v) { MusicVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KMusic, MusicVolume); ApplyVolumes(); Save(); }
        public static void SetSfx(float v) { SfxVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KSfx, SfxVolume); ApplyVolumes(); Save(); }

        public static void SetLookSensitivity(float v)
        {
            LookSensitivity = Mathf.Clamp(v, MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(KSensitivity, LookSensitivity);
            Save();
        }

        public static void SetInvertY(bool on)
        {
            InvertY = on;
            PlayerPrefs.SetInt(KInvertY, on ? 1 : 0);
            Save();
        }

        public static void SetFullscreen(bool on)
        {
            Fullscreen = on;
            PlayerPrefs.SetInt(KFullscreen, on ? 1 : 0);
            ApplyFullscreen();
            Save();
        }

        private static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>0..1 slider value to decibels (0 => -80 dB, silent).</summary>
        public static float ToDecibels(float linear) => linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;

        private static void ApplyVolumes()
        {
            var m = Mixer;
            if (m == null) return;
            m.SetFloat(MasterParam, ToDecibels(MasterVolume));
            m.SetFloat(MusicParam, ToDecibels(MusicVolume));
            m.SetFloat(SfxParam, ToDecibels(SfxVolume));
        }

        private static void ApplyFullscreen()
        {
            if (Application.isEditor) return; // the Game view can't go fullscreen; the saved value still applies in builds
            var mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
        }

        /// <summary>
        /// Mouse sensitivity and invert Y as an extra ScaleVector2 processor on every Look binding (after the
        /// bindings' own processors), so the Starter Assets scripts don't need changing.
        /// </summary>
        public static void ApplyLook(PlayerInput playerInput)
        {
            EnsureLoaded();
            if (playerInput == null || playerInput.actions == null) return;
            var look = playerInput.actions.FindAction("Look");
            if (look == null) return;
            var inv = CultureInfo.InvariantCulture;
            string extra = $"ScaleVector2(x={LookSensitivity.ToString("0.###", inv)},y={(InvertY ? -LookSensitivity : LookSensitivity).ToString("0.###", inv)})";
            for (int i = 0; i < look.bindings.Count; i++)
            {
                var b = look.bindings[i];
                if (b.isComposite) continue;
                string baseProcessors = b.processors ?? "";
                look.ApplyBindingOverride(i, new InputBinding
                {
                    overrideProcessors = string.IsNullOrEmpty(baseProcessors) ? extra : baseProcessors + "," + extra,
                });
            }
        }
    }
}
