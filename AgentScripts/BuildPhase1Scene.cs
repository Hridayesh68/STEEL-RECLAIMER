using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Echoes;
using StarterAssets;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Echoes.Builder
{
    public static class BuildPhase1Scene
    {
        private const string EchoesRoot = "Assets/Echoes";
        private const string ScenePath = "Assets/Echoes/Scenes/Phase1_Wasteland_Opening.unity";
        private const string TerrainDataPath = "Assets/Echoes/Terrain/Phase1_Wasteland_Terrain.asset";
        private const string ControllerPath = "Assets/Echoes/Characters/FemaleRobot/FemaleRobot_Locomotion.controller";
        private const string IdleAnimPath = "Assets/Echoes/Characters/FemaleRobot/FemaleRobot_Idle.anim";

        public static void Run()
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
                throw new Exception("Could not find 'Universal Render Pipeline/Lit' shader.");

            EnsureDir("Assets/Echoes/Terrain/Layers");
            EnsureDir("Assets/Echoes/Scenes");

            // 1. Mark terrain normal maps & extract/upgrade FBX textures + URP materials
            MarkNormalMaps("Assets/Echoes/Terrain/Textures");
            UpgradeAllEchoesFbxs(urpLit);

            // 2. Configure FemaleRobot FBX animations & build locomotion controller
            var robotFbxPath = "Assets/Echoes/Characters/FemaleRobot/female_robot_unity.fbx";
            var animCtrl = BuildFemaleRobotController(robotFbxPath);

            // 3. Create fresh scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Phase1_Wasteland_Opening";

            // 4. Create fixed hand-crafted 3-biome terrain
            var terrain = BuildThreeBiomeTerrain();

            // 5. Place underground spaceship + walkable bunker + pods inside + ramp
            var bunkerRoot = BuildBiome1SpaceshipAndBunker(terrain, urpLit, out var playerSpawnPos, out var playerSpawnRot);

            // 6. Place hand-crafted landmarks, Vendor Camp, Boss markers & Swamp walkways
            BuildHandCraftedLandmarks(terrain, urpLit);

            // 7. Deterministic procedural scatter (rocks, dead trees, desert scrub)
            BuildProceduralScatter(terrain);

            // 8. Spawn FemaleRobot with Starter Assets Third-Person Cinemachine controller
            var player = SetupFemaleRobotPlayer(robotFbxPath, animCtrl, playerSpawnPos, playerSpawnRot);

            // 9. Environment lighting, fog, post-processing
            SetupAtmosphereAndPostProcessing();

            // 10. Save scene & register in Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Echoes] Built '{ScenePath}' successfully. Player at {player.transform.position}, Bunker at {bunkerRoot.transform.position}");
        }

        private static void EnsureDir(string assetDir)
        {
            if (!AssetDatabase.IsValidFolder(assetDir))
            {
                Directory.CreateDirectory(assetDir);
                AssetDatabase.Refresh();
            }
        }

        private static void MarkNormalMaps(string dir)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var file in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta")) continue;
                var lower = Path.GetFileName(file).ToLowerInvariant();
                if (!(lower.Contains("nor") || lower.Contains("normal"))) continue;
                var path = file.Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
            }
        }

        private static void UpgradeAllEchoesFbxs(Shader urpLit)
        {
            var fbxPaths = AssetDatabase.FindAssets("t:Model", new[] { EchoesRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                .ToList();

            // Pass 1: Extract embedded textures for all FBXs, then Refresh ONCE + mark normal maps.
            foreach (var path in fbxPaths)
            {
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) continue;
                var parentDir = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? EchoesRoot;
                var texDir = parentDir + "/Textures";
                EnsureDir(texDir);
                try { mi.ExtractTextures(texDir); }
                catch (Exception e) { Debug.LogWarning($"[Echoes] ExtractTextures skipped for {path}: {e.Message}"); }
            }
            AssetDatabase.Refresh();
            MarkNormalMaps(EchoesRoot);

            // Pass 2: Extract embedded materials across all FBXs, then Refresh ONCE.
            var modifiedFbxs = new List<string>();
            foreach (var path in fbxPaths)
            {
                var parentDir = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? EchoesRoot;
                var matDir = parentDir + "/Materials";
                EnsureDir(matDir);
                bool extractedAny = false;
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (obj is Material mat && !AssetDatabase.IsMainAsset(mat))
                    {
                        var safeName = SanitizeFileName(mat.name);
                        var matPath = $"{matDir}/{safeName}.mat";
                        if (!File.Exists(matPath))
                        {
                            if (string.IsNullOrEmpty(AssetDatabase.ExtractAsset(mat, matPath)))
                                extractedAny = true;
                        }
                    }
                }
                if (extractedAny)
                {
                    AssetDatabase.WriteImportSettingsIfDirty(path);
                    modifiedFbxs.Add(path);
                }
            }
            if (modifiedFbxs.Count > 0)
            {
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (var p in modifiedFbxs)
                        AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                }
                finally { AssetDatabase.StopAssetEditing(); }
                AssetDatabase.Refresh();
            }

            // Pass 3: Upgrade every extracted .mat under Assets/Echoes to URP Lit once.
            foreach (var matFile in Directory.GetFiles(EchoesRoot, "*.mat", SearchOption.AllDirectories))
            {
                var mp = matFile.Replace('\\', '/');
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (m == null) continue;
                var texDir = (Path.GetDirectoryName(mp)?.Replace('\\', '/') ?? EchoesRoot) + "/../Textures";
                UpgradeMaterialToUrp(m, urpLit, texDir);
            }
            AssetDatabase.SaveAssets();
        }

        private static string SanitizeFileName(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Trim();
        }

        private static void UpgradeMaterialToUrp(Material mat, Shader urpLit, string texDir)
        {
            var baseTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            if (baseTex == null && mat.HasProperty("_MainTex")) baseTex = mat.GetTexture("_MainTex");
            var bumpTex = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
            var metalTex = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
            var emitTex = mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap") : null;
            var baseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                            (mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white);
            var emitColor = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;

            // Lower-case name heuristics
            var nm = mat.name.ToLowerInvariant();
            if (mat.shader != urpLit)
                mat.shader = urpLit;

            if (nm.Contains("glass"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
                mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetColor("_BaseColor", new Color(0.55f, 0.78f, 0.86f, 0.36f));
                mat.SetFloat("_Smoothness", 0.82f);
                mat.SetFloat("_Metallic", 0.05f);
                EditorUtility.SetDirty(mat);
                return;
            }

            if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
            if (bumpTex != null)
            {
                mat.SetTexture("_BumpMap", bumpTex);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.0f);
            }
            if (metalTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", metalTex);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            // Preserve emissive materials (amber sconces / cyan portholes)
            if (nm.Contains("amber") && (nm.Contains("light") || nm.Contains("emit")))
            {
                var c = new Color(1.0f, 0.52f, 0.16f, 1.0f);
                mat.SetColor("_BaseColor", c);
                mat.SetColor("_EmissionColor", c * 3.5f);
                mat.EnableKeyword("_EMISSION");
                mat.SetFloat("_Smoothness", 0.55f);
            }
            else if (nm.Contains("cyan") || nm.Contains("porthole"))
            {
                var c = new Color(0.35f, 0.85f, 1.0f, 1.0f);
                mat.SetColor("_BaseColor", c);
                mat.SetColor("_EmissionColor", c * 3.5f);
                mat.EnableKeyword("_EMISSION");
                mat.SetFloat("_Smoothness", 0.65f);
            }
            else
            {
                // Avoid blinding white defaults if no texture existed
                if (baseTex == null && baseColor.r > 0.9f && baseColor.g > 0.9f && baseColor.b > 0.9f)
                    baseColor = new Color(0.28f, 0.27f, 0.25f, 1f);
                mat.SetColor("_BaseColor", baseColor);
                mat.SetFloat("_Smoothness", nm.Contains("metal") || nm.Contains("gunmetal") || nm.Contains("steel") ? 0.38f : 0.24f);
                if (emitTex != null || emitColor.maxColorComponent > 0.05f)
                {
                    if (emitTex != null) mat.SetTexture("_EmissionMap", emitTex);
                    mat.SetColor("_EmissionColor", emitColor);
                    mat.EnableKeyword("_EMISSION");
                }
            }
            EditorUtility.SetDirty(mat);
        }

        private static AnimatorController BuildFemaleRobotController(string robotFbxPath)
        {
            var mi = AssetImporter.GetAtPath(robotFbxPath) as ModelImporter;
            if (mi != null)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.importAnimation = true;
                var defaults = mi.defaultClipAnimations;
                if (defaults != null && defaults.Length > 0)
                {
                    var clips = new ModelImporterClipAnimation[defaults.Length];
                    for (int i = 0; i < defaults.Length; i++)
                    {
                        var c = defaults[i];
                        var ln = c.name.ToLowerInvariant();
                        if (ln.Contains("walk") || ln.Contains("run") || ln.Contains("hold") || ln.Contains("idle") || ln.Contains("fire"))
                            c.loopTime = true;
                        clips[i] = c;
                    }
                    mi.clipAnimations = clips;
                }
                mi.SaveAndReimport();
            }

            // Collect embedded clips
            AnimationClip walkClip = null, runClip = null, idleClip = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(robotFbxPath))
            {
                if (obj is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                {
                    var ln = ac.name.ToLowerInvariant();
                    Debug.Log($"[Echoes] FemaleRobot clip found: {ac.name} ({ac.length:F2}s, loop={ac.isLooping})");
                    if (ln.Contains("walk") && !ln.Contains("gun")) walkClip = ac;
                    else if (ln.Contains("run")) runClip = ac;
                    else if (ln.Contains("idle")) idleClip = ac;
                }
            }

            // Fallback Idle breathing clip if FBX lacks Idle
            if (idleClip == null)
            {
                idleClip = new AnimationClip { name = "FemaleRobot_Idle" };
                var settings = AnimationUtility.GetAnimationClipSettings(idleClip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(idleClip, settings);
                var curve = new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(1.2f, 1.4f),
                    new Keyframe(2.4f, 0f)
                );
                idleClip.SetCurve("FemaleRobot_Rig/Hips/Spine", typeof(Transform), "localEulerAnglesRaw.x", curve);
                if (AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleAnimPath) != null)
                    AssetDatabase.DeleteAsset(IdleAnimPath);
                AssetDatabase.CreateAsset(idleClip, IdleAnimPath);
                idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleAnimPath);
            }
            if (walkClip == null) walkClip = idleClip;
            if (runClip == null) runClip = walkClip;

            // Recreate AnimatorController
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("FreeFall", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("MotionSpeed", AnimatorControllerParameterType.Float);

            var sm = ctrl.layers[0].stateMachine;
            var blendTree = new BlendTree
            {
                name = "Idle Walk Run Blend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(blendTree, ctrl);
            blendTree.AddChild(idleClip, 0.0f);
            blendTree.AddChild(walkClip, 2.0f);
            blendTree.AddChild(runClip, 5.335f);

            var locoState = sm.AddState("Idle Walk Run Blend");
            locoState.motion = blendTree;
            locoState.speedParameter = "MotionSpeed";
            locoState.speedParameterActive = true;
            sm.defaultState = locoState;

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        private static TerrainLayer CreateOrLoadLayer(string assetPath, string diffPath, string normPath, float tileSize)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TerrainLayer>(assetPath);
            if (existing == null)
            {
                existing = new TerrainLayer();
                AssetDatabase.CreateAsset(existing, assetPath);
            }
            existing.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
            existing.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);
            existing.tileSize = new Vector2(tileSize, tileSize);
            existing.metallic = 0.02f;
            existing.smoothness = 0.14f;
            existing.normalScale = 1.0f;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static Terrain BuildThreeBiomeTerrain()
        {
            const int sizeX = 512;
            const int sizeZ = 512;
            const float maxHeight = 90f;
            const int hRes = 513;
            const int aRes = 512;

            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, TerrainDataPath);
            }
            td.heightmapResolution = hRes;
            td.alphamapResolution = aRes;
            td.size = new Vector3(sizeX, maxHeight, sizeZ);

            var layerSand = CreateOrLoadLayer(
                "Assets/Echoes/Terrain/Layers/Layer_DustySand.terrainlayer",
                "Assets/Echoes/Terrain/Textures/brown_mud_dry_Diffuse.jpg",
                "Assets/Echoes/Terrain/Textures/brown_mud_dry_nor_gl.jpg", 18f);
            var layerGravel = CreateOrLoadLayer(
                "Assets/Echoes/Terrain/Layers/Layer_GravelTrail.terrainlayer",
                "Assets/MicroVerse-Extras/Terrain Textures/Textures/Gravel 04/Gravel 04_BaseColor.png",
                "Assets/MicroVerse-Extras/Terrain Textures/Textures/Gravel 04/Gravel 04_Normal.png", 14f);
            var layerCliff = CreateOrLoadLayer(
                "Assets/Echoes/Terrain/Layers/Layer_CanyonCliff.terrainlayer",
                "Assets/Echoes/Terrain/Textures/cliff_side_Diffuse.jpg",
                "Assets/Echoes/Terrain/Textures/cliff_side_nor_gl.jpg", 24f);
            var layerSwamp = CreateOrLoadLayer(
                "Assets/Echoes/Terrain/Layers/Layer_ToxicSwamp.terrainlayer",
                "Assets/Echoes/Terrain/Textures/rock_face_03_Diffuse.jpg",
                "Assets/Echoes/Terrain/Textures/rock_face_03_nor_gl.jpg", 16f);

            td.terrainLayers = new[] { layerSand, layerGravel, layerCliff, layerSwamp };

            // Sculpt fixed hand-crafted heightmap
            var heights = new float[hRes, hRes];
            for (int iz = 0; iz < hRes; iz++)
            {
                float z = (iz / (float)(hRes - 1)) * sizeZ;
                for (int ix = 0; ix < hRes; ix++)
                {
                    float x = (ix / (float)(hRes - 1)) * sizeX;
                    float h = ComputeTerrainHeight(x, z);
                    heights[iz, ix] = Mathf.Clamp01(h / maxHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            // Paint splatmap by biome + slope
            var alphas = new float[aRes, aRes, 4];
            for (int iz = 0; iz < aRes; iz++)
            {
                float nz = iz / (float)(aRes - 1);
                float z = nz * sizeZ;
                for (int ix = 0; ix < aRes; ix++)
                {
                    float nx = ix / (float)(aRes - 1);
                    float x = nx * sizeX;
                    float slope = td.GetSteepness(nx, nz);

                    float wSand = 0.7f, wGravel = 0.0f, wCliff = 0.0f, wSwamp = 0.0f;

                    // Cliff by slope
                    wCliff = Mathf.InverseLerp(18f, 34f, slope);

                    // Trail & arena gravel weights
                    float trailX = CanyonCenterX(z);
                    float distTrail = Mathf.Abs(x - trailX);
                    if (z >= 100f && z <= 350f && distTrail < 14f)
                        wGravel = Mathf.Max(wGravel, Mathf.InverseLerp(14f, 5f, distTrail) * 0.9f);

                    // Boss 1 arena gravel
                    float dB1 = Vector2.Distance(new Vector2(x, z), new Vector2(256f, 145f));
                    if (dB1 < 28f) wGravel = Mathf.Max(wGravel, Mathf.InverseLerp(28f, 18f, dB1));

                    // Nomad camp gravel
                    float dCamp = Vector2.Distance(new Vector2(x, z), new Vector2(232f, 228f));
                    if (dCamp < 20f) wGravel = Mathf.Max(wGravel, Mathf.InverseLerp(20f, 10f, dCamp));

                    // Boss 2 arena gravel
                    float dB2 = Vector2.Distance(new Vector2(x, z), new Vector2(268f, 298f));
                    if (dB2 < 30f) wGravel = Mathf.Max(wGravel, Mathf.InverseLerp(30f, 20f, dB2));

                    // Biome 3 Toxic Swamp basin
                    float dSwamp = Vector2.Distance(new Vector2(x, z), new Vector2(256f, 420f));
                    if (z > 325f && dSwamp < 75f)
                        wSwamp = Mathf.InverseLerp(75f, 35f, dSwamp) * 0.95f;

                    float baseRem = Mathf.Clamp01(1f - wCliff);
                    wSand *= baseRem * (1f - wSwamp * 0.8f);
                    wGravel *= baseRem * (1f - wSwamp * 0.6f);
                    wSwamp *= baseRem;

                    float sum = wSand + wGravel + wCliff + wSwamp;
                    if (sum < 0.0001f) { wSand = 1f; sum = 1f; }
                    alphas[iz, ix, 0] = wSand / sum;
                    alphas[iz, ix, 1] = wGravel / sum;
                    alphas[iz, ix, 2] = wCliff / sum;
                    alphas[iz, ix, 3] = wSwamp / sum;
                }
            }
            td.SetAlphamaps(0, 0, alphas);
            EditorUtility.SetDirty(td);

            var terrainGo = Terrain.CreateTerrainGameObject(td);
            terrainGo.name = "Phase1_Wasteland_Terrain";
            terrainGo.layer = 0; // Default (included in player GroundLayers)
            terrainGo.transform.position = Vector3.zero;
            return terrainGo.GetComponent<Terrain>();
        }

        private static float CanyonCenterX(float z)
        {
            if (z < 155f) return 256f;
            if (z > 335f) return 256f;
            return 256f + Mathf.Sin((z - 155f) * 0.032f) * 34f;
        }

        private static float Fbm(float x, float z)
        {
            float v = 0f;
            v += Mathf.PerlinNoise(x * 0.011f + 3.1f, z * 0.011f + 7.4f) * 0.55f;
            v += Mathf.PerlinNoise(x * 0.029f + 11.7f, z * 0.029f + 2.3f) * 0.30f;
            v += Mathf.PerlinNoise(x * 0.071f + 21.4f, z * 0.071f + 19.2f) * 0.15f;
            return v;
        }

        private static float ComputeTerrainHeight(float x, float z)
        {
            float n = Fbm(x, z);
            float baseH = 14f + (n - 0.5f) * 14f;

            // Gentle outer bowl boundary ridges so player sees dramatic horizon mountains
            float edgeX = Mathf.Abs(x - 256f) / 256f;
            float edgeZ = Mathf.Abs(z - 256f) / 256f;
            float edge = Mathf.Clamp01(Mathf.Max(edgeX, edgeZ) - 0.72f) / 0.28f;
            baseH += edge * edge * (26f + n * 18f);

            // Biome 1: Underground cavern pocket at (256, 70) with smooth mouth blend (no knife cuts!)
            float dCav = Vector2.Distance(new Vector2(x, z), new Vector2(256f, 70f));
            if (z < 138f)
            {
                float mouthZMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(82f, 108f, z));
                float mouthXMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(34f, 14f, Mathf.Abs(x - 256f)));
                float mouthOpen = mouthZMask * mouthXMask;
                if (dCav > 26f && dCav < 95f)
                {
                    float wallT = Mathf.Sin(Mathf.Clamp01((dCav - 26f) / 69f) * Mathf.PI);
                    wallT = Mathf.Pow(wallT, 1.35f);
                    float southBoost = Mathf.Lerp(1.25f, 0.85f, Mathf.InverseLerp(40f, 120f, z));
                    baseH += wallT * southBoost * (1f - mouthOpen) * (24f + n * 16f);
                }
            }
            if (dCav < 36f)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((36f - dCav) / 14f));
                baseH = Mathf.Lerp(baseH, 8.0f, t);
            }

            // Smooth cavern mouth ramp (z = 92..135)
            if (z >= 90f && z <= 135f)
            {
                float dx = Mathf.Abs(x - 256f);
                if (dx < 26f)
                {
                    float rt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(90f, 130f, z));
                    float target = Mathf.Lerp(9.2f, 12.0f, rt);
                    float mask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 12f, dx));
                    baseH = Mathf.Lerp(baseH, target, mask);
                }
            }

            // Boss 1 Cavern Gatekeeper Arena at (256, 145)
            float dB1 = Vector2.Distance(new Vector2(x, z), new Vector2(256f, 145f));
            if (dB1 < 34f)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(34f, 22f, dB1));
                baseH = Mathf.Lerp(baseH, 12.0f, t);
            }

            // Biome 2: Winding Rocky Canyon (z = 155..335)
            if (z > 155f && z < 335f)
            {
                float cx = CanyonCenterX(z);
                float dx = Mathf.Abs(x - cx);
                float floorTarget = Mathf.Lerp(12.0f, 14.5f, Mathf.InverseLerp(155f, 325f, z));
                if (dx < 32f)
                {
                    float ft = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(32f, 14f, dx));
                    baseH = Mathf.Lerp(baseH, floorTarget, ft);
                }
                else if (dx < 115f)
                {
                    float ct = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(32f, 64f, dx));
                    float fade = Mathf.InverseLerp(115f, 80f, dx);
                    float ridge = 24f + n * 24f;
                    // Terraced mesa steps
                    ridge = Mathf.Floor(ridge / 6f) * 6f + (ridge % 6f) * 0.45f;
                    baseH += ct * fade * ridge;
                }
            }

            // Nomad / Street Vendor Camp shelf at (232, 228)
            float dCamp = Vector2.Distance(new Vector2(x, z), new Vector2(232f, 228f));
            if (dCamp < 28f)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 16f, dCamp));
                baseH = Mathf.Lerp(baseH, 13.5f, t);
            }

            // Boss 2 Death Valley Arena at (268, 298)
            float dB2 = Vector2.Distance(new Vector2(x, z), new Vector2(268f, 298f));
            if (dB2 < 36f)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(36f, 24f, dB2));
                baseH = Mathf.Lerp(baseH, 14.0f, t);
            }

            // Biome 3: Dead Tree Forest (330..385) -> Sunken Toxic Swamp Basin (256, 420)
            float dSwamp = Vector2.Distance(new Vector2(x, z), new Vector2(256f, 420f));
            if (dSwamp < 72f)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(72f, 38f, dSwamp));
                float swampFloor = 7.4f + (n - 0.5f) * 1.4f;
                baseH = Mathf.Lerp(baseH, swampFloor, t);
            }

            return baseH;
        }

        private static Bounds ComputeCombinedBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(root.transform.position, Vector3.one);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void AddMeshColliders(GameObject root, bool skipTriggers = true)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var nm = mf.name.ToLowerInvariant();
                if (nm.Contains("sconce") || nm.Contains("pipe") || nm.Contains("cable") || nm.Contains("glass"))
                    continue;
                if (mf.GetComponent<Collider>() == null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
        }

        private static GameObject InstantiateAsset(string path, string name, Vector3 pos, Quaternion rot, Transform parent = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[Echoes] Missing asset at {path}");
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            return go;
        }

        private static void GroundToY(GameObject go, float targetY, float sink = 0.0f)
        {
            var b = ComputeCombinedBounds(go);
            float dy = targetY - b.min.y - sink;
            go.transform.position += new Vector3(0f, dy, 0f);
        }

        private static GameObject BuildBiome1SpaceshipAndBunker(
            Terrain terrain,
            Shader urpLit,
            out Vector3 playerSpawnPos,
            out Quaternion playerSpawnRot)
        {
            var biome1 = new GameObject("Biome1_Spaceship_And_Bunker");

            // Spaceship Exterior resting inside the cavern pocket — docked flush behind Bunker_Stasis_Bay
            // so its solid hull frames the ship exterior WITHOUT clipping into the bunker interior!
            var shipPos = new Vector3(256f, 8.0f, 62f);
            var ship = InstantiateAsset("Assets/Echoes/Bunker/Spaceship_Exterior.fbx", "Spaceship_Exterior", shipPos, Quaternion.identity, biome1.transform);
            if (ship != null)
            {
                ship.transform.localScale = new Vector3(1.25f, 1.2f, 1.25f);
                GroundToY(ship, terrain.SampleHeight(shipPos), 0.45f);
                AddMeshColliders(ship);
            }

            // Underground Bunker Stasis Bay docked right at the ship bow (floor at Y = 9.8)
            var bunkerOrigin = new Vector3(256f, 9.8f, 76f);
            var bunker = InstantiateAsset("Assets/Echoes/Bunker/Bunker_Stasis_Bay.fbx", "Bunker_Stasis_Bay", bunkerOrigin, Quaternion.identity, biome1.transform);
            if (bunker == null)
                throw new Exception("Failed to load Assets/Echoes/Bunker/Bunker_Stasis_Bay.fbx");

            // Ensure BlastDoor faces North (+Z) toward the cavern exit!
            var doorL = FindChildContains(bunker.transform, "BlastDoor_Left");
            var doorR = FindChildContains(bunker.transform, "BlastDoor_Right");
            if (doorL != null && doorL.position.z < bunker.transform.position.z)
            {
                bunker.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // Shift ship along Z so ship bow kisses bunker rear wall without clipping inside!
            if (ship != null)
            {
                var wallRear = FindChildContains(bunker.transform, "Bunker_Wall_Rear");
                if (wallRear != null)
                {
                    float rearZ = ComputeCombinedBounds(wallRear.gameObject).min.z;
                    float shipMaxZ = ComputeCombinedBounds(ship).max.z;
                    ship.transform.position += new Vector3(0f, 0f, (rearZ + 0.15f) - shipMaxZ);
                }
            }

            // Level bunker floor cleanly at Y = 9.8
            var floorObj = FindChildContains(bunker.transform, "Bunker_Floor");
            float floorTopY = 9.8f;
            if (floorObj != null)
            {
                var fb = ComputeCombinedBounds(floorObj.gameObject);
                float shift = 9.8f - fb.max.y;
                bunker.transform.position += new Vector3(0f, shift, 0f);
                floorTopY = ComputeCombinedBounds(floorObj.gameObject).max.y;
            }
            AddMeshColliders(bunker);

            // Wire BlastDoorInteract + trigger collider in front of blast door
            if (doorL != null && doorR != null)
            {
                var db = ComputeCombinedBounds(doorL.gameObject);
                db.Encapsulate(ComputeCombinedBounds(doorR.gameObject));
                var trigGo = new GameObject("BlastDoor_Trigger");
                trigGo.transform.SetParent(bunker.transform, true);
                trigGo.transform.position = new Vector3(db.center.x, floorTopY + 1.4f, db.center.z - 1.2f);
                var bc = trigGo.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(3.6f, 2.8f, 3.8f);
                var bdi = trigGo.AddComponent<BlastDoorInteract>();
                bdi.leftDoor = doorL;
                bdi.rightDoor = doorR;
                // Compute open offsets strictly along world X, converted to door local space
                bdi.openOffsetLeft = doorL.parent.InverseTransformVector(new Vector3(-1.55f, 0f, 0f));
                bdi.openOffsetRight = doorR.parent.InverseTransformVector(new Vector3(1.55f, 0f, 0f));

                // Walkable concrete/steel exit ramp from blast door threshold out to cavern mouth
                BuildExitRamp(biome1.transform, new Vector3(db.center.x, floorTopY, db.max.z + 0.05f), terrain, urpLit);
            }

            // Place Stasis_Pod_Hero on Platform 1 & Stasis_Pod_Damaged on Platform 2
            var plat1 = FindChildContains(bunker.transform, "Bunker_Platform_1");
            var plat2 = FindChildContains(bunker.transform, "Bunker_Platform_2");
            Vector3 heroPodPos = bunker.transform.position + new Vector3(-1.05f, 0.2f, -1.65f);
            Vector3 dmgPodPos = bunker.transform.position + new Vector3(1.45f, 0.2f, 1.45f);
            float p1Top = floorTopY + 0.18f;
            float p2Top = floorTopY + 0.18f;
            if (plat1 != null)
            {
                var b1 = ComputeCombinedBounds(plat1.gameObject);
                heroPodPos = new Vector3(b1.center.x, b1.max.y, b1.center.z);
                p1Top = b1.max.y;
            }
            if (plat2 != null)
            {
                var b2 = ComputeCombinedBounds(plat2.gameObject);
                dmgPodPos = new Vector3(b2.center.x, b2.max.y, b2.center.z);
                p2Top = b2.max.y;
            }

            var podHeroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoes/Bunker/Stasis_Pod_Hero.fbx");
            var heroBaseRot = podHeroPrefab != null ? podHeroPrefab.transform.localRotation : Quaternion.identity;
            var podHero = InstantiateAsset("Assets/Echoes/Bunker/Stasis_Pod_Hero.fbx", "Stasis_Pod_Hero", heroPodPos, Quaternion.Euler(0f, 20f, 0f) * heroBaseRot, biome1.transform);
            if (podHero != null)
            {
                GroundToY(podHero, p1Top, 0.0f);
                AddMeshColliders(podHero);
                // Cool cyan interior pod glow
                var cyanLightGo = new GameObject("Pod_Hero_CyanLight");
                cyanLightGo.transform.SetParent(podHero.transform, true);
                cyanLightGo.transform.position = podHero.transform.position + new Vector3(0.0f, 1.38f, 0.15f);
                var cl = cyanLightGo.AddComponent<Light>();
                cl.type = LightType.Point;
                cl.color = new Color(0.35f, 0.85f, 1.0f);
                cl.intensity = 6.5f;
                cl.range = 6.5f;
                cl.shadows = LightShadows.Soft;
            }

            var podDmg = InstantiateAsset("Assets/Echoes/Bunker/Stasis_Pod_Damaged.fbx", "Stasis_Pod_Damaged", dmgPodPos, Quaternion.Euler(0f, -18f, 4f), biome1.transform);
            if (podDmg != null)
            {
                GroundToY(podDmg, p2Top, 0.0f);
                AddMeshColliders(podDmg);
            }

            // Armory pickups preview inside bunker
            var ammo = InstantiateAsset("Assets/Echoes/Wasteland/Props/Pickup_Ammo_Scrap_Crate.fbx", "Bunker_Armory_AmmoCrate",
                bunker.transform.position + new Vector3(-2.7f, floorTopY, 3.2f), Quaternion.Euler(0f, 65f, 0f), biome1.transform);
            if (ammo != null) GroundToY(ammo, floorTopY, 0.0f);
            var kit = InstantiateAsset("Assets/Echoes/Wasteland/Props/Pickup_Nanite_Repair_Kit.fbx", "Bunker_Armory_NaniteKit",
                bunker.transform.position + new Vector3(-2.7f, floorTopY, 2.3f), Quaternion.Euler(0f, 80f, 0f), biome1.transform);
            if (kit != null) GroundToY(kit, floorTopY, 0.0f);

            // 3-Zone Bunker Lighting (warm amber wall sconces + cool blast door rim)
            var lightRoot = new GameObject("Bunker_Lights");
            lightRoot.transform.SetParent(biome1.transform, false);
            Vector3[] sconceOffsets = {
                new Vector3(-3.1f, 2.45f, -3.0f),
                new Vector3(-3.1f, 2.45f, 2.0f),
                new Vector3(3.1f, 2.45f, -2.5f),
                new Vector3(3.1f, 2.45f, 2.8f),
            };
            for (int i = 0; i < sconceOffsets.Length; i++)
            {
                var lgo = new GameObject($"Bunker_AmberSconce_{i}");
                lgo.transform.SetParent(lightRoot.transform, false);
                lgo.transform.position = bunker.transform.position + new Vector3(sconceOffsets[i].x, 0f, sconceOffsets[i].z) + Vector3.up * (floorTopY + sconceOffsets[i].y - bunker.transform.position.y);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.48f, 0.14f);
                l.intensity = 6.0f;
                l.range = 9.0f;
                l.shadows = i < 2 ? LightShadows.Soft : LightShadows.None;
            }

            // Soft overhead fill inside bay so FemaleRobot & pods read clearly
            var rimGo = new GameObject("Bunker_BlastDoor_Rim");
            rimGo.transform.SetParent(lightRoot.transform, false);
            rimGo.transform.position = new Vector3(bunker.transform.position.x, floorTopY + 3.85f, bunker.transform.position.z + 3.5f);
            rimGo.transform.rotation = Quaternion.Euler(65f, 180f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Spot;
            rim.color = new Color(0.68f, 0.80f, 0.92f);
            rim.intensity = 10.0f;
            rim.range = 12.0f;
            rim.spotAngle = 78f;

            // Cavern rock framing around Spaceship_Exterior — ALL grounded into terrain (zero floating rocks!)
            var vault = new GameObject("Cavern_Rock_Arch");
            vault.transform.SetParent(biome1.transform, false);
            (string asset, Vector3 pos, Vector3 scale, float yaw)[] archRocks = {
                ("Rock_CliffPeak.fbx",  new Vector3(236f, 0f, 68f), new Vector3(2.8f, 3.2f, 2.8f), 20f),
                ("Rock_CliffPeak.fbx",  new Vector3(276f, 0f, 70f), new Vector3(2.9f, 3.1f, 2.7f), -35f),
                ("Rock_MesaBoulder.fbx",new Vector3(256f, 0f, 44f), new Vector3(3.6f, 3.4f, 2.5f), 5f),
                ("Rock_CragPillar.fbx", new Vector3(239f, 0f, 92f), new Vector3(1.8f, 2.4f, 1.8f), 110f),
                ("Rock_CragPillar.fbx", new Vector3(273f, 0f, 92f), new Vector3(1.9f, 2.5f, 1.9f), -70f),
                ("Rock_MesaBoulder.fbx",new Vector3(238f, 0f, 80f), new Vector3(2.3f, 1.9f, 2.2f), 45f),
                ("Rock_MesaBoulder.fbx",new Vector3(274f, 0f, 80f), new Vector3(2.3f, 1.9f, 2.2f), -45f),
            };
            foreach (var r in archRocks)
            {
                var go = InstantiateAsset($"Assets/Echoes/Wasteland/Nature/{r.asset}", $"Cavern_{r.asset}", r.pos, Quaternion.Euler(0f, r.yaw, 0f), vault.transform);
                if (go == null) continue;
                go.transform.localScale = r.scale;
                GroundToY(go, terrain.SampleHeight(r.pos), 1.8f);
            }

            // Spawn FemaleRobot on open floor beside Hero Pod facing North (+Z) toward Damaged Pod & Blast Door
            playerSpawnPos = new Vector3(bunker.transform.position.x + 0.35f, floorTopY + 0.05f, bunker.transform.position.z - 1.9f);
            playerSpawnRot = Quaternion.Euler(0f, 0f, 0f);
            return bunker;
        }

        private static void BuildExitRamp(Transform parent, Vector3 startThreshold, Terrain terrain, Shader urpLit)
        {
            float endZ = 109f;
            float endY = terrain.SampleHeight(new Vector3(startThreshold.x, 0f, endZ)) - 0.1f;
            var start = new Vector3(startThreshold.x, startThreshold.y - 0.08f, startThreshold.z);
            var end = new Vector3(startThreshold.x, endY, endZ);
            var mid = (start + end) * 0.5f;
            var delta = end - start;
            float len = delta.magnitude;

            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "Bunker_Exit_Ramp";
            ramp.transform.SetParent(parent, true);
            ramp.transform.position = mid;
            ramp.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            ramp.transform.localScale = new Vector3(3.8f, 0.28f, len + 0.8f);

            var matPath = "Assets/Echoes/Bunker/Materials/Ramp_Concrete.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                var diff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Echoes/Terrain/Textures/cracked_concrete_wall_Diffuse.jpg");
                var norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Echoes/Terrain/Textures/cracked_concrete_wall_nor_gl.jpg");
                if (diff != null) mat.SetTexture("_BaseMap", diff);
                if (norm != null) { mat.SetTexture("_BumpMap", norm); mat.EnableKeyword("_NORMALMAP"); }
                mat.SetColor("_BaseColor", new Color(0.55f, 0.53f, 0.50f, 1f));
                mat.SetFloat("_Smoothness", 0.18f);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            ramp.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Transform FindChildContains(Transform root, string substr)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains(substr, StringComparison.OrdinalIgnoreCase))
                    return t;
            return null;
        }

        private static void BuildHandCraftedLandmarks(Terrain terrain, Shader urpLit)
        {
            var lmRoot = new GameObject("HandCrafted_Landmarks");

            Action<string, string, Vector3, float, float> place = (path, nm, xz, yaw, sink) =>
            {
                var go = InstantiateAsset(path, nm, xz, Quaternion.Euler(0f, yaw, 0f), lmRoot.transform);
                if (go == null) return;
                GroundToY(go, terrain.SampleHeight(xz), sink);
                AddMeshColliders(go);
            };

            // Biome 1 Exit / Boss 1 Arena (256, 145)
            place("Assets/Echoes/Wasteland/Props/Wasteland_Jersey_Barricade_Set.fbx", "Boss1_Cover_Left", new Vector3(246f, 0f, 134f), 25f, 0.08f);
            place("Assets/Echoes/Wasteland/Props/Wasteland_Jersey_Barricade_Set.fbx", "Boss1_Cover_Right", new Vector3(266f, 0f, 136f), -22f, 0.08f);
            place("Assets/Echoes/Wasteland/Props/Pickup_Nanite_Repair_Kit.fbx", "Exit_Nanite_Kit", new Vector3(250f, 0f, 128f), 15f, 0.0f);
            place("Assets/Echoes/Wasteland/Props/Pickup_Ammo_Scrap_Crate.fbx", "Exit_Ammo_Crate", new Vector3(262f, 0f, 128f), -35f, 0.0f);
            place("Assets/EnemyRobots/Prefabs/CannonMachine.prefab", "Boss1_Unit09_Marker", new Vector3(256f, 0f, 158f), 180f, 0.0f);

            // Tall Signal Relay Beacon for immediate horizon sightline from cavern mouth
            place("Assets/Echoes/Wasteland/Props/Landmark_Signal_Relay_Beacon.fbx", "Landmark_Signal_Relay_Beacon", new Vector3(286f, 0f, 206f), -20f, 0.35f);

            // Biome 2: Nomad / Street Vendor Camp (232, 228)
            place("Assets/Echoes/Wasteland/Buildings/Corrugated_Scrap_Shed.fbx", "Vendor_Scrap_Shed", new Vector3(226f, 0f, 226f), 68f, 0.15f);
            place("Assets/Echoes/Wasteland/Props/Wasteland_Solar_Relay_Generator.fbx", "Vendor_Solar_Gen", new Vector3(238f, 0f, 232f), -30f, 0.12f);
            place("Assets/Echoes/Wasteland/Props/Wasteland_Jersey_Barricade_Set.fbx", "Vendor_Barricade", new Vector3(234f, 0f, 219f), 12f, 0.08f);
            place("Assets/Echoes/Wasteland/Props/Pickup_Nanite_Repair_Kit.fbx", "Vendor_Nanite", new Vector3(230f, 0f, 225f), 20f, 0.0f);
            place("Assets/Echoes/Wasteland/Props/Pickup_Ammo_Scrap_Crate.fbx", "Vendor_Ammo", new Vector3(231f, 0f, 229f), -10f, 0.0f);
            place("Assets/The Wasteland LITE/Prefabs/Fortified_Walls/Fortified_Wall_2B.prefab", "Vendor_Wall_A", new Vector3(222f, 0f, 233f), 35f, 0.2f);
            place("Assets/The Wasteland LITE/Prefabs/Props, Misc/Awning_2B2.prefab", "Vendor_Awning", new Vector3(231f, 0f, 226f), 85f, 0.1f);
            var campLightGo = new GameObject("Vendor_Camp_Light");
            campLightGo.transform.SetParent(lmRoot.transform, false);
            campLightGo.transform.position = new Vector3(231f, terrain.SampleHeight(new Vector3(231f, 0f, 226f)) + 3.2f, 226f);
            var cl = campLightGo.AddComponent<Light>();
            cl.type = LightType.Point; cl.color = new Color(1.0f, 0.55f, 0.18f); cl.intensity = 6.5f; cl.range = 16f;

            // Biome 2: Canyon ruins, highway props, vehicles & powerlines
            place("Assets/Echoes/Wasteland/Props/Wasteland_Highway_Sign_Ruined.fbx", "Canyon_Highway_Sign", new Vector3(264f, 0f, 184f), -18f, 0.2f);
            place("Assets/Echoes/Wasteland/Props/Wasteland_Powerline_Pylon_Broken.fbx", "Pylon_01", new Vector3(240f, 0f, 174f), 14f, 0.4f);
            place("Assets/Echoes/Wasteland/Props/Wasteland_Powerline_Pylon_Broken.fbx", "Pylon_02", new Vector3(282f, 0f, 244f), -25f, 0.4f);
            place("Assets/Echoes/Wasteland/Props/Wasteland_Powerline_Pylon_Broken.fbx", "Pylon_03", new Vector3(238f, 0f, 324f), 40f, 0.4f);
            place("Assets/Echoes/Wasteland/Vehicles/Ruined_Jeep_Wreck.fbx", "Canyon_Ruined_Jeep", new Vector3(252f, 0f, 198f), 42f, 0.15f);
            place("Assets/Echoes/Wasteland/Vehicles/Ruined_Coupe_Overgrown.fbx", "Canyon_Ruined_Coupe", new Vector3(276f, 0f, 266f), -65f, 0.12f);
            place("Assets/Echoes/Wasteland/Buildings/Ruined_Bunker.fbx", "Canyon_Ruined_Bunker", new Vector3(282f, 0f, 294f), -110f, 0.3f);
            place("Assets/Echoes/Wasteland/Buildings/Fuel_Tanks_Cluster.fbx", "Canyon_Fuel_Tanks", new Vector3(250f, 0f, 286f), 25f, 0.2f);
            place("Assets/Echoes/Wasteland/Buildings/Industrial_Silo_Tower.fbx", "Canyon_Silo_Tower", new Vector3(244f, 0f, 304f), 0f, 0.3f);
            place("Assets/Echoes/Wasteland/Buildings/Wasteland_Outpost_Building.fbx", "Valley_Outpost", new Vector3(292f, 0f, 310f), -140f, 0.25f);
            place("Assets/Echoes/Wasteland/Buildings/Destroyed_Building_Shell.fbx", "Valley_Destroyed_Shell", new Vector3(222f, 0f, 338f), 55f, 0.25f);

            // Biome 3: Toxic Swamp water plane & rusted catwalk walkways into Boss 3 Arena (256, 420)
            var waterGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterGo.name = "Biome3_Toxic_Swamp_Water";
            waterGo.transform.SetParent(lmRoot.transform, false);
            waterGo.transform.position = new Vector3(256f, 9.2f, 420f);
            waterGo.transform.localScale = new Vector3(13f, 1f, 13f);
            UnityEngine.Object.DestroyImmediate(waterGo.GetComponent<Collider>());
            var wMatPath = "Assets/Echoes/Terrain/Toxic_Swamp_Water.mat";
            var wMat = AssetDatabase.LoadAssetAtPath<Material>(wMatPath);
            if (wMat == null)
            {
                wMat = new Material(urpLit);
                wMat.SetFloat("_Surface", 1f);
                wMat.SetFloat("_Blend", 0f);
                wMat.SetFloat("_ZWrite", 0f);
                wMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                wMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                wMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                wMat.renderQueue = (int)RenderQueue.Transparent;
                wMat.SetColor("_BaseColor", new Color(0.14f, 0.28f, 0.14f, 0.72f));
                wMat.SetFloat("_Smoothness", 0.76f);
                AssetDatabase.CreateAsset(wMat, wMatPath);
            }
            waterGo.GetComponent<Renderer>().sharedMaterial = wMat;

            place("Assets/Echoes/Wasteland/Buildings/Steel_Catwalk_Stairs_And_Props.fbx", "Swamp_Catwalk_Entry", new Vector3(256f, 0f, 384f), 0f, 0.45f);
            place("Assets/Echoes/Wasteland/Buildings/Modular_Kit_4m.fbx", "Swamp_Ruined_Structure", new Vector3(256f, 0f, 412f), 90f, 0.6f);
            place("Assets/Echoes/Wasteland/Props/Wasteland_Jersey_Barricade_Set.fbx", "Boss3_Swamp_Cover", new Vector3(244f, 0f, 418f), 15f, 0.25f);
            place("Assets/Echoes/Wasteland/Buildings/Destroyed_Building_Shell.fbx", "Swamp_HalfSubmerged_Ruin", new Vector3(282f, 0f, 434f), -45f, 0.9f);
        }

        private static bool IsExcludedForScatter(float x, float z)
        {
            if (x < 35f || x > 477f || z < 35f || z > 477f) return true;
            // Cavern & bunker pocket
            if (Vector2.Distance(new Vector2(x, z), new Vector2(256f, 70f)) < 38f) return true;
            // Boss 1 arena
            if (Vector2.Distance(new Vector2(x, z), new Vector2(256f, 145f)) < 26f) return true;
            // Nomad camp
            if (Vector2.Distance(new Vector2(x, z), new Vector2(232f, 228f)) < 20f) return true;
            // Boss 2 arena
            if (Vector2.Distance(new Vector2(x, z), new Vector2(268f, 298f)) < 26f) return true;
            // Boss 3 swamp center
            if (Vector2.Distance(new Vector2(x, z), new Vector2(256f, 420f)) < 26f) return true;
            // Trail corridor
            if (z >= 90f && z <= 355f && Mathf.Abs(x - CanyonCenterX(z)) < 12f) return true;
            return false;
        }

        private static void BuildProceduralScatter(Terrain terrain)
        {
            var root = new GameObject("Procedural_Filler_Scatter");
            var rng = new System.Random(42);

            string[] rocks = {
                "Assets/Echoes/Wasteland/Nature/Rock_CliffPeak.fbx",
                "Assets/Echoes/Wasteland/Nature/Rock_CragPillar.fbx",
                "Assets/Echoes/Wasteland/Nature/Rock_MesaBoulder.fbx",
                "Assets/RockFREE/LODGroups/rock1_LOD0.prefab",
                "Assets/RockFREE/LODGroups/rock6_LOD0.prefab",
            };
            string[] trees = {
                "Assets/Echoes/Wasteland/Nature/Wasteland_Tree_Leaning.fbx",
                "Assets/Echoes/Wasteland/Nature/Wasteland_Tree_Twisted.fbx",
            };
            const string scrubPath = "Assets/Echoes/Wasteland/Props/Wasteland_Desert_Scatter_Pack.fbx";

            int placedRocks = 0, tries = 0;
            while (placedRocks < 65 && tries < 400)
            {
                tries++;
                float x = 50f + (float)rng.NextDouble() * 412f;
                float z = 50f + (float)rng.NextDouble() * 412f;
                if (IsExcludedForScatter(x, z)) continue;
                var path = rocks[rng.Next(rocks.Length)];
                var go = InstantiateAsset(path, $"Scatter_Rock_{placedRocks}", new Vector3(x, 0f, z),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), root.transform);
                if (go == null) break;
                float s = 0.35f + (float)rng.NextDouble() * 0.55f;
                go.transform.localScale = Vector3.one * s;
                GroundToY(go, terrain.SampleHeight(new Vector3(x, 0f, z)), 0.65f * s);
                placedRocks++;
            }

            int placedTrees = 0; tries = 0;
            while (placedTrees < 55 && tries < 450)
            {
                tries++;
                // Concentrate ~70% of dead trees in Biome 3 (Dead Tree Forest & Toxic Swamp)
                bool inForest = placedTrees < 38;
                float x = inForest ? (150f + (float)rng.NextDouble() * 212f) : (70f + (float)rng.NextDouble() * 372f);
                float z = inForest ? (325f + (float)rng.NextDouble() * 135f) : (120f + (float)rng.NextDouble() * 210f);
                if (IsExcludedForScatter(x, z)) continue;
                float ty = terrain.SampleHeight(new Vector3(x, 0f, z));
                if (ty < 8.6f) continue; // keep trees out of deepest swamp pool
                var path = trees[rng.Next(trees.Length)];
                var go = InstantiateAsset(path, $"Scatter_Tree_{placedTrees}", new Vector3(x, 0f, z),
                    Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 6f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 6f), root.transform);
                if (go == null) break;
                float s = 0.8f + (float)rng.NextDouble() * 0.7f;
                go.transform.localScale = Vector3.one * s;
                GroundToY(go, ty, 0.25f);
                placedTrees++;
            }

            int placedScrub = 0; tries = 0;
            while (placedScrub < 42 && tries < 350)
            {
                tries++;
                float x = 70f + (float)rng.NextDouble() * 372f;
                float z = 115f + (float)rng.NextDouble() * 320f;
                if (IsExcludedForScatter(x, z)) continue;
                float ty = terrain.SampleHeight(new Vector3(x, 0f, z));
                if (ty < 9.3f) continue;
                var go = InstantiateAsset(scrubPath, $"Scatter_Scrub_{placedScrub}", new Vector3(x, 0f, z),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), root.transform);
                if (go == null) break;
                float s = 0.85f + (float)rng.NextDouble() * 0.75f;
                go.transform.localScale = Vector3.one * s;
                GroundToY(go, ty, 0.12f);
                placedScrub++;
            }

            Debug.Log($"[Echoes] Scattered {placedRocks} rocks, {placedTrees} dead trees, {placedScrub} scrub packs.");
        }

        private static GameObject SetupFemaleRobotPlayer(
            string robotFbxPath,
            AnimatorController animCtrl,
            Vector3 spawnPos,
            Quaternion spawnRot)
        {
            var player = InstantiateAsset(robotFbxPath, "Player_FemaleRobot", spawnPos, spawnRot);
            if (player == null)
                throw new Exception($"Could not instantiate {robotFbxPath}");

            // CRITICAL: put player on Ignore Raycast (layer 2) so GroundedCheck SphereCast doesn't self-hit!
            SetLayerRecursively(player, 2);
            player.tag = "Player";

            var cc = player.GetComponent<CharacterController>();
            if (cc == null) cc = player.AddComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.90f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;

            var anim = player.GetComponent<Animator>();
            if (anim == null) anim = player.AddComponent<Animator>();
            anim.runtimeAnimatorController = animCtrl;
            anim.applyRootMotion = false;

            var camTarget = new GameObject("PlayerCameraRoot");
            camTarget.transform.SetParent(player.transform, false);
            camTarget.transform.localPosition = new Vector3(0f, 1.48f, 0f);

            var pi = player.GetComponent<PlayerInput>();
            if (pi == null) pi = player.AddComponent<PlayerInput>();
            var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Starter Assets/Runtime/InputSystem/StarterAssets.inputactions");
            if (inputActions != null) pi.actions = inputActions;
            pi.defaultActionMap = "Player";
            pi.notificationBehavior = PlayerNotifications.SendMessages;

            var inputs = player.GetComponent<StarterAssetsInputs>();
            if (inputs == null) inputs = player.AddComponent<StarterAssetsInputs>();
            inputs.cursorLocked = true;
            inputs.cursorInputForLook = true;

            var tpc = player.GetComponent<ThirdPersonController>();
            if (tpc == null) tpc = player.AddComponent<ThirdPersonController>();
            tpc.MoveSpeed = 2.4f;
            tpc.SprintSpeed = 5.5f;
            tpc.JumpHeight = 1.2f;
            tpc.GroundLayers = LayerMask.GetMask("Default");
            tpc.GroundedOffset = -0.10f;
            tpc.GroundedRadius = 0.26f;
            tpc.CinemachineCameraTarget = camTarget;
            tpc.TopClamp = 65f;
            tpc.BottomClamp = -25f;
            tpc.strafe = false;

            // Optional footsteps & landing SFX
            var stepClips = new List<AudioClip>();
            for (int i = 1; i <= 5; i++)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/StarterAssets/ThirdPersonController/Character/Sfx/Concrete_Footsteps/Concrete_0{i}.wav");
                if (c != null) stepClips.Add(c);
            }
            if (stepClips.Count > 0) tpc.FootstepAudioClips = stepClips.ToArray();
            var landClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/StarterAssets/ThirdPersonController/Character/Sfx/Player_Land.wav");
            if (landClip != null) tpc.LandingAudioClip = landClip;

            // Instantiate MainCamera + Cinemachine Third-Person Follow Camera
            var mainCam = InstantiateAsset("Assets/Starter Assets/Runtime/ThirdPersonController/Prefabs/MainCamera.prefab", "MainCamera",
                spawnPos + new Vector3(0.45f, 1.72f, -2.55f), Quaternion.Euler(6f, 0f, 0f));
            if (mainCam != null)
            {
                mainCam.tag = "MainCamera";
                if (mainCam.GetComponent<CinemachineBrain>() == null)
                    mainCam.AddComponent<CinemachineBrain>();
            }

            var followCam = InstantiateAsset("Assets/Starter Assets/Runtime/ThirdPersonController/Prefabs/PlayerFollowCamera.prefab", "PlayerFollowCamera",
                spawnPos + new Vector3(0.45f, 1.72f, -2.55f), Quaternion.Euler(6f, 0f, 0f));
            if (followCam != null)
            {
                var cmCam = followCam.GetComponent<CinemachineCamera>();
                if (cmCam != null)
                {
                    cmCam.Target.TrackingTarget = camTarget.transform;
                }
                var tpf = followCam.GetComponent<CinemachineThirdPersonFollow>();
                if (tpf != null)
                {
                    tpf.CameraDistance = 2.65f;
                    tpf.CameraSide = 0.65f;
                    tpf.ShoulderOffset = new Vector3(0.32f, 0.08f, 0f);
                }
            }

            return player;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform)
                SetLayerRecursively(c.gameObject, layer);
        }

        private static void SetupAtmosphereAndPostProcessing()
        {
            var sunGo = new GameObject("Directional Light_WastelandSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.89f, 0.74f);
            sun.intensity = 1.85f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(32f, -38f, 0f);
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.25f, 0.22f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.17f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.07f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.48f, 0.41f, 0.34f);
            RenderSettings.fogDensity = 0.0014f;

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            const string profPath = "Assets/Echoes/Terrain/Echoes_VolumeProfile.asset";
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profPath);
            if (prof == null)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(prof, profPath);
                var tm = prof.Add<Tonemapping>(true);
                tm.mode.Override(TonemappingMode.ACES);
                var bloom = prof.Add<Bloom>(true);
                bloom.threshold.Override(1.1f);
                bloom.intensity.Override(0.28f);
                var vig = prof.Add<Vignette>(true);
                vig.intensity.Override(0.22f);
                EditorUtility.SetDirty(prof);
            }
            vol.sharedProfile = prof;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.All(s => s.path != scenePath))
            {
                list.Insert(0, new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
        }
    }
}
