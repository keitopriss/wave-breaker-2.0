using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Menyiapkan animasi khusus karakter Rose:
///  - 10 AnimationClip (8 frame; walk 15 fps, lainnya 12 fps) dari sprite sheet di Assets/Resources/Rose
///  - 1 AnimatorOverrideController yang menimpa semua state KontrolPlayer
///    (Idle/Walk/Jump/Dash/Death x Down/Side) dengan clip Rose.
/// Hasil disimpan di Assets/Resources/Rose supaya bisa dimuat runtime lewat
/// Resources.Load&lt;RuntimeAnimatorController&gt;("Rose/RosePlayer").
///
/// Setup berjalan otomatis setelah Unity selesai compile/import (hanya kalau
/// hasilnya belum lengkap), dan juga bisa dijalankan manual lewat menu:
/// Tools > Wave Breaker > Setup Rose Animations
/// </summary>
public static class RoseAnimSetup
{
    private const string SheetFolder = "Assets/Resources/Rose";
    private const string ClipsFolder = "Assets/Resources/Rose/Clips";
    private const string BaseControllerPath = "Assets/ANIMASI/PLAYER/KontrolPlayer.controller";
    private const string OverrideControllerPath = "Assets/Resources/Rose/RosePlayer.controller";
    private const string ClipPrefix = "Rose_";
    private const int FrameRate = 12;
    // Walk Rose 15 fps supaya langkah kaki tidak terlihat selip saat skill +25%.
    private const int WalkFrameRate = 15;
    private const int FrameCount = 8;
    private const string SessionKey = "WaveBreaker.RoseAnimSetup.Checked";

    private struct SheetDef
    {
        public readonly string ClipName;   // nama state di KontrolPlayer + nama clip dasar
        public readonly string SheetName;  // nama sheet: rose_<SheetName>.png
        public readonly bool Loop;
        public readonly int Fps;

        public SheetDef(string clipName, string sheetName, bool loop, int fps = FrameRate)
        {
            ClipName = clipName;
            SheetName = sheetName;
            Loop = loop;
            Fps = fps;
        }
    }

    private static readonly SheetDef[] Sheets =
    {
        new SheetDef("Idle_Down", "idle_down", true),
        new SheetDef("Idle_Side", "idle_right_down", true),
        new SheetDef("Walk_Down", "walk_down", true, WalkFrameRate),
        new SheetDef("Walk_Side", "walk_right_down", true, WalkFrameRate),
        new SheetDef("Jump_Down", "Jump_Down", false),
        new SheetDef("Jump_Side", "Jump_Right_Down", false),
        new SheetDef("Dash_Down", "Dash_Down", false),
        new SheetDef("Dash_Side", "Dash_right_Down", false),
        new SheetDef("Death_Down", "death_normal_down", false),
        new SheetDef("Death_Side", "death_normal_right_down", false),
    };

    private static int autoRetries;

    /// <summary>
    /// Dipanggil setiap kali domain reload selesai. Pembuatan aset ditunda satu
    /// frame supaya import/compile sudah benar-benar selesai.
    /// </summary>
    [InitializeOnLoadMethod]
    private static void QueueAutoSetup()
    {
        EditorApplication.delayCall += TryAutoSetup;
    }

    private static void TryAutoSetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryAutoSetup;
            return;
        }

        if (SessionState.GetBool(SessionKey, false)) return;

        if (!NeedsSetup())
        {
            SessionState.SetBool(SessionKey, true);
            return;
        }

        Debug.Log("[RoseAnimSetup] Auto-setup: membuat clip + AnimatorOverrideController khusus Rose...");

        try
        {
            bool ok = RunInternal(false);
            if (!ok && autoRetries < 3)
            {
                autoRetries++;
                EditorApplication.delayCall += TryAutoSetup;
                return;
            }

            SessionState.SetBool(SessionKey, true);
            if (!ok)
            {
                Debug.LogWarning(
                    "[RoseAnimSetup] Auto-setup belum berhasil. Jalankan manual: " +
                    "Tools > Wave Breaker > Setup Rose Animations");
            }
        }
        catch (System.Exception error)
        {
            if (autoRetries < 3)
            {
                autoRetries++;
                EditorApplication.delayCall += TryAutoSetup;
                return;
            }

            SessionState.SetBool(SessionKey, true);
            Debug.LogWarning(
                "[RoseAnimSetup] Auto-setup gagal: " + error.Message +
                " Jalankan manual: Tools > Wave Breaker > Setup Rose Animations");
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;

        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.delayCall += TryAutoSetup;
    }

    [MenuItem("Tools/Wave Breaker/Setup Rose Animations")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[RoseAnimSetup] Keluar dari Play Mode dulu sebelum setup animasi Rose.");
            return;
        }

        try
        {
            bool ok = RunInternal(true);
            if (ok)
            {
                Debug.Log("[RoseAnimSetup] Selesai. Override controller: " + OverrideControllerPath);
            }
            else
            {
                Debug.LogError("[RoseAnimSetup] Setup animasi Rose gagal, cek pesan error di atas.");
            }
        }
        catch (System.Exception error)
        {
            Debug.LogError("[RoseAnimSetup] Gagal: " + error);
        }
    }

    private static bool RunInternal(bool force)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath) == null)
        {
            Debug.LogError("[RoseAnimSetup] Controller dasar tidak ditemukan: " + BaseControllerPath);
            return false;
        }

        EnsureFolders();

        if (!force && !NeedsSetup()) return true;

        // Pastikan semua sprite sheet sudah terimpor sebagai Multiple sprite.
        if (Sheets.Any(d => AssetDatabase.LoadAllAssetsAtPath(SheetPath(d)).OfType<Sprite>().Count() < FrameCount))
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        var clips = CreateClips();
        if (clips == null) return false;

        var overrideController = BuildOverrideController(clips);
        if (overrideController == null) return false;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return Validate();
    }

    private static bool NeedsSetup()
    {
        var overrideController =
            AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverrideControllerPath);
        if (overrideController == null) return true;
        if (overrideController.runtimeAnimatorController == null) return true;
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath) == null) return true;

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrideController.GetOverrides(pairs);

        foreach (var def in Sheets)
        {
            string clipName = ClipPrefix + def.ClipName;
            bool mapped = pairs.Any(p =>
                p.Key != null && p.Key.name == def.ClipName &&
                p.Value != null && p.Value.name == clipName &&
                AssetDatabase.GetAssetPath(p.Value).StartsWith(ClipsFolder));
            if (!mapped) return true;

            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath(clipName)) == null) return true;
        }

        return false;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(SheetFolder))
        {
            Directory.CreateDirectory(SheetFolder);
        }

        if (!AssetDatabase.IsValidFolder(ClipsFolder))
        {
            Directory.CreateDirectory(ClipsFolder);
            AssetDatabase.Refresh();
        }
    }

    private static string SheetPath(SheetDef def)
    {
        return SheetFolder + "/rose_" + def.SheetName + ".png";
    }

    private static string ClipPath(string clipName)
    {
        return ClipsFolder + "/" + clipName + ".anim";
    }

    private static Dictionary<string, AnimationClip> CreateClips()
    {
        var clips = new Dictionary<string, AnimationClip>();
        var binding = new EditorCurveBinding
        {
            type = typeof(SpriteRenderer),
            path = string.Empty,
            propertyName = "m_Sprite",
        };

        foreach (var def in Sheets)
        {
            string sheetPath = SheetPath(def);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToArray();

            var ordered = new Sprite[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                string wanted = "rose_" + def.SheetName + "_" + i;
                ordered[i] = sprites.FirstOrDefault(s => s.name == wanted);
                if (ordered[i] == null)
                {
                    Debug.LogError(
                        "[RoseAnimSetup] Sprite '" + wanted + "' tidak ditemukan di " + sheetPath +
                        " (jumlah sprite terdeteksi: " + sprites.Length + ").");
                    return null;
                }
            }

            string clipName = ClipPrefix + def.ClipName;
            int fps = Mathf.Max(1, def.Fps);
            var clip = new AnimationClip
            {
                name = clipName,
                frameRate = fps,
            };

            var keys = new ObjectReferenceKeyframe[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / (float)fps,
                    value = ordered[i],
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = FrameCount / (float)fps;
            settings.loopTime = def.Loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            string path = ClipPath(clipName);
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            clips[def.ClipName] = clip;
        }

        AssetDatabase.SaveAssets();
        return clips;
    }

    private static AnimatorOverrideController BuildOverrideController(Dictionary<string, AnimationClip> clips)
    {
        var baseController = AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath);
        if (baseController == null)
        {
            Debug.LogError("[RoseAnimSetup] Controller dasar tidak ditemukan: " + BaseControllerPath);
            return null;
        }

        // Kumpulkan semua clip asli yang dipakai controller dasar (10 clip,
        // masing-masing satu per state Idle/Walk/Jump/Dash/Death x Down/Side).
        var sourceClips = new List<AnimationClip>();
        var seen = new HashSet<AnimationClip>();

        foreach (var baseClip in baseController.animationClips)
        {
            if (baseClip != null && seen.Add(baseClip)) sourceClips.Add(baseClip);
        }

        if (sourceClips.Count == 0)
        {
            foreach (var layer in baseController.layers)
            {
                CollectStateClips(layer.stateMachine, clip =>
                {
                    if (clip != null && seen.Add(clip)) sourceClips.Add(clip);
                });
            }
        }

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        int replaced = 0;
        foreach (var original in sourceClips)
        {
            SheetDef match = default(SheetDef);
            bool found = false;
            foreach (var def in Sheets)
            {
                if (def.ClipName == original.name)
                {
                    match = def;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                pairs.Add(new KeyValuePair<AnimationClip, AnimationClip>(original, original));
                continue;
            }

            pairs.Add(new KeyValuePair<AnimationClip, AnimationClip>(original, clips[match.ClipName]));
            replaced++;
        }

        if (replaced != Sheets.Length)
        {
            Debug.LogError(
                "[RoseAnimSetup] Hanya " + replaced + "/" + Sheets.Length +
                " clip yang berhasil dipetakan ke state KontrolPlayer. Pastikan nama state/clip " +
                "di " + BaseControllerPath + " masih Idle_Down, Idle_Side, Walk_Down, Walk_Side, " +
                "Jump_Down, Jump_Side, Dash_Down, Dash_Side, Death_Down, Death_Side.");
            return null;
        }

        AssetDatabase.DeleteAsset(OverrideControllerPath);

        var overrideController = new AnimatorOverrideController(baseController)
        {
            name = "RosePlayer",
        };

        overrideController.ApplyOverrides(pairs);
        AssetDatabase.CreateAsset(overrideController, OverrideControllerPath);
        EditorUtility.SetDirty(overrideController);
        AssetDatabase.SaveAssets();
        return overrideController;
    }

    private static void CollectStateClips(AnimatorStateMachine machine, System.Action<AnimationClip> add)
    {
        if (machine == null) return;

        foreach (var child in machine.states)
        {
            var state = child.state;
            if (state != null) add(state.motion as AnimationClip);
        }

        foreach (var sub in machine.stateMachines)
        {
            CollectStateClips(sub.stateMachine, add);
        }
    }

    private static bool Validate()
    {
        // Baca ulang aset yang sudah tersimpan supaya validasi memakai data
        // override yang benar-benar akan dimuat runtime.
        var saved = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverrideControllerPath);
        if (saved == null)
        {
            Debug.LogError("[RoseAnimSetup] Override controller tidak tersimpan di " + OverrideControllerPath);
            return false;
        }

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        saved.GetOverrides(pairs);

        int mapped = 0;
        foreach (var def in Sheets)
        {
            string clipName = ClipPrefix + def.ClipName;
            bool ok = pairs.Any(p =>
                p.Key != null && p.Key.name == def.ClipName &&
                p.Value != null && p.Value.name == clipName);
            if (ok)
            {
                mapped++;
            }
            else
            {
                Debug.LogError(
                    "[RoseAnimSetup] State '" + def.ClipName + "' belum memakai clip " + clipName + ".");
            }
        }

        Debug.Log("[RoseAnimSetup] " + mapped + "/" + Sheets.Length +
                  " state KontrolPlayer berhasil ditimpa clip Rose (" + OverrideControllerPath + ").");
        return mapped == Sheets.Length;
    }
}
