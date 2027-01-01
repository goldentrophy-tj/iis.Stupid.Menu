using System.Linq;
using System.Text;

namespace iiMenu.Libraries.DiscordRPC.Helper
{
    public static class StringTools
    {
        public static string GetNullOrString(this string str)
        {
            return str.Length == 0 || string.IsNullOrEmpty(str.Trim()) ? null : str;
        }

        public static bool WithinLength(this string str, int bytes)
        {
            return str.WithinLength(bytes, Encoding.UTF8);
        }

        public static bool WithinLength(this string str, int bytes, Encoding encoding)
        {
            return encoding.GetByteCount(str) <= bytes;
        }

        public static string ToSnakeCase(this string str)
        {
            if (str == null) return null;
            var concat = string.Concat(str.Select((x, i) => i > 0 && char.IsUpper(x) ? "_" + x : x.ToString()).ToArray());
            return concat.ToUpperInvariant();
        }
    }
}
