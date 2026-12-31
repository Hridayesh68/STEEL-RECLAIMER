using BigRookGames.Weapons;
using StarterAssets;
using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes
{
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(ThirdPersonController))]
    public class FemaleRobotRifleController : MonoBehaviour
    {
        [Header("Standardized Swappable Weapon Mount")]
        public Transform weaponMount;
        public GameObject equippedRifle;
        public string equippedWeaponName = "UNARMED";
        public bool hasWeaponOwned;
        public bool hasRifle;
        public bool isAiming;
        public bool inputBlocked;
        public float fireCooldown = 0.18f;

        [Header("Animation Layering")]
        public float layerBlendSpeed = 10f;
        public int upperBodyLayerIndex = 1;

        [Header("Fixed Mount Offsets (Relative to Right Shoulder / Player Axes)")]
        public Vector3 carryShoulderOffset = new Vector3(0.18f, -0.18f, 0.30f);
        public Vector3 carryEulerOffset = new Vector3(8f, -14f, 0f);
        public Vector3 aimShoulderOffset = new Vector3(0.20f, -0.04f, 0.30f);
        public float foregripDistance = 0.26f;

        public bool IsWeaponDrawn => hasWeaponOwned && (hasRifle || isAiming);

        private Animator _animator;
        private ThirdPersonController _tpc;
        private PlayerRPGStats _stats;
        private GunfireController _gunfire;
        private float _layerWeight;
        private float _aimBlend;
        private float _nextFireTime;

        private static readonly int HashHasRifle = Animator.StringToHash("HasRifle");
        private static readonly int HashIsAiming = Animator.StringToHash("IsAiming");
        private static readonly int HashFire = Animator.StringToHash("Fire");

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _tpc = GetComponent<ThirdPersonController>();
            _stats = GetComponent<PlayerRPGStats>();
            if (weaponMount != null && !hasWeaponOwned)
                weaponMount.gameObject.SetActive(false);
        }

        public static void SilenceWeaponVFX(GameObject weaponGo)
        {
            if (weaponGo == null) return;
            foreach (var gc in weaponGo.GetComponentsInChildren<GunfireController>(true))
            {
                gc.autoFire = false;
                gc.rotate = false;
            }
            foreach (var ps in weaponGo.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.playOnAwake = false;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            foreach (var src in weaponGo.GetComponentsInChildren<AudioSource>(true))
            {
                src.playOnAwake = false;
                src.Stop();
            }
        }

        public void EquipWeapon(InventoryItem weaponItem)
        {
            if (weaponItem == null || weaponItem.weaponPrefab == null || weaponMount == null)
                return;

            for (int i = weaponMount.childCount - 1; i >= 0; i--)
                Destroy(weaponMount.GetChild(i).gameObject);

            var inst = Instantiate(weaponItem.weaponPrefab, weaponMount);
            inst.name = weaponItem.displayName.Replace(' ', '_');
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            SetLayerRecursively(inst, 2);

            // Prevent third-party weapon scripts from auto-firing, spinning, or emitting VFX on equip!
            SilenceWeaponVFX(inst);
            _gunfire = inst.GetComponentInChildren<GunfireController>(true);

            equippedRifle = inst;
            equippedWeaponName = weaponItem.displayName;
            hasWeaponOwned = true;
            hasRifle = true;
            weaponMount.gameObject.SetActive(true);
        }

        public bool FireSingleShot()
        {
            if (!hasWeaponOwned || Time.time < _nextFireTime)
                return false;

            if (_stats != null && !_stats.ConsumeAmmo(1))
                return false;

            _nextFireTime = Time.time + fireCooldown;
            _animator.SetTrigger(HashFire);

            if (_gunfire != null && _gunfire.muzzlePosition != null && _gunfire.muzzlePrefab != null)
            {
                _gunfire.FireWeapon();
                StartCoroutine(CleanupSpawnedMuzzleFlash(_gunfire.muzzlePosition.transform));
            }
            return true;
        }

        private IEnumerator CleanupSpawnedMuzzleFlash(Transform muzzle)
        {
            if (muzzle == null) yield break;
            yield return new WaitForSeconds(0.28f);
            if (muzzle == null) yield break;
            for (int i = muzzle.childCount - 1; i >= 0; i--)
            {
                var child = muzzle.GetChild(i);
                if (child != null) Destroy(child.gameObject);
            }
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (!inputBlocked && hasWeaponOwned)
            {
                bool togglePressed = (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                                     || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
                if (togglePressed)
                    hasRifle = !hasRifle;

                bool aimHeld = (Mouse.current != null && Mouse.current.rightButton.isPressed)
                               || (Gamepad.current != null && Gamepad.current.leftTrigger.ReadValue() > 0.35f);
                isAiming = aimHeld;

                bool firePressed = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                                   || (Gamepad.current != null && Gamepad.current.rightTrigger.wasPressedThisFrame);
                if (firePressed && (hasRifle || isAiming))
                    FireSingleShot();
            }
            else if (!hasWeaponOwned)
            {
                hasRifle = false;
                isAiming = false;
            }
#endif
            bool rifleActive = hasWeaponOwned && (hasRifle || isAiming);
            _tpc.strafe = isAiming && hasWeaponOwned;
            _animator.SetBool(HashHasRifle, rifleActive);
            _animator.SetBool(HashIsAiming, isAiming && hasWeaponOwned);

            float targetLayer = rifleActive ? 1f : 0f;
            _layerWeight = Mathf.Lerp(_layerWeight, targetLayer, Time.deltaTime * layerBlendSpeed);
            if (upperBodyLayerIndex >= 0 && upperBodyLayerIndex < _animator.layerCount)
                _animator.SetLayerWeight(upperBodyLayerIndex, _layerWeight);

            _aimBlend = Mathf.Lerp(_aimBlend, (isAiming && hasWeaponOwned) ? 1f : 0f, Time.deltaTime * layerBlendSpeed);

            if (weaponMount != null && weaponMount.gameObject.activeSelf != rifleActive)
                weaponMount.gameObject.SetActive(rifleActive);
        }

        private void LateUpdate()
        {
            if (!hasWeaponOwned || weaponMount == null || !(hasRifle || isAiming) || _layerWeight < 0.05f)
                return;

            float w = Mathf.Clamp01(_layerWeight);
            float ab = Mathf.Clamp01(_aimBlend);

            Transform rShoulder = _animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            Transform uChest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            Vector3 anchor = rShoulder != null
                ? rShoulder.position
                : (uChest != null ? uChest.position + transform.right * 0.16f : transform.position + Vector3.up * 1.38f + transform.right * 0.16f);

            var rHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            var lHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);

            Vector3 aimFwd = transform.forward;
            if (ab > 0.01f && Camera.main != null)
            {
                Vector3 camFwd = Camera.main.transform.forward;
                float horizLen = new Vector2(camFwd.x, camFwd.z).magnitude;
                if (horizLen > 0.05f)
                {
                    float pitch = Mathf.Clamp(Mathf.Atan2(camFwd.y, horizLen) * Mathf.Rad2Deg, -35f, 35f);
                    Vector3 flat = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
                    aimFwd = Quaternion.AngleAxis(-pitch, transform.right) * flat;
                }
            }
            aimFwd.Normalize();

            Vector3 localOff = Vector3.Lerp(carryShoulderOffset, aimShoulderOffset, ab);
            Vector3 mountTarget = anchor + transform.right * localOff.x + Vector3.up * localOff.y + transform.forward * localOff.z;
            if (rHand != null && lHand != null)
            {
                Vector3 palmPos = rHand.position + Vector3.up * 0.05f;
                mountTarget.y = Mathf.Lerp(mountTarget.y, palmPos.y, 0.65f);
            }
            weaponMount.position = mountTarget;
            Quaternion aimRot = Quaternion.LookRotation(aimFwd, Vector3.up);
            Quaternion carryRot = aimRot * Quaternion.Euler(carryEulerOffset);
            weaponMount.rotation = Quaternion.Slerp(carryRot, aimRot, ab);

            Vector3 rGrip = weaponMount.position - weaponMount.up * 0.02f;
            Vector3 lGrip = weaponMount.position + weaponMount.forward * foregripDistance - weaponMount.up * 0.01f;

            Vector3 rPole = transform.right * 0.45f - Vector3.up * 0.35f - transform.forward * 0.25f;
            Vector3 lPole = -transform.right * 0.35f - Vector3.up * 0.45f - transform.forward * 0.15f;

            SolveTwoBoneIK(
                _animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                _animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                rHand,
                rGrip, weaponMount.position + rPole, w);

            SolveTwoBoneIK(
                _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                lHand,
                lGrip, weaponMount.position + lPole, w);

            if (rHand != null) rHand.rotation = Quaternion.Slerp(rHand.rotation, weaponMount.rotation, w);
            if (lHand != null) lHand.rotation = Quaternion.Slerp(lHand.rotation, weaponMount.rotation * Quaternion.Euler(0f, 0f, -25f), w);
        }

        public void ForcePoseImmediate(bool rifleDrawn, bool aiming)
        {
            hasRifle = rifleDrawn;
            isAiming = aiming;
            _layerWeight = (hasWeaponOwned && (rifleDrawn || aiming)) ? 1f : 0f;
            _aimBlend = (hasWeaponOwned && aiming) ? 1f : 0f;
            if (upperBodyLayerIndex >= 0 && upperBodyLayerIndex < _animator.layerCount)
                _animator.SetLayerWeight(upperBodyLayerIndex, _layerWeight);
            if (weaponMount != null)
                weaponMount.gameObject.SetActive(hasWeaponOwned && (rifleDrawn || aiming));
            LateUpdate();
        }

        private static void SolveTwoBoneIK(Transform root, Transform mid, Transform tip, Vector3 targetPos, Vector3 hintPos, float weight)
        {
            if (root == null || mid == null || tip == null || weight <= 0.001f) return;

            Vector3 a = root.position;
            Vector3 b = mid.position;
            Vector3 c = tip.position;
            float ab = Vector3.Distance(a, b);
            float bc = Vector3.Distance(b, c);
            if (ab < 0.001f || bc < 0.001f) return;

            Vector3 at = targetPos - a;
            float dist = Mathf.Clamp(at.magnitude, 0.05f, ab + bc - 0.005f);
            Vector3 dirAT = at.normalized;

            float cosAngle = Mathf.Clamp((ab * ab + dist * dist - bc * bc) / (2f * ab * dist), -1f, 1f);
            float angle = Mathf.Acos(cosAngle);

            Vector3 bendPlaneNormal = Vector3.Cross(dirAT, hintPos - a);
            if (bendPlaneNormal.sqrMagnitude < 0.0001f)
                bendPlaneNormal = Vector3.Cross(dirAT, Vector3.up);
            bendPlaneNormal.Normalize();

            Vector3 dirABTarget = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, bendPlaneNormal) * dirAT;
            Vector3 desiredMid = a + dirABTarget * ab;

            Quaternion rRot = Quaternion.FromToRotation((b - a).normalized, (desiredMid - a).normalized) * root.rotation;
            root.rotation = Quaternion.Slerp(root.rotation, rRot, weight);

            Vector3 bNew = mid.position;
            Vector3 cNew = tip.position;
            Quaternion mRot = Quaternion.FromToRotation((cNew - bNew).normalized, (targetPos - bNew).normalized) * mid.rotation;
            mid.rotation = Quaternion.Slerp(mid.rotation, mRot, weight);
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform)
                SetLayerRecursively(c.gameObject, layer);
        }
    }
}
