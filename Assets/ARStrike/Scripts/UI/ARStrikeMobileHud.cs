using ARStrike.Combat;
using ARStrike.Player;
using ARStrike.Weapons;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace ARStrike.UI
{
    /// <summary>Runtime mobile HUD: movement, look, ADS, sprint and combat controls.</summary>
    public sealed class ARStrikeMobileHud : MonoBehaviour
    {
        private FirstPersonPlayerController player;
        private WeaponController weapon;
        private PlayerHealth health;
        private VirtualJoystick joystick;
        private Text healthText;
        private Text ammoText;
        private Text statusText;
        private float nextHudRefresh;
        private RectTransform safeAreaRoot;
        private Rect lastSafeArea;
        private Vector2 lastScreenSize;

        public static ARStrikeMobileHud Create(
            FirstPersonPlayerController playerController,
            WeaponController weaponController,
            PlayerHealth playerHealth)
        {
            EnsureEventSystem();

            GameObject canvasObject = new GameObject(
                "ARSTRIKE_MobileHUD",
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

            ARStrikeMobileHud hud = canvasObject.AddComponent<ARStrikeMobileHud>();
            hud.Configure(playerController, weaponController, playerHealth);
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

        private void Configure(
            FirstPersonPlayerController playerController,
            WeaponController weaponController,
            PlayerHealth playerHealth)
        {
            player = playerController;
            weapon = weaponController;
            health = playerHealth;
        }

        private void Build()
        {
            RectTransform canvasRect = transform as RectTransform;
            GameObject safeAreaObject = new GameObject("Practice_Safe_Area", typeof(RectTransform));
            safeAreaObject.transform.SetParent(canvasRect, false);
            safeAreaRoot = safeAreaObject.GetComponent<RectTransform>();
            ApplySafeArea();

            RectTransform root = safeAreaRoot;

            GameObject lookObject = CreateImage("Look_Area", root, new Vector2(0.35f, 0f),
                new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.002f));
            lookObject.AddComponent<VirtualLookPad>().Configure(player);

            healthText = CreateText("Health", root, new Vector2(0.035f, 0.88f),
                new Vector2(0.28f, 0.98f), "HP 100", 30, TextAnchor.MiddleLeft);
            ammoText = CreateText("Ammo", root, new Vector2(0.72f, 0.88f),
                new Vector2(0.97f, 0.98f), "60 / 120", 30, TextAnchor.MiddleRight);
            statusText = CreateText("Status", root, new Vector2(0.35f, 0.91f),
                new Vector2(0.65f, 0.99f), "AR STRIKE  |  TRAINING", 22, TextAnchor.MiddleCenter);

            CreateCrosshair(root);
            CreateJoystick(root);

            CreateActionButton(root, "AIM", MobileAction.Aim,
                new Vector2(0.70f, 0.58f), new Vector2(112f, 82f));
            CreateActionButton(root, "SPRINT", MobileAction.Sprint,
                new Vector2(0.14f, 0.44f), new Vector2(132f, 82f));
            CreateActionButton(root, "FIRE", MobileAction.Fire,
                new Vector2(0.86f, 0.21f), new Vector2(168f, 168f));
            CreateActionButton(root, "RELOAD", MobileAction.Reload,
                new Vector2(0.70f, 0.16f), new Vector2(126f, 100f));
            CreateActionButton(root, "CROUCH", MobileAction.Crouch,
                new Vector2(0.88f, 0.46f), new Vector2(126f, 90f));
            CreateActionButton(root, "JUMP", MobileAction.Jump,
                new Vector2(0.72f, 0.43f), new Vector2(112f, 90f));
            CreateLobbyButton(root);

            UpdateHud();
        }

        private void Update()
        {
#if !UNITY_EDITOR && !UNITY_STANDALONE
            if (player != null && joystick != null)
                player.SetMoveInput(joystick.Value);
#endif
            if (Time.unscaledTime >= nextHudRefresh)
            {
                nextHudRefresh = Time.unscaledTime + 0.12f;
                ApplySafeArea();
                UpdateHud();
            }
        }

        private void ApplySafeArea()
        {
            if (safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            Rect safe = Screen.safeArea;
            Vector2 screenSize = new Vector2(Screen.width, Screen.height);
            if (safe == lastSafeArea && screenSize == lastScreenSize)
                return;

            lastSafeArea = safe;
            lastScreenSize = screenSize;
            safeAreaRoot.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            safeAreaRoot.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            safeAreaRoot.offsetMin = Vector2.zero;
            safeAreaRoot.offsetMax = Vector2.zero;
        }

        private void UpdateHud()
        {
            if (healthText != null && health != null)
                healthText.text = "HP  " + Mathf.CeilToInt(health.CurrentHealth).ToString();

            if (ammoText != null && weapon != null)
                ammoText.text = weapon.MagazineRounds.ToString() + "  /  " + weapon.ReserveRounds.ToString();

            if (statusText != null && weapon != null)
                statusText.text = "AR STRIKE  |  " + weapon.WeaponName.ToUpperInvariant();
        }

        public void HandleAction(MobileAction action, bool pressed)
        {
            if (player == null || weapon == null)
                return;

            switch (action)
            {
                case MobileAction.Fire:
                    weapon.SetFireInput(pressed);
                    break;
                case MobileAction.Reload:
                    if (pressed)
                        weapon.RequestReload();
                    break;
                case MobileAction.Jump:
                    if (pressed)
                        player.RequestJump();
                    break;
                case MobileAction.Crouch:
                    player.SetCrouch(pressed);
                    break;
                case MobileAction.Aim:
                    player.SetAimInput(pressed);
                    break;
                case MobileAction.Sprint:
                    player.SetSprintInput(pressed);
                    break;
            }
        }

        private void CreateLobbyButton(RectTransform root)
        {
            GameObject buttonObject = CreateImage("Back_To_Lobby_Button", root,
                new Vector2(0.88f, 0.77f), new Vector2(0.88f, 0.77f),
                Vector2.zero, new Vector2(190f, 64f), new Color(0.035f, 0.13f, 0.18f, 0.88f));

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = buttonObject.GetComponent<Image>();
            button.transition = Selectable.Transition.ColorTint;
            button.onClick.AddListener(() => SceneManager.LoadScene("ARStrike_Multiplayer"));

            Text label = CreateText("Back_To_Lobby_Label", buttonObject.transform as RectTransform,
                Vector2.zero, Vector2.one, "BACK TO LOBBY", 18, TextAnchor.MiddleCenter);
            label.raycastTarget = false;
        }

        private void CreateJoystick(RectTransform root)
        {
            GameObject baseObject = CreateImage("Move_Joystick", root,
                new Vector2(0.14f, 0.22f), new Vector2(0.14f, 0.22f),
                Vector2.zero, new Vector2(230f, 230f),
                new Color(0.04f, 0.08f, 0.12f, 0.42f));

            joystick = baseObject.AddComponent<VirtualJoystick>();
            GameObject knob = CreateImage("Joystick_Knob", baseObject.transform as RectTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(92f, 92f),
                new Color(0.30f, 0.82f, 0.78f, 0.75f));
            knob.GetComponent<Image>().raycastTarget = false;
            joystick.SetKnob(knob.GetComponent<RectTransform>());
        }

        private void CreateActionButton(
            RectTransform root,
            string label,
            MobileAction action,
            Vector2 anchor,
            Vector2 size)
        {
            GameObject buttonObject = CreateImage(label + "_Button", root, anchor, anchor,
                Vector2.zero, size, new Color(0.05f, 0.09f, 0.14f, 0.62f));

            MobileActionButton button = buttonObject.AddComponent<MobileActionButton>();
            button.Configure(this, action);

            Text buttonText = CreateText(label + "_Label", buttonObject.transform as RectTransform,
                Vector2.zero, Vector2.one, label, action == MobileAction.Fire ? 28 : 19,
                TextAnchor.MiddleCenter);
            buttonText.raycastTarget = false;
            buttonText.color = Color.white;
        }

        private void CreateCrosshair(RectTransform root)
        {
            Color crosshair = new Color(0.92f, 1f, 0.96f, 0.9f);
            CreateCrosshairPart("Crosshair_Center", root, Vector2.zero, new Vector2(8f, 8f), crosshair);
            CreateCrosshairPart("Crosshair_Top", root, new Vector2(0f, 15f), new Vector2(3f, 12f), crosshair);
            CreateCrosshairPart("Crosshair_Bottom", root, new Vector2(0f, -15f), new Vector2(3f, 12f), crosshair);
            CreateCrosshairPart("Crosshair_Left", root, new Vector2(-15f, 0f), new Vector2(12f, 3f), crosshair);
            CreateCrosshairPart("Crosshair_Right", root, new Vector2(15f, 0f), new Vector2(12f, 3f), crosshair);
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
            string objectName,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPosition,
            Vector2 size,
            Color color)
        {
            GameObject imageObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(parent, false);

            RectTransform rect = imageObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            Image image = imageObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return imageObject;
        }

        private static Text CreateText(
            string objectName,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string initialText,
            int fontSize,
            TextAnchor alignment)
        {
            GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = initialText;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
    }

    public enum MobileAction
    {
        Fire = 0,
        Reload = 1,
        Jump = 2,
        Crouch = 3,
        Aim = 4,
        Sprint = 5
    }
}