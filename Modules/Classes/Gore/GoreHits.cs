/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreHits.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * Ported from MonkeRip, Copyright (C) 2026 itsreallyhex, GPL-3.0
 * https://github.com/itsreallyhex/MonkeRip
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
using UnityEngine;
using iiMenu.Core;

namespace iiMenu.Modules.Classes.Gore
{
    public sealed class Hits
    {
        public static Hits Instance;

        readonly Vector3[] lastDrawn = new Vector3[2], lastReal = new Vector3[2], drawnV = new Vector3[2], realV = new Vector3[2], swing = new Vector3[2];
        readonly float[] heldPeak = new float[2], heldPeakAt = new float[2], freePeak = new float[2], freePeakAt = new float[2], swingPeak = new float[2], swingPeakAt = new float[2];
        readonly float[] lastPunch = { -10f, -10f }, lastSlam = { -10f, -10f }, freeSince = new float[2];
        readonly bool[] wasFist = new bool[2];
        bool primed;

        public Hits() { Instance = this; }

        public void Tick(VRRig mine, float now, float dt, bool[] gripping, bool[] holding, int?[] heldActor, Vector3[] real)
        {
            if (mine == null || dt <= 0f) return;
            float k = ArmUtilities.Scale(mine);
            Vector3 body = ToyPlayer.Ready ? References.Player.RigidbodyVelocity : Vector3.zero;
            for (int h = 0; h < 2; h++)
            {
                Vector3 drawn = ArmUtilities.Hand(mine, h == 0);
                if (primed) { drawnV[h] = (drawn - lastDrawn[h]) / dt; realV[h] = (real[h] - lastReal[h]) / dt; }
                lastDrawn[h] = drawn;
                lastReal[h] = real[h];
            }
            if (!primed) { primed = true; return; }

            for (int h = 0; h < 2; h++)
            {
                int o = 1 - h;
                bool fist = gripping[h] && wasFist[h] && !holding[h];
                wasFist[h] = gripping[h];
                if (holding[h]) freeSince[h] = now;

                float rel = Blows.Speed(drawnV[h] - drawnV[o], realV[h] - realV[o]);
                heldPeak[h] = Blows.Peak(heldPeak[h], heldPeakAt[h], rel, now, out heldPeakAt[h]);
                Vector3 own = (drawnV[h] - body).sqrMagnitude >= (realV[h] - body).sqrMagnitude ? drawnV[h] - body : realV[h] - body;
                freePeak[h] = Blows.Peak(freePeak[h], freePeakAt[h], own.magnitude, now, out freePeakAt[h]);
                if (freePeakAt[h] == now) swing[h] = own;
                swingPeak[h] = Blows.Peak(swingPeak[h], swingPeakAt[h], Blows.Speed(drawnV[h], realV[h]), now, out swingPeakAt[h]);

                if (now - lastPunch[h] < Tuning.PunchGap) continue;
                int? victim = holding[o] ? heldActor[o] : null;
                ArmUtilities.Hit hit;
                if (fist && victim != null && Dummies.Is(victim.Value) && heldPeak[h] >= Tuning.PunchSpeed * k
                    && Touches(victim.Value, lastDrawn[h], lastReal[h], k, out hit))
                {
                    Punched(h, victim.Value, hit, drawnV[h] - drawnV[o], heldPeak[h]);
                    continue;
                }
                if (!fist || now - freeSince[h] < Tuning.FreeHandSeconds || freePeak[h] < Tuning.FreePunchSpeed * k) continue;
                foreach (int actor in Dummies.Actors)
                {
                    if (actor == victim || !Touches(actor, lastDrawn[h], lastReal[h], k, out hit)) continue;
                    Knocked(h, actor, hit, swing[h], freePeak[h], mine, k);
                    break;
                }
            }
        }

        static bool Touches(int actor, Vector3 drawn, Vector3 real, float k, out ArmUtilities.Hit hit)
        {
            hit = default(ArmUtilities.Hit);
            VRRig rig = ArmUtilities.RigOf(actor);
            if (rig == null) return false;
            byte flags = Dummies.FlagsOf(actor);
            ArmUtilities.Hit a, b;
            bool ha = ArmUtilities.Nearest(drawn, rig, flags, out a), hb = ArmUtilities.Nearest(real, rig, flags, out b);
            if (!ha && !hb) return false;
            hit = !hb || (ha && a.Distance <= b.Distance) ? a : b;
            return hit.Distance < Tuning.PunchReach * k;
        }

        void Punched(int h, int actor, ArmUtilities.Hit hit, Vector3 v, float speed)
        {
            lastPunch[h] = Time.time;
            heldPeak[h] = 0f;
            Vector3 dir = v.sqrMagnitude > 1e-6f ? v.normalized : (hit.Point - lastDrawn[h]).normalized;
            VRRig rig = ArmUtilities.RigOf(actor);
            Wounds.Hit(hit.Bone, hit.Point, -dir, Wounds.SizeOf(hit.Part), actor, hit.Part, rig.mainSkin.gameObject.layer);
            Blood.Burst(hit.Point, -dir, Mathf.Clamp(speed / (Tuning.PunchSpeed * 2f), 0.5f, 1.5f), ArmUtilities.Scale(rig));
            Stains.Hit(rig, hit.Point, Tuning.WoundStain * ArmUtilities.Scale(rig), 0.7f);
            Dummies.Push(actor, hit.Point, dir * (speed * Tuning.PunchImpulse));
            Feel.Punched(h == 0, hit.Point);
        }

        void Knocked(int h, int actor, ArmUtilities.Hit hit, Vector3 swingV, float speed, VRRig mine, float k)
        {
            lastPunch[h] = Time.time;
            freePeak[h] = 0f;
            Vector3 v = Dummies.Knock(actor, swingV, hit.Point - mine.transform.position, k);
            Feel.Knocked(h == 0, hit.Point);
        }

        public void Bumped(Impact who, Collision c)
        {
            VRRig mine = ArmUtilities.LocalRig;
            if (mine == null || c.contactCount == 0) return;
            float k = ArmUtilities.Scale(mine), now = Time.time;
            ContactPoint p = c.GetContact(0);
            float into = Mathf.Abs(Vector3.Dot(c.relativeVelocity, p.normal));
            Land(who, p.point, into / k, now);
            if (who.Piece == null)
            {
                if (into > Tuning.PoseLooseSpeed * k) Dummies.Loosen(who.Actor);
                Smash(who, p, into, c);
            }
            for (int h = 0; h < 2; h++)
            {
                bool left = h == 0;
                Rigidbody held = HandHold.Body(left);
                Impact mark = held != null ? held.GetComponent<Impact>() : null;
                if (mark == null || !mark.Same(who) || HandHold.HeldFor(left) < Tuning.SlamAfter || now - lastSlam[h] < Tuning.PunchGap) continue;
                if (swingPeak[h] < Tuning.SlamSpeed * k || swingPeak[h] > Tuning.SlamMaxSpeed * k) continue;
                if (into < Tuning.SlamSpeed * k || into > Tuning.SlamMaxSpeed * k) continue;
                lastSlam[h] = now;
                if (who.Piece != null)
                {
                    Wounds.Hit(who.transform, p.point, p.normal, Tuning.WoundTorso, 0, Part.Body, who.gameObject.layer);
                }
                else
                {
                    VRRig rig = ArmUtilities.RigOf(who.Actor);
                    ArmUtilities.Hit hit;
                    if (rig != null && ArmUtilities.Nearest(p.point, rig, Dummies.FlagsOf(who.Actor), out hit))
                        Wounds.Hit(hit.Bone, hit.Point, p.normal, Wounds.SizeOf(hit.Part) * 1.5f, who.Actor, hit.Part, rig.mainSkin.gameObject.layer);
                }
                Feel.Slammed(p.point);
                Blood.Burst(p.point, p.normal, 1.3f, k);
                if (who.Piece != null) Stains.HitPiece(who.gameObject, p.point, Tuning.WoundStain * 1.5f * k, 0.8f);
                else Stains.Hit(ArmUtilities.RigOf(who.Actor), p.point, Tuning.WoundStain * 1.5f * k, 0.8f);
                return;
            }
        }

        sealed class Run { public int Heard; public float Last = -10f; }
        readonly Dictionary<object, Run> runs = new Dictionary<object, Run>();

        void Land(Impact who, Vector3 at, float into, float now)
        {
            object owner = who.Piece != null ? (object)who.Piece : who.Actor;
            Run run;
            if (!runs.TryGetValue(owner, out run)) runs[owner] = run = new Run();
            if (now - run.Last < Tuning.LandGap) return;
            if (now - run.Last > Tuning.LandRun) run.Heard = 0;
            float volume = Blows.LandVolume(into, run.Heard);
            if (volume <= 0f) return;
            run.Heard++;
            run.Last = now;
            Feel.Landed(at, volume);
        }

        static readonly Dictionary<int, float> lastSmash = new Dictionary<int, float>();

        static void Smash(Impact who, ContactPoint p, float into, Collision c)
        {
            VRRig rig = ArmUtilities.RigOf(who.Actor);
            float last;
            if (Rip.Instance == null || rig == null || c.rigidbody != null || !Dummies.Settled(who.Actor)) return;
            if (lastSmash.TryGetValue(who.Actor, out last) && Time.time - last < Tuning.ImpactGap) return;
            float speed = Blows.Landing(into, Dummies.VelocityOf(who.Actor), p.normal);
            Part? off = Blows.Breaks(who.Part, speed, ArmUtilities.Scale(rig));
            if (off == null || !BodyState.CanLose(Dummies.FlagsOf(who.Actor), off.Value))
            {
                return;
            }
            lastSmash[who.Actor] = Time.time;
            Rip.Instance.TearOff(who.Actor, off.Value, p.point, p.normal);
        }
    }

    public sealed class Impact : MonoBehaviour
    {
        public int Actor;
        public Part Part;
        public PieceLife Piece;

        public bool Same(Impact other) => other != null && (Piece != null ? Piece == other.Piece : other.Piece == null && Actor == other.Actor);

        void OnCollisionEnter(Collision c)
        {
            Impact other = c.rigidbody != null ? c.rigidbody.GetComponent<Impact>() : null;
            if (other != null && other.Same(this)) return;
            try { if (Hits.Instance != null) Hits.Instance.Bumped(this, c); }
            catch (System.Exception e) { Logs.LogError($"Gore impact: {e.Message}"); }
        }
    }

    public static class Blows
    {
        public static float Speed(Vector3 drawn, Vector3 real) => Mathf.Max(drawn.magnitude, real.magnitude);

        public static float Peak(float peak, float peakAt, float speed, float now, out float newPeakAt)
        {
            newPeakAt = peakAt;
            if (now - peakAt > Tuning.PunchPeakSeconds) peak = 0f;
            if (speed >= peak) { peak = speed; newPeakAt = now; }
            return peak;
        }

        public static Vector3 Knock(Vector3 swing, Vector3 own, Vector3 away, bool down, float scale)
        {
            Vector3 flat = Vector3.ProjectOnPlane(swing, Vector3.up);
            if (flat.magnitude < 0.5f * swing.magnitude) flat = Vector3.ProjectOnPlane(away, Vector3.up);
            if (flat.sqrMagnitude < 1e-8f) flat = Vector3.forward;
            float hard = Mathf.InverseLerp(Tuning.FreePunchSpeed, Tuning.FreePunchSpeed * 3f, swing.magnitude / scale);
            Vector3 v = flat.normalized * (Mathf.Lerp(Tuning.PushMin, Tuning.PushMax, hard) * scale) + Vector3.ProjectOnPlane(own, Vector3.up);
            v = Vector3.ClampMagnitude(v, Tuning.PushCap * scale);
            if (down) v *= 0.5f;
            return v + Vector3.up * (Tuning.PushUp * scale);
        }

        public static Part? Breaks(Part hit, float speed, float scale)
        {
            if (speed >= Tuning.ImpactSplit * scale) return Part.Body;
            if (speed >= Tuning.ImpactTear * scale && hit != Part.Body) return hit;
            return null;
        }

        public static float Landing(float into, Vector3 bodyVelocity, Vector3 normal) => Mathf.Min(into, Mathf.Abs(Vector3.Dot(bodyVelocity, normal)));

        public static float LandVolume(float into, int heard)
        {
            if (into < Tuning.LandQuiet || heard >= Tuning.LandMax) return 0f;
            float v = Mathf.Lerp(Tuning.LandMin, 1f, Mathf.InverseLerp(Tuning.LandQuiet, Tuning.LandFull, into));
            return heard > 0 ? v * 0.5f : v;
        }

        public static bool Joins(float distance, float radius) => distance < Tuning.WoundNear * radius;

        public static float Grow(float radius, float first) => Mathf.Min(radius * Tuning.WoundGrow, first * Tuning.WoundMaxGrow);
    }

    public static class Feel
    {
        public static void Grabbed(bool left, Vector3 at)
        {
            References.Tagger.StartVibration(left, Tuning.GrabTick, Tuning.TickLength);
            GoreSounds.Play(GoreSounds.Kind.Grab, at, 0.7f, 0.94f, 1.08f);
        }

        public static void PickedUp(bool left, Vector3 at)
        {
            References.Tagger.StartVibration(left, Tuning.GrabTick, Tuning.TickLength);
            GoreSounds.Play(GoreSounds.Kind.Grab, at, 0.55f, 0.94f, 1.08f);
        }

        public static void PutDown(bool left, Vector3 at)
        {
            References.Tagger.StartVibration(left, Tuning.ReleaseTick, Tuning.TickLength);
            GoreSounds.Play(GoreSounds.Kind.Grab, at, 0.5f, 0.85f, 0.95f);
        }

        public static void PullStarted(bool left, bool middle) =>
            References.Tagger.StartVibration(left, middle ? Tuning.MiddleTick : Tuning.PullTick, middle ? Tuning.MiddleTickLength : Tuning.PullTickLength);

        public static void Strain(bool left, float amount)
        {
            var input = ControllerInputPoller.instance;
            if (input == null || amount < Tuning.StrainBuzzFrom) return;
            var device = left ? input.leftControllerDevice : input.rightControllerDevice;
            device.SendHapticImpulse(0u, Mathf.Clamp01(amount * amount * Tuning.StrainBuzz), Time.deltaTime * 2f);
        }

        public static void Torn(Vector3 at, Part part, bool pulled)
        {
            if (part == Part.Body || part == Part.Head)
            {
                GoreSounds.Play(GoreSounds.Kind.Tear, at, 1f, 0.62f, 0.72f, true);
                GoreSounds.Play(GoreSounds.Kind.Tear, at, 0.9f, 0.85f, 1f, true);
                GoreSounds.Play(GoreSounds.Kind.Tear, at, 0.8f, 0.8f, 0.9f, true);
                GoreSounds.Play(GoreSounds.Kind.Splatter, at, 1f, 0.9f, 1.05f, true);
                return;
            }
            GoreSounds.Play(GoreSounds.Kind.Tear, at, 1f, 0.9f, 1.08f, true);
            if (pulled) GoreSounds.Play(GoreSounds.Kind.Snap, at, 0.75f, 1.15f, 1.35f, true);
        }

        public static void Punched(bool left, Vector3 at)
        {
            References.Tagger.StartVibration(left, Tuning.PunchPulse, Tuning.PunchPulseLength);
            References.Tagger.StartVibration(!left, Tuning.PunchHoldPulse, Tuning.PunchHoldLength);
            Hit(at, 0.9f);
        }

        public static void Knocked(bool left, Vector3 at)
        {
            References.Tagger.StartVibration(left, Tuning.PunchPulse, Tuning.PunchPulseLength);
            Hit(at, 0.8f);
        }

        public static void Slammed(Vector3 at)
        {
            References.Tagger.StartVibration(true, Tuning.SlamPulse, Tuning.SlamPulseLength);
            References.Tagger.StartVibration(false, Tuning.SlamPulse, Tuning.SlamPulseLength);
            Hit(at, 1f);
            GoreSounds.Play(GoreSounds.Kind.Thud, at, 1f, 0.7f, 0.8f, true);
        }

        static void Hit(Vector3 at, float volume)
        {
            GoreSounds.Play(GoreSounds.Kind.Punch, at, volume, 0.93f, 1.07f, true);
            GoreSounds.Play(GoreSounds.Kind.Splat, at, volume * 0.5f, 0.93f, 1.07f, true);
        }

        public static void Landed(Vector3 at, float volume) => GoreSounds.Play(GoreSounds.Kind.Thud, at, volume, 0.9f, 1.1f);

        public static void TearPulse(bool left) => References.Tagger.StartVibration(left, Tuning.TearPulse, Tuning.TearPulseLength);

        public static void Released(bool left) => References.Tagger.StartVibration(left, Tuning.ReleaseTick, Tuning.TickLength);
    }

    public static class GoreSounds
    {
        public enum Kind { Grab, Tear, Snap, Splatter, Punch, Thud, Gush, Splat, Drip }

        const int Voices = 24;
        const float SameWindow = 0.08f, SameDistance = 2f;

        sealed class Recent { public Kind Kind; public Vector3 At; public float Time; }

        static readonly Dictionary<Kind, List<AudioClip>> clips = new Dictionary<Kind, List<AudioClip>>();
        static readonly Dictionary<Kind, int> lastVariant = new Dictionary<Kind, int>();
        static readonly List<Recent> recent = new List<Recent>();
        static AudioSource[] voices;
        static GameObject holder;
        static int nextVoice;

        public static void Play(Kind kind, Vector3 at, float volume, float pitchLow, float pitchHigh, bool layer = false)
        {
            if (!Ready()) return;
            List<AudioClip> set;
            if (!clips.TryGetValue(kind, out set) || set.Count == 0) return;
            float now = Time.time;
            recent.RemoveAll(r => now - r.Time > SameWindow);
            if (!layer)
            {
                int near = 0;
                foreach (var r in recent) if (r.Kind == kind && (r.At - at).sqrMagnitude < SameDistance * SameDistance) near++;
                if (near >= 2) return;
            }
            recent.Add(new Recent { Kind = kind, At = at, Time = now });

            int last, v = Random.Range(0, set.Count);
            if (set.Count > 1 && lastVariant.TryGetValue(kind, out last) && v == last) v = (v + 1 + Random.Range(0, set.Count - 1)) % set.Count;
            lastVariant[kind] = v;

            AudioSource s = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            s.Stop();
            s.transform.position = at;
            s.clip = set[v];
            s.volume = Mathf.Clamp01(volume * Mathf.Pow(10f, Random.Range(-1.5f, 1.5f) / 20f));
            s.pitch = Random.Range(pitchLow, pitchHigh);
            s.Play();
        }

        public static void Warm() => Ready();

        static bool Ready()
        {
            if (voices != null && holder != null) return true;
            holder = new GameObject("iiMenu_Gore sounds");
            Object.DontDestroyOnLoad(holder);
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("voice");
                go.transform.SetParent(holder.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 1f;
                s.maxDistance = 25f;
                s.dopplerLevel = 0f;
                voices[i] = s;
            }
            if (clips.Count == 0) Load();
            return true;
        }

        static readonly string[] files =
        {
            "grab-1", "grab-2", "grab-3", "grab-4", "grab-5", "tear-1", "tear-2", "tear-3", "tear-4", "tear-5", "tear-6", "tear-7", "tear-8", "tear-9",
            "snap-1", "snap-2", "snap-3", "snap-4", "snap-5", "snap-6", "splatter-1", "splatter-2", "gush-1", "gush-2", "splat-1", "splat-2",
            "drip-1", "drip-2", "drip-3", "drip-4"
        };

        static void Load()
        {
            foreach (string file in files)
            {
                System.Enum.TryParse(file[..file.IndexOf('-')], true, out Kind kind);
                iiMenu.Libraries.Core.Assets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Gore/Sounds/{file}.wav", $"Gore/{file}.wav", clip =>
                {
                    if (clip != null) Add(kind, clip);
                });
            }
            for (int seed = 3; seed <= 5; seed++) Add(Kind.Punch, Clip("punch" + seed, Synth.Punch(seed)));
            for (int seed = 6; seed <= 8; seed++) Add(Kind.Thud, Clip("thud" + seed, Synth.Thud(seed)));
        }

        static void Add(Kind kind, AudioClip clip)
        {
            List<AudioClip> set;
            if (!clips.TryGetValue(kind, out set)) clips[kind] = set = new List<AudioClip>();
            set.Add(clip);
        }

        static AudioClip Clip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create("iiMenu_Gore " + name, data.Length, 1, Synth.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static void Clear()
        {
            if (holder != null) Object.Destroy(holder);
            holder = null;
            voices = null;
        }
    }

    public static class Synth
    {
        public const int Rate = 44100;

        public static float[] Punch(int seed)
        {
            var rng = new System.Random(seed);
            int n = (int)(Rate * 0.18);
            var s = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float thud = (float)System.Math.Sin(2 * System.Math.PI * (70 - 25 * t / 0.18) * t) * (float)System.Math.Exp(-t * 22);
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += 0.5f * (noise - lp);
                lp2 += 0.08f * (noise - lp2);
                float smack = lp * (float)System.Math.Exp(-t * 90) + lp2 * 2f * (float)System.Math.Exp(-t * 30);
                s[i] = 0.9f * thud + 0.6f * smack;
            }
            return Normalize(s, 0.9f);
        }

        public static float[] Thud(int seed)
        {
            var rng = new System.Random(seed);
            int n = (int)(Rate * 0.16);
            var s = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float thump = (float)System.Math.Sin(2 * System.Math.PI * (58 - 20 * t / 0.16) * t) * (float)System.Math.Exp(-t * 30);
                lp += 0.06f * ((float)(rng.NextDouble() * 2 - 1) - lp);
                s[i] = thump + lp * 2.5f * (float)System.Math.Exp(-t * 40);
            }
            return Normalize(s, 0.9f);
        }

        static float[] Normalize(float[] s, float peak)
        {
            float max = 1e-6f;
            foreach (float v in s) max = System.Math.Max(max, System.Math.Abs(v));
            for (int i = 0; i < s.Length; i++) s[i] = s[i] / max * peak;
            int fade = System.Math.Min(s.Length, Rate / 200);
            for (int i = 0; i < fade; i++) s[s.Length - 1 - i] *= i / (float)fade;
            return s;
        }
    }
}
