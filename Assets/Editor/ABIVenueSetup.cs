using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

/// <summary>
/// Space Bar Hakusyaku 用セットアップツール。
/// DJ音楽プレイリスト・PV再生（VideoPlayer）の自動設定を行う。
/// </summary>
public static class ABIVenueSetup
{
    private const string LogPrefix = "[ABI/VenueSetup]";

    // ──────────────────────────────────────────────
    //  1. MusicSystem に Earth OS トラックを一括登録
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Venue/Setup DJ Music Playlist")]
    public static void SetupDJMusicPlaylist()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        // MusicSystem を取得または作成
        GameObject musicSystem = FindOrCreateMusicSystem(scene);
        if (musicSystem == null) return;

        // AudioSource を取得または追加
        AudioSource audioSource = EnsureAudioSource(musicSystem);

        // ABIPlaylistPlayer を取得または追加
        ABIPlaylistPlayer player = musicSystem.GetComponent<ABIPlaylistPlayer>();
        if (player == null)
        {
            player = Undo.AddComponent<ABIPlaylistPlayer>(musicSystem);
            Debug.Log(LogPrefix + " ABIPlaylistPlayer を MusicSystem に追加しました。");
        }

        // Assets フォルダから Earth OS トラックを検索して自動登録
        string[] guids = AssetDatabase.FindAssets("Earth OS t:AudioClip");
        if (guids.Length == 0)
        {
            Debug.LogWarning(LogPrefix + " 'Earth OS' という名前の AudioClip が見つかりません。Assets フォルダを確認してください。");
        }
        else
        {
            List<AudioClip> clips = new List<AudioClip>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                {
                    clips.Add(clip);
                    Debug.Log(LogPrefix + " トラック登録: " + clip.name + " (" + path + ")");
                }
            }

            SerializedObject so = new SerializedObject(player);
            SerializedProperty playlistProp = so.FindProperty("playlist");
            if (playlistProp != null)
            {
                playlistProp.arraySize = clips.Count;
                for (int i = 0; i < clips.Count; i++)
                {
                    playlistProp.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
                }
                so.ApplyModifiedProperties();
                Debug.Log(LogPrefix + " プレイリストに " + clips.Count + " トラックを設定しました。");
            }
        }

        Selection.activeGameObject = musicSystem;
        if (!Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + " DJ 音楽プレイリストのセットアップ完了。Inspector で内容を確認してください。");
    }

    // ──────────────────────────────────────────────
    //  2. VideoBeamStraight に VideoPlayer を設定
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Venue/Setup VideoBeam PV Player")]
    public static void SetupVideoBeamPVPlayer()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        // シーン内の VideoBeamStraight オブジェクトを全検索
        List<GameObject> videoBeams = FindObjectsByName(scene, "SM_VideoBeamStraight");
        if (videoBeams.Count == 0)
        {
            // 部分一致でも検索
            videoBeams = FindObjectsContainingName(scene, "VideoBeam");
        }

        if (videoBeams.Count == 0)
        {
            Debug.LogWarning(LogPrefix + " VideoBeam オブジェクトが見つかりません。シーンに VideoBeamStraight プレハブを配置してください。");
            return;
        }

        int setupCount = 0;
        foreach (GameObject vb in videoBeams)
        {
            SetupVideoPlayerOnBeam(vb, scene);
            setupCount++;
        }

        // 専用の VideoScreen GameObject を作成（なければ）
        EnsureVideoScreen(scene);

        if (!Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + " VideoBeam PV Player セットアップ完了: " + setupCount + " 件。"
            + " VideoClip フィールドに動画ファイルを割り当ててください。");
    }

    // ──────────────────────────────────────────────
    //  3. DJ 台（DjPult）に ABIDJVideoController を追加
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Venue/Setup DJ Controller On Pult")]
    public static void SetupDJController()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        // DjPult 系オブジェクトを検索
        List<GameObject> djPults = FindObjectsContainingName(scene, "DjPult");
        if (djPults.Count == 0)
        {
            Debug.LogWarning(LogPrefix + " DjPult オブジェクトが見つかりません。");
            return;
        }

        // 最初の DjPult に ABIDJVideoController を追加
        GameObject pult = djPults[0];
        ABIDJVideoController controller = pult.GetComponent<ABIDJVideoController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<ABIDJVideoController>(pult);

            // MusicSystem の ABIPlaylistPlayer を自動参照
            ABIPlaylistPlayer playlistPlayer = Object.FindFirstObjectByType<ABIPlaylistPlayer>();
            if (playlistPlayer != null)
            {
                SerializedObject so = new SerializedObject(controller);
                SerializedProperty pp = so.FindProperty("playlistPlayer");
                if (pp != null)
                {
                    pp.objectReferenceValue = playlistPlayer;
                    so.ApplyModifiedProperties();
                }
            }

            // VideoPlayer を自動参照
            VideoPlayer vp = Object.FindFirstObjectByType<VideoPlayer>();
            if (vp != null)
            {
                SerializedObject so = new SerializedObject(controller);
                SerializedProperty vpp = so.FindProperty("videoPlayer");
                if (vpp != null)
                {
                    vpp.objectReferenceValue = vp;
                    so.ApplyModifiedProperties();
                }
            }

            Debug.Log(LogPrefix + " ABIDJVideoController を " + pult.name + " に追加しました。");
        }
        else
        {
            Debug.Log(LogPrefix + " ABIDJVideoController はすでに " + pult.name + " に存在します。");
        }

        Selection.activeGameObject = pult;
        if (!Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + " DJ コントローラーのセットアップ完了。Inspector で参照を確認してください。");
    }

    // ──────────────────────────────────────────────
    //  4. 一括セットアップ（全ステップを順番に実行）
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Venue/Full Venue Setup (DJ + PV)")]
    public static void FullVenueSetup()
    {
        Debug.Log(LogPrefix + " === Space Bar Hakusyaku フルセットアップ開始 ===");
        SetupDJMusicPlaylist();
        SetupVideoBeamPVPlayer();
        SetupDJController();
        Debug.Log(LogPrefix + " === フルセットアップ完了 ===");
    }

    // ──────────────────────────────────────────────
    //  ヘルパー: MusicSystem 取得/作成
    // ──────────────────────────────────────────────
    private static GameObject FindOrCreateMusicSystem(Scene scene)
    {
        GameObject musicSystem = FindSceneObject(scene, "MusicSystem");
        if (musicSystem != null) return musicSystem;

        GameObject xrOrigin = FindSceneObject(scene, "XR Origin (VR)");
        Vector3 pos = xrOrigin != null ? xrOrigin.transform.position : Vector3.zero;

        musicSystem = new GameObject("MusicSystem");
        Undo.RegisterCreatedObjectUndo(musicSystem, "Create MusicSystem");
        SceneManager.MoveGameObjectToScene(musicSystem, scene);
        musicSystem.transform.position = pos;
        Debug.Log(LogPrefix + " MusicSystem を作成しました。");
        return musicSystem;
    }

    private static AudioSource EnsureAudioSource(GameObject go)
    {
        AudioSource src = go.GetComponent<AudioSource>();
        if (src == null)
        {
            src = Undo.AddComponent<AudioSource>(go);
            src.playOnAwake = true;
            src.loop = false;
            src.spatialBlend = 0f;
            src.volume = 0.8f;
            Debug.Log(LogPrefix + " AudioSource を MusicSystem に追加しました。");
        }
        return src;
    }

    // ──────────────────────────────────────────────
    //  ヘルパー: VideoBeam に VideoPlayer セットアップ
    // ──────────────────────────────────────────────
    private static void SetupVideoPlayerOnBeam(GameObject beamGo, Scene scene)
    {
        VideoPlayer vp = beamGo.GetComponent<VideoPlayer>();
        if (vp != null)
        {
            Debug.Log(LogPrefix + " VideoPlayer はすでに " + beamGo.name + " に存在します。");
            return;
        }

        vp = Undo.AddComponent<VideoPlayer>(beamGo);
        vp.playOnAwake = false;
        vp.isLooping = true;
        vp.renderMode = VideoRenderMode.MaterialOverride;
        vp.audioOutputMode = VideoAudioOutputMode.AudioSource;

        // VideoPlayer 用のオーディオソースを追加
        AudioSource vpAudio = beamGo.GetComponent<AudioSource>();
        if (vpAudio == null)
        {
            vpAudio = Undo.AddComponent<AudioSource>(beamGo);
            vpAudio.spatialBlend = 0f;
        }
        vp.SetTargetAudioSource(0, vpAudio);

        Debug.Log(LogPrefix + " VideoPlayer を " + beamGo.name + " に追加しました。VideoClip を Inspector から割り当ててください。");
    }

    // ──────────────────────────────────────────────
    //  ヘルパー: VideoScreen 作成
    // ──────────────────────────────────────────────
    private static void EnsureVideoScreen(Scene scene)
    {
        // 既存の VideoScreen があればスキップ
        GameObject existingScreen = FindSceneObject(scene, "VideoScreen");
        if (existingScreen != null) return;

        // DjPult 付近に VideoScreen 用プレーンを作成
        List<GameObject> djPults = FindObjectsContainingName(scene, "DjPult");
        Vector3 screenPos = djPults.Count > 0
            ? djPults[0].transform.position + new Vector3(0f, 3f, -2f)
            : new Vector3(0f, 3f, -2f);

        GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Undo.RegisterCreatedObjectUndo(screen, "Create VideoScreen");
        screen.name = "VideoScreen";
        screen.transform.position = screenPos;
        screen.transform.localScale = new Vector3(4.8f, 2.7f, 1f); // 16:9 比率
        screen.transform.rotation = Quaternion.identity;
        SceneManager.MoveGameObjectToScene(screen, scene);

        // デフォルトマテリアルを設定（VideoPlayer の MaterialOverride で後から上書き）
        Renderer rend = screen.GetComponent<Renderer>();
        if (rend != null)
        {
            Material mat = new Material(Shader.Find("Unlit/Color"));
            if (mat != null)
            {
                mat.color = Color.black;
                rend.material = mat;
            }
        }

        Debug.Log(LogPrefix + " VideoScreen を作成しました。VideoPlayer の Renderer にこの GameObject を設定してください。");
    }

    // ──────────────────────────────────────────────
    //  汎用ヘルパー
    // ──────────────────────────────────────────────
    private static List<GameObject> FindObjectsByName(Scene scene, string exactName)
    {
        List<GameObject> results = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            FindAllInHierarchy(root.transform, exactName, true, results);
        }
        return results;
    }

    private static List<GameObject> FindObjectsContainingName(Scene scene, string partialName)
    {
        List<GameObject> results = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            FindAllInHierarchy(root.transform, partialName, false, results);
        }
        return results;
    }

    private static void FindAllInHierarchy(Transform current, string name, bool exact, List<GameObject> results)
    {
        if (current == null) return;
        bool match = exact ? current.name == name : current.name.Contains(name);
        if (match) results.Add(current.gameObject);
        for (int i = 0; i < current.childCount; i++)
        {
            FindAllInHierarchy(current.GetChild(i), name, exact, results);
        }
    }

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            GameObject found = FindInHierarchy(root.transform, objectName);
            if (found != null) return found;
        }
        return null;
    }

    private static GameObject FindInHierarchy(Transform current, string objectName)
    {
        if (current == null) return null;
        if (current.name == objectName) return current.gameObject;
        for (int i = 0; i < current.childCount; i++)
        {
            GameObject found = FindInHierarchy(current.GetChild(i), objectName);
            if (found != null) return found;
        }
        return null;
    }
}
