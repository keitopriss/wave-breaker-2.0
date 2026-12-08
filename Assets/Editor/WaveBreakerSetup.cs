using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Setup otomatis proyek "wave breaker 2.0":
/// 1. Menyeragamkan import pixel art (PPU 16, Point filter, tanpa kompresi).
/// 2. Membuat clip animasi Down & Side untuk Idle, Walk, Jump, Dash, Death.
/// 3. Membangun ulang Animator Controller KontrolPlayer.
/// 4. Menyiapkan Player di SampleScene (Rigidbody2D, Collider2D, script, kamera).
/// 5. Membersihkan aset duplikat / sisa crash recovery.
///
/// Jalankan dari menu: Tools > Wave Breaker > Setup Player
/// Atau batch mode: -executeMethod WaveBreakerSetup.Run
/// </summary>
public static class WaveBreakerSetup
{
    private const string ClipsFolder = "Assets/ANIMASI/PLAYER/Clips";
    private const string ControllerPath = "Assets/ANIMASI/PLAYER/KontrolPlayer.controller";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string Renderer2DPath = "Assets/Settings/Renderer2D.asset";
    private const string IdleSheetFolder = "Assets/PLAYER/The Male adventurer - Free/Idle";
    private const float PixelsPerUnit = 16f;
    private const int FrameRate = 12;

    private readonly struct SheetDef
    {
        public readonly string Path;
        public readonly string Clip;
        public readonly bool Loop;

        public SheetDef(string path, string clip, bool loop)
        {
            Path = path;
            Clip = clip;
            Loop = loop;
        }
    }

    private static readonly SheetDef[] Sheets =
    {
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Idle/idle_down.png", "Idle_Down", true),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Idle/idle_right_down.png", "Idle_Side", true),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Walk/walk_down.png", "Walk_Down", true),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Walk/walk_right_down.png", "Walk_Side", true),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Jump - NEW/Normal/Jump_Down.png", "Jump_Down", false),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Jump - NEW/Normal/Jump_Right_Down.png", "Jump_Side", false),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Dash/Dash_Down.png", "Dash_Down", false),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Dash/Dash_right_Down.png", "Dash_Side", false),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Death/death_normal_down.png", "Death_Down", false),
        new SheetDef("Assets/PLAYER/The Male adventurer - Free/Death/death_normal_right_down.png", "Death_Side", false),
    };

    [MenuItem("Tools/Wave Breaker/Setup Player")]
    public static void Run()
    {
        try
        {
            EnsureFolders();
            ConfigureImportSettings();
            CleanupOldAssets();

            var clips = CreateClips();
            var controller = BuildController(clips);
            SetupScene(controller);
            ConfigureSorting();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[WaveBreakerSetup] Selesai. {clips.Count} clip dibuat, controller di {ControllerPath}.");
        }
        catch (Exception e)
        {
            Debug.LogError("[WaveBreakerSetup] GAGAL: " + e);
            throw;
        }
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(ClipsFolder))
            AssetDatabase.CreateFolder("Assets/ANIMASI/PLAYER", "Clips");
    }

    private static void ConfigureImportSettings()
    {
        foreach (var def in Sheets)
        {
            if (!File.Exists(def.Path))
            {
                Debug.LogError("[WaveBreakerSetup] Sheet tidak ditemukan: " + def.Path);
                continue;
            }

            if (!(AssetImporter.GetAtPath(def.Path) is TextureImporter importer))
            {
                Debug.LogError("[WaveBreakerSetup] Bukan TextureImporter: " + def.Path);
                continue;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Multiple;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.filterMode = FilterMode.Point;
            importer.SetTextureSettings(settings);

            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        AssetDatabase.Refresh();
    }

    private static void CleanupOldAssets()
    {
        DeleteAssetSafe("Assets/_Recovery");

        DeleteAssetSafe("Assets/ANIMASI/PLAYER/Idle_Down.prefab");
        DeleteAssetSafe("Assets/ANIMASI/PLAYER/Idle_Left_Down.prefab");
        DeleteAssetSafe("Assets/ANIMASI/PLAYER/Idle_Right_Down.prefab");

        DeleteAssetSafe(IdleSheetFolder + "/idle_down_0.controller");
        DeleteAssetSafe(IdleSheetFolder + "/idle_left_down_0.controller");
        DeleteAssetSafe(IdleSheetFolder + "/idle_right_down_0.controller");

        DeleteAssetSafe(IdleSheetFolder + "/Idle_Down.anim");
        DeleteAssetSafe(IdleSheetFolder + "/Idle_Left.anim");
        DeleteAssetSafe(IdleSheetFolder + "/idle_right_down.anim");
    }

    private static Dictionary<string, AnimationClip> CreateClips()
    {
        var clips = new Dictionary<string, AnimationClip>();

        foreach (var def in Sheets)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(def.Path)
                .OfType<Sprite>()
                .OrderBy(s => FrameIndex(s.name))
                .ToArray();

            if (sprites.Length == 0)
            {
                Debug.LogError("[WaveBreakerSetup] Tidak ada sprite di " + def.Path);
                continue;
            }

            var clip = new AnimationClip
            {
                name = def.Clip,
                frameRate = FrameRate,
            };

            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite",
            };

            var keys = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / (float)FrameRate,
                    value = sprites[i],
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = def.Loop;
            settings.stopTime = sprites.Length / (float)FrameRate;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var clipPath = ClipsFolder + "/" + def.Clip + ".anim";
            AssetDatabase.DeleteAsset(clipPath);
            AssetDatabase.CreateAsset(clip, clipPath);
            clips[def.Clip] = clip;
        }

        AssetDatabase.SaveAssets();
        return clips;
    }

    private static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
    {
        DeleteAssetSafe(ControllerPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Side", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Dash", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

        var layers = controller.layers;
        layers[0].name = "Base Layer";
        layers[0].defaultWeight = 1f;
        controller.layers = layers;

        var sm = controller.layers[0].stateMachine;

        var idleDown = AddState(sm, "Idle_Down", clips["Idle_Down"], new Vector3(300, 0));
        var idleSide = AddState(sm, "Idle_Side", clips["Idle_Side"], new Vector3(300, 80));
        var walkDown = AddState(sm, "Walk_Down", clips["Walk_Down"], new Vector3(550, 0));
        var walkSide = AddState(sm, "Walk_Side", clips["Walk_Side"], new Vector3(550, 80));
        var jumpDown = AddState(sm, "Jump_Down", clips["Jump_Down"], new Vector3(800, 0));
        var jumpSide = AddState(sm, "Jump_Side", clips["Jump_Side"], new Vector3(800, 80));
        var dashDown = AddState(sm, "Dash_Down", clips["Dash_Down"], new Vector3(1050, 0));
        var dashSide = AddState(sm, "Dash_Side", clips["Dash_Side"], new Vector3(1050, 80));
        var deathDown = AddState(sm, "Death_Down", clips["Death_Down"], new Vector3(1300, 0));
        var deathSide = AddState(sm, "Death_Side", clips["Death_Side"], new Vector3(1300, 80));

        sm.defaultState = idleDown;

        // Idle <-> Side
        AddBoolTransition(idleDown, idleSide, "Side", true);
        AddBoolTransition(idleSide, idleDown, "Side", false);
        AddBoolTransition(walkDown, walkSide, "Side", true);
        AddBoolTransition(walkSide, walkDown, "Side", false);

        // Idle <-> Walk
        AddSpeedTransition(idleDown, walkDown, AnimatorConditionMode.Greater, 0.1f);
        AddSpeedTransition(idleSide, walkSide, AnimatorConditionMode.Greater, 0.1f);
        AddSpeedTransition(walkDown, idleDown, AnimatorConditionMode.Less, 0.1f);
        AddSpeedTransition(walkSide, idleSide, AnimatorConditionMode.Less, 0.1f);

        // Aksi
        AddAnyStateAction(sm, jumpDown, "Jump", false);
        AddAnyStateAction(sm, jumpSide, "Jump", true);
        AddAnyStateAction(sm, dashDown, "Dash", false);
        AddAnyStateAction(sm, dashSide, "Dash", true);
        AddAnyStateAction(sm, deathDown, "Dead", false);
        AddAnyStateAction(sm, deathSide, "Dead", true);

        AddExitTransition(jumpDown, idleDown);
        AddExitTransition(jumpSide, idleDown);
        AddExitTransition(dashDown, idleDown);
        AddExitTransition(dashSide, idleDown);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        return controller;
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 position)
    {
        var state = sm.AddState(name, position);
        state.motion = clip;
        state.writeDefaultValues = true;
        return state;
    }

    private static void AddBoolTransition(AnimatorState from, AnimatorState to, string parameter, bool value)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0f;
        transition.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
    }

    private static void AddSpeedTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.05f;
        transition.AddCondition(mode, threshold, "Speed");
    }

    private static void AddAnyStateAction(AnimatorStateMachine sm, AnimatorState target, string parameter, bool side)
    {
        var transition = sm.AddAnyStateTransition(target);
        transition.hasExitTime = false;
        transition.duration = 0.05f;
        transition.canTransitionToSelf = false;
        transition.AddCondition(AnimatorConditionMode.If, 0f, parameter);
        transition.AddCondition(side ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "Side");
    }

    private static void AddExitTransition(AnimatorState from, AnimatorState to)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = true;
        transition.exitTime = 1f;
        transition.duration = 0.05f;
    }

    private static void SetupScene(AnimatorController controller)
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var player = GameObject.Find("Player");
        if (player == null)
            throw new Exception("[WaveBreakerSetup] GameObject 'Player' tidak ditemukan di SampleScene.");

        var spriteRenderer = player.GetComponent<SpriteRenderer>();
        var animator = GetOrAddComponent<Animator>(player);
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var body = GetOrAddComponent<Rigidbody2D>(player);
        body.gravityScale = 0f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var collider = GetOrAddComponent<BoxCollider2D>(player);
        collider.size = new Vector2(0.55f, 0.45f);
        collider.offset = new Vector2(0f, -0.62f);

        var movement = GetOrAddComponent<PlayerMovement>(player);
        var movementSo = new SerializedObject(movement);
        var animatorProperty = movementSo.FindProperty("animator");
        var spriteProperty = movementSo.FindProperty("spriteRenderer");
        if (animatorProperty != null) animatorProperty.objectReferenceValue = animator;
        if (spriteProperty != null) spriteProperty.objectReferenceValue = spriteRenderer;
        movementSo.ApplyModifiedPropertiesWithoutUndo();

        var camera = Camera.main;
        if (camera != null)
        {
            camera.orthographic = true;
            camera.orthographicSize = 5f;

            var follow = GetOrAddComponent<CameraFollow>(camera.gameObject);
            var followSo = new SerializedObject(follow);
            var targetProperty = followSo.FindProperty("target");
            if (targetProperty != null) targetProperty.objectReferenceValue = player.transform;
            followSo.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            Debug.LogWarning("[WaveBreakerSetup] Main Camera tidak ditemukan, kamera follow dilewati.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ConfigureSorting()
    {
        var renderer2D = AssetDatabase.LoadAssetAtPath<ScriptableObject>(Renderer2DPath);
        if (renderer2D == null)
        {
            Debug.LogWarning("[WaveBreakerSetup] Renderer2D.asset tidak ditemukan, Y-sorting dilewati.");
            return;
        }

        var so = new SerializedObject(renderer2D);
        var mode = so.FindProperty("m_TransparencySortMode");
        var axis = so.FindProperty("m_TransparencySortAxis");
        if (mode != null) mode.intValue = 3; // Custom Axis
        if (axis != null) axis.vector3Value = new Vector3(0f, 1f, 0f);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(renderer2D);
    }

    private static T GetOrAddComponent<T>(GameObject go) where T : Component
    {
        var component = go.GetComponent<T>();
        return component != null ? component : go.AddComponent<T>();
    }

    private static int FrameIndex(string spriteName)
    {
        int separator = spriteName.LastIndexOf('_');
        if (separator < 0) return 0;
        return int.TryParse(spriteName.Substring(separator + 1), out int index) ? index : 0;
    }

    private static void DeleteAssetSafe(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.DeleteAsset(path);
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null)
            AssetDatabase.DeleteAsset(path);
    }

    [MenuItem("Tools/Wave Breaker/Validate")]
    public static void Validate()
    {
        var problems = new List<string>();

        // Controller
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            problems.Add("Animator Controller tidak ditemukan.");
        }
        else
        {
            foreach (var parameter in new[] { "Speed", "Side", "Dash", "Jump", "Dead" })
            {
                if (!controller.parameters.Any(p => p.name == parameter))
                    problems.Add("Parameter animator hilang: " + parameter);
            }

            var layers = controller.layers;
            if (layers.Length != 1 || layers[0].defaultWeight <= 0f)
                problems.Add("Layer animator tidak valid (defaultWeight <= 0).");

            var sm = layers[0].stateMachine;
            foreach (var expected in new[] { "Idle_Down", "Idle_Side", "Walk_Down", "Walk_Side", "Dash_Down", "Dash_Side", "Jump_Down", "Jump_Side", "Death_Down", "Death_Side" })
            {
                if (!sm.states.Any(s => s.state.name == expected))
                    problems.Add("State animator hilang: " + expected);
            }

            if (sm.defaultState == null || sm.defaultState.name != "Idle_Down")
                problems.Add("Default state bukan Idle_Down.");

            if (sm.anyStateTransitions.Length != 6)
                problems.Add("Jumlah AnyState transition tidak sesuai (harus 6, ada " + sm.anyStateTransitions.Length + ").");
        }

        // Clips
        foreach (var def in Sheets)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipsFolder + "/" + def.Clip + ".anim");
            if (clip == null)
            {
                problems.Add("Clip hilang: " + def.Clip);
                continue;
            }

            var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            if (bindings.Length != 1)
            {
                problems.Add("Clip " + def.Clip + " tidak punya kurva sprite.");
                continue;
            }

            var keys = AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]);
            if (keys.Length != 8)
                problems.Add("Clip " + def.Clip + " frame = " + keys.Length + " (harus 8).");

            if (AnimationUtility.GetAnimationClipSettings(clip).loopTime != def.Loop)
                problems.Add("Pengaturan loop clip " + def.Clip + " salah.");
        }

        // Scene
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var player = GameObject.Find("Player");
        if (player == null)
        {
            problems.Add("GameObject Player tidak ada di scene.");
        }
        else
        {
            if (player.GetComponent<Rigidbody2D>() == null) problems.Add("Player tanpa Rigidbody2D.");
            if (player.GetComponent<BoxCollider2D>() == null) problems.Add("Player tanpa BoxCollider2D.");
            if (player.GetComponent<Animator>() == null) problems.Add("Player tanpa Animator.");

            var movement = player.GetComponent<PlayerMovement>();
            if (movement == null)
            {
                problems.Add("Player tanpa PlayerMovement.");
            }
            else
            {
                var so = new SerializedObject(movement);
                if (so.FindProperty("animator")?.objectReferenceValue == null)
                    problems.Add("PlayerMovement.animator belum di-assign.");
                if (so.FindProperty("spriteRenderer")?.objectReferenceValue == null)
                    problems.Add("PlayerMovement.spriteRenderer belum di-assign.");
            }

            var camera = Camera.main;
            if (camera == null)
                problems.Add("Main Camera tidak ditemukan.");
            else if (camera.GetComponent<CameraFollow>() == null)
                problems.Add("Main Camera tanpa CameraFollow.");
        }

        // Input
        var actions = InputSystem.actions;
        if (actions == null)
        {
            problems.Add("Project-wide Input Actions belum di-assign.");
        }
        else
        {
            if (actions.FindAction("Player/Move", false) == null) problems.Add("Action Player/Move tidak ada.");
            if (actions.FindAction("Player/Sprint", false) == null) problems.Add("Action Player/Sprint tidak ada.");
        }

        // Sorting
        var renderer2D = AssetDatabase.LoadAssetAtPath<ScriptableObject>(Renderer2DPath);
        if (renderer2D != null)
        {
            var so = new SerializedObject(renderer2D);
            var mode = so.FindProperty("m_TransparencySortMode");
            if (mode == null || mode.intValue != 3)
                problems.Add("Y-sorting Renderer2D belum aktif.");
        }

        if (problems.Count == 0)
        {
            Debug.Log("[WaveBreakerSetup] VALIDASI OK - semua komponen, clip, animator, dan input siap.");
            return;
        }

        foreach (var problem in problems)
            Debug.LogError("[WaveBreakerSetup] " + problem);

        throw new Exception("[WaveBreakerSetup] Validasi gagal: " + problems.Count + " masalah.");
    }
}
