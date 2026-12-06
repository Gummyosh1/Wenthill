using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

// Host / Join panel in the top-right corner.
//
// Online (Relay): Host Online makes a game and shows a short join code; a friend
// anywhere types the code and presses Join Online. Unity Relay passes the traffic
// between you, so no port forwarding or IP addresses are needed.
//
// Local (same computer or same Wi-Fi): the old Host / Join with an address, kept for
// quick tests with Multiplayer Play Mode.
public class NetworkConnectUI : MonoBehaviour
{
    public int maxPlayers = 4;
    public string address = "127.0.0.1";
    public ushort port = 7777;

    private string joinCode = "";
    private string status = "";
    private bool busy;
    private bool showLocal;
    private ISession session;

    private void OnGUI()
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null)
        {
            return;
        }

        const float width = 240f;
        GUILayout.BeginArea(new Rect(Screen.width - width - 10f, 10f, width, 260f), GUI.skin.box);

        if (busy)
        {
            GUILayout.Label(status);
        }
        else if (!manager.IsClient && !manager.IsServer)
        {
            DrawMenu(manager);
        }
        else
        {
            DrawInGame(manager);
        }

        GUILayout.EndArea();
    }

    private void DrawMenu(NetworkManager manager)
    {
        GUILayout.Label("Online");
        if (GUILayout.Button("Host Online"))
        {
            _ = HostOnline();
        }

        GUILayout.BeginHorizontal();
        GUILayout.Label("Code:", GUILayout.Width(40f));
        joinCode = GUILayout.TextField(joinCode, 10).ToUpperInvariant().Trim();
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Join Online") && joinCode.Length > 0)
        {
            _ = JoinOnline(joinCode);
        }

        if (!string.IsNullOrEmpty(status))
        {
            GUILayout.Label(status);
        }

        showLocal = GUILayout.Toggle(showLocal, "Local test (same computer / Wi-Fi)");
        if (showLocal)
        {
            GUILayout.Label("Address to join:");
            address = GUILayout.TextField(address);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Host"))
            {
                // Listen on every network interface, so other computers on the LAN can join too.
                SetConnection(manager, "127.0.0.1", "0.0.0.0");
                manager.StartHost();
            }
            if (GUILayout.Button("Join"))
            {
                SetConnection(manager, address, null);
                manager.StartClient();
            }
            GUILayout.EndHorizontal();
        }
    }

    private void DrawInGame(NetworkManager manager)
    {
        string state = manager.IsHost ? "Hosting"
            : manager.IsConnectedClient ? "Connected"
            : "Connecting...";
        GUILayout.Label(state);
        GUILayout.Label($"Players: {PlayerRegistry.Players.Count}");

        if (session != null && !string.IsNullOrEmpty(session.Code))
        {
            GUILayout.Label($"Join code: {session.Code}");
            if (GUILayout.Button("Copy code"))
            {
                GUIUtility.systemCopyBuffer = session.Code;
            }
        }

        if (GUILayout.Button("Leave"))
        {
            _ = Leave(manager);
        }
    }

    // ---------------- Online (Relay) ----------------

    private async Task HostOnline()
    {
        busy = true;
        status = "Creating game...";
        try
        {
            await SignIn();
            SessionOptions options = new SessionOptions { MaxPlayers = maxPlayers }.WithRelayNetwork();
            // Starts the host through Relay on its own.
            session = await MultiplayerService.Instance.CreateSessionAsync(options);
            status = "";
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            status = "Couldn't host: " + e.Message;
            session = null;
        }
        busy = false;
    }

    private async Task JoinOnline(string code)
    {
        busy = true;
        status = "Joining " + code + "...";
        try
        {
            await SignIn();
            // Connects to the host through Relay on its own.
            session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
            status = "";
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            status = "Couldn't join: " + e.Message;
            session = null;
        }
        busy = false;
    }

    private static async Task SignIn()
    {
        if (UnityServices.State == ServicesInitializationState.Uninitialized)
        {
            InitializationOptions options = new InitializationOptions();
#if UNITY_EDITOR
            // Multiplayer Play Mode players share one saved sign-in, and the same player
            // can't be in a game twice. Give each Editor window its own throwaway profile.
            options.SetProfile("editor" + UnityEngine.Random.Range(0, 1000000));
#endif
            await UnityServices.InitializeAsync(options);
        }
        while (UnityServices.State == ServicesInitializationState.Initializing)
        {
            await Task.Yield();
        }

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }

    private async Task Leave(NetworkManager manager)
    {
        ISession leaving = session;
        session = null;
        if (leaving != null)
        {
            try
            {
                await leaving.LeaveAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Leaving the online game: " + e.Message);
            }
        }
        if (manager != null && (manager.IsClient || manager.IsServer))
        {
            manager.Shutdown();
        }
    }

    // ---------------- Local ----------------

    private void SetConnection(NetworkManager manager, string ip, string listenAddress)
    {
        UnityTransport transport = manager.GetComponent<UnityTransport>();
        if (transport != null)
        {
            transport.SetConnectionData(ip, port, listenAddress);
        }
    }
}
