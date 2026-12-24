using System.Collections.Generic;
using UnityEngine;

// Retarget the grip once per avatar. Only the finger joints override the clip.
internal sealed class BattleWeaponGrip
{
    readonly Animator rig;
    readonly List<(Transform joint, Quaternion rotation)> fingers = new();
    Transform shaft, support;
    Vector3 supportPoint;
    Vector3 gripPoint;
    Quaternion singleHandRotation;
    float pairedWeight;
    bool hasPose;
    readonly List<AnimatorClipInfo> clips = new();
    bool ready;
    Transform staff, spine, shoulder, elbow, wrist;
    SkinnedMeshRenderer staffBearer;
    bool illusionist;

    public BattleWeaponGrip(Animator animator) => rig = animator;

    public void Apply()
    {
        if (!ready)
        {
            if (!rig.isInitialized || !rig.isHuman) return;
            Capture();
            ready = true;
        }

        foreach (var finger in fingers)
            finger.joint.localRotation = finger.rotation;

        if (staff && rig.isInitialized &&
            (rig.cullingMode == AnimatorCullingMode.AlwaysAnimate || (staffBearer && staffBearer.isVisible)))
            CarryStaff();
        if (!shaft || !support) return;
        // Follow the support palm only during paired-hand clips.
        rig.GetCurrentAnimatorClipInfo(0, clips);
        float weight = Paired(clips);
        if (rig.IsInTransition(0))
        {
            rig.GetNextAnimatorClipInfo(0, clips);
            weight += Paired(clips);
        }
        // The controller can blend out of a two-handed clip in just a few frames.
        // Ease the release and bound the twist when the palms cross.
        float dt = Mathf.Min(Time.deltaTime, .05f);
        Quaternion previous = shaft.localRotation;
        pairedWeight = hasPose ? Mathf.MoveTowards(pairedWeight, Mathf.Clamp01(weight), dt * 8f)
                               : Mathf.Clamp01(weight);
        weight = pairedWeight;
        shaft.localRotation = singleHandRotation;
        shaft.localPosition = gripPoint;
        // The sword/axe clips lead with the right hand. Polearms lead with the left.
        bool polearm = shaft.name == "Boss_ImmortalEmperor";
        float direction = polearm ? 1f : -1f;
        Vector3 axis = support.TransformPoint(supportPoint) - shaft.position;
        if (weight > 0 && axis.sqrMagnitude >= 1e-8f)
            AlignHands(axis, direction, polearm, weight);
        if (hasPose)
        {
            Quaternion desired = shaft.localRotation;
            shaft.localRotation = Quaternion.RotateTowards(previous, shaft.localRotation, 900f * dt);
            // The speed limit may have moved the handle after the initial IK solve.
            if (weight > 0 && Quaternion.Angle(desired, shaft.localRotation) > .1f)
                ReachHandle(polearm, weight);
        }
        hasPose = true;
        if (!polearm)
            shaft.position -= shaft.TransformVector(Vector3.up * .22f) * weight;
    }

    void AlignHands(Vector3 axis, float direction, bool polearm, float weight)
    {
        shaft.rotation = Quaternion.Slerp(Quaternion.identity,
            Quaternion.FromToRotation(shaft.up * direction, axis), weight) * shaft.rotation;
        ReachHandle(polearm, weight);
        // A short arm can reach its extension limit before the requested point.
        axis = support.TransformPoint(supportPoint) - shaft.position;
        if (axis.sqrMagnitude > 1e-8f)
            shaft.rotation = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(shaft.up * direction, axis), weight) * shaft.rotation;
    }

    void ReachHandle(bool polearm, float weight)
    {
        float spacing = polearm ? .55f : -.34f;
        Vector3 target = shaft.TransformPoint(Vector3.up * spacing);
        Reach(support.position + (target - support.TransformPoint(supportPoint)) * weight);
    }

    void Reach(Vector3 wrist)
    {
        var arm = rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var elbow = rig.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        var rotation = support.rotation;
        Vector3 delta = wrist - arm.position;
        float a = Vector3.Distance(arm.position, elbow.position);
        float b = Vector3.Distance(elbow.position, support.position);
        float d = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .0001f, a + b);
        Vector3 bend = Vector3.ProjectOnPlane(elbow.position - arm.position, delta).normalized;
        float x = (a * a + d * d - b * b) / (2 * d);
        Vector3 upper = delta.normalized * x + bend * Mathf.Sqrt(Mathf.Max(0, a * a - x * x));
        arm.rotation = Quaternion.FromToRotation(elbow.position - arm.position, upper) * arm.rotation;
        elbow.rotation = Quaternion.FromToRotation(support.position - elbow.position, wrist - elbow.position) * elbow.rotation;
        support.rotation = rotation;
    }

    static float Paired(List<AnimatorClipInfo> clips)
    {
        float weight = 0;
        foreach (var info in clips)
            if (info.clip.name.Contains("2H") || info.clip.name.Contains("Polearm") ||
                info.clip.name=="Block_Dode")
                weight += info.weight;
        return weight;
    }

    // The Illusionist's retargeted run arches the torso and swings the staff
    // through the robe. Blend corrections out with the locomotion states.
    void CarryStaff()
    {
        float weight = CarryWeight(rig.GetCurrentAnimatorStateInfo(0));
        if (rig.IsInTransition(0))
            weight = Mathf.SmoothStep(weight, CarryWeight(rig.GetNextAnimatorStateInfo(0)),
                rig.GetAnimatorTransitionInfo(0).normalizedTime);
        if (weight <= 0f) return;

        var root = rig.transform;
        if (illusionist)
            spine.rotation = Quaternion.AngleAxis(14f * weight, root.right) * spine.rotation;
        Aim(shoulder, elbow.position - shoulder.position,
            root.TransformDirection(.38f, -1f, -.08f), weight * .85f);
        Aim(elbow, wrist.position - elbow.position,
            root.TransformDirection(.12f, .25f, 1f), weight * .9f);
        Aim(wrist, staff.up, root.TransformDirection(.08f, 1f, .18f), weight);
    }

    float CarryWeight(AnimatorStateInfo state) =>
        state.IsName("Walking") ? 1f : illusionist && state.IsName("Idle") ? .85f : 0f;

    static void Aim(Transform joint, Vector3 from, Vector3 to, float weight)
    {
        joint.rotation = Quaternion.Slerp(Quaternion.identity,
            Quaternion.FromToRotation(from, to), weight) * joint.rotation;
    }

    void Capture()
    {
        var right = rig.GetBoneTransform(HumanBodyBones.RightHand);
        var left = rig.GetBoneTransform(HumanBodyBones.LeftHand);
        if (!right || !left) return;
        Transform main = Weapon(right), off = Weapon(left);
        if (main && main.name == "Sorcerer_Staff")
        {
            staff = main;
            staffBearer = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            illusionist = rig.avatar.name == "Sorcerer_IllusionistAvatar";
            spine = rig.GetBoneTransform(HumanBodyBones.Spine);
            shoulder = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            elbow = rig.GetBoneTransform(HumanBodyBones.RightLowerArm);
            wrist = right;
        }
        if (!main && !off) return;
        bool paired = main && !off && (main.name == "Berserker_Axe" ||
            main.name == "Brute_Club" || main.name == "Boss_ArenaKing" ||
            main.name == "Boss_MutationKing" || main.name == "Boss_ImmortalEmperor");

        // HumanPoseHandler can also write root and limb transforms. Restore the
        // evaluated frame exactly after extracting the retargeted finger pose.
        var saved = new List<(Transform bone, Vector3 position, Quaternion rotation)>();
        foreach (var bone in rig.GetComponentsInChildren<Transform>(true))
            saved.Add((bone, bone.localPosition, bone.localRotation));
        using var handler = new HumanPoseHandler(rig.avatar, rig.transform);
        var pose = new HumanPose();
        handler.GetHumanPose(ref pose);
        for (int i = 0; i < HumanTrait.MuscleCount; i++)
        {
            string muscle = HumanTrait.MuscleName[i];
            if (!muscle.EndsWith("Stretched") && !muscle.EndsWith("Spread")) continue;
            bool thumb = muscle.Contains("Thumb");
            pose.muscles[i] = muscle.EndsWith("Spread") ? 0f :
                thumb ? -.35f : muscle.Contains("2 Stretched") ? -.88f : -.65f;
        }
        try
        {
            handler.SetHumanPose(ref pose);
            if (main) Cache(HumanBodyBones.RightThumbProximal);
            if (off || paired) Cache(HumanBodyBones.LeftThumbProximal);
        }
        finally
        {
            foreach (var item in saved)
                item.bone.SetLocalPositionAndRotation(item.position, item.rotation);
        }
        foreach (var finger in fingers) finger.joint.localRotation = finger.rotation;
        Fit(right, main, HumanBodyBones.RightIndexProximal);
        Fit(left, off, HumanBodyBones.LeftIndexProximal);
        if (paired)
        {
            shaft = main;
            gripPoint = shaft.localPosition;
            singleHandRotation = shaft.localRotation;
            support = left;
            supportPoint = left.InverseTransformPoint(Palm(left, HumanBodyBones.LeftMiddleIntermediate));
        }
    }

    static Transform Weapon(Transform hand)
    {
        foreach (Transform child in hand)
            if (child.gameObject.activeSelf && child.GetComponent<MeshFilter>()) return child;
        return null;
    }

    void Cache(HumanBodyBones first)
    {
        for (int i = 0; i < 15; i++)
        {
            var joint = rig.GetBoneTransform(first + i);
            if (joint) fingers.Add((joint, joint.localRotation));
        }
    }

    Vector3 Palm(Transform hand, HumanBodyBones middle)
    {
        var joint = rig.GetBoneTransform(middle) ?? rig.GetBoneTransform(middle - 3);
        return joint ? Vector3.Lerp(hand.position, joint.position, .78f) : hand.position;
    }

    void Fit(Transform hand, Transform weapon, HumanBodyBones index)
    {
        if (!weapon || weapon.name == "Tank_Shield" || weapon.name == "Boss_CursedLibrarian") return;
        var a = rig.GetBoneTransform(index);
        var b = rig.GetBoneTransform(index + 9) ?? rig.GetBoneTransform(index + 6) ?? rig.GetBoneTransform(index + 3);
        if (!a) return;
        weapon.position = Palm(hand, index + 4);
        Vector3 axis;
        if (b) axis = a.position - b.position;
        else
        {
            // Mitten rigs have only a single finger chain.
            var mid = rig.GetBoneTransform(index + 1);
            var tip = rig.GetBoneTransform(index + 2);
            if (!mid || !tip) return;
            axis = Vector3.Cross(mid.position - a.position, tip.position - mid.position);
            if (index == HumanBodyBones.RightIndexProximal) axis = -axis;
        }
        weapon.rotation = Quaternion.FromToRotation(weapon.up, axis.normalized) * weapon.rotation;
    }
}
