/*
 * ii's Stupid Menu  Frontend/Classes/Themes/MenuTopographic.cs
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

using iiMenu.Modules.Classes;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Frontend.Classes
{
    public class MenuTopographic : MonoBehaviour
    {
        private static float clock;
        private static int lastFrame;

        private Renderer target;
        private MeshRenderer lines;
        private Material material;

        public static void Attach(GameObject menuBackground)
        {
            Shader shader = Libraries.Core.Assets.LoadAsset<Shader>("Topographic");
            if (shader == null)
                return;

            Renderer background = menuBackground.GetComponent<Renderer>();
            ClampColor rounded = menuLayout.GetComponentsInChildren<ClampColor>(true).FirstOrDefault(clamp => clamp.targetRenderer == background);

            GameObject host = new GameObject("Topographic");
            host.transform.SetParent(rounded != null ? rounded.transform : menuBackground.transform, false);
            host.AddComponent<MenuTopographic>().Build(shader, background.sharedMaterial.renderQueue);
        }

        private void Build(Shader shader, int backgroundQueue)
        {
            Transform shape = transform.parent;
            target = shape.GetComponent<Renderer>();
            Mesh mesh = shape.GetComponent<MeshFilter>().sharedMesh;

            material = new Material(shader) { renderQueue = backgroundQueue > (int)RenderQueue.GeometryLast ? backgroundQueue : (int)RenderQueue.AlphaTest };
            material.SetVector("_Scale", Vector3.Scale(menuLayout.localScale, shape.localScale));
            material.SetVector("_Offset", Vector3.Scale(menuLayout.localScale, shape.localPosition));

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            lines = gameObject.AddComponent<MeshRenderer>();
            lines.sharedMaterials = Enumerable.Repeat(material, mesh.subMeshCount).ToArray();
            lines.shadowCastingMode = ShadowCastingMode.Off;
            lines.receiveShadows = false;

            // See-through menus sort by the center, so it sits between the background and the buttons
            Bounds bounds = mesh.bounds;
            bounds.center += Vector3.right * (0.01f / shape.localScale.x);
            lines.localBounds = bounds;

            LateUpdate();
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += SetStereoKeywords;

        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= SetStereoKeywords;

        private void OnDestroy() => Destroy(material);

        private void LateUpdate()
        {
            if (lastFrame != Time.frameCount)
            {
                lastFrame = Time.frameCount;
                clock = (clock + Time.deltaTime * topographicSpeed * 0.002f) % 256f;
            }

            lines.enabled = target.enabled;
            Color color = textColors[0].GetCurrentColor();
            color.a = menuAlpha;
            material.color = color;
            material.SetFloat("_Clock", clock);
        }

        public void DrawThroughWalls(int queue)
        {
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            material.renderQueue = queue;
        }

        private void SetStereoKeywords(ScriptableRenderContext context, Camera camera)
        {
            XRSettings.StereoRenderingMode mode = XRSettings.stereoRenderingMode;
            CoreUtils.SetKeyword(material, "IIMENU_STEREO_INSTANCING", camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassInstanced);
            CoreUtils.SetKeyword(material, "IIMENU_STEREO_MULTIVIEW", camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassMultiview);
        }
    }
}
