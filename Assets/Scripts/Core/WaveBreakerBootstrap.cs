using UnityEngine;

/// <summary>
/// Memasang sistem HP, level, XP orb, dan HUD secara otomatis saat Play,
/// supaya tidak perlu setup scene manual. Kalau objeknya sudah ada,
/// bootstrap tidak menggandakan.
/// </summary>
public static class WaveBreakerBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Setup()
    {
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        if (movement == null) return;

        var player = movement.gameObject;

        if (player.GetComponent<PlayerHealth>() == null)
            player.AddComponent<PlayerHealth>();

        if (player.GetComponent<PlayerLevel>() == null)
            player.AddComponent<PlayerLevel>();

        var cam = Camera.main;
        if (cam == null) return;

        if (cam.GetComponentInChildren<ScreenHud>(true) == null)
        {
            var hudGo = new GameObject("ScreenHud");
            hudGo.transform.SetParent(cam.transform, false);
            hudGo.AddComponent<ScreenHud>();
        }

        if (cam.GetComponentInChildren<LevelUpUI>(true) == null)
        {
            var uiGo = new GameObject("LevelUpUI");
            uiGo.transform.SetParent(cam.transform, false);
            uiGo.AddComponent<LevelUpUI>();
        }

        if (cam.GetComponentInChildren<BuffMenuUI>(true) == null)
        {
            var buffGo = new GameObject("BuffMenuUI");
            buffGo.transform.SetParent(cam.transform, false);
            buffGo.AddComponent<BuffMenuUI>();
        }
    }
}
