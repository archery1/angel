using System;
using System.Linq;
using ARStrike.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ARStrike.Networking
{
    /// <summary>
    /// Starts a direct Unity Transport session for local QA and dedicated-server processes.
    /// The Host option is development-only; competitive production should use a dedicated server.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    [RequireComponent(typeof(UnityTransport))]
    public sealed class ARStrikeNetworkBootstrap : MonoBehaviour
    {
        [SerializeField] private ushort port = 7777;
        [SerializeField] private string defaultServerAddress = "127.0.0.1";
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private UnityTransport transport;

        private string clientAddress;
        private string statusMessage = "Offline";
        private bool callbacksRegistered;

        private void Awake()
        {
            if (networkManager == null)
                networkManager = GetComponent<NetworkManager>();

            if (transport == null)
                transport = GetComponent<UnityTransport>();

            clientAddress = defaultServerAddress;

            networkManager.NetworkConfig.NetworkTransport = transport;
            networkManager.NetworkConfig.MaxConnectedClients = GameRules.MaxPlayersPerMatch;
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.NetworkConfig.EnableSceneManagement = true;
            networkManager.ConnectionApprovalCallback += ApproveConnection;
            callbacksRegistered = true;
        }

        private void Start()
        {
            string[] args = Environment.GetCommandLineArgs();

            string addressArgument = FindArgumentValue(args, "--ar-address=");
            if (!string.IsNullOrWhiteSpace(addressArgument))
                clientAddress = addressArgument;

            string portArgument = FindArgumentValue(args, "--ar-port=");
            ushort parsedPort;
            if (!string.IsNullOrWhiteSpace(portArgument)
                && ushort.TryParse(portArgument, out parsedPort)
                && parsedPort > 0)
                port = parsedPort;

            if (args.Contains("--ar-server"))
                StartDedicatedServer();
            else if (args.Contains("--ar-host"))
                StartDevelopmentHost();
            else if (args.Contains("--ar-client"))
                StartClient();
        }

        public bool StartDedicatedServer()
        {
            if (networkManager == null || networkManager.IsListening)
                return false;

            transport.SetConnectionData("0.0.0.0", port, "0.0.0.0");
            bool started = networkManager.StartServer();
            statusMessage = started
                ? "Dedicated server listening on UDP " + port
                : "Dedicated server failed to start";
            return started;
        }

        public bool StartDevelopmentHost()
        {
            if (networkManager == null || networkManager.IsListening)
                return false;

            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            bool started = networkManager.StartHost();
            statusMessage = started
                ? "Development Host (not production fair-play)"
                : "Development Host failed to start";
            return started;
        }

        public bool StartClient()
        {
            if (networkManager == null || networkManager.IsListening || string.IsNullOrWhiteSpace(clientAddress))
                return false;

            transport.SetConnectionData(clientAddress.Trim(), port);
            bool started = networkManager.StartClient();
            statusMessage = started
                ? "Connecting to " + clientAddress + ":" + port
                : "Client failed to start";
            return started;
        }

        public void SetClientAddress(string value)
        {
            clientAddress = value;
        }

        private void ApproveConnection(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            int connectedClients = networkManager.ConnectedClientsIds.Count;
            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;

            bool approved = connectedClients < GameRules.MaxPlayersPerMatch
                && (match == null || match.CanApproveConnection(connectedClients));

            response.Approved = approved;
            response.CreatePlayerObject = approved;
            response.Pending = false;

            if (!approved)
                response.Reason = "AR STRIKE match is full or has already started.";
        }

        private void OnGUI()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (networkManager == null)
                return;

            GUILayout.BeginArea(new Rect(12f, 12f, 310f, 238f), GUI.skin.box);
            GUILayout.Label("AR STRIKE — Network QA");
            GUILayout.Label("Mode: " + GetModeLabel());
            GUILayout.Label(statusMessage);

            if (!networkManager.IsListening)
            {
                GUILayout.Label("Client address");
                clientAddress = GUILayout.TextField(clientAddress);

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Host (QA)"))
                    StartDevelopmentHost();
                if (GUILayout.Button("Dedicated Server"))
                    StartDedicatedServer();
                GUILayout.EndHorizontal();

                if (GUILayout.Button("Join Server"))
                    StartClient();
            }
            else
            {
                GUILayout.Label("Connected players: " + networkManager.ConnectedClientsIds.Count + " / " + GameRules.MaxPlayersPerMatch);
                if (networkManager.IsServer && networkManager.IsClient)
                    GUILayout.Label("Host sessions are for testing only.");

                if (GUILayout.Button("Disconnect / Stop"))
                {
                    if (networkManager.IsServer)
                        networkManager.Shutdown();
                    else
                        networkManager.Shutdown();

                    statusMessage = "Disconnected";
                }
            }

            GUILayout.EndArea();
#endif
        }

        private string GetModeLabel()
        {
            if (networkManager.IsHost)
                return "Host / Client";
            if (networkManager.IsServer)
                return "Dedicated Server";
            if (networkManager.IsClient)
                return "Client";
            return "Offline";
        }

        private static string FindArgumentValue(string[] args, string prefix)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return args[i].Substring(prefix.Length);
            }

            return null;
        }

        private void OnDestroy()
        {
            if (callbacksRegistered && networkManager != null)
                networkManager.ConnectionApprovalCallback -= ApproveConnection;
        }
    }
}
