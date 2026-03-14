using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ABIEventLayoutTools
{
    private const string MenuAutoPlace = "ABI/Event/Auto Place Markers";
    private const string MenuValidate = "ABI/Event/Validate Marker Layout";
    private const string TargetSceneName = "ABI_Event_Main";
    private const string LogPrefix = "[ABI/Layout]";

    private const string XrOriginName = "XR Origin (VR)";
    private const string VenueName = "Space Bar Hakusyaku";
    private const string SpawnPointName = "SpawnPoint_Entrance";
    private const string StageCenterName = "StageCenter";
    private const string PhotoSpotName = "PhotoSpot_01";

    private const float SpawnDistanceDefault = 6f;
    private const float SpawnDistanceMin = 4f;
    private const float SpawnDistanceMax = 8f;
    private const float PhotoDistanceDefault = 4.5f;
    private const float PhotoDistanceMin = 3f;
    private const float PhotoDistanceMax = 6f;
    private const float PhotoSideOffset = 2f;
    private const float FloorRayHeight = 10f;
    private const float FloorRayDistance = 50f;

    [MenuItem(MenuAutoPlace)]
    public static void AutoPlaceMarkers()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブなシーンを取得できません。");
            return;
        }

        WarnIfNotTargetScene(scene);

        GameObject xrOrigin = FindSceneObject(scene, XrOriginName);
        if (xrOrigin == null)
        {
            Debug.LogError(LogPrefix + " `XR Origin (VR)` が見つからないため、自動配置を中断しました。");
            return;
        }

        GameObject venue = FindSceneObject(scene, VenueName);
        bool hasVenueBounds = TryCalculateRendererBounds(venue, out Bounds venueBounds);
        if (venue != null && !hasVenueBounds)
        {
            Debug.LogWarning(LogPrefix + " `Space Bar Hakusyaku` は見つかりましたが Renderer Bounds を取得できませんでした。XR Origin 基準で配置します。");
        }
        else if (venue == null)
        {
            Debug.LogWarning(LogPrefix + " `Space Bar Hakusyaku` が見つからないため、XR Origin 基準の簡易配置を使用します。");
        }

        bool changed = false;

        GameObject stageCenter = GetOrCreateSceneObject(scene, StageCenterName, xrOrigin.transform.position, ref changed);
        GameObject spawnPoint = GetOrCreateSceneObject(scene, SpawnPointName, xrOrigin.transform.position, ref changed);
        GameObject photoSpot = GetOrCreateSceneObject(scene, PhotoSpotName, xrOrigin.transform.position, ref changed);

        Vector3 xrPosition = xrOrigin.transform.position;
        float fallbackY = xrPosition.y;

        Vector3 stagePosition = hasVenueBounds ? venueBounds.center : xrPosition + new Vector3(0f, 0f, 2f);
        stagePosition = SnapToFloor(stagePosition, stageCenter.transform.position.y, fallbackY, StageCenterName);

        Vector3 baseForward = DeterminePrimaryForward(xrOrigin.transform, stagePosition, hasVenueBounds ? venueBounds : default);
        float spawnDistance = hasVenueBounds ? Mathf.Clamp(venueBounds.extents.z + 2f, SpawnDistanceMin, SpawnDistanceMax) : SpawnDistanceDefault;
        float photoDistance = hasVenueBounds ? Mathf.Clamp(venueBounds.extents.x + 1.5f, PhotoDistanceMin, PhotoDistanceMax) : PhotoDistanceDefault;
        float photoSideDistance = hasVenueBounds ? Mathf.Clamp(venueBounds.extents.x * 0.5f, 1.5f, 3f) : PhotoSideOffset;

        Vector3 spawnPosition = stagePosition - (baseForward * spawnDistance);
        spawnPosition = SnapToFloor(spawnPosition, spawnPoint.transform.position.y, stagePosition.y, SpawnPointName);

        Vector3 photoDirection = (baseForward + (xrOrigin.transform.right.sqrMagnitude > 0.0001f ? xrOrigin.transform.right : Vector3.right) * 0.75f).normalized;
        if (photoDirection.sqrMagnitude < 0.0001f)
        {
            photoDirection = new Vector3(0.7071f, 0f, 0.7071f);
        }

        Vector3 photoPosition = stagePosition + (photoDirection * photoDistance) + ((xrOrigin.transform.right.sqrMagnitude > 0.0001f ? xrOrigin.transform.right : Vector3.right) * photoSideDistance);
        photoPosition = SnapToFloor(photoPosition, photoSpot.transform.position.y, stagePosition.y, PhotoSpotName);

        changed |= ApplyTransform(stageCenter.transform, stagePosition, Quaternion.identity, "Place StageCenter");
        changed |= ApplyLookAtTransform(spawnPoint.transform, spawnPosition, stagePosition, "Place SpawnPoint_Entrance");
        changed |= ApplyLookAtTransform(photoSpot.transform, photoPosition, stagePosition, "Place PhotoSpot_01");

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log(LogPrefix + " マーカー自動配置を完了しました。" + (changed ? " 変更を適用しています。" : " 既存配置を確認し、シーンを Dirty に設定しました。"));

        ValidateMarkerLayoutInternal(scene, false);
    }

    [MenuItem(MenuValidate)]
    public static void ValidateMarkerLayout()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブなシーンを取得できません。");
            return;
        }

        ValidateMarkerLayoutInternal(scene, true);
    }

    private static void ValidateMarkerLayoutInternal(Scene scene, bool logSceneWarning)
    {
        if (logSceneWarning)
        {
            WarnIfNotTargetScene(scene);
        }

        GameObject xrOrigin = FindSceneObject(scene, XrOriginName);
        GameObject spawnPoint = FindSceneObject(scene, SpawnPointName);
        GameObject stageCenter = FindSceneObject(scene, StageCenterName);
        GameObject photoSpot = FindSceneObject(scene, PhotoSpotName);

        if (xrOrigin == null)
        {
            Debug.LogError(LogPrefix + " 必須オブジェクト `XR Origin (VR)` が見つかりません。");
        }
        else
        {
            Debug.Log(LogPrefix + " OK: `XR Origin (VR)` 座標 " + FormatVector3(xrOrigin.transform.position));
        }

        LogMarkerPresence(spawnPoint, SpawnPointName);
        LogMarkerPresence(stageCenter, StageCenterName);
        LogMarkerPresence(photoSpot, PhotoSpotName);

        bool hasFatal = xrOrigin == null || spawnPoint == null || stageCenter == null || photoSpot == null;
        if (hasFatal)
        {
            Debug.LogError(LogPrefix + " 必須マーカーが不足しているため、レイアウト検証を完了できませんでした。");
            return;
        }

        float spawnToStage = Vector3.Distance(spawnPoint.transform.position, stageCenter.transform.position);
        float photoToStage = Vector3.Distance(photoSpot.transform.position, stageCenter.transform.position);
        float spawnFacingDot = CalculateFacingDot(spawnPoint.transform, stageCenter.transform.position);
        float photoFacingDot = CalculateFacingDot(photoSpot.transform, stageCenter.transform.position);

        Debug.Log(LogPrefix + " Spawn→Stage 距離: " + spawnToStage.ToString("F2") + "m");
        Debug.Log(LogPrefix + " Photo→Stage 距離: " + photoToStage.ToString("F2") + "m");
        Debug.Log(LogPrefix + " Spawn の向き dot: " + spawnFacingDot.ToString("F3"));
        Debug.Log(LogPrefix + " Photo の向き dot: " + photoFacingDot.ToString("F3"));

        bool ok = true;

        if (spawnToStage < 2f || spawnToStage > 12f)
        {
            ok = false;
            Debug.LogWarning(LogPrefix + " `SpawnPoint_Entrance` と `StageCenter` の距離が想定範囲外です。推奨: 2m〜12m");
        }

        if (photoToStage < 2f || photoToStage > 10f)
        {
            ok = false;
            Debug.LogWarning(LogPrefix + " `PhotoSpot_01` と `StageCenter` の距離が想定範囲外です。推奨: 2m〜10m");
        }

        if (spawnFacingDot < 0.75f)
        {
            ok = false;
            Debug.LogWarning(LogPrefix + " `SpawnPoint_Entrance` が `StageCenter` を十分に向いていません。");
        }

        if (photoFacingDot < 0.7f)
        {
            ok = false;
            Debug.LogWarning(LogPrefix + " `PhotoSpot_01` が `StageCenter` を十分に向いていません。");
        }

        if (ok)
        {
            Debug.Log(LogPrefix + " OK: マーカーレイアウトはMVP基準を満たしています。");
        }
        else
        {
            Debug.LogWarning(LogPrefix + " マーカーレイアウトに要調整箇所があります。必要に応じて手動で微調整してください。");
        }
    }

    private static void LogMarkerPresence(GameObject marker, string markerName)
    {
        if (marker == null)
        {
            Debug.LogWarning(LogPrefix + " Warning: `" + markerName + "` が見つかりません。");
            return;
        }

        Debug.Log(LogPrefix + " OK: `" + markerName + "` 座標 " + FormatVector3(marker.transform.position));
    }

    private static void WarnIfNotTargetScene(Scene scene)
    {
        if (scene.name != TargetSceneName)
        {
            Debug.LogWarning(LogPrefix + " 現在のアクティブシーンは `" + TargetSceneName + "` ではありません。シーン名: `" + scene.name + "`");
        }
    }

    private static GameObject GetOrCreateSceneObject(Scene scene, string objectName, Vector3 defaultPosition, ref bool changed)
    {
        GameObject existing = FindSceneObject(scene, objectName);
        if (existing != null)
        {
            return existing;
        }

        GameObject created = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(created, "Create " + objectName);
        SceneManager.MoveGameObjectToScene(created, scene);
        created.transform.position = defaultPosition;
        changed = true;
        Debug.Log(LogPrefix + " `" + objectName + "` が存在しなかったため新規作成しました。");
        return created;
    }

    private static bool ApplyTransform(Transform target, Vector3 worldPosition, Quaternion worldRotation, string undoName)
    {
        if (target == null)
        {
            return false;
        }

        bool positionChanged = Vector3.Distance(target.position, worldPosition) > 0.001f;
        bool rotationChanged = Quaternion.Angle(target.rotation, worldRotation) > 0.1f;
        if (!positionChanged && !rotationChanged)
        {
            return false;
        }

        Undo.RecordObject(target, undoName);
        target.position = worldPosition;
        target.rotation = worldRotation;
        return true;
    }

    private static bool ApplyLookAtTransform(Transform target, Vector3 worldPosition, Vector3 lookTarget, string undoName)
    {
        Vector3 flatLook = lookTarget - worldPosition;
        flatLook.y = 0f;
        Quaternion rotation = flatLook.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flatLook.normalized, Vector3.up) : target.rotation;
        return ApplyTransform(target, worldPosition, rotation, undoName);
    }

    private static Vector3 DeterminePrimaryForward(Transform xrOrigin, Vector3 stagePosition, Bounds venueBounds)
    {
        Vector3 forward = xrOrigin != null ? xrOrigin.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.0001f)
        {
            return forward.normalized;
        }

        if (venueBounds.size.sqrMagnitude > 0.0001f)
        {
            Vector3 venueForward = venueBounds.extents.z >= venueBounds.extents.x ? Vector3.forward : Vector3.right;
            return venueForward.normalized;
        }

        Vector3 toStage = stagePosition - (xrOrigin != null ? xrOrigin.position : Vector3.zero);
        toStage.y = 0f;
        if (toStage.sqrMagnitude > 0.0001f)
        {
            return toStage.normalized;
        }

        return Vector3.forward;
    }

    private static Vector3 SnapToFloor(Vector3 position, float currentY, float fallbackY, string objectName)
    {
        Vector3 rayOrigin = position + Vector3.up * FloorRayHeight;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hitInfo, FloorRayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position.y = hitInfo.point.y;
            return position;
        }

        float resolvedY = ResolvePositionY(currentY, fallbackY);
        position.y = resolvedY;
        Debug.LogWarning(LogPrefix + " `" + objectName + "` の床合わせに失敗しました。Collider 不在の可能性があるため Y=" + resolvedY.ToString("F2") + " を使用します。");
        return position;
    }

    private static float ResolvePositionY(float primaryY, float secondaryY)
    {
        if (!float.IsNaN(primaryY) && !float.IsInfinity(primaryY))
        {
            return primaryY;
        }

        if (!float.IsNaN(secondaryY) && !float.IsInfinity(secondaryY))
        {
            return secondaryY;
        }

        return 0f;
    }

    private static float CalculateFacingDot(Transform source, Vector3 lookTarget)
    {
        if (source == null)
        {
            return -1f;
        }

        Vector3 toTarget = lookTarget - source.position;
        toTarget.y = 0f;
        Vector3 forward = source.forward;
        forward.y = 0f;

        if (toTarget.sqrMagnitude < 0.0001f || forward.sqrMagnitude < 0.0001f)
        {
            return 1f;
        }

        return Vector3.Dot(forward.normalized, toTarget.normalized);
    }

    private static bool TryCalculateRendererBounds(GameObject target, out Bounds bounds)
    {
        bounds = default;
        if (target == null)
        {
            return false;
        }

        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
            {
                continue;
            }

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
                continue;
            }

            bounds.Encapsulate(renderer.bounds);
        }

        return found;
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

    private static string FormatVector3(Vector3 value)
    {
        return "(" + value.x.ToString("F2") + ", " + value.y.ToString("F2") + ", " + value.z.ToString("F2") + ")";
    }
}
