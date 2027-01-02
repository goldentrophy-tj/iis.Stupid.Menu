/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniArms.cs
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

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>The weapons of the Weapon Sandbox that rounds use, and what the host believes one of them can do.</summary>
    public static class MiniArms
    {
        public sealed class Arm
        {
            public readonly string name;
            /// <summary>The most damage one player can take from it at once, and the most it does in a second.</summary>
            public readonly float burst, second, reach;
            public readonly bool melee;

            public Arm(string name, float burst, float second, float reach = 300f, bool melee = false)
            {
                this.name = name;
                this.burst = burst;
                this.second = second;
                this.reach = reach;
                this.melee = melee;
            }
        }

        public const byte None = 0, Pistol = 1, Smg = 2, Rifle = 3, Shotgun = 4, Sniper = 5, Minigun = 6, Rocket = 7, Laser = 8, Plasma = 9, Railgun = 10, Tesla = 11, Katana = 12, Axe = 13, Bat = 14, EnergySword = 15, Pan = 16, GrenadeLauncher = 17, Knife = 18;

        private static readonly Arm[] all =
        {
            new Arm("None", 0f, 0f, 0f),
            new Arm("Pistol", 24f, 170f),
            new Arm("SMG", 13f, 185f),
            new Arm("Rifle", 27f, 245f),
            new Arm("Shotgun", 117f, 155f),
            new Arm("Sniper", 130f, 130f),
            new Arm("Minigun", 11f, 355f),
            new Arm("Rocket Launcher", 110f, 110f),
            new Arm("Laser", 3f, 60f),
            new Arm("Plasma Blaster", 34f, 205f),
            new Arm("Railgun", 160f, 100f),
            new Arm("Tesla Gun", 11f, 125f, 25f),
            new Arm("Katana", 88f, 293f, 4f, true),
            new Arm("Axe", 128f, 426f, 4f, true),
            new Arm("Bat", 77f, 256f, 4f, true),
            new Arm("Energy Sword", 144f, 480f, 4f, true),
            new Arm("Frying Pan", 100f, 330f, 4f, true),
            new Arm("Grenade Launcher", 75f, 180f),
            new Arm("Knife", 60f, 200f, 3f, true)
        };

        public static int Count => all.Length;
        public static Arm Of(byte weapon) => all[weapon < all.Length ? weapon : 0];
    }
}
