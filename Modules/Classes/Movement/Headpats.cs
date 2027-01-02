/*
 * ii's Stupid Menu  Modules/Classes/Movement/Headpats.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Interface;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Strokes on the head of another player or a test dummy. Pets have their own petting.</summary>
    public sealed class Headpats : MonoBehaviour
    {
        private const string User = "Headpats";
        private const float Crown = 0.23f, Wide = 0.17f, High = 0.14f, StrokeLength = 0.1f, SoundGap = 0.2f, AimReach = 2f;
        private static Headpats instance;
        private static ParticleSystem hearts;
        private static float soundAt;

        private readonly VRRig[] patting = new VRRig[2];
        private readonly Vector3[] last = new Vector3[2];
        private readonly float[] stroked = new float[2];
        private VRRig aimed;
        private bool posing;

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("pat");
            MoveNet.Pats = true;
            instance = new GameObject("Headpats").AddComponent<Headpats>();
            instance.transform.SetParent(ToyWorld.Root, false);
        }

        public static void Disable()
        {
            MoveNet.Pats = false;
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
            ToyWorld.Drop(User);
        }

        private void OnDestroy() => StopPosing();

        private void StopPosing()
        {
            if (posing)
                DesktopHands.Release(false);
            posing = false;
        }

        private void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            if (!DesktopHands.InVR)
                OnDesktop();
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                VRRig rig = null;
                Vector3 spot = default;
                if (!ToyPlayer.Grip(left) && !ToyPlayer.Trigger(left))
                {
                    ToyPlayer.Hand(left, out Vector3 hand, out _);
                    rig = HeadAt(hand, out spot);
                }
                if (rig != null && rig == patting[i])
                    Stroke(i, spot);
                else
                    stroked[i] = 0f;
                patting[i] = rig;
                last[i] = spot;
            }
        }

        private void Stroke(int hand, Vector3 spot)
        {
            stroked[hand] += Mathf.Min((spot - last[hand]).magnitude, StrokeLength);
            if (stroked[hand] < StrokeLength)
                return;
            stroked[hand] = 0f;
            VRRig rig = patting[hand];
            if (MoveNet.RefusesPats(rig))
                return;
            ToyPlayer.Vibrate(hand == 0, 0.35f, 0.06f);
            Show(rig, false);
            if (TestDummy.Of(rig) == null)
                MoveNet.SendPat(rig);
        }

        private static VRRig HeadAt(Vector3 hand, out Vector3 spot)
        {
            foreach (VRRig rig in Players.ActiveRigs)
                if (!rig.IsLocal() && On(rig, hand, out spot))
                    return rig;
            foreach (TestDummy dummy in TestDummy.Standing)
                if (On(dummy.Rig, hand, out spot))
                    return dummy.Rig;
            spot = default;
            return null;
        }

        private static bool On(VRRig rig, Vector3 hand, out Vector3 spot)
        {
            spot = default;
            if (rig == null || rig.headMesh == null)
                return false;
            spot = rig.headMesh.transform.InverseTransformPoint(hand);
            return Mathf.Abs(spot.y - Crown) < High && new Vector2(spot.x, spot.z).sqrMagnitude < Wide * Wide;
        }

        /// <summary>The top of a head.</summary>
        public static Vector3 Top(VRRig rig) => rig.headMesh.transform.TransformPoint(0f, Crown, 0f);

        private void OnDesktop()
        {
            if (!DesktopHands.Key(Key.H))
                aimed = null;
            else if (aimed == null)
                aimed = Aim();
            if (aimed == null || aimed.headMesh == null || (Top(aimed) - ToyPlayer.Head).magnitude > AimReach * ToyPlayer.Scale)
            {
                StopPosing();
                return;
            }
            posing = true;
            Transform head = aimed.headMesh.transform;
            DesktopHands.Hold(false, head.TransformPoint(0f, Crown + 0.05f, 0.1f * Mathf.Sin(Time.time * 6f)), ToyPlayer.Camera.rotation);
        }

        private static VRRig Aim()
        {
            VRRig best = null;
            float least = 25f;
            void Check(VRRig rig)
            {
                if (rig == null || rig.headMesh == null)
                    return;
                Vector3 way = rig.headMesh.transform.position - ToyPlayer.Head;
                float angle = Vector3.Angle(ToyPlayer.Camera.forward, way);
                if (way.magnitude < AimReach * ToyPlayer.Scale && angle < least)
                    (best, least) = (rig, angle);
            }
            foreach (VRRig rig in Players.ActiveRigs)
                if (!rig.IsLocal())
                    Check(rig);
            foreach (TestDummy dummy in TestDummy.Standing)
                Check(dummy.Rig);
            return best;
        }

        /// <summary>The hearts and the sound over a head.</summary>
        public static void Show(VRRig rig, bool guest)
        {
            Vector3 top = Top(rig);
            float scale = rig.headMesh.transform.lossyScale.x;
            if (rig.IsLocal())
                top += (ToyPlayer.Forward * 0.45f - Vector3.up * 0.05f) * scale;
            if (hearts == null)
                hearts = MakeHearts();
            hearts.Emit(new ParticleSystem.EmitParams
            {
                position = top + (Random.insideUnitSphere * 0.1f + Vector3.up * 0.08f) * scale,
                velocity = (Vector3.up * Random.Range(0.25f, 0.45f) + Random.insideUnitSphere * 0.12f) * scale,
                startSize = Random.Range(0.05f, 0.085f) * scale,
                startColor = Color.Lerp(new Color(1f, 0.32f, 0.5f), new Color(1f, 0.6f, 0.75f), Random.value),
                startLifetime = Random.Range(0.9f, 1.4f)
            }, 1);
            if (Time.time < soundAt)
                return;
            soundAt = Time.time + SoundGap;
            ToyWorld.Play("pat", top, 0.55f, share: guest ? null : SharedSounds.Toys);
        }

        /// <summary>Somebody else pats your head.</summary>
        public static void Felt(string from, bool announce)
        {
            Show(References.LocalRig, true);
            ToyPlayer.Vibrate(true, 0.25f, 0.08f);
            ToyPlayer.Vibrate(false, 0.25f, 0.08f);
            if (announce)
                Notifications.SendFormat("pink", "HEADPATS", from + " is patting your head.");
        }

        private static ParticleSystem MakeHearts()
        {
            GameObject holder = new GameObject("Hearts");
            holder.transform.SetParent(ToyWorld.Root, false);
            ParticleSystem system = holder.AddComponent<ParticleSystem>();
            system.Stop();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            main.playOnAwake = false;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.15f, 1.1f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.8f)));
            Texture2D heart = Heart();
            Material material = new Material(ToyPlayer.SpriteShader) { mainTexture = heart };
            OwnedAssets.Track(holder, heart);
            OwnedAssets.Track(holder, material);
            holder.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return system;
        }

        public static Texture2D Heart()
        {
            const int size = 64;
            Texture2D made = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = ((i % size + 0.5f) / size * 2f - 1f) * 1.25f, y = ((i / size + 0.5f) / size * 2f - 1f) * 1.25f + 0.08f;
                float round = x * x + y * y - 1f, inside = round * round * round - x * x * y * y * y;
                pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - inside * 12f) * 255f));
            }
            made.SetPixels32(pixels);
            made.Apply(true, true);
            return made;
        }
    }
}
