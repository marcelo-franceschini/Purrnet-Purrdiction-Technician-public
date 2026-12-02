using System;
using System.Net.Sockets;

namespace CapsuleGame
{
    /// <summary>Who may join: only this machine, or peers reached through a private network or the internet.</summary>
    public enum SessionAccessMode : byte
    {
        Loopback = 0,
        PrivateInternet = 1
    }

    /// <summary>What this process does when it starts.</summary>
    public enum SessionBootRole : byte
    {
        Auto = 0,
        InteractiveMenu = 1,
        Host = 2,
        DedicatedServer = 3,
        Client = 4
    }

    /// <summary>How a session was (or is about to be) started by this process.</summary>
    public enum SessionStartKind : byte
    {
        None,
        Host,
        Client,
        Server
    }

    /// <summary>Everything needed to repeat the last Host or Client start (the "Reconnect" button).</summary>
    public sealed class RememberedSession
    {
        public SessionStartKind Kind;
        public string HostInput = SessionDefaults.LoopbackAddress;
        public ushort Port = SessionDefaults.Port;
        public int MaxPlayers = ControllerContract.MaxPlayers;
        public string SessionName = SessionDefaults.SessionName;
        public string RawToken = string.Empty;
        public bool AllowInternet;
        public float TimeoutSeconds = SessionDefaults.TimeoutSeconds;
    }

    /// <summary>Shared defaults for session settings.</summary>
    public static class SessionDefaults
    {
        public const ushort Port = 5000;
        public const float TimeoutSeconds = 10f;
        public const string SessionName = "CapsuleLab";
        public const string LoopbackAddress = "127.0.0.1";
        public const string AnyAddress = "0.0.0.0";
    }

    /// <summary>On-disk shape of server-config.json (read with JsonUtility, so fields stay public and mutable).</summary>
    [Serializable]
    public sealed class SessionConfigFile
    {
        public string mode = "Loopback";
        public string bindAddress = SessionDefaults.AnyAddress;
        public string remoteAddress = SessionDefaults.LoopbackAddress;
        public int port = SessionDefaults.Port;
        public int maxPlayers = ControllerContract.MaxPlayers;
        public string sessionName = SessionDefaults.SessionName;
        public string token = "";
        public string tokenSha256 = "";
        public bool allowInternet = false;
        public float timeoutSeconds = SessionDefaults.TimeoutSeconds;
    }

    /// <summary>Outcome of turning "host[:port]" user input into a concrete endpoint.</summary>
    public sealed class SessionEndpointResolution
    {
        public bool Success;
        public string InputHost = "";
        public string ResolvedAddress = "";
        public AddressFamily Family = AddressFamily.Unspecified;
        public ushort Port = SessionDefaults.Port;
        public string ErrorMessage = "";
    }

    /// <summary>Effective settings after defaults, config file and command line are merged.</summary>
    public sealed class SessionRuntimeConfig
    {
        public SessionBootRole Role = SessionBootRole.Auto;
        public SessionAccessMode AccessMode = SessionAccessMode.Loopback;
        public bool DeferToSmokeHarness;
        public string BindAddress = SessionDefaults.LoopbackAddress;
        public string RemoteAddress = SessionDefaults.LoopbackAddress;
        public ushort Port = SessionDefaults.Port;
        public int MaxPlayers = ControllerContract.MaxPlayers;
        public string SessionName = SessionDefaults.SessionName;
        public string RequiredTokenHash = string.Empty;
        public string ClientTokenProof = string.Empty;
        public float TimeoutSeconds = SessionDefaults.TimeoutSeconds;
        public string ConfigSource = "defaults";
        public string ConfigError = string.Empty;

        public bool TokenConfigured => !string.IsNullOrEmpty(RequiredTokenHash);
        public bool HasError => !string.IsNullOrEmpty(ConfigError);
    }
}
