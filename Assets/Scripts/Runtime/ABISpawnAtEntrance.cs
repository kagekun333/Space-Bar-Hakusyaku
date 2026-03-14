using UnityEngine;

/// <summary>
/// ゲーム開始時に XR Origin (VR) を SpawnPoint_Entrance の位置に移動するスクリプト。
/// XR Origin (VR) にアタッチして使用する。
///
/// CharacterController が付いている XR Origin を安全に teleport するため、
/// CC を一時無効化してから transform.position を直接書き換える。
/// （以前使っていた MoveCameraToWorldLocation は「頭の位置」基準のため
///   床レベルに置いた SpawnPoint と相性が悪く、XR Origin が地面に埋まる原因になる）
///
/// [使い方]
///   1. `ABI/Event/Add Spawn At Entrance` を実行（自動で追加される）
///   2. Hierarchy の `SpawnPoint_Entrance` を入口ドア内側（ロビー）の床レベルに配置する
///   3. Play → 自動でエントランスからスタート
/// </summary>
[DisallowMultipleComponent]
public class ABISpawnAtEntrance : MonoBehaviour
{
    [Tooltip("スポーンするオブジェクト名（デフォルト: SpawnPoint_Entrance）")]
    public string spawnPointName = "SpawnPoint_Entrance";

    [Tooltip("スポーン時に SpawnPoint の向きに合わせるか（true 推奨）")]
    public bool matchRotation = true;

    void Awake()
    {
        ApplySpawn();
    }

    void ApplySpawn()
    {
        GameObject spawnPoint = GameObject.Find(spawnPointName);

        if (spawnPoint == null)
        {
            Debug.LogWarning("[ABI/Spawn] `" + spawnPointName + "` が見つかりません。"
                + " Hierarchy に `SpawnPoint_Entrance` を作成してエントランス床レベルに配置してください。");
            return;
        }

        Vector3 targetPos = spawnPoint.transform.position;
        float   targetYaw = spawnPoint.transform.eulerAngles.y;

        // CharacterController を一時無効化してから移動する（Unity 公式の CC teleport 方法）
        // enabled=false にしないと CC が現在位置を保持しようとして移動が無視される
        CharacterController cc = GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        transform.position = targetPos;

        if (matchRotation)
            transform.rotation = Quaternion.Euler(0f, targetYaw, 0f);

        if (cc != null) cc.enabled = true;

        Debug.Log("[ABI/Spawn] XR Origin をエントランスに移動しました: " + targetPos.ToString("F2"));
    }
}
