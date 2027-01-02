/*
 * ii's Stupid Menu  Modules/Classes/Music/MusicFiles.cs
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
using iiMenu.Libraries.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using MenuAssets = iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Music
{
    public sealed class MusicTrack
    {
        public string path, name;
        public bool midi;
        public ulong hash;
    }

    /// <summary>A song that is loaded for as long as someone uses it.</summary>
    public sealed class MusicSong
    {
        public MusicTrack track;
        public AudioClip clip;
        public List<MidiNote> notes;
        public bool failed;
        internal int users;
    }

    /// <summary>The songs on this PC. Nothing of them is ever sent, others only get the hash of the one that plays.</summary>
    public static class MusicFiles
    {
        private const int Most = 2000, Piece = 65536;
        private const long Largest = 120L << 20;
        private static readonly string[] sounds = { ".mp3", ".ogg", ".wav", ".aif", ".aiff" }, scores = { ".mid", ".midi", ".mod", ".xm", ".it", ".mptm", ".s3m", ".med" };

        private static volatile List<MusicTrack> tracks = new List<MusicTrack>();
        private static Dictionary<ulong, string> library;
        private static readonly HashSet<ulong> asked = new HashSet<ulong>();
        private static readonly Dictionary<ulong, MusicSong> songs = new Dictionary<ulong, MusicSong>();
        private static bool scanning, again;
        private static int users;

        public static List<MusicTrack> Tracks => tracks;
        /// <summary>Goes up when the list changed.</summary>
        public static int Version { get; private set; }
        public static string Folder => $"{PluginInfo.BaseDirectory}/Music";
        private static string MidiFolder => $"{PluginInfo.BaseDirectory}/MIDI";

        public static void Use()
        {
            if (users++ == 0)
                Scan();
        }

        public static void Drop() => users--;

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            ToyPlayer.OpenFolder(Folder);
        }

        public static void Scan()
        {
            if (scanning)
            {
                again = true;
                return;
            }
            scanning = true;
            Coroutines.instance.StartCoroutine(Run());

            IEnumerator Run()
            {
                do
                {
                    again = false;
                    Directory.CreateDirectory(Folder);
                    Task<List<MusicTrack>> work = Task.Run(() => Find(tracks, new[] { Folder, MidiFolder, Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) }));
                    while (!work.IsCompleted)
                        yield return null;
                    if (work.IsFaulted)
                        Logs.LogError($"Could not read the music folders: {work.Exception?.InnerException?.Message}");
                    else
                        tracks = work.Result;
                    Version++;
                } while (again);
                scanning = false;
            }
        }

        private static List<MusicTrack> Find(List<MusicTrack> known, string[] folders)
        {
            List<MusicTrack> found = new List<MusicTrack>();
            HashSet<ulong> hashes = new HashSet<ulong>();
            Dictionary<string, MusicTrack> before = known.ToDictionary(track => track.path);
            foreach (string folder in folders)
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                    continue;
                foreach (string path in Files(folder))
                {
                    if (found.Count >= Most)
                        return Sorted(found);
                    string ending = Path.GetExtension(path).ToLowerInvariant();
                    bool midi = scores.Contains(ending);
                    if (!midi && !sounds.Contains(ending))
                        continue;
                    try
                    {
                        FileInfo file = new FileInfo(path);
                        if (file.Length == 0 || file.Length > Largest)
                            continue;
                        string full = file.FullName;
                        MusicTrack track = before.TryGetValue(full, out MusicTrack old) ? old : new MusicTrack { path = full, name = Path.GetFileNameWithoutExtension(path), midi = midi, hash = Hash(full) };
                        if (hashes.Add(track.hash))
                            found.Add(track);
                    }
                    catch (Exception e) { Logs.Debug(e); }
                }
            }
            return Sorted(found);
        }

        private static List<MusicTrack> Sorted(List<MusicTrack> found) => found.OrderBy(track => track.name, StringComparer.OrdinalIgnoreCase).ToList();

        // Folders that can't be opened are left out instead of ending the whole search
        private static IEnumerable<string> Files(string folder)
        {
            Stack<(string path, int depth)> left = new Stack<(string, int)>();
            left.Push((folder, 0));
            while (left.Count > 0)
            {
                (string path, int depth) = left.Pop();
                string[] files, folders;
                try
                {
                    files = Directory.GetFiles(path);
                    folders = depth < 6 ? Directory.GetDirectories(path) : new string[0];
                }
                catch (Exception e)
                {
                    Logs.Debug(e);
                    continue;
                }
                foreach (string file in files)
                    yield return file;
                foreach (string one in folders)
                    left.Push((one, depth + 1));
            }
        }

        /// <summary>Made from the length, the start and the end of a file, so a big folder is read in a moment.</summary>
        public static ulong Hash(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] piece = new byte[Piece];
                sha.TransformBlock(BitConverter.GetBytes(stream.Length), 0, 8, null, 0);
                sha.TransformBlock(piece, 0, Fill(stream, piece), null, 0);
                stream.Position = Math.Max(0, stream.Length - Piece);
                sha.TransformFinalBlock(piece, 0, Fill(stream, piece));
                return BitConverter.ToUInt64(sha.Hash, 0) | 1;
            }
        }

        private static int Fill(System.IO.Stream stream, byte[] piece)
        {
            int count = 0, read;
            while (count < piece.Length && (read = stream.Read(piece, count, piece.Length - count)) > 0)
                count += read;
            return count;
        }

        /// <summary>The song with this hash if you have it. One from our own MIDI library is downloaded from our server.</summary>
        public static MusicTrack ByHash(ulong hash)
        {
            foreach (MusicTrack track in tracks)
                if (track.hash == hash)
                    return track;
            if (hash != 0 && asked.Count < 50 && asked.Add(hash))
                Coroutines.instance.StartCoroutine(Fetch(hash));
            return null;
        }

        private static IEnumerator Fetch(ulong hash)
        {
            if (library == null)
            {
                const string list = "MIDI/MidiHashes.json";
                yield return MenuAssets.DownloadServerFile(list);
                try
                {
                    library = Libraries.Core.Files.FromJson<Dictionary<string, string>>(File.ReadAllText(MenuAssets.ServerFile(list))).ToDictionary(one => Convert.ToUInt64(one.Key, 16), one => one.Value);
                }
                catch (Exception e)
                {
                    Logs.Debug(e);
                    asked.Remove(hash);
                    yield break;
                }
            }
            if (!library.TryGetValue(hash, out string file) || MenuAssets.ServerFile("MIDI/" + file) == null)
                yield break;
            yield return MenuAssets.DownloadServerFile("MIDI/" + file);
            Scan();
        }

        #region Loading

        public static MusicSong Take(MusicTrack track)
        {
            if (!songs.TryGetValue(track.hash, out MusicSong song))
            {
                song = songs[track.hash] = new MusicSong { track = track };
                Coroutines.instance.StartCoroutine(track.midi ? LoadNotes(song) : LoadSound(song));
            }
            song.users++;
            return song;
        }

        public static void Return(MusicSong song)
        {
            if (song == null || --song.users > 0)
                return;
            songs.Remove(song.track.hash);
            if (song.clip != null)
                Object.Destroy(song.clip);
        }

        public static List<MidiNote> ReadNotes(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            List<MidiNote> notes = MidiFile.Parse(bytes);
            return notes.Count > 0 ? notes : TrackerFile.Parse(bytes);
        }

        private static IEnumerator LoadNotes(MusicSong song)
        {
            List<MidiNote> notes = null;
            Task<float[]> work = Task.Run(() =>
            {
                notes = ReadNotes(song.track.path);
                return notes.Count == 0 ? null : MusicSynth.Render(notes);
            });
            while (!work.IsCompleted)
                yield return null;
            if (work.IsFaulted || work.Result == null)
            {
                song.failed = true;
                yield break;
            }

            float[] samples = work.Result;
            AudioClip clip = AudioClip.Create("iiMenu_Song", samples.Length, 1, MusicSynth.Rate, false);
            float[] piece = new float[MusicSynth.Rate * 5];
            for (int at = 0; at < samples.Length && song.users > 0; at += piece.Length)
            {
                int count = Math.Min(piece.Length, samples.Length - at);
                if (count < piece.Length)
                    piece = new float[count];
                Array.Copy(samples, at, piece, 0, count);
                clip.SetData(piece, at);
                yield return null;
            }
            song.notes = notes;
            Done(song, clip);
        }

        private static IEnumerator LoadSound(MusicSong song)
        {
            string ending = Path.GetExtension(song.track.path).ToLowerInvariant(), address = new Uri(song.track.path).AbsoluteUri;
            AudioType type = ending == ".mp3" ? AudioType.MPEG : ending == ".ogg" ? AudioType.OGGVORBIS : ending == ".wav" ? AudioType.WAV : AudioType.AIFF;
            using (UnityWebRequest request = new UnityWebRequest(address, UnityWebRequest.kHttpVerbGET, new DownloadHandlerAudioClip(address, type) { compressed = true }, null))
            {
                yield return request.SendWebRequest();
                AudioClip clip = request.result == UnityWebRequest.Result.Success ? DownloadHandlerAudioClip.GetContent(request) : null;
                while (clip != null && clip.loadState == AudioDataLoadState.Loading)
                    yield return null;
                if (clip == null || clip.loadState == AudioDataLoadState.Failed || clip.length < 0.1f)
                {
                    song.failed = true;
                    if (clip != null)
                        Object.Destroy(clip);
                    yield break;
                }
                Done(song, clip);
            }
        }

        private static void Done(MusicSong song, AudioClip clip)
        {
            if (song.users > 0)
                song.clip = clip;
            else
                Object.Destroy(clip);
        }

        #endregion
    }
}
