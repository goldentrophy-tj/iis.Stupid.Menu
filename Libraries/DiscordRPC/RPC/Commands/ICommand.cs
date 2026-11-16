using iiMenu.Libraries.DiscordRPC.RPC.Payload;

namespace iiMenu.Libraries.DiscordRPC.RPC.Commands
{
    internal interface ICommand
    {
        IPayload PreparePayload(long nonce);
    }
}
