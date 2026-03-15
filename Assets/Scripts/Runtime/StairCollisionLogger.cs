// ============================================================
// StairCollisionLogger.cs  ―  一時デバッグ専用 ランタイムコンポーネント
// 目的: OnControllerColliderHit で実衝突相手をリアルタイムにログ出力する
// 使い方: XR Origin (VR) の GameObject に AddComponent → Play Mode 実行
// 削除方法: GameObject からコンポーネントを外し、このファイルを削除する
// ============================================================
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class StairCollisionLogger : MonoBehaviour
{
    [Header("フィルタ設定")]
    [Tooltip("この Y 座標以上でのみログ出力する（2F 下階段あたり = 4.0）")]
    public float minY = 4.0f;

    [Tooltip("この Y 座標以下でのみログ出力する（3F 着地 = 8.0）")]
    public float maxY = 9.0f;

    [Tooltip("同一 Collider の重複ログを抑制する（秒）")]
    public float duplicateSuppressSeconds = 1.0f;

    [Tooltip("Trigger との接触もログに含める")]
    public bool logTriggers = true;

    // 重複抑制用
    private readonly Dictionary<int, float> _lastLogTime = new Dictionary<int, float>();

    // CharacterController 参照（自動取得）
    private CharacterController _cc;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        if (_cc == null)
        {
            Debug.LogWarning("[StairCollisionLogger] CharacterController が見つかりません。" +
                             "このコンポーネントは XR Origin (VR) にアタッチしてください。", this);
        }
    }

    private void Start()
    {
        Debug.Log($"[StairCollisionLogger] 開始。監視 Y 範囲: {minY} ～ {maxY}", this);
    }

    // CharacterController が物理衝突したとき呼ばれる
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float posY = transform.position.y;
        if (posY < minY || posY > maxY) return;

        var col = hit.collider;
        if (col == null) return;
        if (!logTriggers && col.isTrigger) return;

        int instanceID = col.GetInstanceID();
        float now = Time.time;
        if (_lastLogTime.TryGetValue(instanceID, out float last) &&
            now - last < duplicateSuppressSeconds)
            return;
        _lastLogTime[instanceID] = now;

        string path    = GetPath(col.gameObject);
        string colType = col.GetType().Name;
        string layer   = LayerMask.LayerToName(col.gameObject.layer) + $" ({col.gameObject.layer})";

        // 接触法線から方向を判定（壁判定のヒント）
        float normalDot = Vector3.Dot(hit.normal, Vector3.up);
        string surface  = normalDot > 0.7f  ? "Floor/Slope" :
                          normalDot < -0.7f ? "Ceiling"     : "Wall/Side";

        Debug.Log(
            $"[StairCollisionLogger] OnControllerColliderHit\n" +
            $"  PlayerY:   {posY:F3}\n" +
            $"  Surface:   {surface} (normal.y={normalDot:F3})\n" +
            $"  Name:      {col.gameObject.name}\n" +
            $"  Path:      {path}\n" +
            $"  Collider:  {colType}\n" +
            $"  isTrigger: {col.isTrigger}\n" +
            $"  enabled:   {col.enabled}\n" +
            $"  Layer:     {layer}\n" +
            $"  HitPoint:  {hit.point}\n" +
            $"  HitNormal: {hit.normal}",
            col.gameObject);
    }

    // ---- Y 範囲と CharacterController 状態を毎フレーム表示（任意） ----
    private void Update()
    {
        if (_cc == null) return;
        // 毎フレームではなく、0.5秒ごとにスロットリング
        if (Time.frameCount % 30 != 0) return;

        float posY = transform.position.y;
        if (posY >= minY && posY <= maxY)
        {
            Debug.Log(
                $"[StairCollisionLogger] PlayerPos={transform.position:F3}  " +
                $"isGrounded={_cc.isGrounded}  velocity={_cc.velocity:F2}");
        }
    }

    // ---- ヘルパー ----
    private static string GetPath(GameObject go)
    {
        var path = go.name;
        var t = go.transform.parent;
        while (t != null)
        {
            path = t.name + "/" + path;
            t = t.parent;
        }
        return path;
    }
}
