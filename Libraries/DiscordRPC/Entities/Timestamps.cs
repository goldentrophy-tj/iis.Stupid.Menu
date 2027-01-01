using System;
using Valve.Newtonsoft.Json;

namespace iiMenu.Libraries.DiscordRPC.Entities
{
    [Serializable]
    public class Timestamps
    {

        [JsonIgnore]
        public DateTime? Start { get; set; }

        [JsonIgnore]
        public DateTime? End { get; set; }

        public Timestamps()
        {
            Start = null;
            End = null;
        }

        [JsonProperty("start", NullValueHandling = NullValueHandling.Ignore)]
        public ulong? StartUnixMilliseconds
        {
            get
            {
                return Start.HasValue ? ToUnixMilliseconds(Start.Value) : (ulong?)null;
            }

            set
            {
                Start = value.HasValue ? FromUnixMilliseconds(value.Value) : (DateTime?)null;
            }
        }

        [JsonProperty("end", NullValueHandling = NullValueHandling.Ignore)]
        public ulong? EndUnixMilliseconds
        {
            get
            {
                return End.HasValue ? ToUnixMilliseconds(End.Value) : (ulong?)null;
            }

            set
            {
                End = value.HasValue ? FromUnixMilliseconds(value.Value) : (DateTime?)null;
            }
        }

        public static DateTime FromUnixMilliseconds(ulong unixTime)
        {
            var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return epoch.AddMilliseconds(Convert.ToDouble(unixTime));
        }

        public static ulong ToUnixMilliseconds(DateTime date)
        {
            var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return Convert.ToUInt64((date - epoch).TotalMilliseconds);
        }
    }
}
