/*
 * ii's Stupid Menu  Patches/Safety/Web/Patch_HttpClient.cs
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
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace iiMenu.Patches.Safety.Web
{
    [PatchHandler.SecurityPatch]
    [HarmonyPatch(typeof(HttpClient), nameof(HttpClient.SendAsync), new[] { typeof(HttpRequestMessage), typeof(CancellationToken) })]
    internal class Patch_HttpClient
    {
        static bool Prefix(HttpRequestMessage request, ref Task<HttpResponseMessage> __result)
        {
            if (request?.RequestUri != null &&
                URLBlocker.IsBanned(request.RequestUri.ToString(), out var reason))
            {
                URLBlocker.Notify(request.RequestUri.ToString(), reason);

                var response = new HttpResponseMessage(HttpStatusCode.Forbidden)
                {
                    Content = new StringContent("This request has been blocked by ii's Stupid Menu^2, as it has been marked as a unsafe site.")
                };

                __result = Task.FromResult(response);
                return false;
            }
            return true;
        }
    }
}
