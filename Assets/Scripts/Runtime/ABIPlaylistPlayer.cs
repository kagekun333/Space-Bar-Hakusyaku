using UnityEngine;

public class ABIPlaylistPlayer : MonoBehaviour
{
    [SerializeField] private AudioClip[] playlist = new AudioClip[0];
    [SerializeField] private bool playOnStart = true;
    [SerializeField] private bool loopPlaylist = true;

    private AudioSource audioSource;
    private int currentTrackIndex = -1;
    private bool wasPlaying;
    private bool missingAudioSourceLogged;

    public int CurrentTrackIndex => currentTrackIndex;

    private void Awake()
    {
        CacheAudioSource();
    }

    private void Start()
    {
        if (!HasPlaylist())
        {
            DebugPlaylistEmptyWarning();
            return;
        }

        if (playOnStart)
        {
            PlayTrack(0);
        }
    }

    private void Update()
    {
        if (audioSource == null && !CacheAudioSource())
        {
            return;
        }

        if (currentTrackIndex >= 0 && wasPlaying && !audioSource.isPlaying)
        {
            wasPlaying = false;
            AdvanceToNextTrack();
        }

        wasPlaying = audioSource.isPlaying;
    }

    private void AdvanceToNextTrack()
    {
        if (!HasPlaylist())
        {
            return;
        }

        int nextIndex = currentTrackIndex + 1;
        if (nextIndex >= playlist.Length)
        {
            if (loopPlaylist)
            {
                nextIndex = 0;
            }
            else
            {
                StopPlayback();
                return;
            }
        }

        PlayTrack(nextIndex);
    }

    private bool HasPlaylist()
    {
        return playlist != null && playlist.Length > 0;
    }

    private void DebugPlaylistEmptyWarning()
    {
        Debug.LogWarning("[ABIPlaylistPlayer] Playlist が設定されていません。");
    }

    private bool CacheAudioSource()
    {
        if (audioSource != null)
        {
            return true;
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            if (!missingAudioSourceLogged)
            {
                Debug.LogWarning("[ABIPlaylistPlayer] AudioSource をこの GameObject にアタッチしてください。");
                missingAudioSourceLogged = true;
            }

            return false;
        }

        audioSource.loop = false;
        audioSource.playOnAwake = false;
        return true;
    }

    private bool EnsureAudioSourcePlayable()
    {
        if (audioSource == null)
        {
            return false;
        }

        if (!audioSource.gameObject.activeInHierarchy)
        {
            Debug.LogWarning("[ABIPlaylistPlayer] AudioSource の GameObject が非アクティブです。アクティブ化を試みます。");
            audioSource.gameObject.SetActive(true);
        }

        if (!audioSource.enabled)
        {
            Debug.LogWarning("[ABIPlaylistPlayer] AudioSource が無効です。有効化を試みます。");
            audioSource.enabled = true;
        }

        return audioSource.enabled && audioSource.gameObject.activeInHierarchy;
    }

    public void PlayTrack(int index)
    {
        if (!HasPlaylist())
        {
            DebugPlaylistEmptyWarning();
            return;
        }

        if (!CacheAudioSource())
        {
            return;
        }

        if (!EnsureAudioSourcePlayable())
        {
            return;
        }

        index = Mathf.Clamp(index, 0, playlist.Length - 1);
        AudioClip clip = playlist[index];
        if (clip == null)
        {
            Debug.LogWarning($"[ABIPlaylistPlayer] Playlist[{index}] に AudioClip が割り当てられていません。");
            return;
        }

        audioSource.clip = clip;
        audioSource.time = 0f;
        audioSource.Stop();
        audioSource.Play();

        currentTrackIndex = index;
        wasPlaying = true;

        Debug.Log($"[ABIPlaylistPlayer] Playing track {index}: {clip.name}");
    }

    public void NextTrack()
    {
        if (!HasPlaylist())
        {
            DebugPlaylistEmptyWarning();
            return;
        }

        if (currentTrackIndex < 0)
        {
            PlayTrack(0);
            return;
        }

        int nextIndex = currentTrackIndex + 1;
        if (nextIndex >= playlist.Length)
        {
            if (loopPlaylist)
            {
                nextIndex = 0;
            }
            else
            {
                StopPlayback();
                return;
            }
        }

        PlayTrack(nextIndex);
    }

    public void PreviousTrack()
    {
        if (!HasPlaylist())
        {
            DebugPlaylistEmptyWarning();
            return;
        }

        if (currentTrackIndex < 0)
        {
            PlayTrack(0);
            return;
        }

        int previousIndex = currentTrackIndex - 1;
        if (previousIndex < 0)
        {
            if (loopPlaylist)
            {
                previousIndex = playlist.Length - 1;
            }
            else
            {
                PlayTrack(0);
                return;
            }
        }

        PlayTrack(previousIndex);
    }

    public void StopPlayback()
    {
        if (audioSource == null && !CacheAudioSource())
        {
            return;
        }

        audioSource.Stop();
        wasPlaying = false;
    }
}
