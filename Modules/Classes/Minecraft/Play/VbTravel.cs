/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbTravel.cs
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
using iiMenu.Libraries.Networking;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>Takes you to another world and back, and shows its sky and fog only to you while you are there.</summary>
    internal static class VbTravel
    {
        private const float GiveUp = 15f;
        private static readonly int fogColor = Shader.PropertyToID("_ZoneGroundFogColor"), fogSize = Shader.PropertyToID("_ZoneGroundFogDepthFadeSq"), fogTop = Shader.PropertyToID("_ZoneGroundFogHeight"), fogFade = Shader.PropertyToID("_ZoneGroundFogHeightFade");

        private static Vector3? going;
        private static Vector3 left, last;
        private static float since;
        private static int seed;
        private static GameObject dome;

        /// <summary>The other world you are in, null on the map.</summary>
        public static VbRealm In { get; private set; }
        /// <summary>It is not done yet.</summary>
        public static bool Going => going.HasValue;

        /// <summary>Brings your head there as soon as the blocks around it are solid. It has to be a free place.</summary>
        public static void Go(Vector3 head)
        {
            if (!going.HasValue)
                since = Time.time;
            going = head;
        }

        /// <summary>To the place on the map that you came from. Does nothing on the map.</summary>
        public static void Home()
        {
            going = null;
            if (In == null)
                return;
            Arrive(left);
        }

        public static void Update()
        {
            Vector3 head = ToyPlayer.Head;
            VbRealm here = VbRealm.Of(head);
            if (here == null && In != null && (head - last).sqrMagnitude < 400f || In != null && here == In && VbRealm.Seed != seed)
            {
                // Through the wall, or this world is gone
                Home();
                return;
            }
            last = head;
            if (here == null)
                left = head;
            if (here != In)
            {
                Leave();
                if (here != null)
                    Enter(here);
            }
            VbRealm.Stream(head, going);
            if (going.HasValue && (VbRealm.Of(going.Value) == null || VbMesh.There(going.Value)))
            {
                Arrive(going.Value);
                going = null;
                return;
            }
            if (Time.time > since + GiveUp)
                going = null;
            if (here == null)
                return;
            // Nothing below you is solid yet
            if (!VbMesh.There(head))
                References.Rigidbody.linearVelocity = Vector3.zero;
            Shader.SetGlobalVector(fogColor, here.Sky);
            Shader.SetGlobalFloat(fogSize, 1f / (here.Fog * here.Fog));
            Shader.SetGlobalFloat(fogTop, float.MaxValue);
            Shader.SetGlobalFloat(fogFade, 0f);
            dome.transform.position = head;
        }

        private static void Arrive(Vector3 head)
        {
            VbSounds.Play("portal_travel", ToyPlayer.Head, 0.6f);
            LocalPlayer.TeleportPlayer(head);
            last = head;
            if (VbRealm.Of(head) == null)
                Leave();
        }

        private static void Enter(VbRealm realm)
        {
            In = realm;
            seed = VbRealm.Seed;
            dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "iiMenu_VbSky";
            Object.DestroyImmediate(dome.GetComponent<Collider>());
            dome.transform.SetParent(ToyWorld.Root, false);
            dome.transform.localScale = Vector3.one * (realm.Fog * 2f + 10f);
            Renderer renderer = dome.GetComponent<Renderer>();
            renderer.sharedMaterial = new Material(ToyPlayer.UnlitShader) { name = "iiMenu_VbSky", color = realm.Sky.gamma };
            renderer.sharedMaterial.SetFloat("_Cull", 1f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void Leave()
        {
            if (In == null)
                return;
            In = null;
            if (dome != null)
            {
                Object.Destroy(dome.GetComponent<Renderer>().sharedMaterial);
                Object.Destroy(dome);
            }
            dome = null;
            if (ManagerRegistry.ZoneShaderSettings != null)
                ManagerRegistry.ZoneShaderSettings.BecomeActiveInstance(true);
        }

        public static void Disable() => Home();
    }
}
