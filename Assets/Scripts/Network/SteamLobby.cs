#if UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX
using System;
using Netcode.Transports;
using Steamworks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

// Steam co-op: hosting through a friends-only Steam lobby, inviting friends with the
// Steam overlay, and joining from an invite or the Friends list ("Join Game").
// Made automatically when the game starts; nothing to place in the scene.
//
// While we use Valve's test app ID (480, "Spacewar") everyone shows as playing
// Spacewar. When Wenthill has its own app ID, change AppId below.
public class SteamLobby : MonoBehaviour
{
    public const uint AppId = 480;
    public const int MaxPlayers = 4;
    private const string HostKey = "wenthill_host";

    public static SteamLobby Instance { get; private set; }

    // False if Steam isn't running (or failed to start): the Steam buttons hide.
    public bool IsReady { get; private set; }
    public bool InLobby => lobbyId != CSteamID.Nil;
    public string PlayerName => IsReady ? SteamFriends.GetPersonaName() : "";
    public string Status { get; private set; } = "";

    private CSteamID lobbyId = CSteamID.Nil;
    private bool isLobbyHost;

    private CallResult<LobbyCreated_t> lobbyCreated;
    private Callback<GameLobbyJoinRequested_t> joinRequested;
    private Callback<LobbyEnter_t> lobbyEntered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOnStart()
    {
        if (Instance != null)
        {
            return;
        }
        GameObject go = new GameObject("SteamLobby");
        DontDestroyOnLoad(go);
        go.AddComponent<SteamLobby>();
    }

    private void Awake()
    {
        Instance = this;

        // Tells Steam which game this is, without needing a steam_appid.txt beside the app.
        Environment.SetEnvironmentVariable("SteamAppId", AppId.ToString());
        Environment.SetEnvironmentVariable("SteamGameId", AppId.ToString());

        try
        {
            IsReady = SteamAPI.Init();
        }
        catch (Exception e)
        {
            Debug.LogWarning("Steam couldn't start: " + e.Message);
            IsReady = false;
        }

        if (!IsReady)
        {
            Debug.Log("Steam isn't running, so Steam co-op is off. Relay and local play still work.");
            return;
        }

        SteamNetworkingUtils.InitRelayNetworkAccess();
        lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
        joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
        lobbyEntered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);

        // Started from a friend's invite while the game wasn't open: Steam passes the lobby.
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out ulong id))
            {
                JoinLobby(new CSteamID(id));
            }
        }
    }

    private void Start()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientStopped += OnNetworkStopped;
        }
    }

    private void Update()
    {
        if (IsReady)
        {
            SteamAPI.RunCallbacks();
        }
    }

    private void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientStopped -= OnNetworkStopped;
        }
    }

    private void OnApplicationQuit()
    {
        if (!IsReady)
        {
            return;
        }
        LeaveLobby();
        SteamAPI.Shutdown();
        IsReady = false;
    }

    // ---------------- Hosting ----------------

    public void HostOnSteam()
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (!IsReady || manager == null || manager.IsListening)
        {
            return;
        }

        UseSteamTransport(manager);
        if (!manager.StartHost())
        {
            Status = "Couldn't start hosting.";
            return;
        }

        Status = "Opening Steam lobby...";
        isLobbyHost = true;
        lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, MaxPlayers));
    }

    private void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
    {
        if (ioFailure || result.m_eResult != EResult.k_EResultOK)
        {
            // Hosting still works; friends just can't find the game through Steam.
            Status = "Steam lobby failed: " + (ioFailure ? "no connection" : result.m_eResult.ToString());
            isLobbyHost = false;
            return;
        }

        lobbyId = new CSteamID(result.m_ulSteamIDLobby);
        SteamMatchmaking.SetLobbyData(lobbyId, HostKey, SteamUser.GetSteamID().m_SteamID.ToString());
        SteamMatchmaking.SetLobbyJoinable(lobbyId, true);
        Status = "";
    }

    public void InviteFriends()
    {
        if (IsReady && InLobby)
        {
            SteamFriends.ActivateGameOverlayInviteDialog(lobbyId);
        }
    }

    // ---------------- Joining ----------------

    // A friend's invite was accepted, or "Join Game" was picked in the Friends list.
    private void OnJoinRequested(GameLobbyJoinRequested_t request)
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager != null && manager.IsListening)
        {
            // Already in a game: leave it first.
            manager.Shutdown();
        }
        JoinLobby(request.m_steamIDLobby);
    }

    private void JoinLobby(CSteamID lobby)
    {
        Status = "Joining friend's game...";
        isLobbyHost = false;
        SteamMatchmaking.JoinLobby(lobby);
    }

    private void OnLobbyEntered(LobbyEnter_t entered)
    {
        lobbyId = new CSteamID(entered.m_ulSteamIDLobby);
        if (isLobbyHost)
        {
            return;
        }

        if (entered.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
        {
            Status = "Couldn't join: the game is full or closed.";
            lobbyId = CSteamID.Nil;
            return;
        }

        string hostText = SteamMatchmaking.GetLobbyData(lobbyId, HostKey);
        if (!ulong.TryParse(hostText, out ulong hostSteamId))
        {
            // The host hasn't finished setting up the lobby. Fall back to its owner.
            hostSteamId = SteamMatchmaking.GetLobbyOwner(lobbyId).m_SteamID;
        }

        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null)
        {
            return;
        }

        SteamNetworkingSocketsTransport transport = UseSteamTransport(manager);
        transport.ConnectToSteamID = hostSteamId;
        Status = manager.StartClient() ? "" : "Couldn't connect to the host.";
    }

    // ---------------- Leaving ----------------

    public void LeaveLobby()
    {
        if (IsReady && InLobby)
        {
            SteamMatchmaking.LeaveLobby(lobbyId);
        }
        lobbyId = CSteamID.Nil;
        isLobbyHost = false;
    }

    // The game ended for us (we left, or the host closed it): leave the Steam lobby too.
    private void OnNetworkStopped(bool wasHost)
    {
        LeaveLobby();
    }

    // ---------------- Transports ----------------

    // Steam games use Steam's own networking; Relay and local games use Unity Transport.
    public static SteamNetworkingSocketsTransport UseSteamTransport(NetworkManager manager)
    {
        SteamNetworkingSocketsTransport transport = manager.GetComponent<SteamNetworkingSocketsTransport>();
        if (transport == null)
        {
            transport = manager.gameObject.AddComponent<SteamNetworkingSocketsTransport>();
        }
        manager.NetworkConfig.NetworkTransport = transport;
        return transport;
    }

    public static void UseUnityTransport(NetworkManager manager)
    {
        UnityTransport transport = manager.GetComponent<UnityTransport>();
        if (transport != null)
        {
            manager.NetworkConfig.NetworkTransport = transport;
        }
    }
}
#else
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

// Steam isn't available on this platform (for example a Web build).
public class SteamLobby : MonoBehaviour
{
    public static SteamLobby Instance => null;
    public bool IsReady => false;
    public bool InLobby => false;
    public string PlayerName => "";
    public string Status => "";
    public void HostOnSteam() { }
    public void InviteFriends() { }
    public void LeaveLobby() { }

    public static void UseUnityTransport(NetworkManager manager)
    {
        UnityTransport transport = manager.GetComponent<UnityTransport>();
        if (transport != null)
        {
            manager.NetworkConfig.NetworkTransport = transport;
        }
    }
}
#endif
