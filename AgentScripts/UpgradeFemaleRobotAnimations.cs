using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Echoes;
using StarterAssets;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Echoes.Builder
{
    public static class UpgradeFemaleRobotAnimations
    {
        private const string RobotFbxPath = "Assets/Echoes/Characters/FemaleRobot/female_robot_unity.fbx";
        private const string ControllerPath = "Assets/Echoes/Characters/FemaleRobot/FemaleRobot_Locomotion.controller";
        private const string MaskPath = "Assets/Echoes/Characters/FemaleRobot/UpperBody_Mask.mask";
        private const string ScenePath = "Assets/Echoes/Scenes/Phase1_Wasteland_Opening.unity";
        private const string RiflePrefabPath = "Assets/BigRookGames/_AssetPacks/Stylized Weapon Pack/M4 Scoped Assault Rifle/Prefabs/Assault_Rifle_M4.prefab";

        public static void Run()
        {
            // 1. Convert female_robot_unity.fbx to Unity Humanoid
            var mi = AssetImporter.GetAtPath(RobotFbxPath) as ModelImporter;
            if (mi == null)
                throw new Exception($"ModelImporter missing for {RobotFbxPath}");

            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.SaveAndReimport();

            var humanAvatar = AssetDatabase.LoadAllAssetsAtPath(RobotFbxPath).OfType<Avatar>().FirstOrDefault();
            if (humanAvatar == null || !humanAvatar.isValid || !humanAvatar.isHuman)
            {
                throw new Exception($"FemaleRobot Humanoid Avatar invalid! null={humanAvatar == null}, valid={humanAvatar?.isValid}, human={humanAvatar?.isHuman}");
            }
            Debug.Log($"[EchoesAnim] FemaleRobot Humanoid Avatar OK: name={humanAvatar.name}, isValid={humanAvatar.isValid}, isHuman={humanAvatar.isHuman}, mappedBones={humanAvatar.humanDescription.human.Length}");

            // 2. Load & verify reused Humanoid clips (+ ensure loopTime & OnFootstep events on WalkF/B/L/R)
            var idle = LoadClip("Assets/StarterAssets/ThirdPersonController/Character/Animations/Stand--Idle.anim.fbx", true, false);
            var walkN = LoadClip("Assets/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--Walk_N.anim.fbx", true, false);
            var runN = LoadClip("Assets/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--Run_N.anim.fbx", true, false);
            var jumpStart = LoadClip("Assets/StarterAssets/ThirdPersonController/Character/Animations/Jump--Jump.anim.fbx", false, false);
            var inAir = LoadClip("Assets/StarterAssets/ThirdPersonController/Character/Animations/Jump--InAir.anim.fbx", true, false);
            var walkLand = LoadClip("Assets/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--Walk_N_Land.anim.fbx", false, false);
            var runLand = LoadClip("Assets/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--Run_N_Land.anim.fbx", false, false);

            var walkF = LoadClip("Assets/Game/Animations/LegsBlend/Armature@WalkF.fbx", true, true);
            var walkB = LoadClip("Assets/Game/Animations/LegsBlend/Armature@WalkB.fbx", true, true);
            var walkL = LoadClip("Assets/Game/Animations/LegsBlend/Armature@WalkL.fbx", true, true);
            var walkR = LoadClip("Assets/Game/Animations/LegsBlend/Armature@WalkR.fbx", true, true);

            var idleRifle = LoadClip("Assets/Game/Animations/Weapon/Armature@Idle_Rifle.fbx", true, false);
            var walkRifle = LoadClip("Assets/Game/Animations/Weapon/Armature@Walk_Rifle.fbx", true, false);
            var runRifle = LoadClip("Assets/Game/Animations/Weapon/Armature@Run_Rifle.fbx", true, false);
            var aimRifle = LoadClip("Assets/Game/Animations/Weapon/Armature@Aim_Rifle.fbx", true, false);
            var fireRifle = LoadClip("Assets/Game/Animations/Weapon/Armature@Fire_Rifle.fbx", false, false);
            var robotRunAim = LoadClip("Assets/Robot_Soldier/Animations/Run_Aim.fbx", true, false);

            if (idle == null || walkN == null || runN == null)
                throw new Exception("Missing core StarterAssets locomotion clips!");

            // 3. Create clean UpperBody_Mask.mask (legs disabled!)
            if (AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath) != null)
                AssetDatabase.DeleteAsset(MaskPath);

            var mask = new AvatarMask { name = "UpperBody_Mask" };
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);
            AssetDatabase.CreateAsset(mask, MaskPath);

            // 4. Rebuild FemaleRobot_Locomotion.controller
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("FreeFall", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "MotionSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ctrl.AddParameter("X", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Y", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("HasRifle", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Fire", AnimatorControllerParameterType.Trigger);

            // Layer 0: Base Layer
            var baseSm = ctrl.layers[0].stateMachine;
            var locoBt = new BlendTree
            {
                name = "Idle Walk Run Blend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locoBt, ctrl);
            locoBt.AddChild(idle, 0.0f);
            locoBt.AddChild(walkN, 2.0f);
            locoBt.AddChild(runN, 5.335f);

            var locoState = baseSm.AddState("Idle Walk Run Blend");
            locoState.motion = locoBt;
            locoState.speedParameter = "MotionSpeed";
            locoState.speedParameterActive = true;
            baseSm.defaultState = locoState;

            var jumpState = baseSm.AddState("JumpStart");
            jumpState.motion = jumpStart != null ? jumpStart : idle;

            var inAirState = baseSm.AddState("InAir");
            inAirState.motion = inAir != null ? inAir : idle;

            var landBt = new BlendTree
            {
                name = "JumpLand Blend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(landBt, ctrl);
            landBt.AddChild(walkLand != null ? walkLand : idle, 0.0f);
            landBt.AddChild(walkLand != null ? walkLand : idle, 2.0f);
            landBt.AddChild(runLand != null ? runLand : walkLand ?? idle, 5.335f);
            var landState = baseSm.AddState("JumpLand");
            landState.motion = landBt;

            var tToJump = locoState.AddTransition(jumpState);
            tToJump.hasExitTime = false;
            tToJump.duration = 0.05f;
            tToJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            var tJumpToAir = jumpState.AddTransition(inAirState);
            tJumpToAir.hasExitTime = true;
            tJumpToAir.exitTime = 0.85f;
            tJumpToAir.duration = 0.1f;

            var tFall = locoState.AddTransition(inAirState);
            tFall.hasExitTime = false;
            tFall.duration = 0.12f;
            tFall.AddCondition(AnimatorConditionMode.If, 0f, "FreeFall");

            var tLand = inAirState.AddTransition(landState);
            tLand.hasExitTime = false;
            tLand.duration = 0.08f;
            tLand.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");

            var tLandToLoco = landState.AddTransition(locoState);
            tLandToLoco.hasExitTime = true;
            tLandToLoco.exitTime = 0.75f;
            tLandToLoco.duration = 0.15f;

            // RifleStrafe 2D BlendTree on Layer 0
            var strafeBt = new BlendTree
            {
                name = "RifleStrafe Blend",
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "X",
                blendParameterY = "Y",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(strafeBt, ctrl);
            strafeBt.AddChild(idleRifle != null ? idleRifle : idle, new Vector2(0f, 0f));
            strafeBt.AddChild(walkF != null ? walkF : walkN, new Vector2(0f, 1f));
            strafeBt.AddChild(walkB != null ? walkB : walkN, new Vector2(0f, -1f));
            strafeBt.AddChild(walkL != null ? walkL : walkN, new Vector2(-1f, 0f));
            strafeBt.AddChild(walkR != null ? walkR : walkN, new Vector2(1f, 0f));

            var strafeState = baseSm.AddState("RifleStrafe");
            strafeState.motion = strafeBt;

            var tToStrafe = locoState.AddTransition(strafeState);
            tToStrafe.hasExitTime = false;
            tToStrafe.duration = 0.12f;
            tToStrafe.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

            var tFromStrafe = strafeState.AddTransition(locoState);
            tFromStrafe.hasExitTime = false;
            tFromStrafe.duration = 0.12f;
            tFromStrafe.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

            // Layer 1: UpperBody_Rifle (masked to torso/head/arms only!)
            ctrl.AddLayer("UpperBody_Rifle");
            var layers = ctrl.layers;
            var ubLayer = layers[1];
            ubLayer.avatarMask = mask;
            ubLayer.defaultWeight = 0f;
            ubLayer.blendingMode = AnimatorLayerBlendingMode.Override;
            layers[1] = ubLayer;
            ctrl.layers = layers;

            var ubSm = ctrl.layers[1].stateMachine;
            var rifleBt = new BlendTree
            {
                name = "Rifle_IdleWalkRun Blend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(rifleBt, ctrl);
            rifleBt.AddChild(idleRifle != null ? idleRifle : idle, 0.0f);
            rifleBt.AddChild(walkRifle != null ? walkRifle : walkN, 2.0f);
            rifleBt.AddChild(robotRunAim != null ? robotRunAim : (runRifle != null ? runRifle : runN), 5.335f);

            var rifleLoco = ubSm.AddState("Rifle_IdleWalkRun");
            rifleLoco.motion = rifleBt;
            ubSm.defaultState = rifleLoco;

            var rifleAim = ubSm.AddState("Rifle_Aim");
            rifleAim.motion = aimRifle != null ? aimRifle : (idleRifle ?? idle);

            var rifleFire = ubSm.AddState("Rifle_Fire");
            rifleFire.motion = fireRifle != null ? fireRifle : (aimRifle ?? idle);

            var tToAim = rifleLoco.AddTransition(rifleAim);
            tToAim.hasExitTime = false;
            tToAim.duration = 0.1f;
            tToAim.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

            var tFromAim = rifleAim.AddTransition(rifleLoco);
            tFromAim.hasExitTime = false;
            tFromAim.duration = 0.1f;
            tFromAim.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

            var tFire = ubSm.AddAnyStateTransition(rifleFire);
            tFire.hasExitTime = false;
            tFire.duration = 0.04f;
            tFire.AddCondition(AnimatorConditionMode.If, 0f, "Fire");

            var tFireToAim = rifleFire.AddTransition(rifleAim);
            tFireToAim.hasExitTime = true;
            tFireToAim.exitTime = 0.9f;
            tFireToAim.duration = 0.08f;
            tFireToAim.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

            var tFireToLoco = rifleFire.AddTransition(rifleLoco);
            tFireToLoco.hasExitTime = true;
            tFireToLoco.exitTime = 0.9f;
            tFireToLoco.duration = 0.1f;
            tFireToLoco.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();

            // 5. Update Player_FemaleRobot & MainCamera in Phase1_Wasteland_Opening.unity
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var player = GameObject.Find("Player_FemaleRobot");
            if (player == null)
                throw new Exception("Player_FemaleRobot not found in scene!");

            var anim = player.GetComponent<Animator>();
            if (anim == null) anim = player.AddComponent<Animator>();
            anim.avatar = humanAvatar;
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;

            var tpc = player.GetComponent<ThirdPersonController>();
            if (tpc != null)
            {
                tpc.StrafeSpeed = 2.0f;
                tpc.FootstepAudioVolume = 0.7f;
                var clips = new List<AudioClip>();
                for (int i = 1; i <= 10; i++)
                {
                    var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/StarterAssets/ThirdPersonController/Character/Sfx/Player_Footstep_{i:D2}.wav");
                    if (c != null) clips.Add(c);
                }
                if (clips.Count == 0)
                {
                    for (int i = 1; i <= 5; i++)
                    {
                        var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/StarterAssets/ThirdPersonController/Character/Sfx/Concrete_Footsteps/Concrete_{i:D2}.wav");
                        if (c != null) clips.Add(c);
                    }
                }
                tpc.FootstepAudioClips = clips.ToArray();
                var landClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/StarterAssets/ThirdPersonController/Character/Sfx/Player_Land.wav");
                if (landClip != null) tpc.LandingAudioClip = landClip;
                Debug.Log($"[EchoesAnim] Footsteps={tpc.FootstepAudioClips.Length}, Land={(tpc.LandingAudioClip != null ? tpc.LandingAudioClip.name : "null")}");
            }

            var rifleCtrl = player.GetComponent<FemaleRobotRifleController>();
            if (rifleCtrl == null) rifleCtrl = player.AddComponent<FemaleRobotRifleController>();
            var socket = FindChildByName(player.transform, "WeaponSocket");
            rifleCtrl.weaponSocket = socket;
            rifleCtrl.upperBodyLayerIndex = 1;

            // Attach hidden M4 rifle visual directly to RightHand, auto-scaled & aligned via Aim_Rifle pose!
            var rh = anim.GetBoneTransform(HumanBodyBones.RightHand);
            var lh = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var attachParent = rh != null ? rh : socket;
            if (attachParent != null)
            {
                var oldSocketRifle = socket != null ? FindChildByName(socket, "Equipped_M4_Rifle") : null;
                if (oldSocketRifle != null && oldSocketRifle.parent != attachParent)
                    UnityEngine.Object.DestroyImmediate(oldSocketRifle.gameObject);

                var existingRifle = FindChildByName(attachParent, "Equipped_M4_Rifle");
                GameObject rGo;
                if (existingRifle == null)
                {
                    var rPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
                    if (rPrefab == null) rGo = null;
                    else
                    {
                        rGo = (GameObject)PrefabUtility.InstantiatePrefab(rPrefab);
                        rGo.name = "Equipped_M4_Rifle";
                        rGo.transform.SetParent(attachParent, false);
                        SetLayerRecursively(rGo, 2);
                    }
                }
                else rGo = existingRifle.gameObject;

                if (rGo != null && rh != null && lh != null && aimRifle != null)
                {
                    var mf = rGo.GetComponentInChildren<MeshFilter>(true);
                    float meshLen = mf != null
                        ? Mathf.Max(mf.sharedMesh.bounds.size.x, Mathf.Max(mf.sharedMesh.bounds.size.y, mf.sharedMesh.bounds.size.z))
                        : 3.84f;
                    float childScale = mf != null ? mf.transform.localScale.x : 1f;
                    float s = 0.85f / Mathf.Max(meshLen * childScale, 0.1f);
                    rGo.transform.localScale = Vector3.one * s;

                    AnimationMode.StartAnimationMode();
                    try
                    {
                        AnimationMode.SampleAnimationClip(player, aimRifle, 0.25f);
                        var aimDir = (lh.position - rh.position).normalized;
                        var zAxis = (Vector3.up - Vector3.Dot(Vector3.up, aimDir) * aimDir).normalized;
                        var bx = -aimDir;
                        var bz = zAxis;
                        var by = Vector3.Cross(bz, bx).normalized;
                        rGo.transform.rotation = Quaternion.LookRotation(bz, by);
                        rGo.transform.position = rh.position + aimDir * 0.14f + Vector3.up * 0.04f;
                    }
                    finally { AnimationMode.StopAnimationMode(); }

                    var savedLP = rGo.transform.localPosition;
                    var savedLR = rGo.transform.localRotation;
                    var savedLS = rGo.transform.localScale;
                    rGo.transform.localPosition = savedLP;
                    rGo.transform.localRotation = savedLR;
                    rGo.transform.localScale = savedLS;
                    rGo.SetActive(false);
                    rifleCtrl.equippedRifle = rGo;
                    rifleCtrl.weaponSocket = attachParent;
                    Debug.Log($"[EchoesAnim] Rifle aligned to RightHand: locPos={savedLP}, locRot={savedLR.eulerAngles}, scale={savedLS.x:F4}");
                }
            }

            var mainCam = Camera.main;
            if (mainCam != null)
            {
                var al = mainCam.GetComponent<AudioListener>();
                if (al == null) al = mainCam.gameObject.AddComponent<AudioListener>();
                al.enabled = true;
            }

            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[EchoesAnim] Upgrade complete! Controller={ControllerPath}, Mask={MaskPath}, RunAim={(robotRunAim != null ? robotRunAim.name : "fallback")}");
        }

        private static AnimationClip LoadClip(string fbxPath, bool loop, bool addFootstepsIfMissing)
        {
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null)
            {
                Debug.LogWarning($"[EchoesAnim] Missing FBX: {fbxPath}");
                return null;
            }

            bool dirty = false;
            var clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = mi.defaultClipAnimations;

            if (clips != null && clips.Length > 0)
            {
                var updated = new ModelImporterClipAnimation[clips.Length];
                for (int i = 0; i < clips.Length; i++)
                {
                    var c = clips[i];
                    if (c.loopTime != loop)
                    {
                        c.loopTime = loop;
                        dirty = true;
                    }
                    if (addFootstepsIfMissing)
                    {
                        var evs = c.events != null ? c.events.ToList() : new List<AnimationEvent>();
                        if (!evs.Any(e => e.functionName == "OnFootstep"))
                        {
                            evs.Add(new AnimationEvent { time = 0.25f, functionName = "OnFootstep" });
                            evs.Add(new AnimationEvent { time = 0.75f, functionName = "OnFootstep" });
                            c.events = evs.ToArray();
                            dirty = true;
                        }
                    }
                    updated[i] = c;
                }
                if (dirty)
                {
                    mi.clipAnimations = updated;
                    mi.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(ac => !ac.name.StartsWith("__preview__"));
        }

        private static Transform FindChildByName(Transform root, string target)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (string.Equals(t.name, target, StringComparison.OrdinalIgnoreCase))
                    return t;
            return null;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform)
                SetLayerRecursively(c.gameObject, layer);
        }
    }
}
