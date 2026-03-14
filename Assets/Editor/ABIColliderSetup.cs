using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Space Bar Hakusyaku 用コライダー（物理衝突）一括セットアップツール。
/// メッシュが入っているのに壁・階段・床を貫通してしまう問題を修正する。
///
/// [使い方]
///   ABI → Physics → Add Missing Colliders  : 不足しているコライダーを自動追加
///   ABI → Physics → Diagnose Colliders     : 現状を Console に出力（変更なし）
///   ABI → Physics → Remove Ghost Colliders : メッシュのないコライダーを削除
/// </summary>
public static class ABIColliderSetup
{
    private const string LogPrefix = "[ABI/Physics]";

    // 構造物として扱うオブジェクト名のキーワード（先頭一致 or 部分一致、大文字小文字問わず）
    // これらに一致する場合は優先的にコライダーを追加する
    private static readonly string[] StructuralKeywords = new string[]
    {
        "SM_Build", "Build_", "Stairs", "Stair", "stair", "Step", "Ramp",
        "Floor", "Wall", "Column",
        "Fence", "BackDrop", "PlasticFrame", "GlassFrame",
        "DoorFrame", "BarDoor", "BarCentral", "StandFor",
        "WaterPipe", "VentBase", "ClothHolder", "TableWardrobe",
        "WelcomeTable", "BarColumnShelf", "BarShelf",
    };

    // 装飾系・小物は除外（コライダー不要）
    private static readonly string[] DecorativeKeywords = new string[]
    {
        "rays", "Light", "Lamp", "Spot", "LightBall", "FloorLight",
        "DiscoBall", "VideoBeam", "LightTrack",
        "Ashtray", "BeerMug", "Bottle", "Glass", "Coaster",
        "RubberCoaster", "Coctail", "Martini", "Whiskey", "Wine", "Champagne", "Sampagne",
        "WineGlass", "Fotel", "Label", "Sign", "AdverPannel",
        "Headphone", "rays1", "BackDrop1",
    };

    // ──────────────────────────────────────────────
    //  診断のみ（変更なし）
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Diagnose Colliders")]
    public static void DiagnoseColliders()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === コライダー診断を開始します ===");

        int missingCount  = 0;
        int presentCount  = 0;
        int ghostCount    = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null) continue;
                GameObject go = mf.gameObject;

                bool hasMesh      = mf.sharedMesh != null;
                bool hasCollider  = go.GetComponent<Collider>() != null;

                if (!hasMesh && hasCollider)
                {
                    Debug.LogWarning(LogPrefix + " [Ghost] メッシュなしでコライダーあり: " + GetPath(go));
                    ghostCount++;
                }
                else if (hasMesh && !hasCollider && IsStructural(go.name))
                {
                    Debug.LogWarning(LogPrefix + " [Missing] 構造物にコライダーなし: " + GetPath(go));
                    missingCount++;
                }
                else if (hasMesh && hasCollider)
                {
                    presentCount++;
                }
            }
        }

        Debug.Log(LogPrefix + string.Format(
            " === 診断完了: コライダーあり={0}, 不足={1}件, Ghost={2}件 ===",
            presentCount, missingCount, ghostCount));

        if (missingCount > 0)
        {
            Debug.LogWarning(LogPrefix + " `ABI/Physics/Add Missing Colliders` を実行してコライダーを追加してください。");
        }
    }

    // ──────────────────────────────────────────────
    //  コライダーを一括追加
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Add Missing Colliders")]
    public static void AddMissingColliders()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === コライダー追加を開始します ===");

        int addedCount   = 0;
        int skippedCount = 0;

        List<(GameObject go, Mesh mesh, bool isStructural)> targets =
            new List<(GameObject, Mesh, bool)>();

        // まず対象を収集
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null) continue;
                if (mf.sharedMesh == null) continue;

                GameObject go = mf.gameObject;

                // 既にコライダーがある場合はスキップ
                if (go.GetComponent<Collider>() != null)
                {
                    skippedCount++;
                    continue;
                }

                // 装飾系は除外
                if (IsDecorative(go.name))
                {
                    continue;
                }

                bool isStructural = IsStructural(go.name);
                targets.Add((go, mf.sharedMesh, isStructural));
            }
        }

        // Undo グループ開始
        Undo.SetCurrentGroupName("ABI: Add Colliders");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (var (go, mesh, isStructural) in targets)
        {
            MeshCollider mc = Undo.AddComponent<MeshCollider>(go);

            if (mc != null)
            {
                // 構造物（壁・床・階段）は非 Convex で正確な形状を使用
                // 小さなオブジェクトは Convex で OK
                mc.convex = !isStructural;
                mc.sharedMesh = mesh;

                addedCount++;
                string kind = isStructural ? "[構造物]" : "[小物]";
                Debug.Log(LogPrefix + " 追加 " + kind + ": " + GetPath(go)
                    + " mesh=" + mesh.name
                    + " convex=" + mc.convex);
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (addedCount > 0 && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + string.Format(
            " === 完了: {0} 件追加, {1} 件スキップ（既存コライダー）===",
            addedCount, skippedCount));

        if (addedCount > 0)
        {
            Debug.Log(LogPrefix + " シーンを保存してから Play モードで動作を確認してください (Ctrl+S)。");
        }
    }

    // ──────────────────────────────────────────────
    //  Ghost コライダー削除（メッシュなし）
    //
    //  【安全化済み v2】以下を除外して誤削除を防止:
    //    1. CharacterController  … XR Origin (VR) の移動衝突に必須
    //    2. 構造物キーワード一致 … Stair/Floor/Wall/SM_Build 等はスキップ
    //    3. 自オブジェクト + 子孫にメッシュあり … 親子分離プレハブを保護
    //    4. プレハブ由来コンポーネント … m_RemovedComponents 汚染を防止
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Remove Ghost Colliders")]
    public static void RemoveGhostColliders()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === Ghost コライダー削除を開始します (v2 安全版) ===");
        int removedCount = 0;
        int skippedCC      = 0;
        int skippedStruct  = 0;
        int skippedHasMesh = 0;
        int skippedPrefab  = 0;

        Undo.SetCurrentGroupName("ABI: Remove Ghost Colliders");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            // MeshFilter がない / mesh が null なのに Collider があるオブジェクトを検索
            foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null) continue;
                GameObject go = col.gameObject;

                // ────── 保護ルール 1: CharacterController は絶対に削除しない ──────
                // CharacterController は Collider を継承しているため誤って引っかかる。
                // XR Origin (VR) の移動・衝突に必須なので必ずスキップ。
                if (col is CharacterController)
                {
                    skippedCC++;
                    continue;
                }

                // ────── 保護ルール 2: 構造物キーワードを含むオブジェクトはスキップ ──────
                // 階段・床・壁・柱など歩行可能/衝突必要な構造物は保護する。
                // 自身または祖先のオブジェクト名でチェックする。
                if (IsStructuralInHierarchy(go))
                {
                    skippedStruct++;
                    Debug.Log(LogPrefix + " [保護-構造物] スキップ: " + GetPath(go)
                        + " (" + col.GetType().Name + ")");
                    continue;
                }

                // ────── 保護ルール 3: 自身 or 子孫にメッシュがあればスキップ ──────
                // プレハブ内で親 GameObject にコライダー、子に MeshFilter という
                // 親子分離構造の場合、親のコライダーを誤削除しないよう保護する。
                MeshFilter mfSelf     = go.GetComponent<MeshFilter>();
                MeshFilter mfChildren = go.GetComponentInChildren<MeshFilter>(true);
                bool hasMesh = (mfSelf     != null && mfSelf.sharedMesh != null)
                            || (mfChildren != null && mfChildren.sharedMesh != null);

                if (hasMesh)
                {
                    // 自オブジェクトに MeshFilter がない（子にある）場合のみログ
                    if (mfSelf == null || mfSelf.sharedMesh == null)
                    {
                        skippedHasMesh++;
                        Debug.Log(LogPrefix + " [保護-子メッシュ] スキップ: " + GetPath(go)
                            + " (子に MeshFilter あり)");
                    }
                    continue;
                }

                // ────── 保護ルール 4: プレハブ由来コンポーネントはスキップ ──────
                // DestroyObjectImmediate をプレハブ由来コンポーネントに適用すると
                // PrefabInstance の m_RemovedComponents が汚染され Scene 破壊につながる。
                // UnityEditor.PrefabUtility で判定する。
                if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(go))
                {
                    // プレハブ内オブジェクトのコライダーは削除しない
                    skippedPrefab++;
                    Debug.Log(LogPrefix + " [保護-プレハブ] スキップ: " + GetPath(go)
                        + " (" + col.GetType().Name + ")");
                    continue;
                }

                // ────── 以上の保護をくぐり抜けた本当の Ghost のみ削除 ──────
                Debug.LogWarning(LogPrefix + " Ghost 削除: " + GetPath(go)
                    + " (" + col.GetType().Name + ")");
                Undo.DestroyObjectImmediate(col);
                removedCount++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (removedCount > 0 && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + string.Format(
            " === Ghost コライダー削除完了: {0} 件削除 | スキップ: CharacterController={1}, 構造物={2}, 子メッシュ={3}, プレハブ={4} ===",
            removedCount, skippedCC, skippedStruct, skippedHasMesh, skippedPrefab));
    }

    /// <summary>
    /// 自身または祖先の GameObject 名に構造物キーワードが含まれるか判定する。
    /// 親子階層全体を確認することで、プレハブルート名での保護も可能にする。
    /// </summary>
    private static bool IsStructuralInHierarchy(GameObject go)
    {
        Transform t = go.transform;
        while (t != null)
        {
            if (IsStructural(t.name)) return true;
            t = t.parent;
        }
        return false;
    }

    // ──────────────────────────────────────────────
    //  MeshRenderer のマテリアル数をサブメッシュ数に合わせて削減
    //  （ビルド時の "more materials than submeshes" 警告を解消する）
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Fix Excess Materials")]
    public static void FixExcessMaterials()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === マテリアル過剰修正を開始します ===");
        int fixedCount = 0;

        Undo.SetCurrentGroupName("ABI: Fix Excess Materials");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                int subMeshCount = mf.sharedMesh.subMeshCount;
                Material[] mats = mr.sharedMaterials;

                if (mats.Length > subMeshCount)
                {
                    Undo.RecordObject(mr, "Fix Excess Materials");

                    Material[] trimmed = new Material[subMeshCount];
                    System.Array.Copy(mats, trimmed, subMeshCount);
                    mr.sharedMaterials = trimmed;

                    Debug.Log(LogPrefix + " 修正: " + GetPath(mr.gameObject)
                        + " マテリアル数 " + mats.Length + " → " + subMeshCount
                        + " (mesh=" + mf.sharedMesh.name + ")");
                    fixedCount++;
                }
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (fixedCount > 0 && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + string.Format(
            " === 完了: {0} 件のマテリアル過剰を修正しました ===", fixedCount));

        if (fixedCount > 0)
        {
            Debug.Log(LogPrefix + " シーンを保存して再ビルドすると警告が消えます (Ctrl+S)。");
        }
        else
        {
            Debug.Log(LogPrefix + " マテリアル過剰は見つかりませんでした。");
        }
    }

    // ──────────────────────────────────────────────
    //  不可視コライダー診断
    //  MeshRenderer のない（見えない）オブジェクトにコライダーがある場合を報告する
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Diagnose Invisible Blockers")]
    public static void DiagnoseInvisibleBlockers()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === 不可視コライダー診断を開始します ===");

        int suspectCount  = 0;
        int totalColliders = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null) continue;
                totalColliders++;

                GameObject go = col.gameObject;

                // 自身 + 子に MeshRenderer が存在するか確認
                bool hasVisibleMesh = go.GetComponent<MeshRenderer>() != null
                                   || go.GetComponentInChildren<MeshRenderer>(true) != null;

                // 自身 + 子に MeshFilter が存在するか確認
                bool hasMeshFilter  = go.GetComponent<MeshFilter>() != null
                                   || go.GetComponentInChildren<MeshFilter>(true) != null;

                if (!hasVisibleMesh && !hasMeshFilter)
                {
                    string colType = col.GetType().Name;
                    bool isNearStairs = IsNearStairKeyword(go);
                    string tag = isNearStairs ? " [★ 階段付近]" : "";

                    Debug.LogWarning(LogPrefix
                        + " [不可視ブロッカー候補]" + tag + " "
                        + colType + " on `" + GetPath(go) + "`"
                        + " isTrigger=" + col.isTrigger);
                    suspectCount++;
                }
            }
        }

        Debug.Log(LogPrefix + string.Format(
            " === 診断完了: 合計 {0} コライダー中、不可視ブロッカー候補 {1} 件 ===",
            totalColliders, suspectCount));

        if (suspectCount > 0)
        {
            Debug.LogWarning(LogPrefix
                + " `ABI/Physics/Remove Invisible Non-Mesh Colliders` で非メッシュ型（Box/Sphere/Capsule）の不可視コライダーを削除できます。"
                + " ★マーク付きは階段付近のオブジェクト名と一致しており特に要確認です。");
        }
        else
        {
            Debug.Log(LogPrefix + " 不可視コライダーは見つかりませんでした。");
        }
    }

    // ──────────────────────────────────────────────
    //  不可視 Box/Sphere/Capsule コライダー削除
    //  MeshRenderer も MeshFilter もないオブジェクトにある
    //  非メッシュ型コライダーは通常「見えない壁」になるため削除対象とする。
    //  MeshCollider は意図的な床・壁コライダーの可能性があるため除外。
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Remove Invisible Non-Mesh Colliders")]
    public static void RemoveInvisibleNonMeshColliders()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === 不可視 Box/Sphere/Capsule コライダー削除を開始します ===");
        int removedCount = 0;

        Undo.SetCurrentGroupName("ABI: Remove Invisible Non-Mesh Colliders");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null) continue;

                // MeshCollider はスキップ（意図的な構造コライダーの可能性が高い）
                if (col is MeshCollider) continue;

                GameObject go = col.gameObject;

                bool hasVisibleMesh = go.GetComponent<MeshRenderer>() != null
                                   || go.GetComponentInChildren<MeshRenderer>(true) != null;
                bool hasMeshFilter  = go.GetComponent<MeshFilter>() != null
                                   || go.GetComponentInChildren<MeshFilter>(true) != null;

                if (!hasVisibleMesh && !hasMeshFilter)
                {
                    string colType = col.GetType().Name;
                    Debug.LogWarning(LogPrefix + " 削除: " + colType + " on `" + GetPath(go) + "`");
                    Undo.DestroyObjectImmediate(col);
                    removedCount++;
                }
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (removedCount > 0 && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + " === 不可視コライダー削除完了: " + removedCount + " 件 ===");

        if (removedCount > 0)
        {
            Debug.Log(LogPrefix + " シーンを保存して Play モードでテストしてください (Ctrl+S)。"
                + " 削除しすぎた場合は Ctrl+Z で Undo できます。");
        }
    }

    // ──────────────────────────────────────────────
    //  プリミティブ Plane コライダー診断
    //  "Plane" "Plane (N)" という名前のオブジェクトに
    //  MeshCollider が付いている場合、傾き・位置を報告する。
    //  傾いた Plane は「見えない壁」や「黒い壁」の原因になる。
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Diagnose Primitive Plane Colliders")]
    public static void DiagnosePrimitivePlaneColliders()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === プリミティブ Plane コライダー診断を開始します ===");

        int total    = 0;
        int tiltedWall = 0;  // 傾いた壁 Plane（黒い壁の原因）
        int nearStair  = 0;  // 階段付近の Plane（見えない壁の原因）

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null) continue;
                GameObject go = mf.gameObject;

                // 名前が "Plane" または "Plane (N)" の形式
                bool isPlane = go.name == "Plane" ||
                               (go.name.StartsWith("Plane (") && go.name.EndsWith(")"));
                if (!isPlane) continue;

                Collider col = go.GetComponent<Collider>();
                if (col == null) continue;

                total++;
                Vector3 worldPos = go.transform.position;
                Vector3 euler    = go.transform.eulerAngles;

                // X または Z の傾き（回転）が 15° 以上なら「壁」扱い
                float tiltX = Mathf.Min(euler.x, 360f - euler.x);
                float tiltZ = Mathf.Min(euler.z, 360f - euler.z);
                bool isTilted = tiltX > 15f || tiltZ > 15f;

                // 階段付近 Y 範囲（2F→3F 階段の典型的高さ帯：4m〜9m）
                bool isAtStairHeight = worldPos.y >= 3.5f && worldPos.y <= 9.5f;

                string info = string.Format(
                    " `{0}` pos=({1:F2},{2:F2},{3:F2}) euler=({4:F1},{5:F1},{6:F1}) enabled={7}",
                    GetPath(go),
                    worldPos.x, worldPos.y, worldPos.z,
                    euler.x, euler.y, euler.z,
                    col.enabled);

                if (isTilted)
                {
                    tiltedWall++;
                    Debug.LogWarning(LogPrefix + " [★傾き壁] tiltX=" + tiltX.ToString("F1") + "° tiltZ=" + tiltZ.ToString("F1") + "°" + info
                        + "\n  → 背面カリングで黒い壁になる可能性。`ABI/Physics/Fix Tilted Plane Walls` で無効化できます。");
                }
                else if (isAtStairHeight)
                {
                    nearStair++;
                    Debug.LogWarning(LogPrefix + " [階段高さ帯] " + info
                        + "\n  → 階段の入口を塞ぐ可能性。コライダーのみ無効化してください。");
                }
                else
                {
                    Debug.Log(LogPrefix + " [正常]" + info);
                }
            }
        }

        Debug.Log(LogPrefix + string.Format(
            " === 診断完了: 合計={0}枚, 傾き壁={1}枚, 階段高さ帯={2}枚 ===",
            total, tiltedWall, nearStair));

        if (tiltedWall > 0)
        {
            Debug.LogWarning(LogPrefix + " `ABI/Physics/Fix Tilted Plane Walls` を実行すると傾いた Plane を非アクティブにできます。");
        }
    }

    // ──────────────────────────────────────────────
    //  傾いた Plane 壁を非アクティブにする
    //  （黒い壁 & 見えない壁の主な原因を一括修正）
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Fix Tilted Plane Walls")]
    public static void FixTiltedPlaneWalls()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === 傾き Plane 壁の修正を開始します ===");
        int fixedCount = 0;

        Undo.SetCurrentGroupName("ABI: Fix Tilted Plane Walls");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null) continue;
                GameObject go = mf.gameObject;

                bool isPlane = go.name == "Plane" ||
                               (go.name.StartsWith("Plane (") && go.name.EndsWith(")"));
                if (!isPlane) continue;

                Collider col = go.GetComponent<Collider>();
                if (col == null) continue;

                Vector3 euler = go.transform.eulerAngles;
                float tiltX = Mathf.Min(euler.x, 360f - euler.x);
                float tiltZ = Mathf.Min(euler.z, 360f - euler.z);
                bool isTilted = tiltX > 15f || tiltZ > 15f;

                if (!isTilted) continue;

                // 非アクティブにする（Undo 対応）
                Undo.RecordObject(go, "Deactivate Tilted Plane");
                go.SetActive(false);
                fixedCount++;

                Debug.LogWarning(LogPrefix + " 非アクティブ化: " + GetPath(go)
                    + string.Format(" tiltX={0:F1}° tiltZ={1:F1}°", tiltX, tiltZ));
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (fixedCount > 0 && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + " === 傾き Plane 壁修正完了: " + fixedCount + " 件非アクティブ ===");

        if (fixedCount > 0)
        {
            Debug.Log(LogPrefix + " シーンを保存して Play モードでテストしてください。元に戻す場合は Ctrl+Z。");
        }
    }

    // ──────────────────────────────────────────────
    //  階段入口付近の Plane コライダーを無効化
    //  （水平 Plane の MeshCollider エッジが階段入口を
    //   塞いでいる場合の修正）
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Fix Stair Entrance Plane Colliders")]
    public static void FixStairEntrancePlaneColliders()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === 階段入口 Plane コライダー修正を開始します ===");
        int fixedCount = 0;

        Undo.SetCurrentGroupName("ABI: Fix Stair Entrance Plane Colliders");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null) continue;
                GameObject go = mf.gameObject;

                bool isPlane = go.name == "Plane" ||
                               (go.name.StartsWith("Plane (") && go.name.EndsWith(")"));
                if (!isPlane) continue;

                Collider col = go.GetComponent<Collider>();
                if (col == null || !col.enabled) continue;

                Vector3 euler  = go.transform.eulerAngles;
                float tiltX = Mathf.Min(euler.x, 360f - euler.x);
                float tiltZ = Mathf.Min(euler.z, 360f - euler.z);
                bool isHorizontal = tiltX <= 15f && tiltZ <= 15f;
                if (!isHorizontal) continue;  // 傾き壁は別ツールで処理

                Vector3 pos = go.transform.position;
                // 2F〜3F の高さ帯（3.5m〜9.5m）にある水平 Plane は
                // 階段入口を塞ぐリスクがあるため MeshCollider を無効化
                bool isAtStairHeight = pos.y >= 3.5f && pos.y <= 9.5f;
                if (!isAtStairHeight) continue;

                Undo.RecordObject(col, "Disable Plane Collider");
                col.enabled = false;
                fixedCount++;

                Debug.LogWarning(LogPrefix + " コライダー無効化: " + GetPath(go)
                    + string.Format(" pos=({0:F2},{1:F2},{2:F2})", pos.x, pos.y, pos.z));
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (fixedCount > 0 && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(LogPrefix + " === 階段入口 Plane コライダー修正完了: " + fixedCount + " 件無効化 ===");

        if (fixedCount > 0)
        {
            Debug.Log(LogPrefix + " 2F・3F の Plane MeshCollider を無効化しました。"
                + " ビジュアルは維持されます。Ctrl+Z で元に戻せます。");
        }
    }

    // ──────────────────────────────────────────────
    //  FBX インポート設定で Generate Colliders をオン
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Physics/Enable Generate Colliders on FBX (SpaceNightClub)")]
    public static void EnableFBXColliders()
    {
        Debug.Log(LogPrefix + " === FBX Generate Colliders 設定を開始します ===");
        int fixedCount = 0;

        // SpaceNightClub フォルダ内の FBX を全て検索
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/SpaceNightClub" });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.ToLower().EndsWith(".fbx")) continue;

            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) continue;

            // 構造物キーワードを含む FBX のみ Generate Colliders を有効化
            string fileName = System.IO.Path.GetFileNameWithoutExtension(path);
            if (!IsStructural(fileName)) continue;

            if (!importer.addCollider)
            {
                importer.addCollider = true;
                importer.SaveAndReimport();
                fixedCount++;
                Debug.Log(LogPrefix + " Generate Colliders ON: " + path);
            }
        }

        Debug.Log(LogPrefix + " === FBX 設定完了: " + fixedCount + " 件更新 ===");

        if (fixedCount > 0)
        {
            Debug.Log(LogPrefix + " その後 ABI/Physics/Add Missing Colliders を実行してください。");
        }
    }

    // ──────────────────────────────────────────────
    //  ヘルパー
    // ──────────────────────────────────────────────
    private static bool IsStructural(string name)
    {
        foreach (string kw in StructuralKeywords)
        {
            if (name.Contains(kw)) return true;
        }
        return false;
    }

    private static readonly string[] StairProximityKeywords = new string[]
    {
        "Stair", "stair", "Step", "Ramp", "2F", "3F", "Floor2", "Floor3",
        "Level2", "Level3", "Second", "Third", "Landing", "Corridor", "Hallway",
    };

    /// <summary>
    /// 自身または祖先のオブジェクト名に階段・フロア関連キーワードが含まれるか
    /// </summary>
    private static bool IsNearStairKeyword(GameObject go)
    {
        Transform t = go.transform;
        while (t != null)
        {
            foreach (string kw in StairProximityKeywords)
            {
                if (t.name.Contains(kw)) return true;
            }
            t = t.parent;
        }
        return false;
    }

    private static bool IsDecorative(string name)
    {
        foreach (string kw in DecorativeKeywords)
        {
            if (name.Contains(kw)) return true;
        }
        return false;
    }

    private static string GetPath(GameObject go)
    {
        if (go == null) return "(null)";
        string path = go.name;
        Transform p = go.transform.parent;
        while (p != null) { path = p.name + "/" + path; p = p.parent; }
        return path;
    }
}
