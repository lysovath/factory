using System;
using UnityEngine;

namespace Factory.UI
{
    public enum UISfxType
    {
        Click,
        Place,
        Rotate,
        Delete,
        Coin,
        Error,
        OpenModal
    }

    /// <summary>
    /// Phase 3 Audio Manager — delivers a peaceful, chill relaxing techno BGM loop
    /// and crisp tactile factory/UI SFX wired live to Settings sliders and the HUD Mute toggle.
    /// Automatically loads custom clips from Assets/Resources/UI/Audio/ if present, otherwise
    /// synthesizes clean, warm procedural audio clips at startup (zero copyright / zero binary bloat).
    /// </summary>
    public class UIAudioManager : MonoBehaviour
    {
        public static UIAudioManager Instance { get; private set; }

        private const int SampleRate = 22050;

        private AudioSource _bgmSource;
        private AudioSource _sfxSource;

        private AudioClip _bgmClip;
        private AudioClip _sfxClick;
        private AudioClip _sfxPlace;
        private AudioClip _sfxRotate;
        private AudioClip _sfxDelete;
        private AudioClip _sfxCoin;
        private AudioClip _sfxError;
        private AudioClip _sfxOpen;

        private float _masterVol = 0.85f;
        private float _bgmVol = 0.70f;
        private float _sfxVol = 0.80f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.loop = true;
            _bgmSource.playOnAwake = false;
            _bgmSource.spatialBlend = 0f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            LoadOrSynthesizeClips();
            ReadSavedVolumes();
            ApplyVolumes();
        }

        private void OnEnable()
        {
            UIEvents.OnAudioSettingsChanged += HandleAudioSettingsChanged;
            UIEvents.OnBuildingPlaced += HandleBuildingPlaced;
            UIEvents.OnBuildingDeleted += HandleBuildingDeleted;
            UIEvents.OnRotateRequested += HandleRotate;
        }

        private void OnDisable()
        {
            UIEvents.OnAudioSettingsChanged -= HandleAudioSettingsChanged;
            UIEvents.OnBuildingPlaced -= HandleBuildingPlaced;
            UIEvents.OnBuildingDeleted -= HandleBuildingDeleted;
            UIEvents.OnRotateRequested -= HandleRotate;
        }

        private void Start()
        {
            if (_bgmClip != null && !_bgmSource.isPlaying)
            {
                _bgmSource.clip = _bgmClip;
                _bgmSource.Play();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void PlaySfx(UISfxType type, float pitchJitter = 0.04f)
        {
            if (_sfxSource == null || _sfxVol <= 0.001f || _masterVol <= 0.001f) return;

            AudioClip clip = type switch
            {
                UISfxType.Click => _sfxClick,
                UISfxType.Place => _sfxPlace,
                UISfxType.Rotate => _sfxRotate,
                UISfxType.Delete => _sfxDelete,
                UISfxType.Coin => _sfxCoin,
                UISfxType.Error => _sfxError,
                UISfxType.OpenModal => _sfxOpen,
                _ => _sfxClick
            };

            if (clip == null) return;
            _sfxSource.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(_sfxVol * _masterVol));
        }

        private void HandleAudioSettingsChanged(float master, float bgm, float sfx)
        {
            _masterVol = Mathf.Clamp01(master);
            _bgmVol = Mathf.Clamp01(bgm);
            _sfxVol = Mathf.Clamp01(sfx);
            ApplyVolumes();
        }

        private void HandleBuildingPlaced(Building _, Vector2Int __, BuildingDefinition ___) => PlaySfx(UISfxType.Place, 0.06f);
        private void HandleBuildingDeleted(Vector2Int _, long refund) => PlaySfx(refund > 0 ? UISfxType.Coin : UISfxType.Delete, 0.04f);
        private void HandleRotate(int _) => PlaySfx(UISfxType.Rotate, 0.05f);

        private void ReadSavedVolumes()
        {
            _masterVol = Mathf.Clamp01(PlayerPrefs.GetFloat("UI_VolMaster", 85f) / 100f);
            _bgmVol = Mathf.Clamp01(PlayerPrefs.GetFloat("UI_VolBgm", 70f) / 100f);
            _sfxVol = Mathf.Clamp01(PlayerPrefs.GetFloat("UI_VolSfx", 80f) / 100f);
        }

        private void ApplyVolumes()
        {
            // Keep BGM gentle & relaxing so SFX stay crisp on top
            if (_bgmSource != null)
                _bgmSource.volume = Mathf.Clamp01(_bgmVol * _masterVol) * 0.42f;
        }

        private void LoadOrSynthesizeClips()
        {
            _bgmClip   = Resources.Load<AudioClip>("UI/Audio/bgm")       ?? SynthesizeChillTechnoBgm();
            _sfxClick  = Resources.Load<AudioClip>("UI/Audio/sfx_click") ?? SynthesizeWoodClick();
            _sfxPlace  = Resources.Load<AudioClip>("UI/Audio/sfx_place") ?? SynthesizeBuildThud();
            _sfxRotate = Resources.Load<AudioClip>("UI/Audio/sfx_rotate")?? SynthesizeRatchetTick();
            _sfxDelete = Resources.Load<AudioClip>("UI/Audio/sfx_delete")?? SynthesizeDemolish();
            _sfxCoin   = Resources.Load<AudioClip>("UI/Audio/sfx_coin")  ?? SynthesizeRielChime();
            _sfxError  = Resources.Load<AudioClip>("UI/Audio/sfx_error") ?? SynthesizeErrorBump();
            _sfxOpen   = Resources.Load<AudioClip>("UI/Audio/sfx_open")  ?? SynthesizeOpenPlaque();
        }

        // ==================== CHILL AMBIENT TECHNO BGM SYNTH (10-SECOND SEAMLESS LOOP) ====================
        // 4 bars @ 96 BPM (16 beats = 10.0s exact seamless loop):
        // Warm soft analog pad chords (Am7 -> Fmaj7 -> Cmaj7 -> G6) + mellow muted sub pulse + gentle pentatonic plucks.
        private static AudioClip SynthesizeChillTechnoBgm()
        {
            const float bpm = 96f;
            const float beatDur = 60f / bpm; // 0.625s
            const int totalBeats = 16;       // 4 bars
            float totalDur = beatDur * totalBeats; // 10.0s exact
            int sampleCount = Mathf.RoundToInt(totalDur * SampleRate);
            float[] data = new float[sampleCount];

            // Chord roots & triads/7ths (Hz) per bar (A minor / C major peaceful chill vibe)
            float[][] chords =
            {
                new[] { 110.00f, 220.00f, 261.63f, 329.63f, 392.00f }, // Am7
                new[] { 87.31f,  174.61f, 220.00f, 261.63f, 329.63f }, // Fmaj7
                new[] { 130.81f, 261.63f, 329.63f, 392.00f, 493.88f }, // Cmaj7
                new[] { 98.00f,  196.00f, 246.94f, 293.66f, 329.63f }  // G6
            };

            // Gentle relaxing pentatonic arpeggio pattern (16 eighth-note steps per bar = 32 steps / 2)
            float[] arpNotes =
            {
                523.25f, 659.25f, 783.99f, 659.25f, 587.33f, 523.25f, 440.00f, 523.25f,
                440.00f, 523.25f, 659.25f, 523.25f, 587.33f, 659.25f, 783.99f, 659.25f,
                523.25f, 587.33f, 659.25f, 783.99f, 659.25f, 587.33f, 523.25f, 392.00f,
                440.00f, 493.88f, 587.33f, 659.25f, 587.33f, 493.88f, 440.00f, 392.00f
            };

            float stepDur = beatDur * 0.5f; // 8th note (0.3125s)
            float prevLp = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float beatPos = t / beatDur;
                int barIdx = Mathf.Clamp((int)(beatPos / 4f), 0, 3);
                float barFrac = (beatPos % 4f) / 4f;

                // 1. Warm ambient pad (smooth fade at bar boundaries for zero clicks)
                float padEnv = Mathf.Sin(Mathf.Clamp01(barFrac) * Mathf.PI);
                padEnv = 0.35f + 0.65f * Mathf.Pow(padEnv, 0.45f);
                float pad = 0f;
                float[] chord = chords[barIdx];
                for (int c = 1; c < chord.Length; c++)
                {
                    float freq = chord[c];
                    float w = 2f * Mathf.PI * freq * t;
                    // Soft sine + subtle warm 2nd harmonic
                    pad += (Mathf.Sin(w) + 0.15f * Mathf.Sin(2f * w)) * 0.085f;
                }
                pad *= padEnv;

                // 2. Soft chill techno 4-on-the-floor muted kick + warm sub-bass pulse
                float beatFrac = beatPos - Mathf.Floor(beatPos);
                float kickEnv = Mathf.Exp(-beatFrac * 11f);
                float kickFreq = 46f + 68f * Mathf.Exp(-beatFrac * 26f);
                float kick = Mathf.Sin(2f * Mathf.PI * kickFreq * (beatFrac * beatDur)) * kickEnv * 0.24f;

                // Off-beat subtle sub-bass swell
                float subEnv = Mathf.Sin(beatFrac * Mathf.PI);
                float sub = Mathf.Sin(2f * Mathf.PI * chord[0] * t) * subEnv * 0.16f;

                // 3. Delicate chill rhodes-like pentatonic pluck on 8th notes
                int stepIdx = Mathf.Clamp((int)(t / stepDur), 0, arpNotes.Length - 1);
                float stepTime = t - stepIdx * stepDur;
                bool rest = (stepIdx % 4 == 3) && (stepIdx % 8 != 7);
                float arp = 0f;
                if (!rest)
                {
                    float arpFreq = arpNotes[stepIdx];
                    float arpEnv = Mathf.Min(1f, stepTime / 0.012f) * Mathf.Exp(-stepTime * 6.5f);
                    float aw = 2f * Mathf.PI * arpFreq * stepTime;
                    arp = (Mathf.Sin(aw) + 0.22f * Mathf.Sin(2f * aw) * Mathf.Exp(-stepTime * 12f)) * arpEnv * 0.13f;
                }

                // 4. Tiny soft brushed shaker tick on off-beats
                float hat = 0f;
                if (beatFrac > 0.48f && beatFrac < 0.58f)
                {
                    float ht = (beatFrac - 0.48f) * beatDur;
                    float noise = HashNoise(i);
                    hat = noise * Mathf.Exp(-ht * 55f) * 0.03f;
                }

                float mix = pad + kick + sub + arp + hat;
                // Gentle 1-pole low-pass warmth filter
                prevLp = prevLp + 0.38f * (mix - prevLp);

                // Seamless loop edge micro-fade (5ms)
                float edge = 1f;
                int fadeSamples = 110;
                if (i < fadeSamples) edge = i / (float)fadeSamples;
                else if (i > sampleCount - fadeSamples) edge = (sampleCount - i) / (float)fadeSamples;

                data[i] = Mathf.Clamp(prevLp * edge, -0.85f, 0.85f);
            }

            AudioClip clip = AudioClip.Create("ProceduralChillTechnoBGM", sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ==================== TACTILE PIXEL-CRAFT SFX SYNTH ====================

        private static AudioClip SynthesizeWoodClick()
        {
            int n = Mathf.RoundToInt(0.055f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 68f);
                float tone = Mathf.Sin(2f * Mathf.PI * (640f - t * 2400f) * t);
                d[i] = (tone * 0.45f + HashNoise(i) * 0.08f) * env;
            }
            return MakeClip("SfxClick", d);
        }

        private static AudioClip SynthesizeOpenPlaque()
        {
            int n = Mathf.RoundToInt(0.11f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t * 28f);
                float f = 360f + t * 900f;
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.35f;
            }
            return MakeClip("SfxOpen", d);
        }

        private static AudioClip SynthesizeBuildThud()
        {
            int n = Mathf.RoundToInt(0.16f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float lowEnv = Mathf.Exp(-t * 24f);
                float low = Mathf.Sin(2f * Mathf.PI * (145f * Mathf.Exp(-t * 14f) + 58f) * t) * lowEnv * 0.65f;
                float clinkEnv = t > 0.018f ? Mathf.Exp(-(t - 0.018f) * 42f) : 0f;
                float clink = Mathf.Sin(2f * Mathf.PI * 520f * t) * clinkEnv * 0.25f;
                float grit = HashNoise(i) * Mathf.Exp(-t * 50f) * 0.14f;
                d[i] = Mathf.Clamp(low + clink + grit, -0.9f, 0.9f);
            }
            return MakeClip("SfxPlace", d);
        }

        private static AudioClip SynthesizeRatchetTick()
        {
            int n = Mathf.RoundToInt(0.075f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 52f);
                float f = 820f + 220f * Mathf.Sin(t * 90f);
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.34f;
            }
            return MakeClip("SfxRotate", d);
        }

        private static AudioClip SynthesizeDemolish()
        {
            int n = Mathf.RoundToInt(0.20f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 16f);
                float drop = Mathf.Sin(2f * Mathf.PI * (210f - t * 650f) * t) * 0.4f;
                float crunch = HashNoise(i) * Mathf.Exp(-t * 22f) * 0.35f;
                d[i] = Mathf.Clamp((drop + crunch) * env, -0.85f, 0.85f);
            }
            return MakeClip("SfxDelete", d);
        }

        private static AudioClip SynthesizeRielChime()
        {
            int n = Mathf.RoundToInt(0.32f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float n1 = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 14f) * 0.32f;
                float t2 = Mathf.Max(0f, t - 0.065f);
                float n2 = t >= 0.065f
                    ? (Mathf.Sin(2f * Mathf.PI * 1318.5f * t2) + 0.25f * Mathf.Sin(2f * Mathf.PI * 2637f * t2)) * Mathf.Exp(-t2 * 10f) * 0.34f
                    : 0f;
                d[i] = Mathf.Clamp(n1 + n2, -0.85f, 0.85f);
            }
            return MakeClip("SfxCoin", d);
        }

        private static AudioClip SynthesizeErrorBump()
        {
            int n = Mathf.RoundToInt(0.14f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 22f);
                float f = 180f - t * 260f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t)) * env * 0.4f;
            }
            return MakeClip("SfxError", d);
        }

        private static AudioClip MakeClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float HashNoise(int n)
        {
            unchecked
            {
                uint x = (uint)(n * 747796405 + 2891336453);
                x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return ((x & 0xFFFFu) / 32767.5f) - 1f;
            }
        }
    }
}
