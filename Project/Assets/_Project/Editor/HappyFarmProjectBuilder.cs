using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HappyFarm.EditorTools
{
    /// <summary>
    /// One-click builder: materials, prefabs, MainMenu + GameScene, build settings.
    /// Tools > Happy Farm > Build Complete Project (MainMenu + GameScene)
    /// </summary>
    public static class HappyFarmProjectBuilder
    {
        const string Root = "Assets/_Project";
        const string MatDir = Root + "/Materials";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        const string AnimDir = Root + "/Animations";
        const string SettingsDir = Root + "/Settings";
        const string MainMenuPath = SceneDir + "/MainMenu.unity";
        const string GameScenePath = SceneDir + "/GameScene.unity";

        // Existing project assets (looked up by name so moving them doesn't break the builder)
        const string PlayerModelName = "dragon_fist_lee_sin";
        const string ThiefModelName = "swiper_dora_the_explorer";
        const string CowModelName = "SK_Cow";

        // Manual orientation tweaks (degrees around Y) if an imported model faces the wrong way.
        public static float PlayerYawOffset = 0f;
        public static float ThiefYawOffset = 0f;
        public static float ThiefRollOffset = 0f;
        /// <summary>The Swiper GLB has no clips and a broken skeleton rest pose, so it is converted to a static mesh in its authored pose.</summary>
        public static bool ThiefBakeStatic = true;
        public static float CowYawOffset = float.NaN; // NaN = auto-detect from bounds

        static readonly List<string> report = new List<string>();
        static Font uiFont;
        static Sprite roundSprite, circleSprite;

        // ================================================================== entry points

        [MenuItem("Tools/Happy Farm/Build Complete Project (MainMenu + GameScene)", priority = 0)]
        public static void BuildFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                BuildAll();
                EditorUtility.DisplayDialog("Happy Farm", "Project built successfully!\n\nMainMenu + GameScene are saved in Assets/_Project/Scenes and registered in Build Settings.\n\nOpen MainMenu and press Play.", "Great!");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        /// <summary>Entry point for: Unity.exe -batchmode -executeMethod HappyFarm.EditorTools.HappyFarmProjectBuilder.BuildFromCommandLine</summary>
        public static void BuildFromCommandLine()
        {
            try { BuildAll(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public const string ShoutClipName = "sankar_no_swiping";

        public static void BuildAll()
        {
            // make sure freshly copied files (e.g. Assets/_Project/Audio/sankar_no_swiping.mp3) are imported
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            report.Clear();
            EnsureFolders();
            LoadUIResources();

            Progress("Materials", 0.1f);
            var mats = BuildMaterials();
            Progress("Prefabs", 0.3f);
            var prefabs = BuildPrefabs(mats);
            Progress("Main Menu", 0.55f);
            BuildMainMenuScene();
            Progress("Game Scene", 0.7f);
            BuildGameScene(mats, prefabs);
            Progress("Build Settings", 0.95f);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainMenuPath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);

            Debug.Log("<b><color=#7CFF7C>[Happy Farm] BUILD COMPLETE</color></b>\n" + string.Join("\n", report.Select(r => " - " + r)) +
                      "\n\nOpen Assets/_Project/Scenes/MainMenu.unity and press Play.");
        }

        static void Progress(string step, float p)
        {
            if (!Application.isBatchMode) EditorUtility.DisplayProgressBar("Happy Farm Builder", step, p);
        }

        static void EnsureFolders()
        {
            foreach (var d in new[] { Root, MatDir, PrefabDir, SceneDir, AnimDir, SettingsDir })
            {
                if (AssetDatabase.IsValidFolder(d)) continue;
                string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
            }
        }

        static void LoadUIResources()
        {
            uiFont = null;
            try { uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { /* older Unity */ }
            if (uiFont == null) { try { uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            roundSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            circleSprite = CreateCircleSprite() ?? AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        }

        /// <summary>Generates a crisp anti-aliased white circle sprite (the built-in knob is tiny and outlined).</summary>
        static Sprite CreateCircleSprite()
        {
            string dir = Root + "/UI";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root, "UI");
            string path = dir + "/Circle.png";
            if (AssetDatabase.LoadAssetAtPath<Sprite>(path) == null)
            {
                const int size = 256;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float r = size * 0.5f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                    }
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ================================================================== materials

        class Mats
        {
            public Material grass, farmGrass, dirt, soilDry, soilWet, path, wood, gateWood, darkWood, roof, barnRed, white,
                leaf, cropGrowing, cropReady, star, chickenWhite, beak, comb, black, egg, thiefSack, barBg, barFill,
                milkBottle, milkCap, water, trunk, foliage, foliage2, hay, stone, cow, particleHeal, particleHit, skin, shirt, pants,
                soilTilled, metal, bucket, particleWater;
        }

        static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        static Shader UnlitShader => Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        static Material Mat(string name, Color color, float smooth = 0.15f, Color? emission = null, Texture tex = null, Shader shader = null)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = shader ?? LitShader;
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != sh) m.shader = sh;
            m.name = name;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ParticleMat(string name, Color color)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? UnlitShader;
            var m = Mat(name, color, 0f, null, null, sh);
            // additive transparent
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            Texture2D tex = null; try { tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"); } catch { }
            if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material FindProjectMaterial(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Material", new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.StartsWith(Root)) continue;
                if (Path.GetFileNameWithoutExtension(p) != name) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                // only reuse it if it renders correctly in the active pipeline
                if (m != null && m.shader != null && m.shader.isSupported && m.shader.name.Contains("Universal")) return m;
            }
            return null;
        }

        static Texture2D FindTexture(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        static Mats BuildMaterials()
        {
            var m = new Mats();
            m.grass = FindProjectMaterial("Grass") ?? Mat("M_Grass", new Color(0.30f, 0.62f, 0.20f), 0.05f);
            m.farmGrass = Mat("M_FarmGrass", new Color(0.42f, 0.72f, 0.28f), 0.05f);
            m.dirt = Mat("M_Dirt", new Color(0.50f, 0.34f, 0.20f), 0.05f);
            m.soilDry = Mat("M_SoilDry", new Color(0.48f, 0.31f, 0.17f), 0.05f);
            m.soilWet = Mat("M_SoilWet", new Color(0.30f, 0.19f, 0.10f), 0.25f);
            m.path = Mat("M_Path", new Color(0.72f, 0.60f, 0.42f), 0.05f);
            m.wood = FindProjectMaterial("Wood") ?? Mat("M_Wood", new Color(0.55f, 0.27f, 0.07f), 0.1f);
            m.gateWood = FindProjectMaterial("Wood 1") ?? Mat("M_GateWood", new Color(1f, 0.55f, 0f), 0.15f);
            m.darkWood = Mat("M_DarkWood", new Color(0.30f, 0.17f, 0.08f), 0.1f);
            m.roof = Mat("M_Roof", new Color(0.35f, 0.22f, 0.18f), 0.2f);
            m.barnRed = Mat("M_BarnRed", new Color(0.72f, 0.15f, 0.12f), 0.15f);
            m.white = Mat("M_White", new Color(0.95f, 0.95f, 0.92f), 0.2f);
            m.leaf = Mat("M_Leaf", new Color(0.22f, 0.62f, 0.15f), 0.2f);
            m.cropGrowing = Mat("M_CropGrowing", new Color(0.45f, 0.78f, 0.25f), 0.3f);
            m.cropReady = Mat("M_CropReady", new Color(1f, 0.55f, 0.08f), 0.5f, new Color(0.9f, 0.35f, 0f) * 0.9f);
            m.star = Mat("M_ReadyStar", new Color(1f, 0.9f, 0.2f), 0.6f, new Color(1f, 0.8f, 0.1f) * 2.2f);
            m.chickenWhite = Mat("M_Chicken", new Color(0.98f, 0.97f, 0.93f), 0.2f);
            m.beak = Mat("M_Beak", new Color(1f, 0.65f, 0.1f), 0.3f);
            m.comb = Mat("M_Comb", new Color(0.9f, 0.1f, 0.12f), 0.3f);
            m.black = Mat("M_Black", new Color(0.05f, 0.05f, 0.05f), 0.6f);
            m.egg = Mat("M_Egg", new Color(1f, 0.94f, 0.8f), 0.5f, new Color(0.25f, 0.22f, 0.15f));
            m.thiefSack = Mat("M_ThiefSack", new Color(0.55f, 0.45f, 0.30f), 0.05f);
            m.barBg = Mat("M_BarBg", new Color(0.08f, 0.08f, 0.08f), 0f, null, null, UnlitShader);
            m.barFill = Mat("M_BarFill", new Color(1f, 0.8f, 0.1f), 0f, null, null, UnlitShader);
            m.milkBottle = Mat("M_MilkIndicator", new Color(1f, 1f, 1f), 0.8f, new Color(0.8f, 0.85f, 1f) * 0.8f);
            m.milkCap = Mat("M_MilkCap", new Color(0.2f, 0.5f, 1f), 0.6f, new Color(0.1f, 0.3f, 1f));
            m.water = Mat("M_Water", new Color(0.25f, 0.55f, 0.85f), 0.9f);
            m.trunk = Mat("M_Trunk", new Color(0.40f, 0.26f, 0.13f), 0.1f);
            m.foliage = Mat("M_Foliage", new Color(0.18f, 0.50f, 0.18f), 0.1f);
            m.foliage2 = Mat("M_Foliage2", new Color(0.28f, 0.60f, 0.20f), 0.1f);
            m.hay = Mat("M_Hay", new Color(0.92f, 0.78f, 0.35f), 0.05f);
            m.stone = Mat("M_Stone", new Color(0.6f, 0.6f, 0.62f), 0.2f);
            m.skin = Mat("M_Skin", new Color(0.96f, 0.76f, 0.6f), 0.3f);
            m.shirt = Mat("M_Shirt", new Color(0.2f, 0.45f, 0.85f), 0.2f);
            m.pants = Mat("M_Pants", new Color(0.25f, 0.2f, 0.15f), 0.2f);
            m.particleHeal = ParticleMat("M_ParticleHeal", new Color(0.3f, 1f, 0.4f, 1f));
            m.particleHit = ParticleMat("M_ParticleHit", new Color(1f, 0.8f, 0.3f, 1f));
            m.particleWater = ParticleMat("M_ParticleWater", new Color(0.35f, 0.65f, 1f, 1f));
            m.soilTilled = Mat("M_SoilTilled", new Color(0.42f, 0.27f, 0.14f), 0.1f);
            m.metal = Mat("M_ToolMetal", new Color(0.72f, 0.74f, 0.78f), 0.75f);
            m.bucket = Mat("M_Bucket", new Color(0.2f, 0.55f, 0.6f), 0.55f);

            var cowTex = FindTexture("T_Cow_B");
            m.cow = Mat("M_Cow_URP", Color.white, 0.15f, null, cowTex);
            var cowNormal = FindTexture("T_Cow_N");
            if (cowNormal != null && m.cow.HasProperty("_BumpMap"))
            {
                m.cow.SetTexture("_BumpMap", cowNormal);
                m.cow.EnableKeyword("_NORMALMAP");
            }
            report.Add("Materials created with shader '" + LitShader.name + "' (URP-safe). Cow texture: " + (cowTex != null ? "found" : "missing"));
            return m;
        }

        // ================================================================== generic helpers

        static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider = false, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) { var c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c); }
            return go;
        }

        static GameObject Empty(string name, Transform parent, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go;
        }

        static string FindAssetPath(string fileName, params string[] extensions)
        {
            foreach (var guid in AssetDatabase.FindAssets(fileName, new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) != fileName) continue;
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (extensions.Length == 0 || extensions.Contains(ext)) return p;
            }
            return null;
        }

        static bool TryGetBounds(GameObject go, out Bounds b)
        {
            b = new Bounds();
            bool has = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    // Skinned bounds are often padded; measure the actual posed vertices instead.
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    foreach (var v in baked.vertices)
                    {
                        var w = m.MultiplyPoint3x4(v);
                        if (!has) { b = new Bounds(w, Vector3.zero); has = true; } else b.Encapsulate(w);
                    }
                    Object.DestroyImmediate(baked);
                    continue;
                }
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            return has && b.size.y > 0.0001f;
        }

        /// <summary>Replaces skinned renderers with static ones that show the mesh exactly as authored (rest pose).</summary>
        static void ConvertSkinnedToStatic(GameObject inst)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(inst), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var go = smr.gameObject;
                var mesh = smr.sharedMesh;
                var mats = smr.sharedMaterials;
                Object.DestroyImmediate(smr);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            }
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            report.Add("Converted skinned mesh of '" + inst.name + "' to a static mesh (no rig animations available)");
        }

        /// <summary>
        /// Instantiates an imported model under a "Model" holder, then normalises its scale/orientation so it
        /// stands on y=0, is centred on its parent and is exactly targetHeight tall.
        /// </summary>
        static GameObject InstantiateNormalized(string assetPath, Transform parent, float targetHeight, float yaw, out GameObject modelInstance, float roll = 0f, bool bakeStatic = false)
        {
            modelInstance = null;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null) return null;

            var holder = new GameObject("Model");
            holder.transform.SetParent(parent, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.SetParent(holder.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, roll) * inst.transform.localRotation;
            modelInstance = inst;

            // remove stray colliders / old gameplay scripts from imported prefabs
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            if (bakeStatic) ConvertSkinnedToStatic(inst);

            if (!TryGetBounds(holder, out var b))
            {
                report.Add("WARNING: '" + assetPath + "' has no renderers.");
                return holder;
            }
            float s = targetHeight / b.size.y;
            holder.transform.localScale = Vector3.one * s;
            TryGetBounds(holder, out b);
            Vector3 world = parent.position;
            Vector3 offset = new Vector3(world.x - b.center.x, world.y - b.min.y, world.z - b.center.z);
            holder.transform.position += offset;
            report.Add("Normalised '" + Path.GetFileName(assetPath) + "' -> scale " + s.ToString("0.###") + ", height " + targetHeight + "m");
            return holder;
        }

        static List<AnimationClip> ClipsAt(string path)
        {
            if (string.IsNullOrEmpty(path)) return new List<AnimationClip>();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => c != null && !c.name.StartsWith("__preview__") && !c.legacy).ToList();
        }

        static AnimationClip LoopCopy(AnimationClip src, string name, bool loop)
        {
            if (src == null) return null;
            string path = AnimDir + "/" + name + ".anim";
            AssetDatabase.DeleteAsset(path);
            var c = Object.Instantiate(src);
            c.name = name;
            var s = AnimationUtility.GetAnimationClipSettings(c);
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(c, s);
            AssetDatabase.CreateAsset(c, path);
            return c;
        }

        static AnimatorController BuildController(string name, AnimationClip idle, AnimationClip move, AnimationClip interact)
        {
            string path = AnimDir + "/" + name + ".controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Interact", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle ?? move;
            var sMove = sm.AddState("Move"); sMove.motion = move ?? idle;
            sm.defaultState = sIdle;
            var t1 = sIdle.AddTransition(sMove); t1.hasExitTime = false; t1.duration = 0.15f; t1.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");
            var t2 = sMove.AddTransition(sIdle); t2.hasExitTime = false; t2.duration = 0.15f; t2.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");
            if (interact != null)
            {
                var sInt = sm.AddState("Interact"); sInt.motion = interact;
                var ta = sm.AddAnyStateTransition(sInt); ta.hasExitTime = false; ta.duration = 0.15f; ta.canTransitionToSelf = false;
                ta.AddCondition(AnimatorConditionMode.If, 0, "Interact");
                var tb = sInt.AddTransition(sIdle); tb.hasExitTime = true; tb.exitTime = 0.9f; tb.duration = 0.2f;
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static AnimationClip Pick(List<AnimationClip> clips, params string[] keys)
        {
            // 1) names that START with the key (e.g. "Idle01"), 2) names containing it that aren't transitions/attacks
            string[] avoid = { "attack", "_to", "to_", "toidle", "spell", "death", "recall", "taunt", "dance", "joke", "laugh" };
            foreach (var k in keys)
            {
                var c = clips.Where(x => x.name.ToLowerInvariant().StartsWith(k)).OrderBy(x => x.name.Length).FirstOrDefault();
                if (c != null) return c;
            }
            foreach (var k in keys)
            {
                var c = clips.Where(x => { var n = x.name.ToLowerInvariant(); return n.Contains(k) && !avoid.Any(a => a != k && n.Contains(a)); })
                             .OrderBy(x => x.name.Length).FirstOrDefault();
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>Hooks an Animator up on the model if rigged clips exist. Returns the animator or null.</summary>
        static Animator SetupAnimator(GameObject modelInstance, string label, AnimationClip idle, AnimationClip move, AnimationClip interact)
        {
            if (modelInstance == null || (idle == null && move == null)) { report.Add(label + ": no rigged clips found -> ProceduralAnimator only"); return null; }
            var ctrl = BuildController("AC_" + label,
                LoopCopy(idle, label + "_Idle", true),
                LoopCopy(move, label + "_Move", true),
                LoopCopy(interact, label + "_Interact", false));
            var anim = modelInstance.GetComponent<Animator>();
            if (anim == null) anim = modelInstance.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            report.Add(label + ": AnimatorController generated (Idle='" + (idle != null ? idle.name : "-") + "', Move='" + (move != null ? move.name : "-") + "', Interact='" + (interact != null ? interact.name : "-") + "')");
            return anim;
        }

        static ParticleSystem MakeBurst(string name, Transform parent, Vector3 pos, Material mat, Color color, int count, float speed, float gravity)
        {
            var go = Empty(name, parent, pos);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.5f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            return ps;
        }

        static T SavePrefab<T>(GameObject go, string name, bool keepInScene) where T : Component
        {
            string path = PrefabDir + "/" + name + ".prefab";
            GameObject asset;
            if (keepInScene) asset = PrefabUtility.SaveAsPrefabAssetAndConnect(go, path, InteractionMode.AutomatedAction);
            else { asset = PrefabUtility.SaveAsPrefabAsset(go, path); Object.DestroyImmediate(go); }
            return asset != null ? asset.GetComponent<T>() : null;
        }

        // ================================================================== prefabs

        class Prefabs
        {
            public EggPickup egg, droppedCrop;
            public GameObject chicken, cow, cropPlot, fenceSection;
        }

        static Prefabs BuildPrefabs(Mats m)
        {
            // Prefabs are built in a temporary scene so nothing leaks into the user's open scene.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var p = new Prefabs();

            // ---- Egg
            {
                var root = new GameObject("Egg");
                var vis = Prim(PrimitiveType.Sphere, "EggVisual", root.transform, new Vector3(0f, 0.15f, 0f), new Vector3(0.24f, 0.3f, 0.24f), m.egg);
                var e = root.AddComponent<EggPickup>(); e.itemType = ItemType.Egg; e.visual = vis.transform;
                p.egg = SavePrefab<EggPickup>(root, "Egg", false);
            }
            // ---- Dropped crop (what the thief drops when beaten)
            {
                var root = new GameObject("DroppedCrop");
                var vis = Empty("Visual", root.transform, Vector3.zero);
                Prim(PrimitiveType.Sphere, "Fruit", vis.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.5f, 0.42f, 0.5f), m.cropReady);
                Prim(PrimitiveType.Cylinder, "Stem", vis.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.06f, 0.08f, 0.06f), m.leaf);
                var e = root.AddComponent<EggPickup>(); e.itemType = ItemType.Crop; e.visual = vis.transform;
                p.droppedCrop = SavePrefab<EggPickup>(root, "DroppedCrop", false);
            }
            // ---- Chicken (procedural, multi-primitive)
            {
                var root = new GameObject("Chicken");
                var vis = Empty("Visual", root.transform, Vector3.zero);
                Prim(PrimitiveType.Sphere, "Body", vis.transform, new Vector3(0f, 0.42f, 0f), new Vector3(0.5f, 0.45f, 0.62f), m.chickenWhite);
                Prim(PrimitiveType.Sphere, "Head", vis.transform, new Vector3(0f, 0.78f, 0.24f), new Vector3(0.3f, 0.32f, 0.3f), m.chickenWhite);
                Prim(PrimitiveType.Cube, "Beak", vis.transform, new Vector3(0f, 0.76f, 0.42f), new Vector3(0.09f, 0.07f, 0.15f), m.beak);
                Prim(PrimitiveType.Cube, "Comb", vis.transform, new Vector3(0f, 0.96f, 0.22f), new Vector3(0.05f, 0.12f, 0.18f), m.comb);
                Prim(PrimitiveType.Sphere, "Wattle", vis.transform, new Vector3(0f, 0.66f, 0.38f), new Vector3(0.06f, 0.1f, 0.06f), m.comb);
                Prim(PrimitiveType.Sphere, "EyeL", vis.transform, new Vector3(-0.12f, 0.82f, 0.34f), Vector3.one * 0.05f, m.black);
                Prim(PrimitiveType.Sphere, "EyeR", vis.transform, new Vector3(0.12f, 0.82f, 0.34f), Vector3.one * 0.05f, m.black);
                Prim(PrimitiveType.Sphere, "WingL", vis.transform, new Vector3(-0.24f, 0.44f, -0.02f), new Vector3(0.1f, 0.3f, 0.42f), m.chickenWhite);
                Prim(PrimitiveType.Sphere, "WingR", vis.transform, new Vector3(0.24f, 0.44f, -0.02f), new Vector3(0.1f, 0.3f, 0.42f), m.chickenWhite);
                Prim(PrimitiveType.Cube, "Tail", vis.transform, new Vector3(0f, 0.6f, -0.32f), new Vector3(0.18f, 0.28f, 0.1f), m.chickenWhite, false, new Vector3(-25f, 0f, 0f));
                Prim(PrimitiveType.Cylinder, "LegL", vis.transform, new Vector3(-0.1f, 0.1f, 0f), new Vector3(0.05f, 0.1f, 0.05f), m.beak);
                Prim(PrimitiveType.Cylinder, "LegR", vis.transform, new Vector3(0.1f, 0.1f, 0f), new Vector3(0.05f, 0.1f, 0.05f), m.beak);
                var pa = vis.AddComponent<ProceduralAnimator>(); pa.bobHeight = 0.06f; pa.bobFrequency = 16f; pa.tiltAngle = 8f;
                var cc = root.AddComponent<ChickenController>(); cc.eggPrefab = p.egg; cc.procAnim = pa;
                p.chicken = SavePrefab<ChickenController>(root, "Chicken", false).gameObject;
            }
            // ---- Crop plot
            {
                var root = new GameObject("CropPlot");
                var soil = Prim(PrimitiveType.Cube, "Soil", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(2f, 0.16f, 2f), m.soilDry);
                for (int i = 0; i < 3; i++)
                    Prim(PrimitiveType.Cube, "Furrow" + i, root.transform, new Vector3(-0.6f + i * 0.6f, 0.17f, 0f), new Vector3(0.18f, 0.04f, 1.8f), m.darkWood);
                var plant = Empty("Plant", root.transform, new Vector3(0f, 0.16f, 0f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f + 45f;
                    var leaf = Prim(PrimitiveType.Sphere, "Leaf" + i, plant.transform, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.15f, 0.35f), new Vector3(0.3f, 0.08f, 0.55f), m.leaf, false, new Vector3(-15f, a, 0f));
                    leaf.transform.localRotation = Quaternion.Euler(-15f, a, 0f);
                }
                var fruit = Prim(PrimitiveType.Sphere, "Fruit", plant.transform, new Vector3(0f, 0.4f, 0f), new Vector3(0.75f, 0.6f, 0.75f), m.cropGrowing);
                Prim(PrimitiveType.Cylinder, "Stem", plant.transform, new Vector3(0f, 0.75f, 0f), new Vector3(0.08f, 0.1f, 0.08f), m.leaf);
                var star = Prim(PrimitiveType.Cube, "ReadyMarker", root.transform, new Vector3(0f, 1.3f, 0f), Vector3.one * 0.22f, m.star, false, new Vector3(45f, 0f, 45f));
                var cp = root.AddComponent<CropPlot>();
                cp.plant = plant.transform; cp.plantRenderers = new[] { fruit.GetComponent<Renderer>() };
                cp.soilRenderer = soil.GetComponent<Renderer>();
                cp.growingMaterial = m.cropGrowing; cp.readyMaterial = m.cropReady;
                cp.soilDryMaterial = m.soilDry; cp.soilWetMaterial = m.soilWet; cp.soilTilledMaterial = m.soilTilled;
                cp.readyMarker = star;
                var drops = MakeBurst("WaterDrops", root.transform, new Vector3(0f, 1.1f, 0f), m.particleWater, new Color(0.4f, 0.7f, 1f), 40, 1.2f, 1.6f);
                var dshape = drops.shape; dshape.shapeType = ParticleSystemShapeType.Circle; dshape.radius = 0.7f;
                dshape.rotation = new Vector3(90f, 0f, 0f);
                cp.waterParticles = drops;
                p.cropPlot = SavePrefab<CropPlot>(root, "CropPlot", false).gameObject;
            }
            // ---- Fence section (same post + 2 board design as the project's existing fence prefabs)
            {
                var root = new GameObject("FenceSection");
                Prim(PrimitiveType.Cube, "FencePost", root.transform, new Vector3(0f, 0.65f, 0f), new Vector3(0.2f, 1.3f, 0.2f), m.wood);
                Prim(PrimitiveType.Cube, "FenceBoard", root.transform, new Vector3(1.25f, 0.95f, 0f), new Vector3(2.5f, 0.18f, 0.06f), m.wood);
                Prim(PrimitiveType.Cube, "FenceBoard 2", root.transform, new Vector3(1.25f, 0.5f, 0f), new Vector3(2.5f, 0.18f, 0.06f), m.wood);
                var asset = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/FenceSection.prefab");
                Object.DestroyImmediate(root);
                p.fenceSection = asset;
            }
            // ---- Cow (existing rigged model, or primitive fallback)
            p.cow = BuildCowPrefab(m);

            report.Add("Prefabs saved to " + PrefabDir + " (Egg, DroppedCrop, Chicken, CropPlot, FenceSection, Cow, Player, Thief, FarmGate)");
            return p;
        }

        static GameObject BuildCowPrefab(Mats m)
        {
            var root = new GameObject("Cow");
            var vis = Empty("Visual", root.transform, Vector3.zero);
            string cowPath = FindAssetPath(CowModelName, ".fbx");
            Animator anim = null;
            if (cowPath != null)
            {
                // auto-detect orientation: a cow's body is longest along its facing axis
                float yaw = CowYawOffset;
                if (float.IsNaN(yaw))
                {
                    yaw = 0f;
                    var probe = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(cowPath));
                    if (TryGetBounds(probe, out var pb) && pb.size.x > pb.size.z * 1.15f) yaw = -90f;
                    Object.DestroyImmediate(probe);
                }
                var holder = InstantiateNormalized(cowPath, vis.transform, 1.55f, yaw, out var inst);
                foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < arr.Length; i++) arr[i] = m.cow;
                    r.sharedMaterials = arr;
                }
                var idle = ClipsAt(FindAssetPath("A_Cow_Idle_01", ".fbx")).FirstOrDefault();
                var walk = ClipsAt(FindAssetPath("A_Cow_Walk_01", ".fbx")).FirstOrDefault();
                var eat = ClipsAt(FindAssetPath("A_Cow_Eating_01", ".fbx")).FirstOrDefault();
                anim = SetupAnimator(inst, "Cow", idle, walk, eat);
                if (anim == null && inst != null && inst.GetComponent<Animator>() != null) inst.GetComponent<Animator>().runtimeAnimatorController = null;
            }
            else
            {
                report.Add("Cow model not found -> building primitive cow");
                Prim(PrimitiveType.Cube, "Body", vis.transform, new Vector3(0f, 0.95f, 0f), new Vector3(0.9f, 0.8f, 1.7f), m.white);
                Prim(PrimitiveType.Cube, "Head", vis.transform, new Vector3(0f, 1.25f, 1.0f), new Vector3(0.55f, 0.55f, 0.6f), m.white);
                Prim(PrimitiveType.Cube, "Spot", vis.transform, new Vector3(0.3f, 1.1f, 0.2f), new Vector3(0.35f, 0.5f, 0.6f), m.black);
                for (int i = 0; i < 4; i++)
                    Prim(PrimitiveType.Cube, "Leg" + i, vis.transform, new Vector3(i % 2 == 0 ? -0.3f : 0.3f, 0.3f, i < 2 ? 0.6f : -0.6f), new Vector3(0.2f, 0.6f, 0.2f), m.white);
            }

            var pa = vis.AddComponent<ProceduralAnimator>();
            pa.enableWalkBob = anim == null; pa.bobHeight = 0.05f; pa.tiltAngle = 2f;

            // floating "milk ready" indicator
            var ind = Empty("MilkReadyIndicator", root.transform, new Vector3(0f, 2.3f, 0f));
            Prim(PrimitiveType.Cylinder, "Bottle", ind.transform, Vector3.zero, new Vector3(0.28f, 0.22f, 0.28f), m.milkBottle);
            Prim(PrimitiveType.Cylinder, "Neck", ind.transform, new Vector3(0f, 0.28f, 0f), new Vector3(0.14f, 0.08f, 0.14f), m.milkBottle);
            Prim(PrimitiveType.Cylinder, "Cap", ind.transform, new Vector3(0f, 0.38f, 0f), new Vector3(0.16f, 0.03f, 0.16f), m.milkCap);
            Prim(PrimitiveType.Cylinder, "Label", ind.transform, new Vector3(0f, 0f, 0f), new Vector3(0.3f, 0.07f, 0.3f), m.milkCap);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.8f, 0f);
            col.size = new Vector3(0.9f, 1.4f, 2.0f);

            var cow = root.AddComponent<CowController>();
            cow.milkReadyIndicator = ind; cow.procAnim = pa; cow.animator = anim;
            return SavePrefab<CowController>(root, "Cow", false).gameObject;
        }

        static GameObject BuildPlayer(Mats m, Transform parent, Vector3 pos)
        {
            var root = new GameObject("Player");
            root.tag = "Player";
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var vis = Empty("Visual", root.transform, Vector3.zero);
            Animator anim = null;
            string path = FindAssetPath(PlayerModelName, ".glb", ".gltf", ".fbx", ".prefab");
            if (path != null)
            {
                InstantiateNormalized(path, vis.transform, 1.8f, PlayerYawOffset, out var inst);
                var clips = ClipsAt(path);
                report.Add(Path.GetFileName(path) + " clips: " + string.Join(", ", clips.Select(c => c.name)));
                anim = SetupAnimator(inst, "Player", Pick(clips, "idle01", "idle"), Pick(clips, "run_base", "run", "walk", "move"), Pick(clips, "interact", "attack", "punch"));
                if (anim == null && inst != null) { var a = inst.GetComponentInChildren<Animator>(); if (a != null) a.enabled = false; }
            }
            else
            {
                report.Add("Player model not found -> building primitive farmer");
                BuildPrimitiveHuman(vis.transform, m.skin, m.shirt, m.pants, m.hay);
            }
            var pa = vis.AddComponent<ProceduralAnimator>();
            pa.enableWalkBob = true; pa.bobHeight = anim != null ? 0.02f : 0.08f; pa.tiltAngle = anim != null ? 2f : 6f;

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.4f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.3f;
            var pc = root.AddComponent<PlayerController>();
            pc.procAnim = pa; pc.animator = anim;
            pc.healParticles = MakeBurst("HealFX", root.transform, new Vector3(0f, 1f, 0f), m.particleHeal, new Color(0.3f, 1f, 0.4f), 30, 2.5f, -0.3f);
            pc.hitParticles = MakeBurst("HitFX", root.transform, new Vector3(0f, 1f, 1f), m.particleHit, new Color(1f, 0.85f, 0.3f), 20, 4f, 0.5f);

            // tool hold point on the right side, around hand height
            pc.toolHoldPoint = Empty("ToolHoldPoint", root.transform, new Vector3(0.42f, 0.95f, 0.28f)).transform;

            // 2D full-volume shout voice
            var shoutGo = Empty("ShoutAudio", root.transform, Vector3.zero);
            var src = shoutGo.AddComponent<AudioSource>();
            src.playOnAwake = false; src.loop = false; src.spatialBlend = 0f; src.volume = 1f;
            var clip = LoadShoutClip();
            src.clip = clip;
            pc.shoutSource = src; pc.shoutClip = clip;
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabDir + "/Player.prefab", InteractionMode.AutomatedAction);
            return root;
        }

        static void BuildPrimitiveHuman(Transform vis, Material skin, Material shirt, Material pants, Material hat)
        {
            Prim(PrimitiveType.Capsule, "Body", vis, new Vector3(0f, 0.95f, 0f), new Vector3(0.6f, 0.45f, 0.45f), shirt);
            Prim(PrimitiveType.Sphere, "Head", vis, new Vector3(0f, 1.55f, 0f), Vector3.one * 0.42f, skin);
            Prim(PrimitiveType.Cylinder, "Hat", vis, new Vector3(0f, 1.78f, 0f), new Vector3(0.6f, 0.03f, 0.6f), hat);
            Prim(PrimitiveType.Cylinder, "HatTop", vis, new Vector3(0f, 1.86f, 0f), new Vector3(0.32f, 0.08f, 0.32f), hat);
            Prim(PrimitiveType.Capsule, "LegL", vis, new Vector3(-0.14f, 0.35f, 0f), new Vector3(0.2f, 0.35f, 0.2f), pants);
            Prim(PrimitiveType.Capsule, "LegR", vis, new Vector3(0.14f, 0.35f, 0f), new Vector3(0.2f, 0.35f, 0.2f), pants);
            Prim(PrimitiveType.Capsule, "ArmL", vis, new Vector3(-0.38f, 1.0f, 0f), new Vector3(0.16f, 0.32f, 0.16f), shirt, false, new Vector3(0f, 0f, 10f));
            Prim(PrimitiveType.Capsule, "ArmR", vis, new Vector3(0.38f, 1.0f, 0f), new Vector3(0.16f, 0.32f, 0.16f), shirt, false, new Vector3(0f, 0f, -10f));
            Prim(PrimitiveType.Sphere, "Nose", vis, new Vector3(0f, 1.55f, 0.2f), Vector3.one * 0.08f, skin);
        }

        static ThiefAI BuildThief(Mats m, Prefabs p, Transform parent, Vector3 pos)
        {
            var root = new GameObject("Thief");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var vis = Empty("Visual", root.transform, Vector3.zero);
            Animator anim = null;
            string path = FindAssetPath(ThiefModelName, ".glb", ".gltf", ".fbx");
            if (path != null)
            {
                InstantiateNormalized(path, vis.transform, 1.55f, ThiefYawOffset, out var inst, ThiefRollOffset, ThiefBakeStatic);
                var clips = ClipsAt(path);
                report.Add(Path.GetFileName(path) + " clips: " + string.Join(", ", clips.Select(c => c.name)));
                anim = SetupAnimator(inst, "Thief", Pick(clips, "idle"), Pick(clips, "run", "walk", "move"), null);
                if (anim == null && inst != null) { var a = inst.GetComponentInChildren<Animator>(); if (a != null) a.enabled = false; }
            }
            else
            {
                report.Add("Thief model not found -> building primitive thief");
                var dark = Mat("M_ThiefCloth", new Color(0.15f, 0.12f, 0.2f), 0.2f);
                BuildPrimitiveHuman(vis.transform, m.skin, dark, dark, m.black);
                Prim(PrimitiveType.Cube, "Mask", vis.transform, new Vector3(0f, 1.6f, 0.17f), new Vector3(0.44f, 0.1f, 0.12f), m.black);
            }
            var pa = vis.AddComponent<ProceduralAnimator>();
            pa.enableWalkBob = true; pa.bobHeight = anim != null ? 0.03f : 0.1f; pa.bobFrequency = 12f;

            var loot = Prim(PrimitiveType.Sphere, "LootSack", vis.transform, new Vector3(0f, 1.1f, -0.38f), new Vector3(0.55f, 0.6f, 0.45f), m.thiefSack);
            Prim(PrimitiveType.Cylinder, "SackTie", loot.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.3f, 0.1f, 0.3f), m.darkWood);
            loot.SetActive(false);

            var bar = Empty("ProgressBar", root.transform, new Vector3(0f, 2.35f, 0f));
            bar.transform.localScale = new Vector3(1.3f, 0.16f, 1f);
            Prim(PrimitiveType.Quad, "Background", bar.transform, Vector3.zero, new Vector3(1.06f, 1.4f, 1f), m.barBg);
            var fill = Prim(PrimitiveType.Quad, "Fill", bar.transform, new Vector3(-0.25f, 0f, -0.01f), new Vector3(0.5f, 1f, 1f), m.barFill);
            bar.SetActive(false);

            var ai = root.AddComponent<ThiefAI>();
            ai.visualRoot = vis; ai.procAnim = pa; ai.animator = anim;
            ai.progressBarRoot = bar.transform; ai.progressBarFill = fill.transform;
            ai.lootVisual = loot; ai.droppedEggPrefab = p.egg; ai.droppedCropPrefab = p.droppedCrop;
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabDir + "/Thief.prefab", InteractionMode.AutomatedAction);
            return ai;
        }

        static FarmGate BuildGate(Mats m, Transform parent, Vector3 hingePos, float width)
        {
            var root = new GameObject("FarmGate");
            root.transform.SetParent(parent, false);
            root.transform.position = hingePos;
            // big posts either side of the opening
            Prim(PrimitiveType.Cube, "HingePost", root.transform, new Vector3(-0.15f, 0.9f, 0f), new Vector3(0.32f, 1.8f, 0.32f), m.darkWood);
            Prim(PrimitiveType.Cube, "LatchPost", root.transform, new Vector3(width + 0.15f, 0.9f, 0f), new Vector3(0.32f, 1.8f, 0.32f), m.darkWood);
            Prim(PrimitiveType.Cube, "ArchBeam", root.transform, new Vector3(width * 0.5f, 2.0f, 0f), new Vector3(width + 0.8f, 0.25f, 0.3f), m.darkWood);
            var hinge = Empty("Hinge", root.transform, Vector3.zero);
            var panel = Empty("Panel", hinge.transform, Vector3.zero);
            float w = width - 0.1f;
            Prim(PrimitiveType.Cube, "StileL", panel.transform, new Vector3(0.08f, 0.75f, 0f), new Vector3(0.12f, 1.4f, 0.1f), m.gateWood);
            Prim(PrimitiveType.Cube, "StileR", panel.transform, new Vector3(w - 0.08f, 0.75f, 0f), new Vector3(0.12f, 1.4f, 0.1f), m.gateWood);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cube, "Rail" + i, panel.transform, new Vector3(w * 0.5f, 0.25f + i * 0.5f, 0f), new Vector3(w, 0.16f, 0.08f), m.gateWood);
            float diag = Mathf.Sqrt(w * w + 1f);
            Prim(PrimitiveType.Cube, "Brace", panel.transform, new Vector3(w * 0.5f, 0.75f, 0.02f), new Vector3(diag, 0.12f, 0.06f), m.gateWood, false, new Vector3(0f, 0f, Mathf.Atan2(1f, w) * Mathf.Rad2Deg));
            Prim(PrimitiveType.Cube, "Latch", panel.transform, new Vector3(w - 0.15f, 0.9f, -0.08f), new Vector3(0.15f, 0.08f, 0.08f), m.black);
            var col = panel.AddComponent<BoxCollider>();
            col.center = new Vector3(w * 0.5f, 0.9f, 0f);
            col.size = new Vector3(w, 1.8f, 0.25f);

            var ip = Empty("InteractPoint", root.transform, new Vector3(width * 0.5f, 0f, 0f));
            var gate = root.AddComponent<FarmGate>();
            gate.hinge = hinge.transform; gate.interactPoint = ip.transform; gate.openAngle = 100f; gate.startOpen = true;
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabDir + "/FarmGate.prefab", InteractionMode.AutomatedAction);
            return gate;
        }

        /// <summary>Loads Assets/_Project/Audio/sankar_no_swiping.(mp3|wav|ogg) and makes it play instantly as a 2D clip.</summary>
        static AudioClip LoadShoutClip()
        {
            foreach (var ext in new[] { ".mp3", ".wav", ".ogg" })
            {
                string path = Root + "/Audio/" + ShoutClipName + ext;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp != null)
                {
                    var s = imp.defaultSampleSettings;
                    if (s.loadType != AudioClipLoadType.DecompressOnLoad || imp.forceToMono || !s.preloadAudioData)
                    {
                        s.loadType = AudioClipLoadType.DecompressOnLoad;
                        s.preloadAudioData = true;
                        imp.defaultSampleSettings = s;
                        imp.forceToMono = false;
                        imp.SaveAndReimport();
                        clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    }
                }
                report.Add("Shout clip wired: " + path + " (" + clip.length.ToString("0.0") + "s)");
                return clip;
            }
            report.Add("WARNING: " + Root + "/Audio/" + ShoutClipName + ".mp3/.wav/.ogg not found - the shout will be silent");
            return null;
        }

        /// <summary>Wooden tool rack with a Hoe, a Watering Bucket and a Sickle (each a FarmTool).</summary>
        static void BuildToolRack(Mats m, Transform parent, Vector3 pos, float yaw)
        {
            var rack = new GameObject("ToolRack");
            rack.transform.SetParent(parent, false);
            rack.transform.position = pos;
            rack.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var t = rack.transform;
            Prim(PrimitiveType.Cube, "Base", t, new Vector3(0f, 0.04f, 0.1f), new Vector3(2.9f, 0.08f, 0.55f), m.darkWood);
            Prim(PrimitiveType.Cube, "PostL", t, new Vector3(-1.4f, 0.7f, 0.25f), new Vector3(0.12f, 1.4f, 0.12f), m.wood);
            Prim(PrimitiveType.Cube, "PostR", t, new Vector3(1.4f, 0.7f, 0.25f), new Vector3(0.12f, 1.4f, 0.12f), m.wood);
            Prim(PrimitiveType.Cube, "TopBar", t, new Vector3(0f, 1.32f, 0.25f), new Vector3(2.95f, 0.12f, 0.1f), m.wood);
            Prim(PrimitiveType.Cube, "MidBar", t, new Vector3(0f, 0.8f, 0.25f), new Vector3(2.9f, 0.08f, 0.08f), m.wood);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cylinder, "Peg" + i, t, new Vector3(-0.9f + i * 0.9f, 1.15f, 0.12f), new Vector3(0.04f, 0.1f, 0.04f), m.darkWood, false, new Vector3(90f, 0f, 0f));
            var col = rack.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.7f, 0.15f); col.size = new Vector3(3f, 1.4f, 0.55f);
            if (uiFont != null)
            {
                var label = Empty("SignText", t, new Vector3(0f, 1.32f, 0.19f));
                var tm = label.AddComponent<TextMesh>();
                tm.text = "TOOLS"; tm.font = uiFont; tm.fontSize = 48; tm.characterSize = 0.03f;
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
                tm.color = new Color(1f, 0.92f, 0.6f);
                label.GetComponent<MeshRenderer>().sharedMaterial = uiFont.material;
            }

            // ---- Hoe (grip pivot at the middle of the handle, handle along +Y)
            var hoe = MakeToolSlot(t, "Slot_Hoe", new Vector3(-0.9f, 0.74f, -0.05f), ToolType.Hoe, new Vector3(75f, 0f, 0f), new Vector3(0f, 0f, 0.05f));
            var hoeM = ToolModel(hoe, 1.2f);
            Prim(PrimitiveType.Cylinder, "Handle", hoeM, new Vector3(0f, 0.05f, 0f), new Vector3(0.07f, 0.6f, 0.07f), m.wood);
            Prim(PrimitiveType.Cube, "Blade", hoeM, new Vector3(0f, 0.6f, -0.13f), new Vector3(0.36f, 0.06f, 0.26f), m.metal, false, new Vector3(-20f, 0f, 0f));
            Prim(PrimitiveType.Cube, "Neck", hoeM, new Vector3(0f, 0.64f, 0.0f), new Vector3(0.06f, 0.08f, 0.08f), m.metal);

            // ---- Watering bucket (grip pivot at the top of the handle, bucket hangs below)
            var bucket = MakeToolSlot(t, "Slot_WateringBucket", new Vector3(0f, 0.6f, -0.1f), ToolType.WateringBucket, Vector3.zero, new Vector3(0f, -0.02f, 0.05f));
            var bucketM = ToolModel(bucket, 1.45f);
            Prim(PrimitiveType.Cylinder, "Body", bucketM, new Vector3(0f, -0.2f, 0f), new Vector3(0.32f, 0.17f, 0.32f), m.bucket);
            Prim(PrimitiveType.Cylinder, "Rim", bucketM, new Vector3(0f, -0.03f, 0f), new Vector3(0.34f, 0.015f, 0.34f), m.metal);
            Prim(PrimitiveType.Cube, "HandleTop", bucketM, new Vector3(0f, 0.02f, 0f), new Vector3(0.3f, 0.03f, 0.03f), m.metal);
            Prim(PrimitiveType.Cube, "HandleL", bucketM, new Vector3(-0.15f, -0.04f, 0f), new Vector3(0.03f, 0.12f, 0.03f), m.metal);
            Prim(PrimitiveType.Cube, "HandleR", bucketM, new Vector3(0.15f, -0.04f, 0f), new Vector3(0.03f, 0.12f, 0.03f), m.metal);
            Prim(PrimitiveType.Cylinder, "Spout", bucketM, new Vector3(0f, -0.14f, 0.24f), new Vector3(0.05f, 0.14f, 0.05f), m.bucket, false, new Vector3(55f, 0f, 0f));
            Prim(PrimitiveType.Cylinder, "Rose", bucketM, new Vector3(0f, -0.06f, 0.35f), new Vector3(0.09f, 0.02f, 0.09f), m.metal, false, new Vector3(55f, 0f, 0f));

            // ---- Sickle (grip pivot at the handle, curved blade above), hangs from its peg
            var sickle = MakeToolSlot(t, "Slot_Sickle", new Vector3(0.9f, 0.55f, -0.05f), ToolType.Sickle, new Vector3(15f, 0f, 0f), Vector3.zero);
            var sickleM = ToolModel(sickle, 1.8f);
            Prim(PrimitiveType.Cylinder, "Handle", sickleM, new Vector3(0f, -0.02f, 0f), new Vector3(0.045f, 0.13f, 0.045f), m.darkWood);
            Vector2 c = new Vector2(0.17f, 0.13f);
            const float r = 0.17f;
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(180f, 15f, i / 6f) * Mathf.Deg2Rad;
                var pt = new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r, 0f);
                Prim(PrimitiveType.Cube, "Blade" + i, sickleM, pt, new Vector3(0.075f, 0.03f - i * 0.002f, 0.015f), m.metal, false, new Vector3(0f, 0f, a * Mathf.Rad2Deg + 90f));
            }
            report.Add("Tool Rack built (Hoe, Watering Bucket, Sickle) at " + pos);
        }

        static FarmTool MakeToolSlot(Transform rack, string name, Vector3 localPos, ToolType type, Vector3 heldEuler, Vector3 heldOffset)
        {
            var slot = Empty(name, rack, localPos);
            var visual = Empty(FarmTool.DisplayName(type), slot.transform, Vector3.zero);
            var ft = slot.AddComponent<FarmTool>();
            ft.toolType = type; ft.slot = slot.transform; ft.visual = visual.transform;
            ft.heldEuler = heldEuler; ft.heldOffset = heldOffset;
            return ft;
        }

        /// <summary>Scaled container for a tool's geometry (FarmTool keeps the visual root at scale 1).</summary>
        static Transform ToolModel(FarmTool tool, float scale)
        {
            var model = Empty("Model", tool.visual, Vector3.zero);
            model.transform.localScale = Vector3.one * scale;
            return model.transform;
        }

        // ================================================================== GAME SCENE

        static void BuildGameScene(Mats m, Prefabs p)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------- lighting
            var sunGo = new GameObject("Sun (Directional Light)");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            var moonGo = new GameObject("Moon (Night Fill Light)");
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional; moon.shadows = LightShadows.None; moon.intensity = 0f;
            moon.color = new Color(0.55f, 0.65f, 1f);
            moon.transform.rotation = Quaternion.Euler(60f, 160f, 0f);
            RenderSettings.sun = sun;
            try { RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat"); } catch { }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.68f, 0.75f);

            // ---------------- systems
            var systems = new GameObject("GameSystems");
            var gm = systems.AddComponent<GameManager>();
            var lm = systems.AddComponent<LevelManager>();
            var dn = systems.AddComponent<DayNightCycle>();
            dn.sun = sun; dn.moon = moon;
            systems.AddComponent<AudioSource>();
            systems.AddComponent<AudioFX>();
            var area = systems.AddComponent<FarmArea>();
            area.min = new Vector2(-14f, -10f); area.max = new Vector2(14f, 10f);
            area.cowZone = new Rect(3f, 1f, 9.5f, 7.5f);
            area.chickenZone = new Rect(3f, -8.5f, 9.5f, 7f);
            _ = gm; _ = lm;

            // ---------------- environment
            var env = new GameObject("Environment").transform;
            var ground = Prim(PrimitiveType.Plane, "Ground", env, Vector3.zero, new Vector3(10f, 1f, 10f), m.grass, true);
            ground.isStatic = true;
            Prim(PrimitiveType.Cube, "FarmGrass", env, new Vector3(0f, 0.005f, 0f), new Vector3(28f, 0.01f, 20f), m.farmGrass);
            Prim(PrimitiveType.Cube, "CropField", env, new Vector3(-7.6f, 0.02f, 3.6f), new Vector3(11.4f, 0.03f, 6.6f), m.dirt);
            Prim(PrimitiveType.Cube, "PathOutside", env, new Vector3(0f, 0.015f, -17f), new Vector3(3f, 0.02f, 14f), m.path);
            Prim(PrimitiveType.Cube, "PathInside", env, new Vector3(0f, 0.015f, -6f), new Vector3(3f, 0.02f, 8f), m.path);
            BuildDecor(m, env);
            // Tool Rack right next to the crop field (south side, facing the gate path)
            BuildToolRack(m, env, new Vector3(-7.6f, 0f, -1.3f), 0f);

            // ---------------- fence + gate (gate opening x in [-1.5, 1.5] on the south side)
            var fence = new GameObject("Fence").transform;
            float gx = 1.5f;
            FenceLine(p.fenceSection, fence, new Vector3(-14f, 0f, -10f), new Vector3(-gx - 0.3f, 0f, -10f), m.wood);
            FenceLine(p.fenceSection, fence, new Vector3(gx + 0.3f, 0f, -10f), new Vector3(14f, 0f, -10f), m.wood);
            FenceLine(p.fenceSection, fence, new Vector3(14f, 0f, -10f), new Vector3(14f, 0f, 10f), m.wood);
            FenceLine(p.fenceSection, fence, new Vector3(14f, 0f, 10f), new Vector3(-14f, 0f, 10f), m.wood);
            FenceLine(p.fenceSection, fence, new Vector3(-14f, 0f, 10f), new Vector3(-14f, 0f, -10f), m.wood);
            var gate = BuildGate(m, fence, new Vector3(-gx, 0f, -10f), gx * 2f);
            _ = gate;

            // world bounds so the player can't walk off the map
            var bounds = new GameObject("WorldBounds").transform;
            WallCollider(bounds, new Vector3(0f, 2f, 45f), new Vector3(92f, 4f, 1f));
            WallCollider(bounds, new Vector3(0f, 2f, -45f), new Vector3(92f, 4f, 1f));
            WallCollider(bounds, new Vector3(45f, 2f, 0f), new Vector3(1f, 4f, 92f));
            WallCollider(bounds, new Vector3(-45f, 2f, 0f), new Vector3(1f, 4f, 92f));

            // ---------------- thief route waypoints
            var route = new GameObject("ThiefRoute").transform;
            area.gateOutsidePoint = Empty("GateOutside", route, new Vector3(0f, 0f, -12.5f)).transform;
            area.gateInsidePoint = Empty("GateInside", route, new Vector3(0f, 0f, -8.2f)).transform;
            area.thiefSpawnPoint = Empty("ThiefSpawn", route, new Vector3(-12f, 0f, -26f)).transform;
            area.thiefEscapePoint = Empty("ThiefEscape", route, new Vector3(12f, 0f, -26f)).transform;

            // ---------------- crops (4 x 2 grid = 8 plots)
            var crops = new GameObject("CropPlots").transform;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 4; c++)
                {
                    var plot = (GameObject)PrefabUtility.InstantiatePrefab(p.cropPlot, crops);
                    plot.name = "CropPlot_" + (r * 4 + c + 1);
                    plot.transform.position = new Vector3(-11.5f + c * 2.6f, 0f, 2f + r * 3.0f);
                }

            // ---------------- animals
            var animals = new GameObject("Animals").transform;
            Vector3[] cowPos = { new Vector3(5f, 0f, 3f), new Vector3(9f, 0f, 6f), new Vector3(11f, 0f, 2.5f) };
            for (int i = 0; i < cowPos.Length; i++)
            {
                var cow = (GameObject)PrefabUtility.InstantiatePrefab(p.cow, animals);
                cow.name = "Cow_" + (i + 1);
                cow.transform.position = cowPos[i];
                cow.transform.rotation = Quaternion.Euler(0f, 60f * i + 20f, 0f);
            }
            Vector3[] chPos = { new Vector3(5f, 0f, -4f), new Vector3(8f, 0f, -6f), new Vector3(10f, 0f, -3f), new Vector3(6f, 0f, -7.5f) };
            for (int i = 0; i < chPos.Length; i++)
            {
                var ch = (GameObject)PrefabUtility.InstantiatePrefab(p.chicken, animals);
                ch.name = "Chicken_" + (i + 1);
                ch.transform.position = chPos[i];
                ch.transform.rotation = Quaternion.Euler(0f, 90f * i, 0f);
            }

            // ---------------- player, thief, camera
            var actors = new GameObject("Actors").transform;
            var player = BuildPlayer(m, actors, new Vector3(0f, 0f, -6f));
            BuildThief(m, p, actors, area.thiefSpawnPoint.position);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<CameraFollow>();
            follow.target = player.transform; follow.offset = new Vector3(0f, 13f, -10f);
            camGo.transform.position = player.transform.position + follow.offset;
            camGo.transform.LookAt(player.transform.position + Vector3.up);
            player.GetComponent<PlayerController>().cameraTransform = camGo.transform;
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            BuildPostProcessing();

            // ---------------- UI
            BuildHUD();
            CreateEventSystem();

            EditorSceneManager.SaveScene(scene, GameScenePath);
            report.Add("GameScene saved: " + GameScenePath);
        }

        static void WallCollider(Transform parent, Vector3 pos, Vector3 size)
        {
            var go = Empty("Wall", parent, pos);
            var bc = go.AddComponent<BoxCollider>(); bc.size = size;
        }

        static void FenceLine(GameObject section, Transform parent, Vector3 a, Vector3 b, Material wood)
        {
            var line = new GameObject("FenceLine").transform;
            line.SetParent(parent, false);
            Vector3 d = b - a;
            float len = d.magnitude;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 2.5f - 0.01f));
            float seg = len / n;
            Quaternion rot = Quaternion.FromToRotation(Vector3.right, d.normalized);
            for (int i = 0; i < n; i++)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(section, line);
                s.transform.position = a + d.normalized * (seg * i);
                s.transform.rotation = rot;
                s.transform.localScale = new Vector3(seg / 2.5f, 1f, 1f);
            }
            // end post
            Prim(PrimitiveType.Cube, "EndPost", line, b + Vector3.up * 0.65f, new Vector3(0.2f, 1.3f, 0.2f), wood);
            // single collider for the whole line
            var colGo = new GameObject("Collider");
            colGo.transform.SetParent(line, false);
            colGo.transform.position = (a + b) * 0.5f + Vector3.up * 1.2f;
            colGo.transform.rotation = rot;
            var bc = colGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(len + 0.2f, 2.4f, 0.5f);
            line.gameObject.isStatic = true;
        }

        static void BuildDecor(Mats m, Transform env)
        {
            var decor = new GameObject("Decor").transform;
            decor.SetParent(env, false);

            // Barn (landmark, north of the farm)
            var barn = Empty("Barn", decor, new Vector3(6f, 0f, 16.5f));
            var body = Prim(PrimitiveType.Cube, "Walls", barn.transform, new Vector3(0f, 2.25f, 0f), new Vector3(9f, 4.5f, 6f), m.barnRed, true);
            _ = body;
            Prim(PrimitiveType.Cube, "RoofL", barn.transform, new Vector3(-2.35f, 5.35f, 0f), new Vector3(5.6f, 0.3f, 6.6f), m.roof, false, new Vector3(0f, 0f, 32f));
            Prim(PrimitiveType.Cube, "RoofR", barn.transform, new Vector3(2.35f, 5.35f, 0f), new Vector3(5.6f, 0.3f, 6.6f), m.roof, false, new Vector3(0f, 0f, -32f));
            Prim(PrimitiveType.Cube, "Door", barn.transform, new Vector3(0f, 1.6f, -3.02f), new Vector3(3f, 3.2f, 0.05f), m.darkWood);
            Prim(PrimitiveType.Cube, "DoorX1", barn.transform, new Vector3(0f, 1.6f, -3.06f), new Vector3(3.9f, 0.18f, 0.04f), m.white, false, new Vector3(0f, 0f, 46f));
            Prim(PrimitiveType.Cube, "DoorX2", barn.transform, new Vector3(0f, 1.6f, -3.06f), new Vector3(3.9f, 0.18f, 0.04f), m.white, false, new Vector3(0f, 0f, -46f));
            Prim(PrimitiveType.Cube, "Trim", barn.transform, new Vector3(0f, 3.25f, -3.04f), new Vector3(3.2f, 0.18f, 0.04f), m.white);
            // Silo
            var silo = Empty("Silo", decor, new Vector3(13f, 0f, 16f));
            Prim(PrimitiveType.Cylinder, "Tower", silo.transform, new Vector3(0f, 3.5f, 0f), new Vector3(3f, 3.5f, 3f), m.stone, true);
            Prim(PrimitiveType.Sphere, "Dome", silo.transform, new Vector3(0f, 7f, 0f), new Vector3(3.05f, 2f, 3.05f), m.roof);

            // Hay bales and a water trough (inside, near the cows, out of the walk zone)
            Prim(PrimitiveType.Cylinder, "HayBale1", decor, new Vector3(12.8f, 0.5f, 9f), new Vector3(1f, 0.6f, 1f), m.hay, true, new Vector3(0f, 0f, 90f));
            Prim(PrimitiveType.Cylinder, "HayBale2", decor, new Vector3(11.5f, 0.5f, 9.1f), new Vector3(1f, 0.6f, 1f), m.hay, true, new Vector3(0f, 0f, 90f));
            Prim(PrimitiveType.Cylinder, "HayBale3", decor, new Vector3(12.2f, 1.3f, 9.05f), new Vector3(1f, 0.6f, 1f), m.hay, true, new Vector3(0f, 0f, 90f));
            var trough = Empty("WaterTrough", decor, new Vector3(13.2f, 0f, 4.5f));
            Prim(PrimitiveType.Cube, "Box", trough.transform, new Vector3(0f, 0.3f, 0f), new Vector3(0.9f, 0.6f, 2.4f), m.darkWood, true);
            Prim(PrimitiveType.Cube, "Water", trough.transform, new Vector3(0f, 0.58f, 0f), new Vector3(0.75f, 0.05f, 2.25f), m.water);

            // Pond outside
            Prim(PrimitiveType.Cylinder, "Pond", decor, new Vector3(-24f, 0.02f, -6f), new Vector3(9f, 0.02f, 6f), m.water);

            // Signpost by the gate
            var sign = Empty("Sign", decor, new Vector3(-3.2f, 0f, -11.2f));
            Prim(PrimitiveType.Cube, "Pole", sign.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.12f, 1.6f, 0.12f), m.darkWood);
            Prim(PrimitiveType.Cube, "Board", sign.transform, new Vector3(0f, 1.5f, 0f), new Vector3(1.6f, 0.6f, 0.08f), m.gateWood);
            if (uiFont != null)
            {
                var label = Empty("SignText", sign.transform, new Vector3(0f, 1.5f, -0.05f));
                var tm = label.AddComponent<TextMesh>();
                tm.text = "HAPPY FARM"; tm.font = uiFont; tm.fontSize = 64; tm.characterSize = 0.035f;
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
                tm.color = new Color(0.35f, 0.15f, 0.02f);
                label.GetComponent<MeshRenderer>().sharedMaterial = uiFont.material;
            }

            // Trees around the farm
            var rnd = new System.Random(7);
            var trees = new GameObject("Trees").transform; trees.SetParent(decor, false);
            for (int i = 0; i < 26; i++)
            {
                float ang = i / 26f * Mathf.PI * 2f;
                float rad = 26f + (float)rnd.NextDouble() * 12f;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * rad * 1.2f, 0f, Mathf.Sin(ang) * rad);
                if (Mathf.Abs(pos.x) < 16f && pos.z < -14f && pos.z > -34f) continue; // keep the thief path clear
                if (pos.x > 0f && pos.x < 18f && pos.z > 11f && pos.z < 22f) continue; // barn
                float s = 0.8f + (float)rnd.NextDouble() * 0.6f;
                var t = Empty("Tree" + i, trees, pos);
                t.transform.localScale = Vector3.one * s;
                Prim(PrimitiveType.Cylinder, "Trunk", t.transform, new Vector3(0f, 1.2f, 0f), new Vector3(0.5f, 1.2f, 0.5f), m.trunk, true);
                Prim(PrimitiveType.Sphere, "Crown", t.transform, new Vector3(0f, 3.2f, 0f), new Vector3(2.8f, 2.6f, 2.8f), i % 2 == 0 ? m.foliage : m.foliage2);
                Prim(PrimitiveType.Sphere, "Crown2", t.transform, new Vector3(0.5f, 4.2f, 0.2f), new Vector3(1.8f, 1.7f, 1.8f), i % 2 == 0 ? m.foliage2 : m.foliage);
            }
        }

        static void BuildPostProcessing()
        {
            string path = SettingsDir + "/HappyFarmVolumeProfile.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.7f); bloom.threshold.Override(1.0f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.22f);
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>(true); ca.saturation.Override(12f); ca.contrast.Override(8f);
            foreach (var c in profile.components) { c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, profile); }
            EditorUtility.SetDirty(profile);
            var go = new GameObject("Global Volume");
            var v = go.AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = profile;
        }

        // ================================================================== UI helpers

        static void CreateEventSystem()
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        static Canvas CreateCanvas(string name, int order)
        {
            var go = new GameObject(name);
            go.layer = LayerMask.NameToLayer("UI");
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        static RectTransform UIRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static RectTransform Stretch(string name, Transform parent)
        {
            var rt = UIRect(name, parent, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Image Img(RectTransform rt, Color c, Sprite sprite = null, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = raycast;
            if (sprite != null) { img.sprite = sprite; img.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple; }
            return img;
        }

        static Image Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color c)
        {
            var img = Img(UIRect(name, parent, anchor, pivot, pos, size), c, roundSprite);
            var sh = img.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.35f); sh.effectDistance = new Vector2(4f, -4f);
            return img;
        }

        static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 rectSize, bool bold = false, bool outline = true)
        {
            var rt = UIRect(name, parent, anchor, pivot, pos, rectSize);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = uiFont; t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (outline) { var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, 0.65f); o.effectDistance = new Vector2(2f, -2f); }
            return t;
        }

        static Text FillLabel(string name, Transform parent, string text, int size, Color color, TextAnchor align, bool bold = false, Vector2? padding = null)
        {
            var t = Label(name, parent, text, size, color, align, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, bold);
            var rt = t.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            Vector2 pad = padding ?? new Vector2(16f, 8f);
            rt.offsetMin = pad; rt.offsetMax = -pad;
            return t;
        }

        static Button MakeButton(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color color, UnityAction action, int fontSize = 40)
        {
            var rt = UIRect(name, parent, anchor, new Vector2(0.5f, 0.5f), pos, size);
            var img = Img(rt, color, roundSprite, true);
            var sh = rt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.4f); sh.effectDistance = new Vector2(0f, -6f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white; cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f; cb.colorMultiplier = 1.2f;
            btn.colors = cb;
            FillLabel("Text", rt, label, fontSize, Color.white, TextAnchor.MiddleCenter, true);
            if (action != null) UnityEventTools.AddPersistentListener(btn.onClick, action);
            return btn;
        }

        static GameObject FullScreenPanel(string name, Transform parent, Color dim)
        {
            var rt = Stretch(name, parent);
            Img(rt, dim, null, true); // blocks clicks to the game behind
            return rt.gameObject;
        }

        // ================================================================== MAIN MENU

        static void BuildMainMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.45f, 0.75f, 0.95f);
            camGo.AddComponent<AudioListener>();

            var canvas = CreateCanvas("MainMenuCanvas", 0);
            var root = canvas.transform;
            var menu = canvas.gameObject.AddComponent<MainMenuUI>();

            // ---- illustrated background: sky, sun, clouds, rolling hills, fence
            var bg = Stretch("Background", root);
            Img(bg, new Color(0.47f, 0.78f, 0.97f));
            var skyLow = UIRect("SkyGlow", bg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(2400f, 900f));
            Img(skyLow, new Color(1f, 0.93f, 0.7f, 0.35f), circleSprite);
            var sunRt = UIRect("Sun", bg, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-260f, -200f), new Vector2(230f, 230f));
            Img(sunRt, new Color(1f, 0.86f, 0.25f), circleSprite);
            var sunGlow = UIRect("SunGlow", sunRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 380f));
            Img(sunGlow, new Color(1f, 0.9f, 0.4f, 0.25f), circleSprite); sunGlow.SetAsFirstSibling();
            var decor = new List<RectTransform>();
            Vector2[] clouds = { new Vector2(260f, -170f), new Vector2(760f, -110f), new Vector2(1250f, -240f), new Vector2(1600f, -380f) };
            foreach (var c in clouds)
            {
                var cl = UIRect("Cloud", bg, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), c, new Vector2(260f, 90f));
                Img(UIRect("Puff1", cl, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-70f, -5f), new Vector2(140f, 90f)), Color.white, circleSprite);
                Img(UIRect("Puff2", cl, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(10f, 15f), new Vector2(150f, 120f)), Color.white, circleSprite);
                Img(UIRect("Puff3", cl, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(85f, -8f), new Vector2(130f, 85f)), Color.white, circleSprite);
                decor.Add(cl);
            }
            Img(UIRect("HillBack", bg, new Vector2(0.25f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1700f, 700f)), new Color(0.42f, 0.72f, 0.3f), circleSprite);
            Img(UIRect("HillBack2", bg, new Vector2(0.85f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1600f, 640f)), new Color(0.38f, 0.68f, 0.28f), circleSprite);
            Img(UIRect("HillFront", bg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(2800f, 620f)), new Color(0.33f, 0.62f, 0.22f), circleSprite);
            // little barn on the hill
            var roof = UIRect("BarnRoof", bg, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(330f, 410f), new Vector2(170f, 170f));
            Img(roof, new Color(0.35f, 0.22f, 0.18f)); roof.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var barn = UIRect("Barn", bg, new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(330f, 250f), new Vector2(220f, 160f));
            Img(barn, new Color(0.75f, 0.17f, 0.13f));
            Img(UIRect("Door", barn, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(80f, 100f)), new Color(0.98f, 0.95f, 0.88f));
            // fence along the bottom
            var fence = UIRect("Fence", bg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(2000f, 120f));
            Img(UIRect("Rail1", fence, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 45f), new Vector2(2000f, 16f)), new Color(0.55f, 0.32f, 0.12f));
            Img(UIRect("Rail2", fence, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(2000f, 16f)), new Color(0.55f, 0.32f, 0.12f));
            for (int i = 0; i < 18; i++)
                Img(UIRect("Post", fence, new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(30f + i * 115f, 0f), new Vector2(22f, 120f)), new Color(0.48f, 0.27f, 0.1f));

            // ---- title
            var title = UIRect("Title", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(1200f, 240f));
            var tShadow = Label("TitleShadow", title, "HAPPY FARM", 150, new Color(0.35f, 0.18f, 0.05f, 0.85f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, -8f), new Vector2(1200f, 200f), true, false);
            _ = tShadow;
            var tMain = Label("TitleText", title, "HAPPY FARM", 150, new Color(1f, 0.85f, 0.2f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 200f), true);
            var o2 = tMain.gameObject.GetComponent<Outline>(); o2.effectColor = new Color(0.55f, 0.25f, 0.05f); o2.effectDistance = new Vector2(5f, -5f);
            Label("Subtitle", title, "Grow crops  -  Milk cows  -  Collect eggs  -  Stop the night thief!", 34, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1400f, 60f), true);
            menu.titleRoot = title;
            menu.floatingDecor = decor.ToArray();

            // ---- buttons card
            var card = Panel("ButtonsCard", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(560f, 440f), new Color(0.5f, 0.3f, 0.13f, 0.92f));
            MakeButton("PlayButton", card.transform, "PLAY", new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(440f, 100f), new Color(0.3f, 0.72f, 0.25f), menu.Play, 48);
            MakeButton("HowToPlayButton", card.transform, "HOW TO PLAY", new Vector2(0.5f, 1f), new Vector2(0f, -215f), new Vector2(440f, 100f), new Color(0.95f, 0.6f, 0.12f), menu.ToggleHowToPlay, 40);
            MakeButton("QuitButton", card.transform, "QUIT", new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(440f, 100f), new Color(0.85f, 0.25f, 0.2f), menu.Quit, 40);

            Label("Footer", root, "University Assignment  -  Made with Unity " + Application.unityVersion + "  -  Press PLAY to start", 22, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(1600f, 40f));

            // ---- How to play overlay
            var how = FullScreenPanel("HowToPlayPanel", root, new Color(0f, 0f, 0f, 0.6f));
            var hc = Panel("Card", how.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 880f), new Color(0.99f, 0.95f, 0.84f));
            Label("Title", hc.transform, "HOW TO PLAY", 64, new Color(0.45f, 0.25f, 0.05f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -25f), new Vector2(1200f, 90f), true, false);
            string controls =
                "<b><color=#2E7D32>CONTROLS</color></b>\n" +
                "<b>WASD / Arrows</b>  -  Move\n" +
                "<b>E</b>  -  Take tools, farm (dig/plant, water, harvest), open/close the gate, milk cows, collect eggs\n" +
                "<b>G</b>  -  Return the held tool to the Tool Rack\n" +
                "<b>F</b>  -  Near the Fox: shout " + HappyFarm.ArabicText.Fix("\"سنكر لا تسرق!\"") + " (\"Swiper, no swiping!\") to chase it out\n" +
                "<b>Q</b>  -  Eat & heal (+25 HP, +35 after Level 2)\n" +
                "<b>Esc</b>  -  Pause menu\n" +
                "<b>N</b>  -  Toggle Day / Night (testing)";
            string goals =
                "<b><color=#C62828>OBJECTIVE</color></b>\n" +
                "Complete the quests of all <b>3 levels</b>:\n" +
                "  1. Beginner Farmer\n  2. Farm Guardian\n  3. Master Farmer\n\n" +
                "<b>Tools:</b> Hoe = dig & plant, Watering Bucket = 2x growth, Sickle = harvest.\n\n" +
                "At <b>night</b> the Fox raids the farm. <b>Close the gate</b> to slow it down, then shout at it with <b>F</b>!\n\n" +
                "<b>You lose</b> if your HP reaches 0 or the Fox escapes with <b>5</b> stolen items.";
            var left = Label("Controls", hc.transform, controls, 27, new Color(0.2f, 0.15f, 0.1f), TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -130f), new Vector2(680f, 600f), false, false);
            left.lineSpacing = 1.1f;
            var right = Label("Objective", hc.transform, goals, 27, new Color(0.2f, 0.15f, 0.1f), TextAnchor.UpperLeft, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -130f), new Vector2(680f, 600f), false, false);
            right.lineSpacing = 1.05f;
            MakeButton("CloseButton", hc.transform, "GOT IT!", new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(360f, 90f), new Color(0.3f, 0.72f, 0.25f), menu.ToggleHowToPlay, 38);
            menu.howToPlayPanel = how;
            how.SetActive(false);

            CreateEventSystem();
            EditorSceneManager.SaveScene(scene, MainMenuPath);
            report.Add("MainMenu saved: " + MainMenuPath);
        }

        // ================================================================== HUD

        static void BuildHUD()
        {
            var canvas = CreateCanvas("HUDCanvas", 10);
            var root = canvas.transform;
            var hud = canvas.gameObject.AddComponent<HUDController>();
            Color card = new Color(0.08f, 0.06f, 0.04f, 0.62f);
            Color gold = new Color(1f, 0.85f, 0.3f);

            // overlays (behind everything)
            hud.nightOverlay = Img(Stretch("NightOverlay", root), new Color(0.05f, 0.08f, 0.25f, 0f));
            hud.healOverlay = Img(Stretch("HealOverlay", root), new Color(0.2f, 1f, 0.3f, 0f));
            hud.damageOverlay = Img(Stretch("DamageOverlay", root), new Color(1f, 0f, 0f, 0f));

            // ---- top-left: level, HP, inventory
            var tl = Panel("StatusPanel", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(560f, 236f), card);
            hud.levelText = Label("LevelText", tl.transform, "LEVEL 1", 28, gold, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(520f, 44f), true);
            var hpBg = UIRect("HPBar", tl.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -66f), new Vector2(512f, 42f));
            Img(hpBg, new Color(0.15f, 0.05f, 0.05f, 0.9f), roundSprite);
            var fillRt = UIRect("Fill", hpBg, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one; fillRt.offsetMin = new Vector2(4f, 4f); fillRt.offsetMax = new Vector2(-4f, -4f);
            // fill uses an inner container so anchorMax.x can scale it 0..1
            var fillInner = UIRect("FillInner", fillRt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            fillInner.anchorMin = Vector2.zero; fillInner.anchorMax = Vector2.one; fillInner.offsetMin = fillInner.offsetMax = Vector2.zero;
            hud.hpFillImage = Img(fillInner, new Color(0.3f, 0.85f, 0.35f), roundSprite);
            hud.hpFill = fillInner;
            hud.hpText = FillLabel("HPText", hpBg, "HP 100 / 100", 26, Color.white, TextAnchor.MiddleCenter, true);
            hud.inventoryText = Label("InventoryText", tl.transform, "Crops: 0   Eggs: 0   Milk: 0", 27, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -124f), new Vector2(520f, 40f), true);
            hud.toolText = Label("ToolText", tl.transform, "Tool: none", 24, new Color(0.75f, 0.95f, 1f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -160f), new Vector2(520f, 36f), true);
            Label("EatHint", tl.transform, "[Q] Eat  (Crops > Eggs > Milk)", 20, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -198f), new Vector2(520f, 30f));

            // ---- top-right: quests
            var tr = Panel("QuestPanel", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(460f, 250f), card);
            Label("QuestHeader", tr.transform, "QUESTS", 30, gold, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(420f, 44f), true);
            hud.questText = Label("QuestText", tr.transform, "[  ] Harvest Crops: 0/3", 27, Color.white, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -64f), new Vector2(420f, 180f), false);
            hud.questText.lineSpacing = 1.2f;

            // ---- top-centre: day/night + stolen + thief
            var tc = Panel("TimePanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(620f, 110f), card);
            hud.dayIcon = Img(UIRect("DayIcon", tc.transform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(50f, 18f), new Vector2(46f, 46f)), new Color(1f, 0.85f, 0.25f), circleSprite);
            hud.dayText = Label("DayText", tc.transform, "DAY 1", 28, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -10f), new Vector2(520f, 50f), true);
            hud.stolenText = Label("StolenText", tc.transform, "Stolen: 0/5", 26, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(90f, 8f), new Vector2(520f, 44f), true);
            hud.thiefText = Label("ThiefText", root, "", 26, new Color(1f, 0.55f, 0.45f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(1000f, 40f), true);

            // ---- alerts
            hud.alertText = Label("AlertText", root, "", 44, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1500f, 70f), true);
            var gb = UIRect("GateBreakBar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(560f, 34f));
            Img(gb, new Color(0.1f, 0.05f, 0.05f, 0.85f), roundSprite);
            var gbFill = UIRect("Fill", gb, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            gbFill.anchorMin = Vector2.zero; gbFill.anchorMax = new Vector2(0f, 1f); gbFill.offsetMin = new Vector2(3f, 3f); gbFill.offsetMax = new Vector2(-3f, -3f);
            Img(gbFill, new Color(1f, 0.35f, 0.15f), roundSprite);
            FillLabel("Label", gb, "GATE BEING FORCED", 20, Color.white, TextAnchor.MiddleCenter, true, new Vector2(4f, 0f));
            hud.gateBarRoot = gb.gameObject; hud.gateBarFill = gbFill;

            // ---- level-up banner
            var banner = Panel("LevelUpBanner", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1100f, 260f), new Color(0.12f, 0.3f, 0.1f, 0.88f));
            hud.bannerTitle = Label("Title", banner.transform, "LEVEL UP!", 96, gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1000f, 130f), true);
            hud.bannerSubtitle = Label("Subtitle", banner.transform, "", 30, Color.white, TextAnchor.UpperCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1040f, 100f), true);
            hud.bannerRoot = banner.gameObject;

            // ---- prompt + toast
            var prompt = Panel("PromptPanel", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(820f, 74f), new Color(0.05f, 0.05f, 0.05f, 0.72f));
            hud.promptText = FillLabel("PromptText", prompt.transform, "Press [E] to Interact", 32, Color.white, TextAnchor.MiddleCenter, true);
            hud.promptPanel = prompt.gameObject;
            hud.toastText = Label("ToastText", root, "", 32, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 290f), new Vector2(1200f, 50f), true);

            // ---- shout prompt (fox within 12 m) + shout banner
            var shoutPrompt = Panel("ShoutPromptPanel", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 196f), new Vector2(820f, 70f), new Color(0.55f, 0.12f, 0.05f, 0.85f));
            hud.shoutPromptText = FillLabel("ShoutPromptText", shoutPrompt.transform, "Press [F] to shout", 32, new Color(1f, 0.95f, 0.6f), TextAnchor.MiddleCenter, true);
            hud.shoutPromptPanel = shoutPrompt.gameObject;
            var shout = Panel("ShoutBanner", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1200f, 250f), new Color(0.75f, 0.15f, 0.08f, 0.9f));
            hud.shoutBannerText = Label("ShoutText", shout.transform, "", 96, new Color(1f, 0.92f, 0.3f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(1150f, 150f), true);
            var so = hud.shoutBannerText.GetComponent<Outline>(); so.effectColor = new Color(0.3f, 0.05f, 0f); so.effectDistance = new Vector2(4f, -4f);
            hud.shoutBannerSubText = Label("ShoutSubText", shout.transform, "", 40, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(1150f, 60f), true);
            hud.shoutBannerRoot = shout.gameObject;

            Label("ControlsHint", root, "WASD Move   E Use/Take   G Return Tool   F Shout at Fox   Q Eat   Esc Pause   N Day/Night", 21, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 16f), new Vector2(1300f, 36f));

            // ---- pause
            var pause = FullScreenPanel("PausePanel", root, new Color(0f, 0f, 0f, 0.6f));
            var pc = Panel("Card", pause.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 560f), new Color(0.99f, 0.95f, 0.84f));
            Label("Title", pc.transform, "PAUSED", 72, new Color(0.45f, 0.25f, 0.05f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(560f, 100f), true, false);
            MakeButton("ResumeButton", pc.transform, "RESUME", new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(420f, 90f), new Color(0.3f, 0.72f, 0.25f), hud.OnResumeButton);
            MakeButton("RestartButton", pc.transform, "RESTART", new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(420f, 90f), new Color(0.95f, 0.6f, 0.12f), hud.OnRestartButton);
            MakeButton("MainMenuButton", pc.transform, "MAIN MENU", new Vector2(0.5f, 1f), new Vector2(0f, -420f), new Vector2(420f, 90f), new Color(0.85f, 0.25f, 0.2f), hud.OnMainMenuButton);
            hud.pausePanel = pause;

            // ---- victory
            var vic = FullScreenPanel("VictoryPanel", root, new Color(0.05f, 0.15f, 0.02f, 0.7f));
            var vc = Panel("Card", vic.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 760f), new Color(0.99f, 0.95f, 0.84f));
            Label("Title", vc.transform, "VICTORY!", 110, new Color(0.25f, 0.6f, 0.15f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(900f, 140f), true, false);
            Label("Subtitle", vc.transform, "You are a true MASTER FARMER!", 38, new Color(0.45f, 0.25f, 0.05f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(900f, 60f), true, false);
            hud.victoryStats = Label("Stats", vc.transform, "", 30, new Color(0.2f, 0.15f, 0.1f), TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(860f, 300f), false, false);
            MakeButton("PlayAgainButton", vc.transform, "PLAY AGAIN", new Vector2(0.5f, 0f), new Vector2(-220f, 90f), new Vector2(380f, 90f), new Color(0.3f, 0.72f, 0.25f), hud.OnRestartButton);
            MakeButton("MainMenuButton", vc.transform, "MAIN MENU", new Vector2(0.5f, 0f), new Vector2(220f, 90f), new Vector2(380f, 90f), new Color(0.85f, 0.25f, 0.2f), hud.OnMainMenuButton);
            hud.victoryPanel = vic;

            // ---- game over
            var go = FullScreenPanel("GameOverPanel", root, new Color(0.2f, 0f, 0f, 0.7f));
            var gc = Panel("Card", go.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 760f), new Color(0.99f, 0.95f, 0.84f));
            Label("Title", gc.transform, "GAME OVER", 110, new Color(0.8f, 0.15f, 0.1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(900f, 140f), true, false);
            hud.gameOverReason = Label("Reason", gc.transform, "", 34, new Color(0.7f, 0.1f, 0.05f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(900f, 90f), true, false);
            hud.gameOverStats = Label("Stats", gc.transform, "", 30, new Color(0.2f, 0.15f, 0.1f), TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(860f, 280f), false, false);
            MakeButton("RetryButton", gc.transform, "RETRY", new Vector2(0.5f, 0f), new Vector2(-220f, 90f), new Vector2(380f, 90f), new Color(0.95f, 0.6f, 0.12f), hud.OnRestartButton);
            MakeButton("MainMenuButton", gc.transform, "MAIN MENU", new Vector2(0.5f, 0f), new Vector2(220f, 90f), new Vector2(380f, 90f), new Color(0.85f, 0.25f, 0.2f), hud.OnMainMenuButton);
            hud.gameOverPanel = go;

            pause.SetActive(false); vic.SetActive(false); go.SetActive(false);
            banner.gameObject.SetActive(false); gb.gameObject.SetActive(false); prompt.gameObject.SetActive(false);
            shout.gameObject.SetActive(false); shoutPrompt.gameObject.SetActive(false);
        }

        // ================================================================== verification helper

        /// <summary>Renders both scenes to PNGs in the project's Screenshots folder (used to check the build).</summary>
        [MenuItem("Tools/Happy Farm/Capture Preview Screenshots", priority = 20)]
        public static void CaptureScreenshots()
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
            Directory.CreateDirectory(dir);
            Capture(MainMenuPath, Path.Combine(dir, "MainMenu.png"), null, null);
            Capture(GameScenePath, Path.Combine(dir, "Game_Follow.png"), null, null);
            Capture(GameScenePath, Path.Combine(dir, "Game_Overview.png"), new Vector3(0f, 34f, -30f), new Vector3(0f, 0f, 0f));
            Capture(GameScenePath, Path.Combine(dir, "Game_Animals.png"), new Vector3(8f, 5f, -4f), new Vector3(8f, 0.8f, 4f));
            Capture(GameScenePath, Path.Combine(dir, "Game_Gate.png"), new Vector3(0f, 4f, -17f), new Vector3(0f, 1f, -9f));
            Capture(GameScenePath, Path.Combine(dir, "Game_FollowNoUI.png"), new Vector3(0f, 13f, -16f), new Vector3(0f, 1f, -6f));
            Capture(GameScenePath, Path.Combine(dir, "Game_Thief.png"), new Vector3(2.5f, 2.2f, -10.5f), new Vector3(0f, 0.9f, -14f));
            Debug.Log("[Happy Farm] Screenshots written to " + dir);
        }

        public static void CaptureFromCommandLine()
        {
            try { CaptureScreenshots(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void Capture(string scenePath, string file, Vector3? camPos, Vector3? lookAt)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Camera cam = null;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                var c = root.GetComponentInChildren<Camera>();
                if (c != null) { cam = c; break; }
            }
            if (cam == null) return;
            if (camPos.HasValue) { cam.transform.position = camPos.Value; cam.transform.LookAt(lookAt.Value); }
            if (file.EndsWith("Game_Thief.png"))
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<ThiefAI>(true))
                    {
                        t.transform.position = new Vector3(0f, 0f, -14f);
                        t.transform.rotation = Quaternion.Euler(0f, 0f, 0f); // facing +Z (towards the gate)
                        if (t.visualRoot != null) t.visualRoot.SetActive(true);
                        if (t.lootVisual != null) t.lootVisual.SetActive(true);
                    }
            }
            // show the UI in the capture
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var cv in root.GetComponentsInChildren<Canvas>())
                {
                    if (camPos.HasValue) { cv.enabled = false; continue; }
                    cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = cam; cv.planeDistance = 1f;
                }
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new UnityEngine.Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single); // discard changes
        }
    }
}
