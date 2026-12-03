using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Serializable]
    public struct SceneBgmItem
    {
        public string sceneName;
        public AudioClip bgmClip;
        public bool loop;
    }

    private const string BGM_VOLUME_KEY = "BGMVolume";
    private const string SFX_VOLUME_KEY = "SFXVolume";

    [Header("오디오 소스")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("씬별 BGM 목록 (선택)")]
    [SerializeField] private List<SceneBgmItem> sceneBgmList = new List<SceneBgmItem>();

    [Header("기본 BGM 및 효과음")]
    [SerializeField] private AudioClip defaultBgmClip;
    [SerializeField] private AudioClip bossHitClip;
    [SerializeField] private AudioClip gameOverClip;

    [Header("설정 UI 슬라이더 (선택)")]
    [SerializeField] private Slider bgmSlider;
    [SerializeField] private Slider sfxSlider;

    private float bgmVolume = 0.7f;
    private float sfxVolume = 0.8f;

    private void Awake()
    {
        Instance = this;

        EnsureAudioSources();
        LoadVolumes();
        ApplyVolumes();
    }

    private void Start()
    {
        BindSliders(bgmSlider, sfxSlider);

        string currentScene = SceneManager.GetActiveScene().name;
        if (!TryPlaySceneBgmFromList(currentScene) && defaultBgmClip != null)
        {
            PlayBGM(defaultBgmClip, true, forceRestart: true);
        }
    }

    private bool TryPlaySceneBgmFromList(string sceneName)
    {
        string targetScene = (sceneName ?? "").Trim();
        for (int i = 0; i < sceneBgmList.Count; i++)
        {
            SceneBgmItem item = sceneBgmList[i];
            if (!string.IsNullOrEmpty(item.sceneName) &&
                string.Equals(item.sceneName.Trim(), targetScene, StringComparison.OrdinalIgnoreCase))
            {
                if (item.bgmClip != null)
                {
                    PlayBGM(item.bgmClip, item.loop, forceRestart: true);
                }
                return true;
            }
        }
        return false;
    }

    private void EnsureAudioSources()
    {
        if (bgmSource == null)
        {
            GameObject bgmObj = new GameObject("BGM_Source");
            bgmObj.transform.SetParent(transform);
            bgmSource = bgmObj.AddComponent<AudioSource>();
            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
        }

        if (sfxSource == null)
        {
            GameObject sfxObj = new GameObject("SFX_Source");
            sfxObj.transform.SetParent(transform);
            sfxSource = sfxObj.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
        }
    }

    private void LoadVolumes()
    {
        bgmVolume = PlayerPrefs.GetFloat(BGM_VOLUME_KEY, 0.7f);
        sfxVolume = PlayerPrefs.GetFloat(SFX_VOLUME_KEY, 0.8f);
    }

    private void ApplyVolumes()
    {
        if (bgmSource != null)
        {
            bgmSource.volume = bgmVolume;
        }

        if (sfxSource != null)
        {
            sfxSource.volume = sfxVolume;
        }
    }

    public void BindSliders(Slider newBgmSlider, Slider newSfxSlider)
    {
        if (bgmSlider != null)
        {
            bgmSlider.onValueChanged.RemoveListener(SetBGMVolume);
        }
        if (sfxSlider != null)
        {
            sfxSlider.onValueChanged.RemoveListener(SetSFXVolume);
        }

        bgmSlider = newBgmSlider;
        sfxSlider = newSfxSlider;

        if (bgmSlider != null)
        {
            bgmSlider.SetValueWithoutNotify(bgmVolume);
            bgmSlider.onValueChanged.AddListener(SetBGMVolume);
        }

        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(sfxVolume);
            sfxSlider.onValueChanged.AddListener(SetSFXVolume);
        }
    }

    public void SetBGMVolume(float volume)
    {
        bgmVolume = Mathf.Clamp01(volume);
        if (bgmSource != null)
        {
            bgmSource.volume = bgmVolume;
        }
        PlayerPrefs.SetFloat(BGM_VOLUME_KEY, bgmVolume);
        PlayerPrefs.Save();
    }

    public void SetSFXVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        if (sfxSource != null)
        {
            sfxSource.volume = sfxVolume;
        }
        PlayerPrefs.SetFloat(SFX_VOLUME_KEY, sfxVolume);
        PlayerPrefs.Save();
    }

    public void PlayBGM(AudioClip clip, bool loop = true, bool forceRestart = false)
    {
        if (bgmSource == null || clip == null) return;

        bgmSource.Stop();
        bgmSource.clip = clip;
        bgmSource.loop = loop;
        bgmSource.volume = bgmVolume;
        bgmSource.Play();
    }

    public void PlaySFX(AudioClip clip, float volumeScale = 1f)
    {
        if (sfxSource == null || clip == null) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    public void PlayBossHitSFX()
    {
        if (bossHitClip != null)
        {
            PlaySFX(bossHitClip);
        }
    }

    public void PlayGameOverSFX()
    {
        if (gameOverClip != null)
        {
            PlaySFX(gameOverClip);
        }
    }
}