using UnityEngine;

/// <summary>
/// Handles procedural weapon carry axes, Humanoid hand/elbow IK, and two-bone left-arm IK
/// for PlayerWeapons, keeping combat/inventory state separated from animation math.
/// </summary>
public sealed class PlayerWeaponIK
{
    public static readonly Vector3 RightWristToGripIK = new Vector3(-0.006f, -0.034f, 0.072f);
    public static readonly Vector3 LeftWristToGripIK = new Vector3(0.006f, -0.034f, 0.072f);
    public static readonly Quaternion MeleeMeshEdgeAlign = Quaternion.Euler(0f, -90f, 0f);

    private Transform owner;
    private Animator animator;
    private HumanController humanController;

    private Transform rightHandBone;
    private Transform rightHandPropBone;
    private Transform leftUpperArmBone;
    private Transform leftLowerArmBone;
    private Transform leftHandBone;
    private Transform backHolsterBone;
    private Vector3 rightBoneGripOffset;
    private Quaternion leftBoneToIKFrame = Quaternion.identity;

    public void Initialize(Transform owner, Animator animator, HumanController humanController)
    {
        this.owner = owner;
        this.animator = animator;
        this.humanController = humanController;
        CacheBones();
    }

    public void CacheBones()
    {
        if (animator == null || !animator.isHuman)
        {
            return;
        }

        rightHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (rightHandBone != null)
        {
            rightHandPropBone = rightHandBone.Find("B-handProp.R");
        }

        leftUpperArmBone = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        leftLowerArmBone = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        leftHandBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);

        rightBoneGripOffset = ComputeGripOffsetInHandBone(
            rightHandBone,
            animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
            animator.GetBoneTransform(HumanBodyBones.RightIndexProximal),
            animator.GetBoneTransform(HumanBodyBones.RightLittleProximal),
            isRightHand: true);

        leftBoneToIKFrame = ComputeLeftHandBoneToIKFrame(
            leftHandBone,
            animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal),
            animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal));

        backHolsterBone = animator.GetBoneTransform(HumanBodyBones.Chest);
        if (backHolsterBone == null)
        {
            backHolsterBone = animator.GetBoneTransform(HumanBodyBones.Spine);
        }
    }

    public Transform GetHandAnchor()
    {
        if (rightHandPropBone == null && rightHandBone == null)
        {
            CacheBones();
        }

        if (rightHandPropBone != null)
        {
            return rightHandPropBone;
        }

        return rightHandBone != null ? rightHandBone : owner;
    }

    public Transform GetBackHolsterBone()
    {
        if (backHolsterBone == null)
        {
            CacheBones();
        }

        return backHolsterBone != null ? backHolsterBone : owner;
    }

    public Vector3 GetRightPalmWorldPos(Transform anchor)
    {
        if (rightHandPropBone != null)
        {
            return rightHandPropBone.position;
        }

        if (rightHandBone != null)
        {
            return rightHandBone.TransformPoint(rightBoneGripOffset);
        }

        return anchor.position;
    }

    public void AttachToBack(GameObject weaponObj, string weaponName)
    {
        Transform back = GetBackHolsterBone();
        weaponObj.transform.SetParent(back, false);

        Quaternion spineInChar = (back != owner && (back.name == "spine_02" || (animator != null && back == animator.GetBoneTransform(HumanBodyBones.Chest))))
            ? Quaternion.LookRotation(Vector3.right, Vector3.back)
            : Quaternion.identity;

        if (WeaponCatalog.TryGetFirearm(weaponName, out FirearmSpec gunSpec))
        {
            weaponObj.transform.localScale = Vector3.one * gunSpec.DisplayScale;
            Vector3 barrelDir = new Vector3(-0.55f, -0.83f, 0.0f).normalized;
            Vector3 sightsOut = new Vector3(-0.83f, 0.55f, 0.0f).normalized;
            Quaternion desiredInChar = Quaternion.LookRotation(-barrelDir, sightsOut);
            Vector3 offsetInChar = new Vector3(0.02f, 0.08f, -0.195f);

            weaponObj.transform.localRotation = Quaternion.Inverse(spineInChar) * desiredInChar;
            weaponObj.transform.localPosition = Quaternion.Inverse(spineInChar) * offsetInChar;
        }
        else
        {
            weaponObj.transform.localScale = Vector3.one;
            Vector3 bladeDir = new Vector3(-0.55f, -0.83f, 0.0f).normalized;
            Quaternion desiredInChar = Quaternion.LookRotation(Vector3.back, bladeDir);
            Vector3 offsetInChar = new Vector3(0.16f, 0.22f, -0.195f);

            weaponObj.transform.localRotation = Quaternion.Inverse(spineInChar) * desiredInChar;
            weaponObj.transform.localPosition = Quaternion.Inverse(spineInChar) * offsetInChar;
        }
    }

    public void ComputeFirearmCarryAxes(
        FirearmSpec spec,
        float currentAimPitch,
        float runCarryBlend,
        float recoilOffset,
        bool isSwinging,
        float swingElapsed,
        float swingDuration,
        float reloadDrop,
        out Vector3 rightPalmWorld,
        out Vector3 aimDir3D,
        out Quaternion gunRot)
    {
        float bashOffsetZ = 0f;
        float bashOffsetX = 0f;
        if (isSwinging && swingDuration > 0.001f)
        {
            float p = Mathf.Clamp01(swingElapsed / swingDuration);
            float lunge = Mathf.Sin(p * Mathf.PI);
            bashOffsetZ = lunge * 0.26f;
            bashOffsetX = -lunge * 0.14f;
        }

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        float proneForwardZ = (humanController != null && humanController.IsProne) ? 0.16f : 0f;
        float pitch = Mathf.Lerp(currentAimPitch, 0f, runCarryBlend);

        Vector3 pivotShoulder = new Vector3(0.12f, 1.38f + shoulderDrop - reloadDrop * 0.12f, proneForwardZ);
        Vector3 rawPalmOffset = (spec.RightPalmLocalPos - new Vector3(0.12f, 1.38f, 0f))
                              + new Vector3(bashOffsetX, 0f, bashOffsetZ - recoilOffset);
        Vector3 aimedLocal = pivotShoulder + Quaternion.Euler(pitch, 0f, 0f) * rawPalmOffset;

        bool sprinting = humanController != null && humanController.IsSprinting;
        float cadence = sprinting ? 13.5f : 10.5f;
        float speedNorm = humanController != null ? Mathf.Clamp01(humanController.CurrentSpeed / 6.2f) : 0f;
        Vector3 strideBob = new Vector3(
            Mathf.Cos(Time.time * cadence * 0.5f) * 0.015f,
            -Mathf.Abs(Mathf.Sin(Time.time * cadence)) * 0.022f,
            Mathf.Sin(Time.time * cadence) * 0.038f) * (0.20f * speedNorm + runCarryBlend * 0.85f);

        Vector3 carryPalmLocal = new Vector3(0.12f, 1.21f + shoulderDrop, 0.22f) + strideBob;
        Vector3 finalLocal = Vector3.Lerp(aimedLocal, carryPalmLocal, runCarryBlend);
        if (runCarryBlend < 0.05f && speedNorm > 0.05f)
        {
            finalLocal += strideBob * 0.45f;
        }

        rightPalmWorld = owner.TransformPoint(finalLocal);

        Vector3 standardAim3D = Quaternion.AngleAxis(currentAimPitch, owner.right) * owner.forward;
        Vector3 carryForward = (owner.forward * 0.80f - owner.right * 0.56f + Vector3.up * (sprinting ? -0.20f : -0.14f)).normalized;
        aimDir3D = Vector3.Slerp(standardAim3D, carryForward, runCarryBlend).normalized;

        Vector3 gunUp = Vector3.Cross(aimDir3D, owner.right).normalized;
        if (gunUp.sqrMagnitude < 0.001f)
        {
            gunUp = owner.up;
        }

        gunRot = Quaternion.LookRotation(-aimDir3D, gunUp);
        if (reloadDrop > 0.001f)
        {
            gunRot *= Quaternion.Euler(reloadDrop * 18f, reloadDrop * -14f, reloadDrop * 12f);
        }
        if (isSwinging && swingDuration > 0.001f)
        {
            float p = Mathf.Clamp01(swingElapsed / swingDuration);
            float lunge = Mathf.Sin(p * Mathf.PI);
            gunRot *= Quaternion.Euler(0f, lunge * 32f, 0f);
        }
    }

    public void ApplyFirearmIK(
        FirearmSpec spec,
        float stanceWeight,
        float currentAimPitch,
        float runCarryBlend,
        float recoilOffset,
        bool isSwinging,
        float swingElapsed,
        float swingDuration,
        float reloadDrop)
    {
        ComputeFirearmCarryAxes(
            spec, currentAimPitch, runCarryBlend, recoilOffset,
            isSwinging, swingElapsed, swingDuration, reloadDrop,
            out Vector3 rightPalmWorld, out Vector3 aimDir3D, out Quaternion gunRot);

        Quaternion rightRot = ComputeFirearmRightHandIKRotation(gunRot, aimDir3D);
        Vector3 rightWristTarget = rightPalmWorld - rightRot * RightWristToGripIK;

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rightWristTarget);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, stanceWeight * 0.65f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, owner.TransformPoint(new Vector3(0.36f, 1.10f + shoulderDrop, 0.04f)));

        float lookWeight = Mathf.Lerp(0.55f, 0.18f, runCarryBlend);
        animator.SetLookAtWeight(stanceWeight * lookWeight, 0.25f, 0.65f, 0f, 0.5f);
        animator.SetLookAtPosition(owner.position + Vector3.up * (1.48f + shoulderDrop) + aimDir3D * 10f);

        if (spec.TwoHanded)
        {
            Vector3 gunPos = rightPalmWorld - gunRot * (spec.RightGripLocalPos * spec.DisplayScale);
            Vector3 leftGripWorld = gunPos + gunRot * (spec.LeftGripLocalPos * spec.DisplayScale);
            Quaternion leftRot = ComputeFirearmLeftHandIKRotation(gunRot, aimDir3D, spec.IsPistolGrip);
            Vector3 leftWristTarget = leftGripWorld - leftRot * LeftWristToGripIK;

            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftWristTarget);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftRot);

            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, stanceWeight * 0.65f);
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, owner.TransformPoint(new Vector3(-0.30f, 1.06f + shoulderDrop, 0.22f)));
        }
    }

    public void ApplyFirearmLateUpdate(
        Transform weaponTransform,
        FirearmSpec spec,
        float stanceWeight,
        float currentAimPitch,
        float runCarryBlend,
        float recoilOffset,
        bool isSwinging,
        float swingElapsed,
        float swingDuration,
        float reloadDrop)
    {
        Transform anchor = GetHandAnchor();
        if (anchor == null) return;

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        ComputeFirearmCarryAxes(
            spec, currentAimPitch, runCarryBlend, recoilOffset,
            isSwinging, swingElapsed, swingDuration, reloadDrop,
            out _, out Vector3 aimDir3D, out Quaternion gunRot);

        Vector3 rightPalmWorld = GetRightPalmWorldPos(anchor);
        Quaternion blendedRot = Quaternion.Slerp(weaponTransform.rotation, gunRot, stanceWeight);
        Vector3 targetPos = rightPalmWorld - blendedRot * (spec.RightGripLocalPos * spec.DisplayScale);
        weaponTransform.rotation = blendedRot;
        weaponTransform.position = targetPos;

        if (spec.TwoHanded && stanceWeight > 0.01f)
        {
            Vector3 leftGripWorld = targetPos + weaponTransform.rotation * (spec.LeftGripLocalPos * spec.DisplayScale);
            Quaternion leftHandIKRot = ComputeFirearmLeftHandIKRotation(weaponTransform.rotation, aimDir3D, spec.IsPistolGrip);
            Vector3 desiredLeftWrist = leftGripWorld - leftHandIKRot * LeftWristToGripIK;
            SolveTwoBoneArmIK(
                leftUpperArmBone, leftLowerArmBone, leftHandBone,
                desiredLeftWrist,
                owner.TransformPoint(new Vector3(-0.30f, 1.06f + shoulderDrop, 0.22f)),
                leftHandIKRot, stanceWeight);
        }
    }

    public void ApplyMeleeIK(
        MeleeSpec spec,
        float stanceWeight,
        bool isSwinging,
        bool isHeavyAttack,
        float swingElapsed,
        float swingDuration)
    {
        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        Vector3 rightPalmLocal = ComputeMeleePalmLocalPos(spec, isSwinging, isHeavyAttack, swingElapsed, swingDuration) + new Vector3(0f, shoulderDrop, 0f);
        Vector3 rightPalmWorld = owner.TransformPoint(rightPalmLocal);
        Quaternion swordFrameRot = ComputeMeleeFrameRotation(spec, isSwinging, isHeavyAttack, swingElapsed, swingDuration);
        Quaternion rightRot = swordFrameRot * Quaternion.LookRotation(Vector3.forward, Vector3.right);
        Vector3 rightWristTarget = rightPalmWorld - rightRot * RightWristToGripIK;

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rightWristTarget);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);

        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, stanceWeight * 0.60f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, owner.TransformPoint(new Vector3(0.38f, 1.05f + shoulderDrop, 0.02f)));

        if (spec.TwoHanded)
        {
            Quaternion weaponRot = swordFrameRot * MeleeMeshEdgeAlign;
            Vector3 weaponPos = rightPalmWorld - weaponRot * spec.RightGripLocalPos;
            Vector3 leftGripWorld = weaponPos + weaponRot * spec.LeftGripLocalPos;
            Quaternion leftRot = swordFrameRot * Quaternion.LookRotation(Vector3.forward, Vector3.left);
            Vector3 leftWristTarget = leftGripWorld - leftRot * LeftWristToGripIK;

            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftWristTarget);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftRot);

            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, stanceWeight * 0.60f);
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, owner.TransformPoint(new Vector3(-0.32f, 1.05f + shoulderDrop, 0.14f)));
        }
    }

    public void ApplyMeleeLateUpdate(
        Transform weaponTransform,
        MeleeSpec spec,
        float stanceWeight,
        bool isSwinging,
        bool isHeavyAttack,
        float swingElapsed,
        float swingDuration)
    {
        Transform anchor = GetHandAnchor();
        if (anchor == null) return;

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        Quaternion swordFrameRot = ComputeMeleeFrameRotation(spec, isSwinging, isHeavyAttack, swingElapsed, swingDuration);
        Quaternion weaponRot = swordFrameRot * MeleeMeshEdgeAlign;
        Vector3 rightPalmWorld = GetRightPalmWorldPos(anchor);
        Quaternion blendedRot = Quaternion.Slerp(weaponTransform.rotation, weaponRot, stanceWeight);
        Vector3 targetPos = rightPalmWorld - blendedRot * spec.RightGripLocalPos;
        weaponTransform.rotation = blendedRot;
        weaponTransform.position = targetPos;

        if (spec.TwoHanded && stanceWeight > 0.01f)
        {
            Vector3 leftGripWorld = targetPos + weaponTransform.rotation * spec.LeftGripLocalPos;
            Quaternion leftHandIKRot = swordFrameRot * Quaternion.LookRotation(Vector3.forward, Vector3.left);
            Vector3 desiredLeftWrist = leftGripWorld - leftHandIKRot * LeftWristToGripIK;
            SolveTwoBoneArmIK(
                leftUpperArmBone, leftLowerArmBone, leftHandBone,
                desiredLeftWrist,
                owner.TransformPoint(new Vector3(-0.32f, 1.05f + shoulderDrop, 0.14f)),
                leftHandIKRot, stanceWeight);
        }
    }

    public void ApplyUnarmedPunchIK(bool isHeavyAttack, float swingElapsed, float swingDuration)
    {
        float p = swingDuration > 0.001f ? Mathf.Clamp01(swingElapsed / swingDuration) : 0f;
        float punch = Mathf.Sin(p * Mathf.PI);

        float xOffset = isHeavyAttack ? -0.16f : 0.16f;
        AvatarIKGoal goal = isHeavyAttack ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
        Vector3 punchPos = new Vector3(xOffset, 1.35f + (isHeavyAttack ? 0.08f : 0f), 0.25f + punch * 0.55f);

        animator.SetIKPositionWeight(goal, punch);
        animator.SetIKRotationWeight(goal, punch * 0.7f);
        animator.SetIKPosition(goal, owner.TransformPoint(punchPos));
        animator.SetIKRotation(goal, Quaternion.LookRotation(owner.forward, isHeavyAttack ? -owner.right : owner.right));
    }

    public Quaternion ComputeMeleeFrameRotation(MeleeSpec spec, bool isSwinging, bool isHeavyAttack, float swingElapsed, float swingDuration)
    {
        if (!isSwinging || swingDuration <= 0.001f)
        {
            Quaternion readyLocal = spec.TwoHanded
                ? Quaternion.Euler(40f, -18f, 22f)
                : Quaternion.Euler(36f, 10f, -10f);
            return owner.rotation * readyLocal;
        }

        float p = Mathf.Clamp01(swingElapsed / swingDuration);
        if (isHeavyAttack)
        {
            float angle = p < 0.35f
                ? Mathf.Lerp(36f, -25f, p / 0.35f)
                : Mathf.Lerp(-25f, 112f, (p - 0.35f) / 0.65f);
            return owner.rotation * Quaternion.Euler(angle, 0f, 0f);
        }

        float yawAngle = p < 0.25f
            ? Mathf.Lerp(15f, 65f, p / 0.25f)
            : Mathf.Lerp(65f, -75f, (p - 0.25f) / 0.75f);
        return owner.rotation * Quaternion.Euler(0f, yawAngle, -72f) * Quaternion.Euler(60f, 0f, 0f);
    }

    private Vector3 ComputeMeleePalmLocalPos(MeleeSpec spec, bool isSwinging, bool isHeavyAttack, float swingElapsed, float swingDuration)
    {
        if (!isSwinging || swingDuration <= 0.001f)
        {
            float speedNorm = humanController != null ? Mathf.Clamp01(humanController.CurrentSpeed / 6.2f) : 0f;
            bool sprinting = humanController != null && humanController.IsSprinting;
            float cadence = sprinting ? 13.5f : 9.0f;
            Vector3 sway = speedNorm > 0.05f
                ? new Vector3(
                    Mathf.Cos(Time.time * cadence * 0.5f) * 0.02f,
                    Mathf.Abs(Mathf.Sin(Time.time * cadence)) * 0.025f,
                    Mathf.Sin(Time.time * cadence) * 0.06f) * (spec.TwoHanded ? 0.55f : 1.0f) * speedNorm
                : new Vector3(0f, Mathf.Sin(Time.time * 2.1f) * 0.008f, 0f);
            return spec.ReadyRightPalmPos + sway;
        }

        float p = Mathf.Clamp01(swingElapsed / swingDuration);
        if (isHeavyAttack)
        {
            if (p < 0.35f)
            {
                return Vector3.Lerp(spec.ReadyRightPalmPos, new Vector3(0.16f, 1.56f, 0.14f), p / 0.35f);
            }
            float d = (p - 0.35f) / 0.65f;
            return Vector3.Lerp(new Vector3(0.16f, 1.56f, 0.14f), new Vector3(0.06f, 0.92f, 0.50f), Mathf.SmoothStep(0f, 1f, d));
        }

        if (p < 0.25f)
        {
            return Vector3.Lerp(spec.ReadyRightPalmPos, new Vector3(0.42f, 1.24f, 0.16f), p / 0.25f);
        }
        float s = (p - 0.25f) / 0.75f;
        Vector3 mid = new Vector3(0.08f, 1.18f, 0.50f);
        Vector3 end = new Vector3(-0.22f, 1.04f, 0.26f);
        return s < 0.5f
            ? Vector3.Lerp(new Vector3(0.42f, 1.24f, 0.16f), mid, s * 2f)
            : Vector3.Lerp(mid, end, (s - 0.5f) * 2f);
    }

    private static Quaternion ComputeFirearmRightHandIKRotation(Quaternion gunRot, Vector3 aimDir3D)
    {
        Vector3 gunRight = -(gunRot * Vector3.right);
        Vector3 gunUp = gunRot * Vector3.up;
        Vector3 fingersDir = (aimDir3D * 0.96f - gunUp * 0.28f).normalized;
        return Quaternion.LookRotation(fingersDir, gunRight);
    }

    private static Quaternion ComputeFirearmLeftHandIKRotation(Quaternion gunRot, Vector3 aimDir3D, bool isPistolGrip)
    {
        Vector3 gunRight = -(gunRot * Vector3.right);
        Vector3 gunUp = gunRot * Vector3.up;

        if (isPistolGrip)
        {
            Vector3 fingersDir = (gunRight * 0.48f + aimDir3D * 0.85f - gunUp * 0.20f).normalized;
            Vector3 backOfHandDir = (-gunRight * 0.88f + aimDir3D * 0.47f).normalized;
            return Quaternion.LookRotation(fingersDir, backOfHandDir);
        }

        Vector3 supportFingers = (gunRight * 0.78f + gunUp * 0.55f + aimDir3D * 0.30f).normalized;
        Vector3 supportBack = (-gunRight * 0.45f - gunUp * 0.89f).normalized;
        return Quaternion.LookRotation(supportFingers, supportBack);
    }

    private void SolveTwoBoneArmIK(
        Transform upperArm,
        Transform lowerArm,
        Transform hand,
        Vector3 targetWristPos,
        Vector3 elbowHintWorld,
        Quaternion targetHandIKRot,
        float weight)
    {
        if (upperArm == null || lowerArm == null || hand == null || weight <= 0.001f)
        {
            return;
        }

        Vector3 shoulderPos = upperArm.position;
        float upperLen = Vector3.Distance(shoulderPos, lowerArm.position);
        float lowerLen = Vector3.Distance(lowerArm.position, hand.position);
        if (upperLen < 0.01f || lowerLen < 0.01f)
        {
            return;
        }

        Vector3 toTarget = targetWristPos - shoulderPos;
        float rawDist = toTarget.magnitude;
        if (rawDist < 0.01f)
        {
            return;
        }

        float maxReach = (upperLen + lowerLen) * 0.995f;
        float minReach = Mathf.Abs(upperLen - lowerLen) + 0.01f;
        float clampedDist = Mathf.Clamp(rawDist, minReach, maxReach);
        Vector3 targetDir = toTarget / rawDist;

        float cosAngle = Mathf.Clamp((upperLen * upperLen + clampedDist * clampedDist - lowerLen * lowerLen) / (2f * upperLen * clampedDist), -1f, 1f);
        float upperAngleDeg = Mathf.Acos(cosAngle) * Mathf.Rad2Deg;

        Vector3 hintDir = elbowHintWorld - shoulderPos;
        Vector3 bendAxis = Vector3.Cross(targetDir, hintDir);
        if (bendAxis.sqrMagnitude < 1e-6f)
        {
            bendAxis = Vector3.Cross(targetDir, owner.up);
        }
        if (bendAxis.sqrMagnitude > 1e-6f)
        {
            bendAxis.Normalize();
            Vector3 desiredUpperDir = Quaternion.AngleAxis(upperAngleDeg, bendAxis) * targetDir;
            Vector3 currentUpperDir = (lowerArm.position - shoulderPos).normalized;
            Quaternion upperDelta = Quaternion.FromToRotation(currentUpperDir, desiredUpperDir);
            upperArm.rotation = Quaternion.Slerp(upperArm.rotation, upperDelta * upperArm.rotation, weight);
        }

        Vector3 currentLowerDir = (hand.position - lowerArm.position).normalized;
        Vector3 desiredLowerDir = targetWristPos - lowerArm.position;
        if (desiredLowerDir.sqrMagnitude > 1e-6f)
        {
            Quaternion lowerDelta = Quaternion.FromToRotation(currentLowerDir, desiredLowerDir.normalized);
            lowerArm.rotation = Quaternion.Slerp(lowerArm.rotation, lowerDelta * lowerArm.rotation, weight);
        }

        Quaternion desiredBoneRot = targetHandIKRot * Quaternion.Inverse(leftBoneToIKFrame);
        hand.rotation = Quaternion.Slerp(hand.rotation, desiredBoneRot, weight);
    }

    private static Vector3 ComputeGripOffsetInHandBone(
        Transform handBone, Transform middleProx, Transform indexProx, Transform littleProx, bool isRightHand)
    {
        if (handBone == null || middleProx == null)
        {
            return isRightHand ? new Vector3(0.072f, -0.034f, 0.006f) : new Vector3(-0.072f, 0.034f, -0.006f);
        }

        Vector3 fingerLocal = middleProx.localPosition.sqrMagnitude > 0.00001f ? middleProx.localPosition.normalized : Vector3.right;
        Vector3 acrossRaw = (indexProx != null && littleProx != null)
            ? (indexProx.localPosition - littleProx.localPosition)
            : (isRightHand ? Vector3.forward : -Vector3.forward);
        Vector3 across = acrossRaw.sqrMagnitude > 0.00001f ? acrossRaw.normalized : (isRightHand ? Vector3.forward : -Vector3.forward);
        Vector3 ortho = across - fingerLocal * Vector3.Dot(across, fingerLocal);
        across = ortho.sqrMagnitude > 0.00001f ? ortho.normalized : (isRightHand ? Vector3.forward : -Vector3.forward);

        Vector3 palmRaw = isRightHand
            ? Vector3.Cross(fingerLocal, across)
            : Vector3.Cross(across, fingerLocal);
        Vector3 palmLocal = palmRaw.sqrMagnitude > 0.00001f ? palmRaw.normalized : Vector3.down;

        return fingerLocal * 0.072f + palmLocal * 0.034f + across * 0.006f;
    }

    private static Quaternion ComputeLeftHandBoneToIKFrame(
        Transform handBone, Transform middleProx, Transform indexProx, Transform littleProx)
    {
        if (handBone == null || middleProx == null)
        {
            return Quaternion.LookRotation(Vector3.left, Vector3.down);
        }

        Vector3 fingerLocal = middleProx.localPosition.sqrMagnitude > 0.00001f ? middleProx.localPosition.normalized : Vector3.left;
        Vector3 acrossRaw = (indexProx != null && littleProx != null)
            ? (indexProx.localPosition - littleProx.localPosition)
            : -Vector3.forward;
        Vector3 across = acrossRaw.sqrMagnitude > 0.00001f ? acrossRaw.normalized : -Vector3.forward;
        Vector3 ortho = across - fingerLocal * Vector3.Dot(across, fingerLocal);
        across = ortho.sqrMagnitude > 0.00001f ? ortho.normalized : -Vector3.forward;
        Vector3 backRaw = -Vector3.Cross(across, fingerLocal);
        Vector3 backOfHandLocal = backRaw.sqrMagnitude > 0.00001f ? backRaw.normalized : Vector3.down;

        return Quaternion.LookRotation(fingerLocal, backOfHandLocal);
    }
}
