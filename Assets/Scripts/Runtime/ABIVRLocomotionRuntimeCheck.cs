using System.Collections;
using System.Collections.Generic;
using UnityEngine;
// Legacy XR API（UnityEngine.XR.InputDevices, InputDeviceCharacteristics）
// UnityEngine.InputSystem との衝突を避けるため using は付けず、完全修飾名を使う
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

/// <summary>
/// VR Locomotion ランタイム診断スクリプト。
/// Play 中に XR Origin に一時的にアタッチして、入力値・コンポーネント状態をログ出力する。
/// 5秒後に自動で自分を削除する。
/// Editor で「ABI/Event/XRI Locomotion ランタイム診断追加」から追加してください。
/// </summary>
[DisallowMultipleComponent]
public class ABIVRLocomotionRuntimeCheck : MonoBehaviour
{
    private const string LogPrefix = "[ABI/VR診断]";

    private ContinuousMoveProvider _moveProvider;
    private ContinuousTurnProvider _turnProvider;

    void Start()
    {
        _moveProvider = FindFirstObjectByType<ContinuousMoveProvider>();
        _turnProvider = FindFirstObjectByType<ContinuousTurnProvider>();

        Debug.Log(LogPrefix + " === VR Locomotion ランタイム診断 開始（5秒後に自動削除）===");
        LogComponentStatus();
        LogConnectedDevices();
        StartCoroutine(InputPollingLoop());
    }

    void LogComponentStatus()
    {
        Debug.Log(LogPrefix + " --- コンポーネント状態 ---");

        if (_moveProvider != null)
        {
            Debug.Log(LogPrefix + " ContinuousMoveProvider: enabled=" + _moveProvider.enabled
                + ", active=" + _moveProvider.gameObject.activeInHierarchy
                + ", moveSpeed=" + _moveProvider.moveSpeed
                + ", path=" + GetPath(_moveProvider.gameObject));
        }
        else
        {
            Debug.LogError(LogPrefix + " ContinuousMoveProvider: 見つかりません！");
        }

        if (_turnProvider != null)
        {
            Debug.Log(LogPrefix + " ContinuousTurnProvider: enabled=" + _turnProvider.enabled
                + ", active=" + _turnProvider.gameObject.activeInHierarchy);
        }
        else
        {
            Debug.LogError(LogPrefix + " ContinuousTurnProvider: 見つかりません！");
        }
    }

    void LogConnectedDevices()
    {
        // ─── Legacy XR InputDevices（UnityEngine.XR 完全修飾）───
        Debug.Log(LogPrefix + " --- 接続デバイス（Legacy XR InputDevices）---");
        var allDevices = new List<UnityEngine.XR.InputDevice>();
        UnityEngine.XR.InputDevices.GetDevices(allDevices);
        Debug.Log(LogPrefix + " 接続デバイス数: " + allDevices.Count);
        foreach (var d in allDevices)
        {
            Debug.Log(LogPrefix + "   デバイス: \"" + d.name
                + "\" isValid=" + d.isValid
                + " characteristics=" + d.characteristics);
        }

#if ENABLE_INPUT_SYSTEM
        // ─── New InputSystem（完全修飾で衝突回避）───
        Debug.Log(LogPrefix + " --- 接続デバイス（InputSystem）---");
        var isDevices = UnityEngine.InputSystem.InputSystem.devices;
        Debug.Log(LogPrefix + " InputSystem デバイス数: " + isDevices.Count);
        foreach (var d in isDevices)
        {
            Debug.Log(LogPrefix + "   IS: " + d.GetType().Name + " | " + d.displayName + " | added=" + d.added);
        }
#endif
    }

    IEnumerator InputPollingLoop()
    {
        for (int i = 0; i < 5; i++)
        {
            yield return new WaitForSeconds(1f);
            Debug.Log(LogPrefix + " --- 入力値チェック [" + (i + 1) + "/5] ---");

            // Legacy XR 入力（OpenXR/Quest で最も確実な方法）
            LogLegacyAxis(UnityEngine.XR.InputDeviceCharacteristics.Left, "Left");
            LogLegacyAxis(UnityEngine.XR.InputDeviceCharacteristics.Right, "Right");

#if ENABLE_INPUT_SYSTEM
            LogInputSystemAxes();
#endif
        }

        Debug.Log(LogPrefix + " === 診断完了。スクリプトを削除します ===");
        Destroy(this);
    }

    void LogLegacyAxis(UnityEngine.XR.InputDeviceCharacteristics side, string sideName)
    {
        var devs = new List<UnityEngine.XR.InputDevice>();
        UnityEngine.XR.InputDevices.GetDevicesWithCharacteristics(
            UnityEngine.XR.InputDeviceCharacteristics.Controller
            | UnityEngine.XR.InputDeviceCharacteristics.HeldInHand
            | side,
            devs);

        if (devs.Count == 0)
        {
            Debug.LogWarning(LogPrefix + " [Legacy XR] " + sideName
                + " コントローラーが見つかりません！（Quest が PC と接続されていますか？）");
            return;
        }

        foreach (var d in devs)
        {
            bool ok = d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 axis);
            Debug.Log(LogPrefix + " [Legacy XR] " + sideName + " primary2DAxis: "
                + (ok ? axis.ToString("F3") + "  magnitude=" + axis.magnitude.ToString("F3")
                      : "読み取り失敗（TryGetFeatureValue=false）"));
        }
    }

#if ENABLE_INPUT_SYSTEM
    void LogInputSystemAxes()
    {
        bool found = false;
        foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
        {
            // thumbstick / joystick を探す（型はデバイス依存なので名前で検索）
            UnityEngine.InputSystem.InputControl ctrl = null;
            ctrl = ctrl ?? device.TryGetChildControl("thumbstick");
            ctrl = ctrl ?? device.TryGetChildControl("joystick");

            if (ctrl is UnityEngine.InputSystem.Controls.StickControl stick)
            {
                Vector2 val = stick.ReadValue();
                Debug.Log(LogPrefix + " [IS] " + device.displayName
                    + " [" + ctrl.name + "] = " + val.ToString("F3"));
                found = true;
            }
            else if (ctrl is UnityEngine.InputSystem.Controls.Vector2Control v2c)
            {
                Vector2 val = v2c.ReadValue();
                Debug.Log(LogPrefix + " [IS] " + device.displayName
                    + " [" + ctrl.name + "] = " + val.ToString("F3"));
                found = true;
            }
        }

        if (!found)
        {
            Debug.LogWarning(LogPrefix + " [IS] thumbstick/joystick を持つデバイスが見つかりません。"
                + " InputSystem で XR デバイスが認識されていない可能性があります。");
        }
    }
#endif

    static string GetPath(GameObject go)
    {
        if (go == null) return "(null)";
        string path = go.name;
        Transform p = go.transform.parent;
        while (p != null) { path = p.name + "/" + path; p = p.parent; }
        return path;
    }
}
