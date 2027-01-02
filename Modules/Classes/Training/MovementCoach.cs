/*
 * ii's Stupid Menu  Modules/Classes/Training/MovementCoach.cs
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

using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Classes.Trials;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>Shows what it measured of your last jumps once you stop, and a line along the way you took.</summary>
    public sealed class MovementCoach : MonoBehaviour
    {
        private const float LineWidth = 0.022f, PanelFar = 5f, PanelWidth = 1.5f;
        private const int MostLabels = 10;
        private static MovementCoach instance;

        public static int Shown = 5;
        private static bool line = true;
        public static bool Line
        {
            set
            {
                line = value;
                if (instance != null)
                    instance.way.SetActive(value && instance.lineMesh.vertexCount > 0);
            }
        }

        private readonly CoachLog log = new CoachLog();
        private readonly Vector3[] handAt = new Vector3[2];
        private readonly float[] handSpeed = new float[2];
        private readonly List<TextMeshPro> labels = new List<TextMeshPro>();
        private GameObject way, panel;
        private Mesh lineMesh;
        private Material back;
        private TextMeshPro text;

        public static void Enable()
        {
            instance = new GameObject("iiMenu_MovementCoach").AddComponent<MovementCoach>();
            DontDestroyOnLoad(instance.gameObject);
        }

        public static void Disable()
        {
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
        }

        private void Awake()
        {
            way = new GameObject("Way") { layer = LightingPass.OverlayLayer };
            way.transform.SetParent(transform, false);
            lineMesh = new Mesh { name = "iiMenu_CoachLine", indexFormat = IndexFormat.UInt32 };
            way.AddComponent<MeshFilter>().sharedMesh = lineMesh;
            Material paint = new Material(ToyPlayer.SpriteShader);
            MeshRenderer renderer = way.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            way.SetActive(false);

            panel = new GameObject("Panel");
            panel.transform.SetParent(transform, false);
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(board.GetComponent<Collider>());
            board.layer = LightingPass.OverlayLayer;
            board.transform.SetParent(panel.transform, false);
            board.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            board.transform.localScale = new Vector3(PanelWidth, 0.72f, 1f);
            back = new Material(ToyPlayer.UnlitShader);
            board.GetComponent<MeshRenderer>().sharedMaterial = back;
            text = TrialView.Text("Text", panel.transform, 0.44f);
            text.alignment = TextAlignmentOptions.Center;
            // Ten jumps or a wide font still fit on the board
            text.enableAutoSizing = true;
            (text.fontSizeMin, text.fontSizeMax) = (0.15f, 0.42f);
            text.rectTransform.pivot = Vector2.one * 0.5f;
            text.rectTransform.sizeDelta = new Vector2(PanelWidth - 0.08f, 0.7f);
            panel.SetActive(false);
            OwnedAssets.Track(gameObject, lineMesh);
            OwnedAssets.Track(gameObject, paint);
            OwnedAssets.Track(gameObject, back);
        }

        private void LateUpdate()
        {
            if (!ToyPlayer.Ready || Time.deltaTime <= 0f)
                return;
            GorillaLocomotion.GTPlayer player = References.Player;
            // Where the controllers are in your room, so moving and turning in the game doesn't count as hand speed
            Hand(0, player.LeftHand.controllerTransform.localPosition);
            Hand(1, player.RightHand.controllerTransform.localPosition);
            Vector3 head = ToyPlayer.Head;
            bool done = log.Add(new CoachSample
            {
                time = Time.time, position = head - Vector3.up * (0.15f * ToyPlayer.Scale), velocity = ToyPlayer.Velocity, limit = player.maxJumpSpeed * ToyPlayer.Scale,
                left = player.IsHandTouching(true), right = player.IsHandTouching(false), leftSpeed = handSpeed[0], rightSpeed = handSpeed[1]
            });
            if (done)
            {
                Show(head);
                log.Clear();
            }
            else if (panel.activeSelf && (panel.transform.position - head).sqrMagnitude > PanelFar * PanelFar * ToyPlayer.Scale * ToyPlayer.Scale)
                panel.SetActive(false);
        }

        private void Hand(int index, Vector3 at)
        {
            float speed = (at - handAt[index]).magnitude / Time.deltaTime;
            handAt[index] = at;
            handSpeed[index] = Mathf.Lerp(handSpeed[index], Mathf.Min(speed, 20f), 1f - Mathf.Exp(-60f * Time.deltaTime));
        }

        private void Show(Vector3 head)
        {
            float scale = ToyPlayer.Scale;
            Vector3 forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            panel.transform.SetPositionAndRotation(head + (forward * 1.3f + Vector3.down * 0.05f) * scale, Quaternion.LookRotation(forward));
            panel.transform.localScale = Vector3.one * scale;
            Color color = ToyPlayer.PanelColor;
            color.a = 1f;
            back.color = color;
            text.color = ToyPlayer.TextColor;
            text.SafeSetText(Report(log, Shown));
            panel.SetActive(true);
            Draw(scale);
        }

        public static string Report(CoachLog log, int most)
        {
            StringBuilder report = new StringBuilder();
            report.Append($"{log.jumps.Count} jumps, {log.length:F0} m in {log.seconds:F1} s, top speed {log.top:F1} m/s\n");
            report.Append("<align=left><pos=1%>Hand<pos=15%>Hand speed<pos=34%>Angle<pos=47%>Distance<pos=63%>Touch<pos=77%>Speed\n");
            for (int i = Mathf.Max(0, log.jumps.Count - most); i < log.jumps.Count; i++)
            {
                CoachJump jump = log.jumps[i];
                string after = jump.after < jump.before - 0.5f ? $"<color=#FF7060>{jump.after:F1}</color>" : jump.after.ToString("F1");
                report.Append($"<pos=1%>{jump.hand}<pos=15%>{jump.handSpeed:F1} m/s<pos=34%>{jump.angle:F0} deg<pos=47%>{Mathf.Max(0f, jump.distance):F1} m<pos=63%>{jump.touch:F2} s<pos=77%>{jump.before:F1} to {after}{(jump.atLimit ? " max" : "")}\n");
            }
            report.Append("</align>");
            float left = log.Average(CoachHand.Left, out int lefts), right = log.Average(CoachHand.Right, out int rights);
            report.Append($"Average speed from left {(lefts == 0 ? "-" : $"{left:F1}")} ({lefts}), right {(rights == 0 ? "-" : $"{right:F1}")} ({rights})\n");
            if (log.WeakHand(out CoachHand weak, out float by))
                report.Append($"{weak} hand was {by * 100f:F0}% slower");
            else if (lefts < 3 || rights < 3)
                report.Append("Three jumps with each hand alone are needed to compare them");
            else
                report.Append("Both hands were about as fast");
            return report.ToString();
        }

        private void Draw(float scale)
        {
            Build(lineMesh, log.path, LineWidth * scale, Mathf.Max(References.Player.maxJumpSpeed * scale, 1f));
            way.SetActive(line && log.path.Count > 1);

            log.losses.Sort((a, b) => b.amount.CompareTo(a.amount));
            for (int i = 0; i < MostLabels; i++)
            {
                if (i >= log.losses.Count)
                {
                    if (i < labels.Count)
                        labels[i].gameObject.SetActive(false);
                    continue;
                }
                if (i >= labels.Count)
                {
                    TextMeshPro label = TrialView.Text("Loss", way.transform, 1.2f);
                    label.color = new Color32(255, 112, 96, 255);
                    labels.Add(label);
                }
                labels[i].gameObject.SetActive(true);
                labels[i].SafeSetText($"-{log.losses[i].amount:F1} m/s");
                labels[i].transform.position = log.losses[i].position + Vector3.up * (0.08f * scale);
                labels[i].transform.localScale = Vector3.one * scale;
            }
        }

        private void Update()
        {
            if (!way.activeSelf || !ToyPlayer.Ready)
                return;
            Vector3 eye = ToyPlayer.Camera.position;
            foreach (TextMeshPro label in labels)
            {
                Vector3 away = label.transform.position - eye;
                if (away.sqrMagnitude > 0.01f)
                    label.transform.rotation = Quaternion.LookRotation(away);
            }
        }

        /// <summary>Two ribbons that cross, so the line has a width from every side. Red is slow and green is as fast as the game lets you jump.</summary>
        public static void Build(Mesh mesh, List<CoachPoint> path, float width, float fast)
        {
            mesh.Clear();
            int count = path.Count;
            if (count < 2)
                return;
            Vector3[] points = new Vector3[count * 4];
            Color32[] colors = new Color32[count * 4];
            int[] triangles = new int[(count - 1) * 12];
            for (int i = 0; i < count; i++)
            {
                Vector3 along = path[Mathf.Min(i + 1, count - 1)].position - path[Mathf.Max(i - 1, 0)].position;
                Vector3 side = Vector3.Cross(Vector3.up, along);
                side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
                Vector3 up = Vector3.Cross(along, side).normalized;
                float share = Mathf.Clamp01(path[i].speed / fast);
                Color32 color = share < 0.5f ? Color32.Lerp(new Color32(235, 60, 50, 255), new Color32(245, 205, 60, 255), share * 2f) : Color32.Lerp(new Color32(245, 205, 60, 255), new Color32(70, 220, 110, 255), share * 2f - 1f);
                for (int j = 0; j < 4; j++)
                {
                    points[i * 4 + j] = path[i].position + (j < 2 ? side : up) * (j % 2 == 0 ? width : -width) * 0.5f;
                    colors[i * 4 + j] = color;
                }
                if (i == count - 1)
                    break;
                for (int j = 0; j < 2; j++)
                {
                    int at = i * 12 + j * 6, a = i * 4 + j * 2;
                    (triangles[at], triangles[at + 1], triangles[at + 2]) = (a, a + 4, a + 1);
                    (triangles[at + 3], triangles[at + 4], triangles[at + 5]) = (a + 1, a + 4, a + 5);
                }
            }
            mesh.vertices = points;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }
    }
}
