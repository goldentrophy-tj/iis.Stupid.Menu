/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniMode.cs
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

using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames
{
    public sealed class MiniOption
    {
        public readonly string name;
        public readonly string[] values;
        public readonly int start;

        public MiniOption(string name, int start, params string[] values)
        {
            this.name = name;
            this.start = start;
            this.values = values;
        }
    }

    /// <summary>Something that walks around and is run by the host, like a zombie.</summary>
    public sealed class MiniMob
    {
        public ushort id;
        /// <summary>A ToyMonsterKind.</summary>
        public byte kind;
        public Vector3 at, way;
        /// <summary>Degrees.</summary>
        public float facing, health, attackAt;
        public Vector3 goal;
        public float thinkAt, seenAt;
    }

    /// <summary>
    /// The rules of one minigame. The host runs Begin, Tick and the other host parts, and everyone runs Follow and the look parts.
    /// All points are measured from the middle of the arena. Nothing in here may use the game or Unity objects, so it can be tested without them.
    /// Anything the look parts or the next host need, and that is not on the players, belongs in Write and Read.
    /// </summary>
    public abstract class MiniMode
    {
        public MiniMatch Match;
        protected MiniArena Arena => Match.Arena;

        #region What it is
        public abstract string Name { get; }
        /// <summary>One or two short sentences for the lobby and the countdown.</summary>
        public abstract string Rules { get; }
        public virtual MiniOption[] Options => none;
        private static readonly MiniOption[] none = new MiniOption[0];
        /// <summary>How many it needs, with bots.</summary>
        public virtual int Least => 1;
        public virtual bool Bots => true;
        /// <summary>Can be played on the map you are on.</summary>
        public virtual bool OnMap => false;
        /// <summary>How many places to look for on the map, at least.</summary>
        public virtual int MapSpots => 4;
        /// <summary>Everyone stays where they are and keeps their mods. There is no arena.</summary>
        public virtual bool Stays => false;
        /// <summary>Someone who gets ready during a round drops right in.</summary>
        public virtual bool JoinsLate => false;
        /// <summary>Seconds until TimeUp.</summary>
        public virtual float Length => 300f;
        /// <summary>Chosen value of one of Options.</summary>
        protected int Option(int index) => Match.ModeOption(index);
        #endregion

        /// <summary>Everyone builds this from the same random numbers. Only use the numbers given here.</summary>
        public abstract MiniArena Build(System.Random random, int players);

        #region Host
        /// <summary>Everyone is at a spawn with 100 health and no weapon.</summary>
        public virtual void Begin() { }
        /// <summary>Only while the round is being played.</summary>
        public virtual void Tick(float delta) { }
        /// <summary>A hit that passed every check. By default it takes health, and Killed follows at zero.</summary>
        public virtual void Hurt(MiniPlayer target, MiniPlayer from, float damage) => Match.Damage(target, from, damage);
        /// <summary>Call Match.Out or Match.Down here. from is null for the zone, a mob and the like.</summary>
        public virtual void Killed(MiniPlayer target, MiniPlayer from) => Match.Out(target, from);
        /// <summary>Fell off the arena or walked away from it.</summary>
        public virtual void Fell(MiniPlayer player) => Match.Out(player);
        public virtual void Gone(MiniPlayer player) { }
        /// <summary>Came back after Match.Down, or dropped in late.</summary>
        public virtual void Spawned(MiniPlayer player) { }
        public virtual bool CanHit(MiniPlayer target, MiniPlayer from) => target.team == 0 || target.team != from.team;
        public virtual void TimeUp() => Match.EndRound(Match.Best());
        /// <summary>A weapon of someone hit a mob.</summary>
        public virtual void HitMob(MiniMob mob, MiniPlayer from, float damage) { }
        /// <summary>Someone pressed grip at a pickup, and is close enough to it.</summary>
        public virtual void Took(MiniPlayer player, int pickup) { }
        /// <summary>Another host left and this one goes on from what Read got.</summary>
        public virtual void TakeOver() { }
        #endregion

        #region Everyone
        /// <summary>Every frame for everyone, for what can be worked out from Match.Clock.</summary>
        public virtual void Follow(float delta) { }
        public virtual void Write(BinaryWriter writer) { }
        /// <summary>Check every range. Throw InvalidDataException when something can not be right.</summary>
        public virtual void Read(BinaryReader reader) { }
        /// <summary>What the host sent only to you with Match.Tell.</summary>
        public virtual void Told(BinaryReader reader) { }
        /// <summary>What a player sent to you as the host with Match.Ask.</summary>
        public virtual void Asked(MiniPlayer from, BinaryReader reader) { }
        /// <summary>What another player sent to everyone with Match.Share.</summary>
        public virtual void Shared(MiniPlayer from, BinaryReader reader) { }
        /// <summary>You pressed the primary button.</summary>
        public virtual void Pressed() { }
        #endregion

        #region Looks
        public virtual bool TileShown(int tile) => true;
        public virtual Color32 TileColor(int tile) => Arena.tiles[tile].color;
        public virtual bool PickupShown(int pickup) => true;
        /// <summary>The height of the lava, or NaN for none.</summary>
        public virtual float Lava => float.NaN;
        /// <summary>A round wall of light. False for none.</summary>
        public virtual bool Zone(out Vector3 middle, out float radius)
        {
            middle = default;
            radius = 0f;
            return false;
        }
        /// <summary>Can not move for now. The countdown does this by itself.</summary>
        public virtual bool Held(MiniPlayer player) => false;
        /// <summary>Sees nothing for now.</summary>
        public virtual bool Blind(MiniPlayer player) => false;
        /// <summary>A mark above the head that everyone in the round sees. False for none.</summary>
        public virtual bool Mark(MiniPlayer player, out Color32 color)
        {
            color = default;
            return false;
        }
        /// <summary>One short line at the top of your view. me is null for someone who only watches.</summary>
        public virtual string Status(MiniPlayer me) => "";
        /// <summary>What the big text in the middle says right now, or null.</summary>
        public virtual string Shout(MiniPlayer me) => null;
        /// <summary>What a note of this mode says. Codes start at MiniMatch.OwnNotes.</summary>
        public virtual string Note(byte code, string a, string b, int number) => null;
        /// <summary>The sound of a note of this mode, one of the sounds of ToyKit, or null.</summary>
        public virtual string NoteSound(byte code) => null;
        /// <summary>How the points of a player are written on the scoreboard.</summary>
        public virtual string Points(MiniPlayer player) => player.points.ToString();
        /// <summary>Who won, for a mode with teams, or null for the name of the winner.</summary>
        public virtual string Result => null;
        #endregion

        public readonly List<MiniMob> Mobs = new List<MiniMob>();
        /// <summary>Follow fills it on every machine.</summary>
        public readonly List<MiniProp> Props = new List<MiniProp>();
    }
}
