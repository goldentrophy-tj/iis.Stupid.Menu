/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbBrewingPlay.cs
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

using iiMenu.Core;
using Photon.Pun;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>What potions do to you, and how they break and swirl.</summary>
    public static class VbBrewingPlay
    {
        private const float Reach = 4f * VbWorld.Cell, CloudWide = 3f * VbWorld.Cell, CloudTime = 30f;

        private sealed class Cloud
        {
            public Vector3 point;
            public VbStack potion;
            public float radius = CloudWide, born, mine, others;
        }

        private static readonly List<Cloud> clouds = new List<Cloud>();
        private static readonly Dictionary<Vector3Int, float> brewing = new Dictionary<Vector3Int, float>();
        private static ParticleSystem swirls;
        private static Scaled speed, jump;
        private static bool on, moved;
        private static string room;
        private static float nextSwirl;

        #region On and off
        public static void Enable()
        {
            if (on)
                return;
            on = true;
            VbBrewing.Hand = () => VbBag.Held;
            VbBrewing.Broke += OnBroke;
            VbWorld.Changed += OnChanged;
            VbWorld.BoxChanged += OnBox;
            VbWorld.Cleared += OnCleared;
            VbData.Items[VbData.SplashPotion].cast = VbData.Items[VbData.LingeringPotion].cast = Throw;
            VbData.Items[VbData.Bucket].cast = Milk;
            VbHud.AddBrewing();
        }

        public static void Disable()
        {
            if (!on)
                return;
            on = false;
            VbBrewing.Broke -= OnBroke;
            VbWorld.Changed -= OnChanged;
            VbWorld.BoxChanged -= OnBox;
            VbWorld.Cleared -= OnCleared;
            OnCleared();
            Slow();
            VbMesh.Sees = false;
            if (swirls == null)
                return;
            Material paint = swirls.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Object.Destroy(paint.mainTexture);
            Object.Destroy(paint);
            Object.Destroy(swirls.gameObject);
            swirls = null;
        }

        private static void OnCleared()
        {
            clouds.Clear();
            brewing.Clear();
        }

        /// <summary>You move as you did without potions.</summary>
        private static void Slow()
        {
            if (!moved || References.Player == null)
                return;
            moved = false;
            References.Player.maxJumpSpeed = speed.Back(References.Player.maxJumpSpeed);
            References.Player.jumpMultiplier = jump.Back(References.Player.jumpMultiplier);
        }
        #endregion

        public static void Update()
        {
            if (!on)
                return;
            VbEffects effects = VbPlayer.Body.Effects;
            if (!VbPlayer.Alive)
                effects.Clear();
            string now = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
                Slow();
            room = now;
            Move(effects);
            VbMesh.Sees = effects.Has(VbEffect.NightVision) > 0;
            if (!VbTiles.Ready)
                return;
            bool swirl = Time.time >= nextSwirl;
            if (swirl)
                nextSwirl = Time.time + 0.1f;
            if (swirl && effects.Any)
                Around(effects);
            for (int i = clouds.Count - 1; i >= 0; i--)
                if (!Linger(clouds[i], swirl))
                    clouds.RemoveAt(i);
        }

        private static void Move(VbEffects effects)
        {
            int leap = effects.Has(VbEffect.JumpBoost);
            // Minecraft jumps with 0.42, and 0.1 more for each level
            float factor = (1f + 0.2f * effects.Has(VbEffect.Speed)) * (1f - 0.15f * effects.Has(VbEffect.Slowness)) * (1f + leap * 0.1f / 0.42f);
            if (Mathf.Approximately(factor, 1f))
                Slow();
            else
            {
                moved = true;
                References.Player.maxJumpSpeed = speed.Times(References.Player.maxJumpSpeed, factor);
                References.Player.jumpMultiplier = jump.Times(References.Player.jumpMultiplier, factor);
            }
            float fall = -ToyPlayer.Velocity.y;
            if (fall > 0f && effects.Has(VbEffect.SlowFalling) > 0)
                // An eighth of the gravity is left
                ToyPlayer.Push(Vector3.up * Mathf.Min(fall, -Physics.gravity.y * 0.875f * Time.deltaTime));
        }

        #region Drinking and throwing
        internal static bool Drinks(VbItem item) => item != null && (item.id == VbData.Potion || item.id == VbData.MilkBucket);

        internal static void Swallow(VbStack stack)
        {
            VbEffects effects = VbPlayer.Body.Effects;
            if (stack.id == VbData.MilkBucket)
                effects.Clear();
            else if (stack.id == VbData.SpiderEye)
                effects.Add(VbEffect.Poison, 1, 5f);
            else if (stack.id == VbData.Pufferfish)
                effects.Add(VbEffect.Poison, 2, 60f);
            else if (VbBrewing.Does(stack, out VbEffect effect, out int level, out float seconds))
                Apply(effect, level, seconds, 1f);
        }

        /// <summary>The damage of a hit with your hand or this tool.</summary>
        internal static float Blow(float damage) => Mathf.Max(0f, damage + 3f * VbPlayer.Body.Effects.Has(VbEffect.Strength) - 4f * VbPlayer.Body.Effects.Has(VbEffect.Weakness));

        private static bool Throw()
        {
            VbStack potion = VbPlayer.IsCreative ? VbBag.Held.With(1) : VbBag.TakeHeld();
            VbPlayer.Hurl(potion);
            VbSounds.Play("swing", ToyPlayer.Head, 0.5f);
            return true;
        }

        private static bool Milk()
        {
            VbMob cow = VbPlayer.Facing();
            if (cow == null || cow.Kind != VbMobKind.Cow || cow.Dying)
                return false;
            if (!VbPlayer.IsCreative)
                VbBag.TakeHeld();
            VbBag.Give(new VbStack(VbData.MilkBucket));
            VbSounds.Play("bottle_fill", cow.Center, 0.7f);
            return true;
        }
        #endregion

        #region Potions that broke
        private static int Amount(VbEffect effect, int level, float power) => (int)(power * ((effect == VbEffect.Healing ? 2 : 3) << level) + 0.5f);

        private static void Apply(VbEffect effect, int level, float seconds, float power)
        {
            VbBody body = VbPlayer.Body;
            if (!body.Alive)
                return;
            if (effect == VbEffect.Healing)
                body.Health = Mathf.Min(VbBody.Most, body.Health + Amount(effect, level, power));
            else if (effect == VbEffect.Harming)
                VbPlayer.Hurt(Amount(effect, level, power), "magic", Vector3.zero, false);
            else if (seconds * power > 1f)
                body.Effects.Add(effect, level, seconds * power);
        }

        private static Vector3 Me => ToyPlayer.Head + Vector3.down * (0.2f * ToyPlayer.Scale);

        private static void OnBroke(Vector3 point, VbStack potion)
        {
            VbSounds.Play("potion_break", point, 0.8f);
            Burst(point, VbBrewing.ColorOf(potion));
            if (potion.id == VbData.LingeringPotion)
            {
                clouds.Add(new Cloud { point = point + Vector3.down * (VbWorld.Cell * 0.4f), potion = potion, born = Time.time, mine = Time.time + 0.5f, others = Time.time + 0.5f });
                return;
            }
            float near = 1f - (Me - point).magnitude / Reach;
            if (near > 0f && VbBrewing.KindOf(potion) == 0)
                VbPlayer.Body.Burning = 0f;
            if (!VbBrewing.Does(potion, out VbEffect effect, out int level, out float seconds))
                return;
            if (near > 0f)
                Apply(effect, level, seconds, near);
            foreach (VbMob mob in VbMobs.All.ToArray())
                Treat(mob, effect, level, 1f - Mathf.Max(0f, (mob.Center - point).magnitude - mob.Sort.radius) / Reach);
        }

        /// <summary>Host only. Healing and harming also work on creatures, the other way around for undead ones.</summary>
        private static void Treat(VbMob mob, VbEffect effect, int level, float power)
        {
            if (!VbWorld.Hosting || power <= 0f || effect < VbEffect.Healing || mob.Dying || mob.Gone || mob.Kind == VbMobKind.EnderDragon)
                return;
            bool undead = VbMobs.Edge(VbMagic.With(0, VbSpell.Smite, 1), mob.Kind) > 0f, heals = effect == VbEffect.Healing != undead;
            int amount = Amount(heals ? VbEffect.Healing : VbEffect.Harming, level, power);
            if (heals)
                mob.Health = Mathf.Min(mob.Sort.health, mob.Health + amount);
            else
                mob.Hurt(amount, Vector3.zero, null);
        }

        /// <summary>False when nothing is left of it. Everyone runs their own, with the same numbers as Minecraft.</summary>
        private static bool Linger(Cloud cloud, bool swirl)
        {
            cloud.radius -= CloudWide / CloudTime * Time.deltaTime;
            if (cloud.radius < 0.5f * VbWorld.Cell || Time.time > cloud.born + CloudTime)
                return false;
            if (swirl)
                for (int i = 0; i < 6; i++)
                {
                    Vector2 off = Random.insideUnitCircle * cloud.radius;
                    Swirl(cloud.point + new Vector3(off.x, 0f, off.y), Vector3.up * 0.1f, VbBrewing.ColorOf(cloud.potion), Random.Range(0.5f, 1f));
                }
            bool Inside(Vector3 at, float tall) => Mathf.Abs(at.y - cloud.point.y) < tall && new Vector2(at.x - cloud.point.x, at.z - cloud.point.z).sqrMagnitude < cloud.radius * cloud.radius;
            if (!VbBrewing.Does(cloud.potion, out VbEffect effect, out int level, out float seconds))
                return true;
            if (Time.time >= cloud.mine && VbPlayer.Alive && Inside(Me, VbWorld.Cell + 0.3f * ToyPlayer.Scale))
            {
                cloud.mine = Time.time + 1f;
                cloud.radius -= 0.5f * VbWorld.Cell;
                Apply(effect, level, seconds, effect >= VbEffect.Healing ? 0.5f : 0.25f);
            }
            if (Time.time >= cloud.others)
            {
                cloud.others = Time.time + 1f;
                foreach (VbMob mob in VbMobs.All.ToArray())
                    if (Inside(mob.Center, VbWorld.Cell + mob.Sort.radius))
                        Treat(mob, effect, level, 0.5f);
            }
            return true;
        }
        #endregion

        #region Swirls and sounds
        private static void Swirl(Vector3 at, Vector3 velocity, Color32 color, float life)
        {
            if (!VbTiles.Ready)
                return;
            if (swirls == null)
            {
                VbMusicPlay.Puff(ref swirls, VbBrewing.Swirls, 400);
                ParticleSystem.TextureSheetAnimationModule sheet = swirls.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = sheet.numTilesY = 2;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0.999f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            }
            float shade = Random.Range(0.75f, 1f);
            swirls.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startLifetime = life, startSize = Random.Range(0.1f, 0.2f) * VbWorld.Cell * 2f, startColor = new Color32((byte)(color.r * shade), (byte)(color.g * shade), (byte)(color.b * shade), 255) }, 1);
        }

        private static void Around(VbEffects effects)
        {
            int count = 0, pick = Random.Range(0, VbEffects.Timed);
            while (effects.Left[pick] <= 0f && count++ < VbEffects.Timed)
                pick = (pick + 1) % VbEffects.Timed;
            if (effects.Has(VbEffect.Invisibility) > 0 && Random.value > 0.14f)
                return;
            Vector2 off = Random.insideUnitCircle * (0.3f * ToyPlayer.Scale);
            Swirl(ToyPlayer.Head + new Vector3(off.x, Random.Range(-0.55f, 0f) * ToyPlayer.Scale, off.y), Vector3.up * 0.15f, VbBrewing.ColorOf((VbEffect)pick), Random.Range(0.5f, 1.2f));
        }

        private static void Burst(Vector3 point, Color32 color)
        {
            for (int i = 0; i < 60; i++)
            {
                Vector2 way = Random.insideUnitCircle * (4f * VbWorld.Cell);
                Swirl(point + new Vector3(way.x * 0.1f, 0.3f * VbWorld.Cell, way.y * 0.1f), new Vector3(way.x, Random.Range(0.1f, 1f), way.y), color, Random.Range(0.4f, 1.2f));
            }
        }

        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            if (VbWorld.Block(before) != VbData.Cauldron || VbWorld.Block(now) != VbData.Cauldron)
                return;
            int more = VbWorld.Meta(now) - VbWorld.Meta(before);
            bool lava = VbWorld.Meta(now) == VbBrewing.LavaFull || VbWorld.Meta(before) == VbBrewing.LavaFull;
            VbSounds.Play(lava || Mathf.Abs(more) > 1 ? "splash" : more > 0 ? "bottle_empty" : "bottle_fill", VbWorld.Middle(cell), 0.7f);
        }

        /// <summary>A stand that was almost done and is not at work now has finished.</summary>
        private static void OnBox(Vector3Int cell)
        {
            if (VbWorld.Block(VbWorld.Get(cell)) != VbData.BrewingStand || !VbWorld.Boxes.TryGetValue(cell, out VbBox box))
                return;
            if (brewing.TryGetValue(cell, out float cook) && cook > VbWorld.CookTime * 0.9f && box.cook <= 0f)
                VbSounds.Play("brew", VbWorld.Middle(cell), 0.8f);
            brewing[cell] = box.cook;
        }
        #endregion
    }

    public static partial class VbHud
    {
        private const float Small = 32f;
        private static readonly int[] bubbles = { 29, 24, 20, 16, 11, 6, 0 };
        private static VbPaint effects;
        private static RectTransform corner;
        private static int effectsShown, effectsBag;
        private static float toldAt;

        internal static void AddBrewing()
        {
            Windows[VbData.BrewingStand] = ("", DrawBrewing);
            VbData.Blocks[VbData.BrewingStand].opens = cell =>
            {
                OpenBox(cell);
                return true;
            };
        }

        #region The brewing stand
        private static void DrawBrewing(float left)
        {
            VbWorld.Boxes.TryGetValue(firstBox, out VbBox inside);
            void Place(int slot, float x, float y, RectInt? empty) => Slot(left + x - 1f, Top + y - 1f, inside != null ? inside.slots[slot] : default, one => PressBox(slot, one), null, empty);
            bag.Text("Brewing Stand", left + 88f, Top + 6f, ink, 0.5f, false);
            Place(0, 56f, 51f, VbTiles.NoBottle);
            Place(1, 79f, 58f, VbTiles.NoBottle);
            Place(2, 102f, 51f, VbTiles.NoBottle);
            Place(3, 79f, 17f, null);
            Place(4, 17f, 17f, VbTiles.NoPowder);
            bag.Part(VbTiles.Pipes, left + 72f, Top + 33f);
            bag.Part(VbTiles.Coil, left + 33f, Top + 28f);
            bag.Part(VbTiles.BubblesBack, left + 63f, Top + 14f);
            bag.Part(VbTiles.Heater, left + 60f, Top + 43f);
            bag.Part(VbTiles.BrewBack, left + 97f, Top + 16f);
            int fuel = inside == null ? 0 : Mathf.Clamp(Mathf.CeilToInt(inside.burn * 18f / VbBrewing.Fuel), 0, 18);
            if (fuel > 0)
                bag.Part(Cut(VbTiles.BrewFuel, 0, 0, fuel, 4), left + 60f, Top + 44f);
            float done = Brewed(inside);
            if (done <= 0f)
                return;
            int arrow = (int)(28f * done), high = bubbles[(int)(Time.time * 10f) % bubbles.Length];
            if (arrow > 0)
                bag.Part(Cut(VbTiles.Brew, 0, 0, 9, arrow), left + 97f, Top + 16f);
            if (high > 0)
                bag.Part(Cut(VbTiles.Bubbles, 0, 29 - high, 12, high), left + 63f, Top + 14f + 29f - high);
        }

        /// <summary>How far it is, 0 to 1. Who does not host hears of it once a second and counts on.</summary>
        private static float Brewed(VbBox inside) => inside == null || inside.cook <= 0f ? 0f : Mathf.Clamp01(inside.cook / VbWorld.CookTime + (VbWorld.Hosting ? 0f : Mathf.Min(1.5f, Time.time - toldAt) / VbBrewing.BrewTime));

        private static bool Boils()
        {
            if (kind != VbData.BrewingStand || !VbWorld.Boxes.TryGetValue(firstBox, out VbBox inside) || inside.cook <= 0f)
                return false;
            int beat = (int)(Time.time * 10f);
            bool news = beat != heat;
            heat = beat;
            return news;
        }
        #endregion

        #region Effects
        private static string TimeLeft(float left) => VbBrewing.TimeOf(Mathf.Ceil(left));

        private static void RefreshEffects(bool parts)
        {
            if (corner == null)
            {
                bool vr = canvas.renderMode == RenderMode.WorldSpace;
                corner = Group("Effects", vr ? 0.5f : 1f, vr ? 250f : 0f);
                if (vr)
                    corner.anchoredPosition = new Vector2(500f, 250f);
                else
                    corner.anchorMin = corner.anchorMax = Vector2.one;
                effects = new VbPaint(corner, vr ? Unit : 1f, 0f, uiMaterial, textMaterial);
                effectsShown = 0;
            }
            if (corner.gameObject.activeSelf == IsOpen)
                corner.gameObject.SetActive(!IsOpen);
            VbEffects on = VbPlayer.Body.Effects;
            int state = effects.missing ? (int)Time.time : parts ? 1 : 2;
            for (int i = 0; i < VbEffects.Timed; i++)
                state = Mix(state, on.Left[i] <= 0f ? 0 : Blinks(on.Left[i]) ? 1 : 2);
            if (!Changed(ref effectsShown, state))
                return;
            effects.Begin();
            int good = 0, bad = 0;
            for (int i = 0; i < VbEffects.Timed; i++)
            {
                if (on.Left[i] <= 0f)
                    continue;
                bool harms = VbBrewing.Bad((VbEffect)i);
                float x = -25f * (harms ? ++bad : ++good), y = harms ? 27f : 1f;
                effects.Part(VbTiles.EffectFrame, x, y);
                if (!Blinks(on.Left[i]))
                    effects.Item(new VbStack(VbBrewing.Icon((VbEffect)i)), x + 4f, y + 4f);
            }
            effects.End();
        }

        /// <summary>In the last ten seconds it comes and goes.</summary>
        private static bool Blinks(float left) => left < 10f && (int)(left * 4f) % 2 == 1;

        private static bool EffectsMoved()
        {
            if (box.HasValue)
                return false;
            int state = 1;
            foreach (float left in VbPlayer.Body.Effects.Left)
                state = Mix(state, Mathf.CeilToInt(left));
            return Changed(ref effectsBag, state);
        }

        /// <summary>Next to the window of the bag, with names when there is room for them.</summary>
        private static void DrawEffects()
        {
            if (box.HasValue)
                return;
            VbEffects on = VbPlayer.Body.Effects;
            int count = on.Left.Count(left => left > 0f);
            bool names = !VbPlayer.Vr && (Screen.width / (float)BagZoom - Wide) * 0.5f >= 126f;
            float y = Top, step = count > 5 ? 132f / (count - 1) : 33f, wide = names ? 120f : Small;
            for (int i = 0; i < VbEffects.Timed; i++)
            {
                if (on.Left[i] <= 0f)
                    continue;
                Rect area = new Rect(Wide + 2f, y, wide, Small);
                Plate(VbTiles.EffectPlate, area.x, area.y, area.width, area.height, 4);
                bag.Item(new VbStack(VbBrewing.Icon((VbEffect)i)), area.x + (names ? 7f : 8f), area.y + 8f);
                string name = VbBrewing.NameOf((VbEffect)i, on.Level[i]), time = TimeLeft(on.Left[i]);
                if (names)
                {
                    bag.Text(name, area.x + 28f, area.y + 6f, white, 0f);
                    bag.Text(time, area.x + 28f, area.y + 16f, new Color32(127, 127, 127, 255), 0f);
                }
                else
                    hits.Insert(0, new Hit { area = area, lines = new[] { (name, white), (time, grey) } });
                y += step;
            }
        }
        #endregion
    }
}
