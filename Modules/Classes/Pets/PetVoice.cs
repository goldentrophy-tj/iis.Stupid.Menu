/*
 * ii's Stupid Menu  Modules/Classes/Pets/PetVoice.cs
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
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Anime = iiMenu.Modules.Categories.Anime;
using MenuAssets = iiMenu.Libraries.Core.Assets;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Pets
{
    /// <summary>The voice of one pet. It works out from how the pet moves when it is picked up, falls or sleeps, so pets of friends sound the same without sending more.</summary>
    public sealed class PetVoice
    {
        private const string FolderName = "Pet Sounds";
        private const int HappyTakes = 3;
        private static readonly string[] moments = { "happy", "pickup", "fall", "sleep", "idle" };
        private static readonly AnimeKind[] unvoiced =
        {
            AnimeKind.Blocky, AnimeKind.Gary, AnimeKind.Pikachu, AnimeKind.Pichu, AnimeKind.Dedenne, AnimeKind.Emolga, AnimeKind.Eevee, AnimeKind.Sylveon, AnimeKind.Vulpix, AnimeKind.Riolu,
            AnimeKind.Cubone, AnimeKind.Squirtle, AnimeKind.Cubchoo, AnimeKind.Jigglypuff, AnimeKind.Minccino, AnimeKind.Buneary, AnimeKind.Poipole, AnimeKind.Mimikyu
        };
        // How many recordings there are of each pet: happy, pickup, fall and sleep
        private static readonly Dictionary<AnimeKind, string> recorded = new Dictionary<AnimeKind, string>
        {
            [AnimeKind.Akamaru] = "4220", [AnimeKind.Appa] = "3230", [AnimeKind.Bixie] = "4001", [AnimeKind.Buneary] = "3110", [AnimeKind.Chomusuke] = "2000", [AnimeKind.Chopper] = "3220",
            [AnimeKind.Cubchoo] = "4200", [AnimeKind.Cubone] = "4210", [AnimeKind.Dedenne] = "6210", [AnimeKind.Eevee] = "6332", [AnimeKind.Ein] = "3100", [AnimeKind.Emolga] = "5211",
            [AnimeKind.Garfield] = "5322", [AnimeKind.Gary] = "6331", [AnimeKind.Happy] = "1000", [AnimeKind.Jake] = "6330", [AnimeKind.Jigglypuff] = "5321", [AnimeKind.Jiji] = "1100",
            [AnimeKind.Kirara] = "3120", [AnimeKind.Luna] = "4210", [AnimeKind.Mimikyu] = "5221", [AnimeKind.Minccino] = "3100", [AnimeKind.Perry] = "3100", [AnimeKind.Pichu] = "5332",
            [AnimeKind.Pikachu] = "6330", [AnimeKind.Pochita] = "3210", [AnimeKind.Poipole] = "6330", [AnimeKind.Ranga] = "3110", [AnimeKind.Riolu] = "4211", [AnimeKind.RyoOhki] = "2320",
            [AnimeKind.Sprigatito] = "6310", [AnimeKind.Squirtle] = "6230", [AnimeKind.Sylveon] = "6320", [AnimeKind.Tianlu] = "4310", [AnimeKind.Totoro] = "3212", [AnimeKind.Vulpix] = "4130"
        };
        public static bool Enabled = true;

        private readonly AnimeKind kind;
        private readonly Transform holder;
        private readonly string share;
        private readonly Dictionary<string, string[]> local = new Dictionary<string, string[]>();
        private Vector3 last;
        private float rest, falls, idleAt, sleepAt;
        private int take;
        private bool ready, held;

        public PetVoice(AnimeKind kind, Transform holder, bool guest)
        {
            this.kind = kind;
            this.holder = holder;
            share = AnimeFx.Share(guest);
            last = holder.position;
            idleAt = Time.time + Random.Range(40f, 90f);
        }

        private bool Speaks => Enabled && kind != AnimeKind.Wheatley && kind != AnimeKind.SpaceCore;
        private bool BuiltIn => !unvoiced.Contains(kind);
        private bool PurrsToo => kind == AnimeKind.Luna || kind == AnimeKind.Jiji || kind == AnimeKind.Kirara || kind == AnimeKind.Chomusuke;
        private string Sound(string moment) => "pet" + kind.ToString().ToLowerInvariant() + moment;
        // The first takes are in the Toys folder, where older versions of the menu look for them
        private string ServerSound(string moment, int index) => BuiltIn && index < (moment == "happy" ? HappyTakes : moment == "idle" ? 0 : 1)
            ? $"Audio/Mods/Toys/{Sound(moment)}{(index == 0 ? "" : (index + 1).ToString())}.ogg"
            : $"Audio/Mods/Pets/{kind.ToString().ToLowerInvariant()}/{moment}{index + 1}.ogg";

        private static void Fetch(string file, Action<AudioClip> loaded)
        {
            if (file.StartsWith($"{FolderName}/"))
                MenuAssets.LoadSoundFromFile(file, loaded);
            else
                MenuAssets.LoadServerSound(file, loaded);
        }

        // Sounds in Pet Sounds/<pet>/ that start with the name of a moment play in place of the ones of the menu
        private void Load()
        {
            ready = true;
            string folder = $"{FolderName}/{Categories.Anime.PetName(kind)}", path = $"{PluginInfo.BaseDirectory}/{folder}";
            string[] files = Directory.Exists(path) ? Directory.GetFiles(path).Select(Path.GetFileName).Where(file => new[] { ".ogg", ".wav", ".mp3" }.Contains(Path.GetExtension(file).ToLowerInvariant())).ToArray() : new string[0];
            recorded.TryGetValue(kind, out string counts);
            foreach (string moment in moments)
            {
                local[moment] = files.Where(file => file.StartsWith(moment, StringComparison.OrdinalIgnoreCase)).Select(file => $"{folder}/{file}").ToArray();
                int index = Array.IndexOf(moments, moment);
                if (local[moment].Length == 0 && counts != null && index < counts.Length)
                    local[moment] = Enumerable.Range(0, counts[index] - '0').Select(i => ServerSound(moment, i)).ToArray();
                foreach (string file in local[moment])
                    Fetch(file, _ => { });
                if (BuiltIn && moment != "idle" && local[moment].Length == 0)
                    for (int i = 1; i <= (moment == "happy" ? HappyTakes : 1); i++)
                        ToyKit.Warm(Sound(moment) + (i == 1 ? "" : i.ToString()));
            }
        }

        private bool Say(string moment, float volume)
        {
            if (!ready)
                Load();
            if (moment == "idle" && local[moment].Length == 0)
                moment = "happy";
            string[] files = local[moment];
            int takes = files.Length > 0 ? files.Length : !BuiltIn ? 0 : moment == "happy" ? HappyTakes : 1;
            if (takes == 0)
                return false;
            take = (take + Random.Range(1, Mathf.Max(2, takes))) % takes;
            volume *= AnimeFx.PetVolume;
            float pitch = Random.Range(0.96f, 1.04f);
            if (files.Length > 0)
                Fetch(files[take], own =>
                {
                    if (own != null)
                        ToyWorld.PlayOn(holder, own, volume, pitch, share);
                });
            else
            {
                AudioClip clip = ToyKit.Sound(Sound(moment) + (take == 0 ? "" : (take + 1).ToString()));
                if (clip == null)
                    return false;
                ToyWorld.PlayOn(holder, clip, volume, pitch, share);
            }
            return true;
        }

        /// <summary>Its happy sound, for petting and eating. True when that takes the place of the purr.</summary>
        public bool Cheer()
        {
            rest = Mathf.Min(rest, 3f);
            return Speaks && (ToyWorld.Talking(holder) || Say("happy", 0.6f)) && !PurrsToo;
        }

        public void Tick(float delta, float size, AnimePet pet)
        {
            bool rides = pet.Perch != 0;
            if (rides)
                last = holder.position;
            Vector3 way = (holder.position - last) / Mathf.Max(delta, 0.001f);
            last = holder.position;
            if (!Speaks)
                return;
            if (!ready)
                Load();

            // Held pets are tipped back, the same way their pose knows it
            float tipped = rides ? 0f : holder.forward.y;
            if (!held && tipped > 0.45f)
                Say("pickup", 0.6f);
            held = tipped > (held ? 0.3f : 0.45f);

            // Faster than 30 is a teleport
            bool drops = !held && way.y < -2.5f && way.magnitude < 30f;
            float before = falls;
            falls = drops ? falls + delta : 0f;
            if (before < 0.15f && falls >= 0.15f)
                Say("fall", 0.6f);

            rest = held || way.magnitude > 0.15f * Mathf.Max(size, 0.1f) ? 0f : rest + delta;
            bool sleeps = pet.Naps && (rides ? pet.Asleep : rest > 27f);
            if (Time.time < (sleeps ? sleepAt : idleAt))
                return;
            if (sleeps)
                sleepAt = Time.time + Random.Range(9f, 14f);
            idleAt = Time.time + Random.Range(40f, 90f);
            if (!held && !drops && !ToyWorld.Talking(holder))
                Say(sleeps ? "sleep" : "idle", 0.3f);
        }
    }
}
