using iiMenu.Libraries.DiscordRPC.Exceptions;
using System;
using Valve.Newtonsoft.Json;

namespace iiMenu.Libraries.DiscordRPC.Entities
{
    [Serializable]
    public class Secrets
    {
        [Obsolete("This feature has been deprecated my Mason in issue #152 on the offical library. Was originally used as a Notify Me feature, it has been replaced with Join / Spectate.", true)]
        [JsonIgnore]
        public string MatchSecret;

        [JsonProperty("join", NullValueHandling = NullValueHandling.Ignore)]
        public string Join
        {
            get => _joinSecret;
            set
            {
                if (!BaseRichPresence.ValidateString(value, out _joinSecret, false, 128))
                    throw new StringOutOfRangeException(128);
            }
        }
        private string _joinSecret;

        [Obsolete("Property name is redundant and replaced with Join.")]
        [JsonIgnore]
        public string JoinSecret
        {
            get => Join;
            set => Join = value;
        }

        [Obsolete("Spectating is no longer supported by Discord.")]
        [JsonIgnore]
        public string SpectateSecret { get; set; }
    }
}
