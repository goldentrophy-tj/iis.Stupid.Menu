/*
 * ii's Stupid Menu  Modules/Classes/Anime/AnimeFx.cs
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

using iiMenu.Modules.Classes.Haptics;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Classes.Pets;
using iiMenu.Modules.Classes.Props;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Anime
{
    // Friends send these as numbers, so only add new ones at the end
    public enum AnimeKind : byte
    {
        AuraBlue, AuraBeast, AuraGod, AuraGodBlue, AuraFour,
        KameCharge, KameBeam, BlackCharge, BlackBeam, SpecialCharge, SpecialBeam,
        Blue, Red, Purple, PurpleShot, Void, Shrine, Mahito,
        Rasengan, Chidori, SpiritBomb, Rubber, Circles, Menacing, Water,
        Tianlu, Bixie, Gold, Staff, Chomusuke, Fish, Wheatley, Battery, SpaceCore,
        Blocky, Noob, Pichu, Pikachu, Cubone, Vulpix, Minccino, Emolga, Poipole, Squirtle, Cubchoo, Dedenne,
        Buneary, Sprigatito, Riolu, Mimikyu, Eevee, Jigglypuff, Garfield, Perry, Jake, Gary,
        Luna, Jiji, Happy, Kirara, Pochita, Akamaru, Appa, Totoro, Chopper, Ranga, RyoOhki, Ein,
        Note, Eyes, Sylveon,
        Ball, Dot
    }

    public enum AnimeMoment : byte { BlackFlash, Slash, Haki, DomainOpen, DomainClose, Vanish, Death, Burst, Love, Explosion, CoreHello, CoreFall, CoreLand, CoreLookUp, CoreNag, CoreFell, CoreTagged, CoreTag, CoreChased, CoreThrown }

    /// <summary>One effect that stays for a while. Yours are moved by a mod, and the ones of friends follow what they send.</summary>
    public sealed class AnimeThing
    {
        public readonly AnimeKind Kind;
        public readonly ushort Id;
        public readonly bool Guest;
        public float SeenAt;
        public AnimePet Pet { get; private set; }
        public PetVoice Voice { get; private set; }
        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.identity;
        public float Size { get; private set; } = 1f;

        private readonly GameObject holder;
        private Transform[] parts = Array.Empty<Transform>();
        private ExplosionFx.Tower tower;
        private ExplosionFx.Staff staff;
        private AnimeArt.Orb orb;
        private AnimeArt.Beam beam;
        private Transform ball;
        private Vector3 before;
        private float splashAt;
        private Vector3 wantPosition;
        private Quaternion wantRotation;
        private float wantSize, age, tick;
        private bool led;

        public AnimeThing(AnimeKind kind, Vector3 position, Quaternion rotation, float size, bool guest)
        {
            Kind = kind;
            Guest = guest;
            Id = ToyNet.NextId();
            holder = new GameObject("iiMenu_Anime" + kind);
            holder.transform.SetParent(ToyWorld.Root, false);
            wantPosition = position;
            wantRotation = rotation;
            wantSize = size;
            Apply(position, rotation, size);
            Build();
            Apply(position, rotation, size);
        }

        public bool Alive => holder != null;

        public void Set(Vector3 position, Quaternion rotation, float size)
        {
            if (Guest)
            {
                wantPosition = position;
                wantRotation = rotation;
                wantSize = size;
            }
            else
                Apply(position, rotation, size);
        }

        /// <summary>For the things of others that AnimeNet already moves smoothly.</summary>
        public void Lead(Vector3 position, Quaternion rotation, float size)
        {
            led = true;
            Apply(position, rotation, size);
        }

        public bool Shown
        {
            set => holder.SetActive(value);
        }

        private void Apply(Vector3 position, Quaternion rotation, float size)
        {
            Position = position;
            Rotation = rotation;
            Size = size;
            if (holder == null)
                return;
            holder.transform.SetPositionAndRotation(position, rotation);
            if (Kind == AnimeKind.Rubber)
            {
                if (parts.Length > 0)
                    parts[0].localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, size));
            }
            else
                holder.transform.localScale = Vector3.one * (Kind == AnimeKind.Circles ? ExplosionFx.Unpack(rotation) : Mathf.Max(0.001f, size));
        }

        private void Build()
        {
            switch (Kind)
            {
                case AnimeKind.Chidori:
                    Ball(AnimeArt.Lightning, 0.13f);
                    Loop("chidori", 0.8f);
                    return;
                case AnimeKind.Rasengan:
                    Ball(AnimeArt.Rasengan, 1.9f);
                    Loop("rasengan", 0.6f);
                    return;
                case AnimeKind.SpiritBomb:
                    Ball(AnimeArt.Spirit, 1.9f);
                    Loop("genki", 0.8f);
                    return;
                case AnimeKind.Blue:
                    Ball(AnimeArt.BlueBall, 1.5f);
                    break;
                case AnimeKind.Red:
                    Ball(AnimeArt.RedBall, 0.16f);
                    break;
                case AnimeKind.Purple:
                    Ball(AnimeArt.PurpleBall, 1.9f);
                    break;
                case AnimeKind.PurpleShot:
                    AddTrail(AnimeArt.Rgb(107, 12, 227, 0.7f), 1.5f, 0.5f);
                    AddTrail(AnimeArt.Rgb(240, 170, 255, 0.8f), 0.5f, 0.35f);
                    Ball(AnimeArt.PurpleBall, 1.9f);
                    break;
                case AnimeKind.BlackCharge:
                    Ball(AnimeArt.Rose, 0.27f);
                    break;
                case AnimeKind.SpecialCharge:
                    Ball(AnimeArt.Special, 0.17f);
                    break;
                case AnimeKind.BlackBeam:
                case AnimeKind.SpecialBeam:
                    beam = new AnimeArt.Beam(holder, Kind == AnimeKind.SpecialBeam);
                    break;
                case AnimeKind.Rubber:
                    parts = new[] { AnimeArt.RubberArm(holder) };
                    return;
                case AnimeKind.Circles:
                    tower = new ExplosionFx.Tower(holder.transform, share: AnimeFx.Share(Guest));
                    return;
                case AnimeKind.Staff:
                    staff = new ExplosionFx.Staff(holder.transform);
                    return;
                case AnimeKind.Menacing:
                    parts = new Transform[8];
                    for (int i = 0; i < parts.Length; i++)
                        parts[i] = ToyKit.Quad("Go", holder.transform, AnimeArt.Go).transform;
                    Loop("menace", 0.5f);
                    return;
                case AnimeKind.Water:
                    TrailRenderer ribbon = AddTrail(Color.white, 0.42f, 0.6f);
                    ribbon.sharedMaterial = AnimeArt.WaveBand;
                    ribbon.textureMode = LineTextureMode.Tile;
                    ribbon.textureScale = new Vector2(1.1f, 1f);
                    ribbon.widthCurve = new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.15f, 1f), new Keyframe(0.7f, 0.75f), new Keyframe(1f, 0f));
                    ribbon.widthMultiplier = 0.42f;
                    ribbon.numCornerVertices = 3;
                    parts = new Transform[4];
                    for (int i = 0; i < parts.Length; i++)
                    {
                        MeshRenderer foam = ToyKit.Quad("Foam", holder.transform, AnimeArt.FoamCurl);
                        foam.sortingOrder = i + 1;
                        parts[i] = foam.transform;
                    }
                    return;
                case AnimeKind.Tianlu:
                case AnimeKind.Bixie:
                case AnimeKind.Chomusuke:
                    Pet = new Pixiu(holder.transform, Kind == AnimeKind.Chomusuke ? 2 : Kind - AnimeKind.Tianlu);
                    return;
                case AnimeKind.Wheatley:
                case AnimeKind.SpaceCore:
                    Pet = new Wheatley(holder.transform, Kind == AnimeKind.SpaceCore, AnimeFx.Share(Guest));
                    return;
                case AnimeKind sculpted when AnimeFx.Sculpted.TryGetValue(sculpted, out Func<Transform, AnimePet> sculpt):
                    Pet = sculpt(holder.transform);
                    return;
                // Your own book is made by the mod, and you can't see your own eyes
                case AnimeKind.Note:
                    if (Guest)
                        Categories.Anime.MakeCover(holder.transform);
                    return;
                case AnimeKind.Eyes:
                    for (int i = 0; Guest && i < 2; i++)
                    {
                        Transform eye = ToyKit.Quad("Eye", holder.transform, AnimeArt.EyeGlow).transform;
                        eye.localPosition = new Vector3(i == 0 ? -0.045f : 0.045f, 0.03f, 0.15f);
                        eye.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        eye.localScale = new Vector3(0.09f, 0.07f, 1f);
                    }
                    return;
                case AnimeKind.Ball:
                case AnimeKind.Dot:
                    if (Guest)
                        (Kind == AnimeKind.Ball ? PetFetch.BallModel() : PetFetch.DotModel()).transform.SetParent(holder.transform, false);
                    return;
                case AnimeKind.Fish:
                    Color32 scales = ToyKit.Rgb(150, 178, 190), fin = ToyKit.Rgb(108, 138, 152);
                    new ToyMesh().Ball(new Vector3(0f, 0.025f, 0f), new Vector3(0.075f, 0.024f, 0.015f), scales).Ball(new Vector3(0f, 0.018f, 0f), new Vector3(0.066f, 0.017f, 0.0155f), ToyKit.Rgb(226, 234, 236))
                        .Tube(new Vector3(-0.06f, 0.025f, 0f), new Vector3(-0.1f, 0.05f, 0f), 0.006f, 0.011f, fin).Tube(new Vector3(-0.06f, 0.025f, 0f), new Vector3(-0.1f, 0.002f, 0f), 0.006f, 0.011f, fin)
                        .Ball(new Vector3(0.05f, 0.03f, 0f), new Vector3(0.006f, 0.006f, 0.0155f), ToyKit.Rgb(30, 34, 40)).Make("Fish", holder.transform);
                    return;
                case AnimeKind.Battery:
                    Color32 metal = ToyKit.Rgb(196, 202, 206);
                    new ToyMesh().Tube(new Vector3(-0.045f, 0.022f, 0f), new Vector3(0.02f, 0.022f, 0f), 0.022f, 0.022f, ToyKit.Rgb(44, 52, 62), 12).Tube(new Vector3(0.02f, 0.022f, 0f), new Vector3(0.045f, 0.022f, 0f), 0.022f, 0.022f, ToyKit.Rgb(240, 150, 50), 12)
                        .Tube(new Vector3(-0.049f, 0.022f, 0f), new Vector3(-0.045f, 0.022f, 0f), 0.019f, 0.019f, metal, 12).Tube(new Vector3(0.045f, 0.022f, 0f), new Vector3(0.054f, 0.022f, 0f), 0.008f, 0.008f, metal).Make("Battery", holder.transform);
                    return;
                case AnimeKind.Gold:
                    Color32 gold = ToyKit.Rgb(255, 200, 50);
                    new ToyMesh().Box(new Vector3(0f, 0.03f, 0f), new Vector3(0.09f, 0.05f, 0.05f), gold)
                        .Box(new Vector3(0.05f, 0.055f, 0f), new Vector3(0.04f, 0.04f, 0.05f), gold).Box(new Vector3(-0.05f, 0.055f, 0f), new Vector3(0.04f, 0.04f, 0.05f), gold)
                        .Ball(new Vector3(0f, 0.06f, 0f), new Vector3(0.035f, 0.03f, 0.024f), ToyKit.Rgb(255, 225, 110)).Make("Ingot", holder.transform);
                    return;
            }

            AnimeFx.Fill(Kind, holder, Guest);
        }

        private void Ball(AnimeArt.Style style, float size)
        {
            ball = new GameObject("Ball").transform;
            ball.SetParent(holder.transform, false);
            ball.localScale = Vector3.one * size;
            orb = new AnimeArt.Orb(ball, style);
        }

        private void Loop(string sound, float volume)
        {
            AudioSource source = ToyWorld.Speaker("Sound", holder.transform);
            source.volume = volume * ToyWorld.Volume;
            ToyKit.Loop(source, sound);
            SharedSounds.Share(source, AnimeFx.Share(Guest));
        }

        private TrailRenderer AddTrail(Color color, float width, float life)
        {
            GameObject child = new GameObject("Trail");
            child.transform.SetParent(holder.transform, false);
            TrailRenderer trail = child.AddComponent<TrailRenderer>();
            trail.sharedMaterial = AnimeFx.LineMaterial;
            trail.time = life;
            trail.widthCurve = AnimationCurve.EaseInOut(0f, width, 1f, 0f);
            trail.minVertexDistance = 0.03f;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            return trail;
        }

        public void Animate(float delta)
        {
            if (holder == null || !holder.activeSelf)
                return;
            if (Guest && !led)
            {
                bool far = (Position - wantPosition).sqrMagnitude > 64f;
                float blend = far ? 1f : 1f - Mathf.Exp(-14f * delta);
                Apply(Vector3.Lerp(Position, wantPosition, blend), Quaternion.Slerp(Rotation, wantRotation, blend), Mathf.Lerp(Size, wantSize, blend));
            }
            age += delta;
            tick += delta;
            orb?.Show(age);
            beam?.Show(age);

            switch (Kind)
            {
                case AnimeKind.Circles:
                    tower.Show(Size);
                    return;
                case AnimeKind.Staff:
                    staff.Show(age);
                    return;
                case AnimeKind.Menacing:
                    for (int i = 0; i < parts.Length; i++)
                    {
                        // Two rows that fall away from the body and get smaller on the way
                        float phase = Mathf.Repeat(age * 0.09f + i / 2 / (parts.Length * 0.5f), 1f), side = i % 2 == 0 ? -1f : 1f;
                        parts[i].localPosition = new Vector3(side * (0.38f + phase * 0.95f), 0.75f - phase * 1.05f, -0.4f) + Random.insideUnitSphere * 0.006f;
                        AnimeArt.Face(parts[i], 0f);
                        parts[i].localScale = Vector3.one * (Mathf.Clamp01(phase * 8f) * Mathf.Clamp01((1f - phase) * 6f) * Mathf.Lerp(0.56f, 0.2f, phase));
                    }
                    return;
                case AnimeKind _ when Pet != null:
                    Pet.Animate(delta, Size);
                    (Voice ??= new PetVoice(Kind, holder.transform, Guest)).Tick(delta, Size, Pet);
                    return;
                case AnimeKind.Water:
                    Vector3 flow = (Position - before) / Mathf.Max(delta, 0.001f);
                    before = Position;
                    bool rushes = flow.sqrMagnitude > 2.5f * Size * Size;
                    for (int i = 0; i < parts.Length; i++)
                    {
                        float turn = i * 1.7f + Mathf.Sin(age * 9f + i) * 0.35f;
                        parts[i].position = Position + (ToyPlayer.Camera.right * Mathf.Cos(turn) + ToyPlayer.Camera.up * Mathf.Sin(turn)) * (0.1f * Size);
                        AnimeArt.Face(parts[i], turn * Mathf.Rad2Deg + age * 70f);
                        parts[i].localScale = new Vector3(i % 2 == 0 ? 1f : -1f, 1f, 1f) * (0.24f + 0.05f * Mathf.Sin(age * 11f + i * 2f));
                    }
                    if (!rushes)
                        return;
                    if (tick > 0.05f)
                    {
                        tick = 0f;
                        ToyWorld.Sparks(Position, flow.normalized * 0.6f, AnimeArt.Rgb(235, 250, 255), 2, 2.4f, 0.03f, 0.6f);
                        ToyWorld.Sparks(Position, flow.normalized * 0.6f, AnimeArt.Rgb(52, 138, 221), 1, 2f, 0.04f, 0.6f);
                    }
                    if (age > splashAt)
                    {
                        splashAt = age + 0.55f;
                        ToyWorld.Play("water", Position, 0.7f, Random.Range(0.9f, 1.15f), share: AnimeFx.Share(Guest));
                    }
                    return;
                case AnimeKind.Shrine:
                    if (tick < 0.12f)
                        return;
                    tick = 0f;
                    Vector3 near = ToyPlayer.Head + ToyPlayer.Forward * Random.Range(4f, 14f) + Random.insideUnitSphere * 7f, cut = Random.onUnitSphere * Random.Range(1.5f, 5f);
                    ToyWorld.Trace(near - cut, near + cut, AnimeArt.Rgb(255, 176, 168), 0.035f, 0.18f);
                    ToyWorld.Trace(near - cut * 1.05f, near + cut * 1.05f, AnimeArt.Rgb(214, 40, 52, 0.7f), 0.09f, 0.14f);
                    if (Random.value < 0.25f)
                        ToyWorld.Play("slice", near, 0.45f, Random.Range(0.9f, 1.3f), share: AnimeFx.Share(Guest));
                    return;
            }
        }

        public void Remove()
        {
            if (holder != null)
                Object.Destroy(holder);
        }
    }

    /// <summary>Looks and sounds of the anime mods. The big ones come from the bundles of the Console asset library, and the rest is made in code.</summary>
    public static class AnimeFx
    {
        internal static readonly Dictionary<AnimeKind, Func<Transform, AnimePet>> Sculpted = new Dictionary<AnimeKind, Func<Transform, AnimePet>>
        {
            [AnimeKind.Blocky] = holder => new Blocky(holder), [AnimeKind.Noob] = holder => new Noob(holder), [AnimeKind.Pichu] = holder => new Pichu(holder),
            [AnimeKind.Pikachu] = holder => new Pikachu(holder), [AnimeKind.Cubone] = holder => new Cubone(holder), [AnimeKind.Vulpix] = holder => new Vulpix(holder),
            [AnimeKind.Minccino] = holder => new Minccino(holder), [AnimeKind.Emolga] = holder => new Emolga(holder), [AnimeKind.Poipole] = holder => new Poipole(holder),
            [AnimeKind.Squirtle] = holder => new Squirtle(holder), [AnimeKind.Cubchoo] = holder => new Cubchoo(holder), [AnimeKind.Dedenne] = holder => new Dedenne(holder),
            [AnimeKind.Buneary] = holder => new Buneary(holder), [AnimeKind.Sprigatito] = holder => new Sprigatito(holder), [AnimeKind.Riolu] = holder => new Riolu(holder),
            [AnimeKind.Mimikyu] = holder => new Mimikyu(holder), [AnimeKind.Eevee] = holder => new Eevee(holder), [AnimeKind.Sylveon] = holder => new Sylveon(holder), [AnimeKind.Jigglypuff] = holder => new Jigglypuff(holder),
            [AnimeKind.Garfield] = holder => new Garfield(holder), [AnimeKind.Perry] = holder => new Perry(holder), [AnimeKind.Jake] = holder => new Jake(holder),
            [AnimeKind.Gary] = holder => new Gary(holder),
            [AnimeKind.Luna] = holder => new Luna(holder), [AnimeKind.Jiji] = holder => new Jiji(holder), [AnimeKind.Happy] = holder => new Happy(holder),
            [AnimeKind.Kirara] = holder => new Kirara(holder), [AnimeKind.Pochita] = holder => new Pochita(holder), [AnimeKind.Akamaru] = holder => new Akamaru(holder),
            [AnimeKind.Appa] = holder => new Appa(holder), [AnimeKind.Totoro] = holder => new Totoro(holder), [AnimeKind.Chopper] = holder => new Chopper(holder),
            [AnimeKind.Ranga] = holder => new Ranga(holder), [AnimeKind.RyoOhki] = holder => new RyoOhki(holder), [AnimeKind.Ein] = holder => new Ein(holder)
        };

        private const string Library = "https://gtconsole.space/v1/assets/global/";

        private sealed class Look
        {
            public string bundle, prefab, sound;
            public Vector3 offset;
            public float turn;
            public bool centered, unlit, heard;
        }

        private static readonly Dictionary<AnimeKind, Look> looks = new Dictionary<AnimeKind, Look>
        {
            [AnimeKind.AuraBlue] = new Look { bundle = "dbz", prefab = "gokublue", sound = "auraloop" },
            [AnimeKind.AuraBeast] = new Look { bundle = "dbz", prefab = "beast", sound = "auraloop" },
            [AnimeKind.AuraGod] = new Look { bundle = "dbz", prefab = "ssgod", sound = "auraloop" },
            [AnimeKind.AuraGodBlue] = new Look { bundle = "dbz", prefab = "ssgodss", sound = "auraloop" },
            [AnimeKind.AuraFour] = new Look { bundle = "dbz", prefab = "ssj4", sound = "auraloop" },
            [AnimeKind.KameCharge] = new Look { bundle = "dbz", prefab = "kamacharge", sound = "kamacharge" },
            [AnimeKind.KameBeam] = new Look { bundle = "dbz", prefab = "kamashoot", sound = "kamashoot" },
            [AnimeKind.BlackCharge] = new Look { bundle = "dbz", prefab = "blackcharge", sound = "blackcharge", heard = true },
            [AnimeKind.BlackBeam] = new Look { bundle = "dbz", prefab = "blackshoot", sound = "blackshoot", heard = true },
            [AnimeKind.SpecialCharge] = new Look { bundle = "dbz", prefab = "specialcharge", sound = "specialcharge", heard = true },
            [AnimeKind.SpecialBeam] = new Look { bundle = "dbz", prefab = "specialshoot", sound = "specialshoot", heard = true },
            [AnimeKind.Blue] = new Look { bundle = "blue", centered = true },
            [AnimeKind.Red] = new Look { bundle = "red", centered = true },
            [AnimeKind.Purple] = new Look { bundle = "purple", centered = true },
            [AnimeKind.PurpleShot] = new Look { bundle = "purpleshoot", centered = true },
            [AnimeKind.Void] = new Look { bundle = "domain", offset = new Vector3(-6f, 0f, -14f) },
            [AnimeKind.Shrine] = new Look { bundle = "domains", prefab = "sukunasdomain", unlit = true, turn = -90f, offset = new Vector3(0f, 2.8f, 0f) },
            [AnimeKind.Mahito] = new Look { bundle = "domains", prefab = "mahitodomain", unlit = true, turn = 90f, offset = new Vector3(0f, 2.8f, 0f) }
        };

        private sealed class Loaded
        {
            public GameObject[] prefabs;
            public List<Action<Loaded>> waiting;
        }

        private sealed class Lines
        {
            public GameObject holder;
            public LineRenderer[] lines;
            public float[] widths;
            public float age, life;
        }

        private sealed class Slash
        {
            public Transform transform;
            public float age, size;
            public bool guest;
            public readonly HashSet<IToyTarget> hit = new HashSet<IToyTarget>();
        }

        private static readonly Dictionary<string, Loaded> bundles = new Dictionary<string, Loaded>();
        private static readonly List<AnimeThing> own = new List<AnimeThing>(), guests = new List<AnimeThing>();
        private static readonly List<Lines> lines = new List<Lines>();
        private static readonly List<Slash> slashes = new List<Slash>();
        private const float PurrSeconds = 5.6f;
        private static float purrEnds;
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static Material lineMaterial;
        private static Mesh crescent;
        private static bool mapHidden;

        public static float PurrVolume = 1f, PetVolume = 1f;
        public static bool Music = true;
        public static string Share(bool guest) => guest ? null : SharedSounds.Anime;
        public static IReadOnlyList<AnimeThing> Own => own;

        #region Bundles

        private static string PrefabOf(Look look) => look.prefab == null ? ".prefab" : "/" + look.prefab + ".prefab";

        /// <summary>Gets the files of an effect ready, so it shows up right away the first time.</summary>
        public static void Prepare(AnimeKind kind) => Get(looks[kind].bundle, null);

        /// <summary>Opens the effects again on their next use, because the sounds of a closed bundle do not survive an audio restart.</summary>
        public static void ReloadBundles()
        {
            foreach (string name in bundles.Keys.Where(name => bundles[name].prefabs != null).ToArray())
                bundles.Remove(name);
        }

        private static void Get(string name, Action<Loaded> ready)
        {
            if (bundles.TryGetValue(name, out Loaded loaded))
            {
                if (loaded.prefabs != null)
                    ready?.Invoke(loaded);
                else if (ready != null)
                    loaded.waiting.Add(ready);
                if (loaded.prefabs != null)
                    return;
            }
            else
            {
                bundles[name] = loaded = new Loaded { waiting = new List<Action<Loaded>>() };
                if (ready != null)
                    loaded.waiting.Add(ready);
            }

            // Unity does not load the same bundle twice, and an admin can already have it open through Console
            AssetBundle open = AssetBundle.GetAllLoadedAssetBundles().FirstOrDefault(one => one.name == name);
            if (open != null)
            {
                Take(loaded, open);
                return;
            }

            string path = AssetBundleLoader.PathFor("anime-" + name + "-1");
            AssetBundleLoader.Ensure($"{Library}{name}/1", path, name == "domains" ? "domain expansion files" : null, bundle =>
            {
                if (bundle == null || loaded.prefabs != null)
                    return;
                Take(loaded, bundle);
                Coroutines.instance.StartCoroutine(Close(path, loaded));
            });
        }

        // Sounds load in the background and stay silent if the bundle closes before they are done
        private static IEnumerator Close(string path, Loaded loaded)
        {
            AudioClip[] clips = loaded.prefabs.SelectMany(one => one.GetComponentsInChildren<AudioSource>(true)).Select(source => source.clip).Where(clip => clip != null).ToArray();
            float until = Time.unscaledTime + 10f;
            while (Time.unscaledTime < until && clips.Any(clip => clip.loadState == AudioDataLoadState.Loading))
                yield return null;
            AssetBundleLoader.Unload(path, false);
        }

        private static void Take(Loaded loaded, AssetBundle bundle)
        {
            string[] names = bundle.GetAllAssetNames().Where(asset => asset.EndsWith(".prefab")).ToArray();
            loaded.prefabs = names.Select(bundle.LoadAsset<GameObject>).ToArray();
            for (int i = 0; i < names.Length; i++)
            {
                loaded.prefabs[i].name = names[i];
                foreach (AudioSource source in loaded.prefabs[i].GetComponentsInChildren<AudioSource>(true))
                    source.clip?.LoadAudioData();
            }
            foreach (Action<Loaded> action in loaded.waiting)
                action(loaded);
            loaded.waiting.Clear();
        }

        public static void Fill(AnimeKind kind, GameObject holder, bool guest)
        {
            Look look = looks[kind];
            Get(look.bundle, loaded =>
            {
                if (holder == null)
                    return;
                if (look.heard)
                {
                    Sounds(look, loaded, holder, guest);
                    return;
                }
                GameObject made = Copy(loaded, PrefabOf(look), holder.transform);
                if (made == null)
                    return;
                made.transform.localPosition = look.offset;
                made.transform.localRotation = Quaternion.Euler(0f, look.turn, 0f) * made.transform.localRotation;

                if (look.centered)
                    foreach (Transform child in made.transform)
                        child.localPosition = Vector3.zero;
                if (look.centered)
                    foreach (ParticleSystem system in made.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ParticleSystem.MainModule main = system.main;
                        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    }
                if (look.unlit)
                    Flatten(holder, made, kind);
                if (kind == AnimeKind.Void)
                    Space(holder, made);

                foreach (AudioSource source in made.GetComponentsInChildren<AudioSource>(true))
                {
                    Tune(source, false, guest);
                    SharedSounds.Share(source, Share(guest));
                }
                if (look.sound != null)
                    Sounds(look, loaded, holder, guest);
            });
        }

        private static void Sounds(Look look, Loaded loaded, GameObject holder, bool guest)
        {
            GameObject sounds = Copy(loaded, "/audio.prefab", holder.transform);
            if (sounds == null)
                return;
            bool aura = look.sound == "auraloop";
            foreach (AudioSource source in sounds.GetComponentsInChildren<AudioSource>(true))
            {
                bool music = source.name == "music";
                if (source.name != look.sound && !(aura && !guest && (music || source.name == "burst")))
                    continue;
                Tune(source, music && !Music, guest);
                if (!source.enabled)
                    continue;
                source.Play();
                SharedSounds.Share(source, Share(guest));
            }
        }

        private static GameObject Copy(Loaded loaded, string ending, Transform parent)
        {
            GameObject prefab = loaded.prefabs.FirstOrDefault(one => one.name.EndsWith(ending));
            if (prefab == null)
                return null;
            GameObject made = Object.Instantiate(prefab, parent, false);
            made.transform.localPosition = Vector3.zero;
            foreach (Collider part in made.GetComponentsInChildren<Collider>(true))
            {
                part.enabled = false;
                Object.Destroy(part);
            }
            return made;
        }

        private static void Tune(AudioSource source, bool quiet, bool guest)
        {
            bool music = source.clip != null && source.clip.length > 60f;
            source.enabled = !quiet && (!music || Music);
            source.volume *= ToyWorld.Volume * (guest && music ? 0.5f : 1f);
            source.spatialBlend = music && !guest ? 0f : 1f;
            source.minDistance = 4f;
            source.maxDistance = 70f;
            source.dopplerLevel = 0f;
        }

        // The maps have no real light, so the lit materials of the domains would be black
        private static void Flatten(GameObject holder, GameObject made, AnimeKind kind)
        {
            Dictionary<Material, Material> flat = new Dictionary<Material, Material>();
            foreach (Renderer renderer in made.GetComponentsInChildren<Renderer>(true))
            {
                Material source = renderer.sharedMaterial;
                if (source == null || !source.shader.name.EndsWith("/Lit"))
                    continue;
                if (!flat.TryGetValue(source, out Material material))
                {
                    flat[source] = material = new Material(ToyPlayer.UnlitShader) { mainTexture = source.GetTexture("_BaseMap"), color = source.GetColor("_BaseColor") };
                    if (kind == AnimeKind.Shrine && renderer.name == "floor")
                        material.color = AnimeArt.Rgb(20, 150, 170);
                    else if (kind == AnimeKind.Mahito)
                        material.color *= new Color(0.5f, 0.44f, 0.52f, 1f);
                    material.SetFloat("_Cull", source.GetFloat("_Cull"));
                    OwnedAssets.Track(holder, material);
                }
                renderer.sharedMaterial = material;
            }
        }

        // The library's void is a white room, the show's is black with violet light rushing past a black hole
        private static void Space(GameObject holder, GameObject made)
        {
            MeshRenderer[] balls = made.GetComponentsInChildren<MeshRenderer>().OrderBy(ball => ball.bounds.size.sqrMagnitude).ToArray();
            if (balls.Length < 2)
                return;
            Material Dark(Color color)
            {
                Material material = new Material(ToyPlayer.UnlitShader) { color = color };
                material.SetFloat("_Cull", 0f);
                OwnedAssets.Track(holder, material);
                return material;
            }
            Material room = Dark(AnimeArt.Rgb(13, 4, 24));
            room.SetFloat("_ZWrite", 0f);
            room.renderQueue = (int)RenderQueue.Background;
            balls[balls.Length - 1].sharedMaterial = room;
            MeshRenderer hole = balls[0];
            hole.sharedMaterial = Dark(Color.black);
            Transform ring = ToyKit.Quad("Ring", hole.transform, AnimeArt.Horizon).transform;
            ring.localScale = Vector3.one * 1.9f;
            AnimeArt.Face(ring, 0f);
            foreach (ParticleSystem system in made.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystemRenderer drawn = system.GetComponent<ParticleSystemRenderer>();
                if (!system.name.StartsWith("vfx_Rain"))
                {
                    drawn.enabled = false;
                    continue;
                }
                drawn.lengthScale *= 2.5f;
                drawn.velocityScale *= 2.5f;
                ParticleSystem.MainModule main = system.main;
                Gradient light = new Gradient { mode = GradientMode.Fixed };
                light.SetKeys(new[] { new GradientColorKey(AnimeArt.Rgb(122, 22, 190), 0.4f), new GradientColorKey(AnimeArt.Rgb(214, 70, 226), 0.7f), new GradientColorKey(AnimeArt.Rgb(120, 110, 240), 0.85f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                main.startColor = new ParticleSystem.MinMaxGradient(light) { mode = ParticleSystemGradientMode.RandomColor };
                main.startSizeMultiplier *= 3f;
                system.Clear();
                system.Play();
            }
        }

        #endregion

        #region Drawing

        public static Material LineMaterial => lineMaterial != null ? lineMaterial : lineMaterial = new Material(ToyPlayer.SpriteShader);

        private static Mesh Crescent()
        {
            const int steps = 14;
            ToyMesh mesh = new ToyMesh();
            Color32 white = ToyKit.Rgb(255, 244, 242), black = ToyKit.Rgb(206, 44, 58);
            Vector3 P(int step, float depth)
            {
                float turn = Mathf.Lerp(-1.25f, 1.25f, step / (float)steps);
                return new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn) * (0.75f - depth) - 0.4f);
            }
            for (int i = 0; i < steps; i++)
                foreach ((float front, float back, Color32 color) in new[] { (0f, 0.1f, white), (0.1f, 0.2f, black) })
                {
                    // Thick at the back so it can be seen from behind the hand that threw it
                    Vector3 rise = Vector3.up * (back * 0.35f * Mathf.Sin(Mathf.PI * (i + 0.5f) / steps)), low = Vector3.up * (front * 0.35f * Mathf.Sin(Mathf.PI * (i + 0.5f) / steps));
                    foreach (int side in new[] { 1, -1 })
                    {
                        mesh.Quad(P(i, front) + low * side, P(i + 1, front) + low * side, P(i + 1, back) + rise * side, P(i, back) + rise * side, color, true);
                        mesh.Quad(P(i, back) + rise * side, P(i + 1, back) + rise * side, P(i + 1, front) + low * side, P(i, front) + low * side, color, true);
                    }
                    if (back > 0.15f)
                    {
                        mesh.Quad(P(i, back) + rise, P(i + 1, back) + rise, P(i + 1, back) - rise, P(i, back) - rise, white, true);
                        mesh.Quad(P(i, back) - rise, P(i + 1, back) - rise, P(i + 1, back) + rise, P(i, back) + rise, white, true);
                    }
                }
            return mesh.Build();
        }

        private static void Jagged(Vector3 from, Vector3[] ends, float width, float life, Color core, Color rim)
        {
            Lines made = new Lines { holder = new GameObject("iiMenu_AnimeLines"), life = life, lines = new LineRenderer[ends.Length * 2], widths = new float[ends.Length * 2] };
            made.holder.transform.SetParent(ToyWorld.Root, false);
            for (int i = 0; i < ends.Length; i++)
            {
                const int steps = 9;
                Vector3[] points = new Vector3[steps];
                float wild = Vector3.Distance(from, ends[i]) * 0.11f;
                for (int step = 0; step < steps; step++)
                    points[step] = Vector3.Lerp(from, ends[i], step / (steps - 1f)) + (step == 0 ? Vector3.zero : Random.insideUnitSphere * wild);
                for (int layer = 0; layer < 2; layer++)
                {
                    GameObject child = new GameObject("Line");
                    child.transform.SetParent(made.holder.transform, false);
                    LineRenderer line = child.AddComponent<LineRenderer>();
                    line.sharedMaterial = LineMaterial;
                    line.positionCount = steps;
                    line.SetPositions(points);
                    line.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.1f);
                    line.startColor = line.endColor = layer == 0 ? rim : core;
                    line.sortingOrder = layer;
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    made.lines[i * 2 + layer] = line;
                    made.widths[i * 2 + layer] = line.widthMultiplier = width * (layer == 0 ? 2.2f : 1f);
                }
            }
            lines.Add(made);
        }

        #endregion

        #region Moments

        /// <summary>Something that happens once. Friends see it too.</summary>
        public static void Play(AnimeMoment moment, Vector3 position, Quaternion rotation, float size, bool guest = false)
        {
            if (!guest)
            {
                ToyNet.Moment(moment, position, rotation, size);
                AnimeNet.Moment(moment, position, rotation, size);
            }
            else
                HapticSuit.Moment(moment, position, size);
            Watch();
            Vector3 way = rotation * Vector3.forward;
            switch (moment)
            {
                case AnimeMoment.BlackFlash:
                    Vector3[] ends = new Vector3[9];
                    for (int i = 0; i < ends.Length; i++)
                        ends[i] = position + (Random.onUnitSphere - way * 0.7f) * (size * Random.Range(0.7f, 1.7f));
                    AnimeArt.Flash(ToyWorld.Root, AnimeArt.SplashInk, position, size * 1.5f, 0.12f);
                    Jagged(position, ends, 0.06f * size, 0.7f, AnimeArt.Rgb(24, 0, 2), AnimeArt.Rgb(214, 24, 34));
                    ToyWorld.Later(0.09f, () =>
                    {
                        Vector3[] more = new Vector3[7];
                        for (int i = 0; i < more.Length; i++)
                            more[i] = position + (Random.onUnitSphere - way * 0.5f) * (size * Random.Range(0.9f, 2.2f));
                        Jagged(position, more, 0.05f * size, 0.6f, AnimeArt.Rgb(24, 0, 2), AnimeArt.Rgb(190, 29, 35));
                    });
                    ToyWorld.Puff(position, Vector3.zero, AnimeArt.Rgb(190, 29, 35, 0.9f), size * 0.9f, 0.3f);
                    ToyWorld.Sparks(position, -way, AnimeArt.Rgb(20, 2, 4), 26, 7f, 0.05f, 0.8f);
                    ToyWorld.Sparks(position, -way, AnimeArt.Rgb(230, 40, 44), 20, 7f, 0.03f, 0.7f);
                    ToyWorld.Light(position, -way, new Color(1f, 0.1f, 0.1f, 0.9f), size * 3f, 0.4f, true);
                    ToyWorld.Play("blackflash", position, 1f, 1f, share: Share(guest));
                    ToyWorld.Play("thud", position, 1f, 0.6f, share: Share(guest));
                    ToyWorld.Shake(position, 1.3f, 14f);
                    return;
                case AnimeMoment.Slash:
                    if (slashes.Count >= 24)
                    {
                        Object.Destroy(slashes[0].transform.gameObject);
                        slashes.RemoveAt(0);
                    }
                    if (crescent == null)
                        crescent = Crescent();
                    MeshRenderer renderer = ToyKit.Quad("Slash", ToyWorld.Root, ToyKit.Solid);
                    renderer.GetComponent<MeshFilter>().sharedMesh = crescent;
                    renderer.transform.SetPositionAndRotation(position, rotation);
                    renderer.transform.localScale = Vector3.one * size;
                    slashes.Add(new Slash { transform = renderer.transform, size = size, guest = guest });
                    ToyWorld.Play("slice", position, 0.9f, share: Share(guest));
                    return;
                case AnimeMoment.Haki:
                    Vector3[] rays = new Vector3[14];
                    for (int i = 0; i < rays.Length; i++)
                        rays[i] = position + Quaternion.Euler(Random.Range(-35f, 12f), i * 360f / rays.Length + Random.Range(-9f, 9f), 0f) * Vector3.forward * (size * Random.Range(0.6f, 1f));
                    Jagged(position, rays, 0.1f, 1.1f, AnimeArt.Rgb(18, 0, 4), AnimeArt.Rgb(226, 12, 30));
                    AnimeArt.ShockWave(ToyWorld.Root, position, size, AnimeArt.Rgb(214, 232, 246, 0.8f), 1.1f);
                    for (int i = 0; i < 26; i++)
                    {
                        Vector3 side = Quaternion.Euler(Random.Range(-28f, 4f), i * 360f / 26f, 0f) * Vector3.forward;
                        ToyWorld.Trace(position + side * 1.2f, position + side * (size * Random.Range(0.5f, 0.95f)), AnimeArt.Rgb(205, 226, 242, 0.55f), 0.025f, 0.45f);
                    }
                    ToyWorld.Play("haki", position, 1f, 1f, share: Share(guest));
                    ToyWorld.Play("blast", position, 0.7f, 1.3f, share: Share(guest));
                    ToyWorld.Shake(position, 2f, size * 2.5f);
                    return;
                case AnimeMoment.DomainOpen:
                    Brief("/empty.prefab", position + Vector3.up * 1.5f, 1.6f);
                    ToyWorld.Shake(position, 1f, 60f);
                    return;
                case AnimeMoment.DomainClose:
                    Brief("/done.prefab", position + Vector3.up * 1.5f, 3f);
                    ToyWorld.Play("glass", position + Vector3.up * 2f, 1f, 0.7f, share: Share(guest));
                    ToyWorld.Shake(position, 1f, 60f);
                    return;
                case AnimeMoment.Vanish:
                    Color[] shades = { AnimeArt.Rgb(235, 104, 34), AnimeArt.Rgb(40, 70, 190), AnimeArt.Rgb(250, 206, 164), Color.white, AnimeArt.Rgb(24, 24, 34) };
                    for (int i = 0; i < 34; i++)
                    {
                        Vector3 at = position + new Vector3(Random.Range(-0.32f, 0.32f), Random.Range(-0.75f, 0.35f), Random.Range(-0.2f, 0.2f));
                        ToyWorld.Trace(at - Vector3.up * Random.Range(0.1f, 0.5f), at + Vector3.up * Random.Range(0.1f, 0.5f), shades[i % shades.Length], 0.018f, Random.Range(0.18f, 0.4f));
                    }
                    ToyWorld.Puff(position, Vector3.zero, new Color(1f, 1f, 1f, 0.7f), 0.9f, 0.14f);
                    ToyWorld.Play("teleport", position, 0.8f, 1f, share: Share(guest));
                    return;
                case AnimeMoment.Death:
                    for (int i = 0; i < 14; i++)
                        ToyWorld.Puff(position + Random.insideUnitSphere * 0.4f, Vector3.up * Random.Range(0.8f, 2f) + Random.insideUnitSphere * 0.3f, new Color(0.05f, 0.04f, 0.07f, 0.85f), 0.45f, 2f);
                    ToyWorld.Puff(position, Vector3.up * 0.9f, new Color(0.75f, 0.85f, 1f, 0.7f), 0.5f, 2.6f);
                    ToyWorld.Play("growl", position, 0.9f, 0.6f, share: Share(guest));
                    return;
                case AnimeMoment.Love:
                    bool purrs = true;
                    PetVoice voice = null;
                    foreach (AnimeThing thing in guest ? guests : own)
                        if (thing.Pet != null && (thing.Position - position).sqrMagnitude < 1.5f * size)
                        {
                            thing.Pet.Happy();
                            purrs = thing.Pet.Purrs;
                            voice = thing.Voice;
                        }
                    ToyWorld.Say(position, "<3", new Color(1f, 0.4f, 0.6f), 0.7f);
                    for (int i = 0; i < 5; i++)
                        ToyWorld.Puff(position + Random.insideUnitSphere * 0.12f, Vector3.up * 0.5f, new Color(1f, 0.5f, 0.7f, 0.8f), 0.05f, 0.7f);
                    if (voice != null && voice.Cheer())
                        return;
                    if (!purrs)
                    {
                        ToyWorld.Play("click", position, 0.3f * PetVolume, 1.8f, share: Share(guest));
                        return;
                    }
                    if (Time.time < purrEnds)
                        return;
                    purrEnds = Time.time + PurrSeconds;
                    ToyWorld.Play("purr", position, 0.6f * PurrVolume * PetVolume, 1f, share: Share(guest));
                    return;
                case AnimeMoment.CoreHello:
                case AnimeMoment.CoreFall:
                case AnimeMoment.CoreLand:
                case AnimeMoment.CoreLookUp:
                case AnimeMoment.CoreNag:
                case AnimeMoment.CoreFell:
                case AnimeMoment.CoreTagged:
                case AnimeMoment.CoreTag:
                case AnimeMoment.CoreChased:
                case AnimeMoment.CoreThrown:
                    if (moment == AnimeMoment.CoreLand)
                        ToyWorld.Thud(position, rotation * Vector3.up, PetVolume, Share(guest));
                    Wheatley core = null;
                    float nearest = float.MaxValue;
                    foreach (AnimeThing thing in guest ? guests : own)
                    {
                        float away = (thing.Position - position).sqrMagnitude;
                        if (!(thing.Pet is Wheatley one) || away > nearest)
                            continue;
                        nearest = away;
                        core = one;
                    }
                    if (moment == AnimeMoment.CoreLand)
                        core?.Faint(Share(guest));
                    else if (moment == AnimeMoment.CoreThrown)
                        core?.Launch();
                    else
                        core?.Speak(moment switch
                        {
                            AnimeMoment.CoreHello => "corehello",
                            AnimeMoment.CoreFall => "corefall",
                            AnimeMoment.CoreNag => "corenag",
                            AnimeMoment.CoreFell => "coreland",
                            AnimeMoment.CoreTagged => "coretagged",
                            AnimeMoment.CoreTag => "coretag",
                            AnimeMoment.CoreChased => "corechased",
                            _ => "corelookup"
                        }, Share(guest));
                    return;
                case AnimeMoment.Explosion:
                    ExplosionFx.Begin(position, size, ExplosionFx.Unpack(rotation), guest);
                    return;
                case AnimeMoment.Burst:
                    ToyWorld.Puff(position, Vector3.zero, new Color(1f, 1f, 1f, 0.8f), size, 0.15f);
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 side = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                        ToyWorld.Puff(position + side * 0.3f, side * (size * 2.5f), new Color(0.8f, 0.8f, 0.8f, 0.5f), size * 0.4f, 0.6f);
                    }
                    ToyWorld.Play("explosion", position, 0.6f, 1.3f, share: Share(guest));
                    ToyWorld.Shake(position, 0.6f, size * 6f);
                    return;
            }
        }

        // Only looks nice when the domain files are already there, so it never asks for them
        private static void Brief(string ending, Vector3 position, float seconds)
        {
            if (!bundles.TryGetValue("domains", out Loaded loaded) || loaded.prefabs == null)
                return;
            GameObject holder = new GameObject("iiMenu_AnimeBrief");
            holder.transform.SetParent(ToyWorld.Root, false);
            holder.transform.position = position;
            GameObject made = Copy(loaded, ending, holder.transform);
            if (made != null)
            {
                Flatten(holder, made, AnimeKind.Shrine);
                foreach (AudioSource source in made.GetComponentsInChildren<AudioSource>(true))
                    Tune(source, false, false);
            }
            Object.Destroy(holder, seconds);
        }

        #endregion

        #region Things

        public static AnimeThing Spawn(AnimeKind kind, Vector3 position, Quaternion rotation, float size = 1f, bool guest = false)
        {
            Watch();
            AnimeThing thing = new AnimeThing(kind, position, rotation, size, guest);
            (guest ? guests : own).Add(thing);
            return thing;
        }

        public static void Remove(ref AnimeThing thing)
        {
            if (thing == null)
                return;
            if (own.Remove(thing))
                ToyNet.AnimeGone(thing.Id);
            else
                guests.Remove(thing);
            thing.Remove();
            thing = null;
            if (!InDomain())
                ShowMap();
        }

        public static bool IsDomain(AnimeKind kind) => kind == AnimeKind.Void || kind == AnimeKind.Shrine || kind == AnimeKind.Mahito;

        private static void Watch()
        {
            ToyWorld.Tick -= Update;
            ToyWorld.Tick += Update;
        }

        private static bool InDomain()
        {
            foreach (List<AnimeThing> list in new[] { own, guests })
                foreach (AnimeThing thing in list)
                    if (IsDomain(thing.Kind) && thing.Alive && thing.Size > 0.9f && (thing.Position - ToyPlayer.Head).sqrMagnitude < 24f * 24f && bundles.TryGetValue(looks[thing.Kind].bundle, out Loaded loaded) && loaded.prefabs != null)
                        return true;
            return false;
        }

        private static void Update(float delta)
        {
            for (int i = own.Count - 1; i >= 0; i--)
                own[i].Animate(delta);
            for (int i = guests.Count - 1; i >= 0; i--)
                guests[i].Animate(delta);

            for (int i = lines.Count - 1; i >= 0; i--)
            {
                Lines one = lines[i];
                one.age += delta;
                float left = 1f - one.age / one.life;
                if (left <= 0f || one.holder == null)
                {
                    if (one.holder != null)
                        Object.Destroy(one.holder);
                    lines.RemoveAt(i);
                    continue;
                }
                for (int line = 0; line < one.lines.Length; line++)
                    one.lines[line].widthMultiplier = one.widths[line] * left * Random.Range(0.7f, 1.2f);
            }

            for (int i = slashes.Count - 1; i >= 0; i--)
                if (!Fly(slashes[i], delta))
                {
                    if (slashes[i].transform != null)
                        Object.Destroy(slashes[i].transform.gameObject);
                    slashes.RemoveAt(i);
                }

            ExplosionFx.Update(delta);

            bool inside = InDomain();
            if (inside && !mapHidden)
                HideMap();
            else if (!inside)
                ShowMap();
        }

        private static bool Fly(Slash slash, float delta)
        {
            slash.age += delta;
            if (slash.transform == null || slash.age > 1.1f)
                return false;
            Vector3 from = slash.transform.position, step = slash.transform.forward * (30f * delta);
            if (Physics.Raycast(from, step, out RaycastHit wall, step.magnitude + 0.05f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                ToyWorld.Mark(wall.point, wall.normal, slash.size * 0.6f);
                ToyWorld.Sparks(wall.point, wall.normal, new Color(1f, 0.95f, 0.9f), 10, 4f);
                ToyWorld.Play("stone", wall.point, 0.6f, 1.5f, share: Share(slash.guest));
                return false;
            }
            slash.transform.position = from + step;
            if (slash.guest)
                return true;
            GunLibrary.ForceAlong(from, step, slash.size + 0.5f);
            for (int i = ToyWorld.Targets.Count - 1; i >= 0; i--)
            {
                if (i >= ToyWorld.Targets.Count)
                    continue;
                IToyTarget target = ToyWorld.Targets[i];
                if ((target.Center - slash.transform.position).magnitude < slash.size + 0.5f && slash.hit.Add(target))
                    target.Hit(new ToyHit { point = target.Center, push = step.normalized * 6f, damage = 90f, melee = true });
            }
            return true;
        }

        // Everything with baked light is part of the map
        private static void HideMap()
        {
            mapHidden = true;
            foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (renderer.forceRenderingOff || !renderer.isPartOfStaticBatch && (renderer.lightmapIndex < 0 || renderer.lightmapIndex >= 65534))
                    continue;
                renderer.forceRenderingOff = true;
                hidden.Add(renderer);
            }
        }

        private static void ShowMap()
        {
            if (!mapHidden)
                return;
            mapHidden = false;
            foreach (Renderer renderer in hidden)
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            hidden.Clear();
        }

        /// <summary>Called when the last toy is gone, since everything here is under the toy world.</summary>
        public static void Free()
        {
            ShowMap();
            Pixiu.Free();
            Wheatley.Free();
            SculptedPet.Forget();
            ExplosionFx.Free();
            AnimeArt.Free();
            own.Clear();
            guests.Clear();
            lines.Clear();
            slashes.Clear();
            foreach (Object asset in new Object[] { lineMaterial, crescent })
                if (asset != null)
                    Object.Destroy(asset);
            lineMaterial = null;
            crescent = null;
        }

        #endregion
    }
}
