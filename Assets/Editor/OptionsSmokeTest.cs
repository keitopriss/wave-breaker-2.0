using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class OptionsSmokeTest
{
    private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    private static int failures;

    private static void Check(bool ok, string message)
    {
        if (ok) Debug.Log("[OptionsSmokeTest] OK: " + message);
        else
        {
            failures++;
            Debug.LogError("[OptionsSmokeTest] FAIL: " + message);
        }
    }

    public static void RunBatch()
    {
        failures = 0;
        var go = new GameObject("OptionsSmokeMenu");
        try
        {
            Test(go);
        }
        catch (Exception error)
        {
            failures++;
            Debug.LogError("[OptionsSmokeTest] EXCEPTION: " + error);
        }
        finally
        {
            GameAudio.SetMasterVolume(1f);
            UnityEngine.Object.DestroyImmediate(go);
            if (GameAudio.Instance != null) UnityEngine.Object.DestroyImmediate(GameAudio.Instance.gameObject);
        }

        Debug.Log("[OptionsSmokeTest] DONE failures=" + failures);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    private static void Test(GameObject go)
    {
        var menu = go.AddComponent<MainMenuUI>();
        typeof(MainMenuSceneSetup).GetMethod("AssignPortrait", PrivateStatic)
            .Invoke(null, new object[] { menu });
        typeof(MainMenuUI).GetMethod("Awake", PrivateInstance).Invoke(menu, null);

        Type screenType = typeof(MainMenuUI).GetNestedType("MenuScreen", BindingFlags.NonPublic);
        Type transitionType = typeof(MainMenuUI).GetNestedType("Transition", BindingFlags.NonPublic);
        FieldInfo screenField = typeof(MainMenuUI).GetField("screen", PrivateInstance);
        FieldInfo transitionField = typeof(MainMenuUI).GetField("transition", PrivateInstance);
        FieldInfo pendingField = typeof(MainMenuUI).GetField("pendingScreen", PrivateInstance);
        FieldInfo optionsVolumeField = typeof(MainMenuUI).GetField("optionsVolume", PrivateInstance);
        FieldInfo clockField = typeof(MainMenuUI).GetField("clock", PrivateInstance);

        // --- Baris OPTIONS di menu depan ---
        string[] labels = (string[])typeof(MainMenuUI).GetField("TitleLabels", PrivateStatic).GetValue(null);
        Check(labels.Length == 4 && labels[2] == "OPTIONS" && labels[3] == "KELUAR",
            "TitleLabels = MULAI,CARA MAIN,OPTIONS,KELUAR (dapat " + string.Join(",", labels) + ")");

        MethodInfo rowRect = typeof(MainMenuUI).GetMethod("TitleRowRect", PrivateStatic);
        var rect3 = (RectInt)rowRect.Invoke(null, new object[] { 3 });
        Check(rect3.y >= 0 && rect3.yMax <= 200 && rect3.height == 18,
            "tombol ke-4 muat di panel (dapat " + rect3 + ")");

        screenField.SetValue(menu, Enum.Parse(screenType, "Title"));
        transitionField.SetValue(menu, Enum.Parse(transitionType, "None"));
        typeof(MainMenuUI).GetMethod("ActivateTitle", PrivateInstance).Invoke(menu, new object[] { 2 });
        Check(transitionField.GetValue(menu).ToString() == "Out" &&
              pendingField.GetValue(menu).ToString() == "Options",
            "klik OPTIONS membuka layar Options");

        // --- Master volume: tersimpan & memengaruhi voice ---
        GameAudio.SetMasterVolume(0.5f);
        Check(Mathf.Abs(GameAudio.MasterVolume - 0.5f) < 0.001f, "MasterVolume = 0.5 setelah SetMasterVolume");
        float saved = PlayerPrefs.GetFloat("wavebreaker.settings.sfxVolume", -1f);
        Check(Mathf.Abs(saved - 0.5f) < 0.001f, "volume tersimpan ke PlayerPrefs (dapat " + saved + ")");

        var lastPlay = (Dictionary<string, float>)typeof(GameAudio)
            .GetField("LastPlay", PrivateStatic).GetValue(null);
        lastPlay.Clear();
        GameAudio.Play("ui_click"); // volume event 0.6 * master 0.5 = 0.3

        var voices = (List<AudioSource>)typeof(GameAudio)
            .GetField("voices", PrivateInstance).GetValue(GameAudio.Instance);
        bool foundScaled = voices.Exists(v => Mathf.Abs(v.volume - 0.3f) < 0.01f);
        Check(foundScaled, "voice yang diputar memakai volume master (0.6 * 0.5 = 0.3)");

        // --- Interaksi slider & tombol tes di layar Options ---
        screenField.SetValue(menu, Enum.Parse(screenType, "Options"));
        transitionField.SetValue(menu, Enum.Parse(transitionType, "None"));
        clockField.SetValue(menu, 1f);

        MethodInfo click = typeof(MainMenuUI).GetMethod("ClickAt", PrivateInstance);
        MethodInfo hover = typeof(MainMenuUI).GetMethod("UpdateHover", PrivateInstance);

        click.Invoke(menu, new object[] { new Vector2Int(255, 121) });
        float volAfterSliderClick = (float)optionsVolumeField.GetValue(menu);
        Check(volAfterSliderClick > 0.9f && Mathf.Abs(GameAudio.MasterVolume - volAfterSliderClick) < 0.001f,
            "klik ujung kanan slider -> volume >90% & tersinkron ke GameAudio (" + volAfterSliderClick + ")");

        typeof(MainMenuUI).GetMethod("AdjustOptionsVolume", PrivateInstance)
            .Invoke(menu, new object[] { -0.05f });
        Check(Mathf.Abs((float)optionsVolumeField.GetValue(menu) - (volAfterSliderClick - 0.05f)) < 0.001f,
            "AdjustOptionsVolume(-0.05) menurunkan volume");

        lastPlay.Remove("ui_buy");
        click.Invoke(menu, new object[] { new Vector2Int(180, 85) });
        Check(lastPlay.ContainsKey("ui_buy"), "klik tombol DENGAR TES membunyikan ui_buy");

        // --- Render Options: slider terisi, knob, tombol tes ---
        optionsVolumeField.SetValue(menu, 0.75f);
        var surface = new PixelSurface(360, 200);
        surface.Clear(new Color32(26, 21, 19, 255));
        typeof(MainMenuUI).GetMethod("DrawOptions", PrivateInstance).Invoke(menu, new object[] { surface });

        var gold = (Color32)typeof(PixelPalette).GetField("Gold", BindingFlags.Public | BindingFlags.Static)
            .GetValue(null);
        Color32 Px(int x, int y) => surface.Pixels[y * surface.Width + x];

        Check(Px(200, 120).Equals(gold), "isi slider emas di posisi 75%");
        Check(Px(230, 120).Equals(gold), "knob slider emas di posisi 75%");
        Check(!Px(250, 120).Equals(gold), "ujung kanan track belum terisi pada 75%");

        var dimBorder = (Color32)typeof(MainMenuUI).GetField("DimBorder", PrivateStatic).GetValue(null);
        Check(Px(180, 76).Equals(dimBorder), "frame tombol tes redup saat tidak di-hover");

        hover.Invoke(menu, new object[] { new Vector2Int(180, 85) });
        var surface2 = new PixelSurface(360, 200);
        surface2.Clear(new Color32(26, 21, 19, 255));
        typeof(MainMenuUI).GetMethod("DrawOptions", PrivateInstance).Invoke(menu, new object[] { surface2 });
        Check(surface2.Pixels[76 * surface2.Width + 180].Equals(gold),
            "frame tombol tes emas saat di-hover");
    }
}
