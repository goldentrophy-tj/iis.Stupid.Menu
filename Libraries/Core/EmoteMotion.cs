/*
 * ii's Stupid Menu  Libraries/Core/EmoteMotion.cs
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
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// The moves of one emote from the FortniteEmoteExtractor: an intro that plays once, then a part that repeats.
    /// Reads and poses the rig on its own, without an animation clip or an asset bundle.
    /// </summary>
    public sealed class EmoteMotion
    {
        [Serializable]
        public class Bone
        {
            public string name, human;
            public int parent;
            public float[] p, q;
        }

        private static readonly string[] BoneNames =
        {
            "Hips", "Spine1", "Spine2", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftArm", "LeftHand", "RightShoulder", "RightUpperArm", "RightArm", "RightHand",
            "LeftLeg", "LeftCalf", "LeftFoot", "LeftToes", "RightLeg", "RightCalf", "RightFoot", "RightToes"
        };

        private const int FingerCount = 6;
        private const float HipScale = 1f / 2000f;

        public readonly float Intro, Loop;
        private readonly int introFrames, frames;
        private readonly Vector3[] hips;
        private readonly Quaternion[] rotations;
        private readonly byte[] curls;

        public bool Loops => Loop > 0f;
        public float Length => Intro + Loop;

        public EmoteMotion(byte[] file)
        {
            using MemoryStream unpacked = new MemoryStream();
            using (GZipStream zip = new GZipStream(new MemoryStream(file), CompressionMode.Decompress))
                zip.CopyTo(unpacked);

            unpacked.Position = 0;
            using BinaryReader reader = new BinaryReader(unpacked);
            if (new string(reader.ReadChars(4)) != "FNE1")
                throw new InvalidDataException("not an emote file");

            Intro = reader.ReadSingle();
            Loop = reader.ReadSingle();
            introFrames = reader.ReadUInt16();
            frames = introFrames + reader.ReadUInt16();
            if (frames == 0 || Length <= 0f || unpacked.Length != 16 + frames * (6 + BoneNames.Length * 8 + FingerCount))
                throw new InvalidDataException("the emote file is damaged");

            hips = new Vector3[frames];
            for (int axis = 0; axis < 3; axis++)
                for (int i = 0; i < frames; i++)
                    hips[i][axis] = reader.ReadInt16() * HipScale;

            rotations = new Quaternion[frames * BoneNames.Length];
            for (int bone = 0; bone < BoneNames.Length; bone++)
            {
                for (int axis = 0; axis < 4; axis++)
                    for (int i = 0; i < frames; i++)
                        rotations[i * BoneNames.Length + bone][axis] = reader.ReadInt16() / (float)short.MaxValue;
                for (int i = 0; i < frames; i++)
                    rotations[i * BoneNames.Length + bone].Normalize();
            }

            curls = new byte[frames * FingerCount];
            for (int finger = 0; finger < FingerCount; finger++)
                for (int i = 0; i < frames; i++)
                    curls[i * FingerCount + finger] = reader.ReadByte();
        }

        /// <summary>Moves a time past the end back into the part that repeats.</summary>
        public float Wrap(float time) =>
            !Loops ? Mathf.Clamp(time, 0f, Length) : time < Length ? Mathf.Max(0f, time) : Intro + (time - Intro) % Loop;

        private void Locate(float time, out int a, out int b, out float blend)
        {
            time = Wrap(time);
            int loopFrames = frames - introFrames;
            float position;
            if (!Loops)
                position = time / Length * (frames - 1);
            else if (time < Intro)
                position = time / Intro * introFrames;
            else
                position = introFrames + (time - Intro) / Loop * loopFrames;

            a = Mathf.Clamp((int)position, 0, frames - 1);
            b = a + 1 < frames ? a + 1 : Loops ? introFrames : a;
            blend = Mathf.Clamp01(position - a);
        }

        /// <summary>Poses a rig from <see cref="SpawnRig"/>.</summary>
        public void Apply(Transform[] bones, float time)
        {
            Locate(time, out int a, out int b, out float blend);
            bones[0].localPosition = Vector3.Lerp(hips[a], hips[b], blend);
            for (int i = 0; i < BoneNames.Length; i++)
                bones[i].localRotation = Quaternion.Slerp(rotations[a * BoneNames.Length + i], rotations[b * BoneNames.Length + i], blend);
        }

        /// <summary>How far a finger is closed: thumb, index and middle of the left hand, then of the right.</summary>
        public float Curl(int finger, float time)
        {
            Locate(time, out int a, out int b, out float blend);
            return Mathf.Lerp(curls[a * FingerCount + finger], curls[b * FingerCount + finger], blend) / 255f;
        }

        public static Transform[] Bones(Transform model)
        {
            Dictionary<string, Transform> all = model.GetComponentsInChildren<Transform>(true).GroupBy(bone => bone.name).ToDictionary(same => same.Key, same => same.First());
            return Array.ConvertAll(BoneNames, name => all[name]);
        }

        /// <summary>An invisible human standing in a T-pose, that can also play any humanoid animation.</summary>
        public static GameObject SpawnRig(Bone[] description)
        {
            GameObject rig = new GameObject("iiMenu_EmoteRig");
            Transform[] parts = new Transform[description.Length];
            List<SkeletonBone> skeleton = new List<SkeletonBone>();
            List<HumanBone> human = new List<HumanBone>();
            for (int i = 0; i < description.Length; i++)
            {
                Bone bone = description[i];
                parts[i] = new GameObject(bone.name).transform;
                parts[i].SetParent(bone.parent < 0 ? rig.transform : parts[bone.parent], false);
                parts[i].localPosition = new Vector3(bone.p[0], bone.p[1], bone.p[2]);
                parts[i].localRotation = new Quaternion(bone.q[0], bone.q[1], bone.q[2], bone.q[3]);

                skeleton.Add(new SkeletonBone { name = bone.name, position = parts[i].localPosition, rotation = parts[i].localRotation, scale = Vector3.one });
                if (!string.IsNullOrEmpty(bone.human))
                    human.Add(new HumanBone { humanName = bone.human, boneName = bone.name, limit = new HumanLimit { useDefaultValues = true } });
            }

            GameObject model = parts[0].gameObject;
            Avatar avatar = AvatarBuilder.BuildHumanAvatar(model, new HumanDescription
            {
                skeleton = skeleton.ToArray(),
                human = human.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f
            });
            if (!avatar.isValid)
            {
                Object.Destroy(rig);
                throw new InvalidOperationException("the emote rig could not be built");
            }

            Animator animator = model.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.applyRootMotion = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = false;
            return rig;
        }
    }
}
