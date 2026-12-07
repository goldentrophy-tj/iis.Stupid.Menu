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

using ComputerInterface.Enumerations;
using ComputerInterface.Interfaces;
using ComputerInterface.Models;
using System;

namespace iiMenu.Bridges.ComputerInterfaceBridge
{
    public static class Link
    {
        public static Func<string> Render;
        public static Action<int> Move;
        public static Action Select;
        public static Func<bool> Back;
        public static Action Reset;
    }

    public class MenuEntry : IComputerViewEntry
    {
        public string EntryName => "ii's Stupid Menu";

        public Type EntryComputerView => typeof(MenuView);
    }

    public class MenuView : ComputerView
    {
        public override void OnViewShown(object[] arguments) =>
            Link.Reset();

        protected override string GetViewText() =>
            Link.Render();

        public override void OnButtonPressed(EKeyboardButton pressedButton)
        {
            switch (pressedButton)
            {
                case EKeyboardButton.Up:
                    Link.Move(-1);
                    break;
                case EKeyboardButton.Down:
                    Link.Move(1);
                    break;
                case EKeyboardButton.Enter:
                    Link.Select();
                    break;
                case EKeyboardButton.Back:
                    if (!Link.Back())
                    {
                        ReturnToMainMenu();
                        return;
                    }
                    break;
            }

            UpdateViewScreen();
        }
    }
}
