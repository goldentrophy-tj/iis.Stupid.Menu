/*
 * ii's Stupid Menu  Bridge.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using BananaOS;
using BananaOS.Pages;
using System;

namespace iiMenu.Bridges.BananaOSBridge
{
    public static class Link
    {
        public static Func<string> Render;
        public static Action<int> Move;
        public static Action Select;
        public static Func<bool> Back;
        public static Action Reset;
    }

    public class MenuPage : WatchPage
    {
        public override string Title => "ii's Menu";

        public override bool DisplayOnMainMenu => true;

        public override void OnPageOpen() =>
            Link.Reset();

        public override string OnGetScreenContent() =>
            Link.Render();

        public override void OnButtonPressed(WatchButtonType buttonType)
        {
            switch (buttonType)
            {
                case WatchButtonType.Up:
                    Link.Move(-1);
                    break;
                case WatchButtonType.Down:
                    Link.Move(1);
                    break;
                case WatchButtonType.Enter:
                    Link.Select();
                    break;
                case WatchButtonType.Back:
                    if (!Link.Back())
                        ReturnToMainMenu();
                    break;
            }
        }
    }
}
