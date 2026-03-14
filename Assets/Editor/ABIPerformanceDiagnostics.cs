using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Space Bar Hakusyaku VR パフォーマンス診断・修復ツール。
/// かくつきの原因となるライト設定・シャドウ・コライダーを一括診断・修正する。
///
/// [使い方]
///   ABI → Performance → Diagnose VR Performance : 問題を Console に出力（変更なし）
///   ABI → Performance → Fix VR Performance      : 重い設定を自動修正
/// </summary>
public static class ABIPerformanceDiagnostics
{
    private const string LogPrefix = "[ABI/Performance]";

    // ──────────────────────────────────────────────
    //  診断（読み取り専用）
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Performance/Diagnose VR Performance")]
    public static void DiagnosePerformance()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === VR パフォーマンス診断 開始 ===");
        int issueCount = 0;

        issueCount += DiagnoseLights(scene);
        issueCount += DiagnosePhysics(scene);
        issueCount += DiagnoseURPAsset();

        if (issueCount == 0)
        {
            Debug.Log(LogPrefix + " === 診断完了: 重大な問題は検出されませんでした ===");
        }
        else
        {
            Debug.LogWarning(LogPrefix + string.Format(
                " === 診断完了: {0} 件の問題を検出しました。`ABI/Performance/Fix VR Performance` で自動修正できます ===",
                issueCount));
        }
    }

    // ──────────────────────────────────────────────
    //  一括修復
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Performance/Fix VR Performance")]
    public static void FixPerformance()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === VR パフォーマンス修復 開始 ===");
        int fixCount = 0;

        fixCount += FixLights(scene);
        fixCount += FixURPAsset();

        if (fixCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log(LogPrefix + string.Format(
                " === 修復完了: {0} 件を修正しました。シーンを保存して再ビルドしてください (Ctrl+S) ===",
                fixCount));
        }
        else
        {
            Debug.Log(LogPrefix + " === 修復完了: 自動修正対象はありませんでした ===");
        }

        // 修復後に再診断
        DiagnosePerformance();
    }

    // ──────────────────────────────────────────────
    //  ライト診断
    // ──────────────────────────────────────────────
    private static int DiagnoseLights(Scene scene)
    {
        int issues = 0;
        int realtimeShadowCount = 0;
        int realtimeLightCount  = 0;
        var heavyLights = new List<Light>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
            {
                if (light == null) continue;
                if (light.type == LightType.Directional) continue; // Directional は許容

                if (light.lightmapBakeType == LightmapBakeType.Realtime
                    || light.lightmapBakeType == LightmapBakeType.Mixed)
                {
                    realtimeLightCount++;
                    if (light.shadows != LightShadows.None)
                    {
                        realtimeShadowCount++;
                        heavyLights.Add(light);
                    }
                }
            }
        }

        Debug.Log(LogPrefix + string.Format(
            " ライト: リアルタイム={0}個, シャドウあり={1}個",
            realtimeLightCount, realtimeShadowCount));

        if (realtimeShadowCount > 2)
        {
            Debug.LogWarning(LogPrefix + string.Format(
                " シャドウ付きリアルタイムライトが {0} 個あります（VR推奨: 2個以下）。"
                + " → `Fix VR Performance` で Shadow=None に一括設定します。",
                realtimeShadowCount));

            foreach (Light l in heavyLights)
            {
                Debug.LogWarning(LogPrefix + "   重い: " + GetPath(l.gameObject)
                    + " type=" + l.type + " shadow=" + l.shadows
                    + " bakeType=" + l.lightmapBakeType);
            }
            issues++;
        }

        if (realtimeLightCount > 8)
        {
            Debug.LogWarning(LogPrefix + string.Format(
                " リアルタイムライトが {0} 個あります（VR推奨: 8個以下）。"
                + " できる限りライトをBakedに変更してください。",
                realtimeLightCount));
            issues++;
        }

        return issues;
    }

    // ──────────────────────────────────────────────
    //  物理（コライダー）診断
    // ──────────────────────────────────────────────
    private static int DiagnosePhysics(Scene scene)
    {
        int issues = 0;
        int nonConvexMeshCount = 0;
        int convexMeshCount    = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshCollider mc in root.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc == null) continue;
                if (mc.convex) convexMeshCount++;
                else           nonConvexMeshCount++;
            }
        }

        Debug.Log(LogPrefix + string.Format(
            " MeshCollider: 非Convex={0}個, Convex={1}個（合計={2}）",
            nonConvexMeshCount, convexMeshCount, nonConvexMeshCount + convexMeshCount));

        if (nonConvexMeshCount > 50)
        {
            Debug.LogWarning(LogPrefix + string.Format(
                " 非Convex MeshCollider が {0} 個あります（PhysX 負荷の原因）。"
                + " 壁・床・構造物は問題ありませんが、小物に非Convexは避けてください。",
                nonConvexMeshCount));
            issues++;
        }

        return issues;
    }

    // ──────────────────────────────────────────────
    //  URP アセット診断
    // ──────────────────────────────────────────────
    private static int DiagnoseURPAsset()
    {
        int issues = 0;

        UniversalRenderPipelineAsset urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urpAsset == null)
        {
            Debug.LogWarning(LogPrefix + " URP アセットを取得できません（URP プロジェクトではない可能性）。");
            return 0;
        }

        Debug.Log(LogPrefix + " URP アセット: " + urpAsset.name);

        // 追加ライトのシャドウ（最も重い設定）
        // SerializedObject 経由で内部フィールドにアクセス
        SerializedObject so = new SerializedObject(urpAsset);

        SerializedProperty addLightShadow = so.FindProperty("m_AdditionalLightShadowsSupported");
        if (addLightShadow != null && addLightShadow.boolValue)
        {
            Debug.LogError(LogPrefix
                + " [重大] 追加ライトのシャドウが有効です (`m_AdditionalLightShadowsSupported=true`)。"
                + " ナイトクラブの多数のライトに影を計算するため、VR フレームレートが壊滅的になります。"
                + " → `Fix VR Performance` で無効化します。");
            issues++;
        }
        else
        {
            Debug.Log(LogPrefix + " OK: 追加ライトのシャドウは無効です。");
        }

        SerializedProperty shadowDist = so.FindProperty("m_ShadowDistance");
        if (shadowDist != null && shadowDist.floatValue > 25f)
        {
            Debug.LogWarning(LogPrefix + string.Format(
                " シャドウ距離が {0:F0}m です（室内 VR 推奨: 20m 以下）。",
                shadowDist.floatValue));
            issues++;
        }

        SerializedProperty cascadeCount = so.FindProperty("m_ShadowCascadeCount");
        if (cascadeCount != null && cascadeCount.intValue > 2)
        {
            Debug.LogWarning(LogPrefix + string.Format(
                " シャドウカスケード数が {0} です（VR 推奨: 2 以下）。",
                cascadeCount.intValue));
            issues++;
        }

        SerializedProperty softShadow = so.FindProperty("m_SoftShadowsSupported");
        if (softShadow != null && softShadow.boolValue)
        {
            Debug.LogWarning(LogPrefix + " ソフトシャドウが有効です。VR では無効化を推奨。");
            issues++;
        }

        SerializedProperty mainShadowRes = so.FindProperty("m_MainLightShadowmapResolution");
        if (mainShadowRes != null && mainShadowRes.intValue > 1024)
        {
            Debug.LogWarning(LogPrefix + string.Format(
                " メインライトのシャドウ解像度が {0} です（VR 推奨: 1024）。",
                mainShadowRes.intValue));
            issues++;
        }

        return issues;
    }

    // ──────────────────────────────────────────────
    //  ライト修復
    // ──────────────────────────────────────────────
    private static int FixLights(Scene scene)
    {
        int fixes = 0;

        Undo.SetCurrentGroupName("ABI: Fix VR Lights");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
            {
                if (light == null) continue;
                if (light.type == LightType.Directional) continue;

                bool isMixed    = light.lightmapBakeType == LightmapBakeType.Mixed;
                bool isRealtime = light.lightmapBakeType == LightmapBakeType.Realtime;

                if ((isMixed || isRealtime) && light.shadows != LightShadows.None)
                {
                    Undo.RecordObject(light, "Remove VR light shadow");
                    light.shadows = LightShadows.None;
                    Debug.Log(LogPrefix + " 修正: シャドウ無効化 → " + GetPath(light.gameObject)
                        + " type=" + light.type);
                    fixes++;
                }
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        if (fixes > 0)
        {
            Debug.Log(LogPrefix + string.Format(
                " {0} 個のライトのシャドウを無効化しました。", fixes));
        }

        return fixes;
    }

    // ──────────────────────────────────────────────
    //  URP アセット修復
    // ──────────────────────────────────────────────
    private static int FixURPAsset()
    {
        int fixes = 0;

        UniversalRenderPipelineAsset urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urpAsset == null)
        {
            Debug.LogWarning(LogPrefix + " URP アセットを取得できません。");
            return 0;
        }

        SerializedObject so = new SerializedObject(urpAsset);
        bool changed = false;

        // 追加ライトのシャドウ → 無効
        SerializedProperty addLightShadow = so.FindProperty("m_AdditionalLightShadowsSupported");
        if (addLightShadow != null && addLightShadow.boolValue)
        {
            addLightShadow.boolValue = false;
            changed = true;
            fixes++;
            Debug.Log(LogPrefix + " 修正: 追加ライトのシャドウ → 無効 (最重要)");
        }

        // シャドウ距離 → 20m
        SerializedProperty shadowDist = so.FindProperty("m_ShadowDistance");
        if (shadowDist != null && shadowDist.floatValue > 25f)
        {
            shadowDist.floatValue = 20f;
            changed = true;
            fixes++;
            Debug.Log(LogPrefix + " 修正: シャドウ距離 → 20m");
        }

        // シャドウカスケード → 2
        SerializedProperty cascadeCount = so.FindProperty("m_ShadowCascadeCount");
        if (cascadeCount != null && cascadeCount.intValue > 2)
        {
            cascadeCount.intValue = 2;
            changed = true;
            fixes++;
            Debug.Log(LogPrefix + " 修正: シャドウカスケード → 2");
        }

        // ソフトシャドウ → 無効
        SerializedProperty softShadow = so.FindProperty("m_SoftShadowsSupported");
        if (softShadow != null && softShadow.boolValue)
        {
            softShadow.boolValue = false;
            changed = true;
            fixes++;
            Debug.Log(LogPrefix + " 修正: ソフトシャドウ → 無効");
        }

        // メインライトのシャドウ解像度 → 1024
        SerializedProperty mainShadowRes = so.FindProperty("m_MainLightShadowmapResolution");
        if (mainShadowRes != null && mainShadowRes.intValue > 1024)
        {
            mainShadowRes.intValue = 1024;
            changed = true;
            fixes++;
            Debug.Log(LogPrefix + " 修正: メインライトのシャドウ解像度 → 1024");
        }

        if (changed)
        {
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(urpAsset);
            AssetDatabase.SaveAssetIfDirty(urpAsset);
            Debug.Log(LogPrefix + " URP アセットを保存しました: " + AssetDatabase.GetAssetPath(urpAsset));
        }

        return fixes;
    }

    // ──────────────────────────────────────────────
    //  ヘルパー
    // ──────────────────────────────────────────────
    private static string GetPath(GameObject go)
    {
        if (go == null) return "(null)";
        string path = go.name;
        Transform p = go.transform.parent;
        while (p != null) { path = p.name + "/" + path; p = p.parent; }
        return path;
    }
}
