/*
 * ii's Stupid Menu  Patches/Safety/AntiBan/AntiBanCrash1.cs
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

using HarmonyLib;
using PlayFab;
using PlayFab.Internal;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace iiMenu.Patches.Safety.AntiBan
{
    [HarmonyPatch(typeof(PlayFabUnityHttp), nameof(PlayFabUnityHttp.MakeApiCall))]
    public class AntiBanCrash1
    {
        public static bool enabled;

        public static bool Prefix(object reqContainerObj)
        {
            if (!enabled || reqContainerObj == null)
                return true;

            CallRequestContainer callRequestContainer = (CallRequestContainer)reqContainerObj;

            if (callRequestContainer.ErrorCallback != null)
            {
                Action<PlayFabError> errorCallback = callRequestContainer.ErrorCallback;
                PlayFabError fakeError = null;
                void overrideError(PlayFabError error)
                {
                    if (error.ErrorMessage.ToLower().Contains("ban") || error.ErrorMessage.ToLower().Contains("banned") || error.ErrorMessage.ToLower().Contains("suspended") || error.ErrorMessage.ToLower().Contains("suspension"))
                    {
                        if (error.ErrorMessage.ToLower().Contains("this ip"))
                            Notifications.SendFormat("red", "ANTI-BAN", "Your IP address is currently banned.");
                        else
                            Notifications.SendFormat("red", "ANTI-BAN", "Your account is currently banned.");
                        string expiry = error.ErrorDetails?.Values.FirstOrDefault()?.FirstOrDefault();
                        if (expiry == null || expiry == "Indefinite" || !DateTime.TryParse(expiry, out DateTime expiryTime))
                        {
                            fakeError = new PlayFabError
                            {
                                Error = PlayFabErrorCode.UnknownError,
                                ErrorMessage = $"Your {(error.ErrorMessage.ToLower().Contains("this ip") ? "IP address" : "account")} has been banned indefinitely.",
                                ErrorDetails = new Dictionary<string, List<string>>()
                            };
                        }
                        else
                        {
                            fakeError = new PlayFabError
                            {
                                Error = PlayFabErrorCode.UnknownError,
                                ErrorMessage = $"Your {(error.ErrorMessage.ToLower().Contains("this ip") ? "IP address" : "account")} has been banned. Hours left: {(int)((expiryTime - DateTime.UtcNow).TotalHours + 1.0)}",
                                ErrorDetails = new Dictionary<string, List<string>>()
                            };
                        }
                        errorCallback?.Invoke(fakeError);
                        return;
                    }
                    errorCallback?.Invoke(error);
                }

                callRequestContainer.ErrorCallback = overrideError;
                if (!Networking.InRoom)
                    Task.Run(async () =>
                    {
                        // fakeError only exists once a ban response comes back; give up if none does
                        int waited = 0;
                        while ((References.Computer == null || fakeError == null) && waited < 60000)
                        {
                            await Task.Delay(16);
                            waited += 16;
                        }

                        if (fakeError != null)
                            References.Computer.GeneralFailureMessage(fakeError.ErrorMessage);
                    });
            }

            return true;
        }
    }
}
