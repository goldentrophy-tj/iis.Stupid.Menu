/*
 * ii's Stupid Menu  Modules/Classes/Making/SignBoard.cs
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
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Making
{
    public struct SignLook : IEquatable<SignLook>
    {
        public const int MostText = 80;

        public string text;
        /// <summary>0 is none, after that the stencils.</summary>
        public byte color, picture;
        public bool left;

        public bool Equals(SignLook other) => text == other.text && color == other.color && picture == other.picture && left == other.left;

        public void Write(BinaryWriter writer)
        {
            writer.Write(color);
            writer.Write(picture);
            writer.Write(left);
            writer.Write(text);
        }

        public static SignLook? Read(BinaryReader reader)
        {
            SignLook look = new SignLook { color = reader.ReadByte(), picture = reader.ReadByte(), left = reader.ReadByte() != 0, text = Making.Filtered(reader.ReadString(), MostText) };
            return look.color < Making.Colors.Length && look.picture <= Making.StencilNames.Length ? look : (SignLook?)null;
        }
    }

    /// <summary>A board on a stick in your hand, with the same text on both sides.</summary>
    public sealed class SignBoard : IMaker
    {
        public static readonly SignBoard Maker = new SignBoard();
        private const string Name = "Hand Sign";
        private const float Wide = 0.4f, High = 0.24f;

        private sealed class Board
        {
            public SignLook look;
            public GameObject root;
            public bool picture;

            public void Remove()
            {
                if (root != null)
                    Object.Destroy(root);
                root = null;
            }
        }

        private static readonly Board mine = new Board();
        private static readonly Dictionary<int, Board> others = new Dictionary<int, Board>();
        private static Material ink, chalk;
        private static SignLook sent;
        private static bool on, loaded, told;
        private static string text = "", shown;

        public static readonly string[] Pictures = new[] { "None" }.Concat(Making.StencilNames).ToArray();
        public static int Color = 6, Picture;
        public static bool Left;

        private static string TextFile => $"{PluginInfo.BaseDirectory}/Making/Sign.txt";

        public bool On => on;
        public bool HasOthers => others.Count > 0;
        public bool HasFrom(int actor) => others.ContainsKey(actor);

        private static void Load()
        {
            if (loaded)
                return;
            loaded = true;
            try { text = File.Exists(TextFile) ? Making.Clean(File.ReadAllText(TextFile), SignLook.MostText) : ""; }
            catch (IOException exception) { Logs.LogError($"Could not read the text of your sign: {exception.Message}"); }
        }

        public static void Enable()
        {
            on = true;
            Load();
            shown = null;
            if (text.Length == 0 && Picture == 0 && ToyPlayer.Ready)
                AskText();
        }

        public static void Disable()
        {
            on = false;
            mine.Remove();
            if (told)
                Making.Link.Send(MakeKind.Sign, writer => writer.Write((byte)255));
            told = false;
            if (!ToyWorld.Uses(Name))
                return;
            if (others.Count == 0)
                Free();
            ToyWorld.Drop(Name);
        }

        private static void Free()
        {
            foreach (Material material in new[] { ink, chalk })
                if (material != null)
                    Object.Destroy(material);
            ink = chalk = null;
        }

        public static void AskText() => Making.Ask("What should your sign say?", SignLook.MostText, true, said =>
        {
            text = said;
            shown = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(TextFile));
                File.WriteAllText(TextFile, said);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException) { Logs.LogError($"Could not save the text of your sign: {exception.Message}"); }
        });

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            ToyWorld.Use(Name);
            shown ??= Making.Fine(text) ? text : "";
            SignLook look = new SignLook { text = shown, color = (byte)Color, picture = (byte)Picture, left = Left };
            if (told && look.Equals(sent))
                return;
            sent = mine.look = look;
            told = true;
            mine.Remove();
            Making.Link.Send(MakeKind.Sign, look.Write);
        }

        private static bool Dark(int color) => color == 2 || color == 3 || color == 4 || color == 8 || color == 10 || color == 11 || color == 12 || color == 13 || color == 15;

        private static void Build(Board board)
        {
            SignLook look = board.look;
            Color32 paper = Making.Colors[look.color], frame = Dark(look.color) ? ToyKit.Rgb(232, 226, 212) : ToyKit.Rgb(74, 50, 32);
            bool dark = Dark(look.color);
            board.root = new ToyMesh().Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.018f, 0.3f, 0.012f), ToyKit.Rgb(150, 108, 66))
                .Box(new Vector3(0f, 0.2f + High * 0.5f, 0f), new Vector3(Wide + 0.016f, High + 0.016f, 0.01f), frame)
                .Box(new Vector3(0f, 0.2f + High * 0.5f, 0f), new Vector3(Wide, High, 0.014f), paper, glow: true).Make("iiMenu_HandSign", ToyWorld.Root);
            Texture2D stencils = look.picture > 0 ? Making.Stencils : null;
            board.picture = look.picture == 0 || stencils != null;
            bool words = look.text.Length > 0, picture = stencils != null;
            for (int side = 0; side < 2; side++)
            {
                Transform face = new GameObject("Face").transform;
                face.SetParent(board.root.transform, false);
                face.localPosition = new Vector3(0f, 0.2f + High * 0.5f, side == 0 ? -0.0078f : 0.0078f);
                face.localRotation = Quaternion.Euler(0f, side * 180f, 0f);
                if (picture)
                {
                    Material material = dark ? chalk != null ? chalk : chalk = Inked(stencils, UnityEngine.Color.white) : ink != null ? ink : ink = Inked(stencils, new Color(0.08f, 0.08f, 0.08f));
                    Rect area = Making.StencilArea(look.picture - 1);
                    float size = words ? 0.15f : 0.21f;
                    Mesh mesh = new Mesh
                    {
                        vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) },
                        uv = new[] { area.min, new Vector2(area.xMax, area.yMin), area.max, new Vector2(area.xMin, area.yMax) }, triangles = new[] { 0, 2, 1, 0, 3, 2 }
                    };
                    MeshRenderer renderer = ToyKit.Quad("Picture", face, material);
                    renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
                    OwnedAssets.Track(renderer.gameObject, mesh);
                    renderer.transform.localPosition = new Vector3(words ? -Wide * 0.5f + 0.085f : 0f, 0f, 0f);
                    renderer.transform.localScale = Vector3.one * size;
                }
                if (!words)
                    continue;
                float room = picture ? Wide - 0.185f : Wide - 0.03f;
                TextMeshPro label = Making.Label(face, new Vector2(room, High - 0.03f), 0.09f, dark ? UnityEngine.Color.white : new Color(0.08f, 0.08f, 0.08f));
                label.fontSizeMin = 0.12f;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.transform.localPosition = new Vector3(picture ? 0.075f : 0f, 0f, 0f);
                Making.Write(label, look.text);
            }
        }

        private static Material Inked(Texture texture, Color color) => new Material(ToyPlayer.SpriteShader) { mainTexture = texture, color = color, renderQueue = (int)RenderQueue.Transparent - 10 };

        private static void Place(Board board, VRRig rig)
        {
            Vector3 position;
            Quaternion rotation;
            if (board == mine)
                ToyPlayer.Hand(board.look.left, out position, out rotation);
            else if (rig == null || !ToyPlayer.RigHand(rig, board.look.left, out position, out rotation))
            {
                if (board.root != null && board.root.activeSelf)
                    board.root.SetActive(false);
                return;
            }
            if (board.root != null && !board.picture && Making.Stencils != null)
                board.Remove();
            if (board.root == null)
                Build(board);
            if (!board.root.activeSelf)
                board.root.SetActive(true);
            board.root.transform.SetPositionAndRotation(position, rotation);
            board.root.transform.localScale = Vector3.one * (board == mine ? ToyPlayer.Scale : Mathf.Clamp(rig.scaleFactor, 0.05f, 5f));
        }

        #region Others

        public void Tell(int actor)
        {
            if (on && told)
                Making.Link.Send(MakeKind.Sign, sent.Write, actor);
        }

        public void Hear(int actor, MakeKind kind, BinaryReader reader)
        {
            if (reader.BaseStream.Length - reader.BaseStream.Position == 1)
            {
                Forget(actor);
                return;
            }
            if (!(SignLook.Read(reader) is SignLook look))
                return;
            if (!others.TryGetValue(actor, out Board board))
                others[actor] = board = new Board();
            if (board.root != null && look.Equals(board.look))
                return;
            board.look = look;
            board.Remove();
        }

        public void Forget(int actor)
        {
            if (!others.TryGetValue(actor, out Board board))
                return;
            board.Remove();
            others.Remove(actor);
            if (!on && others.Count == 0)
                Free();
        }

        public void Show()
        {
            if (on && told)
                Place(mine, null);
            foreach (KeyValuePair<int, Board> pair in others)
                Place(pair.Value, Making.RigOf(pair.Key));
        }

        public void NewRoom() { }

        #endregion
    }
}
