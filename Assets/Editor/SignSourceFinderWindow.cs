// ============================================================
//  SignSourceFinderWindow.cs
//  作成場所: Assets/Editor/SignSourceFinderWindow.cs
//
//  目的:
//    ABI_Event_Main シーン内の看板・発光文字・デカール・映像投影源を
//    一覧化する EditorWindow。
//    既存の ABI ツール群と衝突しないよう、独立したクラス名を使用。
//
//  メニュー: ABI/Sign/Sign Source Finder
//  Unity 6 (6000.3.x) 対応
// ============================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// シーン内の看板・発光文字・デカール・映像投影の表示源を一覧化する EditorWindow。
/// <para>Menu: ABI/Sign/Sign Source Finder</para>
/// </summary>
public class SignSourceFinderWindow : EditorWindow
{
    // =========================================================
    //  データモデル
    // =========================================================

    /// <summary>スキャンで検出した1エントリ分の情報。</summary>
    private class ScanEntry
    {
        public GameObject obj;
        public string hierarchyPath;
        public string componentType;
        public string[] materialNames  = Array.Empty<string>();
        public string[] shaderNames    = Array.Empty<string>();
        public string[] textureNames   = Array.Empty<string>();
        public bool isActive;
        public bool isPrefabInstance;
        public string rawText;          // TextMesh / TMP から取得したテキスト内容
        public bool isSuspected;        // キーワード一致フラグ
        public string suspectedReason;  // 一致理由(複数時はカンマ区切り)
    }

    // =========================================================
    //  定数・キーワード定義
    // =========================================================

    private const string LogPrefix          = "[SignSourceFinder]";
    private const string TargetMaterialName = "MI_DecalClubPink";
    private const string CsvOutputDir       = "Assets/_Reports/SignSourceFinder";

    /// <summary>
    /// 看板・サイン系として疑うキーワード一覧(すべて小文字)。
    /// オブジェクト名・マテリアル名・テクスチャ名・テキスト内容に対して照合する。
    /// </summary>
    private static readonly string[] Keywords =
    {
        "space", "night", "club", "hakusyaku", "logo",
        "decal", "neon", "sign", "screen", "video",
        "glow", "emission", "billboard", "banner", "adver"
    };

    // =========================================================
    //  オプショナルコンポーネント型 (reflection で解決)
    // =========================================================

    // TextMeshPro は Unity 6 の ugui 2.0 に同梱されているが、
    // ビルド環境によって Assembly 名が異なる場合があるため reflection で取得する。
    private static readonly Type TmpTextType;
    private static readonly Type TmpUGUIType;

    // URP DecalProjector (Unity 6 URP)
    private static readonly Type DecalProjectorType;

    static SignSourceFinderWindow()
    {
        TmpTextType = ResolveType(
            "TMPro.TextMeshPro, Unity.TextMeshPro",
            "TMPro.TextMeshPro, com.unity.ugui.TextMeshPro",
            "TMPro.TextMeshPro");

        TmpUGUIType = ResolveType(
            "TMPro.TextMeshProUGUI, Unity.TextMeshPro",
            "TMPro.TextMeshProUGUI, com.unity.ugui.TextMeshPro",
            "TMPro.TextMeshProUGUI");

        DecalProjectorType = ResolveType(
            "UnityEngine.Rendering.Universal.DecalProjector, Unity.RenderPipelines.Universal.Runtime",
            "UnityEngine.Rendering.Universal.DecalProjector");
    }

    private static Type ResolveType(params string[] candidateNames)
    {
        foreach (var name in candidateNames)
        {
            var t = Type.GetType(name);
            if (t != null) return t;
        }
        return null;
    }

    // =========================================================
    //  ウィンドウ状態
    // =========================================================

    private List<ScanEntry> _entries          = new List<ScanEntry>();
    private Vector2          _scrollPos;
    private bool             _filterSuspectedOnly = false;
    private bool             _hasScanned          = false;
    private string           _statusMessage       = "";
    private MessageType      _statusType          = MessageType.Info;

    // GUIStyle キャッシュ
    private GUIStyle _labelWrap;
    private bool     _stylesInitialized = false;

    // =========================================================
    //  メニュー / ウィンドウ開き
    // =========================================================

    [MenuItem("ABI/Sign/Sign Source Finder")]
    public static void Open()
    {
        var win = GetWindow<SignSourceFinderWindow>("Sign Source Finder");
        win.minSize = new Vector2(820, 520);
        win.Show();
    }

    // =========================================================
    //  GUI 描画
    // =========================================================

    private void OnGUI()
    {
        InitStyles();

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("◆ Sign Source Finder", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(
            "アクティブシーン内の看板・発光文字・デカール・映像投影源を一覧化します。",
            EditorStyles.miniLabel);
        EditorGUILayout.Space(6);

        // ── ボタン行
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("▶ Scan Active Scene", GUILayout.Height(28)))
                RunScan();

            if (GUILayout.Button($"🔍 Find {TargetMaterialName}", GUILayout.Height(28)))
                RunFindTargetMaterial();

            using (new EditorGUI.DisabledScope(!_hasScanned))
            {
                if (GUILayout.Button("📄 Export CSV", GUILayout.Height(28)))
                    ExportCsv();
            }
        }

        EditorGUILayout.Space(4);
        _filterSuspectedOnly = EditorGUILayout.ToggleLeft(
            "Only Suspected Sign Sources  (キーワード一致のみ表示)",
            _filterSuspectedOnly);

        if (!string.IsNullOrEmpty(_statusMessage))
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(_statusMessage, _statusType);
        }

        EditorGUILayout.Space(4);

        if (!_hasScanned)
        {
            EditorGUILayout.HelpBox(
                "「Scan Active Scene」または「Find MI_DecalClubPink」をクリックしてスキャンを開始してください。",
                MessageType.None);
            return;
        }

        var displayList = _filterSuspectedOnly
            ? _entries.FindAll(e => e.isSuspected)
            : _entries;

        EditorGUILayout.LabelField(
            $"検出: {_entries.Count} 件   表示: {displayList.Count} 件   " +
            $"要注目: {_entries.FindAll(e => e.isSuspected).Count} 件",
            EditorStyles.miniLabel);

        EditorGUILayout.Space(2);
        DrawTableHeader();

        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
        foreach (var entry in displayList)
            DrawEntry(entry);
        EditorGUILayout.EndScrollView();
    }

    private void InitStyles()
    {
        if (_stylesInitialized) return;
        _labelWrap = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
        _stylesInitialized = true;
    }

    private void DrawTableHeader()
    {
        var headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 10 };
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("⚑",          headerStyle, GUILayout.Width(18));
            GUILayout.Label("Object",      headerStyle, GUILayout.Width(150));
            GUILayout.Label("Component",   headerStyle, GUILayout.Width(120));
            GUILayout.Label("Material / Shader", headerStyle, GUILayout.MinWidth(180));
            GUILayout.Label("Texture",     headerStyle, GUILayout.MinWidth(130));
            GUILayout.Label("Flags",       headerStyle, GUILayout.Width(80));
            GUILayout.Label("操作",        headerStyle, GUILayout.Width(100));
        }
    }

    private void DrawEntry(ScanEntry e)
    {
        var bgOrig = GUI.backgroundColor;
        if (e.isSuspected) GUI.backgroundColor = new Color(1f, 0.88f, 0.65f);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            GUI.backgroundColor = bgOrig;
            using (new EditorGUILayout.HorizontalScope())
            {
                // ⚑ Suspected マーカー
                GUILayout.Label(e.isSuspected ? "●" : "○", GUILayout.Width(18));

                // Object name + hierarchy path
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(150)))
                {
                    EditorGUILayout.LabelField(
                        e.obj ? e.obj.name : "(missing)", EditorStyles.boldLabel,
                        GUILayout.Width(150));
                    EditorGUILayout.LabelField(
                        e.hierarchyPath, EditorStyles.miniLabel, GUILayout.Width(150));
                }

                // Component type
                EditorGUILayout.LabelField(e.componentType, GUILayout.Width(120));

                // Material / Shader 列
                using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(180)))
                {
                    string matStr = e.materialNames.Length > 0
                        ? string.Join("\n", e.materialNames) : "-";
                    string shdStr = e.shaderNames.Length > 0
                        ? string.Join("\n", e.shaderNames) : "-";

                    EditorGUILayout.LabelField(matStr, _labelWrap, GUILayout.MinWidth(180));
                    EditorGUILayout.LabelField(
                        "Shader: " + shdStr, EditorStyles.miniLabel, GUILayout.MinWidth(180));
                    if (!string.IsNullOrEmpty(e.rawText))
                        EditorGUILayout.LabelField(
                            "Text: " + e.rawText, EditorStyles.miniLabel, GUILayout.MinWidth(180));
                }

                // Texture 列
                using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(130)))
                {
                    foreach (var tn in e.textureNames)
                        EditorGUILayout.LabelField(tn, EditorStyles.miniLabel, GUILayout.MinWidth(130));
                }

                // Flags 列
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(80)))
                {
                    EditorGUILayout.LabelField(
                        e.isActive ? "Active" : "Inactive", EditorStyles.miniLabel, GUILayout.Width(80));
                    EditorGUILayout.LabelField(
                        e.isPrefabInstance ? "Prefab" : "Scene", EditorStyles.miniLabel, GUILayout.Width(80));
                }

                // Ping / Select ボタン
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(100)))
                {
                    if (e.obj)
                    {
                        if (GUILayout.Button("Ping",   GUILayout.Width(46)))
                            EditorGUIUtility.PingObject(e.obj);
                        if (GUILayout.Button("Select", GUILayout.Width(50)))
                            Selection.activeGameObject = e.obj;
                    }
                }
            }

            // 理由行
            if (e.isSuspected && !string.IsNullOrEmpty(e.suspectedReason))
            {
                var reasonStyle = new GUIStyle(EditorStyles.miniLabel)
                    { normal = { textColor = new Color(0.55f, 0.25f, 0f) } };
                EditorGUILayout.LabelField("  理由: " + e.suspectedReason, reasonStyle);
            }
        }

        GUI.backgroundColor = bgOrig;
        EditorGUILayout.Space(1);
    }

    // =========================================================
    //  スキャン: フルスキャン
    // =========================================================

    private void RunScan()
    {
        _entries.Clear();
        _hasScanned = false;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            _statusMessage = "❌ アクティブなシーンが見つかりません。";
            _statusType    = MessageType.Error;
            Debug.LogError(LogPrefix + " アクティブシーンが不正です。");
            return;
        }

        Debug.Log(LogPrefix + " === フルスキャン開始: " + scene.name + " ===");

        int totalObjects = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var tf in root.GetComponentsInChildren<Transform>(includeInactive: true))
            {
                totalObjects++;
                ScanGameObject(tf.gameObject);
            }
        }

        int suspectedCount = _entries.FindAll(e => e.isSuspected).Count;

        // Console に要注目エントリをログ出力
        Debug.Log(LogPrefix + $" スキャン完了: 総オブジェクト {totalObjects} | 検出 {_entries.Count} | 要注目 {suspectedCount}");
        foreach (var e in _entries)
        {
            if (!e.isSuspected) continue;
            Debug.Log(LogPrefix + $" ⚑ {e.hierarchyPath}" +
                      $" | {e.componentType}" +
                      $" | Mat: {string.Join(", ", e.materialNames)}" +
                      $" | 理由: {e.suspectedReason}");
        }

        _hasScanned    = true;
        _statusMessage = $"✅ スキャン完了: {scene.name}  検出 {_entries.Count} 件  要注目 {suspectedCount} 件";
        _statusType    = MessageType.Info;
        Repaint();
    }

    // =========================================================
    //  スキャン: MI_DecalClubPink 専用検索
    // =========================================================

    private void RunFindTargetMaterial()
    {
        _entries.Clear();
        _hasScanned = false;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            _statusMessage = "❌ アクティブなシーンが見つかりません。";
            _statusType    = MessageType.Error;
            return;
        }

        Debug.Log(LogPrefix + $" === {TargetMaterialName} 使用オブジェクト検索 ===");

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(includeInactive: true))
            {
                bool found = false;
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat != null && mat.name.Contains(TargetMaterialName))
                    { found = true; break; }
                }
                if (!found) continue;

                var entry = BuildRendererEntry(r);
                entry.isSuspected    = true;
                entry.suspectedReason = $"ターゲットマテリアル '{TargetMaterialName}' を使用";
                _entries.Add(entry);
                Debug.Log(LogPrefix + $" ✅ 発見: {entry.hierarchyPath}");
            }
        }

        _hasScanned    = true;
        _statusMessage = $"✅ {TargetMaterialName} 使用オブジェクト: {_entries.Count} 件";
        _statusType    = MessageType.Info;
        Repaint();
    }

    // =========================================================
    //  GameObject スキャン (コンポーネント別)
    // =========================================================

    private void ScanGameObject(GameObject go)
    {
        // ── MeshRenderer / SkinnedMeshRenderer
        foreach (var r in go.GetComponents<Renderer>())
        {
            if (r is MeshRenderer || r is SkinnedMeshRenderer)
            {
                var entry = BuildRendererEntry(r);
                entry.isSuspected    = EvaluateSuspected(entry, out string reason);
                entry.suspectedReason = reason;
                _entries.Add(entry);
            }
        }

        // ── TextMesh (Legacy)
        var textMesh = go.GetComponent<TextMesh>();
        if (textMesh != null)
        {
            var entry = BuildTextMeshEntry(go, textMesh);
            entry.isSuspected    = EvaluateSuspected(entry, out string reason);
            entry.suspectedReason = reason;
            _entries.Add(entry);
        }

        // ── TextMeshPro (reflection)
        if (TmpTextType != null)
        {
            var tmp = go.GetComponent(TmpTextType);
            if (tmp != null)
                _entries.Add(BuildTmpEntry(go, tmp, "TextMeshPro"));
        }

        // ── TextMeshProUGUI (reflection)
        if (TmpUGUIType != null)
        {
            var tmp = go.GetComponent(TmpUGUIType);
            if (tmp != null)
                _entries.Add(BuildTmpEntry(go, tmp, "TextMeshProUGUI"));
        }

        // ── RawImage
        var rawImg = go.GetComponent<RawImage>();
        if (rawImg != null)
        {
            var entry = BuildRawImageEntry(go, rawImg);
            entry.isSuspected    = EvaluateSuspected(entry, out string reason);
            entry.suspectedReason = reason;
            _entries.Add(entry);
        }

        // ── Image (UGUI)
        var img = go.GetComponent<Image>();
        if (img != null && img.sprite != null)
        {
            var entry = BuildImageEntry(go, img);
            entry.isSuspected    = EvaluateSuspected(entry, out string reason);
            entry.suspectedReason = reason;
            _entries.Add(entry);
        }

        // ── VideoPlayer
        var vp = go.GetComponent<VideoPlayer>();
        if (vp != null)
        {
            var entry = BuildVideoPlayerEntry(go, vp);
            entry.isSuspected    = EvaluateSuspected(entry, out string reason);
            entry.suspectedReason = reason;
            _entries.Add(entry);
        }

        // ── Animator (Timeline / アニメーション経由で切り替えている可能性を警告)
        var animator = go.GetComponent<Animator>();
        if (animator != null && IsAnimatorSuspected(go, animator))
        {
            var entry = BuildAnimatorEntry(go, animator);
            entry.isSuspected    = true;
            entry.suspectedReason = "Animator を持つオブジェクト (間接的なマテリアル切り替えの可能性)";
            _entries.Add(entry);
        }

        // ── DecalProjector (URP) via reflection
        if (DecalProjectorType != null)
        {
            var decal = go.GetComponent(DecalProjectorType);
            if (decal != null)
            {
                var entry = BuildDecalEntry(go, decal);
                entry.isSuspected    = EvaluateSuspected(entry, out string reason);
                entry.suspectedReason = reason;
                if (entry.suspectedReason.Length == 0)
                    entry.suspectedReason = "DecalProjector を保持";
                entry.isSuspected = true; // DecalProjector は全件報告
                _entries.Add(entry);
            }
        }
    }

    // =========================================================
    //  エントリビルダ
    // =========================================================

    private ScanEntry BuildRendererEntry(Renderer r)
    {
        var matNames = new List<string>();
        var shdNames = new List<string>();
        var texNames = new List<string>();

        foreach (var mat in r.sharedMaterials)
        {
            if (mat == null) continue;
            matNames.Add(mat.name);
            shdNames.Add(mat.shader != null ? mat.shader.name : "-");

            try
            {
                foreach (var prop in mat.GetTexturePropertyNames())
                {
                    var tex = mat.GetTexture(prop);
                    if (tex != null)
                        texNames.Add($"[{prop}] {tex.name}");
                }
            }
            catch { /* shader の都合でプロパティ取得が失敗する場合は無視 */ }
        }

        return new ScanEntry
        {
            obj              = r.gameObject,
            hierarchyPath    = GetHierarchyPath(r.gameObject),
            componentType    = r.GetType().Name,
            isActive         = r.gameObject.activeInHierarchy,
            isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(r.gameObject),
            materialNames    = matNames.ToArray(),
            shaderNames      = shdNames.ToArray(),
            textureNames     = texNames.ToArray(),
        };
    }

    private ScanEntry BuildTextMeshEntry(GameObject go, TextMesh tm)
    {
        var matName = tm.font != null && tm.font.material != null
            ? tm.font.material.name : "-";
        var shdName = tm.font != null && tm.font.material != null
            ? (tm.font.material.shader != null ? tm.font.material.shader.name : "-") : "-";

        return new ScanEntry
        {
            obj              = go,
            hierarchyPath    = GetHierarchyPath(go),
            componentType    = "TextMesh",
            isActive         = go.activeInHierarchy,
            isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(go),
            rawText          = tm.text,
            materialNames    = new[] { matName },
            shaderNames      = new[] { shdName },
            textureNames     = Array.Empty<string>(),
        };
    }

    private ScanEntry BuildTmpEntry(GameObject go, Component tmp, string compType)
    {
        string   text     = "";
        string[] matNames = Array.Empty<string>();
        string[] shdNames = Array.Empty<string>();
        string[] texNames = Array.Empty<string>();

        try
        {
            var textProp = tmp.GetType().GetProperty("text");
            text = textProp?.GetValue(tmp) as string ?? "";

            // fontSharedMaterial は TextMeshPro 独自プロパティ
            var matProp = tmp.GetType().GetProperty("fontSharedMaterial")
                       ?? tmp.GetType().GetProperty("material");
            var mat = matProp?.GetValue(tmp) as Material;
            if (mat != null)
            {
                matNames = new[] { mat.name };
                shdNames = new[] { mat.shader?.name ?? "-" };
                var texList = new List<string>();
                try
                {
                    foreach (var p in mat.GetTexturePropertyNames())
                    {
                        var tex = mat.GetTexture(p);
                        if (tex != null) texList.Add($"[{p}] {tex.name}");
                    }
                }
                catch { }
                texNames = texList.ToArray();
            }
        }
        catch { /* reflection 失敗は無視 */ }

        var entry = new ScanEntry
        {
            obj              = go,
            hierarchyPath    = GetHierarchyPath(go),
            componentType    = compType,
            isActive         = go.activeInHierarchy,
            isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(go),
            rawText          = text,
            materialNames    = matNames,
            shaderNames      = shdNames,
            textureNames     = texNames,
        };
        entry.isSuspected    = EvaluateSuspected(entry, out string reason);
        entry.suspectedReason = reason;
        return entry;
    }

    private ScanEntry BuildRawImageEntry(GameObject go, RawImage ri)
    {
        return new ScanEntry
        {
            obj              = go,
            hierarchyPath    = GetHierarchyPath(go),
            componentType    = "RawImage",
            isActive         = go.activeInHierarchy,
            isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(go),
            materialNames    = ri.material != null ? new[] { ri.material.name } : Array.Empty<string>(),
            shaderNames      = ri.material?.shader != null ? new[] { ri.material.shader.name } : Array.Empty<string>(),
            textureNames     = ri.texture != null ? new[] { ri.texture.name } : Array.Empty<string>(),
        };
    }

    private ScanEntry BuildImageEntry(GameObject go, Image img)
    {
        return new ScanEntry
        {
            obj              = go,
            hierarchyPath    = GetHierarchyPath(go),
            componentType    = "Image(UGUI)",
            isActive         = go.activeInHierarchy,
            isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(go),
            materialNames    = img.material != null ? new[] { img.material.name } : Array.Empty<string>(),
            shaderNames      = img.material?.shader != null ? new[] { img.material.shader.name } : Array.Empty<string>(),
            textureNames     = img.sprite != null ? new[] { img.sprite.name } : Array.Empty<string>(),
        };
    }

    private ScanEntry BuildVideoPlayerEntry(GameObject go, VideoPlayer vp)
    {
        string clipName = vp.clip != null ? vp.clip.name : "(no clip / URL mode)";
        return new ScanEntry
        {
            obj              = go,
            hierarchyPath    = GetHierarchyPath(go),
            componentType    = "VideoPlayer",
            isActive         = go.activeInHierarchy,
            isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(go),
            materialNames    = Array.Empty<string>(),
            shaderNames      = Array.Empty<string>(),
            textureNames     = new[] { clipName },
            rawText          = $"Clip: {clipName}",
        };
    }

    private ScanEntry BuildAnimatorEntry(GameObject go, Animator anim)
    {
        string ctrlName = anim.runtimeAnimatorController != null
            ? anim.runtimeAnimatorController.name : "(no controller)";
        return new ScanEntry
        {
            obj              = go,
            hierarchyPath    = GetHierarchyPath(go),
            componentType    = "Animator",
            isActive         = go.activeInHierarchy,
            isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(go),
            materialNames    = Array.Empty<string>(),
            shaderNames      = Array.Empty<string>(),
            textureNames     = new[] { ctrlName },
            rawText          = $"Controller: {ctrlName}",
        };
    }

    private ScanEntry BuildDecalEntry(GameObject go, Component decal)
    {
        string matName = "";
        string shdName = "";
        var texList = new List<string>();

        try
        {
            var matProp = DecalProjectorType.GetProperty("material");
            if (matProp != null)
            {
                var mat = matProp.GetValue(decal) as Material;
                if (mat != null)
                {
                    matName = mat.name;
                    shdName = mat.shader?.name ?? "-";
                    try
                    {
                        foreach (var p in mat.GetTexturePropertyNames())
                        {
                            var tex = mat.GetTexture(p);
                            if (tex != null) texList.Add($"[{p}] {tex.name}");
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }

        return new ScanEntry
        {
            obj              = go,
            hierarchyPath    = GetHierarchyPath(go),
            componentType    = "DecalProjector(URP)",
            isActive         = go.activeInHierarchy,
            isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(go),
            materialNames    = string.IsNullOrEmpty(matName) ? Array.Empty<string>() : new[] { matName },
            shaderNames      = string.IsNullOrEmpty(shdName) ? Array.Empty<string>() : new[] { shdName },
            textureNames     = texList.ToArray(),
        };
    }

    // =========================================================
    //  Animator 疑い判定
    // =========================================================

    /// <summary>
    /// Animator が看板/サイン関連の AnimatorController を持っているか簡易チェック。
    /// すべての Animator を列挙するのは多すぎるので、名前一致でフィルタする。
    /// </summary>
    private bool IsAnimatorSuspected(GameObject go, Animator anim)
    {
        string name = go.name.ToLowerInvariant();
        foreach (var kw in Keywords)
            if (name.Contains(kw)) return true;

        if (anim.runtimeAnimatorController != null)
        {
            string ctrlName = anim.runtimeAnimatorController.name.ToLowerInvariant();
            foreach (var kw in Keywords)
                if (ctrlName.Contains(kw)) return true;
        }
        return false;
    }

    // =========================================================
    //  Suspected 評価
    // =========================================================

    private bool EvaluateSuspected(ScanEntry e, out string reason)
    {
        var reasons = new HashSet<string>();

        string L(string s) => s?.ToLowerInvariant() ?? "";

        // オブジェクト名
        foreach (var kw in Keywords)
            if (L(e.obj?.name).Contains(kw))
                reasons.Add($"オブジェクト名に '{kw}'");

        // マテリアル名
        foreach (var mn in e.materialNames)
        {
            // ターゲットマテリアル直接チェック
            if (mn.Contains(TargetMaterialName))
            {
                reasons.Add($"ターゲットマテリアル '{TargetMaterialName}' 使用");
                continue;
            }
            foreach (var kw in Keywords)
                if (L(mn).Contains(kw))
                    reasons.Add($"マテリアル名に '{kw}' ({mn})");
        }

        // テクスチャ名
        foreach (var tn in e.textureNames)
            foreach (var kw in Keywords)
                if (L(tn).Contains(kw))
                    reasons.Add($"テクスチャ名に '{kw}' ({tn})");

        // シェーダー名
        foreach (var sn in e.shaderNames)
            foreach (var kw in Keywords)
                if (L(sn).Contains(kw))
                    reasons.Add($"シェーダー名に '{kw}' ({sn})");

        // テキスト内容
        if (!string.IsNullOrEmpty(e.rawText))
            foreach (var kw in Keywords)
                if (L(e.rawText).Contains(kw))
                    reasons.Add($"テキスト内容に '{kw}'");

        // Plane / Quad / Panel 系オブジェクトに Shader あり
        if (e.obj != null && e.shaderNames.Length > 0)
        {
            string n = L(e.obj.name);
            if (n.Contains("plane") || n.Contains("quad") || n.Contains("panel") || n.Contains("board"))
                reasons.Add("Plane/Quad/Panel 系オブジェクトに Renderer あり");
        }

        reason = string.Join(", ", reasons);
        return reasons.Count > 0;
    }

    // =========================================================
    //  CSV エクスポート
    // =========================================================

    private void ExportCsv()
    {
        if (!Directory.Exists(CsvOutputDir))
            Directory.CreateDirectory(CsvOutputDir);

        string ts   = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = $"{CsvOutputDir}/SignSourceFinder_{ts}.csv";

        var sb = new StringBuilder();
        sb.AppendLine("Suspected,ObjectName,HierarchyPath,ComponentType,Materials,Shaders,Textures,Active,PrefabInstance,Text,SuspectedReason");

        foreach (var e in _entries)
        {
            string Esc(string s) => $"\"{s?.Replace("\"", "\"\"") ?? ""}\"";
            sb.AppendLine(string.Join(",",
                Esc(e.isSuspected ? "YES" : ""),
                Esc(e.obj ? e.obj.name : "(missing)"),
                Esc(e.hierarchyPath),
                Esc(e.componentType),
                Esc(string.Join(" | ", e.materialNames)),
                Esc(string.Join(" | ", e.shaderNames)),
                Esc(string.Join(" | ", e.textureNames)),
                Esc(e.isActive ? "Active" : "Inactive"),
                Esc(e.isPrefabInstance ? "Prefab" : "Scene"),
                Esc(e.rawText),
                Esc(e.suspectedReason)
            ));
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        AssetDatabase.Refresh();
        Debug.Log(LogPrefix + $" CSV 出力完了: {path}");
        _statusMessage = $"✅ CSV 出力: {path}";
        _statusType    = MessageType.Info;
        EditorUtility.RevealInFinder(path);
        Repaint();
    }

    // =========================================================
    //  ユーティリティ
    // =========================================================

    private static string GetHierarchyPath(GameObject go)
    {
        if (go == null) return "";
        var parts = new List<string>();
        var t = go.transform;
        while (t != null)
        {
            parts.Insert(0, t.gameObject.name);
            t = t.parent;
        }
        return string.Join("/", parts);
    }
}
