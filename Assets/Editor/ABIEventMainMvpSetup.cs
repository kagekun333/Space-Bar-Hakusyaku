using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ABIEventMainMvpSetup
{
    private const string TargetSceneName = "ABI_Event_Main";
    private const string TargetScenePath = "Assets/Scenes/ABI_Event_Main.unity";

    private const string XrOriginName = "XR Origin (VR)";
    private const string LegacyCameraName = "Camera";
    private const string PostProcessVolumeName = "Post-process Volume";
    private const string SpaceNightClubName = "Space Bar Hakusyaku";
    private const string MusicSystemName = "MusicSystem";
    private const string SpawnPointEntranceName = "SpawnPoint_Entrance";
    private const string StageCenterName = "StageCenter";
    private const string PhotoSpot01Name = "PhotoSpot_01";

    // ──────────────────────────────────────────────
    //  エントランスにスポーン設定を追加
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Event/Add Spawn At Entrance")]
    public static void AddSpawnAtEntrance()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("[ABI/Event] アクティブなシーンを取得できません。");
            return;
        }

        // XR Origin を取得
        GameObject xrOrigin = FindRootObject(scene, XrOriginName);
        if (xrOrigin == null)
        {
            Debug.LogError("[ABI/Event] `XR Origin (VR)` が見つかりません。シーンに配置してください。");
            return;
        }

        // SpawnPoint_Entrance がなければ作成
        GameObject spawnPoint = FindSceneObject(scene, SpawnPointEntranceName);
        if (spawnPoint == null)
        {
            spawnPoint = new GameObject(SpawnPointEntranceName);
            Undo.RegisterCreatedObjectUndo(spawnPoint, "Create SpawnPoint_Entrance");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(spawnPoint, scene);
            spawnPoint.transform.position = xrOrigin.transform.position;
            Debug.Log("[ABI/Event] `SpawnPoint_Entrance` を作成しました。"
                + " Hierarchy で選択して、入口ドア内側（ロビー）の位置に手動で移動してください。");
        }
        else
        {
            Debug.Log("[ABI/Event] 既存の `SpawnPoint_Entrance` を使用します: "
                + spawnPoint.transform.position.ToString("F2"));
        }

        // ABISpawnAtEntrance スクリプトを XR Origin に追加（重複不可）
        ABISpawnAtEntrance existing = xrOrigin.GetComponent<ABISpawnAtEntrance>();
        if (existing == null)
        {
            Undo.AddComponent<ABISpawnAtEntrance>(xrOrigin);
            Debug.Log("[ABI/Event] `ABISpawnAtEntrance` を `XR Origin (VR)` に追加しました。");
        }
        else
        {
            Debug.Log("[ABI/Event] `ABISpawnAtEntrance` は既に存在します。");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[ABI/Event] 完了: Play 時に XR Origin がエントランス位置に自動移動します。"
            + " SpawnPoint_Entrance の位置を入口ドア内側に合わせてください。");

        // SpawnPoint_Entrance を Hierarchy で選択状態にして位置を調整しやすくする
        Selection.activeGameObject = spawnPoint;
    }

    // ──────────────────────────────────────────────
    //  Editor 上で XR Origin を SpawnPoint_Entrance に直接移動（推奨）
    //  ※ Play 前にこれを実行すると最も確実にエントランス開始になる
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Event/Move XR Origin to SpawnPoint (Editor)")]
    public static void MoveXrOriginToSpawnPoint()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("[ABI/Event] アクティブなシーンを取得できません。");
            return;
        }

        GameObject xrOrigin = FindRootObject(scene, XrOriginName);
        if (xrOrigin == null)
        {
            Debug.LogError("[ABI/Event] `XR Origin (VR)` が見つかりません。");
            return;
        }

        GameObject spawnPoint = FindSceneObject(scene, SpawnPointEntranceName);
        if (spawnPoint == null)
        {
            Debug.LogError("[ABI/Event] `SpawnPoint_Entrance` が見つかりません。"
                + " 先に `ABI/Event/Add Spawn At Entrance` を実行してください。");
            return;
        }

        Vector3 targetPos = spawnPoint.transform.position;
        float   targetYaw = spawnPoint.transform.eulerAngles.y;

        Undo.RecordObject(xrOrigin.transform, "Move XR Origin to Entrance");
        xrOrigin.transform.position = targetPos;
        xrOrigin.transform.rotation = Quaternion.Euler(0f, targetYaw, 0f);

        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log("[ABI/Event] XR Origin を `SpawnPoint_Entrance` 位置に移動しました: "
            + targetPos.ToString("F2")
            + " yaw=" + targetYaw.ToString("F1") + "°"
            + " → Ctrl+S でシーンを保存してください。");

        Selection.activeGameObject = xrOrigin;
    }

    [MenuItem("ABI/Event/Validate Scene")]
    public static void ValidateSceneMenu()
    {
        ValidateCurrentScene(logIfTargetSceneMismatch: true);
    }

    [MenuItem("ABI/Event/Setup MVP")]
    public static void SetupMvpMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("[ABI/Event] アクティブなシーンを取得できません。");
            return;
        }

        WarnIfNotTargetScene(scene);

        GameObject xrOrigin = FindRootObject(scene, XrOriginName);
        if (xrOrigin == null)
        {
            Debug.LogError("[ABI/Event] `XR Origin (VR)` が見つからないため Setup MVP を中断しました。");
            return;
        }

        bool changed = false;

        GameObject legacyCamera = FindRootObject(scene, LegacyCameraName);
        if (legacyCamera != null)
        {
            if (legacyCamera.activeSelf)
            {
                Undo.RecordObject(legacyCamera, "Disable legacy Camera");
                legacyCamera.SetActive(false);
                changed = true;
                Debug.Log("[ABI/Event] 旧 `Camera` を非アクティブ化しました。");
            }
            else
            {
                Debug.Log("[ABI/Event] 旧 `Camera` はすでに非アクティブです。");
            }
        }
        else
        {
            Debug.LogWarning("[ABI/Event] ルート `Camera` は見つかりませんでした。");
        }

        Vector3 basePosition = xrOrigin.transform.position;

        GameObject musicSystem = GetOrCreateSceneObject(scene, MusicSystemName, basePosition, ref changed);
        AudioSource audioSource = musicSystem.GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = Undo.AddComponent<AudioSource>(musicSystem);
            changed = true;
            Debug.Log("[ABI/Event] `MusicSystem` に AudioSource を追加しました。");
        }

        changed |= ApplyAudioSourceSettings(audioSource);

        GetOrCreateSceneObject(scene, SpawnPointEntranceName, basePosition, ref changed);
        GetOrCreateSceneObject(scene, StageCenterName, basePosition + new Vector3(0f, 0f, 2f), ref changed);
        GetOrCreateSceneObject(scene, PhotoSpot01Name, basePosition + new Vector3(1.5f, 0f, 1.5f), ref changed);

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[ABI/Event] MVP セットアップを適用しました。シーンを Dirty に設定しています。");
        }
        else
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[ABI/Event] 変更はありませんでしたが、要求に合わせてシーンを Dirty に設定しました。");
        }

        ValidateCurrentScene(logIfTargetSceneMismatch: false);
    }

    private static void ValidateCurrentScene(bool logIfTargetSceneMismatch)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("[ABI/Event] アクティブなシーンを取得できません。");
            return;
        }

        if (logIfTargetSceneMismatch)
        {
            WarnIfNotTargetScene(scene);
        }

        GameObject xrOrigin = FindRootObject(scene, XrOriginName);
        GameObject legacyCamera = FindRootObject(scene, LegacyCameraName);
        GameObject postProcessVolume = FindRootObject(scene, PostProcessVolumeName);
        GameObject spaceNightClub = FindRootObject(scene, SpaceNightClubName);
        GameObject musicSystem = FindSceneObject(scene, MusicSystemName);
        GameObject spawnPointEntrance = FindSceneObject(scene, SpawnPointEntranceName);
        GameObject stageCenter = FindSceneObject(scene, StageCenterName);
        GameObject photoSpot01 = FindSceneObject(scene, PhotoSpot01Name);

        LogCheckResult(xrOrigin != null, "XR Origin (VR)", xrOrigin == null ? "必須オブジェクトが見つかりません。" : "見つかりました。");

        if (legacyCamera == null)
        {
            Debug.LogWarning("[ABI/Event] Warning: ルート `Camera` は見つかりません。");
        }
        else if (legacyCamera.activeSelf)
        {
            Debug.LogError("[ABI/Event] Error: ルート `Camera` がアクティブです。非アクティブ化が必要です。");
        }
        else
        {
            Debug.Log("[ABI/Event] OK: ルート `Camera` は存在し、非アクティブです。");
        }

        LogCheckResult(postProcessVolume != null, "Post-process Volume", postProcessVolume == null ? "見つかりません。" : "見つかりました。");
        LogCheckResult(spaceNightClub != null, "Space Night Club", spaceNightClub == null ? "見つかりません。" : "見つかりました。");
        LogCheckResult(musicSystem != null, "MusicSystem", musicSystem == null ? "未作成です。" : "見つかりました。");
        LogCheckResult(spawnPointEntrance != null, "SpawnPoint_Entrance", spawnPointEntrance == null ? "未作成です。" : "見つかりました。");
        LogCheckResult(stageCenter != null, "StageCenter", stageCenter == null ? "未作成です。" : "見つかりました。");
        LogCheckResult(photoSpot01 != null, "PhotoSpot_01", photoSpot01 == null ? "未作成です。" : "見つかりました。");
    }

    private static void WarnIfNotTargetScene(Scene scene)
    {
        bool isTargetScene = scene.path == TargetScenePath || scene.name == TargetSceneName;
        if (!isTargetScene)
        {
            Debug.LogWarning("[ABI/Event] 現在開いているシーンは `ABI_Event_Main` ではありません。対象想定: `Assets/Scenes/ABI_Event_Main.unity`");
        }
    }

    private static void LogCheckResult(bool isOk, string objectName, string details)
    {
        if (isOk)
        {
            Debug.Log("[ABI/Event] OK: `" + objectName + "` " + details);
            return;
        }

        Debug.LogWarning("[ABI/Event] Warning: `" + objectName + "` " + details);
    }

    private static GameObject FindRootObject(Scene scene, string objectName)
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return null;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            if (root != null && root.name == objectName)
            {
                return root;
            }
        }

        return null;
    }

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return null;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject found = FindInHierarchy(roots[i].transform, objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static GameObject FindInHierarchy(Transform current, string objectName)
    {
        if (current == null)
        {
            return null;
        }

        if (current.name == objectName)
        {
            return current.gameObject;
        }

        for (int i = 0; i < current.childCount; i++)
        {
            GameObject found = FindInHierarchy(current.GetChild(i), objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static GameObject GetOrCreateSceneObject(Scene scene, string objectName, Vector3 initialPosition, ref bool changed)
    {
        GameObject existing = FindSceneObject(scene, objectName);
        if (existing != null)
        {
            return existing;
        }

        GameObject created = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(created, "Create " + objectName);
        SceneManager.MoveGameObjectToScene(created, scene);
        created.transform.position = initialPosition;
        changed = true;
        Debug.Log("[ABI/Event] `" + objectName + "` を作成しました。");
        return created;
    }

    private static bool ApplyAudioSourceSettings(AudioSource audioSource)
    {
        if (audioSource == null)
        {
            return false;
        }

        bool changed = false;

        if (!audioSource.playOnAwake)
        {
            Undo.RecordObject(audioSource, "Set AudioSource playOnAwake");
            audioSource.playOnAwake = true;
            changed = true;
        }

        if (!audioSource.loop)
        {
            if (!changed)
            {
                Undo.RecordObject(audioSource, "Set AudioSource loop");
            }

            audioSource.loop = true;
            changed = true;
        }

        if (!Mathf.Approximately(audioSource.spatialBlend, 0f))
        {
            if (!changed)
            {
                Undo.RecordObject(audioSource, "Set AudioSource spatialBlend");
            }

            audioSource.spatialBlend = 0f;
            changed = true;
        }

        if (!Mathf.Approximately(audioSource.volume, 0.8f))
        {
            if (!changed)
            {
                Undo.RecordObject(audioSource, "Set AudioSource volume");
            }

            audioSource.volume = 0.8f;
            changed = true;
        }

        if (changed)
        {
            EditorUtility.SetDirty(audioSource);
            Debug.Log("[ABI/Event] `MusicSystem` の AudioSource 設定を更新しました。");
        }

        return changed;
    }
}
