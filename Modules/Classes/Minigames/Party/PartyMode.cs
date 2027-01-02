/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/PartyMode.cs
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
using System.Linq;
using System.Text;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    /// <summary>A game where players do more than move, and where some know things the others do not.</summary>
    public abstract class PartyMode : MiniMode
    {
        private const byte Ask = 0;

        private readonly HashSet<int> told = new HashSet<int>();
        private readonly Dictionary<int, float> asked = new Dictionary<int, float>();
        private float missingFor;

        public override bool CanHit(MiniPlayer target, MiniPlayer from) => false;
        public override void Fell(MiniPlayer player) => Match.Put(player, Match.SpawnOf(player.number));

        protected MiniPlayer Me => Match.Mine;
        protected IEnumerable<MiniPlayer> In => Match.Roster.Where(player => player.In);

        #region Secrets
        /// <summary>The host sends this player what only he may know. Happens once after each Renew.</summary>
        protected virtual void TellSecret(MiniPlayer player) { }
        /// <summary>You do not have what you should have been told.</summary>
        protected virtual bool Missing => false;
        /// <summary>The first byte a mode uses for its own acts is 1.</summary>
        protected virtual void Did(MiniPlayer from, byte what, BinaryReader reader) { }

        protected void Renew() => told.Clear();

        protected void TellSecrets()
        {
            foreach (MiniPlayer player in Match.Roster.ToArray())
                if (player.playing && !player.Bot && told.Add(player.actor))
                    TellSecret(player);
        }

        internal void Acted(MiniPlayer from, BinaryReader reader)
        {
            byte what = reader.ReadByte();
            if (what != Ask)
            {
                Did(from, what, reader);
                return;
            }
            if (asked.TryGetValue(from.actor, out float last) && Match.world.Now < last + 1f)
                return;
            asked[from.actor] = Match.world.Now;
            Asked(from);
        }

        /// <summary>This player has just come in or missed something, so he is told everything again.</summary>
        protected virtual void Asked(MiniPlayer player) => told.Remove(player.actor);

        public override void Follow(float delta)
        {
            missingFor = Match.Phase == MiniPhase.Playing && Match.Mine?.playing == true && Missing ? missingFor + delta : 0f;
            if (missingFor < 1.5f)
                return;
            missingFor = 0f;
            Match.Act(writer => writer.Write(Ask));
        }

        public override void Spawned(MiniPlayer player) => Asked(player);
        public override void Gone(MiniPlayer player) => told.Remove(player.actor);
        #endregion

        /// <summary>Everyone who shares the most points, so a tie has more than one winner.</summary>
        protected MiniPlayer[] Top()
        {
            MiniPlayer[] playing = Match.Roster.Where(player => player.playing).ToArray();
            int most = playing.Length == 0 ? 0 : playing.Max(player => player.points);
            return most <= 0 ? new MiniPlayer[0] : playing.Where(player => player.points == most).ToArray();
        }

        public override void TimeUp() => Match.EndRound(Top());

        /// <summary>At most 255 bytes, and never throws anything but what Check does.</summary>
        protected static void WriteText(BinaryWriter writer, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            writer.Write((byte)System.Math.Min(bytes.Length, 255));
            writer.Write(bytes, 0, System.Math.Min(bytes.Length, 255));
        }

        protected static string ReadText(BinaryReader reader)
        {
            int length = reader.ReadByte();
            byte[] bytes = reader.ReadBytes(length);
            MiniMatch.Check(bytes.Length == length);
            return Encoding.UTF8.GetString(bytes);
        }

        protected T Pick<T>(IList<T> list) => list[Match.Random.Next(list.Count)];
    }
}
