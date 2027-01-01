using iiMenu.Libraries.DiscordRPC.Entities;
using iiMenu.Libraries.DiscordRPC.Exceptions;
using iiMenu.Libraries.DiscordRPC.IO;
using iiMenu.Libraries.DiscordRPC.Logging;
using iiMenu.Libraries.DiscordRPC.Message;
using iiMenu.Libraries.DiscordRPC.RPC;
using iiMenu.Libraries.DiscordRPC.RPC.Commands;
using System;

namespace iiMenu.Libraries.DiscordRPC
{
    public sealed class DiscordRpcClient : IDisposable
    {
        #region Properties

        public bool HasRegisteredUriScheme { get; private set; }

        public string ApplicationID { get; private set; }

        public string SteamID { get; private set; }

        public int ProcessID { get; private set; }

        public int MaxQueueSize { get; private set; }

        public bool IsDisposed { get; private set; }

        public ILogger Logger
        {
            get { return _logger; }
            set
            {
                _logger = value;
                if (connection != null) connection.Logger = value;
            }
        }
        private ILogger _logger;

        public bool AutoEvents { get; private set; }

        public bool SkipIdenticalPresence { get; set; }
        #endregion

        public int TargetPipe { get; private set; }

        private readonly RpcConnection connection;

        public RichPresence CurrentPresence { get; private set; }

        public EventType Subscription { get; private set; }

        public User CurrentUser { get; private set; }

        public Configuration Configuration { get; private set; }

        public bool IsInitialized { get; private set; }

        public bool ShutdownOnly
        {
            get { return _shutdownOnly; }
            set
            {
                _shutdownOnly = value;
                if (connection != null) connection.ShutdownOnly = value;
            }
        }
        private bool _shutdownOnly = true;
        private readonly object _sync = new object();

        #region Initialization

        public DiscordRpcClient(string applicationID) : this(applicationID, -1) { }

        public DiscordRpcClient(string applicationID, int pipe = -1, ILogger logger = null, bool autoEvents = true, INamedPipeClient client = null)
        {
            if (string.IsNullOrEmpty(applicationID))
                throw new ArgumentNullException("applicationID");

            ApplicationID = applicationID.Trim();
            TargetPipe = pipe;
            ProcessID = System.Diagnostics.Process.GetCurrentProcess().Id;
            HasRegisteredUriScheme = false;
            AutoEvents = autoEvents;
            SkipIdenticalPresence = true;

            _logger = logger ?? new NullLogger();

            connection = new RpcConnection(ApplicationID, ProcessID, TargetPipe, client ?? new ManagedNamedPipeClient(), autoEvents ? 0 : 128U)
            {
                ShutdownOnly = _shutdownOnly,
                Logger = _logger
            };

            connection.OnRpcMessage += (sender, msg) =>
            {
                if (AutoEvents)
                    ProcessMessage(msg);
            };
        }

        #endregion

        #region Message Handling

        private void ProcessMessage(IMessage message)
        {
            if (message == null) return;
            switch (message.Type)
            {
                case MessageType.PresenceUpdate:
                    lock (_sync)
                    {
                        var pm = message as PresenceMessage;
                        if (pm != null)
                        {
                            if (pm.Presence == null)
                            {
                                CurrentPresence = null;
                            }
                            else if (CurrentPresence == null)
                            {
                                CurrentPresence = (new RichPresence()).Merge(pm.Presence);
                            }
                            else
                            {
                                CurrentPresence.Merge(pm.Presence);
                            }

                            pm.Presence = CurrentPresence;
                        }
                    }


                    break;

                case MessageType.Ready:
                    var rm = message as ReadyMessage;
                    if (rm != null)
                    {
                        lock (_sync)
                        {
                            Configuration = rm.Configuration;
                            CurrentUser = rm.User;
                        }

                        SynchronizeState();
                    }


                    break;

                case MessageType.Close:
                    break;

                case MessageType.Error:
                    break;

                case MessageType.JoinRequest:
                    if (Configuration != null)
                    {
                        var jrm = message as JoinRequestMessage;
                        if (jrm != null) jrm.User.SetConfiguration(Configuration);
                    }
                    break;

                case MessageType.Subscribe:
                    lock (_sync)
                    {
                        var sub = message as SubscribeMessage;
                        Subscription |= sub.Event;
                    }


                    break;

                case MessageType.Unsubscribe:
                    lock (_sync)
                    {
                        var unsub = message as UnsubscribeMessage;
                        Subscription &= ~unsub.Event;
                    }


                    break;

                case MessageType.Join:
                    break;

                case MessageType.Spectate:
                    break;

                case MessageType.ConnectionEstablished:
                    break;

                case MessageType.ConnectionFailed:
                    break;

                default:
                    Logger.Error("Message was queued with no appropriate handle! {0}", message.Type);
                    break;
            }
        }
        #endregion

        public void SetPresence(RichPresence presence)
        {
            if (IsDisposed)
                throw new ObjectDisposedException("Discord IPC Client");

            if (connection == null)
                throw new ObjectDisposedException("Connection", "Cannot initialize as the connection has been deinitialized");

            if (!IsInitialized)
                Logger.Warning("The client is not yet initialized, storing the presence as a state instead.");

            if (presence == null)
            {
                if (!SkipIdenticalPresence || CurrentPresence != null)
                    connection.EnqueueCommand(new PresenceCommand() { PID = ProcessID, Presence = null });
            }
            else
            {
                if (presence.HasSecrets() && !HasRegisteredUriScheme)
                    throw new BadPresenceException("Cannot send a presence with secrets as this object has not registered a URI scheme. Please enable the uri scheme registration in the DiscordRpcClient constructor.");

                if (presence.HasParty() && presence.Party.Max < presence.Party.Size)
                    throw new BadPresenceException("Presence maximum party size cannot be smaller than the current size.");

                if (presence.HasSecrets() && !presence.HasParty())
                    Logger.Warning("The presence has set the secrets but no buttons will show as there is no party available.");

                if (!SkipIdenticalPresence || !presence.Matches(CurrentPresence))
                    connection.EnqueueCommand(new PresenceCommand() { PID = ProcessID, Presence = presence.Clone() });
            }

            lock (_sync)
            {
                CurrentPresence = presence?.Clone();
            }
        }

        public void ClearPresence()
        {
            if (IsDisposed)
                throw new ObjectDisposedException("Discord IPC Client");

            if (!IsInitialized)
                throw new UninitializedException();

            if (connection == null)
                throw new ObjectDisposedException("Connection", "Cannot initialize as the connection has been deinitialized");

            SetPresence(null);
        }

        #region Subscriptions

        private void SubscribeToTypes(EventType type, bool isUnsubscribe)
        {
            if (type == EventType.None) return;

            if (IsDisposed)
                throw new ObjectDisposedException("Discord IPC Client");

            if (!IsInitialized)
                throw new UninitializedException();

            if (connection == null)
                throw new ObjectDisposedException("Connection", "Cannot initialize as the connection has been deinitialized");

            if (!HasRegisteredUriScheme)
                throw new InvalidConfigurationException("Cannot subscribe/unsubscribe to an event as this application has not registered a URI Scheme. Call RegisterUriScheme().");

#pragma warning disable CS0618 // Type or member is obsolete
            if ((type & EventType.Spectate) == EventType.Spectate)
                connection.EnqueueCommand(new SubscribeCommand() { Event = RPC.Payload.ServerEvent.ActivitySpectate, IsUnsubscribe = isUnsubscribe });
#pragma warning restore CS0618 // Type or member is obsolete

            if ((type & EventType.Join) == EventType.Join)
                connection.EnqueueCommand(new SubscribeCommand() { Event = RPC.Payload.ServerEvent.ActivityJoin, IsUnsubscribe = isUnsubscribe });

            if ((type & EventType.JoinRequest) == EventType.JoinRequest)
                connection.EnqueueCommand(new SubscribeCommand() { Event = RPC.Payload.ServerEvent.ActivityJoinRequest, IsUnsubscribe = isUnsubscribe });
        }

        #endregion

        public void SynchronizeState()
        {
            if (!IsInitialized)
                throw new UninitializedException();

            SetPresence(CurrentPresence);
            if (HasRegisteredUriScheme)
                SubscribeToTypes(Subscription, false);
        }

        public bool Initialize()
        {
            return IsDisposed
                ? throw new ObjectDisposedException("Discord IPC Client")
                : IsInitialized
                ? throw new UninitializedException("Cannot initialize a client that is already initialized")
                : connection == null
                ? throw new ObjectDisposedException("Connection", "Cannot initialize as the connection has been deinitialized")
                : (IsInitialized = connection.AttemptConnection());
        }

        public void Deinitialize()
        {
            if (!IsInitialized)
                throw new UninitializedException("Cannot deinitialize a client that has not been initalized.");

            connection.Close();
            IsInitialized = false;
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            if (IsInitialized) Deinitialize();
            IsDisposed = true;
        }
    }
}
