using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

// Temporary Host / Join buttons in the top-right corner, for testing.
// Stage 6 replaces this with a proper menu and Relay join codes.
//
// To test on one Mac: press Play, click Host in the main editor, then click Join
// in the Multiplayer Play Mode virtual player's window.
public class NetworkConnectUI : MonoBehaviour
{
    public string address = "127.0.0.1";
    public ushort port = 7777;

    private void OnGUI()
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null)
        {
            return;
        }

        const float width = 220f;
        GUILayout.BeginArea(new Rect(Screen.width - width - 10f, 10f, width, 160f), GUI.skin.box);

        if (!manager.IsClient && !manager.IsServer)
        {
            GUILayout.Label("Address to join:");
            address = GUILayout.TextField(address);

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
        }
        else
        {
            string status = manager.IsHost ? "Hosting"
                : manager.IsConnectedClient ? "Connected"
                : "Connecting...";
            GUILayout.Label(status);
            GUILayout.Label($"Players: {PlayerRegistry.Players.Count}");

            if (GUILayout.Button("Leave"))
            {
                manager.Shutdown();
            }
        }

        GUILayout.EndArea();
    }

    private void SetConnection(NetworkManager manager, string ip, string listenAddress)
    {
        UnityTransport transport = manager.GetComponent<UnityTransport>();
        if (transport != null)
        {
            transport.SetConnectionData(ip, port, listenAddress);
        }
    }
}
