using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class BalaoMusicController : MonoBehaviour
{
    [Header("Música")]
    [SerializeField] private bool playOnStart = true;

    [SerializeField] private bool loop = true;

    [SerializeField] private bool startEnabled = true;

    private AudioSource musicSource;
    private bool hasPlayedOnce;

    private void Awake()
    {
        musicSource = GetComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = loop;
    }

    private void Start()
    {
        if (playOnStart && startEnabled)
            EnableMusic();
        else if (!startEnabled)
            DisableMusic();
    }

    public void ToggleMusic()
    {
        SetMusicEnabled(!IsMusicEnabled());
    }

    public void SetMusicEnabled(bool enabled)
    {
        if (musicSource == null)
            musicSource = GetComponent<AudioSource>();

        if (enabled)
        {
            musicSource.loop = loop;

            if (musicSource.clip == null)
                return;

            if (hasPlayedOnce)
                musicSource.UnPause();
            else
                musicSource.Play();

            hasPlayedOnce = true;
            return;
        }

        if (musicSource.isPlaying)
            musicSource.Pause();
    }

    public void EnableMusic()
    {
        SetMusicEnabled(true);
    }

    public void DisableMusic()
    {
        SetMusicEnabled(false);
    }

    public bool IsMusicEnabled()
    {
        return musicSource != null && musicSource.isPlaying;
    }
}