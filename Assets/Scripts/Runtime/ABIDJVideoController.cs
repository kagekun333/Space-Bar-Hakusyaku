using UnityEngine;
using UnityEngine.Video;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Space Bar Hakusyaku DJ 台コントローラー。
/// DjPult オブジェクトにアタッチして使用する。
/// ・ABIPlaylistPlayer 経由で音楽を再生（前/次/停止）
/// ・VideoPlayer 経由で PV を再生/停止/切り替え
/// ・キーボード（Editor テスト用）と Unity Event の両方で操作可能
/// </summary>
public class ABIDJVideoController : MonoBehaviour
{
    [Header("音楽 (DJ Playlist)")]
    [SerializeField] private ABIPlaylistPlayer playlistPlayer;

    [Header("映像 (PV VideoPlayer)")]
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private VideoClip[] pvClips = new VideoClip[0];
    private int currentPVIndex = -1;

    private const string LogPrefix = "[ABI/DJ]";

    // ──────────────────────────────────────────────
    //  初期化
    // ──────────────────────────────────────────────
    private void Start()
    {
        if (playlistPlayer == null)
        {
            playlistPlayer = FindFirstObjectByType<ABIPlaylistPlayer>();
            if (playlistPlayer != null)
                Debug.Log(LogPrefix + " ABIPlaylistPlayer を自動検出しました: " + playlistPlayer.gameObject.name);
        }

        if (videoPlayer == null)
        {
            videoPlayer = FindFirstObjectByType<VideoPlayer>();
            if (videoPlayer != null)
                Debug.Log(LogPrefix + " VideoPlayer を自動検出しました: " + videoPlayer.gameObject.name);
        }

        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached += OnVideoLoopPoint;
        }
    }

    private void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoLoopPoint;
        }
    }

    // ──────────────────────────────────────────────
    //  Update - Editor テスト用キー入力
    //  New Input System / Legacy どちらにも対応
    // ──────────────────────────────────────────────
    private void Update()
    {
#if UNITY_EDITOR

#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.rightArrowKey.wasPressedThisFrame)  MusicNext();
        if (kb.leftArrowKey.wasPressedThisFrame)   MusicPrevious();
        if (kb.spaceKey.wasPressedThisFrame)        MusicStop();
        if (kb.upArrowKey.wasPressedThisFrame)      PVNext();
        if (kb.downArrowKey.wasPressedThisFrame)    PVStop();

#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.RightArrow)) MusicNext();
        if (Input.GetKeyDown(KeyCode.LeftArrow))  MusicPrevious();
        if (Input.GetKeyDown(KeyCode.Space))       MusicStop();
        if (Input.GetKeyDown(KeyCode.UpArrow))     PVNext();
        if (Input.GetKeyDown(KeyCode.DownArrow))   PVStop();
#endif

#endif // UNITY_EDITOR
    }

    // ──────────────────────────────────────────────
    //  音楽コントロール（Unity Event / 外部スクリプトから呼べる）
    // ──────────────────────────────────────────────

    /// <summary>次のトラックへ</summary>
    public void MusicNext()
    {
        if (!CheckPlaylistPlayer()) return;
        playlistPlayer.NextTrack();
        Debug.Log(LogPrefix + " 次の曲へ (Track: " + playlistPlayer.CurrentTrackIndex + ")");
    }

    /// <summary>前のトラックへ</summary>
    public void MusicPrevious()
    {
        if (!CheckPlaylistPlayer()) return;
        playlistPlayer.PreviousTrack();
        Debug.Log(LogPrefix + " 前の曲へ (Track: " + playlistPlayer.CurrentTrackIndex + ")");
    }

    /// <summary>音楽停止</summary>
    public void MusicStop()
    {
        if (!CheckPlaylistPlayer()) return;
        playlistPlayer.StopPlayback();
        Debug.Log(LogPrefix + " 音楽停止");
    }

    /// <summary>トラック番号を指定して再生</summary>
    public void MusicPlayTrack(int index)
    {
        if (!CheckPlaylistPlayer()) return;
        playlistPlayer.PlayTrack(index);
        Debug.Log(LogPrefix + " トラック " + index + " を再生");
    }

    // ──────────────────────────────────────────────
    //  PV コントロール
    // ──────────────────────────────────────────────

    /// <summary>次の PV を再生</summary>
    public void PVNext()
    {
        if (!CheckVideoPlayer()) return;
        if (pvClips == null || pvClips.Length == 0)
        {
            Debug.LogWarning(LogPrefix + " PV クリップが設定されていません。Inspector で pvClips を設定してください。");
            return;
        }

        currentPVIndex = (currentPVIndex + 1) % pvClips.Length;
        PlayPV(currentPVIndex);
    }

    /// <summary>PV を停止</summary>
    public void PVStop()
    {
        if (!CheckVideoPlayer()) return;
        videoPlayer.Stop();
        Debug.Log(LogPrefix + " PV 停止");
    }

    /// <summary>指定インデックスの PV を再生</summary>
    public void PVPlayClip(int index)
    {
        if (!CheckVideoPlayer()) return;
        if (pvClips == null || index < 0 || index >= pvClips.Length)
        {
            Debug.LogWarning(LogPrefix + " PV インデックス " + index + " は範囲外です。");
            return;
        }
        currentPVIndex = index;
        PlayPV(index);
    }

    /// <summary>音楽と PV を同時再生開始（伯爵モード）</summary>
    public void StartCountMode()
    {
        MusicPlayTrack(0);
        if (pvClips != null && pvClips.Length > 0)
        {
            currentPVIndex = 0;
            PlayPV(0);
        }
        Debug.Log(LogPrefix + " 伯爵モード開始：音楽 + PV 同時再生");
    }

    /// <summary>全再生停止</summary>
    public void StopAll()
    {
        MusicStop();
        PVStop();
        Debug.Log(LogPrefix + " 全再生停止");
    }

    // ──────────────────────────────────────────────
    //  内部ヘルパー
    // ──────────────────────────────────────────────
    private void PlayPV(int index)
    {
        VideoClip clip = pvClips[index];
        if (clip == null)
        {
            Debug.LogWarning(LogPrefix + " pvClips[" + index + "] が空です。");
            return;
        }

        videoPlayer.clip = clip;
        videoPlayer.Play();
        Debug.Log(LogPrefix + " PV 再生: " + clip.name + " (index: " + index + ")");
    }

    private void OnVideoLoopPoint(VideoPlayer vp)
    {
        if (pvClips == null || pvClips.Length <= 1) return;
        if (!vp.isLooping)
        {
            PVNext();
        }
    }

    private bool CheckPlaylistPlayer()
    {
        if (playlistPlayer != null) return true;
        Debug.LogWarning(LogPrefix + " ABIPlaylistPlayer が設定されていません。ABI/Venue/Setup DJ Music Playlist を実行してください。");
        return false;
    }

    private bool CheckVideoPlayer()
    {
        if (videoPlayer != null) return true;
        Debug.LogWarning(LogPrefix + " VideoPlayer が設定されていません。ABI/Venue/Setup VideoBeam PV Player を実行してください。");
        return false;
    }
}
