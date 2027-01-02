/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreLooks.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * Ported from MonkeRip, Copyright (C) 2026 itsreallyhex, GPL-3.0
 * https://github.com/itsreallyhex/MonkeRip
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
using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Gore
{
    public static class Looks
    {
        const string File = "gore-v1";

        static readonly List<Action> waiting = new List<Action>();
        static Shader skin;
        static bool asked;

        public static bool Settled { get; private set; }
        public static bool Ready => Flesh != null;
        public static Material Flesh { get; private set; }
        public static Material Splat { get; private set; }
        public static Material Drop { get; private set; }

        public static Material NewSkin()
        {
            if (!Ready) return null;
            var material = new Material(skin) { name = "iiMenu_Gore skin" };
            material.SetColor("_Meat", Meat);
            material.SetColor("_Clot", Clot);
            return material;
        }

        static Color Meat => new Color(Tuning.FleshMeat[0], Tuning.FleshMeat[1], Tuning.FleshMeat[2]);
        static Color Clot => new Color(Tuning.FleshClot[0], Tuning.FleshClot[1], Tuning.FleshClot[2]);

        public static void Load(Action then)
        {
            if (Settled) { then(); return; }
            waiting.Add(then);
            if (asked) return;
            asked = true;
            AssetBundleLoader.EnsureServer($"Gore/{File}", null, bundle =>
            {
                Use(bundle);
                Settled = true;
                foreach (Action action in waiting) action();
                waiting.Clear();
            }, 30);
        }

        static void Use(AssetBundle bundle)
        {
            Shader flesh = bundle != null ? bundle.LoadAsset<Shader>("GoreFlesh") : null, blood = bundle != null ? bundle.LoadAsset<Shader>("GoreBlood") : null;
            skin = bundle != null ? bundle.LoadAsset<Shader>("GoreSkin") : null;
            if (flesh == null || blood == null || skin == null || !flesh.isSupported || !blood.isSupported || !skin.isSupported)
            {
                Logs.LogWarning("Gore shaders did not load, using plain ones");
                return;
            }

            Flesh = new Material(flesh) { name = "iiMenu_Gore flesh" };
            Flesh.SetColor("_Meat", Meat);
            Flesh.SetColor("_Clot", Clot);
            Flesh.SetFloat("_Wet", Tuning.FleshWet);
            Flesh.SetFloat("_Scale", Tuning.FleshNoise);
            Splat = Mix(blood, 0, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, (int)RenderQueue.Transparent - 10);
            Drop = Mix(blood, 1, BlendMode.One, BlendMode.Zero, (int)RenderQueue.AlphaTest);
        }

        static Material Mix(Shader blood, int drop, BlendMode source, BlendMode destination, int queue)
        {
            var material = new Material(blood) { renderQueue = queue };
            material.SetFloat("_Drop", drop);
            material.SetFloat("_SrcBlend", (float)source);
            material.SetFloat("_DstBlend", (float)destination);
            material.SetFloat("_ZWrite", drop);
            return material;
        }

        public static void Stereo(ScriptableRenderContext context, Camera camera)
        {
            if (camera.stereoEnabled && XRSettings.stereoRenderingMode == XRSettings.StereoRenderingMode.SinglePassInstanced)
                Shader.EnableKeyword(Keyword);
            else
                Shader.DisableKeyword(Keyword);
        }

        public const string Keyword = "IIMENU_GORE_STEREO";

        public static Color FurOf(Renderer body)
        {
            var plain = new Color(0.5f, 0.32f, 0.18f);
            if (body == null) return plain;
            if (body.HasPropertyBlock())
            {
                var block = new MaterialPropertyBlock();
                body.GetPropertyBlock(block, 0);
                if (!block.isEmpty && block.HasColor("_BaseColor")) return block.GetColor("_BaseColor");
            }
            Material material = body.sharedMaterial;
            return material == null ? plain : material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : plain;
        }
    }

    public sealed class GoreDriver : MonoBehaviour
    {
        static GoreDriver instance;
        Rip rip;

        public static bool Running => instance != null && instance.rip != null;

        public static void Begin()
        {
            if (instance == null)
            {
                instance = new GameObject("iiMenu_Gore").AddComponent<GoreDriver>();
                DontDestroyOnLoad(instance.gameObject);
            }
            if (instance.rip == null && ToyPlayer.Ready) instance.Ready();
        }

        public static void End()
        {
            if (instance == null) return;
            instance.Stop();
            Destroy(instance.gameObject);
            instance = null;
        }

        public static void ClearAll()
        {
            TagRip.EndAll();
            GunGore.Clear();
            Dummies.Clear();
            Splats.Clear();
            Stains.ClearAll();
            instance?.rip?.RestoreAll();
        }

        void Ready()
        {
            GoreSounds.Warm();
            Blood.Warm();
            rip = new Rip();
            RenderPipelineManager.beginCameraRendering += Looks.Stereo;
        }

        void Stop()
        {
            if (rip == null) return;
            RenderPipelineManager.beginCameraRendering -= Looks.Stereo;
            Shader.DisableKeyword(Looks.Keyword);
            rip.Dispose();
            ClearAll();
            Blood.Clear();
            GoreSounds.Clear();
        }

        void Update()
        {
            GunGore.Tick();
            TagRip.Tick();
            if (!ToyPlayer.Ready) return;
            if (rip == null) Ready();
            Dummies.Tick();
            rip.Tick();
            Blood.Tick();
        }

        void FixedUpdate()
        {
            if (rip == null || !ToyPlayer.Ready) return;
            HandHold.FixedTick();
            Ground.Tick();
            Dummies.FixedTick();
        }

        void LateUpdate()
        {
            if (rip == null || !ToyPlayer.Ready) return;
            Dummies.LateTick();
            rip.LateTick();
            Splats.Tick();
            Stains.Tick();
        }
    }
}
