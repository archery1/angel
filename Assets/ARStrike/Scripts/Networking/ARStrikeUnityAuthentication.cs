using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace ARStrike.Networking
{
    /// <summary>
    /// Creates a recoverable Unity Authentication anonymous identity.
    /// The SDK keeps its session token; the game sends only the short-lived access/id token to matchmaking.
    /// </summary>
    public sealed class ARStrikeUnityAuthentication : MonoBehaviour
    {
        public static ARStrikeUnityAuthentication Instance { get; private set; }

        private Task<bool> signInTask;

        public bool IsSignedIn =>
            UnityServices.State == ServicesInitializationState.Initialized &&
            AuthenticationService.Instance.IsSignedIn;

        public string PlayerId =>
            IsSignedIn ? AuthenticationService.Instance.PlayerId : null;

        public string AccessToken =>
            IsSignedIn ? AuthenticationService.Instance.AccessToken : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateBeforeSceneLoad()
        {
            if (Instance != null)
                return;

            GameObject root = new GameObject("ARSTRIKE_UnityAuthentication");
            DontDestroyOnLoad(root);
            root.AddComponent<ARStrikeUnityAuthentication>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public Task<bool> EnsureAuthenticatedAsync()
        {
            if (IsSignedIn)
                return Task.FromResult(true);

            if (signInTask == null || signInTask.IsCompleted)
                signInTask = InitializeAndSignInAsync();

            return signInTask;
        }

        private async Task<bool> InitializeAndSignInAsync()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();

                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();

                bool ready = AuthenticationService.Instance.IsSignedIn
                    && !string.IsNullOrWhiteSpace(AuthenticationService.Instance.PlayerId)
                    && !string.IsNullOrWhiteSpace(AuthenticationService.Instance.AccessToken);

                if (!ready)
                    Debug.LogWarning("AR STRIKE: Unity Authentication returned without a usable player session.");

                return ready;
            }
            catch (Exception exception)
            {
                Debug.LogError("AR STRIKE: Unity Authentication could not initialize. " + exception.Message);
                return false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}
