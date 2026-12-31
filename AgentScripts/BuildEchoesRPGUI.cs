using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Echoes;
using Echoes.UI;
using StarterAssets;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Echoes.Builder
{
    public static class BuildEchoesRPGUI
    {
        private const string ScenePath = "Assets/Echoes/Scenes/Phase1_Wasteland_Opening.unity";
        private const string IconsDir = "Assets/Echoes/UI/Icons";
        private const string MapsDir = "Assets/Echoes/UI/Maps";
        private const string PrefabsDir = "Assets/Echoes/UI/Prefabs";
        private const string DataDir = "Assets/Echoes/Data";
        private const string ItemsDir = "Assets/Echoes/Data/Items";
        private const string MapPath = "Assets/Echoes/UI/Maps/Phase1_TacticalMap.png";
        private const string RtPath = "Assets/Echoes/UI/CharPreviewRT.renderTexture";
        private const string M4PrefabPath = "Assets/Echoes/Weapons/Weapon_M4_ServiceRifle.prefab";
        private const string RobotFbxPath = "Assets/Echoes/Characters/FemaleRobot/female_robot_unity.fbx";
        private const string TerrainDataPath = "Assets/Echoes/Terrain/Phase1_Wasteland_Terrain.asset";
        private const string TmpFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        // Exact Palette from spec
        private static readonly Color ColPanel = new Color32(0x14, 0x1A, 0x1F, 0xF0);      // #141A1F @ 94%
        private static readonly Color ColPanelSolid = new Color32(0x10, 0x15, 0x1A, 0xFA);
        private static readonly Color ColCard = new Color32(0x19, 0x20, 0x27, 0xFA);
        private static readonly Color ColBorder = new Color32(0x2E, 0x3A, 0x44, 0xFF);     // #2E3A44
        private static readonly Color ColAmber = new Color32(0xE0, 0x9F, 0x3E, 0xFF);      // #E09F3E
        private static readonly Color ColAmberDark = new Color32(0x3D, 0x2B, 0x14, 0xFF);
        private static readonly Color ColTextPri = new Color32(0xEA, 0xEC, 0xEF, 0xFF);    // #EAECEF
        private static readonly Color ColTextSec = new Color32(0x8E, 0x9A, 0xA4, 0xFF);    // #8E9AA4
        private static readonly Color ColHP = new Color32(0xB8, 0x3B, 0x2E, 0xFF);
        private static readonly Color ColCyan = new Color32(0x43, 0xB8, 0xD8, 0xFF);
        private static readonly Color ColGreen = new Color32(0x6C, 0xB8, 0x56, 0xFF);

        public static void Run()
        {
            foreach (var d in new[] { MapsDir, PrefabsDir, DataDir, ItemsDir })
                EnsureDir(d);

            // 1. Import UI icons as Sprites & generate 3-biome topographic map
            ImportSpritesInDir(IconsDir);
            GenerateTacticalMap();
            AssetDatabase.Refresh();
            ImportSpritesInDir(MapsDir);

            // 2. Fix Weapon_M4_ServiceRifle.prefab auto-fire & rotate VFX bug permanently
            FixM4PrefabVFX();

            // 3. Create ScriptableObjects (PlayerStatsSO + ItemDataSO catalog)
            var statsSO = CreateOrUpdateStatsSO();
            var catalog = CreateItemCatalog();

            // 4. Open Phase 1 scene & wire Player + Camera + Ground Pickup VFX fix
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var player = GameObject.Find("Player_FemaleRobot");
            if (player == null) throw new Exception("Player_FemaleRobot not found!");

            var rpgStats = player.GetComponent<PlayerRPGStats>() ?? player.AddComponent<PlayerRPGStats>();
            rpgStats.statsSO = statsSO;
            var inv = player.GetComponent<PlayerInventory>() ?? player.AddComponent<PlayerInventory>();
            inv.itemCatalog = catalog;
            var interactor = player.GetComponent<PlayerInteractor>() ?? player.AddComponent<PlayerInteractor>();
            var rifleCtrl = player.GetComponent<FemaleRobotRifleController>() ?? player.AddComponent<FemaleRobotRifleController>();
            var starterInputs = player.GetComponent<StarterAssetsInputs>();

            var pickupGun = GameObject.Find("Pickup_M4_ServiceRifle");
            if (pickupGun != null) FemaleRobotRifleController.SilenceWeaponVFX(pickupGun);

            // Shift aim camera slightly right & above head so crosshair sits clean (never on head)
            var followCam = GameObject.Find("PlayerFollowCamera");
            if (followCam != null)
            {
                var tpf = followCam.GetComponent<CinemachineThirdPersonFollow>();
                if (tpf != null)
                {
                    tpf.ShoulderOffset = new Vector3(0.56f, 0.26f, 0f);
                    tpf.CameraSide = 0.72f;
                    tpf.CameraDistance = 2.65f;
                }
            }

            // 5. Build isolated live 3D CharacterPreviewStudio & RenderTexture
            var rt = CreateOrLoadPreviewRT();
            var previewStudio = BuildCharacterPreviewStudio(rt, out var previewPivot);

            // 6. Replace old Echoes_HUD_Canvas with clean UI_Canvas + HUD_Gameplay
            var oldCanvas = GameObject.Find("Echoes_HUD_Canvas");
            if (oldCanvas != null) UnityEngine.Object.DestroyImmediate(oldCanvas);
            var oldUi = GameObject.Find("UI_Canvas");
            if (oldUi != null) UnityEngine.Object.DestroyImmediate(oldUi);
            var oldHud = GameObject.Find("HUD_Gameplay");
            if (oldHud != null) UnityEngine.Object.DestroyImmediate(oldHud);

            EnsureEventSystem();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontPath);

            var hud = BuildGameplayHUD(font, statsSO, inv, interactor, rifleCtrl, out var hudGroup);
            var uiMgr = BuildMainUICanvas(font, statsSO, inv, rifleCtrl, interactor, starterInputs, catalog, rt, previewStudio, previewPivot, hud, hudGroup);

            // 7. Save reusable prefabs
            PrefabUtility.SaveAsPrefabAsset(uiMgr.gameObject, $"{PrefabsDir}/UI_Canvas.prefab");
            PrefabUtility.SaveAsPrefabAsset(hud.gameObject, $"{PrefabsDir}/HUD_Gameplay.prefab");

            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("[EchoesUI] Build complete! UI_Canvas, HUD_Gameplay, CharacterPreviewStudio, 18 icons, TacticalMap & SOs saved.");
        }

        private static void EnsureDir(string dir)
        {
            if (!AssetDatabase.IsValidFolder(dir))
            {
                Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
            }
        }

        private static void ImportSpritesInDir(string dir)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, "*.png"))
            {
                var path = f.Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static Sprite LoadIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{IconsDir}/{name}.png");

        private static void GenerateTacticalMap()
        {
            const int S = 1024;
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            int hr = td != null ? td.heightmapResolution : 0;
            float[,] hMap = td != null ? td.GetHeights(0, 0, hr, hr) : null;
            float maxH = td != null ? td.size.y : 90f;

            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var pixels = new Color[S * S];

            for (int y = 0; y < S; y++)
            {
                float nz = y / (float)(S - 1);
                float wz = nz * 512f;
                for (int x = 0; x < S; x++)
                {
                    float nx = x / (float)(S - 1);
                    float wx = nx * 512f;
                    float h = 15f;
                    if (hMap != null)
                    {
                        int ix = Mathf.Clamp(Mathf.RoundToInt(nx * (hr - 1)), 0, hr - 1);
                        int iz = Mathf.Clamp(Mathf.RoundToInt(nz * (hr - 1)), 0, hr - 1);
                        h = hMap[iz, ix] * maxH;
                    }

                    // Biome color blend
                    Color b1 = new Color(0.14f, 0.16f, 0.18f); // gunmetal cavern
                    Color b2 = new Color(0.42f, 0.30f, 0.19f); // ochre rocky canyon
                    Color b3 = new Color(0.20f, 0.25f, 0.21f); // swamp/forest

                    float t12 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(120f, 170f, wz));
                    float t23 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(315f, 365f, wz));
                    Color col = Color.Lerp(Color.Lerp(b1, b2, t12), b3, t23);

                    // Elevation relief shading
                    float shade = Mathf.Lerp(0.60f, 1.38f, Mathf.InverseLerp(6f, 52f, h));
                    col *= shade;

                    // Swamp basin water tint
                    if (wz > 365f && Vector2.Distance(new Vector2(wx, wz), new Vector2(256f, 420f)) < 48f && h < 9.5f)
                        col = new Color(0.15f, 0.28f, 0.19f);

                    // Subtle topographic contour lines every 4m height
                    float frac = Mathf.Repeat(h, 4.0f);
                    if (frac < 0.22f)
                        col = Color.Lerp(col, new Color(0.75f, 0.68f, 0.56f), 0.22f);

                    // Subtle tactical grid every 64m
                    if ((Mathf.Abs(wx % 64f) < 1.0f) || (Mathf.Abs(wz % 64f) < 1.0f))
                        col = Color.Lerp(col, new Color(0.32f, 0.42f, 0.48f), 0.18f);

                    // Biome separator line hints
                    if (Mathf.Abs(wz - 155f) < 1.4f || Mathf.Abs(wz - 335f) < 1.4f)
                        col = Color.Lerp(col, ColAmber, 0.45f);

                    col.a = 1f;
                    pixels[y * S + x] = col;
                }
            }
            tex.SetPixels(pixels);
            // Draw faint dashed route between main story points
            Vector2[] route = {
                new Vector2(256, 76), new Vector2(256, 158), new Vector2(232, 228),
                new Vector2(258, 254), new Vector2(268, 298), new Vector2(256, 420)
            };
            for (int i = 0; i < route.Length - 1; i++)
            {
                Vector2 a = route[i] * (S / 512f);
                Vector2 b = route[i + 1] * (S / 512f);
                int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / 2f);
                for (int s = 0; s <= steps; s++)
                {
                    if ((s / 5) % 2 == 1) continue;
                    Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                    int px = Mathf.Clamp(Mathf.RoundToInt(p.x), 2, S - 3);
                    int py = Mathf.Clamp(Mathf.RoundToInt(p.y), 2, S - 3);
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            tex.SetPixel(px + dx, py + dy, new Color(0.92f, 0.72f, 0.34f, 0.9f));
                }
            }
            tex.Apply();
            File.WriteAllBytes(MapPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void FixM4PrefabVFX()
        {
            if (!File.Exists(M4PrefabPath)) return;
            var root = PrefabUtility.LoadPrefabContents(M4PrefabPath);
            FemaleRobotRifleController.SilenceWeaponVFX(root);
            PrefabUtility.SaveAsPrefabAsset(root, M4PrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static PlayerStatsSO CreateOrUpdateStatsSO()
        {
            const string path = DataDir + "/PlayerStats.asset";
            var so = AssetDatabase.LoadAssetAtPath<PlayerStatsSO>(path);
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<PlayerStatsSO>();
                AssetDatabase.CreateAsset(so, path);
            }
            so.ResetToNewGameDefaults();
            EditorUtility.SetDirty(so);
            return so;
        }

        private static List<ItemDataSO> CreateItemCatalog()
        {
            var m4 = AssetDatabase.LoadAssetAtPath<GameObject>(M4PrefabPath);
            var list = new List<ItemDataSO>
            {
                MakeItem("Item_M4_Carbine", "weapon_m4_rifle", "Service Carbine (M4)", ItemCategory.Weapon, ItemRarity.Uncommon,
                    "Pre-war colony carbine. Press [R] to draw, [RMB] to aim, [LMB] to fire.", LoadIcon("icon_carbine"), m4, 18, "AUTO", "Precision Burst"),
                MakeItem("Item_Steel_Sword", "weapon_steel_sword", "Ordinary Steel Sword", ItemCategory.Weapon, ItemRarity.Common,
                    "Balanced salvaged blade recovered from the Stasis Bay Armory.", LoadIcon("icon_sword"), null, 22, "FAST", "Dash Thrust"),
                MakeItem("Item_Lithium_Cell", "cell_lithium_ion", "Lithium-Ion Cell", ItemCategory.BatteryCell, ItemRarity.Uncommon,
                    "Restores +50 Core Battery energy. Craftable from robot scrap.", LoadIcon("icon_battery_cell"), null, 0, "", "", 0f, 50f),
                MakeItem("Item_Plasma_Fuel", "fuel_plasma", "Plasma Fuel", ItemCategory.EnergyFuel, ItemRarity.Rare,
                    "Overclock boost: +35% DMG & empowered attacks for 20s.", LoadIcon("icon_plasma_fuel"), null, 0, "", "", 0f, 0f, 0, 0, 0, 20f, 1.35f),
                MakeItem("Item_Bio_Fuel", "fuel_bio_diesel", "Bio-Fuel", ItemCategory.EnergyFuel, ItemRarity.Common,
                    "Industrial diesel blend: +20% melee & ranged impact for 25s.", LoadIcon("icon_bio_fuel"), null, 0, "", "", 0f, 0f, 0, 0, 0, 25f, 1.20f),
                MakeItem("Item_Nanite_Kit", "kit_nanite_repair", "Nanite Repair Kit", ItemCategory.RepairKit, ItemRarity.Uncommon,
                    "Emergency chassis patch. Restores +45 HP.", LoadIcon("icon_nanite_kit"), null, 0, "", "", 45f),
                MakeItem("Item_Salvage_Core", "core_salvage_01", "Salvage Core", ItemCategory.SalvageCore, ItemRarity.Rare,
                    "Encrypted AI memory core. Use to gain +120 XP.", LoadIcon("icon_salvage_core"), null, 0, "", "", 0f, 0f, 120),
                MakeItem("Item_Scrap_Metal", "scrap_metal", "Scrap Metal", ItemCategory.Scrap, ItemRarity.Common,
                    "Weathered industrial alloy used for trading and upgrades.", LoadIcon("icon_scrap"), null, 0, "", "", 0f, 0f, 0, 0, 15),
                MakeItem("Item_Ammo_Pack", "ammo_rifle_30", "5.56mm Ammo Crate", ItemCategory.Ammo, ItemRarity.Common,
                    "+30 Service Carbine rounds.", LoadIcon("icon_ammo"), null, 0, "", "", 0f, 0f, 0, 30),
            };
            AssetDatabase.SaveAssets();
            return list;
        }

        private static ItemDataSO MakeItem(
            string assetName, string id, string displayName, ItemCategory cat, ItemRarity rar,
            string desc, Sprite icon, GameObject prefab = null, int dmg = 0, string spd = "", string special = "",
            float hp = 0f, float bat = 0f, int xp = 0, int ammo = 0, int scrap = 0, float fuelDur = 0f, float fuelMult = 1.25f)
        {
            string path = $"{ItemsDir}/{assetName}.asset";
            var so = AssetDatabase.LoadAssetAtPath<ItemDataSO>(path);
            if (so == null) { so = ScriptableObject.CreateInstance<ItemDataSO>(); AssetDatabase.CreateAsset(so, path); }
            so.id = id; so.itemName = displayName; so.category = cat; so.rarity = rar;
            so.description = desc; so.icon = icon; so.weaponPrefab = prefab;
            so.damage = dmg; so.attackSpeedLabel = spd; so.specialMoveName = special;
            so.hpRestore = hp; so.batteryRestore = bat; so.xpValue = xp;
            so.ammoAmount = ammo; so.scrapAmount = scrap; so.fuelDuration = fuelDur; so.fuelDamageMult = fuelMult;
            EditorUtility.SetDirty(so);
            return so;
        }

        private static RenderTexture CreateOrLoadPreviewRT()
        {
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RtPath);
            if (rt == null)
            {
                rt = new RenderTexture(512, 768, 24, RenderTextureFormat.ARGB32) { name = "CharPreviewRT" };
                AssetDatabase.CreateAsset(rt, RtPath);
            }
            return rt;
        }

        private static GameObject BuildCharacterPreviewStudio(RenderTexture rt, out Transform pivot)
        {
            var old = GameObject.Find("CharacterPreviewStudio");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var studio = new GameObject("CharacterPreviewStudio");
            studio.transform.position = new Vector3(0f, -120f, 0f);

            var pGo = new GameObject("PreviewPivot");
            pGo.transform.SetParent(studio.transform, false);
            pivot = pGo.transform;

            // Dark metallic pedestal + cyan glow ring
            var ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ped.name = "Pedestal";
            ped.transform.SetParent(studio.transform, false);
            ped.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            ped.transform.localScale = new Vector3(1.15f, 0.06f, 1.15f);
            UnityEngine.Object.DestroyImmediate(ped.GetComponent<Collider>());
            var pedMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            pedMat.SetColor("_BaseColor", new Color(0.11f, 0.14f, 0.17f));
            pedMat.SetFloat("_Metallic", 0.72f); pedMat.SetFloat("_Smoothness", 0.45f);
            AssetDatabase.CreateAsset(pedMat, "Assets/Echoes/UI/PreviewPedestal.mat");
            ped.GetComponent<Renderer>().sharedMaterial = pedMat;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Pedestal_CyanRing";
            ring.transform.SetParent(studio.transform, false);
            ring.transform.localPosition = new Vector3(0f, -0.01f, 0f);
            ring.transform.localScale = new Vector3(1.06f, 0.012f, 1.06f);
            UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
            var rMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            rMat.SetColor("_BaseColor", ColCyan); rMat.SetColor("_EmissionColor", ColCyan * 2.4f);
            rMat.EnableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(rMat, "Assets/Echoes/UI/PreviewRing.mat");
            ring.GetComponent<Renderer>().sharedMaterial = rMat;

            // Cloned FemaleRobot in Stand--Idle (no gameplay scripts!)
            var robotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RobotFbxPath);
            if (robotPrefab != null)
            {
                var rGo = (GameObject)PrefabUtility.InstantiatePrefab(robotPrefab);
                rGo.name = "Preview_FemaleRobot";
                rGo.transform.SetParent(pivot, false);
                rGo.transform.localPosition = Vector3.zero;
                rGo.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
                var anim = rGo.GetComponent<Animator>();
                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Echoes/Characters/FemaleRobot/FemaleRobot_Locomotion.controller");
                if (anim != null && ctrl != null)
                {
                    anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;
                    anim.updateMode = AnimatorUpdateMode.UnscaledTime;
                }
            }

            // Key & rim lights
            var key = new GameObject("Preview_KeyLight").AddComponent<Light>();
            key.transform.SetParent(studio.transform, false);
            key.transform.localPosition = new Vector3(1.8f, 2.2f, 2.4f);
            key.type = LightType.Point; key.color = new Color(1.0f, 0.90f, 0.78f); key.intensity = 10f; key.range = 8f;

            var rim = new GameObject("Preview_RimLight").AddComponent<Light>();
            rim.transform.SetParent(studio.transform, false);
            rim.transform.localPosition = new Vector3(-1.8f, 1.9f, -1.6f);
            rim.type = LightType.Point; rim.color = ColCyan; rim.intensity = 9f; rim.range = 8f;

            // Preview camera framing full body from head to pedestal
            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(studio.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.02f, 3.65f);
            camGo.transform.LookAt(studio.transform.position + new Vector3(0f, 0.90f, 0f));
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x0E, 0x14, 0x19, 0xFF);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 12f;
            cam.targetTexture = rt;

            studio.SetActive(false);
            return studio;
        }

        private static void EnsureEventSystem()
        {
            var es = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            var old = es.GetComponent<StandaloneInputModule>();
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            if (es.GetComponent<InputSystemUIInputModule>() == null)
                es.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        private static GameplayHUD BuildGameplayHUD(
            TMP_FontAsset font, PlayerStatsSO statsSO, PlayerInventory inv,
            PlayerInteractor interactor, FemaleRobotRifleController rifleCtrl, out CanvasGroup cg)
        {
            var go = new GameObject("HUD_Gameplay");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            cg = go.AddComponent<CanvasGroup>();

            var hud = go.AddComponent<GameplayHUD>();
            hud.statsSO = statsSO; hud.playerInventory = inv; hud.interactor = interactor; hud.rifleCtrl = rifleCtrl;
            hud.swordSprite = LoadIcon("icon_sword");
            hud.carbineSprite = LoadIcon("icon_carbine");

            // Top-Left: Compact HP + Battery + Fuel Boost badge
            var tl = MakePanel("HUD_Vitals", go.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(192f, -68f), new Vector2(332f, 92f), ColPanel);
            AddOutline(tl, ColBorder);
            MakeCompactBar(tl.transform, font, "HP", -28f, ColHP, out hud.hpFill, out hud.hpText);
            MakeCompactBar(tl.transform, font, "BAT", -62f, ColCyan, out hud.batteryFill, out hud.batteryText);

            var boost = MakePanel("FuelBoostBadge", go.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(408f, -46f), new Vector2(88f, 44f), ColPanel);
            AddOutline(boost, ColAmber);
            var bIcon = MakeImg("Icon", boost.transform, LoadIcon("icon_fuel_boost"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(28f, 28f));
            bIcon.preserveAspect = true;
            hud.fuelBoostText = MakeTMP("Timer", boost.transform, font, "20s", 16, TextAlignmentOptions.Center, ColAmber, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(46f, 28f));
            boost.SetActive(false);
            hud.fuelBoostBadge = boost;

            // Top-Center: Thin Compass Strip with Objective Marker
            var comp = MakePanel("HUD_Compass", go.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(440f, 38f), ColPanel);
            AddOutline(comp, ColBorder);
            comp.AddComponent<RectMask2D>();
            var marker = MakeTMP("ObjectiveMarker", comp.transform, font, "◆", 20, TextAlignmentOptions.Center, ColAmber, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            hud.compassMarker = marker.rectTransform;
            hud.compassHeadingText = MakeTMP("Heading", go.transform, font, "N   |   OBJECTIVE 80m", 14, TextAlignmentOptions.Center, ColTextSec, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(280f, 22f));

            // Bottom-Right: Weapon Icon + Ammo + 2 Quick-Slots
            var br = MakePanel("HUD_Weapon", go.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-190f, 68f), new Vector2(332f, 92f), ColPanel);
            AddOutline(br, ColBorder);
            hud.activeWeaponIcon = MakeImg("WeaponIcon", br.transform, LoadIcon("icon_sword"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(68f, 68f));
            hud.activeWeaponIcon.preserveAspect = true;
            hud.activeWeaponText = MakeTMP("WeaponName", br.transform, font, "UNARMED", 16, TextAlignmentOptions.Left, ColTextPri, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, null);
            hud.activeWeaponText.rectTransform.offsetMin = new Vector2(92f, -42f); hud.activeWeaponText.rectTransform.offsetMax = new Vector2(-14f, -14f);
            hud.activeWeaponText.fontStyle = FontStyles.Bold;
            hud.ammoText = MakeTMP("AmmoText", br.transform, font, "FIND RIFLE", 22, TextAlignmentOptions.Left, ColAmber, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, null);
            hud.ammoText.rectTransform.offsetMin = new Vector2(92f, 14f); hud.ammoText.rectTransform.offsetMax = new Vector2(-14f, 48f);

            // 2 Quick-slot icon tiles left of weapon panel
            var qCell = MakePanel("QuickCell", go.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-416f, 56f), new Vector2(68f, 68f), ColPanel);
            AddOutline(qCell, ColBorder);
            MakeImg("Icon", qCell.transform, LoadIcon("icon_battery_cell"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(40f, 40f)).preserveAspect = true;
            MakeTMP("Key", qCell.transform, font, "Q", 11, TextAlignmentOptions.TopLeft, ColAmber, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -10f), new Vector2(18f, 18f));
            hud.quickCellCount = MakeTMP("Qty", qCell.transform, font, "x3", 13, TextAlignmentOptions.BottomRight, ColTextPri, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(30f, 18f));

            var qFuel = MakePanel("QuickFuel", go.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-496f, 56f), new Vector2(68f, 68f), ColPanel);
            AddOutline(qFuel, ColBorder);
            MakeImg("Icon", qFuel.transform, LoadIcon("icon_plasma_fuel"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(40f, 40f)).preserveAspect = true;
            MakeTMP("Key", qFuel.transform, font, "F", 11, TextAlignmentOptions.TopLeft, ColAmber, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -10f), new Vector2(18f, 18f));
            hud.quickFuelCount = MakeTMP("Qty", qFuel.transform, font, "x3", 13, TextAlignmentOptions.BottomRight, ColTextPri, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(30f, 18f));

            // Center-Bottom Pickup Prompt & Toast
            hud.promptRoot = MakePanel("HUD_Prompt", go.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(420f, 46f), ColPanel);
            AddOutline(hud.promptRoot, ColAmber);
            hud.promptText = MakeTMP("PromptText", hud.promptRoot.transform, font, "[E] Pick Up", 18, TextAlignmentOptions.Center, ColTextPri, Vector2.zero, Vector2.one);
            hud.promptRoot.SetActive(false);

            hud.toastText = MakeTMP("HUD_Toast", go.transform, font, "", 20, TextAlignmentOptions.Center, ColAmber, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(680f, 34f));

            // Minimal tab hint bottom-left
            MakeTMP("MenuHint", go.transform, font, "[TAB / I] MENU", 14, TextAlignmentOptions.Left, ColTextSec, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(106f, 28f), new Vector2(160f, 24f));

            // Off-Head Aim Crosshair (shifted cleanly RIGHT and ABOVE character head!)
            var ch = new GameObject("Aim_Crosshair");
            ch.transform.SetParent(go.transform, false);
            var chRt = ch.AddComponent<RectTransform>();
            chRt.anchorMin = chRt.anchorMax = new Vector2(0.5f, 0.5f);
            chRt.anchoredPosition = new Vector2(52f, 44f);
            chRt.sizeDelta = new Vector2(38f, 38f);
            MakeTick(ch.transform, new Vector2(0f, 11f), new Vector2(2f, 9f));
            MakeTick(ch.transform, new Vector2(0f, -11f), new Vector2(2f, 9f));
            MakeTick(ch.transform, new Vector2(11f, 0f), new Vector2(9f, 2f));
            MakeTick(ch.transform, new Vector2(-11f, 0f), new Vector2(9f, 2f));
            MakeTick(ch.transform, Vector2.zero, new Vector2(3f, 3f), ColAmber);
            ch.SetActive(false);
            hud.crosshairObj = ch;

            return hud;
        }

        private static Echoes.UI.UIManager BuildMainUICanvas(
            TMP_FontAsset font, PlayerStatsSO statsSO, PlayerInventory inv,
            FemaleRobotRifleController rifleCtrl, PlayerInteractor interactor, StarterAssetsInputs inputs,
            List<ItemDataSO> catalog, RenderTexture previewRT, GameObject previewStudio, Transform previewPivot,
            GameplayHUD hud, CanvasGroup hudGroup)
        {
            var rootGo = new GameObject("UI_Canvas");
            var canvas = rootGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = rootGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            rootGo.AddComponent<GraphicRaycaster>();

            var mgr = rootGo.AddComponent<Echoes.UI.UIManager>();
            mgr.statsSO = statsSO; mgr.hudGameplayGroup = hudGroup; mgr.previewStudioRoot = previewStudio;
            mgr.starterInputs = inputs; mgr.rifleCtrl = rifleCtrl; mgr.playerInventory = inv; mgr.playerInteractor = interactor;

            // Menu Root (dark subtle backdrop + persistent top/bottom bars + tab content)
            var menuRoot = MakePanel("Menu_Root", rootGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.08f, 0.86f));
            menuRoot.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            menuRoot.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            var menuCg = menuRoot.AddComponent<CanvasGroup>();
            mgr.menuRoot = menuRoot;
            mgr.menuRootGroup = menuCg;

            // --- TOP NAVIGATION BAR ---
            var topBar = MakePanel("Top_Bar", menuRoot.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, ColPanelSolid);
            topBar.GetComponent<RectTransform>().offsetMin = new Vector2(0f, -76f);
            topBar.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            AddOutline(topBar, ColBorder);

            var title = MakeTMP("GameTitle", topBar.transform, font, "ECHOES OF THE THOUSAND-YEAR THAW", 20, TextAlignmentOptions.Left, ColTextPri, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(265f, 0f), new Vector2(460f, 0f));
            title.fontStyle = FontStyles.Bold;

            var tabsBox = new GameObject("Tabs");
            tabsBox.transform.SetParent(topBar.transform, false);
            var tRt = tabsBox.AddComponent<RectTransform>();
            tRt.anchorMin = tRt.anchorMax = new Vector2(0.5f, 0.5f);
            tRt.sizeDelta = new Vector2(560f, 52f);
            var thlg = tabsBox.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 14f; thlg.childAlignment = TextAnchor.MiddleCenter;
            thlg.childControlWidth = false; thlg.childControlHeight = false;

            MakeBadge("LB", tabsBox.transform, font, 44f, 30f);
            string[] tabNames = { "INVENTORY", "MAP", "QUESTS" };
            mgr.tabButtons = new Button[3];
            mgr.tabUnderlines = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var btn = MakeButton($"Tab_{tabNames[i]}", tabsBox.transform, font, tabNames[i], new Vector2(138f, 44f), new Color(0.11f, 0.14f, 0.17f, 0.9f), ColBorder, 16);
                var ul = MakePanel("Underline", btn.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f), i == 0 ? ColAmber : Color.clear).GetComponent<Image>();
                ul.rectTransform.offsetMin = Vector2.zero; ul.rectTransform.offsetMax = new Vector2(0f, 3f);
                mgr.tabButtons[i] = btn;
                mgr.tabUnderlines[i] = ul;
            }
            MakeBadge("RB", tabsBox.transform, font, 44f, 30f);

            // Top-Right resource readouts
            var resBox = new GameObject("Resources");
            resBox.transform.SetParent(topBar.transform, false);
            var rRt = resBox.AddComponent<RectTransform>();
            rRt.anchorMin = new Vector2(1f, 0f); rRt.anchorMax = new Vector2(1f, 1f);
            rRt.anchoredPosition = new Vector2(-240f, 0f); rRt.sizeDelta = new Vector2(440f, 0f);
            var rhlg = resBox.AddComponent<HorizontalLayoutGroup>();
            rhlg.spacing = 22f; rhlg.childAlignment = TextAnchor.MiddleRight;
            rhlg.childControlWidth = false; rhlg.childControlHeight = false;
            mgr.topScrapText = MakeTMP("Scrap", resBox.transform, font, "SCRAP  15", 15, TextAlignmentOptions.Right, ColTextSec, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(126f, 32f));
            mgr.topCoreDataText = MakeTMP("CoreData", resBox.transform, font, "CORE DATA  50", 15, TextAlignmentOptions.Right, ColTextSec, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(142f, 32f));
            mgr.topBatteryText = MakeTMP("Battery", resBox.transform, font, "BATTERY  35%", 15, TextAlignmentOptions.Right, ColTextSec, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 32f));

            // --- BOTTOM CONTROL BAR ---
            var botBar = MakePanel("Bottom_Bar", menuRoot.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero, ColPanelSolid);
            botBar.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            botBar.GetComponent<RectTransform>().offsetMax = new Vector2(0f, 52f);
            AddOutline(botBar, ColBorder);
            mgr.bottomPromptText = MakeTMP("Prompts", botBar.transform, font,
                "[A / Enter] Equip / Upgrade     [X] Use Slot     [Q / E] Switch Tab     [B / Esc] Close",
                15, TextAlignmentOptions.Center, ColTextSec, Vector2.zero, Vector2.one);

            // --- TAB CONTENT AREA ---
            var contentArea = new GameObject("Tab_Content");
            contentArea.transform.SetParent(menuRoot.transform, false);
            var cRt = contentArea.AddComponent<RectTransform>();
            cRt.anchorMin = Vector2.zero; cRt.anchorMax = Vector2.one;
            cRt.offsetMin = new Vector2(36f, 68f); cRt.offsetMax = new Vector2(-36f, -92f);

            var invPanel = BuildInventoryPanel(contentArea.transform, font, statsSO, inv, rifleCtrl, catalog, previewRT, previewPivot, out var invUI);
            var mapPanel = BuildMapPanel(contentArea.transform, font, hud, out var mapUI);
            var questPanel = BuildQuestsPanel(contentArea.transform, font, mapUI);

            mgr.tabGroups = new[] { invPanel, mapPanel, questPanel };
            mgr.inventoryUI = invUI;
            mgr.mapUI = mapUI;

            menuRoot.SetActive(false);
            return mgr;
        }

        private static CanvasGroup BuildInventoryPanel(
            Transform parent, TMP_FontAsset font, PlayerStatsSO statsSO, PlayerInventory inv,
            FemaleRobotRifleController rifleCtrl, List<ItemDataSO> catalog,
            RenderTexture previewRT, Transform previewPivot, out InventoryUI ui)
        {
            var panel = new GameObject("Panel_Inventory");
            panel.transform.SetParent(parent, false);
            var prt = panel.AddComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
            var cg = panel.AddComponent<CanvasGroup>();
            ui = panel.AddComponent<InventoryUI>();
            ui.statsSO = statsSO; ui.playerInventory = inv; ui.rifleCtrl = rifleCtrl; ui.itemCatalog = catalog;

            var hlg = panel.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = true;

            // --- LEFT COLUMN: Progression + 4 Stats + 4x3 Grid + Tooltip (540px locked) ---
            var left = MakeCol("Col_Left_Progression", panel.transform, 540f);
            var lVlg = left.AddComponent<VerticalLayoutGroup>();
            lVlg.spacing = 14f; lVlg.childControlWidth = true; lVlg.childControlHeight = false;
            lVlg.childForceExpandWidth = true; lVlg.childForceExpandHeight = false;

            // Progression Card
            var prog = MakePanel("Card_Progression", left.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 356f), ColPanel);
            var progLe = prog.AddComponent<LayoutElement>(); progLe.preferredHeight = 356f; progLe.minHeight = 356f; progLe.flexibleHeight = 0f;
            AddOutline(prog, ColBorder);
            var pv = prog.AddComponent<VerticalLayoutGroup>();
            pv.padding = new RectOffset(20, 20, 16, 16); pv.spacing = 10f;
            pv.childControlWidth = true; pv.childControlHeight = false; pv.childForceExpandWidth = true;

            MakeSectionHeader("LEVELING & RPG PROGRESSION", prog.transform, font, 24f);
            ui.levelXpText = MakeFlowTMP("LevelXP", prog.transform, font, "LEVEL 01 CYBORG  //  XP: 0 / 100", 17, ColTextPri, 24f, true);
            var xpBg = MakePanel("XP_Bg", prog.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 14f), new Color(0.05f, 0.07f, 0.09f, 1f));
            xpBg.AddComponent<LayoutElement>().preferredHeight = 14f;
            var xpFillGo = new GameObject("XP_Fill"); xpFillGo.transform.SetParent(xpBg.transform, false);
            var xfrt = xpFillGo.AddComponent<RectTransform>(); xfrt.anchorMin = Vector2.zero; xfrt.anchorMax = Vector2.one; xfrt.offsetMin = new Vector2(2f, 2f); xfrt.offsetMax = new Vector2(-2f, -2f);
            ui.xpFill = xpFillGo.AddComponent<Image>(); ui.xpFill.color = ColAmber; ui.xpFill.type = Image.Type.Filled; ui.xpFill.fillMethod = Image.FillMethod.Horizontal;

            ui.levelUpButton = MakeButton("BtnLevelUp", prog.transform, font, "1 CORE POINT  //  LEVEL UP", new Vector2(0f, 38f), ColAmberDark, ColAmber, 15);
            ui.levelUpButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 38f;
            ui.levelUpButtonLabel = ui.levelUpButton.GetComponentInChildren<TMP_Text>();
            ui.levelUpButtonLabel.color = ColAmber;

            MakeStatRow(prog.transform, font, "Chassis Integrity", out ui.chassisValText, out ui.btnPlusChassis);
            MakeStatRow(prog.transform, font, "Core Capacity", out ui.coreValText, out ui.btnPlusCore);
            MakeStatRow(prog.transform, font, "Servo Output", out ui.servoValText, out ui.btnPlusServo);
            MakeStatRow(prog.transform, font, "Targeting Cal.", out ui.targetingValText, out ui.btnPlusTargeting);

            // 4x3 Inventory Grid + Tooltip Card
            var bag = MakePanel("Card_BagGrid", left.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 520f), ColPanel);
            var bagLe = bag.AddComponent<LayoutElement>(); bagLe.preferredHeight = 520f; bagLe.minHeight = 460f; bagLe.flexibleHeight = 1f;
            AddOutline(bag, ColBorder);
            var bv = bag.AddComponent<VerticalLayoutGroup>();
            bv.padding = new RectOffset(20, 20, 16, 16); bv.spacing = 14f;
            bv.childControlWidth = true; bv.childControlHeight = false; bv.childForceExpandWidth = true;

            MakeSectionHeader("INVENTORY / SCRAP BAG", bag.transform, font, 24f);

            var gridGo = new GameObject("Grid_4x3");
            gridGo.transform.SetParent(bag.transform, false);
            var gLe = gridGo.AddComponent<LayoutElement>(); gLe.preferredHeight = 278f; gLe.minHeight = 278f; gLe.flexibleHeight = 0f;
            var glg = gridGo.AddComponent<GridLayoutGroup>();
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;
            glg.cellSize = new Vector2(116f, 84f);
            glg.spacing = new Vector2(12f, 12f);

            ui.slotButtons = new Button[12];
            ui.slotIcons = new Image[12];
            ui.slotQtyTexts = new TMP_Text[12];
            ui.slotSelectBorders = new Image[12];

            // Build reusable slot prefab once
            var slotSample = MakeSlotObject(gridGo.transform, font, 0);
            var slotPrefab = PrefabUtility.SaveAsPrefabAsset(slotSample, $"{PrefabsDir}/InventorySlot.prefab");
            UnityEngine.Object.DestroyImmediate(slotSample);

            for (int i = 0; i < 12; i++)
            {
                var sGo = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab, gridGo.transform);
                sGo.name = $"Slot_{i}";
                ui.slotButtons[i] = sGo.GetComponent<Button>();
                ui.slotSelectBorders[i] = sGo.transform.Find("SelectBorder").GetComponent<Image>();
                ui.slotIcons[i] = sGo.transform.Find("Icon").GetComponent<Image>();
                ui.slotQtyTexts[i] = sGo.transform.Find("Qty").GetComponent<TMP_Text>();
            }

            // Tooltip Box below 4x3 grid (zero overlap!)
            var tip = MakePanel("Tooltip_Box", bag.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 112f), ColCard);
            var tipLe = tip.AddComponent<LayoutElement>(); tipLe.preferredHeight = 112f; tipLe.minHeight = 112f; tipLe.flexibleHeight = 0f;
            AddOutline(tip, ColBorder);
            ui.tooltipTitle = MakeTMP("Title", tip.transform, font, "ITEM", 17, TextAlignmentOptions.Left, ColTextPri, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, null);
            ui.tooltipTitle.rectTransform.offsetMin = new Vector2(16f, -36f); ui.tooltipTitle.rectTransform.offsetMax = new Vector2(-132f, -12f);
            ui.tooltipTitle.fontStyle = FontStyles.Bold;
            ui.tooltipDesc = MakeTMP("Desc", tip.transform, font, "", 14, TextAlignmentOptions.TopLeft, ColTextSec, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, null);
            ui.tooltipDesc.rectTransform.offsetMin = new Vector2(16f, 12f); ui.tooltipDesc.rectTransform.offsetMax = new Vector2(-132f, -40f);
            ui.tooltipUseButton = MakeButton("BtnUse", tip.transform, font, "USE ITEM", new Vector2(106f, 40f), ColAmberDark, ColAmber, 14);
            var urt = ui.tooltipUseButton.GetComponent<RectTransform>();
            urt.anchorMin = urt.anchorMax = new Vector2(1f, 0.5f); urt.anchoredPosition = new Vector2(-66f, 0f);
            ui.tooltipUseLabel = ui.tooltipUseButton.GetComponentInChildren<TMP_Text>();
            ui.tooltipUseLabel.color = ColAmber;

            // --- CENTER COLUMN: Clean Live 3D Character Preview (locked flexible center ~720px) ---
            var center = MakePanel("Col_Center_Preview", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color32(0x0E, 0x14, 0x19, 0xFF));
            var cenLe = center.AddComponent<LayoutElement>(); cenLe.minWidth = 600f; cenLe.preferredWidth = 720f; cenLe.flexibleWidth = 1f;
            AddOutline(center, ColBorder);
            center.AddComponent<RectMask2D>();
            var rawGo = new GameObject("Preview_RawImage");
            rawGo.transform.SetParent(center.transform, false);
            var rawRt = rawGo.AddComponent<RectTransform>();
            rawRt.anchorMin = Vector2.zero; rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = new Vector2(6f, 6f); rawRt.offsetMax = new Vector2(-6f, -6f);
            var rawImg = rawGo.AddComponent<RawImage>();
            rawImg.texture = previewRT;
            var arf = rawGo.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 512f / 768f;
            var tt = rawGo.AddComponent<CharacterPreviewTurntable>();
            tt.previewTarget = previewPivot;

            // --- RIGHT COLUMN: Equipped Gear & 3 Quick-Use Consumables (540px locked) ---
            var right = MakePanel("Col_Right_Gear", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(540f, 0f), ColPanel);
            var rLe = right.AddComponent<LayoutElement>(); rLe.minWidth = 540f; rLe.preferredWidth = 540f; rLe.flexibleWidth = 0f;
            AddOutline(right, ColBorder);
            var rv = right.AddComponent<VerticalLayoutGroup>();
            rv.padding = new RectOffset(22, 22, 18, 18); rv.spacing = 14f;
            rv.childControlWidth = true; rv.childControlHeight = false; rv.childForceExpandWidth = true;

            MakeSectionHeader("EQUIPPED GEAR & WEAPONS", right.transform, font, 28f);

            // Melee 1 (active)
            var mCard = MakeWeaponCard(right.transform, font, "Melee_Active", LoadIcon("icon_sword"), "ORDINARY STEEL SWORD", "DMG: 22  |  SPEED: FAST\nSpecial: Dash Thrust", ColAmber, false, out ui.meleeIcon, out ui.meleeTitle, out ui.meleeStats);
            // Locked Melee Previews
            MakeLockedRow(right.transform, font, LoadIcon("icon_greatsword"), "GREATSWORD", "Locked — Requires 800 Scrap (Death Valley)");
            MakeLockedRow(right.transform, font, LoadIcon("icon_warhammer"), "WAR HAMMER", "Locked — Dead Forest / Toxic Swamp");

            // Ranged Weapon Card
            MakeWeaponCard(right.transform, font, "Ranged_Active", LoadIcon("icon_carbine"), "SERVICE CARBINE (M4)", "Pick up the rifle inside the Stasis Bay.", ColBorder, false, out ui.rangedIcon, out ui.rangedTitle, out ui.rangedStats);

            MakeSectionHeader("POWER & CONSUMABLE SLOTS", right.transform, font, 26f);

            ui.quickIcons = new Image[3];
            ui.quickTitles = new TMP_Text[3];
            ui.quickCounts = new TMP_Text[3];
            ui.quickUseButtons = new Button[3];
            (string icon, string label, string sub)[] qs = {
                ("icon_battery_cell", "Lithium-Ion Cell", "Restores +50 Battery"),
                ("icon_plasma_fuel", "Plasma Fuel", "+35% Overclock DMG Boost"),
                ("icon_bio_fuel", "Bio-Fuel", "+20% Melee & Ranged Impact"),
            };
            for (int i = 0; i < 3; i++)
            {
                var qRow = MakePanel($"Quick_{i}", right.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 82f), ColCard);
                qRow.AddComponent<LayoutElement>().preferredHeight = 82f;
                AddOutline(qRow, ColBorder);
                ui.quickIcons[i] = MakeImg("Icon", qRow.transform, LoadIcon(qs[i].icon), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(54f, 54f));
                ui.quickIcons[i].preserveAspect = true;
                ui.quickTitles[i] = MakeTMP("Title", qRow.transform, font, qs[i].label, 17, TextAlignmentOptions.Left, ColTextPri, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, null);
                ui.quickTitles[i].rectTransform.offsetMin = new Vector2(88f, -38f); ui.quickTitles[i].rectTransform.offsetMax = new Vector2(-150f, -12f);
                ui.quickTitles[i].fontStyle = FontStyles.Bold;
                var qSub = MakeTMP("Sub", qRow.transform, font, qs[i].sub, 13, TextAlignmentOptions.Left, ColTextSec, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, null);
                qSub.rectTransform.offsetMin = new Vector2(88f, 14f); qSub.rectTransform.offsetMax = new Vector2(-150f, 40f);
                ui.quickCounts[i] = MakeTMP("Qty", qRow.transform, font, "x0", 16, TextAlignmentOptions.Center, ColAmber, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-118f, 0f), new Vector2(48f, 28f));
                ui.quickUseButtons[i] = MakeButton("BtnUse", qRow.transform, font, "USE", new Vector2(72f, 36f), ColAmberDark, ColAmber, 14);
                var brt = ui.quickUseButtons[i].GetComponent<RectTransform>();
                brt.anchorMin = brt.anchorMax = new Vector2(1f, 0.5f); brt.anchoredPosition = new Vector2(-52f, 0f);
                ui.quickUseButtons[i].GetComponentInChildren<TMP_Text>().color = ColAmber;
            }

            return cg;
        }

        private static CanvasGroup BuildMapPanel(Transform parent, TMP_FontAsset font, GameplayHUD hud, out MapUI ui)
        {
            var panel = new GameObject("Panel_Map");
            panel.transform.SetParent(parent, false);
            var prt = panel.AddComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
            var cg = panel.AddComponent<CanvasGroup>();
            ui = panel.AddComponent<MapUI>();
            ui.gameplayHUD = hud;

            var hlg = panel.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = true;

            // --- LEFT COLUMN: Region Progress + 4-Icon Legend (350px locked) ---
            var left = MakePanel("Col_Map_Left", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(350f, 0f), ColPanel);
            var mlLe = left.AddComponent<LayoutElement>(); mlLe.minWidth = 350f; mlLe.preferredWidth = 350f; mlLe.flexibleWidth = 0f;
            AddOutline(left, ColBorder);
            var lv = left.AddComponent<VerticalLayoutGroup>();
            lv.padding = new RectOffset(22, 22, 20, 20); lv.spacing = 16f;
            lv.childControlWidth = true; lv.childControlHeight = false; lv.childForceExpandWidth = true;

            MakeSectionHeader("PHASE 1 — REGIONS", left.transform, font, 28f);
            MakeFlowTMP("Regions", left.transform, font,
                "<color=#E09F3E>●</color>  <b>Biome 1: Spaceship Bunker</b>\n     <color=#6CB856>Active — Stasis Bay</color>\n\n" +
                "<color=#8E9AA4>●</color>  <b>Biome 2: Rocky Canyon</b>\n     <color=#8E9AA4>42% — Nomad Camp & Arena</color>\n\n" +
                "<color=#2E3A44>●</color>  <b>Biome 3: Dead Forest & Swamp</b>\n     <color=#C44434>Locked</color>",
                16, ColTextPri, 220f);

            MakeSectionHeader("MAP LEGEND", left.transform, font, 28f);
            (string icon, string label)[] leg = {
                ("pin_player", "Player Position"),
                ("pin_boss", "Boss Arena"),
                ("pin_vendor", "Nomad Street Vendor"),
                ("pin_battery", "Battery Station"),
            };
            foreach (var l in leg)
            {
                var row = new GameObject($"Legend_{l.label}");
                row.transform.SetParent(left.transform, false);
                row.AddComponent<LayoutElement>().preferredHeight = 44f;
                var img = MakeImg("Icon", row.transform, LoadIcon(l.icon), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(34f, 34f));
                img.preserveAspect = true;
                MakeTMP("Label", row.transform, font, l.label, 16, TextAlignmentOptions.Left, ColTextPri, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, null).rectTransform.offsetMin = new Vector2(52f, 0f);
            }

            // --- CENTER COLUMN: Masked ScrollRect Tactical Map + Pins + Zoom + Info Card (~1050px!) ---
            var center = MakePanel("Col_Map_Viewport", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ColPanelSolid);
            var mcLe = center.AddComponent<LayoutElement>(); mcLe.minWidth = 760f; mcLe.preferredWidth = 1040f; mcLe.flexibleWidth = 1f;
            AddOutline(center, ColBorder);

            var scrollGo = new GameObject("Map_ScrollRect");
            scrollGo.transform.SetParent(center.transform, false);
            var sRt = scrollGo.AddComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero; sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(10f, 10f); sRt.offsetMax = new Vector2(-10f, -10f);
            scrollGo.AddComponent<RectMask2D>();
            var sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = true; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped;

            var content = new GameObject("Map_Content");
            content.transform.SetParent(scrollGo.transform, false);
            var mapRt = content.AddComponent<RectTransform>();
            mapRt.anchorMin = mapRt.anchorMax = new Vector2(0.5f, 0.5f);
            mapRt.sizeDelta = new Vector2(960f, 960f);
            var mapImg = content.AddComponent<Image>();
            mapImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(MapPath);
            mapImg.preserveAspect = true;
            sr.content = mapRt;
            ui.mapContent = mapRt;

            // Reusable MapPin prefab
            var pinSpecs = new (string name, string status, string desc, Vector3 world, string icon, bool locked)[] {
                ("Stasis Bay", "DISCOVERED", "Buried colony-ship hibernation deck. Recover your rifle here.", new Vector3(256, 10, 76), "pin_stasis", false),
                ("Boss 1: Cavern Gatekeeper", "ACTIVE OBJECTIVE", "Unit-09 quadrupedal mech blocking the cavern mouth.", new Vector3(256, 12, 158), "pin_boss", false),
                ("Nomad Street Vendor", "CAMP", "Trade salvaged scrap for power cells, fuel & upgrades.", new Vector3(232, 14, 228), "pin_vendor", false),
                ("Canyon Battery Station", "ACTIVE", "Emergency solar relay generator for full chassis recharge.", new Vector3(258, 14, 254), "pin_battery", false),
                ("Boss 2: Sand-Reaper", "DANGER", "Heavily armored mining cyborg with twin drill arms.", new Vector3(268, 14, 298), "pin_boss", false),
                ("Boss 3: Mire-Stalker", "LOCKED", "Deep inside the sunken toxic swamp structure.", new Vector3(256, 9, 420), "pin_boss", true),
            };

            ui.pins = new MapPinData[pinSpecs.Length];
            for (int i = 0; i < pinSpecs.Length; i++)
            {
                var ps = pinSpecs[i];
                var pinGo = MakePanel($"Pin_{i}", mapRt, new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2((ps.world.x / 512f) * 960f, (ps.world.z / 512f) * 960f), new Vector2(46f, 46f), Color.clear);
                var pBtn = pinGo.AddComponent<Button>();
                var pImg = pinGo.GetComponent<Image>();
                pImg.sprite = LoadIcon(ps.icon); pImg.color = ps.locked ? new Color(0.6f, 0.6f, 0.6f, 0.7f) : Color.white;
                pImg.preserveAspect = true;
                var lbl = MakeTMP("Lbl", pinGo.transform, font, ps.name, 13, TextAlignmentOptions.Center, ps.locked ? ColTextSec : ColTextPri, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -18f), new Vector2(210f, 22f));
                lbl.fontStyle = FontStyles.Bold;

                if (i == 0) PrefabUtility.SaveAsPrefabAsset(pinGo, $"{PrefabsDir}/MapPin.prefab");

                ui.pins[i] = new MapPinData
                {
                    pinName = ps.name, statusLabel = ps.status, description = ps.desc,
                    worldPosition = ps.world, isLocked = ps.locked, button = pBtn
                };
            }

            // Player marker on map
            var pl = MakeImg("PlayerMarker", mapRt, LoadIcon("pin_player"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2((256f / 512f) * 960f, (88f / 512f) * 960f), new Vector2(36f, 36f));
            pl.preserveAspect = true;

            // Zoom buttons
            ui.btnZoomIn = MakeButton("BtnZoomIn", center.transform, font, "+", new Vector2(44f, 44f), ColPanel, ColBorder, 24);
            var zi = ui.btnZoomIn.GetComponent<RectTransform>(); zi.anchorMin = zi.anchorMax = new Vector2(1f, 1f); zi.anchoredPosition = new Vector2(-38f, -38f);
            ui.btnZoomOut = MakeButton("BtnZoomOut", center.transform, font, "−", new Vector2(44f, 44f), ColPanel, ColBorder, 24);
            var zo = ui.btnZoomOut.GetComponent<RectTransform>(); zo.anchorMin = zo.anchorMax = new Vector2(1f, 1f); zo.anchoredPosition = new Vector2(-38f, -90f);

            // Floating Pin Info Card (bottom-left of map viewport)
            var info = MakePanel("Pin_Info_Card", center.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(198f, 108f), new Vector2(360f, 178f), ColPanel);
            AddOutline(info, ColAmber);
            var iv = info.AddComponent<VerticalLayoutGroup>();
            iv.padding = new RectOffset(16, 16, 14, 14); iv.spacing = 6f;
            iv.childControlWidth = true; iv.childControlHeight = false;
            ui.pinTitleText = MakeFlowTMP("Title", info.transform, font, "Pin", 18, ColTextPri, 26f, true);
            ui.pinStatusText = MakeFlowTMP("Status", info.transform, font, "ACTIVE", 13, ColAmber, 20f);
            ui.pinDescText = MakeFlowTMP("Desc", info.transform, font, "Details", 14, ColTextSec, 56f);
            ui.pinTrackButton = MakeButton("BtnTrack", info.transform, font, "SET WAYPOINT", new Vector2(0f, 34f), ColAmberDark, ColAmber, 14);
            ui.pinTrackButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            ui.pinTrackButton.GetComponentInChildren<TMP_Text>().color = ColAmber;
            info.SetActive(false);
            ui.pinInfoRoot = info;

            // --- RIGHT COLUMN: Active Main Quest + Side Quest (390px locked) ---
            var right = MakePanel("Col_Map_Quests", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(390f, 0f), ColPanel);
            var mrLe = right.AddComponent<LayoutElement>(); mrLe.minWidth = 390f; mrLe.preferredWidth = 390f; mrLe.flexibleWidth = 0f;
            AddOutline(right, ColBorder);
            var rv = right.AddComponent<VerticalLayoutGroup>();
            rv.padding = new RectOffset(22, 22, 20, 20); rv.spacing = 18f;
            rv.childControlWidth = true; rv.childControlHeight = false; rv.childForceExpandWidth = true;

            MakeSectionHeader("ACTIVE MISSION", right.transform, font, 28f);
            var mq = MakePanel("MainQuestCard", right.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 340f), ColCard);
            mq.AddComponent<LayoutElement>().preferredHeight = 340f;
            AddOutline(mq, ColAmber);
            ui.mainQuestSummary = MakeTMP("Text", mq.transform, font, "", 16, TextAlignmentOptions.TopLeft, ColTextPri, Vector2.zero, Vector2.one);
            ui.mainQuestSummary.rectTransform.offsetMin = new Vector2(18f, 18f); ui.mainQuestSummary.rectTransform.offsetMax = new Vector2(-18f, -18f);
            ui.mainQuestSummary.lineSpacing = 12f;

            var sq = MakePanel("SideQuestCard", right.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 178f), ColCard);
            sq.AddComponent<LayoutElement>().preferredHeight = 178f;
            AddOutline(sq, ColBorder);
            ui.sideQuestSummary = MakeTMP("Text", sq.transform, font, "", 15, TextAlignmentOptions.TopLeft, ColTextPri, Vector2.zero, Vector2.one);
            ui.sideQuestSummary.rectTransform.offsetMin = new Vector2(18f, 16f); ui.sideQuestSummary.rectTransform.offsetMax = new Vector2(-18f, -16f);
            ui.sideQuestSummary.lineSpacing = 10f;

            return cg;
        }

        private static CanvasGroup BuildQuestsPanel(Transform parent, TMP_FontAsset font, MapUI mapUI)
        {
            var panel = new GameObject("Panel_Quests");
            panel.transform.SetParent(parent, false);
            var prt = panel.AddComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
            var cg = panel.AddComponent<CanvasGroup>();

            var hlg = panel.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 28f; hlg.padding = new RectOffset(40, 40, 30, 30);
            hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            var mainCard = MakePanel("MainQuest_Detail", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ColPanel);
            AddOutline(mainCard, ColAmber);
            mapUI.questsTabMainText = MakeTMP("Text", mainCard.transform, font, "", 20, TextAlignmentOptions.TopLeft, ColTextPri, Vector2.zero, Vector2.one);
            mapUI.questsTabMainText.rectTransform.offsetMin = new Vector2(32f, 32f); mapUI.questsTabMainText.rectTransform.offsetMax = new Vector2(-32f, -32f);
            mapUI.questsTabMainText.lineSpacing = 16f;

            var sideCard = MakePanel("SideQuest_Detail", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ColPanel);
            AddOutline(sideCard, ColBorder);
            mapUI.questsTabSideText = MakeTMP("Text", sideCard.transform, font, "", 19, TextAlignmentOptions.TopLeft, ColTextPri, Vector2.zero, Vector2.one);
            mapUI.questsTabSideText.rectTransform.offsetMin = new Vector2(32f, 32f); mapUI.questsTabSideText.rectTransform.offsetMax = new Vector2(-32f, -32f);
            mapUI.questsTabSideText.lineSpacing = 16f;

            return cg;
        }

        // --- UI Primitives ---
        private static GameObject MakeCol(string name, Transform parent, float width)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<RectTransform>();
            var le = g.AddComponent<LayoutElement>();
            le.minWidth = width; le.preferredWidth = width; le.flexibleWidth = 0f;
            return g;
        }

        private static GameObject MakeSlotObject(Transform parent, TMP_FontAsset font, int idx)
        {
            var go = MakePanel($"Slot_{idx}", parent, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(116f, 84f), ColCard);
            go.AddComponent<Button>();
            var border = new GameObject("SelectBorder");
            border.transform.SetParent(go.transform, false);
            var brt = border.AddComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            var bImg = border.AddComponent<Image>();
            bImg.color = ColBorder;
            bImg.raycastTarget = false;
            // Inner mask fill so SelectBorder draws strictly as a crisp 2px rim!
            var inner = MakePanel("Inner", border.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ColCard);
            inner.GetComponent<RectTransform>().offsetMin = new Vector2(2f, 2f);
            inner.GetComponent<RectTransform>().offsetMax = new Vector2(-2f, -2f);
            inner.GetComponent<Image>().raycastTarget = false;
            var img = MakeImg("Icon", go.transform, null, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), new Vector2(58f, 58f));
            img.preserveAspect = true; img.enabled = false; img.raycastTarget = false;
            var q = MakeTMP("Qty", go.transform, font, "", 13, TextAlignmentOptions.BottomRight, ColAmber, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 10f), new Vector2(40f, 20f));
            q.raycastTarget = false;
            return go;
        }

        private static void MakeStatRow(Transform parent, TMP_FontAsset font, string label, out TMP_Text valText, out Button plusBtn)
        {
            var row = MakePanel($"Stat_{label}", parent, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 42f), ColCard);
            row.AddComponent<LayoutElement>().preferredHeight = 42f;
            AddOutline(row, ColBorder);
            valText = MakeTMP("Value", row.transform, font, label, 15, TextAlignmentOptions.Left, ColTextPri, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, null);
            valText.rectTransform.offsetMin = new Vector2(14f, 0f); valText.rectTransform.offsetMax = new Vector2(-52f, 0f);
            plusBtn = MakeButton("BtnPlus", row.transform, font, "+", new Vector2(36f, 34f), ColAmberDark, ColAmber, 20);
            var brt = plusBtn.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 0.5f); brt.anchoredPosition = new Vector2(-24f, 0f);
            plusBtn.GetComponentInChildren<TMP_Text>().color = ColAmber;
        }

        private static GameObject MakeWeaponCard(
            Transform parent, TMP_FontAsset font, string name, Sprite icon, string title, string stats,
            Color borderColor, bool locked, out Image iconImg, out TMP_Text titleTxt, out TMP_Text statsTxt)
        {
            var card = MakePanel(name, parent, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 112f), ColCard);
            card.AddComponent<LayoutElement>().preferredHeight = 112f;
            AddOutline(card, borderColor);
            iconImg = MakeImg("Icon", card.transform, icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(82f, 82f));
            iconImg.preserveAspect = true;
            titleTxt = MakeTMP("Title", card.transform, font, title, 18, TextAlignmentOptions.Left, ColTextPri, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, null);
            titleTxt.rectTransform.offsetMin = new Vector2(108f, -42f); titleTxt.rectTransform.offsetMax = new Vector2(-18f, -14f);
            titleTxt.fontStyle = FontStyles.Bold;
            statsTxt = MakeTMP("Stats", card.transform, font, stats, 14, TextAlignmentOptions.TopLeft, ColTextSec, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, null);
            statsTxt.rectTransform.offsetMin = new Vector2(108f, 12f); statsTxt.rectTransform.offsetMax = new Vector2(-18f, -44f);
            return card;
        }

        private static void MakeLockedRow(Transform parent, TMP_FontAsset font, Sprite icon, string title, string reason)
        {
            var row = MakePanel($"Locked_{title}", parent, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, 64f), new Color32(0x14, 0x19, 0x1E, 0xD0));
            row.AddComponent<LayoutElement>().preferredHeight = 64f;
            AddOutline(row, ColBorder);
            var ic = MakeImg("Icon", row.transform, icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(48f, 48f));
            ic.preserveAspect = true; ic.color = new Color(0.55f, 0.58f, 0.62f, 0.55f);
            MakeTMP("Title", row.transform, font, title, 15, TextAlignmentOptions.Left, ColTextSec, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, null).rectTransform.offsetMin = new Vector2(76f, -30f);
            MakeTMP("Reason", row.transform, font, reason, 12, TextAlignmentOptions.Left, new Color(0.75f, 0.38f, 0.32f, 0.9f), new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, null).rectTransform.offsetMin = new Vector2(76f, 10f);
            var lk = MakeImg("Lock", row.transform, LoadIcon("icon_lock"), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(26f, 26f));
            lk.preserveAspect = true;
        }

        private static void MakeSectionHeader(string text, Transform parent, TMP_FontAsset font, float h)
        {
            var t = MakeFlowTMP($"Hdr_{text}", parent, font, text, 14, ColAmber, h, true);
            t.characterSpacing = 4f;
        }

        private static void MakeBadge(string text, Transform parent, TMP_FontAsset font, float w, float h)
        {
            var g = MakePanel($"Badge_{text}", parent, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(w, h), ColCard);
            AddOutline(g, ColBorder);
            MakeTMP("Txt", g.transform, font, text, 12, TextAlignmentOptions.Center, ColTextSec, Vector2.zero, Vector2.one).fontStyle = FontStyles.Bold;
        }

        private static void MakeCompactBar(Transform parent, TMP_FontAsset font, string label, float yOff, Color col, out Image fill, out TMP_Text val)
        {
            MakeTMP($"{label}_Lbl", parent, font, label, 13, TextAlignmentOptions.Left, ColTextSec, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, yOff), new Vector2(40f, 22f)).fontStyle = FontStyles.Bold;
            var bg = MakePanel($"{label}_Bg", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(188f, yOff), new Vector2(256f, 20f), new Color(0.05f, 0.06f, 0.08f, 1f));
            var fg = new GameObject($"{label}_Fill"); fg.transform.SetParent(bg.transform, false);
            var frt = fg.AddComponent<RectTransform>(); frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = new Vector2(2f, 2f); frt.offsetMax = new Vector2(-2f, -2f);
            fill = fg.AddComponent<Image>(); fill.color = col; fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
            val = MakeTMP($"{label}_Val", bg.transform, font, "", 12, TextAlignmentOptions.Center, Color.white, Vector2.zero, Vector2.one);
        }

        private static GameObject MakePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color bg)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>(); rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            g.AddComponent<Image>().color = bg;
            return g;
        }

        private static void AddOutline(GameObject g, Color c)
        {
            // Razor-thin 1.5px non-overlapping edge frame (Unity's Outline component tints semi-transparent interiors!)
            void Edge(string n, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
            {
                var eg = new GameObject($"_B_{n}");
                eg.transform.SetParent(g.transform, false);
                var rt = eg.AddComponent<RectTransform>();
                rt.anchorMin = aMin; rt.anchorMax = aMax;
                rt.offsetMin = oMin; rt.offsetMax = oMax;
                var le = eg.AddComponent<LayoutElement>(); le.ignoreLayout = true;
                var im = eg.AddComponent<Image>(); im.color = c; im.raycastTarget = false;
            }
            Edge("T", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1.5f), Vector2.zero);
            Edge("B", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f));
            Edge("L", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(1.5f, 0f));
            Edge("R", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1.5f, 0f), Vector2.zero);
        }

        private static Image MakeImg(string name, Transform parent, Sprite sp, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>(); rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var im = g.AddComponent<Image>(); im.sprite = sp;
            return im;
        }

        private static TMP_Text MakeTMP(string name, Transform parent, TMP_FontAsset font, string text, int size, TextAlignmentOptions align, Color color, Vector2 aMin, Vector2 aMax, Vector2? pos = null, Vector2? sizeDelta = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>(); rt.anchorMin = aMin; rt.anchorMax = aMax;
            if (pos.HasValue) rt.anchoredPosition = pos.Value;
            if (sizeDelta.HasValue) rt.sizeDelta = sizeDelta.Value;
            else { rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
            var t = g.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text; t.fontSize = size; t.alignment = align; t.color = color;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        private static TMP_Text MakeFlowTMP(string name, Transform parent, TMP_FontAsset font, string text, int size, Color color, float prefH, bool bold = false)
        {
            var t = MakeTMP(name, parent, font, text, size, TextAlignmentOptions.Left, color, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, prefH));
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = prefH;
            if (bold) t.fontStyle = FontStyles.Bold;
            return t;
        }

        private static Button MakeButton(string name, Transform parent, TMP_FontAsset font, string label, Vector2 size, Color bg, Color border, int fontSize)
        {
            var g = MakePanel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, bg);
            AddOutline(g, border);
            var b = g.AddComponent<Button>();
            var t = MakeTMP("Label", g.transform, font, label, fontSize, TextAlignmentOptions.Center, ColTextPri, Vector2.zero, Vector2.one);
            t.fontStyle = FontStyles.Bold;
            return b;
        }

        private static void MakeTick(Transform parent, Vector2 pos, Vector2 size, Color? col = null)
        {
            var g = new GameObject("Tick"); g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            g.AddComponent<Image>().color = col ?? new Color(0.95f, 0.95f, 0.95f, 0.92f);
        }
    }
}
