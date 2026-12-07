/*
 * ii's Stupid Menu  Libraries/Networking/Bots/Auth/SteamTotp.cs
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

using System;
using System.Security.Cryptography;
using System.Text;

namespace iiMenu.Libraries.Networking.Bots.Auth
{
    /// <summary>
    /// Steam Guard TOTP from a shared secret (base32), like steam-totp. Pure .NET,
    /// no dependency: HMAC-SHA1 of the 30-second time counter, RFC 6238 truncation.
    /// </summary>
    public static class SteamTotp
    {
        public static string GenerateAuthCode(string sharedSecretBase32, long? unixTime = null)
        {
            if (string.IsNullOrEmpty(sharedSecretBase32))
                return "";

            byte[] key = Base32Decode(sharedSecretBase32);
            long time = (unixTime ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds()) / 30;

            byte[] counter = new byte[8];
            for (int i = 7; i >= 0; i--)
            {
                counter[i] = (byte)(time & 0xFF);
                time >>= 8;
            }

            using (HMACSHA1 hmac = new HMACSHA1(key))
            {
                byte[] hash = hmac.ComputeHash(counter);
                int offset = hash[hash.Length - 1] & 0x0F;
                int binary = ((hash[offset] & 0x7F) << 24)
                             | ((hash[offset + 1] & 0xFF) << 16)
                             | ((hash[offset + 2] & 0xFF) << 8)
                             | (hash[offset + 3] & 0xFF);
                int code = binary % 100000;
                return code.ToString("D5");
            }
        }

        private static byte[] Base32Decode(string input)
        {
            const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
            input = input.Trim().TrimEnd('=').Replace(" ", "").ToUpperInvariant();

            int bits = 0;
            int value = 0;
            var output = new System.Collections.Generic.List<byte>(input.Length * 5 / 8);

            foreach (char c in input)
            {
                int index = alphabet.IndexOf(c);
                if (index < 0)
                    throw new FormatException("invalid base32 character: " + c);

                value = (value << 5) | index;
                bits += 5;

                if (bits >= 8)
                {
                    output.Add((byte)((value >> (bits - 8)) & 0xFF));
                    bits -= 8;
                }
            }

            return output.ToArray();
        }
    }
}
