using System;
using System.IO;
using System.Linq;
using Echoes;
using StarterAssets;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Echoes.Builder
{
    public static class SetupWeaponsInventoryRPG
    {
        private const string ScenePath = "Assets/Echoes/Scenes/Phase1_Wasteland_Opening.unity";
        private const string M4SourcePath = "Assets/BigRookGames/_AssetPacks/Stylized Weapon Pack/M4 Scoped Assault Rifle/Prefabs/Assault_Rifle_M4.prefab";
        private const string WeaponPrefabDir = "Assets/Echoes/Weapons";
        private const string StandardizedM4Path = "Assets/Echoes/Weapons/Weapon_M4_ServiceRifle.prefab";
        private const string TmpFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        // Dark-Industrial Palette (matching bunker/cyborg aesthetic)
        private static readonly Color ColPanelBg = new Color(0.075f, 0.090f, 0.110f, 0.90f);
        private static readonly Color ColCardBg = new Color(0.115f, 0.135f, 0.160f, 0.94f);
        private static readonly Color ColBorder = new Color(0.45f, 0.36f, 0.20f, 0.85f);
        private static readonly Color ColHP = new Color(0.72f, 0.24f, 0.18f, 1f);
        private static readonly Color ColBattery = new Color(0.26f, 0.72f, 0.86f, 1f);
        private static readonly Color ColXP = new Color(0.80f, 0.60f, 0.22f, 1f);
        private static readonly Color ColTextMain = new Color(0.92f, 0.90f, 0.86f, 1f);
        private static readonly Color ColTextDim = new Color(0.62f, 0.66f, 0.70f, 1f);

        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder(WeaponPrefabDir))
            {
                Directory.CreateDirectory(WeaponPrefabDir);
                AssetDatabase.Refresh();
            }

            // 1. Build standardized swappable M4 weapon prefab (+Z forward, +Y up, grip at origin)
            var m4Prefab = BuildStandardizedM4Prefab();

            // 2. Open Phase 1 scene
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var player = GameObject.Find("Player_FemaleRobot");
            if (player == null)
                throw new Exception("Player_FemaleRobot not found in scene!");

            // Remove old hardcoded rifle child from RightHand if present
            var anim = player.GetComponent<Animator>();
            var rh = anim != null ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (rh != null)
            {
                var old = rh.Find("Equipped_M4_Rifle");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }

            // Ensure fixed WeaponMount child directly under Player_FemaleRobot
            var mountT = player.transform.Find("WeaponMount");
            if (mountT == null)
            {
                var mGo = new GameObject("WeaponMount");
                mGo.transform.SetParent(player.transform, false);
                mountT = mGo.transform;
            }
            mountT.localPosition = new Vector3(0.26f, 1.38f, 0.42f);
            mountT.localRotation = Quaternion.identity;
            mountT.gameObject.SetActive(false);

            // Attach/configure RPG, Inventory, Interactor & updated RifleController
            var stats = EnsureComp<PlayerRPGStats>(player);
            var inv = EnsureComp<PlayerInventory>(player);
            var interactor = EnsureComp<PlayerInteractor>(player);
            var rifleCtrl = EnsureComp<FemaleRobotRifleController>(player);
            var inputs = player.GetComponent<StarterAssetsInputs>();

            rifleCtrl.weaponMount = mountT;
            rifleCtrl.equippedRifle = null;
            rifleCtrl.equippedWeaponName = "UNARMED";
            rifleCtrl.hasWeaponOwned = false;
            rifleCtrl.hasRifle = false;
            rifleCtrl.isAiming = false;
            rifleCtrl.inputBlocked = false;
            rifleCtrl.upperBodyLayerIndex = 1;
            rifleCtrl.carryShoulderOffset = new Vector3(0.18f, -0.18f, 0.30f);
            rifleCtrl.carryEulerOffset = new Vector3(8f, -14f, 0f);
            rifleCtrl.aimShoulderOffset = new Vector3(0.20f, -0.04f, 0.30f);
            rifleCtrl.foregripDistance = 0.26f;
            interactor.interactRange = 2.0f;

            // 3. Place ground rifle pickup + starter RPG pickups inside Bunker & wire existing crates
            SetupWorldPickups(player.transform.position, m4Prefab);

            // 4. Build HUD + Inventory & RPG Leveling UI
            EnsureEventSystem();
            var hud = BuildHUDCanvas(stats, inv, interactor, rifleCtrl, inputs);

            // Force UI layout refresh & clean default hidden states
            EditorUtility.SetDirty(player);
            EditorUtility.SetDirty(hud);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[EchoesRPG] Setup complete! M4Prefab={StandardizedM4Path}, HUD={hud.name}");
        }

        private static GameObject BuildStandardizedM4Prefab()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(M4SourcePath);
            if (src == null)
                throw new Exception($"Missing M4 source prefab at {M4SourcePath}");

            var root = new GameObject("Weapon_M4_ServiceRifle");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * 0.22f;
            // Source prefab has -X = barrel muzzle, +Y = top rail UP; rotate +90 Y so +Z = muzzle, +Y = UP.
            model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            model.transform.localPosition = Vector3.zero;

            // Strip colliders so equipped rifle never interferes with physics/camera
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);

            // Measure bounds in root space and shift pistol grip to (0,0,0)
            var b = ComputeBounds(root);
            // Total Z length ~0.84m; stock extends ~0.27m behind grip, barrel ~0.57m ahead
            float shiftX = -b.center.x;
            float shiftZ = (-0.27f) - b.min.z;
            float shiftY = (-0.11f) - b.min.y;
            model.transform.localPosition = new Vector3(shiftX, shiftY, shiftZ);

            var finalB = ComputeBounds(root);
            Debug.Log($"[EchoesRPG] Standardized M4 bounds: min={finalB.min}, max={finalB.max}, size={finalB.size}");

            SetLayerRecursively(root, 2);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, StandardizedM4Path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static void SetupWorldPickups(Vector3 playerPos, GameObject m4Prefab)
        {
            var oldRoot = GameObject.Find("Echoes_Pickups");
            if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);
            var root = new GameObject("Echoes_Pickups");

            var floorObj = GameObject.Find("Bunker_Floor");
            float floorY = floorObj != null ? ComputeBounds(floorObj).max.y : 9.8f;

            // Hero Ground Weapon Pickup: M4 Service Rifle resting clearly in front of player inside Bunker!
            Vector3 gunSpot = new Vector3(playerPos.x + 0.55f, floorY + 0.08f, playerPos.z + 1.75f);
            var gunPickup = (GameObject)PrefabUtility.InstantiatePrefab(m4Prefab);
            gunPickup.name = "Pickup_M4_ServiceRifle";
            gunPickup.transform.SetParent(root.transform, true);
            gunPickup.transform.position = gunSpot;
            gunPickup.transform.rotation = Quaternion.Euler(0f, 35f, 82f); // resting naturally on its side on the floor grate
            var gb = ComputeBounds(gunPickup);
            gunPickup.transform.position += new Vector3(0f, (floorY + 0.02f) - gb.min.y, 0f);
            AddTrigger(gunPickup, 1.4f);
            var wpi = gunPickup.AddComponent<WorldPickupItem>();
            wpi.item = new InventoryItem
            {
                id = "weapon_m4_rifle",
                displayName = "M4 Service Rifle",
                description = "Pre-war colony security carbine. Press [R] to draw/holster, [RMB] to aim, [LMB] to fire.",
                category = ItemCategory.Weapon,
                quantity = 1,
                weaponPrefab = m4Prefab
            };

            // Subtle beacon point light on the ground rifle so player spots it immediately
            var gLightGo = new GameObject("Pickup_Rifle_Glow");
            gLightGo.transform.SetParent(gunPickup.transform, true);
            gLightGo.transform.position = gunPickup.transform.position + Vector3.up * 0.35f;
            var gl = gLightGo.AddComponent<Light>();
            gl.type = LightType.Point;
            gl.color = new Color(1.0f, 0.72f, 0.25f);
            gl.intensity = 2.6f;
            gl.range = 2.8f;

            // Starter RPG Salvage Core (+120 XP -> instant Level Up test!)
            var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "Bunker_Salvage_Core";
            core.transform.SetParent(root.transform, true);
            core.transform.position = new Vector3(playerPos.x - 1.35f, floorY + 0.16f, playerPos.z + 2.4f);
            core.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            core.transform.localScale = new Vector3(0.26f, 0.26f, 0.26f);
            var coreMatPath = "Assets/Echoes/Weapons/SalvageCore_Mat.mat";
            var coreMat = AssetDatabase.LoadAssetAtPath<Material>(coreMatPath);
            if (coreMat == null)
            {
                coreMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var c = new Color(0.28f, 0.85f, 1.0f, 1f);
                coreMat.SetColor("_BaseColor", c);
                coreMat.SetColor("_EmissionColor", c * 2.5f);
                coreMat.EnableKeyword("_EMISSION");
                AssetDatabase.CreateAsset(coreMat, coreMatPath);
            }
            core.GetComponent<Renderer>().sharedMaterial = coreMat;
            var coreCol = core.GetComponent<BoxCollider>();
            coreCol.isTrigger = true;
            coreCol.size = Vector3.one * 3.5f;
            var corePickup = core.AddComponent<WorldPickupItem>();
            corePickup.gentlySpin = true;
            corePickup.item = new InventoryItem
            {
                id = "core_salvage_01",
                displayName = "Pre-War Salvage Core",
                description = "Corrupted AI memory core. Use to gain +120 XP.",
                category = ItemCategory.SalvageCore,
                quantity = 1,
                xpValue = 120
            };

            // Attach glowing cell next to Armory crate
            var cell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cell.name = "Bunker_Battery_Cell";
            cell.transform.SetParent(root.transform, true);
            cell.transform.position = new Vector3(playerPos.x - 2.35f, floorY + 0.16f, playerPos.z + 1.9f);
            cell.transform.localScale = new Vector3(0.18f, 0.16f, 0.18f);
            var cellMatPath = "Assets/Echoes/Weapons/BatteryCell_Mat.mat";
            var cellMat = AssetDatabase.LoadAssetAtPath<Material>(cellMatPath);
            if (cellMat == null)
            {
                cellMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var c = new Color(0.88f, 0.65f, 0.22f, 1f);
                cellMat.SetColor("_BaseColor", c);
                cellMat.SetColor("_EmissionColor", c * 1.4f);
                cellMat.EnableKeyword("_EMISSION");
                AssetDatabase.CreateAsset(cellMat, cellMatPath);
            }
            cell.GetComponent<Renderer>().sharedMaterial = cellMat;
            var cellCol = cell.GetComponent<CapsuleCollider>();
            cellCol.isTrigger = true;
            var cellPickup = cell.AddComponent<WorldPickupItem>();
            cellPickup.item = new InventoryItem
            {
                id = "cell_lithium_ion",
                displayName = "Military Lithium-Ion Cell",
                description = "High-density charge cell. Restores +60 Core Battery.",
                category = ItemCategory.BatteryCell,
                quantity = 1,
                batteryRestore = 60f
            };

            // Wire existing bunker/exit/vendor pickups cleanly
            WireExistingPickup("Bunker_Armory_NaniteKit", new InventoryItem
            {
                id = "kit_nanite_repair", displayName = "Nanite Repair Kit",
                description = "Repairs +45 Chassis HP.", category = ItemCategory.RepairKit,
                quantity = 1, hpRestore = 45f
            });
            WireExistingPickup("Bunker_Armory_AmmoCrate", new InventoryItem
            {
                id = "ammo_rifle_30", displayName = "5.56mm Ammo Crate",
                description = "+30 Rifle Rounds.", category = ItemCategory.Ammo,
                quantity = 1, ammoAmount = 30
            });
            WireExistingPickup("Exit_Nanite_Kit", new InventoryItem
            {
                id = "kit_nanite_repair", displayName = "Nanite Repair Kit",
                description = "Repairs +45 Chassis HP.", category = ItemCategory.RepairKit,
                quantity = 1, hpRestore = 45f
            });
            WireExistingPickup("Exit_Ammo_Crate", new InventoryItem
            {
                id = "ammo_rifle_30", displayName = "5.56mm Ammo Crate",
                description = "+30 Rifle Rounds.", category = ItemCategory.Ammo,
                quantity = 1, ammoAmount = 30
            });
            WireExistingPickup("Vendor_Nanite", new InventoryItem
            {
                id = "kit_nanite_repair", displayName = "Nanite Repair Kit",
                description = "Repairs +45 Chassis HP.", category = ItemCategory.RepairKit,
                quantity = 1, hpRestore = 45f
            });
            WireExistingPickup("Vendor_Ammo", new InventoryItem
            {
                id = "ammo_rifle_30", displayName = "5.56mm Ammo Crate",
                description = "+30 Rifle Rounds.", category = ItemCategory.Ammo,
                quantity = 1, ammoAmount = 30
            });
        }

        private static void WireExistingPickup(string objName, InventoryItem item)
        {
            var go = GameObject.Find(objName);
            if (go == null) return;
            var w = go.GetComponent<WorldPickupItem>();
            if (w == null) w = go.AddComponent<WorldPickupItem>();
            w.item = item;
            if (go.GetComponent<SphereCollider>() == null) AddTrigger(go, 1.4f);
        }

        private static void AddTrigger(GameObject go, float radius)
        {
            var sc = go.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = radius;
        }

        private static void EnsureEventSystem()
        {
            var es = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }
            var old = es.GetComponent<StandaloneInputModule>();
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            if (es.GetComponent<InputSystemUIInputModule>() == null)
                es.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        private static EchoesHUDController BuildHUDCanvas(
            PlayerRPGStats stats,
            PlayerInventory inv,
            PlayerInteractor interactor,
            FemaleRobotRifleController rifleCtrl,
            StarterAssetsInputs inputs)
        {
            var old = GameObject.Find("Echoes_HUD_Canvas");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontPath);

            var canvasGo = new GameObject("Echoes_HUD_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var hud = canvasGo.AddComponent<EchoesHUDController>();
            hud.stats = stats;
            hud.inventory = inv;
            hud.interactor = interactor;
            hud.rifleCtrl = rifleCtrl;
            hud.starterInputs = inputs;

            // --- TOP OBJECTIVE & TOAST ---
            var topBar = CreatePanel("Top_Objective_Bar", canvasGo.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(680f, 44f), ColPanelBg);
            AddOutline(topBar, ColBorder);
            CreateTMP("ObjectiveText", topBar.transform, font, "BIOMETRIC PING: MIRA  |  14.2 KM NORTH  —  EXIT STASIS BAY", 18, TextAlignmentOptions.Center, ColXP, Vector2.zero, Vector2.one);

            hud.toastText = CreateTMP("ToastText", canvasGo.transform, font, "", 22, TextAlignmentOptions.Center, ColTextMain,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(720f, 38f));

            // --- BOTTOM-LEFT: STATUS & RPG BARS ---
            var bl = CreatePanel("Status_Cluster", canvasGo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(220f, 92f), new Vector2(390f, 146f), ColPanelBg);
            AddOutline(bl, ColBorder);

            hud.levelText = CreateTMP("LevelText", bl.transform, font, "LV. 1", 22, TextAlignmentOptions.Left, ColXP,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(66f, -22f), new Vector2(100f, 30f));
            hud.levelText.fontStyle = FontStyles.Bold;

            hud.skillPointBadge = CreateTMP("SkillPointBadge", bl.transform, font, "+1 PT", 15, TextAlignmentOptions.Right, ColBattery,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-62f, -22f), new Vector2(100f, 26f));

            BuildBar(bl.transform, font, "HP", -52f, ColHP, out hud.hpFill, out hud.hpText);
            BuildBar(bl.transform, font, "BAT", -82f, ColBattery, out hud.batteryFill, out hud.batteryText);
            BuildBar(bl.transform, font, "XP", -110f, ColXP, out hud.xpFill, out hud.xpText, 14f);

            hud.scrapFuelText = CreateTMP("ScrapFuelText", bl.transform, font, "SCRAP: 15", 14, TextAlignmentOptions.Left, ColTextDim,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(-32f, 20f));
            hud.scrapFuelText.rectTransform.offsetMin = new Vector2(16f, 4f);
            hud.scrapFuelText.rectTransform.offsetMax = new Vector2(-16f, 24f);

            // --- BOTTOM-RIGHT: WEAPON / QUICKSLOTS / CONTROLS ---
            var br = CreatePanel("Combat_Cluster", canvasGo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-235f, 76f), new Vector2(420f, 114f), ColPanelBg);
            AddOutline(br, ColBorder);

            hud.weaponAmmoText = CreateTMP("WeaponAmmoText", br.transform, font, "UNARMED   |   PICK UP RIFLE", 19, TextAlignmentOptions.Right, ColTextMain,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(388f, 30f));
            hud.weaponAmmoText.fontStyle = FontStyles.Bold;

            hud.quickSlotText = CreateTMP("QuickSlotText", br.transform, font, "[Q] CELL x2   [H] NANITE x1   [F] FUEL x1", 15, TextAlignmentOptions.Right, ColBattery,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(388f, 26f));

            CreateTMP("ControlsHint", br.transform, font, "[I/TAB] Inventory & Upgrades   [R] Holster   [RMB] Aim   [LMB] Fire", 13, TextAlignmentOptions.Right, ColTextDim,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(388f, 22f));

            // --- INTERACT PROMPT PILL ---
            hud.promptRoot = CreatePanel("Interact_Prompt", canvasGo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 155f), new Vector2(420f, 48f), ColPanelBg);
            AddOutline(hud.promptRoot, ColXP);
            hud.promptText = CreateTMP("PromptText", hud.promptRoot.transform, font, "[E] Pick Up", 20, TextAlignmentOptions.Center, ColTextMain, Vector2.zero, Vector2.one);
            hud.promptRoot.SetActive(false);

            // --- AIM CROSSHAIR ---
            var ch = new GameObject("Aim_Crosshair");
            ch.transform.SetParent(canvasGo.transform, false);
            var chRt = ch.AddComponent<RectTransform>();
            chRt.anchorMin = chRt.anchorMax = new Vector2(0.5f, 0.5f);
            chRt.sizeDelta = new Vector2(36f, 36f);
            CreateTick(ch.transform, new Vector2(0f, 11f), new Vector2(2f, 10f));
            CreateTick(ch.transform, new Vector2(0f, -11f), new Vector2(2f, 10f));
            CreateTick(ch.transform, new Vector2(11f, 0f), new Vector2(10f, 2f));
            CreateTick(ch.transform, new Vector2(-11f, 0f), new Vector2(10f, 2f));
            ch.SetActive(false);
            hud.crosshairObj = ch;

            // --- INVENTORY & RPG UPGRADE OVERLAY ---
            var invPanel = CreatePanel("Inventory_RPG_Panel", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1260f, 700f), ColPanelBg);
            AddOutline(invPanel, ColBorder);
            hud.inventoryPanel = invPanel;

            var title = CreateTMP("PanelTitle", invPanel.transform, font, "CHASSIS TERMINAL  —  INVENTORY & UPGRADES", 22, TextAlignmentOptions.Left, ColXP,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(490f, -34f), new Vector2(920f, 38f));
            title.fontStyle = FontStyles.Bold;

            hud.btnCloseInventory = CreateButton("BtnClose", invPanel.transform, font, "CLOSE [I / TAB]", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-106f, -34f), new Vector2(168f, 38f), new Color(0.28f, 0.14f, 0.14f, 1f));

            // Left Half: Inventory List
            var leftCard = CreatePanel("Inventory_Left", invPanel.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(320f, -20f), new Vector2(580f, 560f), ColCardBg);
            AddOutline(leftCard, ColBorder);
            CreateTMP("InvHeader", leftCard.transform, font, "INVENTORY & GEAR", 20, TextAlignmentOptions.Left, ColBattery,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-120f, -26f), new Vector2(300f, 30f));

            var listGo = new GameObject("ItemListContainer");
            listGo.transform.SetParent(leftCard.transform, false);
            var listRt = listGo.AddComponent<RectTransform>();
            listRt.anchorMin = new Vector2(0f, 0f);
            listRt.anchorMax = new Vector2(1f, 1f);
            listRt.offsetMin = new Vector2(16f, 16f);
            listRt.offsetMax = new Vector2(-16f, -52f);
            var vlg = listGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            hud.itemListContainer = listGo.transform;

            // Row template
            var row = CreatePanel("ItemRowTemplate", listGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 76f), new Color(0.16f, 0.19f, 0.22f, 0.96f));
            var le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 76f;
            AddOutline(row, new Color(0.35f, 0.40f, 0.44f, 0.8f));
            var rName = CreateTMP("ItemName", row.transform, font, "Item Name", 17, TextAlignmentOptions.Left, ColTextMain,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -20f), new Vector2(-140f, 26f));
            rName.rectTransform.offsetMin = new Vector2(14f, -34f);
            rName.rectTransform.offsetMax = new Vector2(-120f, -6f);
            var rDesc = CreateTMP("DescText", row.transform, font, "Description", 13, TextAlignmentOptions.Left, ColTextDim,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 22f), new Vector2(-140f, 34f));
            rDesc.rectTransform.offsetMin = new Vector2(14f, 6f);
            rDesc.rectTransform.offsetMax = new Vector2(-120f, 40f);
            var rQty = CreateTMP("QtyText", row.transform, font, "x1", 13, TextAlignmentOptions.Center, ColXP,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-58f, -18f), new Vector2(96f, 20f));
            CreateButton("ActionButton", row.transform, font, "USE", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-58f, 24f), new Vector2(96f, 32f), new Color(0.18f, 0.42f, 0.48f, 1f));
            row.SetActive(false);
            hud.itemRowTemplate = row;

            // Right Half: RPG Chassis Leveling
            var rightCard = CreatePanel("RPG_Right", invPanel.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-320f, -20f), new Vector2(580f, 560f), ColCardBg);
            AddOutline(rightCard, ColBorder);
            CreateTMP("RpgHeader", rightCard.transform, font, "RPG CHASSIS LEVELING", 20, TextAlignmentOptions.Left, ColXP,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-120f, -26f), new Vector2(300f, 30f));

            hud.skillPointsText = CreateTMP("SkillPointsText", rightCard.transform, font, "UNSPENT SKILL POINTS: 1", 18, TextAlignmentOptions.Left, ColBattery,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(540f, 28f));

            hud.statSummaryText = CreateTMP("StatSummaryText", rightCard.transform, font, "", 17, TextAlignmentOptions.TopLeft, ColTextMain,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -162f), new Vector2(540f, 148f));
            hud.statSummaryText.lineSpacing = 22f;

            hud.btnChassis = CreateButton("BtnUpgradeChassis", rightCard.transform, font, "+ UPGRADE CHASSIS INTEGRITY  (+20 HP, +3 DEF)", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 224f), new Vector2(520f, 48f), new Color(0.32f, 0.19f, 0.16f, 1f));
            hud.btnCore = CreateButton("BtnUpgradeCore", rightCard.transform, font, "+ UPGRADE CORE CAPACITY  (+18 BAT, +1.2/s)", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 164f), new Vector2(520f, 48f), new Color(0.14f, 0.28f, 0.36f, 1f));
            hud.btnServo = CreateButton("BtnUpgradeServo", rightCard.transform, font, "+ UPGRADE SERVO OUTPUT  (+15% MELEE DMG)", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(520f, 48f), new Color(0.32f, 0.25f, 0.13f, 1f));
            hud.btnTargeting = CreateButton("BtnUpgradeTargeting", rightCard.transform, font, "+ UPGRADE TARGETING CAL.  (+15% RANGED DMG)", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(520f, 48f), new Color(0.22f, 0.26f, 0.32f, 1f));

            invPanel.SetActive(false);
            return hud;
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bg;
            return go;
        }

        private static void AddOutline(GameObject go, Color c)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = c;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static TMP_Text CreateTMP(string name, Transform parent, TMP_FontAsset font, string text, int size, TextAlignmentOptions align, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2? anchoredPos = null, Vector2? sizeDelta = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            if (anchoredPos.HasValue) rt.anchoredPosition = anchoredPos.Value;
            if (sizeDelta.HasValue) rt.sizeDelta = sizeDelta.Value;
            else { rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }

            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        private static void BuildBar(Transform parent, TMP_FontAsset font, string label, float yOff, Color fillColor, out Image fillImg, out TMP_Text valText, float barHeight = 20f)
        {
            var lbl = CreateTMP($"{label}_Lbl", parent, font, label, 14, TextAlignmentOptions.Left, ColTextDim,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(38f, yOff), new Vector2(44f, barHeight));
            lbl.fontStyle = FontStyles.Bold;

            var bgGo = CreatePanel($"{label}_BarBg", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(218f, yOff), new Vector2(310f, barHeight), new Color(0.05f, 0.06f, 0.07f, 0.95f));
            var fillGo = new GameObject($"{label}_Fill");
            fillGo.transform.SetParent(bgGo.transform, false);
            var frt = fillGo.AddComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(2f, 2f); frt.offsetMax = new Vector2(-2f, -2f);
            fillImg = fillGo.AddComponent<Image>();
            fillImg.color = fillColor;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0.65f;

            valText = CreateTMP($"{label}_Val", bgGo.transform, font, "", 12, TextAlignmentOptions.Center, Color.white, Vector2.zero, Vector2.one);
        }

        private static Button CreateButton(string name, Transform parent, TMP_FontAsset font, string label, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color bg)
        {
            var go = CreatePanel(name, parent, aMin, aMax, pos, size, bg);
            AddOutline(go, ColBorder);
            var btn = go.AddComponent<Button>();
            var t = CreateTMP("Label", go.transform, font, label, 15, TextAlignmentOptions.Center, ColTextMain, Vector2.zero, Vector2.one);
            t.fontStyle = FontStyles.Bold;
            return btn;
        }

        private static void CreateTick(Transform parent, Vector2 pos, Vector2 size)
        {
            var g = new GameObject("Tick");
            g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = g.AddComponent<Image>();
            img.color = new Color(0.95f, 0.95f, 0.95f, 0.9f);
        }

        private static T EnsureComp<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static Bounds ComputeBounds(GameObject root)
        {
            var rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return new Bounds(root.transform.position, Vector3.one);
            var b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform)
                SetLayerRecursively(c.gameObject, layer);
        }
    }
}
