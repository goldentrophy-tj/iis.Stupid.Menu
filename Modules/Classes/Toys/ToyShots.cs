/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyShots.cs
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
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Toys
{
    public enum ToyEnd : byte { Quiet, Small, Hole, Nuke }

    /// <summary>Rockets, grenades, plasma, charges and black holes in flight.</summary>
    public static class ToyShots
    {
        private const int Most = 60;
        private const float HoleSeconds = 4f, HoleReach = 9f;

        private sealed class Shot
        {
            public ToyWeapon weapon;
            public ToyShotSpec spec;
            public GameObject visual;
            public Vector3 position, velocity, anchorPoint, spin;
            public Transform anchor;
            public bool stuck, hadAnchor, waiting;
            public int owner;
            public ushort id;
            public float age, holeAge, beepAt, trailAt, pullAt, burnUntil;
            public Quaternion anchorTurn;
        }

        private static readonly List<Shot> shots = new List<Shot>();
        private static AudioSource holeSound;

        public static int Charges
        {
            get
            {
                int count = 0;
                foreach (Shot shot in shots)
                    if (shot.spec.remote && shot.owner == 0)
                        count++;
                return count;
            }
        }

        public static void Disable() => RemoveFrom(0);

        /// <summary>Removes the shots of one player. Your own are 0.</summary>
        public static void RemoveFrom(int owner)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
                if (shots[i].owner == owner)
                    Remove(i);
            if (shots.Count > 0)
                return;
            ToyWorld.Tick -= Update;
            if (holeSound != null)
                Object.Destroy(holeSound.gameObject);
            holeSound = null;
        }

        private static string Share(Shot shot) => shot.owner == 0 ? SharedSounds.Toys : null;

        public static int CountOf(int owner)
        {
            int count = 0;
            foreach (Shot shot in shots)
                if (shot.owner == owner)
                    count++;
            return count;
        }

        /// <summary>A friend's shot came to its end. Only the look of it happens here, since the friend works out what it hit.</summary>
        public static void EndGuest(int owner, ushort id, Vector3 position, ToyEnd how)
        {
            int index = shots.FindIndex(shot => shot.owner == owner && shot.id == id);
            if (index < 0)
                return;
            Shot found = shots[index];
            found.position = position;
            if (how == ToyEnd.Hole)
            {
                found.holeAge = 0.001f;
                return;
            }
            Remove(index);
            if (how == ToyEnd.Nuke)
                Mushroom(position);
            else if (how == ToyEnd.Small)
                Splash(found);
        }

        public static void Launch(ToyWeapon weapon, Vector3 position, Quaternion rotation, Vector3 velocity, float scale)
        {
            ushort id = ToyNet.NextId();
            Launch(weapon, position, rotation, velocity, scale, 0, id);
            ToyNet.Launched(id, weapon, position, rotation, velocity, scale);
        }

        public static void Launch(ToyWeapon weapon, Vector3 position, Quaternion rotation, Vector3 velocity, float scale, int owner, ushort id)
        {
            ToyWorld.Tick -= Update;
            ToyWorld.Tick += Update;
            if (CountOf(owner) >= Most)
                Remove(shots.FindIndex(shot => shot.owner == owner));

            ToyShotSpec spec = weapon.shot;
            GameObject visual;
            if (spec.arrow > 0)
                KeepArrows(owner);
            if (weapon.fire == ToyFire.Throw || spec.arrow > 0)
            {
                ToyMesh mesh = new ToyMesh();
                weapon.build(mesh);
                visual = mesh.Make("iiMenu_Shot", ToyWorld.Root);
                visual.transform.localScale = Vector3.one * scale;
            }
            else if (spec.trail)
            {
                visual = new ToyMesh().Tube(new Vector3(0f, 0f, -0.16f), new Vector3(0f, 0f, 0.08f), 0.03f, 0.03f, ToyKit.Rgb(236, 240, 244)).Tube(new Vector3(0f, 0f, 0.08f), new Vector3(0f, 0f, 0.17f), 0.03f, 0.004f, ToyKit.Rgb(214, 52, 46))
                    .Box(new Vector3(0f, 0f, -0.14f), new Vector3(0.13f, 0.008f, 0.06f), ToyKit.Rgb(38, 40, 46)).Box(new Vector3(0f, 0f, -0.14f), new Vector3(0.008f, 0.13f, 0.06f), ToyKit.Rgb(38, 40, 46)).Make("iiMenu_Shot", ToyWorld.Root);
                visual.transform.localScale = Vector3.one * scale;
            }
            else
            {
                Color32 color = spec.bounce >= 0f ? ToyKit.Rgb(252, 204, 56) : spec.hole ? ToyKit.Rgb(24, 8, 40) : (Color32)Color.Lerp(weapon.color, Color.white, 0.45f);
                visual = new ToyMesh().Ball(Vector3.zero, Vector3.one, color, 6, 9, spec.bounce < 0f).Make("iiMenu_Shot", ToyWorld.Root);
                visual.transform.localScale = Vector3.one * (spec.size * scale);
                if (spec.bounce < 0f)
                {
                    MeshRenderer halo = ToyKit.Quad("Halo", visual.transform, ToyKit.Glow);
                    halo.transform.localScale = Vector3.one * 6f;
                    MaterialPropertyBlock tint = new MaterialPropertyBlock();
                    tint.SetColor("_BaseColor", weapon.color);
                    halo.SetPropertyBlock(tint);
                }
            }

            visual.transform.SetPositionAndRotation(position, rotation);
            shots.Add(new Shot { weapon = weapon, spec = spec, visual = visual, position = position, velocity = velocity, spin = weapon.fire == ToyFire.Throw ? Random.insideUnitSphere * 400f : Vector3.zero, owner = owner, id = id });
        }

        public static void Detonate()
        {
            float wait = 0f;
            for (int i = shots.Count - 1; i >= 0; i--)
                if (shots[i].spec.remote && shots[i].owner == 0)
                {
                    Shot shot = shots[i];
                    shot.spec = new ToyShotSpec { sticky = true, blast = shot.spec.blast, size = shot.spec.size, fuse = shot.age + wait };
                    wait += 0.15f;
                }
        }

        private static void Remove(int index)
        {
            if (shots[index].owner == 0)
                ToyNet.ShotEnded(shots[index].id, shots[index].position, ToyEnd.Quiet);
            if (shots[index].visual != null)
                Object.Destroy(shots[index].visual);
            shots.RemoveAt(index);
        }

        private static void Update(float delta)
        {
            bool hole = false;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                if (i >= shots.Count)
                    continue;
                Shot shot = shots[i];
                if (shot.holeAge > 0f)
                {
                    hole = true;
                    if (PullHole(shot, delta))
                        continue;
                    if (shot.owner == 0)
                        End(i, shot);
                    else
                        Remove(i);
                    continue;
                }

                shot.age += delta;
                if (shot.spec.arrow > 0 && shot.owner >= 0 && (shot.age >= shot.spec.fuse || shot.anchor != null && shot.anchor.TryGetComponent(out ToyProp prop) && prop.Hidden))
                {
                    Remove(i);
                    continue;
                }
                // Nobody says where a shot of a minigame ended, so it ends by itself
                if (shot.owner < 0 && shot.age >= shot.spec.fuse)
                {
                    EndRoundShot(i, shot);
                    continue;
                }
                // A friend's shot waits here for the friend to say where it ended
                if (shot.owner != 0 && shot.age > shot.spec.fuse + 1.5f)
                {
                    Remove(i);
                    continue;
                }
                if (shot.waiting || shot.owner != 0 && shot.age >= shot.spec.fuse)
                    continue;
                if (shot.age >= shot.spec.fuse)
                {
                    Finish(i, shot);
                    continue;
                }

                if (!shot.stuck)
                {
                    if (Fly(shot, delta, out bool impact) && impact)
                    {
                        if (shot.owner == 0)
                            Finish(i, shot);
                        else if (shot.owner < 0)
                            EndRoundShot(i, shot);
                        else
                        {
                            shot.waiting = true;
                            shot.age = Mathf.Max(shot.age, shot.spec.fuse - 0.5f);
                        }
                        continue;
                    }
                }
                else if (shot.hadAnchor)
                {
                    if (shot.anchor == null)
                    {
                        shot.stuck = shot.hadAnchor = false;
                        shot.velocity = Vector3.zero;
                    }
                    else
                    {
                        shot.position = shot.anchor.TransformPoint(shot.anchorPoint);
                        if (shot.spec.arrow > 0)
                            shot.visual.transform.rotation = shot.anchor.rotation * shot.anchorTurn;
                    }
                }

                Transform visual = shot.visual.transform;
                visual.position = shot.position;
                if (shot.spec.arrow > 0)
                {
                    Arrow(shot, visual);
                    continue;
                }
                if (shot.spec.trail)
                {
                    if (shot.velocity != Vector3.zero)
                        visual.rotation = Quaternion.LookRotation(shot.velocity);
                    if (Time.time > shot.trailAt)
                    {
                        shot.trailAt = Time.time + 0.02f;
                        ToyWorld.Puff(shot.position - visual.forward * 0.2f, -visual.forward, new Color(1f, 0.7f, 0.3f, 0.9f), 0.16f, 0.12f);
                        ToyWorld.Puff(shot.position - visual.forward * 0.25f, Random.insideUnitSphere * 0.3f, new Color(0.75f, 0.75f, 0.75f, 0.5f), 0.18f, 0.7f);
                    }
                }
                else if (!shot.stuck)
                    visual.Rotate(shot.spin * delta);

                if ((shot.spec.nuke || shot.spec.sticky && !shot.spec.remote) && Time.time > shot.beepAt)
                {
                    float left = shot.spec.fuse - shot.age;
                    shot.beepAt = Time.time + Mathf.Clamp(left * 0.16f, 0.07f, 0.7f);
                    ToyWorld.Play("beep", shot.position, shot.spec.nuke ? 1f : 0.5f, shot.spec.nuke ? 0.8f : 1.3f, share: Share(shot));
                    ToyWorld.Puff(shot.position, Vector3.zero, new Color(1f, 0.2f, 0.15f, 0.9f), 0.25f, 0.1f);
                }
            }

            if (!hole && holeSound != null)
            {
                Object.Destroy(holeSound.gameObject);
                holeSound = null;
            }
        }

        private static bool Fly(Shot shot, float delta, out bool impact)
        {
            impact = false;
            if (!shot.spec.trail || shot.age > 0.1f)
                shot.velocity += Physics.gravity * (shot.spec.gravity * delta);

            float step = shot.velocity.magnitude * delta;
            if (step < 0.0001f)
                return true;

            Vector3 way = shot.velocity.normalized;
            if (!Physics.SphereCast(shot.position, shot.spec.size * 0.6f, way, out RaycastHit hit, step, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore))
            {
                shot.position += way * step;
                if ((shot.position - ToyPlayer.Head).sqrMagnitude > 90000f)
                    shot.age = shot.spec.fuse;
                return true;
            }

            shot.position += way * Mathf.Max(0f, hit.distance - 0.005f);
            IToyTarget target = ToyWorld.TargetOf(hit.collider);

            if (shot.spec.arrow > 0)
            {
                StickArrow(shot, hit, target, way);
                return true;
            }
            if (shot.spec.sticky)
            {
                shot.stuck = true;
                shot.position = hit.point + hit.normal * (shot.spec.size * 0.5f);
                shot.hadAnchor = hit.collider != null && target != null;
                shot.anchor = hit.collider.transform;
                shot.anchorPoint = shot.anchor.InverseTransformPoint(shot.position);
                if (!shot.hadAnchor)
                    shot.visual.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
                ToyWorld.Play("thud", shot.position, 0.4f, 1.5f, share: Share(shot));
                return true;
            }

            if (shot.spec.bounce < 0f || target != null && shot.weapon.fire == ToyFire.Shot)
            {
                impact = true;
                return true;
            }

            shot.velocity = Vector3.Reflect(shot.velocity, hit.normal) * shot.spec.bounce;
            shot.position += hit.normal * 0.01f;
            shot.spin *= 0.6f;
            if (shot.velocity.magnitude > 0.8f)
                ToyWorld.Play("bounce", shot.position, 0.5f, share: Share(shot));
            else if (hit.normal.y > 0.7f)
                shot.velocity = Vector3.zero;
            return true;
        }

        #region Arrows

        private const int MostArrows = 16, MostRopes = 3;

        /// <summary>The oldest arrows go when there are too many.</summary>
        private static void KeepArrows(int owner)
        {
            int count = 0;
            for (int i = shots.Count - 1; i >= 0; i--)
                if (shots[i].owner == owner && shots[i].spec.arrow > 0 && ++count >= MostArrows)
                    Remove(i);
        }

        private static void StickArrow(Shot shot, RaycastHit hit, IToyTarget target, Vector3 way)
        {
            float speed = shot.velocity.magnitude;
            shot.stuck = true;
            shot.position = hit.point + way * (0.05f * shot.visual.transform.localScale.x);
            shot.visual.transform.SetPositionAndRotation(shot.position, Quaternion.LookRotation(way));
            shot.hadAnchor = target != null;
            shot.anchor = target != null ? hit.collider.transform : null;
            if (target != null)
            {
                shot.anchorPoint = shot.anchor.InverseTransformPoint(shot.position);
                shot.anchorTurn = Quaternion.Inverse(shot.anchor.rotation) * shot.visual.transform.rotation;
            }
            ToyWorld.Play("thud", shot.position, 0.5f, 1.5f, share: Share(shot));
            ToyWorld.Sparks(hit.point, hit.normal, new Color(0.9f, 0.8f, 0.6f), 4, 2f, 0.014f, 0.3f);
            if (shot.spec.arrow == 2)
            {
                shot.burnUntil = shot.age + 5f;
                ToyWorld.Light(hit.point, hit.normal, new Color(1f, 0.55f, 0.2f, 0.7f), 1.4f, 0.6f, true);
            }
            else if (shot.spec.arrow == 3 && target == null)
            {
                int ropes = 0;
                for (int i = shots.Count - 1; i >= 0; i--)
                    if (shots[i].owner == shot.owner && shots[i].spec.arrow == 3 && shots[i].stuck && ++ropes > MostRopes)
                        shots[i].age = Mathf.Max(shots[i].age, shots[i].spec.fuse);
                ToyRopes.Hang(shot.visual, shot.position - way * (0.5f * shot.visual.transform.localScale.x));
            }
            if (shot.owner == 0)
                target?.Hit(new ToyHit { point = hit.point, push = way * Mathf.Min(speed * 0.1f, 3f), damage = shot.weapon.damage * Mathf.Min(speed / 30f, 1.3f) });
        }

        private static void Arrow(Shot shot, Transform visual)
        {
            if (!shot.stuck && shot.velocity.sqrMagnitude > 0.01f)
                visual.rotation = Quaternion.LookRotation(shot.velocity);
            if (shot.spec.arrow != 2 || shot.stuck && shot.age > shot.burnUntil || Time.time < shot.trailAt)
                return;
            shot.trailAt = Time.time + (shot.stuck ? 0.06f : 0.03f);
            Vector3 at = shot.position - visual.forward * 0.05f;
            ToyWorld.Puff(at, Vector3.up * 0.7f + Random.insideUnitSphere * 0.15f, new Color(1f, Random.Range(0.35f, 0.7f), 0.15f, 0.9f), shot.stuck ? 0.16f : 0.11f, 0.3f);
            if (!shot.stuck || shot.owner != 0 || shot.anchor == null || Time.time < shot.pullAt)
                return;
            shot.pullAt = Time.time + 0.5f;
            ToyWorld.TargetOf(shot.anchor.GetComponent<Collider>())?.Hit(new ToyHit { point = shot.position, damage = 7f });
        }

        #endregion

        private static bool PullHole(Shot shot, float delta)
        {
            shot.holeAge += delta;
            float grow = Mathf.Clamp01(shot.holeAge * 3f) * Mathf.Clamp01((HoleSeconds - shot.holeAge) * 4f);
            shot.visual.transform.localScale = Vector3.one * (0.35f * grow + 0.02f * Mathf.Sin(shot.holeAge * 30f) + 0.05f);
            shot.visual.transform.position = shot.position;

            if (holeSound == null)
            {
                holeSound = ToyWorld.Speaker("Black Hole", ToyWorld.Root);
                ToyKit.Loop(holeSound, "blackhole");
                SharedSounds.Share(holeSound, Share(shot));
            }
            holeSound.transform.position = shot.position;
            holeSound.volume = grow * ToyWorld.Volume;

            for (int i = 0; i < 2; i++)
            {
                Vector3 from = Random.onUnitSphere * Random.Range(1f, 2.6f);
                ToyWorld.Puff(shot.position + from, Vector3.Cross(from, Vector3.up) * 1.6f - from * 2.2f, new Color(0.6f, 0.3f, 1f, 0.8f), 0.12f, 0.45f);
            }

            if (Time.time > shot.pullAt)
            {
                shot.pullAt = Time.time + 0.1f;
                ToyWorld.Shake(shot.position, 0.15f, 8f);
                for (int i = shot.owner == 0 ? ToyWorld.Targets.Count - 1 : -1; i >= 0; i--)
                {
                    if (i >= ToyWorld.Targets.Count)
                        continue;
                    IToyTarget target = ToyWorld.Targets[i];
                    Vector3 pull = shot.position - target.Center;
                    if (pull.magnitude > HoleReach)
                        continue;
                    target.Hit(new ToyHit { point = target.Center, push = pull.normalized * Mathf.Min(2.4f, 6f / Mathf.Max(1f, pull.magnitude)), damage = pull.magnitude < 1.2f ? 4f : 0f, blast = true });
                }
            }

            return shot.holeAge < HoleSeconds;
        }

        private static void Finish(int index, Shot shot)
        {
            if (!shot.spec.hole)
            {
                End(index, shot);
                return;
            }
            shot.holeAge = 0.001f;
            ToyNet.ShotEnded(shot.id, shot.position, ToyEnd.Hole);
        }

        private static void Splash(Shot shot)
        {
            ToyWorld.Play("thud", shot.position, 0.5f, 1.6f, share: Share(shot));
            ToyWorld.Puff(shot.position, Vector3.zero, shot.weapon.color, 0.6f, 0.15f);
            ToyWorld.Sparks(shot.position, Vector3.zero, shot.weapon.color, 10, 3f);
        }

        private static void EndRoundShot(int index, Shot shot)
        {
            Remove(index);
            if (shot.spec.blast >= 1f)
                ToyWorld.Explode(shot.position, shot.spec.blast, 0f, guest: true);
            else
                Splash(shot);
        }

        private static void End(int index, Shot shot)
        {
            bool small = !shot.spec.nuke && !shot.spec.hole && shot.spec.blast < 1f;
            ToyNet.ShotEnded(shot.id, shot.position, shot.spec.nuke ? ToyEnd.Nuke : small ? ToyEnd.Small : ToyEnd.Quiet);
            shots.RemoveAt(index);
            if (shot.visual != null)
                Object.Destroy(shot.visual);

            if (shot.spec.nuke)
            {
                Nuke(shot.position, shot.spec.blast, shot.weapon.damage);
                return;
            }

            if (shot.spec.hole)
            {
                ToyWorld.Explode(shot.position, 4f, shot.weapon.damage);
                return;
            }

            if (shot.spec.blast >= 1f)
            {
                ToyWorld.Explode(shot.position, shot.spec.blast, shot.weapon.damage);
                return;
            }

            Splash(shot);
            for (int i = ToyWorld.Targets.Count - 1; i >= 0; i--)
                if (i < ToyWorld.Targets.Count && Vector3.Distance(ToyWorld.Targets[i].Center, shot.position) < shot.spec.blast + 0.3f)
                    ToyWorld.Targets[i].Hit(new ToyHit { point = shot.position, push = shot.velocity.normalized * 2f, damage = shot.weapon.damage });
        }

        private static void Nuke(Vector3 position, float radius, float damage)
        {
            ToyWorld.Explode(position, radius, damage, true);
            Mushroom(position);
        }

        private static void Mushroom(Vector3 position)
        {
            Color fire = new Color(1f, 0.55f, 0.18f, 0.95f), smoke = new Color(0.32f, 0.27f, 0.24f, 0.85f);
            for (int burst = 0; burst < 24; burst++)
            {
                float height = burst * 0.7f;
                bool cap = burst > 15;
                int now = burst;
                ToyWorld.Later(burst * 0.09f, () =>
                {
                    Vector3 middle = position + Vector3.up * height;
                    for (int i = 0; i < (cap ? 12 : 4); i++)
                    {
                        Vector3 side = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                        float wide = cap ? Random.Range(1.5f, 6.5f - Mathf.Abs(now - 19) * 0.8f) : Random.Range(0.2f, 1.2f);
                        ToyWorld.Puff(middle + side * wide, side * (cap ? 1.6f : 0.4f) + Vector3.up * 1.2f, Color.Lerp(fire, smoke, Random.value * 0.6f + now / 60f), Random.Range(2.2f, 4.2f), Random.Range(3f, 5f));
                    }
                    ToyWorld.Shake(position, 0.7f, 70f);
                });
            }
            for (int i = 0; i < 40; i++)
            {
                Vector3 side = Quaternion.Euler(0f, i * 9f, 0f) * Vector3.forward;
                ToyWorld.Puff(position + side * 1.5f + Vector3.up * 0.4f, side * 26f, new Color(0.8f, 0.72f, 0.6f, 0.6f), 2.6f, 1.6f);
            }
        }
    }
}
