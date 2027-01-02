/*
 * ii's Stupid Menu  Modules/Classes/Making/StickyNotes.cs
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
using Valve.Newtonsoft.Json;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Making
{
    public sealed class StickyNote
    {
        public const int MostText = 120;

        public string text = "";
        public int color = 6;
        public bool shared;
        public MakePlace place;

        [JsonIgnore] public ushort id;
        [JsonIgnore] public bool settled, told;
        [JsonIgnore] public GameObject root;
        [JsonIgnore] public Vector3 at;
        [JsonIgnore] public Quaternion turn;

        public void Unmake()
        {
            if (root != null)
                Object.Destroy(root);
            root = null;
            settled = false;
        }
    }

    /// <summary>Notes that stay where you left them in a map. Only notes you share are sent, and only to people in your room.</summary>
    public sealed class StickyNotes : IMaker
    {
        public static readonly StickyNotes Maker = new StickyNotes();
        private const string Name = "Sticky Notes", Tag = "STICKY NOTES";
        private const int Most = 200, MostTheirs = 40;
        private const float Side = 0.16f, Gap = 0.006f;

        private static readonly List<StickyNote> notes = new List<StickyNote>();
        private static readonly Dictionary<int, List<StickyNote>> others = new Dictionary<int, List<StickyNote>>();
        private static readonly ToyGrab grab = new ToyGrab { half = new Vector3(Side * 0.5f, Side * 0.5f, 0.01f) };
        private static StickyNote moving;
        private static ushort nextId;
        private static float lookAt;
        private static bool on, loaded, keepFile;

        public static int Color = 6;

        private static string NotesFile => $"{PluginInfo.BaseDirectory}/Making/Notes.json";

        public bool On => on;
        public bool HasOthers => others.Count > 0;
        public bool HasFrom(int actor) => others.ContainsKey(actor);

        public static void Enable() => on = true;

        public static void Disable()
        {
            on = false;
            grab.Release();
            if (moving != null)
                Drop();
            foreach (StickyNote note in notes)
                Gone(note);
            ToyWorld.Drop(Name);
        }

        private static void Load()
        {
            if (loaded)
                return;
            loaded = true;
            try
            {
                if (File.Exists(NotesFile))
                    foreach (StickyNote note in JsonConvert.DeserializeObject<List<StickyNote>>(File.ReadAllText(NotesFile)) ?? new List<StickyNote>())
                    {
                        if (note?.place == null || !note.place.Valid || notes.Count >= Most)
                            continue;
                        note.text = Making.Clean(note.text, StickyNote.MostText);
                        note.color = Mathf.Clamp(note.color, 0, Making.Colors.Length - 1);
                        note.id = nextId++;
                        notes.Add(note);
                    }
            }
            catch (Exception exception)
            {
                // Better no new notes this time than writing over a file that can not be read
                keepFile = true;
                Logs.LogError($"Could not read your notes: {exception.Message}");
                ToyPlayer.Error("Your sticky notes could not be read. New ones are not saved until the file is fixed.");
            }
        }

        private static void Save()
        {
            if (keepFile)
                return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(NotesFile));
                File.WriteAllText(NotesFile + ".new", JsonConvert.SerializeObject(notes, Formatting.Indented));
                File.Copy(NotesFile + ".new", NotesFile, true);
                File.Delete(NotesFile + ".new");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Logs.LogError($"Could not save your notes: {exception.Message}");
                ToyPlayer.Error("Could not save your sticky notes.");
            }
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            ToyWorld.Use(Name);
            Load();
            if (Time.unscaledTime > lookAt)
            {
                lookAt = Time.unscaledTime + 0.5f;
                foreach (StickyNote note in notes)
                    Visit(note);
            }
            foreach (StickyNote note in notes)
                if (note.root != null && note != moving)
                    Grow(note);
            Carry();
        }

        private static void Visit(StickyNote note)
        {
            bool here = note.place.Here;
            if (!here)
            {
                if (note.root != null && note != moving)
                    Gone(note);
                return;
            }
            if (note.settled || !note.place.Settle(Gap, out note.at, out note.turn))
                return;
            note.settled = true;
            Build(note);
            Share(note);
        }

        private static void Build(StickyNote note)
        {
            Color32 paper = Making.Colors[note.color];
            bool dark = paper.r * 77 + paper.g * 150 + paper.b * 29 >> 8 < 130;
            note.root = new ToyMesh().Box(Vector3.zero, new Vector3(Side, Side, 0.002f), paper, glow: true).Box(new Vector3(0f, Side * 0.41f, -0.0002f), new Vector3(Side, Side * 0.18f, 0.0021f), paper).Make("iiMenu_StickyNote", ToyWorld.Root);
            note.root.transform.SetPositionAndRotation(note.at, note.turn);
            TextMeshPro label = Making.Label(note.root.transform, new Vector2(Side * 0.9f, Side * 0.78f), 0.03f, dark ? UnityEngine.Color.white : new Color(0.1f, 0.1f, 0.1f));
            label.fontSizeMin = 0.06f;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.transform.localPosition = new Vector3(0f, -Side * 0.07f, -0.0018f);
            Making.Write(label, note.text);
            Grow(note);
        }

        // Bigger from far away, so you notice it, and its real size up close
        private static void Grow(StickyNote note)
        {
            float away = Vector3.Distance(note.root.transform.position, ToyPlayer.Head) / ToyPlayer.Scale;
            note.root.transform.localScale = Vector3.one * (ToyPlayer.Scale * Mathf.Clamp(away * 0.5f, 1f, 3.5f));
        }

        #region Leaving and moving

        public static void Leave(bool share)
        {
            ToyPlayer.TurnOn(Name);
            if (!on || !ToyPlayer.Ready)
                return;
            ToyWorld.Use(Name);
            Load();
            if (notes.Count >= Most)
            {
                ToyPlayer.Error($"You already have {Most} notes. Remove one first.");
                return;
            }
            // The place is the one you look at now, not where you look after typing
            Spot(out Vector3 at, out Quaternion turn);
            MakePlace place = MakePlace.Of(at, turn);
            Making.Ask(share ? "What should the note for your friends say?" : "What should the note say?", StickyNote.MostText, share, text =>
            {
                if (text.Length == 0)
                    return;
                notes.Add(new StickyNote { id = nextId++, text = text, color = Color, shared = share, place = place });
                lookAt = 0f;
                Save();
                Notifications.SendFormat("green", Tag, $"Left a note in {(place.map.Length == 0 ? "this map" : place.map)}.");
            });
        }

        private static void Spot(out Vector3 at, out Quaternion turn)
        {
            if (Making.Look(4f, out RaycastHit hit))
            {
                at = hit.point + hit.normal * Gap;
                turn = Making.Against(hit.normal);
                return;
            }
            at = ToyPlayer.Head + ToyPlayer.Camera.forward * (0.8f * ToyPlayer.Scale);
            turn = Quaternion.LookRotation(Making.Ahead);
        }

        public static bool Near(Vector3 position) => on && (moving != null || Nearest(position, 0.1f) != null);

        private static StickyNote Nearest(Vector3 position, float reach)
        {
            StickyNote nearest = null;
            float best = (reach + Side * 0.5f) * ToyPlayer.Scale;
            foreach (StickyNote note in notes)
                if (note.root != null && (note.root.transform.position - position).magnitude is float away && away < best)
                    (best, nearest) = (away, note);
            return nearest;
        }

        private static void Carry()
        {
            if (moving == null)
            {
                for (int i = 0; i < 2 && moving == null; i++)
                    if (ToyPlayer.Grip(i == 0) && !ToyGrab.Busy[i])
                    {
                        ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                        StickyNote near = Nearest(hand, 0.06f);
                        if (near == null)
                            continue;
                        grab.Update(near.root.transform);
                        if (grab.Hand >= 0)
                            moving = near;
                    }
                // Also keeps track of who already holds grip, so only a new press takes a note
                if (moving == null)
                    grab.Update(ToyPlayer.Camera, false);
                return;
            }
            grab.Update(moving.root.transform);
            if (grab.Hand < 0)
                Drop();
        }

        private static void Drop()
        {
            StickyNote note = moving;
            moving = null;
            Transform root = note.root.transform;
            float reach = 0.25f * ToyPlayer.Scale;
            Vector3 at = root.position;
            Quaternion turn = root.rotation;
            if (Physics.Raycast(at - root.forward * (reach * 0.6f), root.forward, out RaycastHit hit, reach * 1.6f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                at = hit.point + hit.normal * Gap;
                turn = Making.Against(hit.normal);
            }
            note.place = MakePlace.Of(at, turn);
            (note.at, note.turn) = (at, turn);
            root.SetPositionAndRotation(at, turn);
            ToyWorld.Play("click", at, 0.4f, 1.1f);
            Save();
            Share(note);
        }

        private static void Gone(StickyNote note)
        {
            if (note.told)
                Making.Link.Send(MakeKind.NoteGone, writer => writer.Write(note.id));
            note.told = false;
            note.Unmake();
        }

        public static void RemoveNearest()
        {
            StickyNote note = null;
            if (on && ToyPlayer.Ready)
                note = Making.Look(8f, out RaycastHit hit) ? Nearest(hit.point, 0.5f) : Nearest(ToyPlayer.Head + ToyPlayer.Camera.forward * (0.8f * ToyPlayer.Scale), 0.5f);
            if (note == null)
                ToyPlayer.Error("Look at one of your notes first.");
            else
                Remove(note);
        }

        private static void Remove(StickyNote note)
        {
            if (moving == note)
            {
                grab.Release();
                moving = null;
            }
            Gone(note);
            notes.Remove(note);
            Save();
        }

        public static void OpenList()
        {
            Load();
            List<Module> page = new List<Module> { new Module { name = "Exit Note List", method = () => Manager.CurrentCategoryName = "Making Mods", isTogglable = false, toolTip = "Returns you back to the making mods.", legal = true } };
            foreach (StickyNote note in notes)
            {
                StickyNote one = note;
                string text = one.text.Length > 28 ? one.text.Substring(0, 26) + ".." : one.text;
                page.Add(new Module
                {
                    name = $"Sticky Note {one.id}", displayName = $"{text} {Extensions.Strings.Bracket("green", one.place.map.Length == 0 ? "?" : Making.Clean(one.place.map, 20))}", isTogglable = false, excludeFromSave = true, legal = true, toolTip = $"Removes this note: {one.text}",
                    method = () => Frontend.Prompts.Prompt("Remove this note?", ("Yes", () => { Remove(one); OpenList(); }), ("No", null))
                });
            }
            if (page.Count == 1)
                page.Add(new Module { name = "NoNotes", displayName = "No notes yet", label = true });
            Manager.modules["Temporary Category"] = page.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        #endregion

        #region Others

        private static void Share(StickyNote note, int to = 0)
        {
            if (!note.shared || note.root == null || !Making.Fine(note.text))
                return;
            note.told = true;
            Making.Link.Send(MakeKind.Note, writer => WriteNote(writer, note), to);
        }

        public static void WriteNote(BinaryWriter writer, StickyNote note)
        {
            writer.Write(note.id);
            writer.Write((byte)note.color);
            MakeLink.Write(writer, note.at);
            MakeLink.Write(writer, note.turn);
            writer.Write(note.text);
        }

        public static StickyNote ReadNote(BinaryReader reader)
        {
            StickyNote note = new StickyNote { id = reader.ReadUInt16(), color = reader.ReadByte(), at = MakeLink.ReadPlace(reader), turn = MakeLink.ReadTurn(reader), text = Making.Filtered(reader.ReadString(), StickyNote.MostText), shared = true };
            return note.color < Making.Colors.Length && note.text.Length > 0 ? note : null;
        }

        public void Tell(int actor)
        {
            foreach (StickyNote note in notes)
                if (on && note.root != null)
                    Share(note, actor);
        }

        public void Hear(int actor, MakeKind kind, BinaryReader reader)
        {
            others.TryGetValue(actor, out List<StickyNote> theirs);
            ushort gone = 0;
            StickyNote note = null;
            if (kind == MakeKind.Note)
                note = ReadNote(reader);
            else if (kind == MakeKind.NoteGone)
                gone = reader.ReadUInt16();
            if (note == null && (kind != MakeKind.NoteGone || theirs == null))
                return;
            ushort id = note?.id ?? gone;
            StickyNote before = theirs?.Find(one => one.id == id);
            if (before != null)
            {
                before.Unmake();
                theirs.Remove(before);
            }
            if (note != null)
            {
                theirs ??= others[actor] = new List<StickyNote>();
                if (theirs.Count < MostTheirs)
                    theirs.Add(note);
            }
            if (theirs.Count == 0)
                others.Remove(actor);
        }

        public void Forget(int actor)
        {
            if (!others.TryGetValue(actor, out List<StickyNote> theirs))
                return;
            foreach (StickyNote note in theirs)
                note.Unmake();
            others.Remove(actor);
        }

        public void Show()
        {
            bool made = false;
            foreach (List<StickyNote> theirs in others.Values)
                foreach (StickyNote note in theirs)
                    if (note.root != null)
                        Grow(note);
                    else if (!made)
                    {
                        made = true;
                        Build(note);
                    }
        }

        public void NewRoom()
        {
            foreach (StickyNote note in notes)
                note.told = false;
        }

        #endregion
    }
}
