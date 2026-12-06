using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Editor tool (menu "Interactive Assembly AR") that:
///  1. configures the project for Android,
///  2. builds the 3 scenes (MenuPrincipal, SceneAR, APropos) with the UI and a
///     PLACEHOLDER gearbox made of simple shapes (to replace with the Blender model),
///  3. builds the APK into ../APK/Application_AR.apk.
/// </summary>
public static class ProjectBuilder
{
    const string Menu = "Interactive Assembly AR/";
    const string ScenesDir = "Assets/Scenes/";
    static readonly string[] SceneNames = { "MenuPrincipal", "SceneAR", "APropos" };

    // ======================================================================
    // 1. Android configuration
    // ======================================================================

    [MenuItem(Menu + "1. Configurer le projet Android")]
    public static void ConfigureAndroid()
    {
        PlayerSettings.productName = "Interactive Assembly AR";
        PlayerSettings.companyName = "ISG";
        PlayerSettings.bundleVersion = "1.0";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.isg.interactiveassemblyar");
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)29; // Vuforia 11 requires Android 10+
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        SetBuildScenes();

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        Debug.Log("[ProjectBuilder] Projet configuré pour Android.");
    }

    static void SetBuildScenes()
    {
        var list = new List<EditorBuildSettingsScene>();
        foreach (var n in SceneNames)
            list.Add(new EditorBuildSettingsScene(ScenesDir + n + ".unity", true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ======================================================================
    // 2. Scenes
    // ======================================================================

    [MenuItem(Menu + "2. Construire les scènes (écrase les 3 scènes)")]
    public static void BuildScenesMenu()
    {
        if (!EditorUtility.DisplayDialog("Construire les scènes",
                "Les scènes MenuPrincipal, SceneAR et APropos vont être (re)créées.\n" +
                "Toute modification manuelle de ces scènes sera perdue. Continuer ?", "Oui", "Annuler"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildAllScenes();
    }

    /// <summary>Entry point for batch mode (-executeMethod ProjectBuilder.BatchSetup).</summary>
    public static void BatchSetup()
    {
        ConfigureAndroid();
        BuildAllScenes();
    }

    public static void BuildAllScenes()
    {
        Directory.CreateDirectory("Assets/Models3D/Generated");
        Directory.CreateDirectory("Assets/Animations");
        Directory.CreateDirectory("Assets/Materials");
        Directory.CreateDirectory("Assets/Textures");
        CreateMaterials();
        BuildMenuScene();
        BuildAboutScene();
        BuildARScene();
        SetBuildScenes();
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(ScenesDir + "MenuPrincipal.unity");
        Debug.Log("[ProjectBuilder] Scènes construites.");
    }

    // ======================================================================
    // 3. APK
    // ======================================================================

    [MenuItem(Menu + "3. Générer l'APK")]
    public static void BuildApk()
    {
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../APK/Application_AR.apk"));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        EditorUserBuildSettings.buildAppBundle = false;
        var options = new BuildPlayerOptions
        {
            scenes = System.Array.ConvertAll(SceneNames, n => ScenesDir + n + ".unity"),
            locationPathName = path,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[ProjectBuilder] Build {report.summary.result} → {path}");
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    // ======================================================================
    // Materials & texture
    // ======================================================================

    static Material matAluminium, matSteel, matBrass, matBlue, matOrange, matGreen, matRubber, matGhost, matTarget;

    static void CreateMaterials()
    {
        var brushed = BrushedTexture();
        matAluminium = Mat("Aluminium_Carter", new Color(0.72f, 0.76f, 0.8f), 0.6f, 0.45f, brushed);
        matSteel = Mat("Acier", new Color(0.62f, 0.63f, 0.66f), 0.9f, 0.65f, brushed);
        matBrass = Mat("Pignons_Primaire", new Color(0.86f, 0.66f, 0.27f), 0.85f, 0.6f);
        matBlue = Mat("Pignons_Secondaire", new Color(0.25f, 0.5f, 0.9f), 0.5f, 0.55f);
        matOrange = Mat("Crabots", new Color(1f, 0.55f, 0.1f), 0.3f, 0.5f);
        matGreen = Mat("Fourchettes", new Color(0.2f, 0.72f, 0.35f), 0.3f, 0.5f);
        matRubber = Mat("Caoutchouc", new Color(0.08f, 0.08f, 0.09f), 0f, 0.2f);
        matTarget = Mat("Apercu_Cible", new Color(0.9f, 0.9f, 0.85f), 0f, 0.1f);

        const string ghostPath = "Assets/Materials/Fantome.mat";
        matGhost = AssetDatabase.LoadAssetAtPath<Material>(ghostPath);
        if (matGhost == null)
        {
            matGhost = new Material(Shader.Find("Legacy Shaders/Transparent/Diffuse"));
            AssetDatabase.CreateAsset(matGhost, ghostPath);
        }
        matGhost.color = new Color(0.3f, 0.85f, 1f, 0.35f);
        EditorUtility.SetDirty(matGhost);
    }

    static Material Mat(string name, Color color, float metallic, float smoothness, Texture2D tex = null)
    {
        string path = $"Assets/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = color;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smoothness);
        if (tex) m.mainTexture = tex;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Procedural "brushed metal" texture (horizontal streaks).</summary>
    static Texture2D BrushedTexture()
    {
        const string path = "Assets/Textures/MetalBrosse.png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
            var rnd = new System.Random(7);
            for (int y = 0; y < 256; y++)
            {
                float row = 0.82f + 0.12f * (float)rnd.NextDouble();
                for (int x = 0; x < 256; x++)
                {
                    float v = row + 0.05f * (float)rnd.NextDouble();
                    tex.SetPixel(x, y, new Color(v, v, v));
                }
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ======================================================================
    // Main menu scene
    // ======================================================================

    static void BuildMenuScene()
    {
        NewScene(new Color(0.06f, 0.08f, 0.11f));
        var canvas = CreateCanvas();
        Panel(canvas.transform, "Fond", new Color(0.07f, 0.09f, 0.12f), 0, 0, 1, 1);
        Panel(canvas.transform, "BandeauAccent", Accent, 0, 0.955f, 1, 0.965f);
        var loader = new GameObject("SceneLoader").AddComponent<SceneLoader>();

        var col = Column(Anchor(NewUI("Contenu", canvas.transform), 0.07f, 0.06f, 0.93f, 0.93f), 28);
        Label(col, "Titre", "Interactive Assembly AR", 86, TextAnchor.MiddleCenter, FontStyle.Bold, Accent);
        Label(col, "SousTitre", "Formation technique : la boîte de vitesses manuelle", 46, TextAnchor.MiddleCenter);
        Label(col, "Description",
            "Visez l'affiche avec la caméra : une boîte de vitesses 3D apparaît.\n" +
            "Explorez ses 8 pièces, regardez-la se démonter et se remonter, " +
            "passez les vitesses, puis remontez-la vous-même en mode Exercice.",
            34, TextAnchor.MiddleCenter, FontStyle.Normal, new Color(0.8f, 0.83f, 0.88f));
        Spacer(col, 40);
        Btn(col, "Démarrer la réalité augmentée", loader.LoadAR, Accent, 44, 150);
        Btn(col, "Mode exercice", loader.LoadExercise, null, 44, 150);
        Btn(col, "À propos / mode d'emploi", loader.LoadAbout, null, 44, 150);
        Btn(col, "Quitter", loader.Quit, new Color(0.35f, 0.12f, 0.12f), 44, 130);
        Spacer(col, 30);
        Label(col, "Pied", "Master Ingénierie du Développement Mobile — Modélisation 3D & RA — 2026/2027",
            26, TextAnchor.MiddleCenter, FontStyle.Normal, new Color(0.55f, 0.58f, 0.62f));

        SaveScene("MenuPrincipal");
    }

    // ======================================================================
    // About scene
    // ======================================================================

    static void BuildAboutScene()
    {
        NewScene(new Color(0.06f, 0.08f, 0.11f));
        var canvas = CreateCanvas();
        Panel(canvas.transform, "Fond", new Color(0.07f, 0.09f, 0.12f), 0, 0, 1, 1);
        var loader = new GameObject("SceneLoader").AddComponent<SceneLoader>();

        var col = Column(Anchor(NewUI("Contenu", canvas.transform), 0.06f, 0.04f, 0.94f, 0.96f), 24);
        Label(col, "Titre", "À propos", 72, TextAnchor.MiddleCenter, FontStyle.Bold, Accent);
        Label(col, "Texte",
            "<b>Objectif</b>\nApprendre l'architecture d'une boîte de vitesses manuelle (3 rapports + point mort) " +
            "et l'ordre correct de son montage grâce à la réalité augmentée.\n\n" +
            "<b>Utilisation</b>\n" +
            "1. Imprimez l'Image Target (affiche « Boîte de vitesses ») en A4.\n" +
            "2. Lancez la RA et visez l'affiche à 30–50 cm, bien éclairée.\n" +
            "3. Touchez une pièce pour la sélectionner et lire sa description.\n" +
            "4. Glissez une pièce pour la déplacer ; glissez dans le vide pour tourner le modèle ; pincez pour zoomer.\n" +
            "5. Mode Exploration : éclater / assembler, masquer le couvercle, passer les vitesses N-1-2-3, démarrer le moteur.\n" +
            "6. Mode Guidé : montage pas à pas avec instructions.\n" +
            "7. Mode Exercice : remontez la boîte dans le bon ordre, le nombre d'erreurs s'affiche à la fin.\n\n" +
            "<b>Technologies</b>\nUnity 6 · Vuforia Engine · C# · Blender · Android\n\n" +
            "<b>Équipe</b>\nNacim Rached · Seifeddin Rezeg",
            34, TextAnchor.UpperLeft);
        Spacer(col, 20);
        Btn(col, "Retour au menu", loader.LoadMenu, Accent, 44, 140);
        SaveScene("APropos");
    }

    // ======================================================================
    // AR scene
    // ======================================================================

    static void BuildARScene()
    {
        NewScene(new Color(0.15f, 0.17f, 0.2f));

        // Editor camera (to delete once the Vuforia ARCamera is added).
        var cam = Object.FindFirstObjectByType<Camera>();
        cam.name = "Main Camera (a remplacer par ARCamera Vuforia)";
        cam.transform.position = new Vector3(0f, 0.42f, -0.42f);
        cam.transform.LookAt(new Vector3(0f, 0.04f, 0f));
        cam.nearClipPlane = 0.01f;

        // Placeholder target: replaced by the Vuforia ImageTarget.
        var target = new GameObject("ImageTarget (a remplacer par ImageTarget Vuforia)");
        var preview = Prim(PrimitiveType.Quad, "Apercu_Cible_20x15cm", target.transform, Vector3.zero,
            new Vector3(0.2f, 0.15f, 1f), new Vector3(90, 0, 0), matTarget, false);
        preview.transform.localPosition = new Vector3(0, -0.001f, 0);

        // Model hierarchy: GearboxRoot (rotation/zoom) > AppearRoot (Animator) > parts
        var root = new GameObject("GearboxRoot").transform;
        root.SetParent(target.transform, false);
        root.localScale = Vector3.one * 0.1f; // 1 unit = 10 cm → housing ≈ 17 cm wide
        var appear = new GameObject("AppearRoot").transform;
        appear.SetParent(root, false);
        appear.gameObject.AddComponent<Animator>().runtimeAnimatorController = CreateAppearAnimation();

        // Blender model if it exists, otherwise placeholder model made of primitives.
        var g = File.Exists(FbxPath) ? BuildFromFbx(appear) : BuildPlaceholderGearbox(appear);

        // Managers
        var managers = new GameObject("Managers");
        var assembly = root.gameObject.AddComponent<AssemblyController>();
        var touch = managers.AddComponent<TouchInteraction>();
        var exercise = managers.AddComponent<ExerciseManager>();
        var sim = managers.AddComponent<GearboxSimulator>();
        var ui = managers.AddComponent<UIManager>();
        var loader = managers.AddComponent<SceneLoader>();

        assembly.simulator = sim; assembly.exercise = exercise; assembly.ui = ui;
        assembly.hideableParts = new[] { g.cover, g.screws };
        touch.modelRoot = root; touch.exercise = exercise; touch.ui = ui;
        exercise.assembly = assembly; exercise.ui = ui; 
        ConfigureSimulator(sim, g, assembly, ui);

#if VUFORIA_INSTALLED
        // Vuforia: the camera becomes the ARCamera, the target is created at runtime
        // from the "BoiteDeVitesses" database (see TargetManager).
        cam.name = "ARCamera";
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.gameObject.AddComponent<Vuforia.VuforiaBehaviour>();
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            var errType = asm.GetType("DefaultInitializationErrorHandler") ?? asm.GetType("Vuforia.DefaultInitializationErrorHandler");
            if (errType != null) { cam.gameObject.AddComponent(errType); break; }
        }
        target.name = "ImageTarget_BoiteDeVitesses";
        preview.SetActive(false);
        target.AddComponent<TargetManager>().virtualContent = appear.gameObject;
#endif

        BuildARUI(ui, assembly, exercise, sim, touch, loader);
        ui.assembly = assembly; ui.exercise = exercise; ui.touch = touch;

        SaveScene("SceneAR");
    }

    static RuntimeAnimatorController CreateAppearAnimation()
    {
        const string clipPath = "Assets/Animations/Apparition.anim";
        const string ctrlPath = "Assets/Animations/Gearbox.controller";
        AssetDatabase.DeleteAsset(ctrlPath);
        AssetDatabase.DeleteAsset(clipPath);

        var clip = new AnimationClip { name = "Apparition" };
        var curve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1.12f), new Keyframe(0.55f, 1f));
        foreach (var axis in new[] { "x", "y", "z" })
            clip.SetCurve("", typeof(Transform), "m_LocalScale." + axis, curve);
        var spin = AnimationCurve.EaseInOut(0f, -90f, 0.55f, 0f);
        clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.y", spin);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, clipPath);
        return AnimatorController.CreateAnimatorControllerAtPathWithClip(ctrlPath, clip);
    }

    // ======================================================================
    // Placeholder gearbox (primitives) — to replace with the Blender FBX
    // ======================================================================

    class GearboxRefs
    {
        public GearboxPart housing, bearings, inputShaft, outputShaft, crabots, forks, cover, screws;
        public Transform sleeveA, sleeveB, forkA, forkB, leverPivot;
        public FreeGear[] freeGears = new FreeGear[0];
        public float gear3Travel = -0.09f;
        public GearboxPart[] All => new[] { housing, bearings, inputShaft, outputShaft, crabots, forks, cover, screws };
    }

    // ======================================================================
    // Blender model (Assets/Models3D/BoiteDeVitesses.fbx)
    // ======================================================================

    const string FbxPath = "Assets/Models3D/BoiteDeVitesses.fbx";
    static readonly string[] FbxNodes =
    {
        "P0_Carter", "P1_Roulements", "P2_ArbrePrimaire", "P3_ArbreSecondaire",
        "P4_Crabots", "P5_Fourchettes", "P6_Couvercle", "P7_Vis"
    };

    /// <summary>
    /// Builds the parts (texts, order, exploded offsets) then replaces their geometry
    /// with the Blender model: each FBX node Pk_… becomes the part's geometry.
    /// </summary>
    static GearboxRefs BuildFromFbx(Transform appear)
    {
        ConfigureFbxImporter();
        var mats = CreateFbxMaterials();
        var r = BuildPlaceholderGearbox(appear);   // parts + pedagogical metadata

        var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath), appear);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        var parts = r.All;
        for (int k = 0; k < parts.Length; k++)
        {
            Transform node = FindDeep(model.transform, FbxNodes[k]);
            Transform part = parts[k].transform;
            for (int i = part.childCount - 1; i >= 0; i--) Object.DestroyImmediate(part.GetChild(i).gameObject);
            part.position = node.position;
            part.localRotation = Quaternion.identity;
            while (node.childCount > 0) node.GetChild(0).SetParent(part, true);
            // FBX quirk (Blender export with bake_space_transform): objects nested 2+ levels deep
            // come out with a wrong transform. In the Blender model, these objects are all at
            // location 0 (offsets baked into the mesh) → put back the identity transform.
            foreach (var t in part.GetComponentsInChildren<Transform>(true))
                if (t != part && t.parent != part)
                {
                    t.localRotation = Quaternion.identity;
                    t.localPosition = Vector3.zero;
                }

            foreach (var mf in part.GetComponentsInChildren<MeshFilter>(true))
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (var rend in part.GetComponentsInChildren<Renderer>(true))
            {
                var list = rend.sharedMaterials;
                for (int i = 0; i < list.Length; i++)
                    if (list[i] && mats.TryGetValue(list[i].name.Replace(" (Instance)", ""), out var m)) list[i] = m;
                rend.sharedMaterials = list;
            }
        }
        Object.DestroyImmediate(model);

        r.sleeveA = FindDeep(r.crabots.transform, "Crabot_12");
        r.sleeveB = FindDeep(r.crabots.transform, "Crabot_3");
        r.forkA = FindDeep(r.forks.transform, "Fourchette_12");
        r.forkB = FindDeep(r.forks.transform, "Fourchette_3");
        r.leverPivot = FindDeep(r.cover.transform, "Levier_Pivot");
        r.freeGears = new[]
        {
            new FreeGear { gear = FindDeep(r.outputShaft.transform, "Pignon_S1"), ratio = 30f / 10f },
            new FreeGear { gear = FindDeep(r.outputShaft.transform, "Pignon_S2"), ratio = 25f / 15f },
            new FreeGear { gear = FindDeep(r.outputShaft.transform, "Pignon_S3"), ratio = 20f / 20f },
        };
        r.gear3Travel = -0.07f;

        Debug.Log($"[ProjectBuilder] FBX: Pignon_P1 local={appear.InverseTransformPoint(FindDeep(r.inputShaft.transform, "Pignon_P1").position)} " +
                  $"Cannelures={appear.InverseTransformPoint(FindDeep(r.inputShaft.transform, "Cannelures_Entree").position)} " +
                  $"Carter bounds={r.housing.GetComponentInChildren<Renderer>().bounds.size / 0.1f}");
        return r;
    }

    static void ConfigureFbxImporter()
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
        imp.bakeAxisConversion = true;
        imp.importAnimation = false;
        imp.importCameras = false;
        imp.importLights = false;
        imp.isReadable = false;
        imp.meshCompression = ModelImporterMeshCompression.Off;
        imp.importNormals = ModelImporterNormals.Import;
        imp.SaveAndReimport();
    }

    /// <summary>Unity materials (Standard) matching the Blender materials by name.</summary>
    static Dictionary<string, Material> CreateFbxMaterials()
    {
        var brushed = BrushedTexture();
        Material Tex(Material m) { m.mainTextureScale = new Vector2(3, 3); return m; }
        return new Dictionary<string, Material>
        {
            ["Alu_Fonte"] = Tex(Mat("BV_Alu_Fonte", new Color(0.78f, 0.8f, 0.83f), 0.75f, 0.42f, brushed)),
            ["Acier"] = Tex(Mat("BV_Acier", new Color(0.62f, 0.63f, 0.66f), 0.9f, 0.55f, brushed)),
            ["Acier_Poli"] = Mat("BV_Acier_Poli", new Color(0.9f, 0.91f, 0.93f), 1f, 0.85f),
            ["Laiton"] = Mat("BV_Laiton", new Color(0.9f, 0.68f, 0.3f), 0.9f, 0.65f),
            ["Acier_Bleui"] = Mat("BV_Acier_Bleui", new Color(0.25f, 0.42f, 0.78f), 0.8f, 0.6f),
            ["Crabot_Orange"] = Mat("BV_Crabot_Orange", new Color(1f, 0.52f, 0.1f), 0.4f, 0.55f),
            ["Fourchette_Verte"] = Mat("BV_Fourchette_Verte", new Color(0.15f, 0.65f, 0.32f), 0.35f, 0.5f),
            ["Caoutchouc"] = Mat("BV_Caoutchouc", new Color(0.08f, 0.08f, 0.09f), 0f, 0.15f),
            ["Bakelite"] = Mat("BV_Bakelite", new Color(0.05f, 0.05f, 0.05f), 0f, 0.75f),
            ["Blanc"] = Mat("BV_Blanc", new Color(0.95f, 0.95f, 0.93f), 0f, 0.3f),
            ["Plaque_Laiton"] = Mat("BV_Plaque_Laiton", new Color(0.92f, 0.74f, 0.36f), 0.9f, 0.55f),
        };
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            var f = FindDeep(c, name);
            if (f) return f;
        }
        return null;
    }

    const float ShaftY = 0.45f, PrimaryZ = -0.2f, SecondaryZ = 0.2f;

    static GearboxRefs BuildPlaceholderGearbox(Transform parent)
    {
        var r = new GearboxRefs();
        Vector3 lift = new Vector3(0, 0.3f, 0);

        // 0 — Lower housing
        r.housing = Part(parent, "Carter inférieur", 0, Vector3.zero, new Vector3(-2.4f, 0, 0),
            "Boîtier en aluminium qui supporte et protège tous les éléments de la boîte. Il contient l'huile de lubrification et reçoit les roulements dans ses parois.",
            "Posez le carter inférieur au centre : c'est la base de tout le montage.");
        var h = r.housing.transform;
        Prim(PrimitiveType.Cube, "Fond", h, new Vector3(0, 0.025f, 0), new Vector3(1.7f, 0.05f, 1.1f), Vector3.zero, matAluminium);
        Prim(PrimitiveType.Cube, "Paroi_Avant", h, new Vector3(0, 0.45f, -0.525f), new Vector3(1.7f, 0.85f, 0.05f), Vector3.zero, matAluminium);
        Prim(PrimitiveType.Cube, "Paroi_Arriere", h, new Vector3(0, 0.45f, 0.525f), new Vector3(1.7f, 0.85f, 0.05f), Vector3.zero, matAluminium);
        Prim(PrimitiveType.Cube, "Paroi_Gauche", h, new Vector3(-0.825f, 0.45f, 0), new Vector3(0.05f, 0.85f, 1.0f), Vector3.zero, matAluminium);
        Prim(PrimitiveType.Cube, "Paroi_Droite", h, new Vector3(0.825f, 0.45f, 0), new Vector3(0.05f, 0.85f, 1.0f), Vector3.zero, matAluminium);

        // 1 — Bearings ×4
        r.bearings = Part(parent, "Roulements (x4)", 1, new Vector3(0, ShaftY, 0), new Vector3(2.2f, 0, -1.3f) + lift,
            "Roulements à billes logés dans les parois du carter. Ils guident les arbres en rotation et réduisent les frottements.",
            "Insérez les 4 roulements dans les logements des parois gauche et droite.");
        foreach (float x in new[] { -0.825f, 0.825f })
            foreach (float z in new[] { PrimaryZ, SecondaryZ })
                Prim(PrimitiveType.Cylinder, "Roulement", r.bearings.transform, new Vector3(x, 0, z),
                    new Vector3(0.18f, 0.035f, 0.18f), new Vector3(0, 0, 90), matSteel);

        // 2 — Primary shaft (input) with 3 fixed gears r = 0.10 / 0.15 / 0.20
        r.inputShaft = Part(parent, "Arbre primaire", 2, new Vector3(0, ShaftY, PrimaryZ), new Vector3(0, 0, -1.7f) + lift,
            "Arbre d'entrée relié au moteur par l'embrayage. Il porte 3 pignons fixes (petit → grand) qui tournent toujours avec lui.",
            "Montez l'arbre primaire dans les roulements avant, côté entrée moteur (à gauche).");
        Shaft(r.inputShaft.transform, -0.1f, matSteel);
        Gear(r.inputShaft.transform, -0.4f, 0.10f, matBrass);
        Gear(r.inputShaft.transform, 0.0f, 0.15f, matBrass);
        Gear(r.inputShaft.transform, 0.4f, 0.20f, matBrass);
        Prim(PrimitiveType.Cylinder, "Cannelures_Entree", r.inputShaft.transform, new Vector3(-1.05f, 0, 0),
            new Vector3(0.1f, 0.06f, 0.1f), new Vector3(0, 0, 90), matRubber);

        // 3 — Secondary shaft (output) with 3 gears r = 0.30 / 0.25 / 0.20  → ratios 3 / 1.67 / 1
        r.outputShaft = Part(parent, "Arbre secondaire", 3, new Vector3(0, ShaftY, SecondaryZ), new Vector3(0, 0, 1.7f) + lift,
            "Arbre de sortie vers les roues. Ses 3 pignons sont en prise constante avec ceux du primaire ; le rapport = rayon du pignon secondaire / rayon du pignon primaire.",
            "Montez l'arbre secondaire parallèlement au primaire, chaque pignon face à son pignon.");
        Shaft(r.outputShaft.transform, 0.1f, matSteel);
        Gear(r.outputShaft.transform, -0.4f, 0.30f, matBlue);
        Gear(r.outputShaft.transform, 0.0f, 0.25f, matBlue);
        Gear(r.outputShaft.transform, 0.4f, 0.20f, matBlue);
        Prim(PrimitiveType.Cylinder, "Bride_Sortie", r.outputShaft.transform, new Vector3(1.05f, 0, 0),
            new Vector3(0.16f, 0.03f, 0.16f), new Vector3(0, 0, 90), matSteel);

        // 4 — Crabot sleeves (A: gears 1-2, B: gear 3)
        r.crabots = Part(parent, "Crabots (baladeurs)", 4, new Vector3(0, ShaftY, SecondaryZ), new Vector3(2.2f, 0, 0) + lift,
            "Manchons coulissants qui tournent avec l'arbre secondaire. En glissant contre un pignon, ils le verrouillent sur l'arbre : c'est l'engagement d'une vitesse.",
            "Enfilez les deux crabots sur l'arbre secondaire : l'un entre les pignons 1 et 2, l'autre à côté du pignon 3.");
        r.sleeveA = Prim(PrimitiveType.Cylinder, "Crabot_1-2", r.crabots.transform, new Vector3(-0.2f, 0, 0),
            new Vector3(0.17f, 0.06f, 0.17f), new Vector3(0, 0, 90), matOrange).transform;
        r.sleeveB = Prim(PrimitiveType.Cylinder, "Crabot_3", r.crabots.transform, new Vector3(0.56f, 0, 0),
            new Vector3(0.17f, 0.06f, 0.17f), new Vector3(0, 0, 90), matOrange).transform;

        // 5 — Forks on their rail
        r.forks = Part(parent, "Fourchettes de sélection", 5, new Vector3(0, 0.78f, SecondaryZ), new Vector3(2.2f, 0, 1.4f) + lift,
            "Fourchettes montées sur un axe. Commandées par le levier, elles font coulisser les crabots pour engager une vitesse.",
            "Placez l'axe des fourchettes : chaque fourchette doit chevaucher un crabot.");
        Prim(PrimitiveType.Cylinder, "Axe_Fourchettes", r.forks.transform, Vector3.zero,
            new Vector3(0.04f, 0.8f, 0.04f), new Vector3(0, 0, 90), matSteel);
        r.forkA = Fork(r.forks.transform, "Fourchette_1-2", -0.2f);
        r.forkB = Fork(r.forks.transform, "Fourchette_3", 0.56f);

        // 6 — Cover + gear lever
        r.cover = Part(parent, "Couvercle et levier", 6, new Vector3(0, 0.9f, 0), new Vector3(-2.4f, 0, 1.9f) + lift,
            "Couvercle qui ferme le carter, avec le levier de vitesses et son soufflet. Le levier transmet le mouvement du conducteur aux fourchettes.",
            "Posez le couvercle en engageant le levier dans les fourchettes.");
        Prim(PrimitiveType.Cube, "Plaque", r.cover.transform, new Vector3(0, 0.025f, 0), new Vector3(1.75f, 0.05f, 1.15f), Vector3.zero, matAluminium);
        r.leverPivot = new GameObject("Levier_Pivot").transform;
        r.leverPivot.SetParent(r.cover.transform, false);
        r.leverPivot.localPosition = new Vector3(0.1f, 0.05f, SecondaryZ);
        Prim(PrimitiveType.Sphere, "Soufflet", r.leverPivot, Vector3.zero, new Vector3(0.22f, 0.1f, 0.22f), Vector3.zero, matRubber);
        Prim(PrimitiveType.Cylinder, "Tige", r.leverPivot, new Vector3(0, 0.25f, 0), new Vector3(0.04f, 0.25f, 0.04f), Vector3.zero, matSteel);
        Prim(PrimitiveType.Sphere, "Pommeau", r.leverPivot, new Vector3(0, 0.52f, 0), new Vector3(0.13f, 0.13f, 0.13f), Vector3.zero, matRubber);

        // 7 — Screws ×6
        r.screws = Part(parent, "Vis du couvercle (x6)", 7, new Vector3(0, 0.96f, 0), new Vector3(-2.4f, 0, -1.7f) + lift,
            "Vis de fixation du couvercle. Le serrage se fait en croix pour assurer l'étanchéité du carter.",
            "Vissez les 6 vis du couvercle en serrant en croix.");
        foreach (float x in new[] { -0.78f, 0f, 0.78f })
            foreach (float z in new[] { -0.5f, 0.5f })
                Prim(PrimitiveType.Cylinder, "Vis", r.screws.transform, new Vector3(x, 0, z),
                    new Vector3(0.07f, 0.015f, 0.07f), Vector3.zero, matSteel);

        return r;
    }

    static GearboxPart Part(Transform parent, string name, int order, Vector3 position, Vector3 explodedOffset,
                            string description, string instruction)
    {
        var go = new GameObject($"Piece_{order}_{name}");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        var p = go.AddComponent<GearboxPart>();
        p.partName = name;
        p.assemblyOrder = order;
        p.explodedOffset = explodedOffset * 0.8f;
        p.description = description;
        p.instruction = instruction;
        return p;
    }

    static void Shaft(Transform parent, float centerX, Material m) =>
        Prim(PrimitiveType.Cylinder, "Arbre", parent, new Vector3(centerX, 0, 0),
            new Vector3(0.06f, 1.0f, 0.06f), new Vector3(0, 0, 90), m);

    static Transform Fork(Transform parent, string name, float x)
    {
        var f = new GameObject(name).transform;
        f.SetParent(parent, false);
        f.localPosition = new Vector3(x, 0, 0);
        Prim(PrimitiveType.Cube, "Moyeu", f, Vector3.zero, new Vector3(0.08f, 0.08f, 0.08f), Vector3.zero, matGreen);
        Prim(PrimitiveType.Cube, "Bras", f, new Vector3(0, -0.05f, 0), new Vector3(0.03f, 0.04f, 0.24f), Vector3.zero, matGreen);
        Prim(PrimitiveType.Cube, "Doigt_Avant", f, new Vector3(0, -0.15f, -0.11f), new Vector3(0.03f, 0.2f, 0.03f), Vector3.zero, matGreen);
        Prim(PrimitiveType.Cube, "Doigt_Arriere", f, new Vector3(0, -0.15f, 0.11f), new Vector3(0.03f, 0.2f, 0.03f), Vector3.zero, matGreen);
        return f;
    }

    static void Gear(Transform parent, float x, float radius, Material m)
    {
        var go = new GameObject($"Pignon_R{radius.ToString("0.00", CultureInfo.InvariantCulture)}");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, 0, 0);
        go.AddComponent<MeshFilter>().sharedMesh = GearMesh(radius, 0.06f);
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        go.AddComponent<BoxCollider>();
    }

    /// <summary>Gear mesh (disc + teeth) combined into a single mesh, saved as an asset.</summary>
    static Mesh GearMesh(float radius, float thickness)
    {
        string path = $"Assets/Models3D/Generated/Pignon_{radius.ToString("0.00", CultureInfo.InvariantCulture)}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing) return existing;

        Mesh cyl = BuiltinMesh(PrimitiveType.Cylinder), cube = BuiltinMesh(PrimitiveType.Cube);
        var parts = new List<CombineInstance>
        {
            new CombineInstance { mesh = cyl, transform = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 0, 90),
                new Vector3(radius * 2f, thickness / 2f, radius * 2f)) }
        };
        const float toothHeight = 0.03f;
        int teeth = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * radius / 0.05f));
        float toothWidth = 2f * Mathf.PI * radius / teeth * 0.5f;
        for (int i = 0; i < teeth; i++)
        {
            float a = i * 360f / teeth;
            float rad = a * Mathf.Deg2Rad;
            float d = radius + toothHeight / 2f - 0.005f;
            parts.Add(new CombineInstance
            {
                mesh = cube,
                transform = Matrix4x4.TRS(new Vector3(0, Mathf.Cos(rad) * d, Mathf.Sin(rad) * d),
                    Quaternion.Euler(a, 0, 0), new Vector3(thickness, toothHeight, toothWidth))
            });
        }
        var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Mesh BuiltinMesh(PrimitiveType type)
    {
        var tmp = GameObject.CreatePrimitive(type);
        var mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(tmp);
        return mesh;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
                           Vector3 euler, Material m, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void ConfigureSimulator(GearboxSimulator sim, GearboxRefs g, AssemblyController assembly, UIManager ui)
    {
        sim.assembly = assembly;
        sim.ui = ui;
        sim.inputShaft = g.inputShaft.transform;
        sim.outputShaft = g.outputShaft.transform;
        sim.outputExtras = new[] { g.crabots.transform };
        sim.freeGears = g.freeGears;
        sim.ratios = new[] { 0f, 30f / 10f, 25f / 15f, 20f / 20f };   // teeth secondary / primary
        sim.leverPivot = g.leverPivot;
        sim.leverAnglesPerGear = new[]
        {
            Vector3.zero, new Vector3(-14, 0, 16), new Vector3(14, 0, 16), new Vector3(-14, 0, -16)
        };
        Vector3 n = Vector3.zero, left = new Vector3(-0.11f, 0, 0), right = new Vector3(0.11f, 0, 0),
                left3 = new Vector3(g.gear3Travel, 0, 0);
        sim.shiftElements = new[]
        {
            new ShiftElement { target = g.sleeveA, localOffsetPerGear = new[] { n, left, right, n } },
            new ShiftElement { target = g.forkA,   localOffsetPerGear = new[] { n, left, right, n } },
            new ShiftElement { target = g.sleeveB, localOffsetPerGear = new[] { n, n, n, left3 } },
            new ShiftElement { target = g.forkB,   localOffsetPerGear = new[] { n, n, n, left3 } },
        };
    }

    // ======================================================================
    // AR scene UI
    // ======================================================================

    static void BuildARUI(UIManager ui, AssemblyController assembly, ExerciseManager exercise,
                          GearboxSimulator sim, TouchInteraction touch, SceneLoader loader)
    {
        var canvas = CreateCanvas();
        var t = canvas.transform;

        // --- Top bar ---
        var top = Panel(t, "BarreHaut", PanelColor, 0, 0.925f, 1, 1).rectTransform;
        var topRow = Row(top, "Boutons", 0);
        Anchor(topRow, 0, 0, 1, 1);
        Pad(topRow, 16);
        Btn(topRow, "< Menu", loader.LoadMenu, new Color(0.35f, 0.12f, 0.12f), 36);
        Btn(topRow, "Exploration", ui.ModeExplore, null, 36);
        Btn(topRow, "Guidé", ui.ModeGuided, null, 36);
        Btn(topRow, "Exercice", ui.ModeExercise, Accent, 36);

        ui.modeText = Label(t, "Mode", "Exploration", 40, TextAnchor.MiddleCenter, FontStyle.Bold, Accent);
        Anchor(ui.modeText.rectTransform, 0, 0.885f, 1, 0.92f);

        ui.statusText = Label(t, "Statut", "Visez l'Image Target avec la caméra…", 44, TextAnchor.MiddleCenter,
            FontStyle.Bold, new Color(1f, 0.9f, 0.3f));
        Anchor(ui.statusText.rectTransform, 0.05f, 0.5f, 0.95f, 0.58f);
        ui.statusText.gameObject.AddComponent<Outline>().effectColor = Color.black;

        ui.feedbackText = Label(t, "Message", "", 36, TextAnchor.MiddleCenter, FontStyle.Bold);
        Anchor(ui.feedbackText.rectTransform, 0.04f, 0.8f, 0.96f, 0.88f);
        ui.feedbackText.gameObject.AddComponent<Outline>().effectColor = Color.black;

        // --- Info panel (selected part) ---
        var info = Panel(t, "PanneauInfo", PanelColor, 0.03f, 0.6f, 0.97f, 0.8f);
        ui.infoPanel = info.gameObject;
        ui.infoTitle = Label(info.transform, "Nom", "Pièce", 42, TextAnchor.UpperLeft, FontStyle.Bold, Accent);
        Anchor(ui.infoTitle.rectTransform, 0.04f, 0.72f, 0.84f, 0.95f);
        ui.infoBody = Label(info.transform, "Description", "", 32, TextAnchor.UpperLeft);
        Anchor(ui.infoBody.rectTransform, 0.04f, 0.04f, 0.96f, 0.72f);
        var close = Btn(info.transform, "X", touch.ClearSelection, new Color(0.35f, 0.12f, 0.12f), 36);
        Anchor((RectTransform)close.transform, 0.86f, 0.74f, 0.97f, 0.96f);
        info.gameObject.SetActive(false);

        // --- Exploration panel ---
        var explore = Column(Panel(t, "PanneauExploration", PanelColor, 0, 0, 1, 0.3f).rectTransform, 12);
        ui.explorePanel = explore.gameObject;
        var r1 = Row(explore, "Assemblage", 115);
        Btn(r1, "Éclater", assembly.Explode);
        Btn(r1, "Assembler", assembly.Assemble);
        Btn(r1, "Couvercle", assembly.ToggleHiddenParts);
        var reset = Btn(r1, "Réinitialiser", assembly.ResetModel);
        UnityEventTools.AddPersistentListener(reset.onClick, touch.ResetView); // 2nd action of the same button
        var r2 = Row(explore, "Vue", 115);
        Btn(r2, "Rot. G", touch.RotateLeft);
        Btn(r2, "Rot. D", touch.RotateRight);
        Btn(r2, "Zoom +", touch.ZoomIn);
        Btn(r2, "Zoom -", touch.ZoomOut);
        var r3 = Row(explore, "Vitesses", 115);
        BtnInt(r3, "N", sim.SetGear, 0);
        BtnInt(r3, "1", sim.SetGear, 1);
        BtnInt(r3, "2", sim.SetGear, 2);
        BtnInt(r3, "3", sim.SetGear, 3);
        Btn(r3, "Moteur", sim.ToggleMotor, Accent);
        ui.gearText = Label(explore, "InfoVitesse", "Point mort (N)", 30, TextAnchor.MiddleCenter, FontStyle.Normal, Accent);

        // --- Guided panel ---
        var guided = Column(Panel(t, "PanneauGuide", PanelColor, 0, 0, 1, 0.24f).rectTransform, 12);
        ui.guidedPanel = guided.gameObject;
        ui.stepText = Label(guided, "Etape", "Étape 1", 34, TextAnchor.MiddleLeft);
        ui.stepText.gameObject.AddComponent<LayoutElement>().preferredHeight = 200;
        var gRow = Row(guided, "Navigation", 125);
        Btn(gRow, "< Précédent", assembly.PreviousStep);
        Btn(gRow, "Suivant >", assembly.NextStep, Accent);

        // --- Exercise panel ---
        var ex = Column(Panel(t, "PanneauExercice", PanelColor, 0, 0, 1, 0.24f).rectTransform, 12);
        ui.exercisePanel = ex.gameObject;
        ui.exerciseText = Label(ex, "Suivi", "Étape 1/8", 32, TextAnchor.MiddleLeft);
        ui.exerciseText.gameObject.AddComponent<LayoutElement>().preferredHeight = 200;
        var eRow = Row(ex, "Actions", 125);
        Btn(eRow, "Recommencer", ui.ModeExercise, Accent);
        Btn(eRow, "Abandonner", ui.ModeExplore, new Color(0.35f, 0.12f, 0.12f));

        // --- Result screen ---
        var result = Panel(t, "PanneauResultat", new Color(0.05f, 0.06f, 0.08f, 0.96f), 0.06f, 0.22f, 0.94f, 0.82f);
        ui.resultPanel = result.gameObject;
        var resCol = Column(Anchor(NewUI("Contenu", result.transform), 0, 0, 1, 1), 20, 40);
        ui.resultText = Label(resCol, "Resultat", "Résultat", 38, TextAnchor.MiddleCenter);
        ui.resultText.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
        var resRow = Row(resCol, "Boutons", 130);
        Btn(resRow, "Recommencer", ui.ModeExercise, Accent);
        Btn(resRow, "Explorer", ui.ModeExplore);
        Btn(resRow, "Menu", loader.LoadMenu);
        result.gameObject.SetActive(false);
    }

    // ======================================================================
    // UI helpers
    // ======================================================================

    static readonly Color Accent = new Color(1f, 0.58f, 0.12f);
    static readonly Color PanelColor = new Color(0.07f, 0.09f, 0.12f, 0.88f);
    static readonly Color ButtonColor = new Color(0.2f, 0.25f, 0.32f, 1f);
    static Font UIFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    static void NewScene(Color background)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        camGo.AddComponent<AudioListener>();

        var light = new GameObject("Directional Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(50, -30, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.52f);

        var module = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule))
            .GetComponent<InputSystemUIInputModule>();
        var actions = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/InputSystem_Actions.inputactions");
        if (actions) module.actionsAsset = actions; // the project's "UI" map (Point, Click, ...)
    }

    static void SaveScene(string name)
    {
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenesDir + name + ".unity");
    }

    static Canvas CreateCanvas()
    {
        var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static RectTransform Anchor(RectTransform r, float xMin, float yMin, float xMax, float yMax)
    {
        r.anchorMin = new Vector2(xMin, yMin);
        r.anchorMax = new Vector2(xMax, yMax);
        r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }

    static Image Panel(Transform parent, string name, Color color, float xMin, float yMin, float xMax, float yMax)
    {
        var r = Anchor(NewUI(name, parent), xMin, yMin, xMax, yMax);
        var img = r.gameObject.AddComponent<Image>();
        img.color = color;
        return img;
    }

    static Text Label(Transform parent, string name, string text, int size, TextAnchor align,
                      FontStyle style = FontStyle.Normal, Color? color = null)
    {
        var r = NewUI(name, parent);
        var t = r.gameObject.AddComponent<Text>();
        t.font = UIFont;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.fontStyle = style;
        t.color = color ?? Color.white;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static Button Btn(Transform parent, string label, UnityAction action, Color? color = null,
                      int fontSize = 34, float height = 110)
    {
        var r = NewUI("Bouton_" + label, parent);
        var img = r.gameObject.AddComponent<Image>();
        img.color = color ?? ButtonColor;
        var b = r.gameObject.AddComponent<Button>();
        var colors = b.colors;
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        b.colors = colors;
        var le = r.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
        le.flexibleWidth = 1;
        var txt = Label(r, "Texte", label, fontSize, TextAnchor.MiddleCenter, FontStyle.Bold);
        Anchor(txt.rectTransform, 0, 0, 1, 1);
        if (action != null) UnityEventTools.AddPersistentListener(b.onClick, action);
        return b;
    }

    static Button BtnInt(Transform parent, string label, UnityAction<int> action, int value)
    {
        var b = Btn(parent, label, null, null, 40);
        UnityEventTools.AddIntPersistentListener(b.onClick, action, value);
        return b;
    }

    static RectTransform Row(Transform parent, string name, float height)
    {
        var r = NewUI(name, parent);
        var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = true;
        if (height > 0)
        {
            var le = r.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = height;
        }
        return r;
    }

    static void Pad(RectTransform r, int pad) =>
        r.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(pad, pad, pad, pad);

    static RectTransform Column(RectTransform r, float spacing, int pad = 20)
    {
        var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = new RectOffset(pad, pad, pad, pad);
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        v.childAlignment = TextAnchor.MiddleCenter;
        return r;
    }

    static void Spacer(Transform parent, float height) =>
        NewUI("Espace", parent).gameObject.AddComponent<LayoutElement>().preferredHeight = height;
}
