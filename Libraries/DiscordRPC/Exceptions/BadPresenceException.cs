using System;

namespace iiMenu.Libraries.DiscordRPC.Exceptions
{
    public class BadPresenceException : Exception
    {
        internal BadPresenceException(string message) : base(message) { }
    }
}
