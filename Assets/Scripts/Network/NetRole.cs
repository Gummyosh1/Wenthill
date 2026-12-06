using Unity.Netcode;

// Who is in charge of the game on this machine.
public static class NetRole
{
    // True if a network game is running and this machine is a client, not the host.
    public static bool IsClientOnly
    {
        get
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.IsListening && !manager.IsServer;
        }
    }

    // True if this machine decides what happens: the host in a network game, or
    // anyone when no network game is running. Enemy AI, damage and waves only
    // run where this is true; clients just show the result.
    public static bool IsAuthority => !IsClientOnly;

    // True if a network game is running and this machine is the host.
    public static bool IsNetworkServer
    {
        get
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.IsListening && manager.IsServer;
        }
    }
}
