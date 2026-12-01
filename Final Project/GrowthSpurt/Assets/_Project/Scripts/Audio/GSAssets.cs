using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;

namespace GrowthSpurt
{
    /// <summary>Every one-shot sound effect in the game.</summary>
    public enum Sfx
    {
        Footstep, Land, LandHeavy, Slam,
        Grow, Shrink, GrowBlocked,
        FloorSmash, WallSmash, GlassShatter,
        DoorOpen, DoorClose, PlatePress, PlateRelease, Tick,
        WindWarning, WindGust, UpdraftEnter,
        SeesawThunk, CrateLand, Checkpoint, Respawn, Victory,
        UIHover, UIClick,
    }

    public enum MusicTrack { None, Menu, Level, Finale }

    /// <summary>
    /// Runtime registry of the game's audio, fonts and shared materials (Resources/GS_Assets, filled in by
    /// Tools > Growth Spurt > S4). Runtime code reaches assets through this instead of scene references, so the
    /// level scene doesn't need editing for every new sound.
    /// </summary>
    [CreateAssetMenu(fileName = "GS_Assets", menuName = "Growth Spurt/Assets Registry")]
    public class GSAssets : ScriptableObject
    {
        public const string ResourceName = "GS_Assets";

        [Serializable]
        public class SfxEntry
        {
            public Sfx id;
            public AudioClip[] clips = new AudioClip[0];
            [Range(0f, 1f)] public float volume = 0.8f;
            [Tooltip("Random pitch variation (+/-).")]
            [Range(0f, 0.3f)] public float pitchJitter = 0.05f;
            [Tooltip("0 = 2D (UI, stingers), 1 = fully 3D.")]
            [Range(0f, 1f)] public float spatialBlend = 1f;
            [Min(1f)] public float maxDistance = 40f;
        }

        [Header("Mixer groups (GS_AudioMixer)")]
        public AudioMixerGroup sfxGroup;
        public AudioMixerGroup musicGroup;

        [Header("Sound effects")]
        public List<SfxEntry> sfx = new List<SfxEntry>();

        [Header("Loops")]
        public AudioClip fanHum;
        public AudioClip alarmSiren;
        public AudioClip crateScrape;

        [Header("Music")]
        public AudioClip musicMenu;
        public AudioClip musicLevel;
        public AudioClip musicFinale;
        [Range(0f, 1f)] public float musicVolume = 0.5f;

        [Header("Look")]
        public Material particleMaterial;
        public TMP_FontAsset font;
        public TMP_FontAsset fontNarrow;
        [Tooltip("Materials whose textures tile in world space (walls, floors, steel). Generated boxes using them get world-scaled UVs.")]
        public Material[] tiledMaterials = new Material[0];
        [Min(0.25f)] public float tileSize = 2f;

        private static GSAssets _instance;
        private static bool _looked;
        private Dictionary<Sfx, SfxEntry> _map;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _looked = false;
        }

        public static GSAssets Instance
        {
            get
            {
                if (_instance == null && !_looked)
                {
                    _looked = true;
                    _instance = Resources.Load<GSAssets>(ResourceName);
                }
                return _instance;
            }
        }

        /// <summary>Editor: forget the cached lookup (after the S4 builder creates or changes the asset).</summary>
        public static void ClearCache()
        {
            _instance = null;
            _looked = false;
        }

        public SfxEntry Get(Sfx id)
        {
            if (_map == null)
            {
                _map = new Dictionary<Sfx, SfxEntry>();
                foreach (var e in sfx)
                    if (e != null) _map[e.id] = e;
            }
            return _map.TryGetValue(id, out var entry) ? entry : null;
        }

        public bool IsTiled(Material m)
        {
            if (m == null || tiledMaterials == null) return false;
            foreach (var t in tiledMaterials)
                if (t == m) return true;
            return false;
        }

        private void OnValidate() => _map = null;
    }
}
