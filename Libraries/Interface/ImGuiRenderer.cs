/*
 * ii's Stupid Menu  Libraries/Interface/ImGuiRenderer.cs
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

using ImGuiNET;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Modules;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;
using Vec2 = System.Numerics.Vector2;
using Vec4 = System.Numerics.Vector4;

namespace iiMenu.Libraries.Interface
{
    // Draws Dear ImGui into a RenderTexture. In VR the texture sits on a quad in the world and is clicked with the hand ray, on PC it is drawn over the screen.
    public class ImGuiRenderer : MonoBehaviour
    {
        private const int TextureWidth = 1024;
        private const int TextureHeight = 640;
        private const float WorldWidth = 1.3f;

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public float x, y, z;
            public float r, g, b, a;
            public float u, v;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ImVertex
        {
            public float x, y, u, v;
            public uint color;
        }

        // The game renders in linear color and nothing converts vertex colors. Floats, since 8 bits are too coarse for dark colors.
        private static readonly float[] linear = Enumerable.Range(0, 256).Select(value => Mathf.GammaToLinearSpace(value / 255f)).ToArray();

        private static readonly VertexAttributeDescriptor[] layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        private static bool contextCreated;
        private static IntPtr ownContext;
        private static Texture2D fontTexture;
        private static string selectedCategory = "Enabled Mods";
        private static readonly Dictionary<string, string> cleanNames = new Dictionary<string, string>();
        private static List<Module> foundModules;
        private static (string, string, int, int) foundFor;
        private static float nextFind;
        private static readonly Regex tags = new Regex("<.*?>", RegexOptions.Compiled);

        private RenderTexture target;
        private Material drawMaterial;
        private Material quadMaterial;
        private Transform quad;
        private LineRenderer pointerLine;
        private CommandBuffer commands;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private Vertex[] vertices = new Vertex[0];
        private ushort[] indices = new ushort[0];

        private Vector2 mouse;
        private bool mouseDown;
        private bool awaitRelease = true;
        private float wheel;
        private bool lastMouseDown;
        private bool pointerOnMenu;

        private void Awake()
        {
            useGUILayout = false;
            EnsureContext();

            target = new RenderTexture(TextureWidth, TextureHeight, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear };
            target.Create();

            Shader shader = GameObj.FindShader("Sprites/Default") ?? GameObj.FindShader("UI/Default");
            drawMaterial = new Material(shader) { mainTexture = fontTexture };
            commands = new CommandBuffer { name = "iiMenu_ImGui" };

            if (XRSettings.isDeviceActive)
                CreateQuad();
        }

        private void OnDestroy()
        {
            if (ownContext != IntPtr.Zero)
            {
                IntPtr previous = ImGui.GetCurrentContext();
                ImGui.SetCurrentContext(ownContext);
                ImGui.GetIO().AddMouseButtonEvent(0, false);
                ImGui.SetCurrentContext(previous);
            }

            foreach (Mesh mesh in meshes)
                Destroy(mesh);

            Destroy(drawMaterial);
            Destroy(quadMaterial);
            commands?.Release();

            if (target != null)
            {
                target.Release();
                Destroy(target);
            }
        }

        private static void EnsureContext()
        {
            if (contextCreated && ownContext != IntPtr.Zero)
                return;

            if (fontTexture != null)
                Destroy(fontTexture);

            IntPtr previous = ImGui.GetCurrentContext();
            ownContext = ImGui.CreateContext();
            ImGui.SetCurrentContext(ownContext);
            ImGuiIOPtr io = ImGui.GetIO();

            unsafe
            {
                io.NativePtr->IniFilename = null;
                io.NativePtr->LogFilename = null;
            }

            io.MouseDrawCursor = true;
            io.FontGlobalScale = 1.3f;
            io.Fonts.AddFontDefault();

            io.Fonts.GetTexDataAsRGBA32(out IntPtr pixels, out int width, out int height, out int bytesPerPixel);

            fontTexture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            fontTexture.LoadRawTextureData(pixels, width * height * bytesPerPixel);
            fontTexture.Apply();

            io.Fonts.SetTexID((IntPtr)1);
            io.Fonts.ClearTexData();

            contextCreated = true;
            ImGui.SetCurrentContext(previous);
        }

        private void CreateQuad()
        {
            GameObject quadObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quadObject.GetComponent<Collider>());

            quad = quadObject.transform;
            quad.SetParent(transform, false);
            quad.localScale = new Vector3(WorldWidth, WorldWidth * TextureHeight / TextureWidth, 1f);

            Shader shader = GameObj.FindShader("UI/Default") ?? GameObj.FindShader("Unlit/Texture") ?? GameObj.FindShader("GUI/Text Shader");
            quadMaterial = new Material(shader) { mainTexture = target };
            quadObject.GetComponent<Renderer>().material = quadMaterial;

            pointerLine = new GameObject("Pointer").AddComponent<LineRenderer>();
            pointerLine.transform.SetParent(transform, false);
            pointerLine.material = new Material(GameObj.FindShader("GUI/Text Shader"));
            pointerLine.useWorldSpace = true;
            pointerLine.positionCount = 2;
            pointerLine.startWidth = pointerLine.endWidth = 0.01f;
        }

        private void Update()
        {
            EnsureContext();
            if (drawMaterial.mainTexture != fontTexture)
                drawMaterial.mainTexture = fontTexture;

            ReadInput();

            IntPtr previous = ImGui.GetCurrentContext();
            ImGui.SetCurrentContext(ownContext);
            try
            {
                ApplyTheme();

                ImGuiIOPtr io = ImGui.GetIO();
                io.DisplaySize = new Vec2(TextureWidth, TextureHeight);
                io.DeltaTime = Mathf.Max(Time.unscaledDeltaTime, 1e-5f);
                io.AddMousePosEvent(mouse.x, mouse.y);
                awaitRelease &= mouseDown;
                io.AddMouseButtonEvent(0, mouseDown && !awaitRelease);
                io.AddMouseWheelEvent(0, wheel);
                wheel = 0f;

                ImGui.NewFrame();
                DrawMenu();
                ImGui.Render();

                RenderDrawData(ImGui.GetDrawData());
            }
            finally
            {
                ImGui.SetCurrentContext(previous);
            }
        }

        private void ReadInput()
        {
            if (XRSettings.isDeviceActive)
                ReadPointer();
            else
                ReadMouse();
        }

        private void ReadMouse()
        {
            Mouse pointer = Mouse.current;
            if (pointer == null)
                return;

            mouse = new Vector2(pointer.position.value.x - ScreenRect.x, Screen.height - pointer.position.value.y - ScreenRect.y);
            mouseDown = pointer.leftButton.isPressed;
            wheel += pointer.scroll.value.y / 120f;
        }

        private void ReadPointer()
        {
            bool useLeft = Frontend.VR.UsesRightHand();

            var (_, _, _, forward, _) = useLeft ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();
            Vector3 origin = useLeft ? References.LeftHand.position : References.RightHand.position;
            Vector3 direction = forward.normalized;
            Controllers.SmoothPointer("ImGui", ref origin, ref direction);

            FaceViewer();

            Vector3 end = origin + direction * 3f;
            pointerOnMenu = false;

            Plane plane = new Plane(quad.forward, quad.position);
            if (plane.Raycast(new Ray(origin, direction), out float distance))
            {
                Vector3 hit = origin + direction * distance;
                Vector3 local = quad.InverseTransformPoint(hit);

                if (Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.y) <= 0.5f)
                {
                    pointerOnMenu = true;
                    end = hit;
                    mouse = new Vector2((local.x + 0.5f) * TextureWidth, (0.5f - local.y) * TextureHeight);
                }
            }

            pointerLine.startColor = Frontend.Settings.backgroundColor.GetCurrentColor();
            pointerLine.endColor = Frontend.Settings.backgroundColor.GetCurrentColor(0.5f);
            pointerLine.SetPosition(0, origin);
            pointerLine.SetPosition(1, end);

            bool trigger = (useLeft ? Controllers.leftTrigger : Controllers.rightTrigger) > 0.5f;
            mouseDown = trigger && (pointerOnMenu || lastMouseDown);
            lastMouseDown = mouseDown;

            if (pointerOnMenu)
                wheel += (useLeft ? Controllers.leftJoystick.y : Controllers.rightJoystick.y) * Time.unscaledDeltaTime * 8f;
        }

        // The quad is only drawn on its -Z side, so it is turned around when the player is behind it.
        private void FaceViewer()
        {
            Vector3 toViewer = References.MainCamera.transform.position - transform.position;
            quad.localRotation = Vector3.Dot(toViewer, transform.forward) > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        }

        private static Rect ScreenRect =>
            new Rect(40f, 40f, TextureWidth, TextureHeight);

        private void OnGUI()
        {
            if (XRSettings.isDeviceActive || target == null || Event.current.type != EventType.Repaint)
                return;

            GUI.DrawTexture(ScreenRect, target, ScaleMode.StretchToFill, true);
        }

        private static Vec4 ToVec(Color color, float alpha = 1f) =>
            new Vec4(color.r, color.g, color.b, alpha);

        private static Color Darken(Color color, float amount) =>
            new Color(color.r * amount, color.g * amount, color.b * amount, 1f);

        private static void ApplyTheme()
        {
            Color background = backgroundColor.GetCurrentColor();
            Color off = buttonColors[0].GetCurrentColor();
            Color on = buttonColors[1].GetCurrentColor();
            Color text = textColors[0].GetCurrentColor();

            ImGuiStylePtr style = ImGui.GetStyle();
            style.WindowRounding = 0f;
            style.ChildRounding = 0f;
            style.FrameRounding = 0f;
            style.ScrollbarRounding = 0f;
            style.GrabRounding = 0f;
            style.TabRounding = 0f;
            style.WindowBorderSize = 1f;
            style.FrameBorderSize = 0f;
            style.WindowTitleAlign = new Vec2(0f, 0.5f);
            style.FramePadding = new Vec2(7f, 4f);
            style.ItemSpacing = new Vec2(6f, 4f);
            style.WindowPadding = new Vec2(8f, 8f);
            style.GrabMinSize = 18f;

            style.Colors[(int)ImGuiCol.Text] = ToVec(text);
            style.Colors[(int)ImGuiCol.TextDisabled] = ToVec(text * 0.6f);
            style.Colors[(int)ImGuiCol.WindowBg] = ToVec(Darken(background, 0.25f), 0.96f);
            style.Colors[(int)ImGuiCol.ChildBg] = ToVec(Darken(background, 0.18f), 0.6f);
            style.Colors[(int)ImGuiCol.PopupBg] = ToVec(Darken(background, 0.2f), 0.96f);
            style.Colors[(int)ImGuiCol.Border] = ToVec(background);
            style.Colors[(int)ImGuiCol.TitleBg] = ToVec(Darken(background, 0.6f));
            style.Colors[(int)ImGuiCol.TitleBgActive] = ToVec(background);
            style.Colors[(int)ImGuiCol.TitleBgCollapsed] = ToVec(Darken(background, 0.4f));
            style.Colors[(int)ImGuiCol.FrameBg] = ToVec(Darken(off, 0.55f));
            style.Colors[(int)ImGuiCol.FrameBgHovered] = ToVec(Darken(off, 0.8f));
            style.Colors[(int)ImGuiCol.FrameBgActive] = ToVec(off);
            style.Colors[(int)ImGuiCol.CheckMark] = ToVec(on);
            style.Colors[(int)ImGuiCol.Button] = ToVec(Darken(off, 0.8f));
            style.Colors[(int)ImGuiCol.ButtonHovered] = ToVec(off);
            style.Colors[(int)ImGuiCol.ButtonActive] = ToVec(on);
            style.Colors[(int)ImGuiCol.Header] = ToVec(Darken(on, 0.6f));
            style.Colors[(int)ImGuiCol.HeaderHovered] = ToVec(Darken(on, 0.8f));
            style.Colors[(int)ImGuiCol.HeaderActive] = ToVec(on);
            style.Colors[(int)ImGuiCol.Separator] = ToVec(background);
            style.Colors[(int)ImGuiCol.ScrollbarBg] = ToVec(Darken(background, 0.2f));
            style.Colors[(int)ImGuiCol.ScrollbarGrab] = ToVec(off);
            style.Colors[(int)ImGuiCol.ScrollbarGrabHovered] = ToVec(Darken(on, 0.8f));
            style.Colors[(int)ImGuiCol.ScrollbarGrabActive] = ToVec(on);
        }

        private static string Clean(string name)
        {
            if (!cleanNames.TryGetValue(name, out string clean))
                cleanNames[name] = clean = tags.Replace(name, "");

            return clean;
        }

        private static void DrawMenu()
        {
            ImGui.SetNextWindowPos(Vec2.Zero);
            ImGui.SetNextWindowSize(new Vec2(TextureWidth, TextureHeight));
            ImGui.Begin($"ii's Stupid Menu v{PluginInfo.Version}", ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoBringToFrontOnFocus);

            string searchLabel = iiMenu.Frontend.Keyboard.isSearching
                ? $"Search: {iiMenu.Frontend.Keyboard.keyboardInput.Insert(iiMenu.Frontend.Keyboard.Caret, Time.frameCount / 45 % 2 == 0 ? "|" : " ")}"
                : "Search mods...";

            if (ImGui.Button(searchLabel, new Vec2(-1f, 0f)))
                Modules.Categories.Settings.Search();
            ImGui.Separator();

            DrawTabs();
            ImGui.Separator();

            ImGui.BeginChild("modules", Vec2.Zero, ImGuiChildFlags.None);
            DrawModules();
            ImGui.EndChild();

            ImGui.End();
        }

        private static void DrawTabs()
        {
            Color on = buttonColors[1].GetCurrentColor();
            Color off = buttonColors[0].GetCurrentColor();

            float right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
            bool first = true;

            foreach (Module mainButton in Manager.modules["Main"])
            {
                if (mainButton == null || !(mainButton.name == "Enabled Mods" || Manager.modules.ContainsKey(mainButton.name)))
                    continue;

                string name = mainButton.name;
                float width = ImGui.CalcTextSize(name).X + ImGui.GetStyle().FramePadding.X * 2f;

                if (!first)
                {
                    if (ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + width < right)
                        ImGui.SameLine();
                }
                first = false;

                bool selected = selectedCategory == name;
                ImGui.PushStyleColor(ImGuiCol.Button, ToVec(selected ? on : Darken(off, 0.55f)));
                if (ImGui.Button(name))
                    selectedCategory = name;
                ImGui.PopStyleColor();
            }
        }

        private static IEnumerable<Module> CurrentModules()
        {
            string search = iiMenu.Frontend.Keyboard.isSearching ? iiMenu.Frontend.Keyboard.keyboardInput.Replace(" ", "") : "";

            if (search.Length == 0 && !Manager.IsEnabledCategory(selectedCategory))
                return Manager.modules.TryGetValue(selectedCategory, out Module[] modules) ? modules.Where(module => module != null) : Enumerable.Empty<Module>();

            var wanted = (search, selectedCategory, Module.StateVersion, Notifications.arraylistVersion);
            if (foundModules == null || Time.unscaledTime >= nextFind || !wanted.Equals(foundFor))
            {
                foundFor = wanted;
                nextFind = Time.unscaledTime + 0.2f;
                foundModules = FindModules(search).ToList();
            }

            return foundModules;
        }

        private static IEnumerable<Module> FindModules(string search)
        {
            if (search.Length > 0)
                return Manager.modules.Values.SelectMany(list => list).Where(module => module != null && !module.label &&
                    Clean(module.RenderName).Replace(" ", "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);

            return Manager.GetEnabledRows(selectedCategory, includeBack: selectedCategory == "Enabled Settings");
        }

        private static void DrawModules()
        {
            Color off = buttonColors[0].GetCurrentColor();
            Color on = buttonColors[1].GetCurrentColor();

            if (!ImGui.BeginTable("modules_table", 2))
                return;

            foreach (Module module in CurrentModules())
            {
                string label = Clean(module.RenderName);

                ImGui.TableNextColumn();

                if (module.label)
                {
                    ImGui.TextDisabled(label);
                    continue;
                }

                ImGui.PushID(module.name);
                ImGui.SetNextItemWidth(-1f);

                if (module.incremental && module.getSlider != null)
                {
                    var (min, max, current) = module.getSlider();
                    if (max > min)
                    {
                        if (ImGui.SliderInt("##slider", ref current, min, max, label.Replace("%", "%%")))
                            module.setSlider(current);
                    }
                    else
                        ImGui.TextDisabled(label);
                }
                else if (module.isTogglable)
                {
                    ImGui.PushStyleColor(ImGuiCol.Button, ToVec(module.enabled ? on : Darken(off, 0.8f)));
                    if (ImGui.Button(label, new Vec2(-1f, 0f)))
                        Manager.Toggle(module.name, true, true, selectedCategory);
                    ImGui.PopStyleColor();
                }
                else if (ImGui.Button(label, new Vec2(-1f, 0f)))
                {
                    string previousCategory = Manager.CurrentCategoryName;
                    Manager.Toggle(module.name, true, true, selectedCategory);

                    string openedCategory = Manager.CurrentCategoryName;
                    if ((openedCategory != previousCategory || openedCategory == module.name) && (openedCategory == "Enabled Mods" || Manager.modules.ContainsKey(openedCategory)))
                        selectedCategory = openedCategory;
                }

                if (ImGui.IsItemHovered() && !string.IsNullOrEmpty(module.toolTip))
                    ImGui.SetTooltip(Clean(module.toolTip));

                ImGui.PopID();
            }

            ImGui.EndTable();
        }

        private void RenderDrawData(ImDrawDataPtr drawData)
        {
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.clear);

            Matrix4x4 projection = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0f, TextureWidth, TextureHeight, 0f, -1f, 1f), false);
            commands.SetViewProjectionMatrices(Matrix4x4.identity, projection);

            for (int list = 0; list < drawData.CmdListsCount; list++)
            {
                ImDrawListPtr drawList = drawData.CmdLists[list];

                while (meshes.Count <= list)
                    meshes.Add(new Mesh { indexFormat = IndexFormat.UInt16 });

                Mesh mesh = meshes[list];
                UploadMesh(mesh, drawList);

                for (int command = 0; command < drawList.CmdBuffer.Size; command++)
                {
                    ImDrawCmdPtr cmd = drawList.CmdBuffer[command];
                    if (cmd.UserCallback != IntPtr.Zero)
                        continue;

                    Vec4 clip = cmd.ClipRect;
                    commands.EnableScissorRect(new Rect(clip.X, TextureHeight - clip.W, clip.Z - clip.X, clip.W - clip.Y));
                    commands.DrawMesh(mesh, Matrix4x4.identity, drawMaterial, command);
                }
            }

            commands.DisableScissorRect();
            Graphics.ExecuteCommandBuffer(commands);
        }

        private unsafe void UploadMesh(Mesh mesh, ImDrawListPtr drawList)
        {
            int vertexCount = drawList.VtxBuffer.Size;
            int indexCount = drawList.IdxBuffer.Size;

            if (vertices.Length < vertexCount)
                vertices = new Vertex[vertexCount * 2];
            if (indices.Length < indexCount)
                indices = new ushort[indexCount * 2];

            ImVertex* source = (ImVertex*)drawList.VtxBuffer.Data;
            for (int i = 0; i < vertexCount; i++)
            {
                uint color = source[i].color;
                vertices[i] = new Vertex
                {
                    x = source[i].x, y = source[i].y,
                    r = linear[color & 255], g = linear[color >> 8 & 255], b = linear[color >> 16 & 255], a = (color >> 24) / 255f,
                    u = source[i].u, v = source[i].v
                };
            }

            ushort* indexSource = (ushort*)drawList.IdxBuffer.Data;
            for (int i = 0; i < indexCount; i++)
                indices[i] = indexSource[i];

            mesh.Clear();
            mesh.SetVertexBufferParams(vertexCount, layout);
            mesh.SetVertexBufferData(vertices, 0, 0, vertexCount, 0, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);

            mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indexCount, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);

            int commandCount = drawList.CmdBuffer.Size;
            mesh.subMeshCount = commandCount;
            for (int i = 0; i < commandCount; i++)
            {
                ImDrawCmdPtr cmd = drawList.CmdBuffer[i];
                mesh.SetSubMesh(i, new SubMeshDescriptor((int)cmd.IdxOffset, (int)cmd.ElemCount), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            }

            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }
    }
}
