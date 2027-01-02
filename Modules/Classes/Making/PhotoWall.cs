/*
 * ii's Stupid Menu  Modules/Classes/Making/PhotoWall.cs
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

using iiMenu.Modules.Classes.Phone;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using Photon.Pun;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Valve.Newtonsoft.Json;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Making
{
    /// <summary>
    /// Photos on paper that you hold, hand over and pin on walls. Others see where yours are, but not what is on them:
    /// a picture only goes to the friend you hand it to, in the same way the phone sends one.
    /// </summary>
    public sealed class PhotoWall : IMaker, IPhoneScreen
    {
        public static readonly PhotoWall Maker = new PhotoWall();
        private const string Name = "Photo Wall", Tag = "PHOTO WALL";
        private const int MostPinned = 60, MostLoose = 12, MostTheirs = MostPinned + MostLoose, PrintSide = 1024, GivenSide = 480;
        private const float Gap = 0.006f, PinReach = 0.25f, GiveReach = 0.45f;

        private static readonly List<PhotoPrint> prints = new List<PhotoPrint>();
        private static readonly Dictionary<int, List<PhotoPrint>> others = new Dictionary<int, List<PhotoPrint>>();
        private static readonly ConcurrentQueue<byte[]> developed = new ConcurrentQueue<byte[]>();
        private static readonly PhoneLink photos = new PhoneLink(Raise, () => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0, Making.NameOf, actor => Making.Link.People.Contains(actor), actor => false, () => Time.unscaledTime);
        private static readonly bool[] gripped = new bool[2];
        private static volatile bool on;
        private static ushort nextId;
        private static float hereAt, offeredAt;
        private static bool keepFile;
        private static PhotoPrint given;
        private static PhonePerson offered;
        private static byte[] sending;
        private static int takingHand = -1;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Photo Wall";
        private static string WallFile => $"{Folder}/Wall.json";
        private static string FileOf(ulong hash) => $"{Folder}/{hash:x16}.jpg";

        public bool On => on;
        public bool HasOthers => others.Count > 0 || offered != null;
        public bool HasFrom(int actor) => others.ContainsKey(actor);

        public static void Enable() => on = true;

        private static void Start()
        {
            ToyWorld.Use(Name);
            ToyKit.Warm("click", "swing");
            photos.screen = Maker;
            ReadWall();
        }

        public static void Disable()
        {
            on = false;
            if (!ToyWorld.Uses(Name))
                return;
            foreach (PhotoPrint print in prints)
                Gone(print);
            prints.Clear();
            given = null;
            while (developed.TryDequeue(out _)) { }
            ToyWorld.Drop(Name);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            if (!ToyWorld.Uses(Name))
                Start();
            if (developed.TryDequeue(out byte[] file))
                Eject(file);
            bool look = Time.unscaledTime > hereAt;
            if (look)
                hereAt = Time.unscaledTime + 0.5f;
            for (int i = prints.Count - 1; i >= 0; i--)
            {
                PhotoPrint print = prints[i];
                if (look && print.state == PrintState.Pinned)
                    Visit(print);
                if (print.root != null)
                    Move(print);
            }
        }

        #region Making prints

        /// <summary>Every camera of the menu hands its photos over here. This runs away from the main thread.</summary>
        public static void Develop(ReadOnlySpan<byte> pixels, int wide, int high)
        {
            if (!on)
                return;
            byte[] small = PhotoPrint.Smaller(pixels, wide, high, PrintSide, out int newWide, out int newHigh);
            developed.Enqueue(ImageConversion.EncodeArrayToJPG(small, GraphicsFormat.R8G8B8A8_SRGB, (uint)newWide, (uint)newHigh, 0, 88));
        }

        private static PhotoPrint Add(byte[] file)
        {
            if (!Size(file, out int wide, out int high))
                return null;
            PhotoPrint print = new PhotoPrint { id = nextId++, hash = PhotoPrint.Hash(file), aspect = Mathf.Clamp(wide / (float)high, 0.2f, 5f), file = file, size = ToyPlayer.Scale };
            print.Make();
            print.root.localScale = Vector3.one * print.size;
            prints.Add(print);
            // Only loose ones make room, what is on a wall stays
            if (prints.Count(one => one.state != PrintState.Pinned) > MostLoose)
                Remove(prints.First(one => one.state != PrintState.Pinned && one != print));
            return print;
        }

        private static void Eject(byte[] file)
        {
            PhotoPrint print = Add(file);
            if (print == null)
                return;
            Vector3 right = Vector3.Cross(Vector3.up, Making.Ahead);
            print.root.SetPositionAndRotation(ToyPlayer.Head + (Making.Ahead * 0.42f + Vector3.down * 0.18f + right * 0.12f) * ToyPlayer.Scale, Quaternion.LookRotation(Making.Ahead) * Quaternion.Euler(20f, 0f, 0f));
            ToyWorld.Play("click", print.root.position, 0.5f, 0.8f);
            Changed(print);
        }

        /// <summary>The size a JPEG says it has.</summary>
        private static bool Size(byte[] file, out int wide, out int high)
        {
            wide = high = 0;
            if (!PhoneLink.SmallPicture(file, 2048))
                return false;
            for (int at = 2; at + 9 < file.Length; at += 2 + (file[at + 2] << 8 | file[at + 3]))
                if (file[at + 1] >= 192 && file[at + 1] <= 194)
                {
                    high = file[at + 5] << 8 | file[at + 6];
                    wide = file[at + 7] << 8 | file[at + 8];
                    return true;
                }
            return false;
        }

        public static void OpenPhotos()
        {
            List<Module> page = new List<Module> { new Module { name = "Exit Print Photo", method = () => Manager.CurrentCategoryName = "Making Mods", isTogglable = false, toolTip = "Returns you back to the making mods.", legal = true } };
            IEnumerable<FileInfo> files = new[] { $"{PluginInfo.BaseDirectory}/Photos", ToyPhone.Folder }.Where(Directory.Exists).SelectMany(folder => new DirectoryInfo(folder).GetFiles()).Where(file => file.Extension.ToLower() == ".png" || file.Extension.ToLower() == ".jpg");
            foreach (FileInfo file in files.OrderByDescending(file => file.LastWriteTimeUtc).Take(100))
            {
                string path = file.FullName;
                page.Add(new Module { name = $"Print Photo {page.Count}", displayName = Making.Clean(Path.GetFileNameWithoutExtension(file.Name), 40), method = () => PrintFile(path), isTogglable = false, excludeFromSave = true, toolTip = "Prints this photo.", legal = true });
            }
            if (page.Count == 1)
                page.Add(new Module { name = "NoPhotos", displayName = "No photos yet", label = true });
            Manager.modules["Temporary Category"] = page.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        private static async void PrintFile(string path)
        {
            ToyPlayer.TurnOn(Name);
            try
            {
                byte[] file = await Task.Run(() => File.ReadAllBytes(path));
                if (!on || !ToyPlayer.Ready)
                    return;
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (texture.LoadImage(file, false))
                    developed.Enqueue(Encode(texture, PrintSide, 88));
                else
                    ToyPlayer.Error("Could not open that photo.");
                Object.Destroy(texture);
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not print a photo: {exception.Message}");
                ToyPlayer.Error("Could not open that photo.");
            }
        }

        private static byte[] Encode(Texture2D texture, int most, int quality)
        {
            float fit = Mathf.Min(1f, most / (float)Mathf.Max(texture.width, texture.height));
            int wide = Mathf.Max(1, (int)(texture.width * fit)), high = Mathf.Max(1, (int)(texture.height * fit));
            Texture2D small = Making.Fit(texture, wide, high);
            byte[] file = quality > 0 ? small.EncodeToJPG(quality) : ToyPhone.Shrink(small.GetRawTextureData(), wide, high);
            Object.Destroy(small);
            return file;
        }

        #endregion

        #region Holding and pinning

        /// <summary>A hand here means a photo and not a tool.</summary>
        public static bool Near(Vector3 position)
        {
            if (!on)
                return false;
            foreach (PhotoPrint print in prints)
                if (print.Near(position, 0.12f * ToyPlayer.Scale))
                    return true;
            return false;
        }

        private static void Move(PhotoPrint print)
        {
            Transform root = print.root;
            bool was = print.grab.Hand >= 0;
            if (!was && (root.position - ToyPlayer.Head).sqrMagnitude > 16f * ToyPlayer.Scale * ToyPlayer.Scale && print.state != PrintState.Falling)
            {
                print.grab.Update(root, false);
                return;
            }
            print.grab.Update(root, print != given);
            if (print.grab.Hand >= 0)
            {
                if (!was)
                {
                    bool pinned = print.state == PrintState.Pinned;
                    print.state = PrintState.Held;
                    Changed(print);
                    if (pinned)
                        WriteWall();
                }
                print.size = root.localScale.x;
                if (ToyPlayer.Secondary(print.grab.Hand == 0))
                {
                    ToyWorld.Play("swing", root.position, 0.4f);
                    Remove(print);
                    return;
                }
                Stream(print);
                return;
            }
            if (was)
                LetGo(print);
            if (print.state == PrintState.Falling)
                Fall(print);
        }

        private static void LetGo(PhotoPrint print)
        {
            int person = PersonAt(print.root.position);
            if (person > 0 && Give(print, person) || Pin(print, PinReach * Mathf.Max(ToyPlayer.Scale, print.size * 0.4f)))
                return;
            print.velocity = Vector3.ClampMagnitude(print.grab.Velocity, 6f * ToyPlayer.Scale);
            print.since = 0f;
            print.state = PrintState.Falling;
            Changed(print);
        }

        private static bool Pin(PhotoPrint print, float reach)
        {
            Transform root = print.root;
            // From a bit in front, so it also works when you push the photo into the wall
            if (!Physics.Raycast(root.position - root.forward * (reach * 0.6f), root.forward, out RaycastHit hit, reach * 1.6f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return false;
            return Stick(print, hit, root.up);
        }

        private static bool Stick(PhotoPrint print, RaycastHit hit, Vector3 up)
        {
            if (prints.Count(one => one.state == PrintState.Pinned) >= MostPinned)
            {
                Notifications.SendFormat("red", Tag, $"There are already {MostPinned} photos on your walls.");
                return false;
            }
            up = Vector3.ProjectOnPlane(up, hit.normal);
            Quaternion turn = up.sqrMagnitude < 0.01f ? Making.Against(hit.normal) : Quaternion.LookRotation(-hit.normal, up);
            // Nearly straight becomes straight
            Quaternion level = Making.Against(hit.normal);
            if (Quaternion.Angle(turn, level) < 12f)
                turn = level;
            print.root.SetPositionAndRotation(hit.point + hit.normal * (Gap * Mathf.Max(0.3f, print.size)), turn);
            print.state = PrintState.Pinned;
            print.settled = true;
            print.place = MakePlace.Of(print.root.position, turn);
            ToyWorld.Play("click", hit.point, 0.5f, 0.7f);
            Changed(print);
            WriteWall();
            return true;
        }

        private static void Fall(PhotoPrint print)
        {
            float scale = ToyPlayer.Scale, delta = Time.deltaTime;
            print.since += delta;
            print.velocity += Vector3.down * (2.4f * scale * delta);
            print.velocity *= Mathf.Exp(-2.2f * delta);
            Vector3 sway = print.root.right * (Mathf.Sin(print.since * 5f) * 0.35f * scale), step = (print.velocity + sway) * delta;
            if (Physics.Raycast(print.root.position, step, out RaycastHit hit, step.magnitude + 0.01f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.4f)
                {
                    print.root.SetPositionAndRotation(hit.point + hit.normal * (Gap * print.size), Quaternion.LookRotation(-hit.normal, Vector3.ProjectOnPlane(print.root.up, hit.normal)));
                    print.state = PrintState.Loose;
                    Changed(print);
                    return;
                }
                print.velocity = Vector3.Reflect(print.velocity, hit.normal) * 0.3f;
            }
            else
                print.root.position += step;
            print.root.rotation = Quaternion.Slerp(print.root.rotation, Quaternion.LookRotation(Vector3.down, Vector3.ProjectOnPlane(print.root.up, Vector3.up) + Vector3.forward * 0.001f) * Quaternion.Euler(0f, Mathf.Sin(print.since * 5f) * 25f, 0f), 1f - Mathf.Exp(-3f * delta));
            Stream(print);
            if (print.since > 20f)
                Remove(print);
        }

        private static void Remove(PhotoPrint print)
        {
            bool pinned = print.state == PrintState.Pinned;
            Gone(print);
            prints.Remove(print);
            if (print == given)
                given = null;
            if (pinned)
                WriteWall();
        }

        private static PhotoPrint Newest() => prints.LastOrDefault(print => print.root != null && print != given && print.state != PrintState.Pinned);

        public static void PinAhead()
        {
            PhotoPrint print = on ? Newest() : null;
            if (print == null)
                ToyPlayer.Error("You have no photo to pin. Take or print one first.");
            else if (!Making.Look(5f, out RaycastHit hit))
                ToyPlayer.Error("There is no wall there.");
            else
            {
                print.grab.Release();
                Stick(print, hit, Making.Against(hit.normal) * Vector3.up);
            }
        }

        public static void TakeDown()
        {
            if (!on || !Making.Look(8f, out RaycastHit hit))
                return;
            PhotoPrint print = prints.Where(one => one.state == PrintState.Pinned && one.Near(hit.point, 0.1f * ToyPlayer.Scale)).OrderBy(one => (one.root.position - hit.point).sqrMagnitude).FirstOrDefault();
            if (print == null)
                ToyPlayer.Error("Look at one of your photos first.");
            else
                Remove(print);
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            ToyPlayer.OpenFolder(Folder);
        }

        #endregion

        #region The wall file

        private sealed class Pinned
        {
            public string photo;
            public float size;
            public MakePlace place;
        }

        private static void ReadWall()
        {
            keepFile = false;
            try
            {
                if (!File.Exists(WallFile))
                    return;
                foreach (Pinned one in JsonConvert.DeserializeObject<List<Pinned>>(File.ReadAllText(WallFile)) ?? new List<Pinned>())
                    if (one?.place != null && one.place.Valid && one.size >= PhotoPrint.Smallest && one.size <= PhotoPrint.Biggest && ulong.TryParse(one.photo, System.Globalization.NumberStyles.HexNumber, null, out ulong hash) && prints.Count < MostPinned)
                        prints.Add(new PhotoPrint { id = nextId++, hash = hash, size = one.size, place = one.place, state = PrintState.Pinned });
            }
            catch (Exception exception)
            {
                // Better no new pins this time than writing over a file that can not be read
                keepFile = true;
                Logs.LogError($"Could not read the photo wall: {exception.Message}");
            }
        }

        private static void WriteWall()
        {
            if (keepFile)
                return;
            try
            {
                Directory.CreateDirectory(Folder);
                foreach (PhotoPrint print in prints)
                    if (print.state == PrintState.Pinned && print.file != null && !File.Exists(FileOf(print.hash)))
                        File.WriteAllBytes(FileOf(print.hash), print.file);
                string text = JsonConvert.SerializeObject(prints.Where(print => print.state == PrintState.Pinned).Select(print => new Pinned { photo = print.hash.ToString("x16"), size = print.size, place = print.place }).ToList(), Formatting.Indented);
                File.WriteAllText(WallFile + ".new", text);
                File.Copy(WallFile + ".new", WallFile, true);
                File.Delete(WallFile + ".new");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Logs.LogError($"Could not save the photo wall: {exception.Message}");
                ToyPlayer.Error("Could not save your photo wall.");
            }
        }

        // Only photos around you are loaded
        private static void Visit(PhotoPrint print)
        {
            bool here = print.place.Here;
            if (here == (print.root != null) && (print.settled || !here))
                return;
            if (!here)
            {
                Gone(print);
                return;
            }
            if (!print.place.Settle(Gap * Mathf.Max(0.3f, print.size), out Vector3 position, out Quaternion rotation))
                return;
            if (print.file == null)
                try { print.file = File.ReadAllBytes(FileOf(print.hash)); }
                catch (IOException) { print.file = null; }
            if (Size(print.file, out int wide, out int high))
                print.aspect = Mathf.Clamp(wide / (float)high, 0.2f, 5f);
            else
                print.file = null;
            print.Make();
            print.settled = true;
            print.root.SetPositionAndRotation(position, rotation);
            print.root.localScale = Vector3.one * print.size;
            Changed(print);
        }

        #endregion

        #region Handing over

        private static int PersonAt(Vector3 position)
        {
            int best = 0;
            float nearest = GiveReach;
            foreach (PhonePerson person in photos.People)
            {
                VRRig rig = Making.RigOf(person.actor);
                if (rig == null || rig.headMesh == null)
                    continue;
                float scale = Mathf.Max(0.3f, rig.scaleFactor);
                foreach (Vector3 spot in new[] { rig.headMesh.transform.position, rig.leftHandTransform.position, rig.rightHandTransform.position, rig.transform.position })
                    if ((spot - position).magnitude / scale < nearest)
                        (nearest, best) = ((spot - position).magnitude / scale, person.actor);
            }
            return best;
        }

        private static bool Give(PhotoPrint print, int actor)
        {
            if (given != null || print.file == null)
                return false;
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            byte[] small = texture.LoadImage(print.file, false) ? Encode(texture, GivenSide, 0) : null;
            Object.Destroy(texture);
            string problem = small == null ? "This photo can not be sent" : photos.Offer(actor, small);
            if (problem != null)
            {
                Notifications.SendFormat("red", Tag, $"{problem}.");
                return false;
            }
            sending = small;
            given = print;
            print.state = PrintState.Offered;
            Changed(print);
            Notifications.SendFormat("green", Tag, $"Waiting for {Making.NameOf(actor)} to take it.");
            return true;
        }

        public static void GiveNearest()
        {
            PhotoPrint print = on ? Newest() : null;
            if (print == null)
            {
                ToyPlayer.Error("You have no photo to give. Take or print one first.");
                return;
            }
            int actor = photos.People.Select(person => (person.actor, rig: Making.RigOf(person.actor))).Where(person => person.rig != null && (person.rig.transform.position - ToyPlayer.Head).magnitude < 4f * ToyPlayer.Scale).OrderBy(person => (person.rig.transform.position - ToyPlayer.Head).sqrMagnitude).Select(person => person.actor).FirstOrDefault();
            if (actor == 0)
            {
                ToyPlayer.Error("No friend with this menu is close enough.");
                return;
            }
            print.grab.Release();
            Give(print, actor);
        }

        public static void TakeOffered() => Take(-1);

        private static void Take(int hand)
        {
            if (offered == null)
            {
                ToyPlayer.Error("Nobody is handing you a photo.");
                return;
            }
            offered = null;
            takingHand = hand;
            ToyPlayer.TurnOn(Name);
            photos.TakePhoto(true);
        }

        private static void Raise(int[] targets, byte[] packet, bool certain)
        {
            foreach (int actor in targets ?? Making.Link.People.ToArray())
                Making.Link.SendNow(MakeKind.Photo, writer => writer.Write(packet), certain, actor);
        }

        void IPhoneScreen.Left(PhonePerson person)
        {
            if (offered == person)
                offered = null;
        }

        void IPhoneScreen.Texted(PhonePerson person, string text) { }
        void IPhoneScreen.CallChanged(string note) { }
        void IPhoneScreen.Invited(PhonePerson person, bool drop) { }
        void IPhoneScreen.DuelChanged(string note) { }

        void IPhoneScreen.Offered(PhonePerson person)
        {
            offered = person;
            offeredAt = Time.unscaledTime;
            Notifications.SendFormat("green", Tag, $"{Making.NameOf(person.actor)} is handing you a photo. Hold <color=green>grip</color> on it, or press Take Offered Photo.");
        }

        void IPhoneScreen.PhotoStep(string note)
        {
            if (note == null)
                return;
            Notifications.SendFormat("green", Tag, $"{note}.");
            offered = null;
            if (given == null || photos.Sending)
                return;
            PhotoPrint print = given;
            given = null;
            if (note != "Photo sent")
            {
                print.since = 0f;
                print.velocity = Vector3.zero;
                print.state = PrintState.Falling;
                Changed(print);
                return;
            }
            // Kept, so you still see your own picture where they hang it
            ulong hash = PhotoPrint.Hash(sending);
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(FileOf(hash), sending);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException) { Logs.LogError($"Could not keep a photo: {exception.Message}"); }
            Remove(print);
        }

        void IPhoneScreen.PhotoCame(PhonePerson person, byte[] file)
        {
            if (!on || !ToyPlayer.Ready)
                return;
            if (!ToyWorld.Uses(Name))
                Start();
            if (!PhoneLink.SmallPicture(file, PrintSide) || !(Add(file) is PhotoPrint print))
            {
                ToyPlayer.Error("That photo could not be opened.");
                return;
            }
            if (takingHand >= 0 && ToyPlayer.Grip(takingHand == 0))
            {
                // A hand that still holds on gets the photo right away
                ToyPlayer.Hand(takingHand == 0, out Vector3 hand, out Quaternion turn);
                print.root.SetPositionAndRotation(hand + turn * Vector3.forward * (0.06f * ToyPlayer.Scale), turn * Quaternion.Euler(50f, 0f, 0f));
            }
            else
                print.root.SetPositionAndRotation(ToyPlayer.Head + (Making.Ahead * 0.42f + Vector3.down * 0.15f) * ToyPlayer.Scale, Quaternion.LookRotation(Making.Ahead));
            ToyWorld.Play("click", print.root.position, 0.5f);
            Changed(print);
        }

        #endregion

        #region Others

        private static void Changed(PhotoPrint print)
        {
            if (print.root == null)
                return;
            print.told = true;
            Making.Link.Send(MakeKind.Print, writer => WritePrint(writer, print, print.root.position, print.root.rotation));
        }

        private static void Gone(PhotoPrint print)
        {
            if (print.told)
                Making.Link.Send(MakeKind.PrintGone, writer => writer.Write(print.id));
            print.told = false;
            print.Unmake();
        }

        private static void Stream(PhotoPrint print)
        {
            if (Time.unscaledTime < print.sendAt)
                return;
            print.sendAt = Time.unscaledTime + 0.1f;
            Making.Link.SendNow(MakeKind.PrintMove, writer => WritePose(writer, print.id, print.root.position, print.root.rotation, print.size));
        }

        private static void WritePose(BinaryWriter writer, ushort id, Vector3 position, Quaternion turn, float size)
        {
            writer.Write(id);
            MakeLink.Write(writer, position);
            MakeLink.Write(writer, turn);
            writer.Write(size);
        }

        public static void WritePrint(BinaryWriter writer, PhotoPrint print, Vector3 position, Quaternion turn)
        {
            WritePose(writer, print.id, position, turn, print.size);
            writer.Write(print.hash);
            writer.Write(print.aspect);
            writer.Write((byte)print.state);
        }

        /// <summary>The prints of someone after one more packet. Something wrong in it changes nothing.</summary>
        public static PhotoPrint ReadPrint(List<PhotoPrint> theirs, bool whole, BinaryReader reader)
        {
            ushort id = reader.ReadUInt16();
            Vector3 position = MakeLink.ReadPlace(reader);
            Quaternion turn = MakeLink.ReadTurn(reader);
            float size = MakeLink.ReadSize(reader, PhotoPrint.Smallest, PhotoPrint.Biggest), aspect = 1f;
            ulong hash = 0;
            PrintState state = PrintState.Held;
            if (whole)
            {
                hash = reader.ReadUInt64();
                aspect = MakeLink.ReadSize(reader, 0.2f, 5f);
                state = (PrintState)reader.ReadByte();
                if (state > PrintState.Offered)
                    return null;
            }
            PhotoPrint print = theirs.Find(one => one.id == id);
            if (print == null)
            {
                if (!whole || theirs.Count >= MostTheirs)
                    return null;
                theirs.Add(print = new PhotoPrint { id = id, hash = hash, aspect = aspect });
            }
            print.toPlace = position;
            print.toTurn = turn;
            print.size = size;
            if (whole)
                print.state = state;
            return print;
        }

        public void Tell(int actor)
        {
            // The same hello the phone uses, only inside of our packets
            photos.screen = this;
            photos.Unblock(actor);
            foreach (PhotoPrint print in prints)
                if (print.root != null)
                    Making.Link.Send(MakeKind.Print, writer => WritePrint(writer, print, print.root.position, print.root.rotation), actor);
        }

        public void Hear(int actor, MakeKind kind, BinaryReader reader)
        {
            if (kind == MakeKind.Photo)
            {
                photos.screen = this;
                photos.Receive(actor, reader.ReadBytes(MakeLink.Largest + 300));
                return;
            }
            others.TryGetValue(actor, out List<PhotoPrint> theirs);
            if (kind == MakeKind.PrintGone)
            {
                ushort id = reader.ReadUInt16();
                PhotoPrint gone = theirs?.Find(one => one.id == id);
                if (gone == null)
                    return;
                gone.Unmake();
                theirs.Remove(gone);
                if (theirs.Count == 0)
                    others.Remove(actor);
            }
            else if (kind == MakeKind.Print || kind == MakeKind.PrintMove)
            {
                theirs ??= new List<PhotoPrint>();
                ReadPrint(theirs, kind == MakeKind.Print, reader);
                if (theirs.Count > 0)
                    others[actor] = theirs;
            }
        }

        public void Forget(int actor)
        {
            if (!others.TryGetValue(actor, out List<PhotoPrint> theirs))
                return;
            foreach (PhotoPrint print in theirs)
                print.Unmake();
            others.Remove(actor);
        }

        public void Show()
        {
            photos.Update();
            if (offered != null && Time.unscaledTime > offeredAt + 32f)
                offered = null;
            float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
            bool made = false;
            foreach (List<PhotoPrint> theirs in others.Values)
                foreach (PhotoPrint print in theirs)
                {
                    if (print.root == null)
                    {
                        if (made)
                            continue;
                        made = true;
                        print.Make();
                        print.root.SetPositionAndRotation(print.toPlace, print.toTurn);
                        // Blank, unless they got this picture from you or you from them
                        if (File.Exists(FileOf(print.hash)))
                            try
                            {
                                byte[] file = File.ReadAllBytes(FileOf(print.hash));
                                if (Size(file, out _, out _))
                                    print.Develop(file);
                            }
                            catch (IOException exception) { Logs.LogError($"Could not open a photo: {exception.Message}"); }
                    }
                    else
                        print.root.SetPositionAndRotation(Vector3.Lerp(print.root.position, print.toPlace, blend), Quaternion.Slerp(print.root.rotation, print.toTurn, blend));
                    print.root.localScale = Vector3.one * print.size;
                }
            Reach();
        }

        // Grip on the photo someone holds out to you takes it
        private static void Reach()
        {
            List<PhotoPrint> theirs = null;
            bool any = offered != null && others.TryGetValue(offered.actor, out theirs);
            for (int i = 0; i < 2; i++)
            {
                bool grip = any && ToyPlayer.Grip(i == 0), pressed = grip && !gripped[i];
                gripped[i] = grip;
                if (!pressed || ToyGrab.Busy[i])
                    continue;
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                foreach (PhotoPrint print in theirs)
                    if (print.state == PrintState.Offered && print.Near(hand, 0.15f * ToyPlayer.Scale))
                    {
                        ToyPlayer.Vibrate(i == 0, 0.5f, 0.05f);
                        Take(i);
                        return;
                    }
            }
        }

        public void NewRoom()
        {
            photos.Reset();
            offered = null;
            if (given == null)
                return;
            given.state = PrintState.Falling;
            given.since = 0f;
            given = null;
        }

        #endregion
    }
}
