using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

/// <summary>
/// XRI Locomotion 周辺の参照不足を検出・修復する Editor ツール。
/// ContinuousMoveProvider / ContinuousTurnProvider が存在しない場合は作成まで行う。
/// </summary>
public static class ABIXRILocomotionDiagnostics
{
    private const string LogPrefix = "[ABI/XRI診断]";
    private const string MenuDiagnose = "ABI/Event/XRI Locomotion 診断";
    private const string MenuRepair = "ABI/Event/XRI Locomotion 修復";

    private const string LocomotionObjectName = "Locomotion";

    // ──────────────────────────────────────────────
    //  診断（読み取り専用）
    // ──────────────────────────────────────────────
    [MenuItem(MenuDiagnose)]
    public static void DiagnoseLocomotion()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブなシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === XRI Locomotion 診断を開始します ===");

        int issueCount = 0;

        // 1. XR Origin
        GameObject xrOriginGo = FindSceneObject(scene, "XR Origin (VR)");
        if (xrOriginGo == null)
        {
            Debug.LogError(LogPrefix + " `XR Origin (VR)` が見つかりません。シーンに配置してください。");
            issueCount++;
        }
        else
        {
            Debug.Log(LogPrefix + " OK: `XR Origin (VR)` 発見。");
        }

        // 2. XR Interaction Manager
        XRInteractionManager interactionManager = Object.FindFirstObjectByType<XRInteractionManager>();
        if (interactionManager == null)
        {
            Debug.LogError(LogPrefix + " `XRInteractionManager` が見つかりません。XR Origin 配下に必要です。");
            issueCount++;
        }
        else
        {
            Debug.Log(LogPrefix + " OK: `XRInteractionManager` 発見: " + GetPath(interactionManager.gameObject));
        }

        // 3. Locomotion Mediator
        LocomotionMediator mediator = Object.FindFirstObjectByType<LocomotionMediator>();
        if (mediator == null)
        {
            Debug.LogError(LogPrefix + " `LocomotionMediator` が見つかりません。XRI 3.x では必須です。→ 修復で自動作成します。");
            issueCount++;
        }
        else
        {
            Debug.Log(LogPrefix + " OK: `LocomotionMediator` 発見: " + GetPath(mediator.gameObject));
        }

        // 3b. XRBodyTransformer（LocomotionMediator の RequireComponent）
        XRBodyTransformer bodyTransformer = Object.FindFirstObjectByType<XRBodyTransformer>();
        if (bodyTransformer == null)
        {
            Debug.LogError(LogPrefix + " `XRBodyTransformer` が見つかりません。→ 実際の移動が不可能になります。修復で追加します。");
            issueCount++;
        }
        else
        {
            Debug.Log(LogPrefix + " OK: `XRBodyTransformer` 発見: " + GetPath(bodyTransformer.gameObject));
        }

        // 4. ContinuousMoveProvider
        var moveProviders = FindAllInScene<ContinuousMoveProvider>(scene);
        if (moveProviders.Count == 0)
        {
            Debug.LogError(LogPrefix + " `ContinuousMoveProvider` が見つかりません。移動不可です。→ 修復で自動作成します。");
            issueCount++;
        }
        else
        {
            foreach (var mp in moveProviders)
            {
                Debug.Log(LogPrefix + " ContinuousMoveProvider: " + GetPath(mp.gameObject));
                issueCount += DiagnoseLocomotionProvider(mp, "MoveProvider");
            }
        }

        // 5. ContinuousTurnProvider
        var turnProviders = FindAllInScene<ContinuousTurnProvider>(scene);
        if (turnProviders.Count == 0)
        {
            Debug.LogError(LogPrefix + " `ContinuousTurnProvider` が見つかりません。旋回不可です。→ 修復で自動作成します。");
            issueCount++;
        }
        else
        {
            foreach (var tp in turnProviders)
            {
                Debug.Log(LogPrefix + " ContinuousTurnProvider: " + GetPath(tp.gameObject));
                issueCount += DiagnoseLocomotionProvider(tp, "TurnProvider");
            }
        }

        // 6. Legacy Provider 検出
        issueCount += DiagnoseLegacyProviders(scene);

        // 6b. MoveProvider の moveSpeed 確認
        foreach (var mp in moveProviders)
        {
            if (mp.moveSpeed < 1.5f)
            {
                Debug.LogWarning(LogPrefix + " ContinuousMoveProvider.moveSpeed=" + mp.moveSpeed.ToString("F1")
                    + " → 遅すぎます。階段・段差で詰まる原因になります。2.0 以上を推奨。"
                    + " `ABI/Event/XRI Locomotion 修復` で 2.0 に設定されます。");
                issueCount++;
            }
        }

        // 7. CharacterController（壁・階段の衝突に必須）
        if (xrOriginGo != null)
        {
            CharacterController cc = xrOriginGo.GetComponent<CharacterController>();
            if (cc == null)
            {
                Debug.LogError(LogPrefix + " `CharacterController` が XR Origin (VR) に見つかりません。"
                    + " → 壁・階段・床を貫通する原因です。修復で追加します。");
                issueCount++;
            }
            else
            {
                Debug.Log(LogPrefix + " OK: `CharacterController` 発見。"
                    + " radius=" + cc.radius.ToString("F2")
                    + " height=" + cc.height.ToString("F2")
                    + " center=" + cc.center.ToString("F2"));

                if (cc.radius < 0.05f)
                {
                    Debug.LogWarning(LogPrefix + " CharacterController.radius が小さすぎます (" + cc.radius + ")。0.15 以上を推奨。");
                    issueCount++;
                }
                if (cc.height < 0.5f)
                {
                    Debug.LogWarning(LogPrefix + " CharacterController.height が小さすぎます (" + cc.height + ")。1.8 以上を推奨。");
                    issueCount++;
                }
                if (cc.stepOffset < 0.4f)
                {
                    Debug.LogWarning(LogPrefix + " CharacterController.stepOffset が小さすぎます (" + cc.stepOffset.ToString("F2") + ")。"
                        + " → 階段を登れない原因です。0.5 以上を推奨。`ABI/Event/XRI Locomotion 修復` で修正されます。");
                    issueCount++;
                }
                if (cc.slopeLimit < 50f)
                {
                    Debug.LogWarning(LogPrefix + " CharacterController.slopeLimit=" + cc.slopeLimit.ToString("F0") + "°"
                        + " → 急な階段（45°超）を登れない原因になります。60° 以上を推奨。"
                        + " `ABI/Event/XRI Locomotion 修復` で修正されます。");
                    issueCount++;
                }
            }
        }

        // まとめ
        if (issueCount == 0)
        {
            Debug.Log(LogPrefix + " === 診断完了: 問題は検出されませんでした ===");
        }
        else
        {
            Debug.LogWarning(LogPrefix + " === 診断完了: " + issueCount + " 件の問題を検出しました。`ABI/Event/XRI Locomotion 修復` で自動修復を試みてください ===");
        }
    }

    // ──────────────────────────────────────────────
    //  修復
    // ──────────────────────────────────────────────
    [MenuItem(MenuRepair)]
    public static void RepairLocomotion()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブなシーンを取得できません。");
            return;
        }

        Debug.Log(LogPrefix + " === XRI Locomotion 修復を開始します ===");
        int fixCount = 0;

        // ── まず Legacy Provider を検出・無効化 ──
        fixCount += DisableLegacyProviders(scene);

        // XR Origin 必須
        GameObject xrOriginGo = FindSceneObject(scene, "XR Origin (VR)");
        if (xrOriginGo == null)
        {
            Debug.LogError(LogPrefix + " `XR Origin (VR)` が見つかりません。修復を中断します。");
            return;
        }

        // XRBodyTransformer の取得 / 作成（LocomotionMediator の RequireComponent）
        XRBodyTransformer bodyTransformer = xrOriginGo.GetComponent<XRBodyTransformer>();
        if (bodyTransformer == null)
        {
            bodyTransformer = Object.FindFirstObjectByType<XRBodyTransformer>();
        }
        if (bodyTransformer == null)
        {
            bodyTransformer = Undo.AddComponent<XRBodyTransformer>(xrOriginGo);
            Debug.Log(LogPrefix + " 作成: `XR Origin (VR)` に XRBodyTransformer を追加しました。");
            fixCount++;
        }
        else
        {
            Debug.Log(LogPrefix + " OK: `XRBodyTransformer` 発見: " + GetPath(bodyTransformer.gameObject));
        }

        // LocomotionMediator の取得 / 作成
        LocomotionMediator mediator = Object.FindFirstObjectByType<LocomotionMediator>();
        if (mediator == null)
        {
            mediator = xrOriginGo.GetComponent<LocomotionMediator>();
            if (mediator == null)
            {
                mediator = Undo.AddComponent<LocomotionMediator>(xrOriginGo);
                Debug.Log(LogPrefix + " 作成: `XR Origin (VR)` に LocomotionMediator を追加しました。");
                fixCount++;
            }
        }

        // Locomotion 子オブジェクトの取得 / 作成
        Transform locomotionTransform = xrOriginGo.transform.Find(LocomotionObjectName);
        GameObject locomotionGo;
        if (locomotionTransform != null)
        {
            locomotionGo = locomotionTransform.gameObject;
            Debug.Log(LogPrefix + " OK: `Locomotion` 子オブジェクト発見。");
        }
        else
        {
            locomotionGo = new GameObject(LocomotionObjectName);
            Undo.RegisterCreatedObjectUndo(locomotionGo, "Create Locomotion");
            locomotionGo.transform.SetParent(xrOriginGo.transform, false);
            Debug.Log(LogPrefix + " 作成: `XR Origin (VR)/Locomotion` を作成しました。");
            fixCount++;
        }

        // ContinuousMoveProvider の取得 / 作成
        var moveProviders = FindAllInScene<ContinuousMoveProvider>(scene);
        ContinuousMoveProvider moveProvider;
        if (moveProviders.Count == 0)
        {
            moveProvider = Undo.AddComponent<ContinuousMoveProvider>(locomotionGo);
            Debug.Log(LogPrefix + " 作成: ContinuousMoveProvider を `Locomotion` に追加しました。");
            fixCount++;
        }
        else
        {
            moveProvider = moveProviders[0];
        }

        // ContinuousTurnProvider の取得 / 作成
        var turnProviders = FindAllInScene<ContinuousTurnProvider>(scene);
        ContinuousTurnProvider turnProvider;
        if (turnProviders.Count == 0)
        {
            turnProvider = Undo.AddComponent<ContinuousTurnProvider>(locomotionGo);
            Debug.Log(LogPrefix + " 作成: ContinuousTurnProvider を `Locomotion` に追加しました。");
            fixCount++;
        }
        else
        {
            turnProvider = turnProviders[0];
        }

        // Mediator 参照の修復
        fixCount += WireMediatorReference(moveProvider, mediator, "ContinuousMoveProvider");
        fixCount += WireMediatorReference(turnProvider, mediator, "ContinuousTurnProvider");

        // moveSpeed が遅すぎる場合は修正（階段を登れない原因になる）
        if (moveProvider != null && moveProvider.moveSpeed < 1.5f)
        {
            Undo.RecordObject(moveProvider, "Fix moveSpeed");
            moveProvider.moveSpeed = 2.0f;
            Debug.Log(LogPrefix + " 修正: ContinuousMoveProvider.moveSpeed を 2.0 に設定しました。"
                + " → 階段・段差での移動が改善されます。");
            fixCount++;
        }

        // Input Action バインドの設定
        fixCount += EnsureMoveInput(moveProvider);
        fixCount += EnsureTurnInput(turnProvider);

        // ── CharacterController の取得 / 作成（壁・階段・床の衝突に必須）──
        fixCount += EnsureCharacterController(xrOriginGo);

        if (fixCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log(LogPrefix + " === 修復完了: " + fixCount + " 件を修正しました。シーンを保存してください (Ctrl+S) ===");
        }
        else
        {
            Debug.Log(LogPrefix + " === 修復完了: 自動修復対象はありませんでした ===");
        }

        // 修復後に再診断
        DiagnoseLocomotion();
    }

    /// <summary>
    /// XR Origin (VR) に CharacterController を追加する。
    /// XRI 3.x では CC がないと壁・床・階段を貫通する。
    /// </summary>
    private static int EnsureCharacterController(GameObject xrOriginGo)
    {
        if (xrOriginGo == null) return 0;

        CharacterController cc = xrOriginGo.GetComponent<CharacterController>();
        if (cc != null)
        {
            // 既存の CC のサイズが極端に小さい場合は修正
            int fixes = 0;
            if (cc.radius < 0.05f)
            {
                Undo.RecordObject(cc, "Fix CharacterController radius");
                cc.radius = 0.15f;
                Debug.Log(LogPrefix + " 修正: CharacterController.radius を 0.15 に設定しました。");
                fixes++;
            }
            if (cc.height < 0.5f)
            {
                Undo.RecordObject(cc, "Fix CharacterController height");
                cc.height = 1.8f;
                cc.center = new Vector3(0f, 0.9f, 0f);
                Debug.Log(LogPrefix + " 修正: CharacterController.height を 1.8 に設定しました。");
                fixes++;
            }
            // stepOffset が小さすぎると階段を登れない（0.4m 未満は修正）
            if (cc.stepOffset < 0.4f)
            {
                Undo.RecordObject(cc, "Fix CharacterController stepOffset");
                cc.stepOffset = 0.5f;
                Debug.Log(LogPrefix + " 修正: CharacterController.stepOffset を 0.5 に設定しました。"
                    + " → 階段が登れない問題を解消します。");
                fixes++;
            }
            // slopeLimit が小さすぎると急な階段を登れない（50° 未満は修正）
            if (cc.slopeLimit < 50f)
            {
                Undo.RecordObject(cc, "Fix CharacterController slopeLimit");
                cc.slopeLimit = 60f;
                Debug.Log(LogPrefix + " 修正: CharacterController.slopeLimit を 60° に設定しました。"
                    + " → 急勾配の階段でも登れるようになります。");
                fixes++;
            }
            if (fixes == 0)
            {
                Debug.Log(LogPrefix + " OK: CharacterController は既に設定済みです。"
                    + " radius=" + cc.radius.ToString("F2")
                    + " height=" + cc.height.ToString("F2")
                    + " stepOffset=" + cc.stepOffset.ToString("F2"));
            }
            return fixes;
        }

        // CC がない場合は追加
        cc = Undo.AddComponent<CharacterController>(xrOriginGo);

        // Quest / VR プレイヤーの標準的なサイズ
        cc.radius = 0.15f;   // 壁への食い込みを防ぐ最小半径
        cc.height = 1.8f;    // 立ち高さ
        cc.center = new Vector3(0f, 0.9f, 0f);  // 中心を腰あたりに設定
        cc.slopeLimit = 60f; // 登れる最大斜面角度（急な階段対応で60°に設定）
        cc.stepOffset  = 0.5f; // 乗り越えられる段差の高さ（階段対応で0.5mに設定）

        Debug.Log(LogPrefix + " 作成: `XR Origin (VR)` に CharacterController を追加しました。"
            + " radius=0.15 height=1.8 stepOffset=0.5"
            + " → これで壁・階段・床の貫通が解消されます。");
        return 1;
    }

    // ──────────────────────────────────────────────
    //  Legacy Provider 検出・除去
    // ──────────────────────────────────────────────
#pragma warning disable CS0612, CS0618 // Obsolete 警告を抑制（Legacy型の参照に必要）
    private static int DiagnoseLegacyProviders(Scene scene)
    {
        int issues = 0;

        var legacyMove = FindAllInScene<ContinuousMoveProviderBase>(scene);
        foreach (var lm in legacyMove)
        {
            Debug.LogError(LogPrefix + " [Legacy] `" + lm.GetType().Name + "` が残っています: " + GetPath(lm.gameObject)
                + " → NullReference の原因。修復で無効化されます。");
            issues++;
        }

        var legacyTurn = FindAllInScene<ContinuousTurnProviderBase>(scene);
        foreach (var lt in legacyTurn)
        {
            Debug.LogError(LogPrefix + " [Legacy] `" + lt.GetType().Name + "` が残っています: " + GetPath(lt.gameObject)
                + " → NullReference の原因。修復で無効化されます。");
            issues++;
        }

        if (issues == 0)
        {
            Debug.Log(LogPrefix + " OK: Legacy Provider は見つかりませんでした。");
        }

        return issues;
    }

    private static int DisableLegacyProviders(Scene scene)
    {
        int fixes = 0;

        // Legacy を完全に削除（enabled=false だけでは Play 時に NullRef が出る）
        var legacyMove = FindAllInScene<ContinuousMoveProviderBase>(scene);
        foreach (var lm in legacyMove)
        {
            string path = GetPath(lm.gameObject);
            string typeName = lm.GetType().Name;
            Undo.DestroyObjectImmediate(lm);
            Debug.Log(LogPrefix + " 削除: Legacy `" + typeName + "` on " + path);
            fixes++;
        }

        var legacyTurn = FindAllInScene<ContinuousTurnProviderBase>(scene);
        foreach (var lt in legacyTurn)
        {
            string path = GetPath(lt.gameObject);
            string typeName = lt.GetType().Name;
            Undo.DestroyObjectImmediate(lt);
            Debug.Log(LogPrefix + " 削除: Legacy `" + typeName + "` on " + path);
            fixes++;
        }

        if (fixes > 0)
        {
            Debug.Log(LogPrefix + " Legacy Provider " + fixes + " 件を削除しました。新しい XRI 3.x Provider を使用します。");
        }

        return fixes;
    }
#pragma warning restore CS0612, CS0618

    // ──────────────────────────────────────────────
    //  診断ヘルパー
    // ──────────────────────────────────────────────
    private static int DiagnoseLocomotionProvider(LocomotionProvider provider, string label)
    {
        int issues = 0;

        SerializedObject so = new SerializedObject(provider);

        // mediator
        SerializedProperty mediatorProp = so.FindProperty("m_Mediator");
        if (mediatorProp != null)
        {
            if (mediatorProp.objectReferenceValue == null)
            {
                Debug.LogError(LogPrefix + "   [" + label + "] Mediator が None です。→ NullReference の原因。");
                issues++;
            }
            else
            {
                Debug.Log(LogPrefix + "   [" + label + "] Mediator: OK (" + mediatorProp.objectReferenceValue.name + ")");
            }
        }

        // enabled
        if (!provider.enabled)
        {
            Debug.LogWarning(LogPrefix + "   [" + label + "] コンポーネントが無効(enabled=false)です。");
            issues++;
        }

        if (!provider.gameObject.activeInHierarchy)
        {
            Debug.LogWarning(LogPrefix + "   [" + label + "] GameObject が非アクティブです。");
            issues++;
        }

        return issues;
    }

    // ──────────────────────────────────────────────
    //  修復ヘルパー
    // ──────────────────────────────────────────────
    private static int WireMediatorReference(LocomotionProvider provider, LocomotionMediator mediator, string label)
    {
        if (provider == null || mediator == null) return 0;

        SerializedObject so = new SerializedObject(provider);
        SerializedProperty mediatorProp = so.FindProperty("m_Mediator");
        if (mediatorProp == null) return 0;

        if (mediatorProp.objectReferenceValue != null) return 0;

        mediatorProp.objectReferenceValue = mediator;
        so.ApplyModifiedProperties();
        Debug.Log(LogPrefix + "   修復: " + label + " の Mediator を " + mediator.gameObject.name + " に設定しました。");
        return 1;
    }

    // XRI 公式バインドパス（{Primary2DAxis} = Usage ベース。Quest/OpenXR で正しくスティックに解決される）
    private const string BindLeftMove  = "<XRController>{LeftHand}/{Primary2DAxis}";
    private const string BindRightMove = "<XRController>{RightHand}/{Primary2DAxis}";
    private const string BindLeftTurn  = "<XRController>{LeftHand}/{Primary2DAxis}";
    private const string BindRightTurn = "<XRController>{RightHand}/{Primary2DAxis}";

    private static int EnsureMoveInput(ContinuousMoveProvider moveProvider)
    {
        if (moveProvider == null) return 0;

        SerializedObject so = new SerializedObject(moveProvider);
        int fixes = 0;

        fixes += EnsureXRInputValueReader(so, "m_LeftHandMoveInput",
            "Left Hand Move", BindLeftMove, "MoveProvider.LeftHand");
        fixes += EnsureXRInputValueReader(so, "m_RightHandMoveInput",
            "Right Hand Move", BindRightMove, "MoveProvider.RightHand");

        if (fixes > 0)
        {
            so.ApplyModifiedProperties();
        }

        return fixes;
    }

    private static int EnsureTurnInput(ContinuousTurnProvider turnProvider)
    {
        if (turnProvider == null) return 0;

        SerializedObject so = new SerializedObject(turnProvider);
        int fixes = 0;

        fixes += EnsureXRInputValueReader(so, "m_LeftHandTurnInput",
            "Left Hand Turn", BindLeftTurn, "TurnProvider.LeftHand");
        fixes += EnsureXRInputValueReader(so, "m_RightHandTurnInput",
            "Right Hand Turn", BindRightTurn, "TurnProvider.RightHand");

        if (fixes > 0)
        {
            so.ApplyModifiedProperties();
        }

        return fixes;
    }

    /// <summary>
    /// XRI 3.x の XRInputValueReader 構造に合わせた入力設定。
    /// 構造: m_InputSourceMode (enum), m_InputAction (InputAction), m_InputActionReference (ref)
    /// m_InputSourceMode: 0=Unused, 1=InputAction, 2=InputActionReference, 3=ObjectReference, 4=ManualValue
    /// バインドパスが既存と異なる場合は必ず更新する（thumbstick -> {Primary2DAxis} 修正のため）。
    /// </summary>
    private static int EnsureXRInputValueReader(SerializedObject so, string propertyName,
        string actionName, string bindingPath, string label)
    {
        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop == null)
        {
            Debug.LogWarning(LogPrefix + "   " + label + ": プロパティ `" + propertyName + "` が見つかりません。");
            return 0;
        }

        // InputActionReference が設定済みなら触らない
        SerializedProperty refProp = prop.FindPropertyRelative("m_InputActionReference");
        if (refProp != null && refProp.objectReferenceValue != null)
        {
            Debug.Log(LogPrefix + "   " + label + ": InputActionReference 設定済み。スキップ。");
            return 0;
        }

        // m_InputAction のバインドを確認
        SerializedProperty actionProp = prop.FindPropertyRelative("m_InputAction");
        if (actionProp == null)
        {
            Debug.LogWarning(LogPrefix + "   " + label + ": m_InputAction が見つかりません。手動設定が必要です。");
            return 0;
        }

        // 既存のバインドパスを確認して正しければスキップ、違えば上書き
        SerializedProperty bindingsProp = actionProp.FindPropertyRelative("m_SingletonActionBindings");
        if (bindingsProp != null && bindingsProp.arraySize > 0)
        {
            SerializedProperty firstBind = bindingsProp.GetArrayElementAtIndex(0);
            SerializedProperty existingPathProp = firstBind.FindPropertyRelative("m_Path");
            if (existingPathProp != null && existingPathProp.stringValue == bindingPath)
            {
                Debug.Log(LogPrefix + "   " + label + ": 正しいバインド設定済み（" + bindingPath + "）。スキップ。");
                return 0;
            }
            else
            {
                string existing = existingPathProp != null ? existingPathProp.stringValue : "(null)";
                Debug.Log(LogPrefix + "   " + label + ": バインドパスを更新します: \"" + existing + "\" → \"" + bindingPath + "\"");
            }
        }

        // ── m_InputSourceMode を InputAction (= 1) に設定 ──
        SerializedProperty modeProp = prop.FindPropertyRelative("m_InputSourceMode");
        if (modeProp != null)
        {
            modeProp.intValue = 1; // InputAction
        }

        // ── m_InputAction を設定 ──
        SerializedProperty actionNameProp = actionProp.FindPropertyRelative("m_Name");
        if (actionNameProp != null)
        {
            actionNameProp.stringValue = actionName;
        }

        // アクション自身の ID（なければ生成）
        SerializedProperty actionIdProp = actionProp.FindPropertyRelative("m_Id");
        if (actionIdProp != null && string.IsNullOrEmpty(actionIdProp.stringValue))
        {
            actionIdProp.stringValue = System.Guid.NewGuid().ToString();
        }

        SerializedProperty expectedControlTypeProp = actionProp.FindPropertyRelative("m_ExpectedControlType");
        if (expectedControlTypeProp != null)
        {
            expectedControlTypeProp.stringValue = "Vector2";
        }

        SerializedProperty actionTypeProp = actionProp.FindPropertyRelative("m_Type");
        if (actionTypeProp != null)
        {
            actionTypeProp.intValue = 1; // Value
        }

        // Value 型アクションは initialStateCheck=true でデバイス現在値を即座に読む
        SerializedProperty initialStateCheckProp = actionProp.FindPropertyRelative("m_InitialStateCheck");
        if (initialStateCheckProp != null)
        {
            initialStateCheckProp.boolValue = true;
        }

        // バインディング追加 / 上書き
        if (bindingsProp != null)
        {
            bindingsProp.arraySize = 1;
            SerializedProperty binding = bindingsProp.GetArrayElementAtIndex(0);

            SerializedProperty pathProp = binding.FindPropertyRelative("m_Path");
            if (pathProp != null) pathProp.stringValue = bindingPath;

            SerializedProperty interactionsProp = binding.FindPropertyRelative("m_Interactions");
            if (interactionsProp != null) interactionsProp.stringValue = "";

            SerializedProperty processorsProp = binding.FindPropertyRelative("m_Processors");
            if (processorsProp != null) processorsProp.stringValue = "";

            // バインディング ID（なければ生成、あれば維持）
            SerializedProperty bindingIdProp = binding.FindPropertyRelative("m_Id");
            if (bindingIdProp != null && string.IsNullOrEmpty(bindingIdProp.stringValue))
            {
                bindingIdProp.stringValue = System.Guid.NewGuid().ToString();
            }
        }

        Debug.Log(LogPrefix + "   設定: " + label + " にインライン InputAction を設定しました (" + bindingPath + ")");
        return 1;
    }

    // ──────────────────────────────────────────────
    //  ランタイム診断追加
    // ──────────────────────────────────────────────
    [MenuItem("ABI/Event/XRI Locomotion ランタイム診断追加")]
    public static void AddRuntimeCheck()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject xrOriginGo = FindSceneObject(scene, "XR Origin (VR)");
        if (xrOriginGo == null)
        {
            Debug.LogError(LogPrefix + " `XR Origin (VR)` が見つかりません。");
            return;
        }

        // 既存があれば削除
        var existing = xrOriginGo.GetComponent<ABIVRLocomotionRuntimeCheck>();
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        Undo.AddComponent<ABIVRLocomotionRuntimeCheck>(xrOriginGo);
        if (!Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }
        Debug.Log(LogPrefix + " ABIVRLocomotionRuntimeCheck を `XR Origin (VR)` に追加しました。Play して Console を確認してください。");
    }

    // ──────────────────────────────────────────────
    //  汎用ヘルパー
    // ──────────────────────────────────────────────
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

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrWhiteSpace(objectName))
        {
            return null;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject found = FindInHierarchy(roots[i] != null ? roots[i].transform : null, objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static GameObject FindInHierarchy(Transform current, string objectName)
    {
        if (current == null) return null;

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
