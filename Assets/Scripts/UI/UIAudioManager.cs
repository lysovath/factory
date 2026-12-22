using UnityEngine;

namespace Factory.UI
{
    public enum UISfxType { Click, Place, Rotate, Delete, Coin, Error, OpenModal }

    // Plays the looping chill techno BGM and UI/factory SFX loaded from Assets/Resources/UI/Audio/.
    public class UIAudioManager : MonoBehaviour
    {
        public static UIAudioManager Instance { get; private set; }

        private AudioSource _bgmSource;
        private AudioSource _sfxSource;
        private AudioClip[] _sfxClips;

        private float _masterVol = 0.85f;
        private float _bgmVol = 0.70f;
        private float _sfxVol = 0.80f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.loop = true;
            _bgmSource.playOnAwake = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;

            _bgmSource.clip = Resources.Load<AudioClip>("UI/Audio/bgm");
            _sfxClips = new[]
            {
                Resources.Load<AudioClip>("UI/Audio/sfx_click"),
                Resources.Load<AudioClip>("UI/Audio/sfx_place"),
                Resources.Load<AudioClip>("UI/Audio/sfx_rotate"),
                Resources.Load<AudioClip>("UI/Audio/sfx_delete"),
                Resources.Load<AudioClip>("UI/Audio/sfx_coin"),
                Resources.Load<AudioClip>("UI/Audio/sfx_error"),
                Resources.Load<AudioClip>("UI/Audio/sfx_open")
            };

            _masterVol = Mathf.Clamp01(PlayerPrefs.GetFloat("UI_VolMaster", 85f) / 100f);
            _bgmVol    = Mathf.Clamp01(PlayerPrefs.GetFloat("UI_VolBgm", 70f) / 100f);
            _sfxVol    = Mathf.Clamp01(PlayerPrefs.GetFloat("UI_VolSfx", 80f) / 100f);
            ApplyVolumes();
        }

        private void Start()
        {
            if (_bgmSource.clip != null) _bgmSource.Play();
        }

        private void OnEnable()
        {
            UIEvents.OnAudioSettingsChanged += OnVolumeChanged;
            UIEvents.OnBuildingPlaced += OnBuildingPlaced;
            UIEvents.OnBuildingDeleted += OnBuildingDeleted;
            UIEvents.OnRotateRequested += OnRotate;
        }

        private void OnDisable()
        {
            UIEvents.OnAudioSettingsChanged -= OnVolumeChanged;
            UIEvents.OnBuildingPlaced -= OnBuildingPlaced;
            UIEvents.OnBuildingDeleted -= OnBuildingDeleted;
            UIEvents.OnRotateRequested -= OnRotate;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void PlaySfx(UISfxType type, float pitchJitter = 0.04f)
        {
            if (_sfxSource == null || _sfxClips == null) return;
            float vol = Mathf.Clamp01(_sfxVol * _masterVol);
            if (vol <= 0.001f) return;

            AudioClip clip = _sfxClips[(int)type];
            if (clip == null) return;

            _sfxSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _sfxSource.PlayOneShot(clip, vol);
        }

        private void OnVolumeChanged(float master, float bgm, float sfx)
        {
            _masterVol = Mathf.Clamp01(master);
            _bgmVol = Mathf.Clamp01(bgm);
            _sfxVol = Mathf.Clamp01(sfx);
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            if (_bgmSource != null)
                _bgmSource.volume = Mathf.Clamp01(_bgmVol * _masterVol) * 0.42f;
        }

        private void OnBuildingPlaced(Building _, Vector2Int __, BuildingDefinition ___) => PlaySfx(UISfxType.Place, 0.06f);
        private void OnBuildingDeleted(Vector2Int _, long refund) => PlaySfx(refund > 0 ? UISfxType.Coin : UISfxType.Delete);
        private void OnRotate(int _) => PlaySfx(UISfxType.Rotate, 0.05f);
    }
}
