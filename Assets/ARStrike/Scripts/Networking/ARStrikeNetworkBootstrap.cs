using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ARStrike.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.Networking;

namespace ARStrike.Networking
{
    /// <summary>
    /// Starts local QA sessions and authenticated dedicated-server sessions.
    /// Production connections fail closed unless a short-lived, single-use join ticket is consumed.
    /// Service credentials are read from server process environment variables and are never serialized.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    [RequireComponent(typeof(UnityTransport))]
    public sealed class ARStrikeNetworkBootstrap : MonoBehaviour
    {
        private const string DefaultMatchmakingUrl = "https://ar-strike-matchmaking.zojajiali4.workers.dev";
        private const float MatchServerShutdownGraceSeconds = 12f;

        [SerializeField] private ushort port = 7777;
        [SerializeField] private string defaultServerAddress = "127.0.0.1";
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private UnityTransport transport;

        private readonly Dictionary<ulong, string> authenticatedPlayerIds = new Dictionary<ulong, string>();
        private string clientAddress;
        private string statusMessage = "Offline";
        private string matchmakingBaseUrl;
        private string gameServerToken;
        private string serverLeaseToken;
        private string expectedMatchId;
        private string joinTicket;
        private bool callbacksRegistered;
        private bool developmentHostRequested;
        private string serverRegion = "eu";
        private string publicServerAddress;
        private ushort publicServerPort;
        private bool publicServerPortConfigured;
        private bool closeMatchRequestRunning;
        private bool matchRoomClosed;
        private Coroutine serverLeaseRoutine;

        private void Awake()
        {
            if (networkManager == null)
                networkManager = GetComponent<NetworkManager>();

            if (transport == null)
                transport = GetComponent<UnityTransport>();

            clientAddress = defaultServerAddress;
            matchmakingBaseUrl = Environment.GetEnvironmentVariable("ARSTRIKE_MATCHMAKING_URL");
            if (string.IsNullOrWhiteSpace(matchmakingBaseUrl))
                matchmakingBaseUrl = DefaultMatchmakingUrl;

            gameServerToken = Environment.GetEnvironmentVariable("ARSTRIKE_GAME_SERVER_TOKEN");
            serverLeaseToken = Environment.GetEnvironmentVariable("ARSTRIKE_SERVER_LEASE_TOKEN");
            expectedMatchId = Environment.GetEnvironmentVariable("ARSTRIKE_MATCH_ID");
            string configuredRegion = Environment.GetEnvironmentVariable("ARSTRIKE_REGION");
            if (!string.IsNullOrWhiteSpace(configuredRegion))
                serverRegion = configuredRegion.Trim().ToLowerInvariant();

            publicServerAddress = Environment.GetEnvironmentVariable("ARSTRIKE_PUBLIC_ADDRESS");
            string publicPort = Environment.GetEnvironmentVariable("ARSTRIKE_PUBLIC_PORT");
            ushort configuredPublicPort;
            if (!string.IsNullOrWhiteSpace(publicPort)
                && ushort.TryParse(publicPort, out configuredPublicPort)
                && configuredPublicPort > 0)
            {
                publicServerPort = configuredPublicPort;
                publicServerPortConfigured = true;
            }

            networkManager.NetworkConfig.NetworkTransport = transport;
            networkManager.NetworkConfig.MaxConnectedClients = GameRules.MaxPlayersPerMatch;
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.NetworkConfig.EnableSceneManagement = true;
            networkManager.ConnectionApprovalCallback += ApproveConnection;
            networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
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

            string matchArgument = FindArgumentValue(args, "--ar-match-id=");
            if (!string.IsNullOrWhiteSpace(matchArgument))
                expectedMatchId = matchArgument.Trim();

            string ticketArgument = FindArgumentValue(args, "--ar-ticket=");
            if (!string.IsNullOrWhiteSpace(ticketArgument))
                joinTicket = ticketArgument.Trim();

            string urlArgument = FindArgumentValue(args, "--ar-matchmaking-url=");
            if (!string.IsNullOrWhiteSpace(urlArgument))
                matchmakingBaseUrl = urlArgument.Trim();

            string publicAddressArgument = FindArgumentValue(args, "--ar-public-address=");
            if (!string.IsNullOrWhiteSpace(publicAddressArgument))
                publicServerAddress = publicAddressArgument.Trim();

            string publicPortArgument = FindArgumentValue(args, "--ar-public-port=");
            ushort parsedPublicPort;
            if (!string.IsNullOrWhiteSpace(publicPortArgument)
                && ushort.TryParse(publicPortArgument, out parsedPublicPort)
                && parsedPublicPort > 0)
            {
                publicServerPort = parsedPublicPort;
                publicServerPortConfigured = true;
            }

            if (!publicServerPortConfigured)
                publicServerPort = port;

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

            if (string.IsNullOrWhiteSpace(expectedMatchId)
                || string.IsNullOrWhiteSpace(gameServerToken)
                || string.IsNullOrWhiteSpace(serverLeaseToken)
                || string.IsNullOrWhiteSpace(publicServerAddress)
                || publicServerPort == 0
                || (serverRegion != "eu" && serverRegion != "us" && serverRegion != "asia"))
            {
                statusMessage = "Dedicated server refused to start: match ID, server credential, public address or public UDP port is missing.";
                Debug.LogError(statusMessage);
                return false;
            }

            developmentHostRequested = false;
            matchRoomClosed = false;
            transport.SetConnectionData("0.0.0.0", port, "0.0.0.0");
            bool started = networkManager.StartServer();
            if (started)
            {
                statusMessage = "Dedicated server listening on UDP " + port + "; registering match endpoint.";
                serverLeaseRoutine = StartCoroutine(ServerLeaseRoutine());
            }
            else
            {
                statusMessage = "Dedicated server failed to start";
            }
            return started;
        }

        public bool StartDevelopmentHost()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (networkManager == null || networkManager.IsListening)
                return false;

            developmentHostRequested = true;
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            bool started = networkManager.StartHost();
            if (!started)
                developmentHostRequested = false;

            statusMessage = started
                ? "Development Host (QA only; ticket bypass enabled in this build)"
                : "Development Host failed to start";
            return started;
#else
            statusMessage = "Host mode is disabled in production builds.";
            return false;
#endif
        }

        public bool StartClient()
        {
            if (networkManager == null || networkManager.IsListening || string.IsNullOrWhiteSpace(clientAddress))
                return false;

            if (!TryBuildConnectionPayload(out byte[] connectionPayload))
            {
                statusMessage = "A valid match ID and short-lived join ticket are required.";
                Debug.LogWarning(statusMessage);
                return false;
            }

            networkManager.NetworkConfig.ConnectionData = connectionPayload;
            transport.SetConnectionData(clientAddress.Trim(), port);
            bool started = networkManager.StartClient();
            statusMessage = started
                ? "Connecting to " + clientAddress + ":" + port + " with a match ticket"
                : "Client failed to start";
            return started;
        }

        /// <summary>
        /// Called by the authenticated matchmaking client after it receives a ready match response.
        /// The join ticket is a short-lived bearer credential; never log or persist it in plaintext.
        /// </summary>
        public void SetJoinTicket(string matchId, string ticket)
        {
            expectedMatchId = string.IsNullOrWhiteSpace(matchId) ? null : matchId.Trim();
            joinTicket = string.IsNullOrWhiteSpace(ticket) ? null : ticket.Trim();
        }

        public void SetClientEndpoint(string address, int serverPort)
        {
            if (!string.IsNullOrWhiteSpace(address))
                clientAddress = address.Trim();

            if (serverPort > 0 && serverPort <= ushort.MaxValue)
                port = (ushort)serverPort;
        }

        public bool IsListening
        {
            get { return networkManager != null && networkManager.IsListening; }
        }

        public bool DisconnectForRematch()
        {
            if (networkManager == null)
                return false;

            if (!networkManager.IsListening)
                return true;

            if (!networkManager.IsClient || networkManager.IsServer)
                return false;

            networkManager.Shutdown();
            return true;
        }

        public void SetClientAddress(string value)
        {
            clientAddress = value;
        }

        public bool IsAuthenticatedDedicatedServer
        {
            get
            {
                return networkManager != null
                    && networkManager.IsServer
                    && !networkManager.IsHost
                    && !string.IsNullOrWhiteSpace(gameServerToken)
                    && !string.IsNullOrWhiteSpace(serverLeaseToken)
                    && !string.IsNullOrWhiteSpace(expectedMatchId);
            }
        }

        public void CloseMatchRoom(Action<bool, string> completed = null)
        {
            if (!IsAuthenticatedDedicatedServer)
            {
                completed?.Invoke(false, "Match-room closure is available only on an authenticated dedicated server.");
                return;
            }

            if (closeMatchRequestRunning)
            {
                completed?.Invoke(false, "Match-room closure is already running.");
                return;
            }

            StartCoroutine(CloseMatchRoomRoutine(completed));
        }


        private IEnumerator ServerLeaseRoutine()
        {
            bool registered = false;
            float retryDelay = 2f;

            while (IsAuthenticatedDedicatedServer && !matchRoomClosed)
            {
                string route = registered
                    ? "/internal/servers/heartbeat"
                    : "/internal/servers/register";

                string jsonBody = registered
                    ? JsonUtility.ToJson(new ARStrikeServerMatchRequest
                    {
                        matchId = expectedMatchId,
                        leaseToken = serverLeaseToken
                    })
                    : JsonUtility.ToJson(new ARStrikeServerRegistrationRequest
                    {
                        matchId = expectedMatchId,
                        leaseToken = serverLeaseToken,
                        address = publicServerAddress,
                        port = publicServerPort
                    });

                using (var request = new UnityWebRequest(matchmakingBaseUrl.TrimEnd('/') + route, "POST"))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.timeout = 7;
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("Authorization", "Bearer " + gameServerToken);

                    yield return request.SendWebRequest();

                    bool success = request.result == UnityWebRequest.Result.Success
                        && request.responseCode >= 200
                        && request.responseCode < 300;

                    if (success)
                    {
                        registered = true;
                        retryDelay = 2f;
                        statusMessage = "Match server registered; UDP endpoint heartbeat active.";
                    }
                    else if (request.responseCode == 409)
                    {
                        matchRoomClosed = true;
                        registered = false;
                        statusMessage = "Dedicated-server lease was fenced or the match is closed. Shutting down this server instance.";
                        if (networkManager != null && networkManager.IsListening)
                            networkManager.Shutdown();
#if !UNITY_EDITOR
                        Application.Quit();
#endif
                        break;
                    }
                    else
                    {
                        registered = false;
                        statusMessage = "Match server registration/heartbeat pending (HTTP "
                            + request.responseCode + ").";
                        retryDelay = Mathf.Min(15f, retryDelay * 1.7f);
                    }
                }

                if (!matchRoomClosed)
                {
                    yield return new WaitForSecondsRealtime(registered ? 10f : retryDelay);
                }
            }

            serverLeaseRoutine = null;
        }

        private IEnumerator CloseMatchRoomRoutine(Action<bool, string> completed)
        {
            closeMatchRequestRunning = true;
            bool success = false;
            string message = "Match-room closure failed.";

            string endpoint = matchmakingBaseUrl.TrimEnd('/')
                + "/internal/matches/" + Uri.EscapeDataString(expectedMatchId)
                + "/close?region=" + Uri.EscapeDataString(serverRegion)
                + "&mode=core-breach";

            for (int attempt = 1; attempt <= 3; attempt++)
            {
                using (var request = new UnityWebRequest(endpoint, "POST"))
                {
                    var closeRequest = new ARStrikeServerMatchRequest
                    {
                        matchId = expectedMatchId,
                        leaseToken = serverLeaseToken
                    };
                    request.uploadHandler = new UploadHandlerRaw(
                        Encoding.UTF8.GetBytes(JsonUtility.ToJson(closeRequest)));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.timeout = 7;
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("Authorization", "Bearer " + gameServerToken);

                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success
                        && request.responseCode >= 200
                        && request.responseCode < 300)
                    {
                        success = true;
                        message = "Match-room closed and queue entries released.";
                        break;
                    }

                    message = "Match-room close request failed (HTTP " + request.responseCode + ").";
                }

                if (!success && attempt < 3)
                    yield return new WaitForSecondsRealtime(1.5f * attempt);
            }

            closeMatchRequestRunning = false;
            if (success)
            {
                matchRoomClosed = true;
                if (serverLeaseRoutine != null)
                {
                    StopCoroutine(serverLeaseRoutine);
                    serverLeaseRoutine = null;
                }
                statusMessage = message;
                StartCoroutine(ShutdownServerAfterMatchGrace());
            }
            else
            {
                Debug.LogError("AR STRIKE: " + message);
            }

            completed?.Invoke(success, message);
        }

        private IEnumerator ShutdownServerAfterMatchGrace()
        {
            yield return new WaitForSecondsRealtime(MatchServerShutdownGraceSeconds);

            if (networkManager != null && networkManager.IsListening)
                networkManager.Shutdown();

#if !UNITY_EDITOR
            Application.Quit();
#endif
        }

        public bool TryGetAuthenticatedPlayerId(ulong clientNetworkId, out string playerId)
        {
            return authenticatedPlayerIds.TryGetValue(clientNetworkId, out playerId);
        }

        private bool TryBuildConnectionPayload(out byte[] payload)
        {
            payload = null;
            if (string.IsNullOrWhiteSpace(expectedMatchId)
                || string.IsNullOrWhiteSpace(joinTicket)
                || joinTicket.Length < 32
                || joinTicket.Length > 128)
                return false;

            var data = new ARStrikeJoinTicketPayload
            {
                version = 1,
                matchId = expectedMatchId,
                ticket = joinTicket
            };

            payload = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
            return payload.Length > 0 && payload.Length <= 1024;
        }

        private void ApproveConnection(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            int connectedClients = networkManager.ConnectedClientsIds.Count;
            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;

            bool withinCapacity = connectedClients < GameRules.MaxPlayersPerMatch
                && (match == null || match.CanApproveConnection(connectedClients));
            if (!withinCapacity)
            {
                Deny(response, "AR STRIKE match is full or has already started.");
                return;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (developmentHostRequested && networkManager.IsServer)
            {
                response.Approved = true;
                response.CreatePlayerObject = true;
                response.Pending = false;
                return;
            }
#endif

            if (string.IsNullOrWhiteSpace(gameServerToken)
                || string.IsNullOrWhiteSpace(expectedMatchId)
                || request.Payload == null
                || request.Payload.Length == 0
                || request.Payload.Length > 1024)
            {
                Deny(response, "A valid authenticated join ticket is required.");
                return;
            }

            ARStrikeJoinTicketPayload payload;
            try
            {
                payload = JsonUtility.FromJson<ARStrikeJoinTicketPayload>(Encoding.UTF8.GetString(request.Payload));
            }
            catch (Exception)
            {
                payload = null;
            }

            if (payload == null
                || payload.version != 1
                || !string.Equals(payload.matchId, expectedMatchId, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(payload.ticket)
                || payload.ticket.Length < 32
                || payload.ticket.Length > 128)
            {
                Deny(response, "Join ticket payload is invalid or belongs to another match.");
                return;
            }

            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Pending = true;
            StartCoroutine(VerifyJoinTicket(request.ClientNetworkId, payload, response));
        }

        private IEnumerator VerifyJoinTicket(
            ulong clientNetworkId,
            ARStrikeJoinTicketPayload payload,
            NetworkManager.ConnectionApprovalResponse response)
        {
            var body = new ARStrikeTicketConsumeRequest
            {
                matchId = payload.matchId,
                ticket = payload.ticket,
                leaseToken = serverLeaseToken
            };
            byte[] bodyBytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));
            string endpoint = matchmakingBaseUrl.TrimEnd('/') + "/internal/tickets/consume";

            using (var request = new UnityWebRequest(endpoint, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(bodyBytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 7;
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + gameServerToken);

                yield return request.SendWebRequest();

                ARStrikeTicketConsumeResponse result = null;
                if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200)
                {
                    try
                    {
                        result = JsonUtility.FromJson<ARStrikeTicketConsumeResponse>(request.downloadHandler.text);
                    }
                    catch (Exception)
                    {
                        result = null;
                    }
                }

                bool approved = result != null
                    && result.approved
                    && string.Equals(result.matchId, expectedMatchId, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(result.playerId)
                    && networkManager != null
                    && networkManager.IsListening;

                if (approved)
                {
                    authenticatedPlayerIds[clientNetworkId] = result.playerId;
                    response.Approved = true;
                    response.CreatePlayerObject = true;
                    response.Reason = string.Empty;
                    statusMessage = "Authenticated player joined the match.";
                }
                else
                {
                    response.Approved = false;
                    response.CreatePlayerObject = false;
                    response.Reason = request.result == UnityWebRequest.Result.Success
                        ? "Join ticket was invalid, expired or already used."
                        : "Join-ticket verification service is unavailable.";
                    statusMessage = response.Reason;
                }

                response.Pending = false;
            }
        }

        private static void Deny(NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Pending = false;
            response.Reason = reason;
        }

        private void HandleClientDisconnected(ulong clientNetworkId)
        {
            authenticatedPlayerIds.Remove(clientNetworkId);
        }

        private void OnGUI()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (networkManager == null)
                return;

            GUILayout.BeginArea(new Rect(12f, 12f, 330f, 258f), GUI.skin.box);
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

                if (GUILayout.Button("Join Server (ticket required)"))
                    StartClient();
            }
            else
            {
                GUILayout.Label("Connected players: " + networkManager.ConnectedClientsIds.Count + " / " + GameRules.MaxPlayersPerMatch);
                if (networkManager.IsServer && networkManager.IsClient)
                    GUILayout.Label("Host sessions are for testing only.");

                if (GUILayout.Button("Disconnect / Stop"))
                {
                    networkManager.Shutdown();
                    developmentHostRequested = false;
                    authenticatedPlayerIds.Clear();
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
            {
                networkManager.ConnectionApprovalCallback -= ApproveConnection;
                networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }
    }
}
