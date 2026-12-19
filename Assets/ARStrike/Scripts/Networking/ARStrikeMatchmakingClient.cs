using System;
using System.Collections;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace ARStrike.Networking
{
    [Serializable]
    internal sealed class ARStrikeQueueStatus
    {
        public string state;
        public string playerId;
        public string matchId;
        public int playerCount;
        public int queueSize;
        public string serverAddress;
        public int serverPort;
        public string joinTicket;
        public long ticketExpiresAt;
    }

    /// <summary>
    /// Authenticates with Unity Services, joins the trusted regional queue and connects
    /// only after the Worker returns a match-scoped, one-time join ticket.
    /// </summary>
    public sealed class ARStrikeMatchmakingClient : MonoBehaviour
    {
        private const string DefaultWorkerUrl = "https://ar-strike-matchmaking.zojajiali4.workers.dev";
        private const float PollIntervalSeconds = 2f;
        private const float QueueTimeoutSeconds = 70f;

        [SerializeField] private string region = "eu";
        [SerializeField] private ARStrikeNetworkBootstrap networkBootstrap;

        private ARStrikeUnityAuthentication authentication;
        private bool searchRunning;
        private string statusMessage = "Not searching";

        public string StatusMessage => statusMessage;
        public bool IsSearching => searchRunning;

        private void Awake()
        {
            authentication = ARStrikeUnityAuthentication.Instance;
            if (networkBootstrap == null)
                networkBootstrap = GetComponent<ARStrikeNetworkBootstrap>();
            if (authentication == null)
                Debug.LogWarning("AR STRIKE: Unity Authentication service object has not been created yet.");
        }

        public void JoinQueueAndConnect(Action<bool, string> completed)
        {
            if (searchRunning)
            {
                completed?.Invoke(false, "A matchmaking search is already running.");
                return;
            }

            if (networkBootstrap != null && networkBootstrap.IsListening)
            {
                completed?.Invoke(false, "You are already connected to a match. Use the post-match button after the result.");
                return;
            }

            StartCoroutine(JoinQueueRoutine(completed, false));
        }

        public void StartNextMatch(Action<bool, string> completed)
        {
            if (searchRunning)
            {
                completed?.Invoke(false, "A matchmaking search is already running.");
                return;
            }

            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;
            if (match == null || match.CurrentPhase != MatchPhase.MatchOver)
            {
                completed?.Invoke(false, "The current match has not finished yet.");
                return;
            }

            if (networkBootstrap == null)
                networkBootstrap = GetComponent<ARStrikeNetworkBootstrap>();

            if (networkBootstrap == null)
            {
                completed?.Invoke(false, "Network bootstrap component is missing.");
                return;
            }

            StartCoroutine(JoinQueueRoutine(completed, true));
        }

        public void LeaveQueue(Action<bool, string> completed = null)
        {
            if (searchRunning)
            {
                StopAllCoroutines();
                searchRunning = false;
            }

            StartCoroutine(LeaveQueueRoutine(completed));
        }

        private IEnumerator JoinQueueRoutine(Action<bool, string> completed, bool rematch)
        {
            searchRunning = true;
            statusMessage = "Signing in";
            if (authentication == null)
                authentication = ARStrikeUnityAuthentication.Instance;

            if (authentication == null)
            {
                Finish(false, "Unity Authentication is unavailable.", completed);
                yield break;
            }

            Task<bool> authTask = authentication.EnsureAuthenticatedAsync();
            while (!authTask.IsCompleted)
                yield return null;

            if (authTask.IsFaulted || !authTask.Result || string.IsNullOrWhiteSpace(authentication.AccessToken))
            {
                Finish(false, "Unity account sign-in failed. Check the Unity project link and network connection.", completed);
                yield break;
            }

            string route = "/v1/queue/" + Uri.EscapeDataString(region) + "/core-breach/";

            bool requestOk = false;
            string responseBody = null;
            long responseCode = 0;

            if (rematch)
            {
                statusMessage = "Waiting for the previous match to close";
                float releaseWait = 0f;
                bool previousMatchReleased = false;

                while (releaseWait < 18f)
                {
                    requestOk = false;
                    responseBody = null;
                    responseCode = 0;
                    yield return SendRequest(route + "status", "GET", null, (ok, body, code) =>
                    {
                        requestOk = ok;
                        responseBody = body;
                        responseCode = code;
                    });

                    if (!requestOk)
                    {
                        Finish(false, "Could not check the previous match state (HTTP " + responseCode + ").", completed);
                        yield break;
                    }

                    ARStrikeQueueStatus previous = ParseStatus(responseBody);
                    if (previous == null)
                    {
                        Finish(false, "The previous match status response was invalid.", completed);
                        yield break;
                    }

                    if (previous.state == "not_queued")
                    {
                        previousMatchReleased = true;
                        break;
                    }

                    if (previous.state != "matched" && previous.state != "provisioning")
                    {
                        Finish(false, "Previous match state: " + previous.state, completed);
                        yield break;
                    }

                    yield return new WaitForSecondsRealtime(1f);
                    releaseWait += 1f;
                }

                if (!previousMatchReleased)
                {
                    Finish(false, "The dedicated server has not released the previous match yet. Try again shortly.", completed);
                    yield break;
                }
            }

            statusMessage = "Joining the " + region.ToUpperInvariant() + " queue";

            bool joinRequestOk = false;
            yield return SendRequest(route + "join", "POST", "{}", (ok, body, code) =>
            {
                joinRequestOk = ok;
                responseBody = body;
                responseCode = code;
            });

            if (!joinRequestOk)
            {
                Finish(false, "Matchmaking request failed (HTTP " + responseCode + ").", completed);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed <= QueueTimeoutSeconds)
            {
                ARStrikeQueueStatus state = ParseStatus(responseBody);
                if (state == null)
                {
                    Finish(false, "Matchmaking returned an invalid response.", completed);
                    yield break;
                }

                if (state.state == "ready")
                {
                    if (networkBootstrap == null)
                        networkBootstrap = GetComponent<ARStrikeNetworkBootstrap>();

                    if (networkBootstrap == null)
                    {
                        Finish(false, "Network bootstrap component is missing.", completed);
                        yield break;
                    }

                    if (rematch)
                    {
                        if (!networkBootstrap.DisconnectForRematch())
                        {
                            Finish(false, "Could not disconnect from the completed match.", completed);
                            yield break;
                        }

                        float disconnectWait = 0f;
                        while (networkBootstrap.IsListening && disconnectWait < 8f)
                        {
                            yield return new WaitForSecondsRealtime(0.1f);
                            disconnectWait += 0.1f;
                        }

                        if (networkBootstrap.IsListening)
                        {
                            Finish(false, "The previous network session did not shut down cleanly.", completed);
                            yield break;
                        }
                    }

                    networkBootstrap.SetJoinTicket(state.matchId, state.joinTicket);
                    networkBootstrap.SetClientEndpoint(state.serverAddress, state.serverPort);
                    if (!networkBootstrap.StartClient())
                    {
                        Finish(false, "A valid match ticket was received, but the network client could not start.", completed);
                        yield break;
                    }

                    Finish(true, "Match found. Connecting to the dedicated server.", completed);
                    yield break;
                }

                if (state.state == "matched_waiting_for_server")
                {
                    statusMessage = "Match found — waiting for a dedicated server";
                    yield return new WaitForSecondsRealtime(PollIntervalSeconds);
                    elapsed += PollIntervalSeconds;

                    requestOk = false;
                    responseBody = null;
                    responseCode = 0;
                    yield return SendRequest(route + "status", "GET", null, (ok, body, code) =>
                    {
                        requestOk = ok;
                        responseBody = body;
                        responseCode = code;
                    });

                    if (!requestOk)
                    {
                        Finish(false, "Server allocation status request failed (HTTP " + responseCode + ").", completed);
                        yield break;
                    }
                    continue;
                }

                if (state.state != "waiting" && state.state != "matched" && state.state != "provisioning")
                {
                    Finish(false, "Matchmaking stopped: " + state.state, completed);
                    yield break;
                }

                statusMessage = "Searching for players (" + state.queueSize + "/8)";
                yield return new WaitForSecondsRealtime(PollIntervalSeconds);
                elapsed += PollIntervalSeconds;

                requestOk = false;
                responseBody = null;
                responseCode = 0;
                yield return SendRequest(route + "status", "GET", null, (ok, body, code) =>
                {
                    requestOk = ok;
                    responseBody = body;
                    responseCode = code;
                });

                if (!requestOk)
                {
                    Finish(false, "Queue status request failed (HTTP " + responseCode + ").", completed);
                    yield break;
                }
            }

            yield return LeaveQueueRequest();
            Finish(false, "No match was available before the queue timeout.", completed);
        }

        private IEnumerator LeaveQueueRoutine(Action<bool, string> completed)
        {
            if (authentication == null)
                authentication = ARStrikeUnityAuthentication.Instance;

            if (authentication == null || !authentication.IsSignedIn)
            {
                completed?.Invoke(false, "No authenticated player session is available.");
                yield break;
            }

            bool ok = false;
            string body = null;
            long code = 0;
            yield return SendRequest(
                "/v1/queue/" + Uri.EscapeDataString(region) + "/core-breach/leave",
                "POST",
                "{}",
                (success, response, status) =>
                {
                    ok = success;
                    body = response;
                    code = status;
                });

            statusMessage = ok ? "Queue cancelled" : "Could not cancel queue (HTTP " + code + ").";
            completed?.Invoke(ok, statusMessage);
        }

        private IEnumerator LeaveQueueRequest()
        {
            bool ignored = false;
            yield return SendRequest(
                "/v1/queue/" + Uri.EscapeDataString(region) + "/core-breach/leave",
                "POST",
                "{}",
                (ok, body, code) => ignored = ok);
        }

        private IEnumerator SendRequest(
            string route,
            string method,
            string body,
            Action<bool, string, long> completed)
        {
            if (authentication == null || string.IsNullOrWhiteSpace(authentication.AccessToken))
            {
                completed?.Invoke(false, null, 401);
                yield break;
            }

            string url = DefaultWorkerUrl + route;
            var request = new UnityWebRequest(url, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 12
            };

            if (method == "POST")
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body ?? "{}"));

            request.SetRequestHeader("Authorization", "Bearer " + authentication.AccessToken);
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();

            bool success = request.result == UnityWebRequest.Result.Success
                && request.responseCode >= 200
                && request.responseCode < 300;
            string response = request.downloadHandler != null ? request.downloadHandler.text : null;
            long responseCode = request.responseCode;
            request.Dispose();

            completed?.Invoke(success, response, responseCode);
        }

        private static ARStrikeQueueStatus ParseStatus(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return null;

            try
            {
                return JsonUtility.FromJson<ARStrikeQueueStatus>(body);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void Finish(bool success, string message, Action<bool, string> completed)
        {
            searchRunning = false;
            statusMessage = message;
            completed?.Invoke(success, message);
        }
    }
}
