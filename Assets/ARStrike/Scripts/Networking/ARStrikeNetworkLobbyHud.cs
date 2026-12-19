using UnityEngine;
using Unity.Netcode;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace ARStrike.Networking
{
    /// <summary>
    /// Production-facing mobile entry screen for authenticated matchmaking.
    /// The development-only OnGUI controls remain separate and are not required by players.
    /// </summary>
    [RequireComponent(typeof(ARStrikeMatchmakingClient))]
    [RequireComponent(typeof(ARStrikeNetworkBootstrap))]
    public sealed class ARStrikeNetworkLobbyHud : MonoBehaviour
    {
        private ARStrikeMatchmakingClient matchmaking;
        private ARStrikeNetworkBootstrap networkBootstrap;
        private GameObject canvasRoot;
        private GameObject panel;
        private Text statusText;
        private Button findButton;
        private Button cancelButton;
        private Button practiceButton;
        private float refreshAt;
        private string lastStatus;

        private void Awake()
        {
            matchmaking = GetComponent<ARStrikeMatchmakingClient>();
            networkBootstrap = GetComponent<ARStrikeNetworkBootstrap>();
        }

        private void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.orientation = ScreenOrientation.LandscapeLeft;
#endif
            // Dedicated server builds have no local player-facing menu.
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsServer && !manager.IsClient)
                return;

            EnsureEventSystem();
            Build();
        }

        private void Update()
        {
            if (panel == null)
                return;

            bool connected = networkBootstrap != null && networkBootstrap.IsListening;
            panel.SetActive(!connected);

            if (connected)
                return;

            if (Time.unscaledTime < refreshAt)
                return;

            refreshAt = Time.unscaledTime + 0.2f;
            bool searching = matchmaking != null && matchmaking.IsSearching;
            if (findButton != null)
                findButton.interactable = !searching;
            if (cancelButton != null)
                cancelButton.interactable = searching;
            if (practiceButton != null)
                practiceButton.interactable = !searching;

            string status = matchmaking != null ? matchmaking.StatusMessage : "Matchmaking is unavailable";
            if (!string.Equals(status, lastStatus, System.StringComparison.Ordinal))
            {
                lastStatus = status;
                if (statusText != null)
                    statusText.text = status;
            }
        }

        private void Build()
        {
            canvasRoot = new GameObject("ARSTRIKE_Lobby_Canvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasRoot.transform.SetParent(transform, false);

            Canvas canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasRoot.transform as RectTransform;
            panel = CreateImage("Lobby_Main_Panel", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(620f, 470f), new Color(0.025f, 0.045f, 0.065f, 0.94f));

            RectTransform panelRect = panel.transform as RectTransform;
            CreateText("Lobby_Title", panelRect, new Vector2(0.08f, 0.76f), new Vector2(0.92f, 0.94f),
                "AR STRIKE", 54, TextAnchor.MiddleCenter);
            CreateText("Lobby_Subtitle", panelRect, new Vector2(0.08f, 0.65f), new Vector2(0.92f, 0.77f),
                "CORE BREACH  •  2–8 OPERATORS", 22, TextAnchor.MiddleCenter);

            statusText = CreateText("Lobby_Status", panelRect, new Vector2(0.10f, 0.43f), new Vector2(0.90f, 0.61f),
                "Ready to find a match", 22, TextAnchor.MiddleCenter);
            statusText.resizeTextForBestFit = true;
            statusText.resizeTextMinSize = 16;
            statusText.resizeTextMaxSize = 24;

            findButton = CreateButton("Lobby_Find_Match", panelRect, new Vector2(0.13f, 0.27f),
                new Vector2(0.87f, 0.42f), "FIND MATCH", new Color(0.08f, 0.48f, 0.43f), JoinQueue);
            cancelButton = CreateButton("Lobby_Cancel_Search", panelRect, new Vector2(0.13f, 0.14f),
                new Vector2(0.87f, 0.26f), "CANCEL SEARCH", new Color(0.20f, 0.24f, 0.29f), CancelQueue);
            practiceButton = CreateButton("Lobby_Practice_Range", panelRect, new Vector2(0.13f, 0.025f),
                new Vector2(0.87f, 0.135f), "PRACTICE RANGE  •  OFFLINE", new Color(0.10f, 0.31f, 0.37f), OpenPractice);
            cancelButton.interactable = false;
        }

        private void JoinQueue()
        {
            if (matchmaking == null)
                return;

            lastStatus = null;
            matchmaking.JoinQueueAndConnect((success, message) =>
            {
                if (statusText != null)
                    statusText.text = message;
                if (!success && findButton != null)
                    findButton.interactable = true;
            });
        }

        private void OpenPractice()
        {
            if (matchmaking != null && matchmaking.IsSearching)
                return;

            SceneManager.LoadScene("ARStrike_Prototype");
        }

        private void CancelQueue()
        {
            if (matchmaking == null)
                return;

            matchmaking.LeaveQueue((success, message) =>
            {
                if (statusText != null)
                    statusText.text = message;
                if (findButton != null)
                    findButton.interactable = true;
                if (cancelButton != null)
                    cancelButton.interactable = false;
            });
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;

            GameObject eventSystem = new GameObject("ARSTRIKE_EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }

        private static GameObject CreateImage(string name, RectTransform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image));
            item.transform.SetParent(parent, false);
            RectTransform rect = item.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            item.GetComponent<Image>().color = color;
            return item;
        }

        private static Text CreateText(string name, RectTransform parent,
            Vector2 anchorMin, Vector2 anchorMax, string value, int fontSize, TextAnchor alignment)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Text));
            item.transform.SetParent(parent, false);
            RectTransform rect = item.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text text = item.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static Button CreateButton(string name, RectTransform parent,
            Vector2 anchorMin, Vector2 anchorMax, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            GameObject item = CreateImage(name, parent, anchorMin, anchorMax, Vector2.zero, Vector2.zero, color);
            Button button = item.AddComponent<Button>();
            button.targetGraphic = item.GetComponent<Image>();
            button.transition = Selectable.Transition.ColorTint;
            button.onClick.AddListener(onClick);

            Text text = CreateText(name + "_Label", item.transform as RectTransform,
                Vector2.zero, Vector2.one, label, 28, TextAnchor.MiddleCenter);
            text.raycastTarget = false;
            return button;
        }

        private void OnDestroy()
        {
            if (canvasRoot != null)
                Destroy(canvasRoot);
        }
    }
}
