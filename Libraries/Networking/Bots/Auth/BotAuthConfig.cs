/*
 * ii's Stupid Menu  Libraries/Networking/Bots/Auth/BotAuthConfig.cs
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

namespace iiMenu.Libraries.Networking.Bots.Auth
{
    /// <summary>
    /// Every constant the bot auth chain needs, read live from the running game so
    /// nothing is hardcoded and a game update that changes app ids keeps working.
    /// </summary>
    public static class BotAuthConfig
    {
        public static string PlayFabTitleId => PlayFabAuthenticatorSettings.TitleId;
        public static string AuthApiBase => PlayFabAuthenticatorSettings.AuthApiBaseUrl;
        public static string PunAppId => PhotonAuthenticatorSettings.PunAppId;
        public static string VoiceAppId => PhotonAuthenticatorSettings.VoiceAppId;
        public static string AppVersion => NetworkSystemConfig.AppVersion;

        public static MothershipConfig Mothership => new MothershipConfig
        {
            Base = MothershipClientApiUnity.MothershipBaseUrl,
            TitleId = PlayFabAuthenticatorSettings.TitleId,
            EnvId = MothershipClientApiUnity.EnvironmentId,
            DeploymentId = MothershipClientApiUnity.DeploymentId
        };
    }
}
