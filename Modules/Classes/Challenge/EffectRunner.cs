/*
 * ii's Stupid Menu  Modules/Classes/Challenge/EffectRunner.cs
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

using iiMenu.Modules.Classes.Stream;
using System;
using System.Collections.Generic;
using iiMenu.Core;

namespace iiMenu.Modules.Classes.Challenge
{
    /// <summary>Something harmless that can be turned on for a while and leaves everything as it was.</summary>
    public sealed class Effect
    {
        /// <summary>How long after an effect ended the next one that touches the same things has to wait, because objects are destroyed at the end of the frame.</summary>
        private const float Settle = 0.25f;

        public string name;
        /// <summary>The mod it borrows, or null when it has its own code below.</summary>
        public string module;
        /// <summary>Only one effect of a group runs at a time.</summary>
        public string group;
        /// <summary>Mods it can not run next to, because both would change and put back the same thing.</summary>
        public string[] clashes = Array.Empty<string>();
        public bool moves, off;
        /// <summary>Scales how strong it is, for the effects that have a strength.</summary>
        public float normal = 1f, amount = 1f;
        public Func<bool> allowed;
        public Action begin, tick, end;

        internal readonly List<(string owner, float until)> holders = new List<(string, float)>();
        internal float endedAt = float.NegativeInfinity;

        private string key;
        /// <summary>The name as viewers type it, without spaces and capitals.</summary>
        public string Key => key ??= ChatVotes.Plain(name);

        public bool Running => holders.Count > 0;

        /// <summary>The seconds that are left, or 0 when it has no end.</summary>
        public float Left(float now)
        {
            float last = 0f;
            foreach ((string _, float until) in holders)
                last = Math.Max(last, until);
            return float.IsPositiveInfinity(last) ? 0f : Math.Max(0f, last - now);
        }

        public bool HeldBy(string owner)
        {
            foreach ((string holder, float _) in holders)
                if (holder == owner) return true;
            return false;
        }

        private bool ClashesWith(Effect other) =>
            other == this || group != null && group == other.group || other.module != null && Array.IndexOf(clashes, other.module) >= 0 || module != null && Array.IndexOf(other.clashes, module) >= 0;

        private bool ClashIsOn()
        {
            foreach (string clash in clashes)
                if (Manager.GetIndex(clash) is Module { enabled: true, borrowed: false }) return true;
            return false;
        }

        private bool Allowed => !off && allowed?.Invoke() != false && !ClashIsOn();

        /// <summary>If it could start now. False when it runs, when you have the same mod on yourself, or when something else uses the same things.</summary>
        public bool Ready(IEnumerable<Effect> all, float now)
        {
            foreach (Effect other in all)
                if (ClashesWith(other) && (other.Running || now - other.endedAt < Settle)) return false;
            return Allowed && (module == null || Manager.GetIndex(module) is Module { enabled: false });
        }

        /// <summary>If it still runs and may go on.</summary>
        internal bool Fits => Allowed && Alive;
        // Turning the mod off or on by hand makes it yours again
        internal bool Alive => module == null || Manager.GetIndex(module)?.borrowed == true;

        internal bool Begin()
        {
            try
            {
                if (module == null)
                {
                    begin?.Invoke();
                    return true;
                }

                Module borrowed = Manager.GetIndex(module);
                borrowed.enabled = true;
                borrowed.borrowed = true;
                borrowed.enableMethod?.Invoke();
                return Alive;
            }
            catch (Exception e)
            {
                Logs.LogError($"The effect {name} did not start: {e.Message}");
                End();
                return false;
            }
        }

        internal void End()
        {
            try
            {
                if (module == null)
                {
                    end?.Invoke();
                    return;
                }

                if (!Alive) return;
                Module borrowed = Manager.GetIndex(module);
                borrowed.enabled = false;
                borrowed.disableMethod?.Invoke();
            }
            catch (Exception e) { Logs.LogError($"The effect {name} did not end well: {e.Message}"); }
        }
    }

    /// <summary>Starts and ends effects. More than one mod can hold the same effect, and it ends when the last one lets go.</summary>
    public sealed class EffectRunner
    {
        private const float CheckTime = 0.5f;

        public readonly Effect[] all;
        /// <summary>Goes up whenever an effect starts or ends.</summary>
        public int Version { get; private set; }
        private float nextCheck;

        public EffectRunner(Effect[] all) => this.all = all;

        /// <summary>Starts an effect, or holds on to it when it already runs. Returns false when it can not run now.</summary>
        public bool Start(Effect effect, string owner, float now, float seconds = float.PositiveInfinity)
        {
            if (effect.Running)
                effect.holders.RemoveAll(holder => holder.owner == owner);
            else if (!effect.Ready(all, now) || !effect.Begin())
                return false;

            effect.holders.Add((owner, now + seconds));
            Version++;
            return true;
        }

        public void Stop(Effect effect, string owner, float now)
        {
            if (effect.holders.RemoveAll(holder => holder.owner == owner) > 0)
                Released(effect, now);
        }

        public void StopAll(string owner, float now)
        {
            foreach (Effect effect in all)
                Stop(effect, owner, now);
        }

        public void StopEverything(float now)
        {
            foreach (Effect effect in all)
                if (effect.Running) Drop(effect, now);
        }

        private void Drop(Effect effect, float now)
        {
            effect.holders.Clear();
            Released(effect, now);
        }

        private void Released(Effect effect, float now)
        {
            Version++;
            if (effect.Running) return;
            effect.End();
            effect.endedAt = now;
        }

        public void Tick(float now)
        {
            bool check = now >= nextCheck;
            if (check) nextCheck = now + CheckTime;

            foreach (Effect effect in all)
            {
                if (!effect.Running) continue;
                if (check && !effect.Fits)
                {
                    Drop(effect, now);
                    continue;
                }

                for (int i = effect.holders.Count - 1; i >= 0; i--)
                    if (now >= effect.holders[i].until)
                    {
                        effect.holders.RemoveAt(i);
                        Released(effect, now);
                    }
                if (!effect.Running || effect.tick == null) continue;

                try { effect.tick(); }
                catch (Exception e)
                {
                    Logs.LogError($"The effect {effect.name} broke: {e.Message}");
                    Drop(effect, now);
                }
            }
        }
    }

    /// <summary>Multiplies a value that the game or another mod may also set, and can put it back.</summary>
    public struct Scaled
    {
        private float normal, written;
        private bool on;

        public float Times(float current, float factor)
        {
            if (!on || current != written) normal = current;
            on = true;
            return written = normal * factor;
        }

        public float Back(float current)
        {
            bool mine = on && current == written;
            on = false;
            return mine ? normal : current;
        }
    }
}
