// ============================================================
//  ClubRebrandToolWindow.cs
//  作成場所: Assets/Editor/ClubRebrandToolWindow.cs
//
//  目的:
//    SignSourceFinder で特定した看板用 Material / Texture を
//    新規の "Space Bar Hakusyaku" 素材へ安全に差し替える EditorWindow。
//
//  安全策:
//    - 元マテリアルを直接破壊しない (複製して差し替える)
//    - Undo 対応
//    - Apply 前に確認ダイアログ
//    - 変更ログを JSON で保存
//    - プレイモード中は無効化
//
//  メニュー: ABI/Sign/Club Rebrand Tool
//  Unity 6 (6000.3.x) 対応
// ============================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 看板用 Material / Texture を新規素材へ安全に差し替える EditorWindow。
/// <para>Menu: ABI/Sign/Club Rebrand Tool</para>
/// </summary>
public class ClubRebrandToolWindow : EditorWindow
{
    // =========================================================
    //  データモデル
    // =========================================================

    /// <summary>バックアップログの1エントリ。</summary>
    [Serializable]
    private class BackupEntry
    {
        public string timestamp;
        public string sceneName;
        public string objectName;
        public string hierarchyPath;
        public int    materialSlot;
        public string originalMaterialName;
        public string originalMaterialPath;
        public string newMaterialName;
        public string newMaterialPath;
        public string originalBaseTextureName;
        public string originalBaseTexturePath;
        public string originalEmissionTextureName;
        public string originalEmissionTexturePath;
        public string newTextureName;
        public string newTexturePath;
        public string note;
    }

    /// <summary>JsonUtility はルートに List を渡せないため Wrapper で包む。</summary>
    [Serializable]
    private class BackupLog
    {
        public string            exportDateTime;
        public string            sceneName;
        public string            sourceMaterial;
        public string            replacementTexture;
        public List<BackupEntry> entries = new List<BackupEntry>();
    }

    /// <summary>スキャン結果の1ターゲット (Renderer + マテリアルスロット)。</summary>
    private class RendererTarget
    {
        public Renderer renderer;
        public int      matSlot;
        public Material originalMat;
        public bool     isPrefabInstance;
        public string   hierarchyPath;
        public bool     isSelected = true;  // 「選択オブジェクトのみ」トグル用
    }

    // =========================================================
    //  定数
    // =========================================================

    private const string LogPrefix       = "[ClubRebrandTool]";
    private const string BackupOutputDir = "Assets/_Reports/ClubRebrandTool";

    // =========================================================
    //  フィールド (設定)
    // =========================================================

    private string    _sourceMaterialName    = "MI_DecalClubPink";
    private string    _sourceTexNameFilter   = "";
    private Texture2D _replacementTexture;
    private string    _newMaterialName       = "MI_SpaceBarHakusyaku";
    private string    _duplicateTargetDir    = "Assets/SpaceBarHakusyaku/Materials";
    private bool      _duplicateMaterial     = true;   // 推奨: ON
    private bool      _applyToSelectedOnly   = false;
    private bool      _replaceBaseMap        = true;
    private bool      _replaceEmissionMap    = true;
    private bool      _adjustEmission        = false;
    private Color     _newEmissionColor      = new Color(18f, 3.1f, 0.75f, 1f); // HDR (元マテリアル値)

    // =========================================================
    //  フィールド (スキャン結果)
    // =========================================================

    private List<RendererTarget> _targets       = new List<RendererTarget>();
    private bool                 _hasScanned    = false;
    private Vector2              _scrollPos;
    private string               _statusMessage = "";
    private MessageType          _statusType    = MessageType.Info;

    // 同一マテリアルを複数オブジェクトが共有している場合の複製キャッシュ
    // (Apply 実行中に使用)
    private Dictionary<Material, Material> _duplicateCache = new Dictionary<Material, Material>();

    // =========================================================
    //  メニュー / ウィンドウ開き
    // =========================================================

    [MenuItem("ABI/Sign/Club Rebrand Tool")]
    public static void Open()
    {
        var win = GetWindow<ClubRebrandToolWindow>("Club Rebrand Tool");
        win.minSize = new Vector2(720, 620);
        win.Show();
    }

    // =========================================================
    //  GUI 描画
    // =========================================================

    private void OnGUI()
    {
        // プレイモード中は全 UI を無効化
        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "⚠ プレイモード中は使用できません。停止してから実行してください。",
                MessageType.Warning);
            return;
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("◆ Club Rebrand Tool", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(
            "看板用 Material / Texture を新規素材へ安全に差し替えます。元マテリアルは上書きしません。",
            EditorStyles.miniLabel);
        EditorGUILayout.Space(8);

        DrawSearchSection();
        EditorGUILayout.Space(6);
        DrawReplaceSection();
        EditorGUILayout.Space(8);
        DrawButtons();

        if (!string.IsNullOrEmpty(_statusMessage))
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(_statusMessage, _statusType);
        }

        if (_hasScanned)
        {
            EditorGUILayout.Space(6);
            DrawTargetList();
        }
    }

    // ── 検索設定セクション
    private void DrawSearchSection()
    {
        EditorGUILayout.LabelField("▶ 検索設定", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            _sourceMaterialName  = EditorGUILayout.TextField("検索マテリアル名",         _sourceMaterialName);
            _sourceTexNameFilter = EditorGUILayout.TextField("テクスチャ名フィルタ (任意)", _sourceTexNameFilter);
            EditorGUILayout.LabelField(
                "マテリアル名が上記文字列を含むものをスキャン対象とします。",
                EditorStyles.miniLabel);
        }
    }

    // ── 置換設定セクション
    private void DrawReplaceSection()
    {
        EditorGUILayout.LabelField("▶ 置換設定", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            // 置換テクスチャ
            _replacementTexture = (Texture2D)EditorGUILayout.ObjectField(
                "置換テクスチャ", _replacementTexture, typeof(Texture2D), false);
            if (_replacementTexture == null)
                EditorGUILayout.HelpBox("置換テクスチャを指定してください。", MessageType.Warning);

            EditorGUILayout.Space(6);

            // マテリアル複製設定
            _duplicateMaterial = EditorGUILayout.Toggle(
                new GUIContent("マテリアルを複製してから差し替え (推奨)",
                    "ON: 元マテリアルをコピーして新規ファイルを作成。元ファイルは変更しません。\n" +
                    "OFF: 元マテリアルのテクスチャを直接書き換えます (危険)。"),
                _duplicateMaterial);

            using (new EditorGUI.IndentLevelScope())
            using (new EditorGUI.DisabledScope(!_duplicateMaterial))
            {
                _newMaterialName    = EditorGUILayout.TextField("複製マテリアル名",    _newMaterialName);
                _duplicateTargetDir = EditorGUILayout.TextField("複製先ディレクトリ", _duplicateTargetDir);
            }

            EditorGUILayout.Space(6);

            // テクスチャプロパティ選択
            EditorGUILayout.LabelField("差し替えるテクスチャプロパティ:", EditorStyles.miniLabel);
            _replaceBaseMap    = EditorGUILayout.Toggle("_BaseMap / _MainTex", _replaceBaseMap);
            _replaceEmissionMap = EditorGUILayout.Toggle("_EmissionMap",       _replaceEmissionMap);

            EditorGUILayout.Space(6);

            // Emission Color 調整
            _adjustEmission = EditorGUILayout.Toggle(
                new GUIContent("Emission Color を調整する",
                    "ON: 差し替え後に EmissionColor を上書きします。"),
                _adjustEmission);
            using (new EditorGUI.DisabledScope(!_adjustEmission))
            {
                _newEmissionColor = EditorGUILayout.ColorField(
                    new GUIContent("Emission Color (HDR)", "HDR カラーピッカーで強度も調整できます。"),
                    _newEmissionColor, showEyedropper: true, showAlpha: false, hdr: true);
            }

            EditorGUILayout.Space(6);

            // 対象フィルタ
            _applyToSelectedOnly = EditorGUILayout.Toggle(
                new GUIContent("選択オブジェクトのみに適用",
                    "ON: スキャン結果一覧でチェックを入れたオブジェクトのみに適用します。"),
                _applyToSelectedOnly);
        }
    }

    // ── ボタン行
    private void DrawButtons()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            // Scan ボタン
            if (GUILayout.Button("🔍 対象スキャン", GUILayout.Height(28)))
                RunScan();

            using (new EditorGUI.DisabledScope(!_hasScanned))
            {
                // Dry Run ボタン
                if (GUILayout.Button("📋 Dry Run (確認)", GUILayout.Height(28)))
                    RunDryRun();

                // Apply ボタン (テクスチャ未指定時は無効)
                using (new EditorGUI.DisabledScope(_replacementTexture == null))
                {
                    var prevColor = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.7f, 1f, 0.7f);
                    if (GUILayout.Button("✅ Apply Replace", GUILayout.Height(28)))
                        RunApply();
                    GUI.backgroundColor = prevColor;
                }
            }
        }
    }

    // ── スキャン結果リスト
    private void DrawTargetList()
    {
        // Prefab インスタンスが含まれる場合は警告
        bool hasPrefab = _targets.FindAll(t => t.isPrefabInstance).Count > 0;
        if (hasPrefab)
            EditorGUILayout.HelpBox(
                "⚠ Prefab インスタンスが含まれています。Apply 時、シーン上の Override として変更が入ります。" +
                "Prefab 本体への伝播は行われません。",
                MessageType.Warning);

        EditorGUILayout.LabelField(
            $"スキャン結果: {_targets.Count} 件のマテリアルスロット",
            EditorStyles.boldLabel);

        if (_targets.Count == 0)
        {
            EditorGUILayout.HelpBox(
                $"「{_sourceMaterialName}」を使用するオブジェクトが見つかりませんでした。",
                MessageType.None);
            return;
        }

        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        foreach (var target in _targets)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    // 選択チェックボックス (ApplyToSelected 時のみ表示)
                    if (_applyToSelectedOnly)
                        target.isSelected = EditorGUILayout.Toggle(target.isSelected, GUILayout.Width(18));

                    // 情報列
                    using (new EditorGUILayout.VerticalScope())
                    {
                        EditorGUILayout.LabelField(
                            target.renderer ? target.renderer.gameObject.name : "(missing)",
                            EditorStyles.boldLabel);
                        EditorGUILayout.LabelField(target.hierarchyPath, EditorStyles.miniLabel);

                        if (target.originalMat != null)
                        {
                            using (new EditorGUILayout.HorizontalScope())
                            {
                                EditorGUILayout.LabelField(
                                    $"Slot [{target.matSlot}]", GUILayout.Width(60));
                                EditorGUILayout.LabelField(
                                    target.originalMat.name, EditorStyles.miniLabel);
                                EditorGUILayout.LabelField(
                                    target.isPrefabInstance ? "(Prefab)" : "(Scene)",
                                    EditorStyles.miniLabel, GUILayout.Width(60));
                            }

                            DrawCurrentTextureInfo(target.originalMat);
                        }
                    }

                    // Ping / Select / Mat ボタン
                    if (target.renderer != null)
                    {
                        using (new EditorGUILayout.VerticalScope(GUILayout.Width(50)))
                        {
                            if (GUILayout.Button("Ping"))
                                EditorGUIUtility.PingObject(target.renderer.gameObject);
                            if (GUILayout.Button("Sel."))
                                Selection.activeGameObject = target.renderer.gameObject;
                            if (target.originalMat != null && GUILayout.Button("Mat"))
                                EditorGUIUtility.PingObject(target.originalMat);
                        }
                    }
                }
            }
            EditorGUILayout.Space(2);
        }

        EditorGUILayout.EndScrollView();
    }

    /// <summary>現在のテクスチャプロパティ(差し替え対象)を表示する。</summary>
    private void DrawCurrentTextureInfo(Material mat)
    {
        string[] propNames;
        try { propNames = mat.GetTexturePropertyNames(); }
        catch { propNames = new[] { "_BaseMap", "_MainTex", "_EmissionMap" }; }

        foreach (var prop in propNames)
        {
            bool show = (_replaceBaseMap    && (prop == "_BaseMap" || prop == "_MainTex")) ||
                        (_replaceEmissionMap && prop == "_EmissionMap");
            if (!show) continue;

            var tex     = mat.GetTexture(prop);
            string name = tex != null ? tex.name : "(none)";
            EditorGUILayout.LabelField($"  現在 {prop}: {name}", EditorStyles.miniLabel);
        }
    }

    // =========================================================
    //  スキャン
    // =========================================================

    private void RunScan()
    {
        _targets.Clear();
        _hasScanned = false;

        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            SetStatus("❌ アクティブなシーンが見つかりません。", MessageType.Error);
            return;
        }

        Debug.Log(LogPrefix + $" === スキャン開始: シーン={scene.name}  検索マテリアル={_sourceMaterialName} ===");

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(includeInactive: true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mat = mats[i];
                    if (mat == null) continue;
                    if (!mat.name.Contains(_sourceMaterialName)) continue;

                    // テクスチャ名フィルタ
                    if (!string.IsNullOrEmpty(_sourceTexNameFilter) && !MatchesTextureFilter(mat))
                        continue;

                    _targets.Add(new RendererTarget
                    {
                        renderer         = r,
                        matSlot          = i,
                        originalMat      = mat,
                        isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(r.gameObject),
                        hierarchyPath    = GetHierarchyPath(r.gameObject),
                        isSelected       = true,
                    });
                }
            }
        }

        _hasScanned = true;
        Debug.Log(LogPrefix + $" スキャン完了: {_targets.Count} 件のスロット検出");
        foreach (var t in _targets)
            Debug.Log(LogPrefix + $"   - [{t.matSlot}] {t.hierarchyPath}  ({t.originalMat.name})  " +
                      $"{(t.isPrefabInstance ? "PrefabInstance" : "SceneObject")}");

        SetStatus($"✅ スキャン完了: {_targets.Count} 件のマテリアルスロット", MessageType.Info);
        Repaint();
    }

    private bool MatchesTextureFilter(Material mat)
    {
        try
        {
            foreach (var prop in mat.GetTexturePropertyNames())
            {
                var tex = mat.GetTexture(prop);
                if (tex != null && tex.name.Contains(_sourceTexNameFilter))
                    return true;
            }
        }
        catch { }
        return false;
    }

    // =========================================================
    //  Dry Run
    // =========================================================

    private void RunDryRun()
    {
        var applicable = GetApplicableTargets();

        var sb = new StringBuilder();
        sb.AppendLine(LogPrefix + " ===== DRY RUN =====");
        sb.AppendLine($"  検索マテリアル    : {_sourceMaterialName}");
        sb.AppendLine($"  置換テクスチャ    : {(_replacementTexture != null ? _replacementTexture.name : "(未設定)")}");
        sb.AppendLine($"  マテリアル複製    : {_duplicateMaterial}");
        sb.AppendLine($"  複製先            : {_duplicateTargetDir}/{_newMaterialName}.mat");
        sb.AppendLine($"  _BaseMap 差し替え : {_replaceBaseMap}");
        sb.AppendLine($"  _EmissionMap 差替 : {_replaceEmissionMap}");
        sb.AppendLine($"  Emission 調整     : {_adjustEmission}");
        sb.AppendLine($"  適用対象数        : {applicable.Count} 件");
        sb.AppendLine();

        foreach (var t in applicable)
        {
            sb.AppendLine($"  ▶ {t.hierarchyPath}");
            sb.AppendLine($"     Slot[{t.matSlot}]: {t.originalMat.name}");
            if (_duplicateMaterial)
                sb.AppendLine($"     → 複製マテリアル: {_newMaterialName}.mat");

            AppendTextureInfo(sb, t.originalMat, "_BaseMap",    _replaceBaseMap);
            AppendTextureInfo(sb, t.originalMat, "_MainTex",    _replaceBaseMap);
            AppendTextureInfo(sb, t.originalMat, "_EmissionMap", _replaceEmissionMap);
            sb.AppendLine();
        }

        sb.AppendLine(LogPrefix + " ===== DRY RUN END =====");
        Debug.Log(sb.ToString());
        SetStatus($"📋 Dry Run 完了: {applicable.Count} 件 → Console を確認してください。", MessageType.Info);
    }

    private void AppendTextureInfo(StringBuilder sb, Material mat, string prop, bool enabled)
    {
        if (!enabled) return;
        bool hasProp = false;
        try { hasProp = mat.HasProperty(prop); } catch { }
        if (!hasProp) return;

        var tex = mat.GetTexture(prop);
        string from = tex != null ? tex.name : "(none)";
        string to   = _replacementTexture != null ? _replacementTexture.name : "(未設定)";
        sb.AppendLine($"     {prop}: {from}  →  {to}");
    }

    // =========================================================
    //  Apply Replace
    // =========================================================

    private void RunApply()
    {
        if (_replacementTexture == null)
        {
            SetStatus("❌ 置換テクスチャを指定してください。", MessageType.Error);
            return;
        }

        var applicable = GetApplicableTargets();
        if (applicable.Count == 0)
        {
            SetStatus("⚠ 適用対象がありません。", MessageType.Warning);
            return;
        }

        // 確認ダイアログ
        bool confirmed = EditorUtility.DisplayDialog(
            "Club Rebrand Tool — 実行確認",
            $"以下の処理を実行します:\n\n" +
            $"  検索マテリアル : {_sourceMaterialName}\n" +
            $"  置換テクスチャ : {_replacementTexture.name}\n" +
            $"  マテリアル複製 : {(_duplicateMaterial ? "する (推奨)" : "しない")}\n" +
            $"  対象オブジェクト: {applicable.Count} 件\n\n" +
            "この操作は Undo で戻せます (マテリアル複製ファイル自体は残ります)。\n" +
            "続行しますか？",
            "実行", "キャンセル");

        if (!confirmed) return;

        _duplicateCache.Clear();
        var backupLog = new BackupLog
        {
            exportDateTime    = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            sceneName         = SceneManager.GetActiveScene().name,
            sourceMaterial    = _sourceMaterialName,
            replacementTexture = _replacementTexture.name,
        };

        int successCount = 0;
        int errorCount   = 0;

        foreach (var target in applicable)
        {
            try
            {
                ApplySingle(target, backupLog);
                successCount++;
            }
            catch (Exception ex)
            {
                errorCount++;
                Debug.LogError(LogPrefix + $" エラー ({target.hierarchyPath}): {ex.Message}\n{ex.StackTrace}");
            }
        }

        // アセット保存・リフレッシュ
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // バックアップ保存
        SaveBackupLog(backupLog);

        string msg = $"✅ 完了: {successCount}/{applicable.Count} 件を差し替えました。";
        if (errorCount > 0) msg += $"  ❌ エラー: {errorCount} 件 (Console を確認)";
        SetStatus(msg, errorCount > 0 ? MessageType.Warning : MessageType.Info);
        Debug.Log(LogPrefix + " === Apply 完了 ===  " + msg);

        Repaint();
    }

    /// <summary>1ターゲットに対して差し替えを実行する。</summary>
    private void ApplySingle(RendererTarget target, BackupLog backupLog)
    {
        Material workMat = target.originalMat;

        // ── Step1: マテリアル複製
        if (_duplicateMaterial)
        {
            // 同一マテリアルを複数オブジェクトが共有している場合、複製は1回だけ
            if (!_duplicateCache.TryGetValue(target.originalMat, out workMat))
            {
                workMat = DuplicateMaterial(target.originalMat);
                if (workMat == null)
                    throw new Exception($"マテリアル複製失敗: {target.originalMat.name}");
                _duplicateCache[target.originalMat] = workMat;
            }

            // Renderer にも複製マテリアルを割り当て
            Undo.RecordObject(target.renderer, "Club Rebrand: Assign Duplicated Material");
            var mats = target.renderer.sharedMaterials;
            mats[target.matSlot] = workMat;
            target.renderer.sharedMaterials = mats;
            EditorUtility.SetDirty(target.renderer);
        }

        // ── Step2: テクスチャ差し替え
        Undo.RecordObject(workMat, "Club Rebrand: Replace Texture");

        // バックアップ用に元テクスチャ情報を取得
        string origBaseName = "", origBasePath = "", origEmisName = "", origEmisPath = "";
        GetOrigTexInfo(workMat, "_BaseMap",    out origBaseName, out origBasePath);
        GetOrigTexInfo(workMat, "_EmissionMap", out origEmisName, out origEmisPath);

        if (_replaceBaseMap)
        {
            SafeSetTexture(workMat, "_BaseMap",  _replacementTexture);
            SafeSetTexture(workMat, "_MainTex",  _replacementTexture);
        }
        if (_replaceEmissionMap)
        {
            SafeSetTexture(workMat, "_EmissionMap", _replacementTexture);
        }

        // ── Step3: Emission Color 調整
        if (_adjustEmission)
        {
            if (workMat.HasProperty("_EmissionColor"))
            {
                workMat.SetColor("_EmissionColor", _newEmissionColor);
                workMat.EnableKeyword("_EMISSION");
            }
        }

        EditorUtility.SetDirty(workMat);

        // ── バックアップエントリ記録
        backupLog.entries.Add(new BackupEntry
        {
            timestamp                 = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            sceneName                 = SceneManager.GetActiveScene().name,
            objectName                = target.renderer.gameObject.name,
            hierarchyPath             = target.hierarchyPath,
            materialSlot              = target.matSlot,
            originalMaterialName      = target.originalMat.name,
            originalMaterialPath      = AssetDatabase.GetAssetPath(target.originalMat),
            newMaterialName           = workMat.name,
            newMaterialPath           = AssetDatabase.GetAssetPath(workMat),
            originalBaseTextureName   = origBaseName,
            originalBaseTexturePath   = origBasePath,
            originalEmissionTextureName = origEmisName,
            originalEmissionTexturePath = origEmisPath,
            newTextureName            = _replacementTexture.name,
            newTexturePath            = AssetDatabase.GetAssetPath(_replacementTexture),
            note                      = _duplicateMaterial ? "マテリアル複製あり" : "元マテリアル直接変更",
        });

        Debug.Log(LogPrefix + $" ✅ 差し替え完了: {target.hierarchyPath}" +
                  $"  Mat: {target.originalMat.name} → {workMat.name}" +
                  $"  Tex: {origBaseName} → {_replacementTexture.name}");
    }

    // =========================================================
    //  マテリアル複製
    // =========================================================

    private Material DuplicateMaterial(Material srcMat)
    {
        string srcPath = AssetDatabase.GetAssetPath(srcMat);
        if (string.IsNullOrEmpty(srcPath))
        {
            Debug.LogWarning(LogPrefix + $" アセットパス取得不可: {srcMat.name}  " +
                             "(内蔵マテリアルまたは未保存マテリアルの可能性)");
            return null;
        }

        // ディレクトリ作成
        if (!Directory.Exists(_duplicateTargetDir))
        {
            Directory.CreateDirectory(_duplicateTargetDir);
            AssetDatabase.Refresh();
        }

        // ユニークなパスを生成
        string dstPath = $"{_duplicateTargetDir}/{_newMaterialName}.mat";
        int counter = 0;
        while (AssetDatabase.LoadAssetAtPath<Material>(dstPath) != null ||
               File.Exists(dstPath))
        {
            counter++;
            dstPath = $"{_duplicateTargetDir}/{_newMaterialName}_{counter:D2}.mat";
        }

        bool ok = AssetDatabase.CopyAsset(srcPath, dstPath);
        if (!ok)
        {
            Debug.LogError(LogPrefix + $" CopyAsset 失敗: {srcPath} → {dstPath}");
            return null;
        }

        AssetDatabase.Refresh();
        var newMat = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
        if (newMat == null)
        {
            Debug.LogError(LogPrefix + $" 複製後のロード失敗: {dstPath}");
            return null;
        }

        Debug.Log(LogPrefix + $" マテリアル複製: {dstPath}");
        return newMat;
    }

    // =========================================================
    //  バックアップログ保存
    // =========================================================

    private void SaveBackupLog(BackupLog log)
    {
        if (!Directory.Exists(BackupOutputDir))
            Directory.CreateDirectory(BackupOutputDir);

        string ts   = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = $"{BackupOutputDir}/RebrandBackup_{ts}.json";

        string json = JsonUtility.ToJson(log, prettyPrint: true);
        File.WriteAllText(path, json, Encoding.UTF8);
        AssetDatabase.Refresh();

        Debug.Log(LogPrefix + $" バックアップ保存: {path}");
        _statusMessage += $"\n📁 バックアップ: {path}";
    }

    // =========================================================
    //  ヘルパーメソッド
    // =========================================================

    private List<RendererTarget> GetApplicableTargets()
    {
        if (!_applyToSelectedOnly)
            return _targets;
        return _targets.FindAll(t => t.isSelected);
    }

    private void SafeSetTexture(Material mat, string propertyName, Texture2D tex)
    {
        try
        {
            if (mat.HasProperty(propertyName))
                mat.SetTexture(propertyName, tex);
        }
        catch (Exception ex)
        {
            Debug.LogWarning(LogPrefix + $" SetTexture 失敗 ({mat.name}.{propertyName}): {ex.Message}");
        }
    }

    private void GetOrigTexInfo(Material mat, string prop, out string name, out string path)
    {
        name = "";
        path = "";
        try
        {
            if (mat.HasProperty(prop))
            {
                var tex = mat.GetTexture(prop);
                if (tex != null)
                {
                    name = tex.name;
                    path = AssetDatabase.GetAssetPath(tex);
                }
            }
        }
        catch { }
    }

    private void SetStatus(string msg, MessageType type)
    {
        _statusMessage = msg;
        _statusType    = type;
    }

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
