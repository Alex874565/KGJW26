using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class UIAudio : MonoBehaviour
{
    public static UIAudio Instance { get; private set; }

    [SerializeField] private AudioClip hoverSound;
    [SerializeField] private AudioClip clickSound;

    [Range(0f, 1f)]
    [SerializeField] private float hoverVolume = 0.5f;

    [Range(0f, 1f)]
    [SerializeField] private float clickVolume = 1f;

    private AudioSource audioSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        audioSource = GetComponent<AudioSource>();
        SoundPlayer.RouteToMixer(audioSource, music: false);
    }

    public void PlayHover()
    {
        if (hoverSound == null || audioSource == null)
            return;
        SoundPlayer.RouteToMixer(audioSource, music: false);
        audioSource.PlayOneShot(hoverSound, hoverVolume);
    }

    public void PlayClick()
    {
        if (audioSource == null || clickSound == null)
        {
            return;
        }

        SoundPlayer.RouteToMixer(audioSource, music: false);
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(clickSound, clickVolume);
    }
}