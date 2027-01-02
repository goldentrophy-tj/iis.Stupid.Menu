/*
 * ii's Stupid Menu  Modules/Classes/Body/HumanBody.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace iiMenu.Modules.Classes.Body
{
    /// <summary>
    /// Turns the pose of a humanoid skeleton into two gorilla rigs: an upright one for the upper body and an
    /// upside-down one whose arms are the legs. Hand positions are local to the rig, the way the game sends them.
    /// </summary>
    public static class HumanBody
    {
        [Serializable]
        public struct Arm
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 elbow;
        }

        [Serializable]
        public struct Rig
        {
            public Vector3 position;
            public Quaternion rotation;
            public Quaternion head;
            public Arm left;
            public Arm right;
        }

        /// <summary>Where a foot is in the world, which way its sole faces and which way the knee bends.</summary>
        public struct Foot
        {
            public Vector3 position;
            public Quaternion sole;
            public Vector3 knee;
        }

        public const float TorsoLength = 0.4f;
        public const float HeadHeight = HipHeight + TorsoLength;
        private const float HipHeight = 0.883f;
        private const float HipsBack = 0.03f;
        private const float AnkleDrop = 0f;
        private const float ArmLength = 0.788f;
        private const float ArmReach = ArmLength / 0.49f;
        private const float HipWidth = 0.09f;
        private const float LegReach = 0.85f;

        private static readonly Vector3 LeftShoulder = new Vector3(-0.13f, -0.026f, -0.027f);
        private static readonly Vector3 RightShoulder = new Vector3(0.13f, -0.026f, -0.027f);

        private static readonly Quaternion BodySpace = new Quaternion(0.7071068f, 0f, 0f, -0.7071068f) * new Quaternion(0.7525f, 0f, 0f, 0.6586f);
        private static readonly Quaternion LeftShoulderSpace = BodySpace * new Quaternion(-0.59150106f, 0.3665933f, 0.20795153f, 0.68738055f);
        private static readonly Quaternion RightShoulderSpace = BodySpace * new Quaternion(-0.591501f, -0.3665933f, -0.20795153f, 0.6873807f);

        private static readonly Quaternion Upright = Quaternion.Euler(0f, 0f, 90f);
        private static readonly Quaternion UpsideDown = Quaternion.Euler(0f, 0f, 180f);
        public static readonly Quaternion TuckedHead = Quaternion.Euler(23f, -94f, 169f);

        private static readonly Quaternion LeftFootRest = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0f, 0.88f, 0.48f), Vector3.left));
        private static readonly Quaternion RightFootRest = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0f, -0.88f, -0.48f), Vector3.left));
        private static readonly Quaternion LeftHandAsFoot = Quaternion.LookRotation(Vector3.right, Vector3.forward);
        private static readonly Quaternion RightHandAsFoot = Quaternion.LookRotation(Vector3.left, Vector3.forward);

        public static Rig Top(Animator human)
        {
            Transform chest = human.GetBoneTransform(HumanBodyBones.Neck).parent;
            Rig rig = new Rig { rotation = chest.rotation * Upright };
            rig.position = Hips(human) + rig.rotation * Vector3.up * TorsoLength;
            rig.head = Quaternion.Inverse(rig.rotation) * human.GetBoneTransform(HumanBodyBones.Head).rotation * Upright;
            rig.left = UpperArm(human, rig, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, LeftShoulder, LeftShoulderSpace, Quaternion.Euler(0f, 0f, 75f));
            rig.right = UpperArm(human, rig, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, RightShoulder, RightShoulderSpace, Quaternion.Euler(180f, 0f, -75f));
            return rig;
        }

        /// <summary>Legs that hang from the bottom of the given upper body.</summary>
        public static Rig Legs(Animator human, Rig top)
        {
            Vector3 hips = Hips(human);
            Vector3 wanted = top.position - top.rotation * Vector3.up * TorsoLength;
            Vector3 feetOffset = Vector3.ProjectOnPlane(wanted - hips, Vector3.up);

            Rig rig = Hang(top);
            rig.right = Leg(human, rig, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, feetOffset, LeftFootRest, RightHandAsFoot, RightShoulderSpace);
            rig.left = Leg(human, rig, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, feetOffset, RightFootRest, LeftHandAsFoot, LeftShoulderSpace);
            return rig;
        }

        /// <summary>Makes one of the legs hanging from the given upper body reach for a tracked foot.</summary>
        public static void Reach(ref Rig legs, Rig top, bool left, Foot foot)
        {
            if (left)
                legs.right = Leg(legs, Socket(top, true), foot, RightHandAsFoot, RightShoulderSpace);
            else
                legs.left = Leg(legs, Socket(top, false), foot, LeftHandAsFoot, LeftShoulderSpace);
        }

        /// <summary>Which way an arm of an upright rig bends. The elbow and hand are local to the rig.</summary>
        public static Vector3 Elbow(bool left, Vector3 elbow, Vector3 hand) =>
            Elbow(new Rig { rotation = Quaternion.identity }, left ? LeftShoulderSpace : RightShoulderSpace, left ? LeftShoulder : RightShoulder, elbow, hand, Vector3.back);

        /// <summary>Which way an arm bends on a rig with the given rotation. The joints are in the world and can be from a body of another size.</summary>
        public static Vector3 Elbow(bool left, Quaternion rotation, Vector3 shoulder, Vector3 elbow, Vector3 hand) =>
            Elbow(new Rig { rotation = rotation }, left ? LeftShoulderSpace : RightShoulderSpace, shoulder, elbow, hand, rotation * Vector3.back);

        /// <summary>An arm that puts its hand somewhere in the world, with the way the fingers and the palm point.</summary>
        public static Arm Reach(Rig rig, bool left, Vector3 hand, Vector3 fingers, Vector3 palm, Vector3 bend)
        {
            Vector3 start = rig.position + rig.rotation * (left ? LeftShoulder : RightShoulder);
            Vector3 end = start + Vector3.ClampMagnitude(hand - start, ArmLength);
            Quaternion toRig = Quaternion.Inverse(rig.rotation);
            return new Arm
            {
                position = toRig * (end - rig.position),
                rotation = toRig * Quaternion.LookRotation(Vector3.Cross(left ? -palm : palm, fingers), fingers),
                elbow = (Quaternion.Inverse(rig.rotation * (left ? LeftShoulderSpace : RightShoulderSpace)) * Vector3.ProjectOnPlane(bend, end - start)).normalized
            };
        }

        /// <summary>Where a leg starts.</summary>
        public static Vector3 Socket(Rig top, bool left) => top.position + top.rotation * new Vector3(left ? -HipWidth : HipWidth, -TorsoLength, 0f);

        private static Rig Hang(Rig top)
        {
            Rig rig = new Rig { rotation = top.rotation * UpsideDown, head = TuckedHead };
            rig.position = top.position - top.rotation * Vector3.up * TorsoLength - top.rotation * Vector3.forward * HipsBack - rig.rotation * new Vector3(0f, LeftShoulder.y, LeftShoulder.z);
            return rig;
        }

        private static Arm Leg(Rig rig, Vector3 start, Foot foot, Quaternion handAsFoot, Quaternion shoulderSpace)
        {
            Vector3 end = start + Vector3.ClampMagnitude(foot.position - start, LegReach);
            Quaternion toRig = Quaternion.Inverse(rig.rotation);
            return new Arm
            {
                position = toRig * (end - rig.position),
                rotation = toRig * foot.sole * handAsFoot,
                elbow = (Quaternion.Inverse(rig.rotation * shoulderSpace) * Vector3.ProjectOnPlane(foot.knee, end - start)).normalized
            };
        }

        public static Vector3 Hips(Animator human) =>
            (human.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position + human.GetBoneTransform(HumanBodyBones.RightUpperLeg).position) / 2f;

        private static Arm UpperArm(Animator human, Rig rig, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 shoulder, Quaternion shoulderSpace, Quaternion handOffset)
        {
            Vector3 start = human.GetBoneTransform(upper).position;
            Vector3 middle = human.GetBoneTransform(lower).position;
            Transform end = human.GetBoneTransform(hand);
            Quaternion toRig = Quaternion.Inverse(rig.rotation);
            return new Arm
            {
                position = shoulder + toRig * (end.position - start) * ArmReach,
                rotation = toRig * end.rotation * handOffset,
                elbow = Elbow(rig, shoulderSpace, start, middle, end.position, rig.rotation * Vector3.back)
            };
        }

        private static Arm Leg(Animator human, Rig rig, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot, Vector3 offset, Quaternion footRest, Quaternion handAsFoot, Quaternion shoulderSpace)
        {
            Vector3 start = human.GetBoneTransform(upper).position;
            Vector3 middle = human.GetBoneTransform(lower).position;
            Transform end = human.GetBoneTransform(foot);
            Quaternion toRig = Quaternion.Inverse(rig.rotation);
            Quaternion sole = end.rotation * footRest;
            return new Arm
            {
                position = toRig * (end.position + offset - sole * Vector3.up * AnkleDrop - rig.position),
                rotation = toRig * sole * handAsFoot,
                elbow = Elbow(rig, shoulderSpace, start, middle, end.position, sole * Vector3.forward)
            };
        }

        // A straight limb has no bend to read, so it leans on the natural way it would bend.
        private static Vector3 Elbow(Rig rig, Quaternion shoulderSpace, Vector3 start, Vector3 middle, Vector3 end, Vector3 natural)
        {
            Vector3 bend = Vector3.ProjectOnPlane(middle - start, end - start) + natural * 0.05f;
            return (Quaternion.Inverse(rig.rotation * shoulderSpace) * bend).normalized;
        }
    }

    /// <summary>
    /// Full body tracking the way VRChat does it. You stand like the body does, and every tracker then keeps the
    /// distance and angle it had to its body part. Everything is scaled around the head so your feet meet the ground.
    /// </summary>
    public sealed class BodyCalibration
    {
        public enum Part { Waist, Chest, LeftElbow, RightElbow, LeftFoot, RightFoot, LeftKnee, RightKnee }

        /// <summary>The T-pose of the body, standing on the origin and facing forward.</summary>
        public sealed class Rest
        {
            public HumanBody.Rig top;
            public HumanBody.Rig legs;

            public Rest(Animator human)
            {
                Raise(human, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, Vector3.left);
                Raise(human, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, Vector3.right);
                top = HumanBody.Top(human);
                legs = HumanBody.Legs(human, top);
            }

            // The model comes with its arms hanging down.
            private static void Raise(Animator human, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 way)
            {
                Transform start = human.GetBoneTransform(upper), middle = human.GetBoneTransform(lower), end = human.GetBoneTransform(hand);
                start.rotation = Quaternion.FromToRotation(middle.position - start.position, way) * start.rotation;
                middle.rotation = Quaternion.FromToRotation(end.position - middle.position, way) * middle.rotation;
            }
        }

        /// <summary>Where every part is in the T-pose, measured from the ground under the head.</summary>
        public static readonly Vector3[] Places =
        {
            new Vector3(0f, 0.883f, 0f),
            new Vector3(0f, 1.132f, 0f),
            new Vector3(-0.43f, 1.22f, -0.03f),
            new Vector3(0.43f, 1.22f, -0.03f),
            new Vector3(-0.111f, 0.101f, -0.068f),
            new Vector3(0.114f, 0.101f, -0.068f),
            new Vector3(-0.111f, 0.535f, -0.002f),
            new Vector3(0.114f, 0.535f, -0.002f)
        };

        private static readonly float[] Radius = { 0.35f, 0.25f, 0.3f, 0.3f, 0.35f, 0.35f, 0.25f, 0.25f };

        public readonly float Scale;
        private readonly int[] trackers = Enumerable.Repeat(-1, Places.Length).ToArray();
        private readonly Vector3[] offsets = new Vector3[Places.Length];
        private readonly Quaternion[] turns = new Quaternion[Places.Length];

        /// <summary>Height is how tall the body is from its feet to the head position that is passed in.</summary>
        public BodyCalibration(Vector3 head, float yaw, float floor, float height, IReadOnlyDictionary<int, Pose> poses)
        {
            Scale = height / Mathf.Max(head.y - floor, 0.5f);
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 feet = head + Vector3.down * height;
            Vector3[] goals = Places.Select(place => feet + facing * place).ToArray();

            // The closest pairs go first, so a lone chest tracker is not taken for the waist.
            var pairs = from part in Enumerable.Range(0, goals.Length)
                        from tracker in poses
                        let distance = Vector3.Distance(Scaled(head, tracker.Value.position), goals[part])
                        where distance < Radius[part]
                        orderby distance
                        select (part, tracker: tracker.Key, pose: tracker.Value);

            foreach ((int part, int tracker, Pose pose) in pairs)
            {
                if (trackers[part] != -1 || trackers.Contains(tracker)) continue;
                Quaternion toTracker = Quaternion.Inverse(pose.rotation);
                trackers[part] = tracker;
                offsets[part] = toTracker * (goals[part] - Scaled(head, pose.position));
                turns[part] = toTracker * facing;
            }
        }

        public bool Has(Part part) => trackers[(int)part] != -1;

        public bool Uses(Part part, int tracker) => trackers[(int)part] == tracker;

        /// <summary>Whether the part has a tracker that is on right now.</summary>
        public bool Tracks(Part part, IReadOnlyDictionary<int, Pose> poses) => poses.ContainsKey(trackers[(int)part]);

        public Vector3 Scaled(Vector3 head, Vector3 position) => head + (position - head) * Scale;

        private bool Find(Part part, Vector3 head, IReadOnlyDictionary<int, Pose> poses, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!poses.TryGetValue(trackers[(int)part], out Pose pose)) return false;
            position = Scaled(head, pose.position) + pose.rotation * offsets[(int)part];
            rotation = pose.rotation * turns[(int)part];
            return true;
        }

        /// <summary>Which way the upper body leans and faces, if anything on it is tracked.</summary>
        public bool Torso(Vector3 head, IReadOnlyDictionary<int, Pose> poses, out Quaternion torso)
        {
            bool waist = Find(Part.Waist, head, poses, out Vector3 hips, out torso);
            if (Find(Part.Chest, head, poses, out _, out Quaternion chest))
                torso = chest;
            else if (!waist)
                return false;

            if (!waist) return true;

            Vector3 up = (head - hips).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(torso * Vector3.forward, up);
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.ProjectOnPlane(torso * Vector3.down, up);
            torso = Quaternion.LookRotation(forward, up);
            return true;
        }

        /// <summary>Where the elbow is in the world. Your hands are not scaled, so this is not either.</summary>
        public bool Elbow(bool left, Vector3 head, IReadOnlyDictionary<int, Pose> poses, out Vector3 position)
        {
            bool found = Find(left ? Part.LeftElbow : Part.RightElbow, head, poses, out position, out _);
            position = head + (position - head) / Scale;
            return found;
        }

        /// <summary>Moves the legs whose feet are tracked and leaves the others how they were.</summary>
        public HumanBody.Rig Legs(HumanBody.Rig top, HumanBody.Rig legs, Vector3 head, IReadOnlyDictionary<int, Pose> poses)
        {
            if (!Find(Part.Waist, head, poses, out _, out Quaternion facing))
                facing = top.rotation;

            Leg(true, Part.LeftFoot, Part.LeftKnee);
            Leg(false, Part.RightFoot, Part.RightKnee);
            return legs;

            void Leg(bool left, Part foot, Part knee)
            {
                if (!Find(foot, head, poses, out Vector3 position, out Quaternion sole)) return;
                Vector3 bend = facing * new Vector3(0f, 0.3f, 1f) + sole * Vector3.forward * 0.5f;
                if (Find(knee, head, poses, out Vector3 middle, out _))
                {
                    Vector3 start = HumanBody.Socket(top, left);
                    bend = Vector3.ProjectOnPlane(middle - start, position - start) + bend * 0.05f;
                }
                HumanBody.Reach(ref legs, top, left, new HumanBody.Foot { position = position, sole = sole, knee = bend });
            }
        }
    }

    /// <summary>Blends idle, walk, run, jump, fall and landing clips on a humanoid from how it is moving.</summary>
    public sealed class HumanAnimator
    {
        public const float WalkSpeed = 2f;
        public const float RunSpeed = 5.335f;
        public static readonly string[] ClipNames = { "Idle", "Walk", "Run", "Jump", "Fall", "WalkLand", "RunLand" };

        private const int Idle = 0, Walk = 1, Run = 2, Jump = 3, Fall = 4, WalkLand = 5, RunLand = 6;
        private const float BlendTime = 0.13f;

        private readonly Animator animator;
        private readonly AnimationClip[] clips;
        private readonly AnimationClipPlayable[] playables;
        private readonly float[] weights;
        private readonly float[] times;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private int state;
        private float stateTime;
        private float phase;

        public HumanAnimator(Animator animator, AnimationClip[] clips)
        {
            this.animator = animator;
            this.clips = clips;
            weights = new float[clips.Length];
            times = new float[clips.Length];
            playables = new AnimationClipPlayable[clips.Length];
            weights[Idle] = 1f;

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            graph = PlayableGraph.Create("iiMenu_Human");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                playables[i] = AnimationClipPlayable.Create(graph, clips[i]);
                playables[i].SetApplyFootIK(true);
                graph.Connect(playables[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Human", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        public void Destroy()
        {
            if (graph.IsValid())
                graph.Destroy();
        }

        /// <summary>Speed is along the way the legs face, so it is negative when backing up.</summary>
        public void Step(float deltaTime, float speed, float verticalSpeed, bool grounded)
        {
            float pace = Mathf.Abs(speed);
            stateTime += deltaTime;

            bool airborne = state == Jump || state == Fall;
            bool landing = (state == WalkLand || state == RunLand) && stateTime < (pace > 0.1f ? 0.18f : 0.3f);
            if (!grounded)
            {
                if (!airborne)
                    Enter(verticalSpeed > 1f ? Jump : Fall);
                else if (state == Jump && stateTime > 0.3f)
                    Enter(Fall);
            }
            else if (airborne)
                Enter(pace > 3f ? RunLand : WalkLand);
            else if (!landing)
                state = Idle;

            float walking = Mathf.Clamp01(pace / WalkSpeed);
            float running = Mathf.InverseLerp(WalkSpeed, RunSpeed, pace);
            float cycle = Mathf.Lerp(clips[Walk].length, clips[Run].length, running);
            float stride = Mathf.Max(pace / Mathf.Lerp(WalkSpeed, RunSpeed, running), pace > 0.05f ? 0.6f : 0f);
            phase = Mathf.Repeat(phase + Mathf.Sign(speed) * stride * deltaTime / cycle, 1f);

            float total = 0f;
            for (int i = 0; i < clips.Length; i++)
            {
                float goal = state != Idle ? (i == state ? 1f : 0f)
                    : i == Idle ? 1f - walking
                    : i == Walk ? walking - running
                    : i == Run ? running : 0f;
                weights[i] = Mathf.MoveTowards(weights[i], goal, deltaTime / BlendTime);
                total += weights[i];
            }

            for (int i = 0; i < clips.Length; i++)
            {
                times[i] += deltaTime;
                float length = clips[i].length;
                float time = i == Walk || i == Run ? phase * length : i == Idle || i == Fall ? Mathf.Repeat(times[i], length) : Mathf.Min(times[i], length);
                mixer.SetInputWeight(i, weights[i] / total);
                // Setting it twice stops the playable from also sweeping over the jump in time.
                playables[i].SetTime(time);
                playables[i].SetTime(time);
            }

            Transform body = animator.transform;
            Vector3 position = body.position;
            Quaternion rotation = body.rotation;
            graph.Evaluate(0f);
            body.SetPositionAndRotation(position, rotation);
        }

        private void Enter(int next)
        {
            state = next;
            stateTime = 0f;
            times[next] = 0f;
        }
    }
}
