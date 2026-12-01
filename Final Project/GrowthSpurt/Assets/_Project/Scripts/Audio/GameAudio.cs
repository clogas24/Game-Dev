using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// The game's audio player (created on first use, survives scene loads). Every source it makes is routed to
    /// the AudioMixer: sound effects to SFX, music to Music, so the Settings sliders control everything.
    /// - Play / Play2D: pooled one-shots (3D at a position, or 2D).
    /// - PlayUI: menu sounds that also play while the game is paused.
    /// - CreateLoop: a looping source for an object (fan hum, siren, crate scrape).
    /// - PlayMusic: crossfades between the menu, level and finale tracks (music keeps playing in the pause menu).
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        private const int PoolSize = 24;

        private static GameAudio _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        public static GameAudio Instance
        {
            get
            {
                if (_instance == null && Application.isPlaying) Create();
                return _instance;
            }
        }

        public MusicTrack CurrentMusic { get; private set; } = MusicTrack.None;

        private GSAssets _assets;
        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private readonly float[] _startedAt = new float[PoolSize];
        private AudioSource _ui;
        private readonly AudioSource[] _music = new AudioSource[2];
        private int _musicIndex;
        private Coroutine _fade;
        private int _lastSfxFrame = -1;
        private readonly HashSet<Sfx> _playedThisFrame = new HashSet<Sfx>();

        private static void Create()
        {
            var assets = GSAssets.Instance;
            if (assets == null) return;
            var go = new GameObject("GS_GameAudio");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameAudio>();
            _instance.Init(assets);
        }

        private void Init(GSAssets assets)
        {
            _assets = assets;
            for (int i = 0; i < PoolSize; i++)
            {
                var src = NewSource($"Sfx{i}", _assets.sfxGroup);
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 2f;
                _pool.Add(src);
            }
            _ui = NewSource("UI", _assets.sfxGroup);
            _ui.spatialBlend = 0f;
            _ui.ignoreListenerPause = true;
            for (int i = 0; i < 2; i++)
            {
                _music[i] = NewSource($"Music{i}", _assets.musicGroup);
                _music[i].spatialBlend = 0f;
                _music[i].loop = true;
                _music[i].ignoreListenerPause = true; // keeps playing in the pause menu
                _music[i].priority = 0;
            }
        }

        private AudioSource NewSource(string name, UnityEngine.Audio.AudioMixerGroup group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.outputAudioMixerGroup = group;
            return src;
        }

        // ------------------------------------------------------------------ one-shots

        /// <summary>3D (per the entry's spatial blend) one-shot at a world position.</summary>
        public static void Play(Sfx id, Vector3 position, float volume = 1f, float pitch = 1f) =>
            Instance?.PlayInternal(id, position, volume, pitch, false);

        /// <summary>Non-positional one-shot.</summary>
        public static void Play2D(Sfx id, float volume = 1f, float pitch = 1f) =>
            Instance?.PlayInternal(id, Vector3.zero, volume, pitch, true);

        /// <summary>Menu sound: 2D and audible while paused.</summary>
        public static void PlayUI(Sfx id, float volume = 1f)
        {
            var a = Instance;
            if (a == null) return;
            var e = a._assets.Get(id);
            var clip = Pick(e);
            if (clip == null) return;
            a._ui.pitch = 1f + Random.Range(-e.pitchJitter, e.pitchJitter);
            a._ui.PlayOneShot(clip, e.volume * volume);
        }

        private void PlayInternal(Sfx id, Vector3 position, float volume, float pitch, bool force2D)
        {
            // The same sound twice in one frame (two plates, two footsteps from a blend) just stacks loudness.
            if (Time.frameCount != _lastSfxFrame)
            {
                _lastSfxFrame = Time.frameCount;
                _playedThisFrame.Clear();
            }
            if (!_playedThisFrame.Add(id)) return;

            var e = _assets.Get(id);
            var clip = Pick(e);
            if (clip == null) return;

            int best = 0;
            float oldest = float.MaxValue;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].isPlaying) { best = i; break; }
                if (_startedAt[i] < oldest) { oldest = _startedAt[i]; best = i; }
            }
            var src = _pool[best];
            _startedAt[best] = Time.unscaledTime;
            src.transform.position = position;
            src.spatialBlend = force2D ? 0f : e.spatialBlend;
            src.maxDistance = e.maxDistance;
            src.clip = clip;
            src.volume = Mathf.Clamp01(e.volume * volume);
            src.pitch = pitch * (1f + Random.Range(-e.pitchJitter, e.pitchJitter));
            src.Play();
        }

        private static AudioClip Pick(GSAssets.SfxEntry e)
        {
            if (e == null || e.clips == null || e.clips.Length == 0) return null;
            return e.clips[Random.Range(0, e.clips.Length)];
        }

        // ------------------------------------------------------------------ loops

        /// <summary>A looping source on <paramref name="parent"/>, routed to SFX. Not started.</summary>
        public static AudioSource CreateLoop(AudioClip clip, Transform parent, float volume, float maxDistance = 20f)
        {
            var assets = GSAssets.Instance;
            if (clip == null || assets == null || parent == null) return null;
            var go = new GameObject("Loop_" + clip.name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.volume = volume;
            src.outputAudioMixerGroup = assets.sfxGroup;
            src.spatialBlend = maxDistance > 0f ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f;
            src.maxDistance = Mathf.Max(2f, maxDistance);
            src.dopplerLevel = 0f;
            // start each loop at a random point so several fans don't phase
            src.time = Random.Range(0f, clip.length * 0.9f);
            return src;
        }

        // ------------------------------------------------------------------ music

        public static void PlayMusic(MusicTrack track, float fade = 1.5f) => Instance?.PlayMusicInternal(track, fade);
        public static void StopMusic(float fade = 1f) => Instance?.PlayMusicInternal(MusicTrack.None, fade);

        private void PlayMusicInternal(MusicTrack track, float fade)
        {
            if (track == CurrentMusic) return;
            CurrentMusic = track;
            AudioClip clip = track switch
            {
                MusicTrack.Menu => _assets.musicMenu,
                MusicTrack.Level => _assets.musicLevel,
                MusicTrack.Finale => _assets.musicFinale,
                _ => null,
            };
            var from = _music[_musicIndex];
            AudioSource to = null;
            if (clip != null)
            {
                _musicIndex = 1 - _musicIndex;
                to = _music[_musicIndex];
                to.clip = clip;
                to.volume = 0f;
                to.Play();
            }
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Crossfade(from, to, fade));
        }

        private IEnumerator Crossfade(AudioSource from, AudioSource to, float seconds)
        {
            float target = _assets.musicVolume;
            float fromStart = from != null ? from.volume : 0f;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = t / seconds;
                if (from != null && from != to) from.volume = fromStart * (1f - k);
                if (to != null) to.volume = target * k;
                yield return null;
            }
            if (from != null && from != to)
            {
                from.volume = 0f;
                from.Stop();
            }
            if (to != null) to.volume = target;
            _fade = null;
        }

        // ------------------------------------------------------------------ housekeeping

        private void LateUpdate()
        {
            // Starter Assets' ThirdPersonController plays its landing sound with AudioSource.PlayClipAtPoint (we set its
            // volume to 0; PlayerAudio plays our own). Route those temporary sources to SFX too, so nothing bypasses the mixer.
            if (!PlayerAudio.StarterOneShotPending) return;
            PlayerAudio.StarterOneShotPending = false;
            foreach (var src in FindObjectsByType<AudioSource>())
                if (src.outputAudioMixerGroup == null && src.gameObject.name == "One shot audio")
                    src.outputAudioMixerGroup = _assets.sfxGroup;
        }
    }
}
