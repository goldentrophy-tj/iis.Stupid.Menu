using System;
using Valve.Newtonsoft.Json;

namespace iiMenu.Libraries.DiscordRPC.Entities
{
    public class User
    {

        public struct AvatarDecorationData
        {
            [JsonProperty("asset")]
            public string Asset { get; private set; }

            [JsonProperty("skuId")]
            public string SKU { get; private set; }
        }

        [JsonProperty("id")]
        public ulong ID { get; private set; }

        [JsonProperty("username")]
        public string Username { get; private set; }

        [JsonProperty("discriminator"), Obsolete("Discord no longer uses discriminators.")]
        public int Discriminator { get; private set; }

        [JsonProperty("global_name")]
        public string DisplayName { get; private set; }

        [JsonProperty("avatar")]
        public string Avatar { get; private set; }

        [JsonProperty("avatar_decoration_data")]
        public AvatarDecorationData? AvatarDecoration { get; private set; }

        [JsonProperty("bot")]
        public bool Bot { get; private set; }

        [JsonProperty("flags", NullValueHandling = NullValueHandling.Ignore)]
        public Flag Flags { get; private set; }

        [Flags]
        public enum Flag
        {
            None = 0,

            Employee = 1 << 0,

            Partner = 1 << 1,

            HypeSquad = 1 << 2,

            BugHunter = 1 << 3,

            HouseBravery = 1 << 6,

            HouseBrilliance = 1 << 7,

            HouseBalance = 1 << 8,

            EarlySupporter = 1 << 9,

            TeamUser = 1 << 10,

            BugHunterLevel2 = 1 << 14,

            VerifiedBot = 1 << 16,

            VerifiedDeveloper = 1 << 17,

            CertifiedModerator = 1 << 18,

            BotHttpInteractions = 1 << 19,

            ActiveDeveloper = 1 << 22
        }

        [JsonProperty("premium_type", NullValueHandling = NullValueHandling.Ignore)]
        public PremiumType Premium { get; private set; }

        public enum PremiumType
        {
            None = 0,

            NitroClassic = 1,

            Nitro = 2,

            NitroBasic = 3
        }

        public string CdnEndpoint { get; private set; }

        internal User()
        {
            CdnEndpoint = "cdn.discordapp.com";
        }

        internal void SetConfiguration(Configuration configuration)
        {
            CdnEndpoint = configuration.CdnHost;
        }

        public override string ToString()
        {
            if (!string.IsNullOrEmpty(DisplayName))
                return DisplayName;

#pragma warning disable CS0618 // Disable the obsolete warning as we know the discriminator is obsolete and we are validating it here.
            if (Discriminator != 0)
                return Username + "#" + Discriminator.ToString("D4");
#pragma warning restore CS0618

            return Username;
        }
    }
}
