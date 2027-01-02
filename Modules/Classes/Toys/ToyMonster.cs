/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyMonster.cs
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

using iiMenu.Libraries.Audio;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Toys
{
    public enum ToyMonsterKind { Zombies, Watcher, Dropper, Brute, Statue }

    /// <summary>The monsters. They walk like the nextbots, and each has its own rules for when it moves and what a flashlight does to it.</summary>
    public sealed class ToyMonster : ToyHunter
    {
        public static readonly string[] Names = { "Zombie Pack", "Watcher", "Ceiling Dropper", "Brute", "Statue" };

        private enum Act { None, Cling, Drop, Hunt, WindUp, Charge, Dazed }

        private ToyMonsterKind kind;
        private Act act;
        private GameObject body, head, leftArm, rightArm, leftLeg, rightLeg;
        private AudioSource voice;
        private Vector3 chargeWay, bodyRest, headRest;
        private float actUntil, stride, size = 1f, unseenFor, litFor, lookAt, blinded, resistUntil, growlAt, stepAt;
        private bool watched, lit, seenOnce;

        public override Color CatchColor => kind == ToyMonsterKind.Statue ? new Color(0.25f, 0.27f, 0.3f, 0.75f) : kind == ToyMonsterKind.Watcher ? new Color(0f, 0f, 0f, 0.75f) : new Color(0.35f, 0f, 0.02f, 0.75f);
        public override string CatchSound => kind == ToyMonsterKind.Brute || kind == ToyMonsterKind.Zombies ? "roar" : kind == ToyMonsterKind.Statue ? "stone" : "screech";
        protected override bool CanCatch => act != Act.Cling && act != Act.Dazed && (kind != ToyMonsterKind.Statue || !frozen) && (kind != ToyMonsterKind.Watcher || seenOnce);

        public static void SpawnOrTell(ToyMonsterKind kind)
        {
            string problem = Spawn(kind);
            if (problem != null)
                ToyPlayer.Error(problem);
        }

        public static string Spawn(ToyMonsterKind kind)
        {
            if (!ToyPlayer.Ready)
                return null;

            ToyHunters.Use();
            int wanted = kind == ToyMonsterKind.Zombies ? 4 : 1, made = 0;
            for (int i = 0; i < wanted && !ToyHunters.Full; i++)
            {
                Budget(80);
                if (!FindSpot(9f, 18f, TallOf(kind), WideOf(kind), out Vector3 spot))
                    continue;
                ToyMonster monster = Create(kind, i);
                monster.Place(spot);
                ToyHunters.Add(monster);
                made++;
            }

            if (made > 0)
                return null;
            bool full = ToyHunters.Full;
            if (ToyHunters.Count == 0)
                ToyWorld.Drop(ToyHunters.User);
            return full ? $"You already have {ToyHunters.MostHunters} hunters." : "There is no room for it here.";
        }

        private static float TallOf(ToyMonsterKind kind) => kind == ToyMonsterKind.Watcher ? 2.7f : kind == ToyMonsterKind.Brute ? 2.5f : 1.5f;
        private static float WideOf(ToyMonsterKind kind) => kind == ToyMonsterKind.Brute ? 0.7f : 0.32f;

        private static ToyMonster Create(ToyMonsterKind kind, int number)
        {
            GameObject holder = new GameObject("iiMenu_Monster") { layer = ToyPlayer.PropLayer };
            holder.transform.SetParent(ToyWorld.Root, false);
            ToyMonster monster = holder.AddComponent<ToyMonster>();
            monster.Build(kind, TallOf(kind), WideOf(kind), number);
            return monster;
        }

        public static ToyMonster SpawnGuest(ToyMonsterKind kind, byte sent)
        {
            ToyMonster monster = Create(kind, 0);
            if (kind == ToyMonsterKind.Zombies)
            {
                monster.size = Mathf.Clamp(sent / 100f, 0.9f, 1.12f);
                monster.transform.localScale = Vector3.one * monster.size;
            }
            return monster;
        }

        public override byte NetKind => (byte)kind;
        public override byte NetSize => (byte)Mathf.RoundToInt(size * 100f);

        public override byte NetPose
        {
            get => (byte)((int)act | (frozen ? 8 : 0) | (lit ? 16 : 0) | (seenOnce ? 32 : 0) | (mode == Mode.Chase ? 64 : 0) | (Time.time < blinded ? 128 : 0));
            set
            {
                Act next = (Act)Mathf.Min(value & 7, (int)Act.Dazed);
                if (next != act && kind == ToyMonsterKind.Brute && next == Act.WindUp)
                    ToyWorld.Play("roar", Center, 1f, 0.8f, share: Share);
                else if (next == Act.Drop && act == Act.Cling)
                    ToyWorld.Play("screech", Center, 0.9f, 1.2f, share: Share);
                else if (next == Act.Dazed && act == Act.Charge)
                {
                    ToyWorld.Play("explosion", Center, 0.7f, 1.3f, share: Share);
                    ToyWorld.Shake(Center, 0.9f, 18f);
                }
                act = next;
                frozen = (value & 8) != 0;
                lit = (value & 16) != 0;
                seenOnce = (value & 32) != 0;
                watched = kind == ToyMonsterKind.Watcher && seenOnce;
                mode = (value & 64) != 0 ? Mode.Chase : Mode.Wander;
                blinded = (value & 128) != 0 ? Time.time + 0.4f : 0f;
            }
        }

        #region Bodies

        private GameObject Part(ToyMesh mesh, string name, Vector3 at, Transform parent = null)
        {
            GameObject part = mesh.Make(name, parent != null ? parent : transform);
            part.transform.localPosition = at;
            return part;
        }

        private void Build(ToyMonsterKind chosen, float tall, float wide, int number)
        {
            kind = chosen;
            height = tall;
            radius = wide;
            followsScent = false;

            switch (kind)
            {
                case ToyMonsterKind.Zombies:
                    size = Random.Range(0.9f, 1.12f);
                    speed = Random.Range(3.3f, 4.6f);
                    health = 70f;
                    Flank = number == 0 ? 0f : number == 1 ? 1f : number == 2 ? -1f : 0.5f;
                    Gorilla(Rgb(98, 128, 84), Rgb(62, 82, 56), Rgb(228, 238, 120), 1f);
                    break;
                case ToyMonsterKind.Brute:
                    size = 1.85f;
                    speed = 2.9f;
                    health = 700f;
                    catchReach = 1.1f;
                    Gorilla(Rgb(66, 54, 62), Rgb(38, 30, 38), Rgb(255, 92, 30), 1.35f);
                    break;
                case ToyMonsterKind.Watcher:
                    speed = 0f;
                    health = 260f;
                    Tall();
                    break;
                case ToyMonsterKind.Statue:
                    size = 1.15f;
                    speed = 10f;
                    health = 420f;
                    Gorilla(Rgb(158, 160, 158), Rgb(120, 124, 124), Rgb(206, 208, 204), 1.05f);
                    break;
                case ToyMonsterKind.Dropper:
                    speed = 4.8f;
                    health = 90f;
                    act = Act.Cling;
                    Crawler();
                    break;
            }

            bodyRest = body.transform.localPosition;
            headRest = head.transform.localPosition;
            CapsuleCollider hitbox = gameObject.AddComponent<CapsuleCollider>();
            hitbox.radius = wide * 1.15f;
            hitbox.height = kind == ToyMonsterKind.Dropper ? 0.7f : tall;
            hitbox.center = Vector3.up * hitbox.height * 0.5f;
            Rigidbody still = gameObject.AddComponent<Rigidbody>();
            still.isKinematic = true;
            voice = ToyWorld.Speaker("Voice", transform);
            growlAt = Time.time + Random.Range(0.5f, 4f);
        }

        private void Gorilla(Color32 fur, Color32 dark, Color32 eyes, float broad)
        {
            body = Part(new ToyMesh().Ball(new Vector3(0f, 0f, 0f), new Vector3(0.25f * broad, 0.32f, 0.21f), fur).Ball(new Vector3(0f, 0.02f, 0.07f), new Vector3(0.19f * broad, 0.24f, 0.165f), dark).Ball(new Vector3(0f, 0.2f, -0.02f), new Vector3(0.31f * broad, 0.14f, 0.17f), fur), "Body", new Vector3(0f, 0.66f, 0f));
            head = Part(new ToyMesh().Ball(Vector3.zero, new Vector3(0.17f, 0.19f, 0.17f), fur).Ball(new Vector3(0f, 0.13f, -0.03f), new Vector3(0.09f, 0.1f, 0.12f), fur).Ball(new Vector3(0f, -0.055f, 0.1f), new Vector3(0.115f, 0.09f, 0.09f), dark).Box(new Vector3(0f, 0.065f, 0.135f), new Vector3(0.25f, 0.045f, 0.07f), dark)
                .Ball(new Vector3(-0.062f, 0.03f, 0.158f), Vector3.one * 0.026f, eyes, 5, 7, kind != ToyMonsterKind.Statue).Ball(new Vector3(0.062f, 0.03f, 0.158f), Vector3.one * 0.026f, eyes, 5, 7, kind != ToyMonsterKind.Statue)
                .Box(new Vector3(0f, -0.085f, 0.185f), new Vector3(0.13f, 0.03f, 0.02f), Rgb(20, 14, 16)).Box(new Vector3(-0.035f, -0.077f, 0.193f), new Vector3(0.018f, 0.028f, 0.012f), Rgb(228, 222, 196), 0.4f).Box(new Vector3(0.035f, -0.077f, 0.193f), new Vector3(0.018f, 0.028f, 0.012f), Rgb(228, 222, 196), 0.4f), "Head", new Vector3(0f, 1.06f, 0.07f));
            ToyMesh Arm() => new ToyMesh().Tube(Vector3.zero, new Vector3(0f, -0.34f, 0.02f), 0.085f * broad, 0.07f * broad, fur).Tube(new Vector3(0f, -0.34f, 0.02f), new Vector3(0f, -0.68f, 0.06f), 0.075f * broad, 0.095f * broad, fur).Box(new Vector3(0f, -0.74f, 0.08f), new Vector3(0.13f * broad, 0.12f, 0.15f), dark)
                .Box(new Vector3(-0.045f, -0.79f, 0.14f), new Vector3(0.03f, 0.05f, 0.09f), dark).Box(new Vector3(0f, -0.79f, 0.15f), new Vector3(0.03f, 0.05f, 0.1f), dark).Box(new Vector3(0.045f, -0.79f, 0.14f), new Vector3(0.03f, 0.05f, 0.09f), dark);
            leftArm = Part(Arm(), "Left Arm", new Vector3(-0.31f * broad, 0.86f, 0f));
            rightArm = Part(Arm(), "Right Arm", new Vector3(0.31f * broad, 0.86f, 0f));
            ToyMesh Leg() => new ToyMesh().Tube(Vector3.zero, new Vector3(0f, -0.36f, 0f), 0.11f * broad, 0.085f * broad, fur).Box(new Vector3(0f, -0.4f, 0.05f), new Vector3(0.15f * broad, 0.08f, 0.24f), dark);
            leftLeg = Part(Leg(), "Left Leg", new Vector3(-0.13f * broad, 0.44f, 0f));
            rightLeg = Part(Leg(), "Right Leg", new Vector3(0.13f * broad, 0.44f, 0f));
            transform.localScale = Vector3.one * size;
        }

        private void Tall()
        {
            Color32 suit = Rgb(28, 28, 34), pale = Rgb(232, 228, 218), shadow = Rgb(150, 146, 142);
            body = Part(new ToyMesh().Box(new Vector3(0f, 0.32f, 0f), new Vector3(0.44f, 0.66f, 0.22f), suit).Tube(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.02f, 0f), 0.13f, 0.15f, suit).Box(new Vector3(0f, 0.46f, 0.112f), new Vector3(0.13f, 0.34f, 0.012f), pale, 0.4f).Box(new Vector3(0f, 0.42f, 0.12f), new Vector3(0.035f, 0.32f, 0.012f), Rgb(120, 20, 26)), "Body", new Vector3(0f, 1.42f, 0f));
            head = Part(new ToyMesh().Tube(new Vector3(0f, -0.2f, 0f), new Vector3(0f, -0.08f, 0f), 0.05f, 0.06f, pale).Ball(new Vector3(0f, 0.08f, 0f), new Vector3(0.12f, 0.19f, 0.135f), pale, 8, 12).Ball(new Vector3(-0.048f, 0.1f, 0.098f), new Vector3(0.032f, 0.042f, 0.03f), shadow).Ball(new Vector3(0.048f, 0.1f, 0.098f), new Vector3(0.032f, 0.042f, 0.03f), shadow), "Head", new Vector3(0f, 2.3f, 0.02f));
            ToyMesh Arm()
            {
                ToyMesh arm = new ToyMesh().Tube(Vector3.zero, new Vector3(0f, -0.62f, 0f), 0.055f, 0.045f, suit).Tube(new Vector3(0f, -0.62f, 0f), new Vector3(0f, -1.24f, 0.05f), 0.045f, 0.04f, suit);
                for (int i = 0; i < 4; i++)
                    arm.Tube(new Vector3(-0.03f + i * 0.02f, -1.24f, 0.05f), new Vector3(-0.055f + i * 0.036f, -1.5f, 0.09f), 0.011f, 0.004f, pale, 5);
                return arm;
            }
            leftArm = Part(Arm(), "Left Arm", new Vector3(-0.26f, 2f, 0f));
            rightArm = Part(Arm(), "Right Arm", new Vector3(0.26f, 2f, 0f));
            ToyMesh Leg() => new ToyMesh().Tube(Vector3.zero, new Vector3(0f, -1.3f, 0f), 0.075f, 0.05f, suit).Box(new Vector3(0f, -1.33f, 0.05f), new Vector3(0.09f, 0.06f, 0.24f), Rgb(14, 14, 16));
            leftLeg = Part(Leg(), "Left Leg", new Vector3(-0.11f, 1.36f, 0f));
            rightLeg = Part(Leg(), "Right Leg", new Vector3(0.11f, 1.36f, 0f));
        }

        private void Crawler()
        {
            Color32 skin = Rgb(92, 62, 78), dark = Rgb(52, 32, 46), claw = Rgb(214, 200, 176);
            body = Part(new ToyMesh().Ball(Vector3.zero, new Vector3(0.24f, 0.15f, 0.32f), skin).Ball(new Vector3(0f, 0.03f, -0.28f), new Vector3(0.2f, 0.16f, 0.24f), dark), "Body", new Vector3(0f, 0.34f, 0f));
            head = Part(new ToyMesh().Ball(Vector3.zero, new Vector3(0.13f, 0.11f, 0.14f), skin).Box(new Vector3(0f, -0.045f, 0.11f), new Vector3(0.17f, 0.045f, 0.08f), Rgb(24, 8, 14)).Ball(new Vector3(-0.055f, 0.045f, 0.1f), Vector3.one * 0.028f, Rgb(190, 255, 90), 5, 7, true).Ball(new Vector3(0.055f, 0.045f, 0.1f), Vector3.one * 0.028f, Rgb(190, 255, 90), 5, 7, true)
                .Ball(new Vector3(-0.022f, 0.082f, 0.09f), Vector3.one * 0.014f, Rgb(190, 255, 90), 4, 6, true).Ball(new Vector3(0.022f, 0.082f, 0.09f), Vector3.one * 0.014f, Rgb(190, 255, 90), 4, 6, true)
                .Tube(new Vector3(-0.055f, -0.035f, 0.15f), new Vector3(-0.045f, -0.11f, 0.17f), 0.013f, 0.002f, claw, 5).Tube(new Vector3(0.055f, -0.035f, 0.15f), new Vector3(0.045f, -0.11f, 0.17f), 0.013f, 0.002f, claw, 5), "Head", new Vector3(0f, 0.36f, 0.36f));
            ToyMesh Legs(float side)
            {
                ToyMesh mesh = new ToyMesh();
                for (int i = 0; i < 3; i++)
                {
                    float z = 0.24f - i * 0.24f, out_ = 0.52f - Mathf.Abs(i - 1) * 0.05f;
                    Vector3 knee = new Vector3(side * out_ * 0.6f, 0.26f, z * 1.4f), foot = new Vector3(side * out_, -0.33f, z * 1.9f);
                    mesh.Tube(new Vector3(0f, 0f, z), knee, 0.04f, 0.032f, skin, 6).Tube(knee, foot, 0.034f, 0.012f, dark, 6).Tube(foot, foot + new Vector3(side * 0.05f, -0.01f, 0.03f), 0.012f, 0.002f, claw, 5);
                }
                return mesh;
            }
            leftLeg = Part(Legs(-1f), "Left Legs", new Vector3(-0.18f, 0.34f, 0f));
            rightLeg = Part(Legs(1f), "Right Legs", new Vector3(0.18f, 0.34f, 0f));
        }

        #endregion

        #region Minds

        public override void Think()
        {
            if (Time.time < lookAt || RaysLeft <= 0)
            {
                if (act != Act.Cling && act != Act.Charge && kind != ToyMonsterKind.Watcher)
                    base.Think();
                return;
            }
            lookAt = Time.time + 0.1f;
            PickPrey();
            lit = ToyLamp.Lights(Center);
            litFor = lit ? litFor + 0.1f : 0f;
            watched = (kind == ToyMonsterKind.Watcher || kind == ToyMonsterKind.Statue) && Watched();
            unseenFor = watched ? 0f : unseenFor + 0.1f;

            switch (kind)
            {
                case ToyMonsterKind.Zombies:
                    speedScale = ToyHunters.SpeedScale * (lit ? 0.3f : mode == Mode.Wander ? 0.35f : 1f);
                    break;
                case ToyMonsterKind.Statue:
                    bool still = watched || lit;
                    if (still && !frozen && SeesPlayer && (prey.Head - Position).magnitude < 6f)
                        ToyWorld.Play("stone", Center, 0.8f, share: Share);
                    frozen = still;
                    speedScale = ToyHunters.SpeedScale;
                    break;
                case ToyMonsterKind.Watcher:
                    Stalk();
                    return;
                case ToyMonsterKind.Dropper:
                    Lurk();
                    break;
                case ToyMonsterKind.Brute:
                    Rage();
                    break;
            }

            if (act != Act.Cling && act != Act.Charge)
                base.Think();
        }

        // Never seen moving. While you look away it steps closer, and a flashlight held on it sends it off.
        private void Stalk()
        {
            Vector3 way = prey.Head - Position;
            float distance = way.magnitude;
            seenOnce |= watched;
            if (litFor > 1.3f || prey.Safe && distance < 8f)
            {
                litFor = 0f;
                ToyWorld.Play("static", Center, 0.5f, 1.4f, share: Share);
                for (int i = 0; i < 6; i++)
                    ToyWorld.Puff(Center + Random.insideUnitSphere * 0.5f, Vector3.up, new Color(0.05f, 0.05f, 0.06f, 0.9f), 1.2f, 0.7f);
                Relocate(16f, 28f);
                unseenFor = -3f;
                return;
            }

            if (watched || unseenFor < 1.1f / Mathf.Max(0.4f, ToyHunters.SpeedScale) || prey.Safe)
                return;
            unseenFor = 0f;

            if (distance > keepRange)
            {
                Relocate(10f, 20f);
                return;
            }

            if (distance < 2.4f)
            {
                Place(new Vector3(prey.Head.x, Position.y, prey.Head.z) - Vector3.ProjectOnPlane(way, Vector3.up).normalized * 0.8f);
                return;
            }

            float next = Mathf.Max(1.6f, distance * 0.72f);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector3 side = Quaternion.Euler(0f, Random.Range(-50f, 50f) * Mathf.Min(1f, attempt + 0.5f), 0f) * Vector3.ProjectOnPlane(-way, Vector3.up).normalized;
                Vector3 spot = prey.Head + side * next;
                if (Blocked(prey.Head, spot) || !Ray(spot, Vector3.down, out RaycastHit floor, 8f) || floor.normal.y < 0.6f)
                    continue;
                if (Vector3.Angle(prey.Look, side) < 55f)
                    continue;
                Place(floor.point);
                return;
            }

            if (distance > 6f || Blocked(Eye, prey.Head))
                Relocate(next, next + 6f);
        }

        private void Lurk()
        {
            speedScale = ToyHunters.SpeedScale;
            switch (act)
            {
                case Act.Cling:
                    Vector3 flat = Vector3.ProjectOnPlane(prey.Head - Position, Vector3.up);
                    bool roof = Ray(new Vector3(Position.x, Mathf.Max(prey.Head.y, Position.y - 6f), Position.z), Vector3.up, out _, 14f);
                    if (litFor > 0.5f)
                    {
                        act = Act.Drop;
                        stunnedUntil = Time.time + 3f;
                        ToyWorld.Play("screech", Center, share: Share);
                    }
                    else if (!roof || flat.magnitude < 1.1f && !prey.Safe && !Blocked(Center, prey.Head))
                    {
                        act = Act.Drop;
                        if (roof)
                            ToyWorld.Play("screech", Center, 0.9f, 1.2f, share: Share);
                    }
                    break;
                case Act.Hunt:
                    if (Time.time > actUntil && Grounded && Ray(Position + Vector3.up * 0.8f, Vector3.up, out RaycastHit ceiling, 12f) && ceiling.distance > 1.4f)
                    {
                        Leap(ceiling.point + Vector3.down * 0.75f, 0f, 0.3f + ceiling.distance * 0.07f);
                        act = Act.Cling;
                    }
                    break;
            }
        }

        private void Rage()
        {
            float distance = (prey.Head - Position).magnitude;
            speedScale = ToyHunters.SpeedScale * (Time.time < resistUntil ? 1.5f : 1f);
            if (litFor > 0.25f && Time.time > resistUntil)
            {
                blinded = Time.time + 2f;
                stunnedUntil = Mathf.Max(stunnedUntil, blinded);
                resistUntil = Time.time + 9f;
                act = Act.None;
                ToyWorld.Play("roar", Center, 1f, 1.25f, share: Share);
            }

            switch (act)
            {
                case Act.None:
                    if (SeesPlayer && !prey.Safe && Time.time > actUntil && Time.time > stunnedUntil && distance > 4.5f && distance < 18f && Mathf.Abs(prey.Head.y - Position.y) < 3f)
                    {
                        act = Act.WindUp;
                        actUntil = Time.time + 1.1f;
                        stunnedUntil = actUntil;
                        ToyWorld.Play("roar", Center, 1f, 0.8f, share: Share);
                        ToyWorld.Shake(Center, 0.5f, 20f);
                    }
                    break;
                case Act.WindUp:
                    if (Time.time < actUntil)
                        break;
                    act = Act.Charge;
                    actUntil = Time.time + 2.6f;
                    chargeWay = Vector3.ProjectOnPlane(prey.Head - Position, Vector3.up).normalized;
                    break;
                case Act.Dazed:
                    if (Time.time > actUntil)
                    {
                        act = Act.None;
                        actUntil = Time.time + 2f;
                    }
                    break;
            }
        }

        #endregion

        public override void Move(float delta)
        {
            if (kind == ToyMonsterKind.Watcher)
            {
                if (!watched || (prey.Head - Position).magnitude > 5f)
                    FacePlayer(delta);
                transform.position = Position;
                return;
            }

            if (kind == ToyMonsterKind.Dropper && !Airborne)
            {
                if (act == Act.Cling)
                {
                    Crawl(delta);
                    return;
                }
                if (act == Act.Drop)
                {
                    base.Move(delta);
                    if (Grounded)
                    {
                        act = Act.Hunt;
                        actUntil = Time.time + 7f;
                        ToyWorld.Play("step", Position, share: Share);
                    }
                    return;
                }
            }

            if (act == Act.Charge)
            {
                Charge(delta);
                return;
            }

            base.Move(delta);
        }

        private void Crawl(float delta)
        {
            Vector3 flat = Vector3.ProjectOnPlane(prey.Head - Position, Vector3.up);
            Vector3 way = prey.Safe ? -flat.normalized : flat.normalized;
            float step = flat.magnitude > 0.4f || prey.Safe ? 3.8f * speedScale * delta : 0f;
            Vector3 next = Position + way * step;
            Vector3 from = next + Vector3.down * 0.6f;
            if (Ball(Position + Vector3.up * 0.2f, 0.25f, way, out RaycastHit wall, step + 0.3f))
            {
                Vector3 along = Vector3.Cross(wall.normal, Vector3.up).normalized;
                next = Position + along * (Mathf.Sign(Vector3.Dot(along, way)) * step);
                from = next + Vector3.down * 0.6f;
            }
            if (Ray(from, Vector3.up, out RaycastHit roof, 6f))
            {
                next.y = Mathf.MoveTowards(Position.y, roof.point.y - 0.72f, 8f * delta);
                velocity = (next - Position) / Mathf.Max(delta, 0.001f);
                Position = next;
            }
            else
                velocity = Vector3.zero;
            Face(way, delta);
            transform.position = Position;
        }

        private void Charge(float delta)
        {
            Vector3 want = Vector3.ProjectOnPlane(prey.Head - Position, Vector3.up).normalized;
            chargeWay = Vector3.RotateTowards(chargeWay, want, 0.6f * delta, 0f);
            float step = 11f * ToyHunters.SpeedScale * delta;
            bool wall = Ball(Position + Vector3.up * (radius + 0.6f), radius * 0.8f, chargeWay, out RaycastHit hit, step + 0.15f);
            bool ground = Ray(Position + chargeWay * step + Vector3.up * 0.8f, Vector3.down, out RaycastHit floor, 2.4f);
            if (wall || !ground || Time.time > actUntil || prey.Safe)
            {
                velocity = Vector3.zero;
                act = Act.Dazed;
                actUntil = Time.time + (wall ? 2.6f : 0.9f);
                stunnedUntil = actUntil;
                if (wall)
                {
                    ToyWorld.Play("explosion", hit.point, 0.7f, 1.3f, share: Share);
                    ToyWorld.Shake(hit.point, 0.9f, 18f);
                    ToyWorld.Sparks(hit.point, hit.normal, new Color(0.7f, 0.68f, 0.62f), 18, 5f, 0.07f, 0.9f);
                }
                return;
            }
            Position = new Vector3(floor.point.x, Mathf.Lerp(Position.y, floor.point.y, 0.4f), floor.point.z);
            velocity = chargeWay * 11f;
            Face(chargeWay, delta);
            transform.position = Position;
        }

        public override void Animate(float delta)
        {
            float pace = Mathf.Min(new Vector3(velocity.x, 0f, velocity.z).magnitude, 12f);
            if (!frozen)
                stride += pace * delta * (kind == ToyMonsterKind.Brute ? 1.7f : 3.4f) / size;
            transform.rotation = Quaternion.Euler(0f, Facing, act == Act.Cling ? 180f : 0f);
            if (act == Act.Cling)
                transform.position = Position + Vector3.up * 0.72f;

            Voice();
            if (frozen)
                return;

            float swing = Mathf.Sin(stride), amount = Mathf.Clamp01(pace / 3f), breathe = Mathf.Sin(Time.time * 1.7f + size * 9f);
            body.transform.localPosition = bodyRest + Vector3.up * (Mathf.Abs(Mathf.Cos(stride)) * 0.05f * amount + breathe * 0.008f);

            Vector3 look = Quaternion.Inverse(transform.rotation) * (prey.Head - head.transform.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, -65f, 65f), pitch = Mathf.Clamp(-Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg, -45f, 45f);

            switch (kind)
            {
                case ToyMonsterKind.Watcher:
                    head.transform.localRotation = Quaternion.Euler(pitch, yaw, 12f * Mathf.Sin(Position.x * 3f));
                    leftArm.transform.localRotation = Quaternion.Euler(-4f, 0f, -5f);
                    rightArm.transform.localRotation = Quaternion.Euler(-4f, 0f, 5f);
                    return;
                case ToyMonsterKind.Dropper:
                    head.transform.localRotation = Quaternion.Euler(pitch, yaw * 0.7f, 0f);
                    leftLeg.transform.localRotation = Quaternion.Euler(swing * 14f, swing * 16f, 0f);
                    rightLeg.transform.localRotation = Quaternion.Euler(-swing * 14f, swing * 16f, 0f);
                    return;
            }

            head.transform.localRotation = Quaternion.Euler(pitch, yaw, kind == ToyMonsterKind.Zombies ? 14f * Mathf.Sin(size * 40f) + breathe * 3f : 0f);
            leftLeg.transform.localRotation = Quaternion.Euler(swing * 38f * amount, 0f, 0f);
            rightLeg.transform.localRotation = Quaternion.Euler(-swing * 38f * amount, 0f, 0f);

            Quaternion leftWant = Quaternion.Euler(-swing * 45f * amount, 0f, -8f), rightWant = Quaternion.Euler(swing * 45f * amount, 0f, 8f);
            if (Time.time < blinded || lit && kind == ToyMonsterKind.Zombies)
            {
                leftWant = Quaternion.Euler(-150f, 35f, 0f);
                rightWant = Quaternion.Euler(-150f, -35f, 0f);
            }
            else if (act == Act.WindUp)
            {
                float beat = Mathf.Sin(Time.time * 28f) * 18f;
                leftWant = Quaternion.Euler(-75f + beat, 55f, 0f);
                rightWant = Quaternion.Euler(-75f - beat, -55f, 0f);
            }
            else if (act == Act.Dazed)
            {
                head.transform.localRotation = Quaternion.Euler(20f, Mathf.Sin(Time.time * 5f) * 25f, Mathf.Cos(Time.time * 5f) * 15f);
                leftWant = rightWant = Quaternion.Euler(-12f, 0f, 0f);
            }
            else if (kind == ToyMonsterKind.Zombies && mode == Mode.Chase || kind == ToyMonsterKind.Statue)
            {
                leftWant = Quaternion.Euler(-82f + swing * 9f, 8f, -5f);
                rightWant = Quaternion.Euler(-88f - swing * 9f, -8f, 5f);
            }
            float turn = 1f - Mathf.Exp(-9f * delta);
            leftArm.transform.localRotation = Quaternion.Slerp(leftArm.transform.localRotation, leftWant, turn);
            rightArm.transform.localRotation = Quaternion.Slerp(rightArm.transform.localRotation, rightWant, turn);
            head.transform.localPosition = headRest + Vector3.up * (breathe * 0.01f);
        }

        private void Voice()
        {
            if (kind == ToyMonsterKind.Watcher)
            {
                if (!voice.isPlaying && ToyKit.Sound("static") is AudioClip hiss)
                {
                    voice.clip = hiss;
                    voice.loop = true;
                    voice.Play();
                    SharedSounds.Share(voice, Share);
                }
                float near = Mathf.Clamp01(1f - (ToyPlayer.Head - Position).magnitude / 14f);
                voice.volume = Mathf.MoveTowards(voice.volume, watched ? near * near * 0.8f * ToyWorld.Volume : 0f, Time.deltaTime * 2f);
                return;
            }

            float pace = velocity.magnitude;
            if (kind == ToyMonsterKind.Statue)
            {
                if (!frozen && pace > 1f && Time.time > stepAt)
                {
                    stepAt = Time.time + 0.4f;
                    ToyWorld.Play("stone", Position, 0.5f, 1.2f, share: Share);
                }
                return;
            }

            if (kind == ToyMonsterKind.Brute && Grounded && pace > 0.8f && Time.time > stepAt)
            {
                stepAt = Time.time + (pace > 6f ? 0.24f : 0.62f);
                ToyWorld.Play("step", Position, 1f, 0.8f, share: Share);
                ToyWorld.Shake(Position, pace > 6f ? 0.45f : 0.22f, 16f);
            }

            if (Time.time < growlAt)
                return;
            growlAt = Time.time + Random.Range(3f, 8f) * (mode == Mode.Chase ? 0.5f : 1f);
            voice.loop = false;
            voice.clip = ToyKit.Sound(kind == ToyMonsterKind.Dropper ? "screech" : "growl");
            voice.pitch = kind == ToyMonsterKind.Dropper ? 1.7f : kind == ToyMonsterKind.Brute ? 0.6f : Random.Range(0.85f, 1.25f);
            voice.volume = (kind == ToyMonsterKind.Dropper ? 0.25f : 0.7f) * ToyWorld.Volume;
            voice.Play();
            SharedSounds.Share(voice, Share);
        }

        public override void Hit(ToyHit hit)
        {
            if (PassOn(hit))
                return;
            bool heavy = kind == ToyMonsterKind.Brute || kind == ToyMonsterKind.Statue;
            if (act == Act.Cling && hit.damage > 0f)
                act = Act.Drop;
            float before = stunnedUntil;
            Vector3 speedBefore = velocity;
            base.Hit(hit);
            if (heavy && hit.damage < 90f)
            {
                stunnedUntil = before;
                velocity = speedBefore;
            }
            if (kind == ToyMonsterKind.Watcher && this != null && health > 0f && hit.damage > 20f)
                Relocate(12f, 22f);
        }
    }
}
