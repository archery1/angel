using ARStrike.Core;
using ARStrike.Match;
using ARStrike.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARStrike.Networking
{
    /// <summary>Touch HUD for network-owned player objects. All actions become server requests.</summary>
    public sealed class ARStrikeNetworkMobileHud : MonoBehaviour
    {
        private ARStrikeNetworkPlayer player;
        private VirtualJoystick movementStick;
        private Text healthText;
        private Text ammoText;
        private Text matchText;
        private Text objectiveText;
        private Text hitConfirmText;
        private Text lookSensitivityText;
        private Image damageOverlay;
        private float damageFeedbackUntil;
        private float hitConfirmUntil;
        private const string LookSensitivityPreference = "ARSTRIKE_LOOK_SENSITIVITY";
        private GameObject matchOverPanel;
        private Text matchOverResultText;
        private Text nextMatchButtonText;
        private Button nextMatchButton;
        private bool nextMatchStarting;
        private float refreshAt;
        private RectTransform safeAreaRoot;
        private Rect lastSafeArea;

        public static ARStrikeNetworkMobileHud Create(ARStrikeNetworkPlayer owner)
        {
            EnsureEventSystem();

            GameObject canvasObject = new GameObject(
                "ARSTRIKE_NetworkHUD",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            ARStrikeNetworkMobileHud hud = canvasObject.AddComponent<ARStrikeNetworkMobileHud>();
            hud.player = owner;
            owner.SetLookSensitivityMultiplier(PlayerPrefs.GetFloat(LookSensitivityPreference, 1f));
            hud.Build();
            return hud;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;

            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }

        private void Build()
        {
            RectTransform canvasRect = transform as RectTransform;
            GameObject safeAreaObject = new GameObject("Network_Safe_Area", typeof(RectTransform));
            safeAreaObject.transform.SetParent(canvasRect, false);
            safeAreaRoot = safeAreaObject.GetComponent<RectTransform>();
            ApplySafeArea();

            RectTransform root = safeAreaRoot;

            GameObject look = CreateImage("Network_Look_Area", root,
                new Vector2(0.35f, 0f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.002f));
            look.AddComponent<ARStrikeNetworkLookPad>().Configure(player);

            healthText = CreateText("Network_Health", root,
                new Vector2(0.03f, 0.9f), new Vector2(0.24f, 0.98f), "HP 100", 30, TextAnchor.MiddleLeft);
            ammoText = CreateText("Network_Ammo", root,
                new Vector2(0.73f, 0.9f), new Vector2(0.97f, 0.98f), "60 / 120", 30, TextAnchor.MiddleRight);
            matchText = CreateText("Network_Match", root,
                new Vector2(0.30f, 0.91f), new Vector2(0.70f, 0.98f), "WAITING", 22, TextAnchor.MiddleCenter);
            objectiveText = CreateText("Network_Objective", root,
                new Vector2(0.31f, 0.82f), new Vector2(0.69f, 0.9f), "", 20, TextAnchor.MiddleCenter);

            CreateSensitivityControls(root);
            CreateCrosshair(root);
            hitConfirmText = CreateText("Network_Hit_Confirm", root,
                new Vector2(0.455f, 0.515f), new Vector2(0.545f, 0.565f),
                "HIT", 22, TextAnchor.MiddleCenter);
            hitConfirmText.color = new Color(1f, 0.78f, 0.25f, 0.95f);
            hitConfirmText.enabled = false;
            CreateMovementStick(root);

            CreateAction(root, "FIRE", NetworkMobileAction.Fire,
                new Vector2(0.87f, 0.20f), new Vector2(160f, 160f));
            CreateAction(root, "RELOAD", NetworkMobileAction.Reload,
                new Vector2(0.70f, 0.15f), new Vector2(122f, 96f));
            CreateAction(root, "INTERACT", NetworkMobileAction.Interact,
                new Vector2(0.69f, 0.34f), new Vector2(132f, 90f));
            CreateAction(root, "CROUCH", NetworkMobileAction.Crouch,
                new Vector2(0.88f, 0.43f), new Vector2(122f, 88f));
            CreateAction(root, "JUMP", NetworkMobileAction.Jump,
                new Vector2(0.73f, 0.47f), new Vector2(108f, 82f));
            CreateAction(root, "WEAPON", NetworkMobileAction.SwapFreeWeapon,
                new Vector2(0.70f, 0.57f), new Vector2(118f, 78f));
            CreateAction(root, "AIM", NetworkMobileAction.Aim,
                new Vector2(0.88f, 0.58f), new Vector2(118f, 78f));
            CreateAction(root, "SPRINT", NetworkMobileAction.Sprint,
                new Vector2(0.14f, 0.43f), new Vector2(132f, 82f));

            CreateMatchOverPanel(root);
            damageOverlay = CreateImage("Network_Damage_Flash", root,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.82f, 0.035f, 0.025f, 0f)).GetComponent<Image>();
            damageOverlay.raycastTarget = false;
            damageOverlay.transform.SetAsLastSibling();
            UpdateHud();
        }

        private void Update()
        {
            if (player != null && movementStick != null)
                player.SetMoveInput(movementStick.Value);

            if (hitConfirmText != null && hitConfirmText.enabled
                && Time.unscaledTime >= hitConfirmUntil)
                hitConfirmText.enabled = false;

            if (damageOverlay != null)
            {
                Color flash = damageOverlay.color;
                flash.a = 0.28f * Mathf.Clamp01((damageFeedbackUntil - Time.unscaledTime) / 0.38f);
                damageOverlay.color = flash;
            }

            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + 0.12f;
                ApplySafeArea();
                UpdateHud();
            }
        }


        public void ShowHitConfirm()
        {
            if (hitConfirmText == null)
                return;

            hitConfirmText.color = new Color(1f, 0.78f, 0.25f, 0.95f);
            hitConfirmText.enabled = true;
            hitConfirmUntil = Time.unscaledTime + 0.24f;
        }

        public void ShowDamageFeedback()
        {
            if (damageOverlay == null)
                return;
            damageFeedbackUntil = Time.unscaledTime + 0.38f;
        }

        private void CreateSensitivityControls(RectTransform root)
        {
            CreateSensitivityButton(root, "-", new Vector2(0.035f, 0.84f),
                () => AdjustSensitivity(-0.1f));
            lookSensitivityText = CreateText("Network_Look_Sensitivity", root,
                new Vector2(0.07f, 0.81f), new Vector2(0.195f, 0.87f), "LOOK 100%", 16, TextAnchor.MiddleCenter);
            CreateSensitivityButton(root, "+", new Vector2(0.23f, 0.84f),
                () => AdjustSensitivity(0.1f));
        }

        private void CreateSensitivityButton(RectTransform root, string label, Vector2 anchor, System.Action action)
        {
            GameObject buttonObject = CreateImage("Look_Sensitivity_" + label, root,
                anchor, anchor, Vector2.zero, new Vector2(76f, 68f),
                new Color(0.05f, 0.09f, 0.14f, 0.64f));
            Button button = buttonObject.AddComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;
            button.onClick.AddListener(() => action());
            Text buttonText = CreateText("Look_Sensitivity_Label_" + label,
                buttonObject.transform as RectTransform, Vector2.zero, Vector2.one,
                label, 28, TextAnchor.MiddleCenter);
            buttonText.raycastTarget = false;
        }

        private void AdjustSensitivity(float delta)
        {
            if (player == null)
                return;
            float next = Mathf.Clamp(player.LookSensitivityMultiplier + delta, 0.5f, 2f);
            player.SetLookSensitivityMultiplier(next);
            PlayerPrefs.SetFloat(LookSensitivityPreference, next);
            PlayerPrefs.Save();
            if (lookSensitivityText != null)
                lookSensitivityText.text = "LOOK " + Mathf.RoundToInt(next * 100f) + "%";
        }

        private void ApplySafeArea()
        {
            if (safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            Rect safe = Screen.safeArea;
            if (safe == lastSafeArea)
                return;

            lastSafeArea = safe;
            safeAreaRoot.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            safeAreaRoot.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            safeAreaRoot.offsetMin = Vector2.zero;
            safeAreaRoot.offsetMax = Vector2.zero;
        }

        private void UpdateHud()
        {
            if (player == null)
                return;

            if (healthText != null)
            {
                healthText.text = player.IsAlive
                    ? "HP  " + player.CurrentHealth.ToString()
                        + (player.HasArmorVest ? "  |  VEST READY" : "")
                    : "ELIMINATED  |  SPECTATING";
            }

            if (ammoText != null)
                ammoText.text = player.CurrentWeaponName + "\n"
                    + player.MagazineRounds + "  /  " + player.ReserveRounds;
            if (lookSensitivityText != null)
                lookSensitivityText.text = "LOOK " + Mathf.RoundToInt(player.LookSensitivityMultiplier * 100f) + "%";

            ARStrikeNetworkMatchController match = ARStrikeNetworkMatchController.Instance;
            if (matchText != null)
            {
                if (match == null)
                {
                    matchText.text = player.Team.ToString().ToUpperInvariant();
                }
                else if (match.CurrentPhase == MatchPhase.WaitingForPlayers
                    || match.CurrentPhase == MatchPhase.Warmup)
                {
                    matchText.text = "LOBBY  " + match.ConnectedPlayerCount + " / "
                        + GameRules.MaxPlayersPerMatch + "   "
                        + Mathf.CeilToInt(match.LobbyCountdown).ToString() + "s";
                }
                else
                {
                    matchText.text = player.Team.ToString().ToUpperInvariant() + "  "
                        + match.BlueRounds + " : " + match.RedRounds + "  R" + match.CurrentRound
                        + "   " + Mathf.CeilToInt(match.PhaseTimeRemaining).ToString() + "s";
                }
            }

            if (objectiveText != null)
            {
                if (match == null)
                {
                    objectiveText.text = player.IsCoreCarrier ? "CORE CARRIER" : "";
                }
                else
                {
                    string site = match.ActiveSiteIndex == 0 ? "A"
                        : match.ActiveSiteIndex == 1 ? "B" : "-";

                    switch (match.ObjectivePhase)
                    {
                        case CoreObjectivePhase.Planting:
                            objectiveText.text = "PLANTING SITE " + site + "  "
                                + match.ObjectiveProgress.ToString("0.0") + " / "
                                + GameRules.PlantDurationSeconds.ToString("0") + "s";
                            break;
                        case CoreObjectivePhase.Active:
                            objectiveText.text = "CORE ACTIVE  SITE " + site + "  "
                                + Mathf.CeilToInt(match.ObjectiveTimeRemaining).ToString() + "s";
                            break;
                        case CoreObjectivePhase.Disarming:
                            objectiveText.text = "DISARMING  " + site + "  "
                                + match.ObjectiveProgress.ToString("0.0") + " / "
                                + GameRules.DisarmDurationSeconds.ToString("0") + "s"
                                + "  CORE " + Mathf.CeilToInt(match.ObjectiveTimeRemaining).ToString() + "s";
                            break;
                        case CoreObjectivePhase.Disarmed:
                            objectiveText.text = "CORE DISARMED";
                            break;
                        case CoreObjectivePhase.Detonated:
                            objectiveText.text = "CORE DETONATED";
                            break;
                        default:
                            if (player.IsCoreCarrier)
                                objectiveText.text = "CARRY CORE  •  MOVE TO SITE A OR B";
                            else if (match.CurrentPhase == MatchPhase.LoadoutPhase)
                                objectiveText.text = "SELECT YOUR FREE WEAPON";
                            else
                                objectiveText.text = match.CurrentPhase.ToString().ToUpperInvariant();
                            break;
                    }
                }
            }

            UpdateMatchOverPanel(match);
        }

        private void CreateMatchOverPanel(RectTransform root)
        {
            matchOverPanel = CreateImage(
                "Match_Complete_Panel",
                root,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(560f, 300f),
                new Color(0.025f, 0.045f, 0.075f, 0.94f));

            matchOverResultText = CreateText(
                "Match_Complete_Result",
                matchOverPanel.transform as RectTransform,
                new Vector2(0.08f, 0.55f),
                new Vector2(0.92f, 0.94f),
                "MATCH COMPLETE",
                34,
                TextAnchor.MiddleCenter);
            matchOverResultText.raycastTarget = false;

            GameObject buttonObject = CreateImage(
                "Next_Match_Button",
                matchOverPanel.transform as RectTransform,
                new Vector2(0.18f, 0.12f),
                new Vector2(0.82f, 0.43f),
                Vector2.zero,
                Vector2.zero,
                new Color(0.12f, 0.48f, 0.43f, 1f));

            nextMatchButton = buttonObject.AddComponent<Button>();
            nextMatchButton.transition = Selectable.Transition.ColorTint;
            nextMatchButton.onClick.AddListener(StartNextMatch);

            nextMatchButtonText = CreateText(
                "Next_Match_Button_Text",
                buttonObject.transform as RectTransform,
                Vector2.zero,
                Vector2.one,
                "FIND NEXT MATCH",
                24,
                TextAnchor.MiddleCenter);
            nextMatchButtonText.raycastTarget = false;
            matchOverPanel.SetActive(false);
        }

        private void UpdateMatchOverPanel(ARStrikeNetworkMatchController match)
        {
            bool isMatchOver = match != null && match.CurrentPhase == MatchPhase.MatchOver;
            if (matchOverPanel == null)
                return;

            matchOverPanel.SetActive(isMatchOver);
            if (!isMatchOver)
                return;

            bool won = player.Team == TeamSide.Blue
                ? match.BlueRounds > match.RedRounds
                : match.RedRounds > match.BlueRounds;

            if (matchOverResultText != null)
            {
                matchOverResultText.text = (won ? "VICTORY" : "DEFEAT")
                    + "\nFINAL SCORE  "
                    + match.BlueRounds + " : " + match.RedRounds;
            }

            if (nextMatchButtonText != null && !nextMatchStarting)
                nextMatchButtonText.text = "FIND NEXT MATCH";
        }

        private void StartNextMatch()
        {
            if (nextMatchStarting)
                return;

            ARStrikeMatchmakingClient matchmaking = FindObjectOfType<ARStrikeMatchmakingClient>();
            if (matchmaking == null)
            {
                if (nextMatchResultTextAvailable())
                    matchOverResultText.text += "\nMATCHMAKING UNAVAILABLE";
                return;
            }

            nextMatchStarting = true;
            if (nextMatchButton != null)
                nextMatchButton.interactable = false;
            if (nextMatchButtonText != null)
                nextMatchButtonText.text = "WAITING FOR QUEUE";

            matchmaking.StartNextMatch((success, message) =>
            {
                if (success)
                    return;

                nextMatchStarting = false;
                if (nextMatchButton != null)
                    nextMatchButton.interactable = true;
                if (nextMatchButtonText != null)
                    nextMatchButtonText.text = "RETRY NEXT MATCH";
                if (matchOverResultText != null)
                    matchOverResultText.text += "\n" + message;
            });
        }

        private bool nextMatchResultTextAvailable()
        {
            return matchOverResultText != null;
        }

        public void HandleAction(NetworkMobileAction action, bool pressed)
        {
            if (player == null)
                return;

            switch (action)
            {
                case NetworkMobileAction.Fire:
                    player.SetFireInput(pressed);
                    break;
                case NetworkMobileAction.Reload:
                    if (pressed)
                        player.RequestReload();
                    break;
                case NetworkMobileAction.Interact:
                    if (pressed)
                        player.RequestInteract();
                    break;
                case NetworkMobileAction.Jump:
                    if (pressed)
                        player.RequestJump();
                    break;
                case NetworkMobileAction.Crouch:
                    player.SetCrouch(pressed);
                    break;
                case NetworkMobileAction.Aim:
                    player.SetAimInput(pressed);
                    break;
                case NetworkMobileAction.Sprint:
                    player.SetSprintInput(pressed);
                    break;
                case NetworkMobileAction.SwapFreeWeapon:
                    if (pressed)
                    {
                        WeaponId next = player.CurrentWeapon == WeaponId.FreeRifleA
                            ? WeaponId.FreeRifleB
                            : WeaponId.FreeRifleA;
                        player.RequestEquipWeapon(next);
                    }
                    break;
            }
        }

        private void CreateMovementStick(RectTransform root)
        {
            GameObject baseObject = CreateImage("Network_Move_Stick", root,
                new Vector2(0.14f, 0.22f), new Vector2(0.14f, 0.22f),
                Vector2.zero, new Vector2(230f, 230f), new Color(0.04f, 0.08f, 0.12f, 0.42f));

            movementStick = baseObject.AddComponent<VirtualJoystick>();
            GameObject knob = CreateImage("Network_Move_Knob", baseObject.transform as RectTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(92f, 92f), new Color(0.30f, 0.82f, 0.78f, 0.75f));
            knob.GetComponent<Image>().raycastTarget = false;
            movementStick.SetKnob(knob.GetComponent<RectTransform>());
        }

        private void CreateAction(
            RectTransform root,
            string label,
            NetworkMobileAction action,
            Vector2 anchor,
            Vector2 size)
        {
            GameObject buttonObject = CreateImage(label + "_Control", root,
                anchor, anchor, Vector2.zero, size, new Color(0.05f, 0.09f, 0.14f, 0.62f));

            buttonObject.AddComponent<ARStrikeNetworkActionButton>().Configure(this, action);
            Text labelText = CreateText(label + "_Text", buttonObject.transform as RectTransform,
                Vector2.zero, Vector2.one, label, action == NetworkMobileAction.Fire ? 27 : 18,
                TextAnchor.MiddleCenter);
            labelText.raycastTarget = false;
        }

        private static void CreateCrosshair(RectTransform root)
        {
            Color color = new Color(0.92f, 1f, 0.96f, 0.9f);
            CreateCrosshairPart("Network_Crosshair_Center", root, Vector2.zero, new Vector2(7f, 7f), color);
            CreateCrosshairPart("Network_Crosshair_Top", root, new Vector2(0f, 14f), new Vector2(3f, 11f), color);
            CreateCrosshairPart("Network_Crosshair_Bottom", root, new Vector2(0f, -14f), new Vector2(3f, 11f), color);
            CreateCrosshairPart("Network_Crosshair_Left", root, new Vector2(-14f, 0f), new Vector2(11f, 3f), color);
            CreateCrosshairPart("Network_Crosshair_Right", root, new Vector2(14f, 0f), new Vector2(11f, 3f), color);
        }

        private static void CreateCrosshairPart(
            string objectName,
            RectTransform root,
            Vector2 position,
            Vector2 size,
            Color color)
        {
            GameObject part = CreateImage(
                objectName, root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                position, size, color);
            Image image = part.GetComponent<Image>();
            image.raycastTarget = false;
        }

        private static GameObject CreateImage(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 position,
            Vector2 size,
            Color color)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image));
            item.transform.SetParent(parent, false);

            RectTransform rect = item.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            Image image = item.GetComponent<Image>();
            image.color = color;
            return item;
        }

        private static Text CreateText(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string value,
            int fontSize,
            TextAnchor alignment)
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
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
    }

    public enum NetworkMobileAction
    {
        Fire = 0,
        Reload = 1,
        Interact = 2,
        Jump = 3,
        Crouch = 4,
        SwapFreeWeapon = 5,
        Aim = 6,
        Sprint = 7
    }

    public sealed class ARStrikeNetworkLookPad : MonoBehaviour, IDragHandler
    {
        private ARStrikeNetworkPlayer owner;

        public void Configure(ARStrikeNetworkPlayer player)
        {
            owner = player;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (owner != null)
                owner.AddLookInput(eventData.delta);
        }
    }

    public sealed class ARStrikeNetworkActionButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private ARStrikeNetworkMobileHud hud;
        private NetworkMobileAction action;
        private bool pressed;
        private int activePointerId = int.MinValue;
        private Image background;
        private Color normalColor;
        private Color pressedColor;

        public void Configure(ARStrikeNetworkMobileHud ownerHud, NetworkMobileAction buttonAction)
        {
            hud = ownerHud;
            action = buttonAction;
            background = GetComponent<Image>();
            if (background != null)
            {
                normalColor = background.color;
                pressedColor = action == NetworkMobileAction.Fire
                    ? new Color(0.72f, 0.16f, 0.14f, 0.90f)
                    : new Color(0.12f, 0.55f, 0.52f, 0.90f);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue)
                return;

            activePointerId = eventData.pointerId;
            pressed = true;
            if (background != null)
                background.color = pressedColor;
            hud?.HandleAction(action, true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
                Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
                Release();
        }

        private void OnDisable()
        {
            Release();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                Release();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                Release();
        }

        private void Release()
        {
            if (!pressed)
                return;

            pressed = false;
            activePointerId = int.MinValue;
            if (background != null)
                background.color = normalColor;
            hud?.HandleAction(action, false);
        }
    }
}
