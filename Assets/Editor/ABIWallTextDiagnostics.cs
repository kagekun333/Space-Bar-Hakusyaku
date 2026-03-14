using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 壁文字（Glow / Neon / テキスト系）オブジェクトの状態を診断する Editor ツール。
/// 「動いているもの」と「止まっているもの」の差分を一覧化する。
/// </summary>
public static class ABIWallTextDiagnostics
{
    private const string LogPrefix = "[ABI/壁文字診断]";
    private const string MenuDiagnose = "ABI/Event/壁文字・アニメ診断";

    [MenuItem(MenuDiagnose)]
    public static void DiagnoseWallText()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブなシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === 壁文字・アニメーション診断を開始します ===");

        // 1. Animator を持つ全オブジェクトを診断
        DiagnoseAnimators(scene);

        // 2. スクリプトアニメーション（ARotationLoop 等）を診断
        DiagnoseScriptAnimations(scene);

        // 3. Glow / Emission マテリアルの差異を診断
        DiagnoseGlowMaterials(scene);

        Debug.Log(LogPrefix + " === 診断完了 ===");
    }

    private static void DiagnoseAnimators(Scene scene)
    {
        List<Animator> animators = FindAllInScene<Animator>(scene);
        if (animators.Count == 0)
        {
            Debug.Log(LogPrefix + " Animator コンポーネント: なし");
            return;
        }

        Debug.Log(LogPrefix + " --- Animator 一覧 (" + animators.Count + " 件) ---");

        int stoppedCount = 0;
        foreach (Animator anim in animators)
        {
            if (anim == null) continue;

            bool isActive = anim.gameObject.activeInHierarchy;
            bool isEnabled = anim.enabled;
            bool hasController = anim.runtimeAnimatorController != null;
            float speed = anim.speed;

            string status = "";
            bool isStopped = false;

            if (!isActive)
            {
                status += " [GameObject非アクティブ]";
                isStopped = true;
            }
            if (!isEnabled)
            {
                status += " [Animator無効]";
                isStopped = true;
            }
            if (!hasController)
            {
                status += " [Controller未設定]";
                isStopped = true;
            }
            if (speed < 0.001f)
            {
                status += " [speed=" + speed.ToString("F3") + "]";
                isStopped = true;
            }

            if (isStopped)
            {
                stoppedCount++;
                Debug.LogWarning(LogPrefix + "   停止: " + GetPath(anim.gameObject) + status);
            }
            else
            {
                Debug.Log(LogPrefix + "   動作中: " + GetPath(anim.gameObject) + " (speed=" + speed.ToString("F2") + ")");
            }
        }

        if (stoppedCount > 0)
        {
            Debug.LogWarning(LogPrefix + " 停止中の Animator: " + stoppedCount + " / " + animators.Count);
        }
        else
        {
            Debug.Log(LogPrefix + " 全 Animator 動作中: " + animators.Count + " 件");
        }
    }

    private static void DiagnoseScriptAnimations(Scene scene)
    {
        // ARotationLoop
        var rotations = FindAllInScene<MyGameNamespace.ARotationLoop>(scene);
        if (rotations.Count > 0)
        {
            Debug.Log(LogPrefix + " --- ARotationLoop 一覧 (" + rotations.Count + " 件) ---");
            foreach (var r in rotations)
            {
                if (r == null) continue;
                bool ok = r.enabled && r.gameObject.activeInHierarchy;
                string msg = ok ? "動作中" : "停止";
                string detail = " enabled=" + r.enabled + " active=" + r.gameObject.activeInHierarchy + " speed=" + r.rotationSpeed;
                if (ok)
                    Debug.Log(LogPrefix + "   " + msg + ": " + GetPath(r.gameObject) + detail);
                else
                    Debug.LogWarning(LogPrefix + "   " + msg + ": " + GetPath(r.gameObject) + detail);
            }
        }

        // ADiscoClubRotator
        var discos = FindAllInScene<MyGameNamespace.ADiscoClubRotator>(scene);
        if (discos.Count > 0)
        {
            Debug.Log(LogPrefix + " --- ADiscoClubRotator 一覧 (" + discos.Count + " 件) ---");
            foreach (var d in discos)
            {
                if (d == null) continue;
                bool ok = d.enabled && d.gameObject.activeInHierarchy;
                string msg = ok ? "動作中" : "停止";
                if (ok)
                    Debug.Log(LogPrefix + "   " + msg + ": " + GetPath(d.gameObject));
                else
                    Debug.LogWarning(LogPrefix + "   " + msg + ": " + GetPath(d.gameObject));
            }
        }

        // ASpotlightRotation
        var spotlights = FindAllInScene<MyGameNamespace.ASpotlightRotation>(scene);
        if (spotlights.Count > 0)
        {
            Debug.Log(LogPrefix + " --- ASpotlightRotation 一覧 (" + spotlights.Count + " 件) ---");
            foreach (var s in spotlights)
            {
                if (s == null) continue;
                bool ok = s.enabled && s.gameObject.activeInHierarchy;
                string msg = ok ? "動作中" : "停止";
                if (ok)
                    Debug.Log(LogPrefix + "   " + msg + ": " + GetPath(s.gameObject));
                else
                    Debug.LogWarning(LogPrefix + "   " + msg + ": " + GetPath(s.gameObject));
            }
        }

        // ALightFlickering
        var flickerings = FindAllInScene<MyGameNamespace.ALightFlickering>(scene);
        if (flickerings.Count > 0)
        {
            Debug.Log(LogPrefix + " --- ALightFlickering 一覧 (" + flickerings.Count + " 件) ---");
            foreach (var f in flickerings)
            {
                if (f == null) continue;
                bool ok = f.enabled && f.gameObject.activeInHierarchy;
                string msg = ok ? "動作中" : "停止";
                if (ok)
                    Debug.Log(LogPrefix + "   " + msg + ": " + GetPath(f.gameObject));
                else
                    Debug.LogWarning(LogPrefix + "   " + msg + ": " + GetPath(f.gameObject));
            }
        }
    }

    private static void DiagnoseGlowMaterials(Scene scene)
    {
        Debug.Log(LogPrefix + " --- Emission / Glow マテリアル差異チェック ---");

        List<Renderer> renderers = FindAllInScene<Renderer>(scene);
        Dictionary<string, List<string>> materialGroups = new Dictionary<string, List<string>>();

        foreach (Renderer rend in renderers)
        {
            if (rend == null) continue;
            Material[] mats = rend.sharedMaterials;
            if (mats == null) continue;

            foreach (Material mat in mats)
            {
                if (mat == null) continue;
                string matName = mat.name;

                // Glow / Neon / Emission 系のみ対象
                string lower = matName.ToLowerInvariant();
                if (!lower.Contains("glow") && !lower.Contains("neon") && !lower.Contains("emission") && !lower.Contains("text"))
                    continue;

                if (!materialGroups.ContainsKey(matName))
                {
                    materialGroups[matName] = new List<string>();
                }
                materialGroups[matName].Add(GetPath(rend.gameObject));
            }
        }

        if (materialGroups.Count == 0)
        {
            Debug.Log(LogPrefix + " Glow/Neon/Emission 系マテリアルは見つかりませんでした。");
            return;
        }

        foreach (var kvp in materialGroups)
        {
            Debug.Log(LogPrefix + "   マテリアル「" + kvp.Key + "」使用箇所: " + kvp.Value.Count + " 件");
            // 最大5件表示
            int show = Mathf.Min(kvp.Value.Count, 5);
            for (int i = 0; i < show; i++)
            {
                Debug.Log(LogPrefix + "     - " + kvp.Value[i]);
            }
            if (kvp.Value.Count > show)
            {
                Debug.Log(LogPrefix + "     ... 他 " + (kvp.Value.Count - show) + " 件");
            }
        }
    }

    private static List<T> FindAllInScene<T>(Scene scene) where T : Component
    {
        List<T> results = new List<T>();
        if (!scene.IsValid() || !scene.isLoaded) return results;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null) continue;
            T[] components = roots[i].GetComponentsInChildren<T>(true);
            if (components != null)
            {
                results.AddRange(components);
            }
        }

        return results;
    }

    private static string GetPath(GameObject go)
    {
        if (go == null) return "(null)";
        string path = go.name;
        Transform parent = go.transform.parent;
        while (parent != null)
        {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }
        return path;
    }
}
