// ============================================================
// StairColliderDebugger.cs  ―  一時デバッグ専用 EditorWindow
// 目的: 2F→3F 中間平場の見えない壁の原因 Collider を特定する
// 削除方法: このファイルを Assets/Editor/ から削除するだけ
// ============================================================
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class StairColliderDebugger : EditorWindow
{
    // ---- 計測パラメータ ----
    private Vector3 _center = new Vector3(0.38f, 6.2f, 15.0f); // SM_Stairs4 中間付近（初期値）
    private float   _capsuleRadius = 0.15f;   // CharacterController Radius
    private float   _capsuleHeight = 1.8f;    // CharacterController Height
    private bool    _useXROrigin   = false;
    private bool    _includeInactive = false;

    // ---- SceneView 描画用 ----
    private readonly List<Collider> _hits = new List<Collider>();
    private bool _drawn = false;

    // ---- LayerMask ----
    private LayerMask _layerMask = ~0; // All layers
    private string _layerMaskField = "-1";

    // ---- スクロール ----
    private Vector2 _scroll;

    // ---- ウィンドウを開く ----
    [MenuItem("ABI/Debug/Stair Collider Debugger")]
    public static void Open()
    {
        var w = GetWindow<StairColliderDebugger>("Stair Collider Debugger");
        w.minSize = new Vector2(400, 500);
        SceneView.duringSceneGui += w.OnSceneGUI;
    }

    private void OnDestroy()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        _hits.Clear();
        SceneView.RepaintAll();
    }

    // ---- GUI ----
    private void OnGUI()
    {
        EditorGUILayout.LabelField("■ Capsule Scan パラメータ", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "CharacterController 相当のカプセルでOverlapCapsuleを実行し、\n" +
            "ヒットしたColliderを列挙します。\n" +
            "初期座標: SM_Stairs4 中間付近 (x=0.38, y=6.2, z=15.0)",
            MessageType.Info);

        _useXROrigin = EditorGUILayout.Toggle("XR Origin の現在位置を使用", _useXROrigin);

        using (new EditorGUI.DisabledScope(_useXROrigin))
        {
            _center = EditorGUILayout.Vector3Field("Center（カプセル中心）", _center);
        }

        _capsuleRadius = EditorGUILayout.Slider("Capsule Radius", _capsuleRadius, 0.05f, 1.0f);
        _capsuleHeight = EditorGUILayout.Slider("Capsule Height", _capsuleHeight, 0.5f, 3.0f);
        _includeInactive = EditorGUILayout.Toggle("Inactive な Collider も対象", _includeInactive);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Layer Mask (-1=All)", GUILayout.Width(150));
        _layerMaskField = EditorGUILayout.TextField(_layerMaskField);
        if (int.TryParse(_layerMaskField, out int lm)) _layerMask = lm;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("▶ Scan 実行", GUILayout.Height(36)))
                RunScan();

            if (GUILayout.Button("✕ クリア", GUILayout.Height(36), GUILayout.Width(80)))
            {
                _hits.Clear();
                _drawn = false;
                SceneView.RepaintAll();
                Repaint();
            }
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField($"■ ヒット件数: {_hits.Count}", EditorStyles.boldLabel);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        for (int i = 0; i < _hits.Count; i++)
        {
            var col = _hits[i];
            if (col == null) continue;

            var go = col.gameObject;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"[{i}] {go.name}", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("  Path:      " + GetPath(go));
                EditorGUILayout.LabelField("  Collider:  " + col.GetType().Name);
                EditorGUILayout.LabelField("  isTrigger: " + col.isTrigger);
                EditorGUILayout.LabelField("  enabled:   " + col.enabled);
                EditorGUILayout.LabelField("  Layer:     " + LayerMask.LayerToName(go.layer) + $" ({go.layer})");
                EditorGUILayout.LabelField("  Bounds:    " + col.bounds);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Select", GUILayout.Width(70)))
                        Selection.activeGameObject = go;
                    if (GUILayout.Button("Ping", GUILayout.Width(60)))
                        EditorGUIUtility.PingObject(go);
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    // ---- スキャン本体 ----
    private void RunScan()
    {
        _hits.Clear();
        _drawn = false;

        Vector3 center = _center;

        // XR Origin の位置を使う場合
        if (_useXROrigin)
        {
            var xrOrigin = FindXROrigin();
            if (xrOrigin != null)
            {
                center = xrOrigin.transform.position + Vector3.up * (_capsuleHeight * 0.5f);
                _center = center;
            }
            else
            {
                Debug.LogWarning("[StairColliderDebugger] XR Origin / CharacterController が見つかりません。Center 座標を使用します。");
            }
        }

        // カプセルの上下端を算出
        float halfHeight = _capsuleHeight * 0.5f;
        float innerHalf  = Mathf.Max(halfHeight - _capsuleRadius, 0f);
        Vector3 p0 = center - Vector3.up * innerHalf; // 下端球の中心
        Vector3 p1 = center + Vector3.up * innerHalf; // 上端球の中心

        Collider[] results = Physics.OverlapCapsule(p0, p1, _capsuleRadius, _layerMask,
            _includeInactive ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.UseGlobal);

        Debug.Log($"[StairColliderDebugger] OverlapCapsule @ center={center} radius={_capsuleRadius} height={_capsuleHeight}");
        Debug.Log($"[StairColliderDebugger] ヒット件数: {results.Length}");

        foreach (var col in results)
        {
            if (col == null) continue;
            _hits.Add(col);

            string path      = GetPath(col.gameObject);
            string colType   = col.GetType().Name;
            string isTrigger = col.isTrigger.ToString();
            string enabled   = col.enabled.ToString();
            string layer     = LayerMask.LayerToName(col.gameObject.layer) + $" ({col.gameObject.layer})";
            string bounds    = col.bounds.ToString();

            Debug.Log(
                $"[StairColliderDebugger] HIT\n" +
                $"  Name:      {col.gameObject.name}\n" +
                $"  Path:      {path}\n" +
                $"  Collider:  {colType}\n" +
                $"  isTrigger: {isTrigger}\n" +
                $"  enabled:   {enabled}\n" +
                $"  Layer:     {layer}\n" +
                $"  Bounds:    {bounds}",
                col.gameObject);
        }

        _drawn = true;
        SceneView.RepaintAll();
        Repaint();
    }

    // ---- SceneView Gizmo 描画 ----
    private void OnSceneGUI(SceneView sv)
    {
        if (!_drawn) return;

        // カプセル形状を描画
        float halfHeight = _capsuleHeight * 0.5f;
        float innerHalf  = Mathf.Max(halfHeight - _capsuleRadius, 0f);
        Vector3 p0 = _center - Vector3.up * innerHalf;
        Vector3 p1 = _center + Vector3.up * innerHalf;

        Handles.color = new Color(0f, 1f, 0f, 0.4f);
        Handles.DrawWireDisc(p0, Vector3.up,    _capsuleRadius);
        Handles.DrawWireDisc(p1, Vector3.up,    _capsuleRadius);
        Handles.DrawWireDisc(_center, Vector3.up,    _capsuleRadius);
        Handles.DrawWireDisc(_center, Vector3.right, _capsuleRadius);
        Handles.DrawLine(p0 + Vector3.right  * _capsuleRadius, p1 + Vector3.right  * _capsuleRadius);
        Handles.DrawLine(p0 - Vector3.right  * _capsuleRadius, p1 - Vector3.right  * _capsuleRadius);
        Handles.DrawLine(p0 + Vector3.forward * _capsuleRadius, p1 + Vector3.forward * _capsuleRadius);
        Handles.DrawLine(p0 - Vector3.forward * _capsuleRadius, p1 - Vector3.forward * _capsuleRadius);

        // ヒットした Collider の Bounds を赤でハイライト
        Handles.color = new Color(1f, 0.2f, 0.2f, 0.35f);
        foreach (var col in _hits)
        {
            if (col == null) continue;
            Bounds b = col.bounds;
            Handles.DrawWireCube(b.center, b.size);

            // ラベル表示
            Handles.Label(b.center + Vector3.up * (b.extents.y + 0.1f),
                col.gameObject.name + "\n" + col.GetType().Name,
                EditorStyles.miniLabel);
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

    private static GameObject FindXROrigin()
    {
        // "XR Origin (VR)" または CharacterController を持つ GameObject を探す
        var cc = FindObjectOfType<CharacterController>();
        if (cc != null) return cc.gameObject;

        var go = GameObject.Find("XR Origin (VR)");
        if (go != null) return go;
        go = GameObject.Find("XR Origin");
        return go;
    }
}
#endif
