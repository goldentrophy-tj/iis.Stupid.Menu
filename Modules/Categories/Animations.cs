/*
 * ii's Stupid Menu  Modules/Categories/Animations.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.XR;
using Logs = iiMenu.Core.Logs;
using Manager = iiMenu.Modules.Manager;
using Module = iiMenu.Modules.Module;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Categories
{
    public static class Animations
    {
        public const string Category = "Animations";

        private static string Folder => $"{PluginInfo.BaseDirectory}/Animations";

        private const float RecordStep = 1f / 30f;

        [Serializable]
        private class Frame
        {
            public Vector3 body, head, left, right;
            public Quaternion bodyRot, headRot, leftRot, rightRot;
        }

        [Serializable]
        private class Recording
        {
            public string name;
            public float step = RecordStep;
            public List<Frame> frames = new List<Frame>();
        }

        private class Entry
        {
            public string key, title;
            public Recording recording;
            public AnimationClip clip;
            public string file;
            public System.Threading.Tasks.Task<ParsedAnimation> task;
            public AnimationCurve[] muscleCurves;
            public int[] muscleIndices;
            public AnimationCurve[] rootT, rootQ;
            public float length;
        }

        private static HumanPoseHandler poseHandler;
        private static HumanPose pose;
        private static Dictionary<string, int> muscleLookup;

        private static string MuscleKey(string name) =>
            name.Replace("LeftHand.", "Left ").Replace("RightHand.", "Right ").Replace('.', ' ').Trim().ToLowerInvariant();

        private static AnimationCurve BuildCurve(float[] data)
        {
            Keyframe[] keys = new Keyframe[data.Length / 4];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new Keyframe(data[i * 4], data[i * 4 + 1], data[i * 4 + 2], data[i * 4 + 3]);

            return new AnimationCurve(keys);
        }

        private static bool Prepare(Entry entry, ParsedAnimation parsed)
        {
            if (muscleLookup == null)
            {
                muscleLookup = new Dictionary<string, int>();
                string[] names = HumanTrait.MuscleName;
                for (int i = 0; i < names.Length; i++)
                    muscleLookup[MuscleKey(names[i])] = i;
            }

            List<AnimationCurve> curves = new List<AnimationCurve>();
            List<int> indices = new List<int>();
            entry.rootT = new AnimationCurve[3];
            entry.rootQ = new AnimationCurve[4];

            string[] axes = { "x", "y", "z", "w" };
            foreach (KeyValuePair<string, float[]> curve in parsed.curves)
            {
                bool root = false;
                for (int axis = 0; axis < 4 && !root; axis++)
                {
                    if (axis < 3 && curve.Key == "RootT." + axes[axis]) { entry.rootT[axis] = BuildCurve(curve.Value); root = true; }
                    else if (curve.Key == "RootQ." + axes[axis]) { entry.rootQ[axis] = BuildCurve(curve.Value); root = true; }
                }

                if (root || !muscleLookup.TryGetValue(MuscleKey(curve.Key), out int index))
                    continue;

                curves.Add(BuildCurve(curve.Value));
                indices.Add(index);
            }

            entry.muscleCurves = curves.ToArray();
            entry.muscleIndices = indices.ToArray();
            entry.length = parsed.length;
            return entry.muscleCurves.Length > 0 && entry.length > 0f;
        }

        private static readonly List<Entry> entries = new List<Entry>();
        private static readonly List<AssetBundle> bundles = new List<AssetBundle>();

        public static bool Loop = true;
        private static float speed = 1f;

        private static string requested, active;
        private static Entry playing;
        private static float playhead;
        private static Vector3 anchorOffset;
        private static Quaternion anchorRotation;

        private static string ModuleName(string key) => "Animation " + key;

        public static void SetSpeed(int value)
        {
            speed = Mathf.Clamp(value, 1, 40) / 10f;
            Movement.FortniteEmotes.SetCustomSpeed(speed);
        }

        public static Module[] BuildModules() => BaseModules().ToArray();

        private static List<Module> BaseModules() => new List<Module>
        {
            new Module { name = "Exit Animations", method = () => Manager.CurrentCategoryName = "Rig Mods", isTogglable = false, toolTip = "Returns you back to the rig mods." },
            new Module { name = "Stop Animation", method = StopCurrent, isTogglable = false, toolTip = "Stops the current animation." },
            Frontend.Classes.ButtonHelper.CreateNumeric("Animation Speed", 1, 40, 10, SetSpeed, value => $"{value * 10}%", "Speeds up or slows down animations in 10% steps. Applies immediately."),
            new Module { name = "Loop Animations", enabled = true, enableMethod = () => Loop = true, disableMethod = () => Loop = false, toolTip = "Repeats animations until you stop them." },
            new Module { name = $"Record Animation {Strings.Bracket("green", "LT")}", method = Record, toolTip = "Records your head and hands while you hold your <color=green>left trigger</color>, then saves it as an animation." },
            new Module { name = "Open Animations Folder", method = () => Files.Start(Files.GetGamePath() + $"/{Folder}"), isTogglable = false, toolTip = "Opens the folder your animations are stored in." },
            new Module { name = "Reload Animations", method = Reload, isTogglable = false, toolTip = "Reloads the animations folder." }
        };

        [RunOnLaunch(LaunchPriority.Macros)]
        public static void Initialize()
        {
            try { Reload(); }
            catch (Exception exception) { Logs.LogError($"Error with Animations.Reload() at {exception.StackTrace}: {exception.Message}"); }
        }

        public static void Reload()
        {
            StopCurrent();

            foreach (AssetBundle bundle in bundles)
                if (bundle != null)
                    bundle.Unload(true);

            bundles.Clear();
            entries.Clear();

            Directory.CreateDirectory(Folder);

            foreach (string file in Directory.GetFiles(Folder).OrderBy(Path.GetFileName))
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                string name = Path.GetFileNameWithoutExtension(file);

                try
                {
                    if (extension == ".json")
                    {
                        Recording recording = JsonUtility.FromJson<Recording>(File.ReadAllText(file));
                        if (recording != null && recording.frames != null && recording.frames.Count > 1)
                            entries.Add(new Entry { key = name, title = string.IsNullOrEmpty(recording.name) ? name : recording.name, recording = recording });

                        continue;
                    }

                    if (extension == ".txt" || extension == ".meta" || extension == ".md")
                        continue;

                    if (extension == ".anim")
                    {
                        if (AnimParser.IsTextAnimation(file))
                            entries.Add(new Entry { key = name, title = name, file = file });
                        else
                            Notifications.SendFormat("yellow", "ANIMATIONS", $"{Path.GetFileName(file)} is a binary .anim. Save the project with Force Text serialization to use it.");

                        continue;
                    }

                    AssetBundle bundle = AssetBundle.LoadFromFile(Path.GetFullPath(file));
                    if (bundle == null)
                    {
                        Logs.Log($"Could not load {Path.GetFileName(file)} as an animation bundle");
                        continue;
                    }

                    bundles.Add(bundle);
                    AnimationClip[] clips = bundle.LoadAllAssets<AnimationClip>().Where(clip => !clip.name.StartsWith("__preview__")).ToArray();
                    foreach (AnimationClip clip in clips)
                        entries.Add(new Entry
                        {
                            key = clips.Length == 1 && clip.name == name ? name : $"{name}/{clip.name}",
                            title = clips.Length == 1 ? clip.name : $"{name}: {clip.name}",
                            clip = clip
                        });
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                }
            }

            List<Module> modules = BaseModules();
            foreach (Entry entry in entries)
            {
                string key = entry.key;
                modules.Add(new Module
                {
                    name = ModuleName(key),
                    displayName = entry.title,
                    enableMethod = () => requested = key,
                    method = () => Run(key),
                    disableMethod = () => End(key),
                    excludeFromSave = true,
                    toolTip = entry.recording != null ? "Plays this recorded animation." : "Plays this animation clip on the emote rig."
                });
            }

            Manager.modules[Category] = modules.ToArray();

            if (Manager.CurrentCategoryName == Category)
                Frontend.Core.ReloadMenu();
        }

        private static bool PcStopHeld => !XRSettings.isDeviceActive && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.vKey.isPressed;

        public static void StopCurrent()
        {
            if (active != null)
                Manager.Toggle(ModuleName(active));
        }

        private static void End(string key)
        {
            if (requested == key)
                requested = null;

            if (active != key)
                return;

            active = null;

            if (poseHandler != null)
            {
                poseHandler.Dispose();
                poseHandler = null;
            }

            if (playing != null && (playing.clip != null || playing.file != null))
                Movement.FortniteEmotes.StopCustom();
            else if (VRRig.LocalRig != null)
                VRRig.LocalRig.enabled = true;

            playing = null;
        }

        private static void Run(string key)
        {
            if (GorillaTagger.Instance == null || VRRig.LocalRig == null)
                return;

            if (requested == key && active != key)
            {
                if (active != null)
                    Manager.Toggle(ModuleName(active));

                requested = null;

                Entry entry = entries.Find(e => e.key == key);
                if (entry == null || !Begin(entry))
                {
                    Manager.Toggle(ModuleName(key));
                    return;
                }

                active = key;
            }

            if (active != key || playing == null)
                return;

            if (Controllers.leftJoystickClick || PcStopHeld || !Step())
                Manager.Toggle(ModuleName(key));
        }

        private static bool Begin(Entry entry)
        {
            playing = entry;
            playhead = 0f;

            if (entry.clip != null)
            {
                if (Movement.FortniteEmotes.StartCustom(entry.clip, Loop, speed))
                    return true;

                playing = null;
                return false;
            }

            if (entry.file != null)
            {
                if (entry.muscleCurves == null && entry.task == null)
                    entry.task = System.Threading.Tasks.Task.Run(() => AnimParser.Parse(entry.file));

                Animator animator = Movement.FortniteEmotes.StartPose();
                if (animator == null)
                {
                    playing = null;
                    return false;
                }

                if (animator.avatar == null || !animator.avatar.isHuman)
                {
                    Notifications.SendFormat("red", "ANIMATIONS", "The emote rig is not humanoid, so it cannot play this animation.");
                    Movement.FortniteEmotes.StopCustom();
                    playing = null;
                    return false;
                }

                poseHandler = new HumanPoseHandler(animator.avatar, animator.transform);
                poseHandler.GetHumanPose(ref pose);
                return true;
            }

            VRRig rig = VRRig.LocalRig;
            Transform body = GorillaTagger.Instance.bodyCollider.transform;
            anchorOffset = rig.transform.position - body.position;
            anchorRotation = Quaternion.Euler(0f, rig.transform.eulerAngles.y, 0f);
            rig.enabled = false;
            return true;
        }

        private static bool Step()
        {
            if (playing.clip != null)
                return Movement.FortniteEmotes.FollowCustom(Loop);

            if (playing.file != null)
                return StepPose(playing);

            Recording recording = playing.recording;
            float total = (recording.frames.Count - 1) * recording.step;

            playhead += Time.deltaTime * speed;
            if (playhead >= total)
            {
                if (!Loop)
                    return false;

                playhead %= total;
            }

            float position = playhead / recording.step;
            int index = Mathf.Clamp((int)position, 0, recording.frames.Count - 2);
            float t = position - index;
            Frame a = recording.frames[index], b = recording.frames[index + 1];

            VRRig rig = VRRig.LocalRig;
            Vector3 origin = GorillaTagger.Instance.bodyCollider.transform.position + anchorOffset;

            rig.enabled = false;
            rig.transform.position = origin + anchorRotation * Vector3.Lerp(a.body, b.body, t);
            rig.transform.rotation = anchorRotation * Quaternion.Slerp(a.bodyRot, b.bodyRot, t);

            rig.head.rigTarget.position = origin + anchorRotation * Vector3.Lerp(a.head, b.head, t);
            rig.head.rigTarget.rotation = anchorRotation * Quaternion.Slerp(a.headRot, b.headRot, t);
            rig.leftHand.rigTarget.position = origin + anchorRotation * Vector3.Lerp(a.left, b.left, t);
            rig.leftHand.rigTarget.rotation = anchorRotation * Quaternion.Slerp(a.leftRot, b.leftRot, t);
            rig.rightHand.rigTarget.position = origin + anchorRotation * Vector3.Lerp(a.right, b.right, t);
            rig.rightHand.rigTarget.rotation = anchorRotation * Quaternion.Slerp(a.rightRot, b.rightRot, t);
            return true;
        }

        private static bool StepPose(Entry entry)
        {
            if (entry.muscleCurves == null)
            {
                if (!entry.task.IsCompleted)
                    return true;

                if (entry.task.IsFaulted || !Prepare(entry, entry.task.Result))
                {
                    Notifications.SendFormat("red", "ANIMATIONS", $"{entry.title} has no humanoid animation data.");
                    entry.task = null;
                    return false;
                }

                entry.task = null;
            }

            playhead += Time.deltaTime * speed;
            if (playhead >= entry.length)
            {
                if (!Loop)
                    return false;

                playhead %= entry.length;
            }

            for (int i = 0; i < entry.muscleCurves.Length; i++)
                pose.muscles[entry.muscleIndices[i]] = entry.muscleCurves[i].Evaluate(playhead);

            Vector3 bodyPosition = pose.bodyPosition;
            for (int axis = 0; axis < 3; axis++)
                if (entry.rootT[axis] != null)
                    bodyPosition[axis] = entry.rootT[axis].Evaluate(playhead);

            Quaternion q = pose.bodyRotation;
            Vector4 rotation = new Vector4(q.x, q.y, q.z, q.w);
            for (int axis = 0; axis < 4; axis++)
                if (entry.rootQ[axis] != null)
                    rotation[axis] = entry.rootQ[axis].Evaluate(playhead);

            pose.bodyPosition = bodyPosition;
            pose.bodyRotation = new Quaternion(rotation.x, rotation.y, rotation.z, rotation.w).normalized;

            poseHandler.SetHumanPose(ref pose);
            Movement.FortniteEmotes.FollowPose();
            return true;
        }

        private static Recording recording;
        private static Vector3 recordOrigin;
        private static Quaternion recordInverse;
        private static float nextSample;

        public static void Record()
        {
            VRRig rig = VRRig.LocalRig;
            if (rig == null || active != null)
                return;

            if (Controllers.leftTrigger > 0.5f)
            {
                if (recording == null)
                {
                    recording = new Recording();
                    recordOrigin = rig.transform.position;
                    recordInverse = Quaternion.Inverse(Quaternion.Euler(0f, rig.transform.eulerAngles.y, 0f));
                    nextSample = 0f;

                    Notifications.SendFormat("green", "RECORDING", "Started recording...");
                }

                References.InputPoller.leftControllerIndexFloat = 0f;

                if (Time.time >= nextSample)
                {
                    nextSample = Time.time + RecordStep;
                    recording.frames.Add(new Frame
                    {
                        body = recordInverse * (rig.transform.position - recordOrigin),
                        bodyRot = recordInverse * rig.transform.rotation,
                        head = recordInverse * (rig.head.rigTarget.position - recordOrigin),
                        headRot = recordInverse * rig.head.rigTarget.rotation,
                        left = recordInverse * (rig.leftHand.rigTarget.position - recordOrigin),
                        leftRot = recordInverse * rig.leftHand.rigTarget.rotation,
                        right = recordInverse * (rig.rightHand.rigTarget.position - recordOrigin),
                        rightRot = recordInverse * rig.rightHand.rigTarget.rotation
                    });
                }
            }
            else if (recording != null)
            {
                Recording finished = recording;
                recording = null;

                if (finished.frames.Count < 2)
                {
                    Notifications.SendFormat("red", "RECORDING", "That recording was too short.");
                    return;
                }

                Notifications.SendFormat("green", "RECORDING", "Stopped recording.");
                Frontend.Prompts.Prompt("Would you like to save your animation?", () =>
                    Frontend.Prompts.PromptText("Please name your animation:", () =>
                    {
                        string name = Frontend.Keyboard.keyboardInput;
                        if (string.IsNullOrEmpty(name))
                            name = $"Animation #{entries.Count + 1}";

                        finished.name = name;
                        File.WriteAllText(Path.Combine(Folder, Movement.FormatMacroName(name) + ".json"), JsonUtility.ToJson(finished));
                        Reload();
                    }, null, "Done", "Cancel"));
            }
        }
    }
}
