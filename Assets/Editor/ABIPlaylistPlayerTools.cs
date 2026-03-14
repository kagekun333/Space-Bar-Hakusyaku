using UnityEditor;
using UnityEngine;

public static class ABIPlaylistPlayerTools
{
    private const string MenuPath = "ABI/Event/Add Playlist Player To MusicSystem";

    [MenuItem(MenuPath)]
    private static void AddPlaylistPlayerToMusicSystem()
    {
        GameObject musicSystem = GameObject.Find("MusicSystem");
        if (musicSystem == null)
        {
            Debug.LogWarning("[ABI/Event] シーン内に MusicSystem が見つかりません。");
            return;
        }

        AudioSource audioSource = musicSystem.GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = musicSystem.AddComponent<AudioSource>();
            Debug.Log("[ABI/Event] MusicSystem に AudioSource を追加しました。");
        }

        audioSource.loop = false;
        audioSource.playOnAwake = false;

        if (musicSystem.GetComponent<ABIPlaylistPlayer>() == null)
        {
            musicSystem.AddComponent<ABIPlaylistPlayer>();
            Debug.Log("[ABI/Event] MusicSystem に ABIPlaylistPlayer を追加しました。");
        }
        else
        {
            Debug.Log("[ABI/Event] MusicSystem にすでに ABIPlaylistPlayer があります。");
        }

        Selection.activeGameObject = musicSystem;
    }
}
