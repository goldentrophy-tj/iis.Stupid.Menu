/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyNet.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Training;
using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>Shares the weapons, explosions, props, tank and monsters with friends in the room. Everything is run by whoever spawned it, and friends get a copy that follows along.</summary>
    public static class ToyNet
    {
        public const string User = "Friends";
        private const byte Version = 1;
        private const float SendInterval = 0.1f;
        private const int MostHunters = 20, MostProps = 40, MostShots = 30, MostAnime = 12, MostPackets = 30, MostBlasts = 12, LargestPacket = 8192;
        public const byte TankGun = 252, Lamp = 253, TankShell = 254;

        private enum Part : byte { Hello = 1, Hunter, HunterGone, Prop, PropGone, Held, Tank, Fired, Shot, ShotEnded, Explosion, Hit, Caught, Struck, Anime, AnimeGone, AnimeMoment, Flying }

        private sealed class HeldToy
        {
            public GameObject model, spinner;
            public AudioSource loop;
            public ToyLamp lamp;
            public ToyBow bow;
            public byte code;
            public bool on;
            public float seenAt;
            public Vector3 position;
            public Quaternion rotation;

            public void Remove()
            {
                lamp?.Remove();
                if (model != null)
                    Object.Destroy(model);
            }
        }

        private sealed class FriendTank
        {
            public GameObject hull, turret, barrel;
            public AudioSource engine;
            public float seenAt, turretTurn, barrelTurn, speed;
            public Vector3 position;
            public Quaternion rotation;
        }

        private sealed class Friend
        {
            public int actor;
            public VRRig rig;
            public ToyPrey prey;
            public float activeAt, helloAt = -99f, countAt, bigBlastAt;
            public bool huntable;
            public int packets, blasts;
            public readonly Dictionary<ushort, ToyHunter> hunters = new Dictionary<ushort, ToyHunter>();
            public readonly Dictionary<ushort, ToyProp> props = new Dictionary<ushort, ToyProp>();
            public readonly HeldToy[] held = new HeldToy[3], flying = new HeldToy[2];
            public FriendTank tank;
            public int moments;
            public readonly Dictionary<ushort, AnimeThing> anime = new Dictionary<ushort, AnimeThing>();
        }

        private sealed class Pose
        {
            public byte code;
            public bool on;
            public float at = -99f;
            public Vector3 position;
            public Quaternion rotation = Quaternion.identity;
        }

        public static bool Enabled = true, HuntMe = true, Watching;

        // Nobody sees the toys of a friend without asking for it
        private static bool Seeing => Watching || ToyHunters.Count > 0 || ToyWorld.Uses(ToyHolder.User) || ToyWorld.Uses(ToyFlashlight.User);

        private static readonly Dictionary<int, Friend> friends = new Dictionary<int, Friend>();
        private static readonly Dictionary<(int owner, bool prop, ushort id), ToyHit> hits = new Dictionary<(int, bool, ushort), ToyHit>();
        private static readonly Pose[] poses = { new Pose(), new Pose(), new Pose() }, flights = { new Pose(), new Pose() };
        private static readonly MemoryStream certain = new MemoryStream(), loose = new MemoryStream();
        private static readonly BinaryWriter actions = new BinaryWriter(certain), states = new BinaryWriter(loose);
        private static readonly List<ushort> old = new List<ushort>();
        private static readonly List<int> leaving = new List<int>();
        private static int[] targets = Array.Empty<int>();
        private static float targetsAt, sendAt, helloAt, tidyAt;
        private static string room;
        private static ushort lastId;
        private static int propTurn;
        private static bool worldUsed;

        /// <summary>Set while you are in a round of a minigame. Everyone in the round sees what you shoot, so friends outside of it do not.</summary>
        public static Action<ToyWeapon, Vector3, Vector3> Round;
        /// <summary>The owner of the monsters of a minigame, and who hears about hits on them.</summary>
        public const int RoundOwner = -1000000;
        public static Action<ushort, float> RoundHit;

        /// <summary>True while a friend with an old version needs your anime mods from here.</summary>
        public static bool CarriesAnime => Sharing && AnimeFx.Own.Count > 0 && !AnimeNet.Covers(targets);
        private static float animeAt;
        private static bool Sharing => targets.Length > 0 && Round == null;

        public static ushort NextId() => ++lastId == 0 ? ++lastId : lastId;

        #region Telling friends

        public static void HunterGone(ushort id, bool died)
        {
            if (!Sharing)
                return;
            actions.Write((byte)Part.HunterGone);
            actions.Write(id);
            actions.Write(died);
        }

        public static void PropGone(ushort id, bool broke)
        {
            if (!Sharing)
                return;
            actions.Write((byte)Part.PropGone);
            actions.Write(id);
            actions.Write(broke);
        }

        public static void Exploded(Vector3 position, float radius, bool big)
        {
            if (!Sharing)
                return;
            actions.Write((byte)Part.Explosion);
            Write(actions, position);
            Small(actions, radius);
            actions.Write(big);
        }

        public static void Caught()
        {
            if (Sharing)
                actions.Write((byte)Part.Caught);
        }

        public static void Struck(bool clang, Vector3 point)
        {
            if (!Sharing || loose.Length > 1500)
                return;
            states.Write((byte)Part.Struck);
            states.Write(clang);
            Write(states, point);
        }

        public static void Launched(ushort id, ToyWeapon weapon, Vector3 position, Quaternion rotation, Vector3 velocity, float scale)
        {
            Round?.Invoke(weapon, position, position + velocity);
            if (!Sharing)
                return;
            int index = Array.IndexOf(ToyArsenal.All, weapon);
            actions.Write((byte)Part.Shot);
            actions.Write(id);
            actions.Write(index >= 0 ? (byte)index : weapon.shot.arrow > 0 ? (byte)(ToyBow.FirstCode + weapon.shot.arrow - 1) : TankShell);
            Write(actions, position);
            Write(actions, rotation);
            SmallVector(actions, velocity);
            Small(actions, scale);
        }

        public static void ShotEnded(ushort id, Vector3 position, ToyEnd how)
        {
            if (!Sharing)
                return;
            actions.Write((byte)Part.ShotEnded);
            actions.Write(id);
            Write(actions, position);
            actions.Write((byte)how);
        }

        // A tracer that gets lost is not missed, so these are sent without waiting for an answer
        public static void Fired(byte weapon, bool first, bool marks, Vector3 from, Vector3 to)
        {
            if (first && weapon < ToyArsenal.All.Length)
                Round?.Invoke(ToyArsenal.All[weapon], from, to);
            if (!Sharing || loose.Length > 1500)
                return;
            states.Write((byte)Part.Fired);
            states.Write(weapon);
            states.Write((byte)((first ? 1 : 0) | (marks ? 2 : 0)));
            Write(states, from);
            Write(states, to);
        }

        public static void AnimeGone(ushort id)
        {
            if (!Sharing || AnimeNet.Covers(targets))
                return;
            actions.Write((byte)Part.AnimeGone);
            actions.Write(id);
        }

        public static void Moment(AnimeMoment moment, Vector3 position, Quaternion rotation, float size)
        {
            if (!Sharing || AnimeNet.Covers(targets))
                return;
            actions.Write((byte)Part.AnimeMoment);
            actions.Write((byte)moment);
            Write(actions, position);
            Write(actions, rotation);
            Small(actions, size);
        }

        /// <summary>Hits on a friend's things, added up until the next packet.</summary>
        public static void Hit(int owner, bool prop, ushort id, ToyHit hit)
        {
            if (owner == RoundOwner)
            {
                RoundHit?.Invoke(id, hit.damage);
                return;
            }
            if (!Sharing)
                return;
            if (hits.TryGetValue((owner, prop, id), out ToyHit before))
            {
                hit.damage += before.damage;
                hit.push += before.push;
                hit.melee |= before.melee;
                hit.blast |= before.blast;
            }
            hits[(owner, prop, id)] = hit;
        }

        /// <summary>Call every frame while something is held. Slots are the left hand, the right hand and the flashlight.</summary>
        public static void Hold(int slot, byte code, Transform model, bool on)
        {
            if (!Sharing)
                return;
            Transform hand = HandOf(References.LocalRig, slot);
            Vector3 position = hand.InverseTransformPoint(model.position);
            Quaternion rotation = Quaternion.Inverse(hand.rotation) * model.rotation;
            // With the rig turned off your hand is somewhere else, so friends see it in the hand they can see
            if (position.sqrMagnitude > 1f)
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
            }

            Pose pose = poses[slot];
            bool fresh = Time.unscaledTime > pose.at + 0.3f || pose.code != code;
            // The hand of the rig is a frame behind, which would make the weapon shake
            pose.position = fresh ? position : Vector3.Lerp(pose.position, position, 0.15f);
            pose.rotation = fresh ? rotation : Quaternion.Slerp(pose.rotation, rotation, 0.15f);
            pose.code = code;
            pose.on = on;
            pose.at = Time.unscaledTime;
        }

        /// <summary>Call every frame while a thrown weapon of this hand is out.</summary>
        public static void Flying(int slot, byte code, Transform model)
        {
            if (!Sharing)
                return;
            Pose pose = flights[slot];
            (pose.code, pose.at, pose.position, pose.rotation) = (code, Time.unscaledTime, model.position, model.rotation);
        }

        private static Transform HandOf(VRRig rig, int slot) => slot == 1 ? rig.rightHandTransform : rig.leftHandTransform;

        private static void Send()
        {
            foreach (KeyValuePair<(int owner, bool prop, ushort id), ToyHit> pair in hits)
            {
                actions.Write((byte)Part.Hit);
                actions.Write(pair.Key.owner);
                actions.Write(pair.Key.prop);
                actions.Write(pair.Key.id);
                Write(actions, pair.Value.point);
                SmallVector(actions, pair.Value.push);
                Small(actions, pair.Value.damage);
                actions.Write((byte)((pair.Value.blast ? 1 : 0) | (pair.Value.melee ? 2 : 0)));
            }
            hits.Clear();

            WriteHunters();
            WriteHeld();
            WriteProps();
            bool anime = CarriesAnime && Time.unscaledTime > animeAt;
            if (anime)
                animeAt = Time.unscaledTime + AnimeNet.Pace - 0.05f;
            for (int i = 0; anime && i < AnimeFx.Own.Count; i++)
            {
                AnimeThing thing = AnimeFx.Own[i];
                states.Write((byte)Part.Anime);
                states.Write(thing.Id);
                states.Write((byte)thing.Kind);
                Write(states, thing.Position);
                Write(states, thing.Rotation);
                Small(states, thing.Size);
            }

            if (Time.unscaledTime > helloAt)
            {
                helloAt = Time.unscaledTime + 4f;
                foreach (Friend friend in friends.Values)
                {
                    if (Time.unscaledTime > friend.activeAt + 10f)
                        continue;
                    states.Write((byte)Part.Hello);
                    states.Write(HuntMe);
                    break;
                }
            }

            // Old versions do not know this one and skip what comes after it, so it is the last of the things
            foreach (Pose pose in flights)
            {
                if (Time.unscaledTime > pose.at + 0.15f)
                    continue;
                states.Write((byte)Part.Flying);
                states.Write((byte)(pose == flights[0] ? 0 : 1));
                states.Write(pose.code);
                Write(states, pose.position);
                Write(states, pose.rotation);
            }

            if (certain.Length + loose.Length == 0)
                return;

            byte[] packet = new byte[1 + certain.Length + loose.Length];
            packet[0] = Version;
            Buffer.BlockCopy(certain.GetBuffer(), 0, packet, 1, (int)certain.Length);
            Buffer.BlockCopy(loose.GetBuffer(), 0, packet, 1 + (int)certain.Length, (int)loose.Length);
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { "toys", packet }, new RaiseEventOptions { TargetActors = targets },
                certain.Length > 0 ? SendOptions.SendReliable : SendOptions.SendUnreliable);
            Empty();
        }

        private static void Empty()
        {
            certain.SetLength(0);
            loose.SetLength(0);
        }

        private static void WriteHunters()
        {
            foreach (ToyHunter hunter in ToyHunters.All)
            {
                states.Write((byte)Part.Hunter);
                states.Write(hunter.Id);
                states.Write(hunter.NetKind);
                states.Write(hunter.NetName);
                states.Write(hunter.NetSize);
                states.Write(hunter.NetPose);
                Write(states, hunter.Position);
                SmallVector(states, hunter.NetVelocity);
                Small(states, Mathf.Repeat(hunter.Facing, 360f));
            }
        }

        private static void WriteHeld()
        {
            for (int i = 0; i < poses.Length; i++)
            {
                Pose pose = poses[i];
                if (Time.unscaledTime > pose.at + 0.15f)
                    continue;
                states.Write((byte)Part.Held);
                states.Write((byte)i);
                states.Write(pose.code);
                states.Write(pose.on);
                SmallVector(states, pose.position);
                Write(states, pose.rotation);
            }

            if (!ToyTank.State(out Transform body, out float turretTurn, out float barrelTurn))
                return;
            states.Write((byte)Part.Tank);
            Write(states, body.position);
            Write(states, body.rotation);
            Small(states, Mathf.Repeat(turretTurn, 360f));
            Small(states, barrelTurn);
            states.Write(ToyTank.Driving);
        }

        private static void WriteProps()
        {
            IReadOnlyList<ToyProp> own = ToyProp.Own;
            for (int i = 0; i < own.Count && loose.Length < 1000; i++)
            {
                propTurn = (propTurn + 1) % own.Count;
                ToyProp prop = own[propTurn];
                if (prop == null || !prop.Moved && Time.unscaledTime < prop.SentAt + 2f && prop.Hidden == prop.SentHidden)
                    continue;
                prop.MarkSent();
                states.Write((byte)Part.Prop);
                states.Write(prop.Id);
                states.Write((byte)prop.What);
                states.Write(prop.Hidden);
                Write(states, prop.transform.position);
                Write(states, prop.transform.rotation);
            }
        }

        #endregion

        #region Hearing from friends

        public static void Receive(int actor, VRRig rig, byte[] packet)
        {
            if (!Enabled || !Seeing || !ToyPlayer.Ready || packet == null || packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version)
                return;

            if (!friends.TryGetValue(actor, out Friend friend))
                friends[actor] = friend = new Friend { actor = actor, rig = rig, activeAt = -99f };
            friend.rig = rig;

            if (Time.unscaledTime > friend.countAt + 1f)
            {
                friend.countAt = Time.unscaledTime;
                friend.packets = friend.blasts = friend.moments = 0;
            }
            if (++friend.packets > MostPackets)
                return;

            using (MemoryStream stream = new MemoryStream(packet, 1, packet.Length - 1, false))
            using (BinaryReader reader = new BinaryReader(stream))
                while (stream.Position < stream.Length)
                    if (!Read(friend, (Part)reader.ReadByte(), reader))
                        return;
        }

        private static bool Read(Friend friend, Part part, BinaryReader reader)
        {
            if (part == Part.Hello)
            {
                friend.helloAt = Time.unscaledTime;
                friend.huntable = reader.ReadBoolean();
                return true;
            }

            friend.activeAt = Time.unscaledTime;
            switch (part)
            {
                case Part.Hunter:
                    ReadHunter(friend, reader);
                    return true;
                case Part.HunterGone:
                {
                    ushort id = reader.ReadUInt16();
                    bool died = reader.ReadBoolean();
                    if (friend.hunters.TryGetValue(id, out ToyHunter hunter) && hunter != null)
                    {
                        if (died)
                            hunter.Vanish();
                        ToyHunters.Remove(hunter);
                    }
                    friend.hunters.Remove(id);
                    return true;
                }
                case Part.Prop:
                    ReadProp(friend, reader);
                    return true;
                case Part.PropGone:
                {
                    ushort id = reader.ReadUInt16();
                    bool broke = reader.ReadBoolean();
                    if (friend.props.TryGetValue(id, out ToyProp prop) && prop != null)
                        prop.RemoveGuest(broke);
                    friend.props.Remove(id);
                    return true;
                }
                case Part.Held:
                    ReadHeld(friend, reader);
                    return true;
                case Part.Flying:
                    ReadFlying(friend, reader);
                    return true;
                case Part.Tank:
                    ReadTank(friend, reader);
                    return true;
                case Part.Fired:
                    ReadFired(reader);
                    return true;
                case Part.Shot:
                {
                    ushort id = reader.ReadUInt16();
                    ToyWeapon weapon = WeaponOf(reader.ReadByte());
                    Vector3 position = ReadPoint(reader);
                    Quaternion rotation = ReadRotation(reader);
                    Vector3 velocity = Vector3.ClampMagnitude(ReadSmall(reader), 90f);
                    float scale = ReadNumber(reader, 0.05f, 6f);
                    if (weapon?.shot == null || ToyShots.CountOf(friend.actor) >= MostShots)
                        return true;
                    World();
                    ToyShots.Launch(weapon, position, rotation, velocity, scale, friend.actor, id);
                    ToyWorld.Play(weapon.fire == ToyFire.Throw ? "swing" : weapon == ToyTank.Shell ? "shotgun" : weapon.sound, position, weapon.fire == ToyFire.Throw ? 0.4f : 0.8f, weapon == ToyTank.Shell ? 0.6f : weapon.pitch, share: null);
                    return true;
                }
                case Part.ShotEnded:
                {
                    ushort id = reader.ReadUInt16();
                    Vector3 position = ReadPoint(reader);
                    ToyEnd how = (ToyEnd)reader.ReadByte();
                    if (ToyWorld.Exists)
                        ToyShots.EndGuest(friend.actor, id, position, how);
                    return true;
                }
                case Part.Explosion:
                {
                    Vector3 position = ReadPoint(reader);
                    float radius = ReadNumber(reader, 0.5f, 22f);
                    bool big = reader.ReadBoolean();
                    if (++friend.blasts > MostBlasts || big && Time.unscaledTime < friend.bigBlastAt)
                        return true;
                    if (big)
                        friend.bigBlastAt = Time.unscaledTime + 1f;
                    World();
                    ToyWorld.Explode(position, radius, 0f, big, true);
                    return true;
                }
                case Part.Hit:
                    ReadHit(reader);
                    return true;
                case Part.Caught:
                    friend.prey?.KeepSafe(ToyHunters.SafeSeconds);
                    return true;
                case Part.Struck:
                {
                    bool clang = reader.ReadBoolean();
                    Vector3 point = ReadPoint(reader);
                    World();
                    ToyWorld.Play(clang ? "clang" : "thud", point, 0.7f, share: null);
                    ToyWorld.Sparks(point, Vector3.zero, new Color(1f, 0.95f, 0.8f), 6, 3f);
                    return true;
                }
                case Part.Anime:
                    ReadAnime(friend, reader);
                    return true;
                case Part.AnimeGone:
                {
                    ushort id = reader.ReadUInt16();
                    if (friend.anime.TryGetValue(id, out AnimeThing thing))
                        AnimeFx.Remove(ref thing);
                    friend.anime.Remove(id);
                    return true;
                }
                case Part.AnimeMoment:
                {
                    byte moment = reader.ReadByte();
                    Vector3 position = ReadPoint(reader);
                    Quaternion rotation = ReadRotation(reader);
                    float size = ReadNumber(reader, 0.05f, 14f);
                    if (!Enum.IsDefined(typeof(AnimeMoment), moment) || AnimeNet.Shows(friend.actor) || ++friend.moments > MostBlasts)
                        return true;
                    World();
                    AnimeFx.Play((AnimeMoment)moment, position, rotation, size, true);
                    return true;
                }
                default:
                    return false;
            }
        }

        private static void ReadAnime(Friend friend, BinaryReader reader)
        {
            ushort id = reader.ReadUInt16();
            byte kind = reader.ReadByte();
            Vector3 position = ReadPoint(reader);
            Quaternion rotation = ReadRotation(reader);
            float size = ReadNumber(reader, 0f, 60f);
            if (!Enum.IsDefined(typeof(AnimeKind), kind))
                return;
            if ((AnimeKind)kind != AnimeKind.Rubber)
                size = Mathf.Min(size, 6f);
            if (AnimeNet.Shows(friend.actor))
            {
                if (friend.anime.TryGetValue(id, out AnimeThing twin))
                    AnimeFx.Remove(ref twin);
                friend.anime.Remove(id);
                return;
            }

            if (!friend.anime.TryGetValue(id, out AnimeThing thing) || !thing.Alive)
            {
                if (friend.anime.Count >= MostAnime)
                    return;
                World();
                friend.anime[id] = thing = AnimeFx.Spawn((AnimeKind)kind, position, rotation, size, true);
            }
            thing.SeenAt = Time.unscaledTime;
            thing.Set(position, rotation, size);
        }

        private static void ReadHunter(Friend friend, BinaryReader reader)
        {
            ushort id = reader.ReadUInt16();
            byte kind = reader.ReadByte();
            int name = reader.ReadInt32();
            byte size = reader.ReadByte(), pose = reader.ReadByte();
            Vector3 position = ReadPoint(reader), velocity = Vector3.ClampMagnitude(ReadSmall(reader), 30f);
            float facing = ReadNumber(reader, 0f, 360f);

            if (!friend.hunters.TryGetValue(id, out ToyHunter hunter) || hunter == null)
            {
                bool monster = Enum.IsDefined(typeof(ToyMonsterKind), (int)kind);
                if (!monster && kind != ToyNextbot.GuestKind || friend.hunters.Count >= MostHunters)
                    return;
                World();
                hunter = monster ? (ToyHunter)ToyMonster.SpawnGuest((ToyMonsterKind)kind, size) : ToyNextbot.SpawnGuest(name);
                hunter.Owner = friend.actor;
                hunter.Id = id;
                ToyHunters.AddGuest(hunter);
                friend.hunters[id] = hunter;
            }
            hunter.Receive(position, velocity, facing, pose);
        }

        private static void ReadProp(Friend friend, BinaryReader reader)
        {
            ushort id = reader.ReadUInt16();
            byte kind = reader.ReadByte();
            bool hidden = reader.ReadBoolean();
            Vector3 position = ReadPoint(reader);
            Quaternion rotation = ReadRotation(reader);

            if (!friend.props.TryGetValue(id, out ToyProp prop) || prop == null)
            {
                if (!Enum.IsDefined(typeof(ToyProp.Kind), (int)kind) || friend.props.Count >= MostProps)
                    return;
                World();
                prop = ToyProp.Spawn((ToyProp.Kind)kind, position, rotation, friend.actor);
                prop.Id = id;
                friend.props[id] = prop;
            }
            prop.Receive(position, rotation, hidden);
        }

        private static void ReadHeld(Friend friend, BinaryReader reader)
        {
            int slot = reader.ReadByte();
            byte code = reader.ReadByte();
            bool on = reader.ReadBoolean();
            Vector3 position = Vector3.ClampMagnitude(ReadSmall(reader), 1.5f);
            Quaternion rotation = ReadRotation(reader);
            if (slot >= friend.held.Length || (slot == 2) != (code == Lamp) || slot != 2 && code >= ToyArsenal.All.Length)
                return;

            HeldToy held = friend.held[slot];
            if (held == null || held.model == null || held.code != code)
            {
                held?.Remove();
                World();
                friend.held[slot] = held = new HeldToy { code = code, position = position, rotation = rotation };
                if (code == Lamp)
                {
                    held.model = ToyFlashlight.Model();
                    held.lamp = new ToyLamp(held.model.transform, new Vector3(0f, 0f, 0.12f));
                }
                else
                    ToyHolder.MakeModel(ToyArsenal.All[code], out held.model, out held.spinner, out held.loop);
                held.model.TryGetComponent(out held.bow);
                held.model.transform.SetParent(HandOf(friend.rig, slot), false);
                held.model.transform.localPosition = position;
                held.model.transform.localRotation = rotation;
            }
            held.on = on;
            held.position = position;
            held.rotation = rotation;
            held.seenAt = Time.unscaledTime;
        }

        private static void ReadFlying(Friend friend, BinaryReader reader)
        {
            int slot = reader.ReadByte();
            byte code = reader.ReadByte();
            Vector3 position = ReadPoint(reader);
            Quaternion rotation = ReadRotation(reader);
            if (slot >= friend.flying.Length || code >= ToyArsenal.All.Length || ToyArsenal.All[code].fire != ToyFire.Return)
                return;
            HeldToy flying = friend.flying[slot];
            if (flying == null || flying.model == null || flying.code != code)
            {
                flying?.Remove();
                World();
                friend.flying[slot] = flying = new HeldToy { code = code };
                ToyHolder.MakeModel(ToyArsenal.All[code], out flying.model, out flying.spinner, out flying.loop);
                flying.model.transform.SetPositionAndRotation(position, rotation);
                flying.model.transform.localScale = Vector3.one * Mathf.Clamp(friend.rig.scaleFactor, 0.05f, 6f);
            }
            flying.on = ToyArsenal.All[code].comesBack;
            flying.position = position;
            flying.rotation = rotation;
            flying.seenAt = Time.unscaledTime;
        }

        private static void ReadTank(Friend friend, BinaryReader reader)
        {
            Vector3 position = ReadPoint(reader);
            Quaternion rotation = ReadRotation(reader);
            float turretTurn = ReadNumber(reader, 0f, 360f), barrelTurn = ReadNumber(reader, -40f, 9f);
            bool driving = reader.ReadBoolean();

            FriendTank tank = friend.tank;
            if (tank == null || tank.hull == null)
            {
                World();
                friend.tank = tank = new FriendTank();
                ToyTank.MakeModel(out tank.hull, out tank.turret, out tank.barrel);
                tank.hull.transform.SetPositionAndRotation(position, rotation);
                tank.engine = ToyWorld.Speaker("Engine", tank.hull.transform);
                ToyKit.Loop(tank.engine, "engine", false);
                tank.position = position;
                tank.seenAt = Time.unscaledTime;
            }
            tank.speed = Mathf.Lerp(tank.speed, Vector3.Distance(position, tank.position) / Mathf.Max(Time.unscaledTime - tank.seenAt, 0.05f), 0.4f);
            tank.position = position;
            tank.rotation = rotation;
            tank.turretTurn = turretTurn;
            tank.barrelTurn = barrelTurn;
            tank.seenAt = Time.unscaledTime;
            if (driving && !tank.engine.isPlaying)
                tank.engine.Play();
            else if (!driving)
                tank.engine.Stop();
        }

        private static void ReadFired(BinaryReader reader)
        {
            byte code = reader.ReadByte(), flags = reader.ReadByte();
            Vector3 from = ReadPoint(reader), to = ReadPoint(reader);
            bool tank = code == TankGun, first = (flags & 1) != 0;
            ToyWeapon weapon = tank ? null : WeaponOf(code);
            if (weapon == null && !tank || (to - from).sqrMagnitude > 100000f)
                return;

            World();
            ShowFired(weapon, first, (flags & 2) != 0, from, to);
        }

        /// <summary>The look and sound of someone else's shot. No weapon is the gun of a tank.</summary>
        public static void ShowFired(ToyWeapon weapon, bool first, bool marks, Vector3 from, Vector3 to)
        {
            bool tank = weapon == null;
            ToyFire fire = tank ? ToyFire.Bullet : weapon.fire;
            Color color = tank ? new Color(1f, 0.8f, 0.4f) : weapon.color;
            if (first && fire != ToyFire.Beam)
            {
                ToyWorld.Play(tank ? "smg" : weapon.sound, from, fire == ToyFire.Arc ? 0.45f : 0.7f, tank ? 0.8f : weapon.pitch, share: null);
                ToyWorld.Puff(from, Vector3.zero, Color.Lerp(color, Color.white, 0.5f), 0.2f, 0.05f);
            }

            switch (fire)
            {
                case ToyFire.Beam:
                    ToyWorld.Trace(from, to, color, 0.022f, 0.14f);
                    ToyWorld.Trace(from, to, Color.white, 0.008f, 0.14f);
                    break;
                case ToyFire.Rail:
                    ToyWorld.Trace(from, to, color, 0.06f, 0.4f);
                    ToyWorld.Trace(from, to, Color.white, 0.02f, 0.25f);
                    break;
                case ToyFire.Arc:
                    ToyWorld.Bolt(from, to, color, 0.018f, 0.1f);
                    break;
                default:
                    ToyWorld.Trace(from, to, new Color(color.r, color.g, color.b, 0.8f), tank ? 0.012f : 0.008f, 0.07f);
                    break;
            }

            Vector3 way = (to - from).normalized;
            if (!marks || !Physics.Raycast(to - way * 0.15f, way, out RaycastHit hit, 0.3f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return;
            ToyWorld.Mark(hit.point, hit.normal, fire == ToyFire.Rail ? 0.2f : 0.07f);
            ToyWorld.Sparks(hit.point, hit.normal, new Color(1f, 0.8f, 0.45f), 4, 2.5f, 0.014f, 0.3f);
        }

        private static void ReadHit(BinaryReader reader)
        {
            int owner = reader.ReadInt32();
            bool prop = reader.ReadBoolean();
            ushort id = reader.ReadUInt16();
            ToyHit hit = new ToyHit { point = ReadPoint(reader), push = Vector3.ClampMagnitude(ReadSmall(reader), 25f), damage = ReadNumber(reader, 0f, 2000f) };
            byte flags = reader.ReadByte();
            hit.blast = (flags & 1) != 0;
            hit.melee = (flags & 2) != 0;
            if (owner != PhotonNetwork.LocalPlayer.ActorNumber || !ToyWorld.Exists)
                return;

            IToyTarget target = null;
            if (prop)
            {
                foreach (ToyProp one in ToyProp.Own)
                    if (one != null && one.Id == id)
                        target = one;
            }
            else
                foreach (ToyHunter one in ToyHunters.All)
                    if (one.Id == id)
                        target = one;
            HitMarks.Skip = true;
            try { target?.Hit(hit); }
            finally { HitMarks.Skip = false; }
        }

        private static ToyWeapon WeaponOf(byte code) => code == TankShell ? ToyTank.Shell : code >= ToyBow.FirstCode && code < ToyBow.FirstCode + ToyBow.Arrows.Length ? ToyBow.Arrows[code - ToyBow.FirstCode] : code < ToyArsenal.All.Length ? ToyArsenal.All[code] : null;

        #endregion

        #region Keeping up

        private static void World()
        {
            ToyWorld.Use(User);
            if (worldUsed)
                return;
            worldUsed = true;
            ToyHolder.Warm();
        }

        public static void Update()
        {
            bool on = Enabled && ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom && ToyPlayer.Ready;
            string now = on ? PhotonNetwork.CurrentRoom.Name : null;
            if (now != room)
            {
                room = now;
                Clear();
            }
            if (!on)
                return;

            if (Time.unscaledTime > targetsAt)
            {
                targetsAt = Time.unscaledTime + 1f;
                targets = Friends.GetAllNetworkActorNumbers();
            }

            if (friends.Count > 0 && !Seeing)
            {
                foreach (Friend friend in friends.Values)
                    Leave(friend);
                friends.Clear();
                DropWorld();
            }

            if (friends.Count > 0)
            {
                if (Time.unscaledTime > tidyAt)
                {
                    tidyAt = Time.unscaledTime + 0.25f;
                    Tidy();
                }
                foreach (Friend friend in friends.Values)
                    Animate(friend);
            }

            if (!Sharing)
            {
                Empty();
                hits.Clear();
                return;
            }
            if (Time.unscaledTime < sendAt)
                return;
            sendAt = Time.unscaledTime + SendInterval;
            Send();
        }

        private static void Animate(Friend friend)
        {
            float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
            foreach (HeldToy held in friend.held)
            {
                if (held == null || held.model == null)
                    continue;
                Transform model = held.model.transform;
                float parent = Mathf.Max(0.001f, model.parent.lossyScale.x);
                model.localScale = Vector3.one * (Mathf.Clamp(friend.rig.scaleFactor, 0.05f, 6f) / parent);
                model.localPosition = Vector3.Lerp(model.localPosition, held.position, blend);
                model.localRotation = Quaternion.Slerp(model.localRotation, held.rotation, blend);
                if (held.spinner != null && held.on)
                    held.spinner.transform.Rotate(0f, 0f, 1400f * Time.deltaTime);
                if (held.loop != null)
                {
                    held.loop.volume = 0.35f * ToyWorld.Volume;
                    if (held.on && !held.loop.isPlaying)
                        held.loop.Play();
                    else if (!held.on && held.loop.isPlaying)
                        held.loop.Stop();
                }
                if (held.bow != null)
                    held.bow.Guess(held.on, Time.deltaTime);
                if (held.lamp == null)
                    continue;
                if (held.lamp.On != held.on)
                    held.lamp.On = held.on;
                held.lamp.Update();
            }

            foreach (HeldToy flying in friend.flying)
            {
                if (flying == null || flying.model == null)
                    continue;
                Transform model = flying.model.transform;
                model.position = Vector3.Lerp(model.position, flying.position, blend);
                // It spins too fast to follow, so a boomerang spins on its own here
                model.rotation = flying.on ? model.rotation * Quaternion.Euler(0f, 1300f * Time.deltaTime, 0f) : Quaternion.Slerp(model.rotation, flying.rotation, blend);
            }

            FriendTank tank = friend.tank;
            if (tank == null || tank.hull == null)
                return;
            Transform hull = tank.hull.transform;
            bool far = Vector3.Distance(hull.position, tank.position) > 6f;
            hull.SetPositionAndRotation(far ? tank.position : Vector3.Lerp(hull.position, tank.position, blend), Quaternion.Slerp(hull.rotation, tank.rotation, blend));
            tank.turret.transform.localRotation = Quaternion.Slerp(tank.turret.transform.localRotation, Quaternion.Euler(0f, tank.turretTurn, 0f), blend);
            tank.barrel.transform.localRotation = Quaternion.Slerp(tank.barrel.transform.localRotation, Quaternion.Euler(tank.barrelTurn, 0f, 0f), blend);
            tank.engine.volume = 0.5f * ToyWorld.Volume;
            tank.engine.pitch = 0.9f + Mathf.Clamp01(tank.speed / 7f) * 0.8f;
        }

        // Anything a friend stops talking about goes away on its own
        private static void Tidy()
        {
            leaving.Clear();
            bool busy = ExplosionFx.Busy;
            foreach (Friend friend in friends.Values)
            {
                NetPlayer player = friend.rig != null && friend.rig.gameObject.activeInHierarchy ? Players.GetPlayerFromVRRig(friend.rig) : null;
                if (player == null || player.ActorNumber != friend.actor || !Friends.IsPlayerFriend(player))
                {
                    leaving.Add(friend.actor);
                    continue;
                }

                bool hunted = friend.huntable && Time.unscaledTime < friend.helloAt + 10f;
                if (hunted && friend.prey == null)
                    ToyPrey.All.Add(friend.prey = new ToyPrey(friend.rig));
                else if (!hunted && friend.prey != null)
                    DropPrey(friend);

                old.Clear();
                foreach (KeyValuePair<ushort, ToyHunter> pair in friend.hunters)
                    if (pair.Value == null || Time.unscaledTime > pair.Value.SeenAt + 2f)
                        old.Add(pair.Key);
                foreach (ushort id in old)
                {
                    if (friend.hunters[id] != null)
                        ToyHunters.Remove(friend.hunters[id]);
                    friend.hunters.Remove(id);
                }

                old.Clear();
                foreach (KeyValuePair<ushort, ToyProp> pair in friend.props)
                    if (pair.Value == null || Time.unscaledTime > pair.Value.SeenAt + 7f)
                        old.Add(pair.Key);
                foreach (ushort id in old)
                {
                    if (friend.props[id] != null)
                        friend.props[id].RemoveGuest(false);
                    friend.props.Remove(id);
                }

                for (int i = 0; i < friend.held.Length; i++)
                    if (friend.held[i] != null && Time.unscaledTime > friend.held[i].seenAt + 0.5f)
                    {
                        friend.held[i].Remove();
                        friend.held[i] = null;
                    }

                for (int i = 0; i < friend.flying.Length; i++)
                    if (friend.flying[i] != null && Time.unscaledTime > friend.flying[i].seenAt + 0.5f)
                    {
                        friend.flying[i].Remove();
                        friend.flying[i] = null;
                    }

                old.Clear();
                foreach (KeyValuePair<ushort, AnimeThing> pair in friend.anime)
                    if (!pair.Value.Alive || Time.unscaledTime > pair.Value.SeenAt + 1f)
                        old.Add(pair.Key);
                foreach (ushort id in old)
                {
                    AnimeThing thing = friend.anime[id];
                    AnimeFx.Remove(ref thing);
                    friend.anime.Remove(id);
                }

                if (friend.tank != null && Time.unscaledTime > friend.tank.seenAt + 1.5f)
                    DropTank(friend);

                busy |= Time.unscaledTime < friend.activeAt + 8f || ToyShots.CountOf(friend.actor) > 0;
            }

            foreach (int actor in leaving)
            {
                Leave(friends[actor]);
                friends.Remove(actor);
            }
            if (!busy)
                DropWorld();
        }

        private static void DropPrey(Friend friend)
        {
            ToyPrey.All.Remove(friend.prey);
            friend.prey = null;
        }

        private static void DropTank(Friend friend)
        {
            if (friend.tank?.hull != null)
                Object.Destroy(friend.tank.hull);
            friend.tank = null;
        }

        private static void Leave(Friend friend)
        {
            DropPrey(friend);
            DropTank(friend);
            foreach (ToyHunter hunter in friend.hunters.Values)
                if (hunter != null)
                    ToyHunters.Remove(hunter);
            foreach (ToyProp prop in friend.props.Values)
                if (prop != null)
                    prop.RemoveGuest(false);
            for (int i = 0; i < friend.held.Length; i++)
            {
                friend.held[i]?.Remove();
                friend.held[i] = null;
            }
            for (int i = 0; i < friend.flying.Length; i++)
            {
                friend.flying[i]?.Remove();
                friend.flying[i] = null;
            }
            foreach (AnimeThing one in friend.anime.Values)
            {
                AnimeThing thing = one;
                AnimeFx.Remove(ref thing);
            }
            friend.anime.Clear();
            ToyShots.RemoveFrom(friend.actor);
        }

        private static void DropWorld()
        {
            if (!worldUsed)
                return;
            worldUsed = false;
            ToyWorld.Drop(User);
        }

        private static void Clear()
        {
            targets = Array.Empty<int>();
            targetsAt = 0f;
            foreach (Friend friend in friends.Values)
                Leave(friend);
            friends.Clear();
            hits.Clear();
            Empty();
            DropWorld();
        }

        #endregion

        #region Packing

        internal static void Write(BinaryWriter writer, Vector3 point)
        {
            writer.Write(point.x);
            writer.Write(point.y);
            writer.Write(point.z);
        }

        internal static void Write(BinaryWriter writer, Quaternion rotation)
        {
            writer.Write((short)(rotation.x * 32767f));
            writer.Write((short)(rotation.y * 32767f));
            writer.Write((short)(rotation.z * 32767f));
            writer.Write((short)(rotation.w * 32767f));
        }

        internal static void Small(BinaryWriter writer, float number) => writer.Write(Mathf.FloatToHalf(number));

        internal static void SmallVector(BinaryWriter writer, Vector3 way)
        {
            Small(writer, way.x);
            Small(writer, way.y);
            Small(writer, way.z);
        }

        internal static Vector3 ReadPoint(BinaryReader reader) =>
            Checked(new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));

        internal static Vector3 ReadSmall(BinaryReader reader) =>
            Checked(new Vector3(Mathf.HalfToFloat(reader.ReadUInt16()), Mathf.HalfToFloat(reader.ReadUInt16()), Mathf.HalfToFloat(reader.ReadUInt16())));

        internal static Vector3 Checked(Vector3 value) =>
            Good(value.x) && Good(value.y) && Good(value.z) ? value : throw new System.IO.InvalidDataException("Bad position in a toy packet");

        internal static bool Good(float number) => number > -100000f && number < 100000f;

        internal static float ReadNumber(BinaryReader reader, float least, float most)
        {
            float number = Mathf.HalfToFloat(reader.ReadUInt16());
            return Good(number) ? Mathf.Clamp(number, least, most) : least;
        }

        internal static Quaternion ReadRotation(BinaryReader reader)
        {
            Quaternion rotation = new Quaternion(reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f);
            return Quaternion.Dot(rotation, rotation) < 0.5f ? Quaternion.identity : rotation.normalized;
        }

        #endregion
    }
}
