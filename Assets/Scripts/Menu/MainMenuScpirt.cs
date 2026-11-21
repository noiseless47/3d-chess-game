using System;
using System.Collections;
using System.Collections.Generic;
using ChessModel;
using Player;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public enum Difficulty
{
    Random = 0,
    Easy = 2,
    Medium = 4,
    Hard = 6
}

public class MainMenuScpirt : MonoBehaviour {
    private const float MenuPageTitleFontSize = 23f;
    private static readonly Color MenuInk = new Color(0.035f, 0.047f, 0.043f, 0.98f);
    private static readonly Color ButtonInk = new Color(0.065f, 0.085f, 0.078f, 1f);
    private static readonly Color ButtonHover = new Color(0.24f, 0.19f, 0.13f, 1f);
    private static readonly Color Ivory = new Color(0.94f, 0.92f, 0.86f, 1f);
    private static readonly Color QuietText = new Color(0.68f, 0.71f, 0.68f, 1f);
    private static readonly Color WoodAccent = new Color(0.56f, 0.39f, 0.23f, 1f);

    private enum TimeControlReturn { ModeSelection, AiDifficulty, OnlineMenu }
    private struct TimeControlOption
    {
        public string category;
        public string clock;
        public float minutes;
        public int incrementSeconds;

        public TimeControlOption(string category, string clock, float minutes, int incrementSeconds)
        {
            this.category = category;
            this.clock = clock;
            this.minutes = minutes;
            this.incrementSeconds = incrementSeconds;
        }
    }

    private GameObject _timeControlPanel;
    private TimeControlReturn _timeControlReturn;
    private TMP_FontAsset _menuFont;
    private static Sprite _roundedButtonSprite;
    private Button _navigationBackButton;

    public GameObject firstMenu;
    public GameObject modeSelection;
    public GameObject colorSelection;
    public GameObject multiplayerColorSelection;
    public GameObject aiDifficulty;
    public GameObject pauseMenu;
    
    public BoardManager boardManager;
    public NetworkMultiplayerManager networkManager;
    public MultiplayerMenuUI multiplayerMenuUI;
    
    [Header("Multiplayer UI Elements")]
    public TMP_Text gameIdDisplayText; // Text field to display game ID on color selection screen
    public GameObject blackColorButton; // Reference to black button to hide for host

    private GameMode _gameMode;
    private Dictionary<ChessColor, Player.Player> _players;
    private ChessColor _playerColor;
    
    // Multiplayer state tracking
    private bool _isMultiplayerHost = false;
    private string _pendingGameId = "";
    private bool _waitingToStartGame = false; // Flag to indicate game is created and waiting for Start Play

    // Testing helpers to control host/join behavior per editor instance (DEPRECATED - use UI instead)
    [SerializeField] private bool joinExistingGameForTesting = false;
    [SerializeField] private string testGameId = ""; // Set this in Editor 2 to the host's Game ID
    [SerializeField] private string testJoinColor = "black"; // "white" or "black"
    
    void Start()
    {
        BuildTimeControlPanel();
        StyleMenuButtons();
        firstMenu.SetActive(true);
        modeSelection.SetActive(false);
        colorSelection.SetActive(false);
        if (multiplayerColorSelection != null)
        {
            multiplayerColorSelection.SetActive(false);
        }
        aiDifficulty.SetActive(false);
        pauseMenu.SetActive(false);

        _players = new Dictionary<ChessColor, Player.Player>
        {
            [ChessColor.Black] = null,
            [ChessColor.White] = null
        };

        _playerColor = ChessColor.White;
    }

    private void Update()
    {
        UpdateNavigationBackVisibility();
        if (_timeControlPanel != null && _timeControlPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            BackFromTimeControl();
            return;
        }

        if (boardManager.playing && Input.GetKeyDown(KeyCode.Escape))
        {
            boardManager.playing = false;
            boardManager.SetMatchHUDVisible(false);
            pauseMenu.SetActive(true);
        }
        else if (pauseMenu.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            boardManager.playing = true;
            boardManager.SetMatchHUDVisible(true);
            pauseMenu.SetActive(false);
        }
    }

    public void Resume()
    {
        boardManager.playing = true;
        boardManager.SetMatchHUDVisible(true);
        pauseMenu.SetActive(false);
    }

    public void RestartGame()
    {
        boardManager.RestartGame();
        pauseMenu.SetActive(false);
    }

    private IEnumerator TravelToMenu()
    {
        yield return new WaitForSeconds(2f);
        boardManager.RestartGame();
        boardManager.playing = false;
        boardManager.HideMatchHUD();
        boardManager.onlineMultiplayer = false;
        firstMenu.SetActive(true);
        _players = new Dictionary<ChessColor, Player.Player>
        {
            [ChessColor.Black] = null,
            [ChessColor.White] = null
        };

        _playerColor = ChessColor.White;
    }
    public void BackToMenu()
    {
        pauseMenu.SetActive(false);
        boardManager.playing = false;
        boardManager.SetMatchHUDVisible(false);
        boardManager.menuCam.SetActive(true);
        boardManager.GetComponent<AudioSource>().Stop();
        GetComponent<AudioSource>().Play();
        boardManager.whiteCam.SetActive(true);
        StartCoroutine(TravelToMenu());
    }

    public void SelectColorWhite()
    {
        // If waiting to start multiplayer game, just start it
        if (_waitingToStartGame)
        {
            Debug.Log("[Multiplayer] Starting game as White...");
            _waitingToStartGame = false;
            StartGame();
            return;
        }

        // White button should select White
        SelectColor(ChessColor.White);
    }
    
    public void SelectColorBlack()
    {
        // Black button should select Black
        SelectColor(ChessColor.Black);
    }

    private void SelectColor(ChessColor color)
    {
        _playerColor = color;
        if (_gameMode == GameMode.OnlineMultiplayer)
        {
            if (multiplayerColorSelection != null)
            {
                multiplayerColorSelection.SetActive(false);
            }
        }
        else
        {
            if (colorSelection != null)
            {
                colorSelection.SetActive(false);
            }
        }
        
        if (_gameMode == GameMode.OnlineMultiplayer)
        {
            string colorString = _playerColor == ChessColor.White ? "white" : "black";
            
            // Join flow - join the game with selected color
            if (!_isMultiplayerHost && !string.IsNullOrEmpty(_pendingGameId))
            {
                JoinOnlineGame(_pendingGameId, colorString);
            }
            // Note: Host flow is handled by CreateOnlineGameAndDisplayId now
        }
        else
        {
            ShowAiDifficulty();
        }
    }

    private void ShowColorSelection()
    {
        if (_gameMode == GameMode.Pvai)
        {
            colorSelection.SetActive(true);
        }
        else if (_gameMode == GameMode.Pvp)
        {
            ShowTimeControlMenu(TimeControlReturn.ModeSelection);
        }
        else
        {
            ShowAiDifficulty();
            _playerColor = ChessColor.White;
        }
    }

    private void StartGame()
    {
        firstMenu.SetActive(false);
        modeSelection.SetActive(false);
        colorSelection.SetActive(false);
        if (multiplayerColorSelection != null)
        {
            multiplayerColorSelection.SetActive(false);
        }
        aiDifficulty.SetActive(false);
        
        GetComponent<AudioSource>().Stop();
        boardManager.InitialisePlay(_players);
    }

    private void ShowAiDifficulty()
    {
        if (_gameMode == GameMode.Pvai || _gameMode == GameMode.Aivai)
        {
            aiDifficulty.SetActive(true);
        }
        else
        {
            ShowTimeControlMenu(TimeControlReturn.ModeSelection);
        }
    }

    private void BuildTimeControlPanel()
    {
        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("Time control menu needs a scene Canvas.", this);
            return;
        }

        _menuFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Oswald Bold SDF");
        if (_menuFont == null)
        {
            TMP_Text existingText = canvas.GetComponentInChildren<TMP_Text>(true);
            _menuFont = existingText != null ? existingText.font : TMP_Settings.defaultFontAsset;
        }

        _timeControlPanel = new GameObject("Time Control Menu", typeof(RectTransform));
        _timeControlPanel.transform.SetParent(canvas.transform, false);
        RectTransform root = _timeControlPanel.GetComponent<RectTransform>();
        Stretch(root);
        var titleBoxObject = new GameObject("Time Control Title Background", typeof(RectTransform), typeof(Image));
        titleBoxObject.transform.SetParent(root, false);
        RectTransform titleBoxRect = titleBoxObject.GetComponent<RectTransform>();
        titleBoxRect.anchorMin = new Vector2(0.29f, 0.77f);
        titleBoxRect.anchorMax = new Vector2(0.71f, 0.96f);
        titleBoxRect.offsetMin = Vector2.zero;
        titleBoxRect.offsetMax = Vector2.zero;
        Image titleBoxImage = titleBoxObject.GetComponent<Image>();
        titleBoxImage.sprite = RoundedButtonSprite;
        titleBoxImage.type = Image.Type.Sliced;
        titleBoxImage.color = new Color(0.055f, 0.075f, 0.068f, 0.96f);
        titleBoxImage.raycastTarget = false;
        CreateMenuText("Time Control Heading", titleBoxRect,
            "TIME CONTROL\nCHOOSE THE CLOCK FOR THIS MATCH", Vector2.zero,
            Vector2.one, MenuPageTitleFontSize, Ivory, FontStyles.Bold, TextAlignmentOptions.Center,
            new Vector2(12f, 5f), new Vector2(-12f, -5f));

        var gridObject = new GameObject("Time Controls", typeof(RectTransform), typeof(GridLayoutGroup));
        gridObject.transform.SetParent(root, false);
        RectTransform gridRect = gridObject.GetComponent<RectTransform>();
        gridRect.anchorMin = new Vector2(0.08f, 0.25f);
        gridRect.anchorMax = new Vector2(0.92f, 0.70f);
        gridRect.offsetMin = Vector2.zero;
        gridRect.offsetMax = Vector2.zero;
        GridLayoutGroup grid = gridObject.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(150f, 46f);
        grid.spacing = new Vector2(12f, 12f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperCenter;

        TimeControlOption[] options =
        {
            new TimeControlOption("BULLET - CASUAL", "1 + 0", 1f, 0),
            new TimeControlOption("BULLET - CASUAL", "2 + 1", 2f, 1),
            new TimeControlOption("BLITZ", "3 + 0", 3f, 0),
            new TimeControlOption("BLITZ", "5 + 3", 5f, 3),
            new TimeControlOption("RAPID", "15 + 0", 15f, 0),
            new TimeControlOption("RAPID", "15 + 10", 15f, 10),
            new TimeControlOption("RAPID", "30 + 20", 30f, 20),
            new TimeControlOption("CLASSICAL", "60 + 0", 60f, 0)
        };
        foreach (TimeControlOption option in options)
            CreateTimeControlButton(gridObject.transform, option);

        _timeControlPanel.SetActive(false);
        BuildNavigationBackButton(canvas.transform);
    }

    private void CreateTimeControlButton(Transform parent, TimeControlOption option)
    {
        Button button = CreateMenuButton(parent, option.clock, Vector2.zero, Vector2.zero,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 46f), true);
        button.onClick.AddListener(() => SelectTimeControl(option));

        RectTransform rect = button.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(150f, 46f);
        string category = option.category.Replace(" - ", " ");
        CreateMenuText("Clock Label", button.transform, $"{category}  {option.clock}",
            Vector2.zero, Vector2.one, 13f, Ivory, FontStyles.Bold,
            TextAlignmentOptions.Center, new Vector2(6f, 3f), new Vector2(-6f, -3f));
    }

    private Button CreateMenuButton(Transform parent, string accessibleName, Vector2 anchorMin,
        Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size, bool timeCard)
    {
        var buttonObject = new GameObject(accessibleName + " Button", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = buttonObject.GetComponent<Image>();
        image.color = Color.white;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = timeCard ? ButtonInk : new Color(0f, 0f, 0f, 0f);
        colors.highlightedColor = timeCard ? ButtonHover : new Color(0.75f, 0.68f, 0.53f, 1f);
        colors.pressedColor = new Color(0.34f, 0.26f, 0.18f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.32f, 0.33f, 0.31f, 0.6f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
        ApplyButtonSurface(button, timeCard);
        return button;
    }

    private void CreateMenuText(string objectName, Transform parent, string value, Vector2 anchorMin,
        Vector2 anchorMax, float fontSize, Color color, FontStyles style, TextAlignmentOptions alignment,
        Vector2? offsetMin = null, Vector2? offsetMax = null)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin ?? Vector2.zero;
        rect.offsetMax = offsetMax ?? Vector2.zero;
        TMP_Text text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = _menuFont;
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Truncate;
        text.raycastTarget = false;
    }

    private void ShowTimeControlMenu(TimeControlReturn returnTo)
    {
        if (_timeControlPanel == null)
            return;
        _timeControlReturn = returnTo;
        firstMenu.SetActive(false);
        modeSelection.SetActive(false);
        colorSelection.SetActive(false);
        if (multiplayerColorSelection != null)
            multiplayerColorSelection.SetActive(false);
        aiDifficulty.SetActive(false);
        _timeControlPanel.SetActive(true);
        _timeControlPanel.transform.SetAsLastSibling();
    }

    private void SelectTimeControl(TimeControlOption option)
    {
        boardManager.SetTimeControl(option.minutes, option.incrementSeconds);
        _timeControlPanel.SetActive(false);
        if (_gameMode == GameMode.OnlineMultiplayer)
            ShowColorSelectionForMultiplayer(true);
        else
            StartGame();
    }

    private void BackFromTimeControl()
    {
        _timeControlPanel.SetActive(false);
        switch (_timeControlReturn)
        {
            case TimeControlReturn.AiDifficulty:
                aiDifficulty.SetActive(true);
                break;
            case TimeControlReturn.OnlineMenu:
                if (multiplayerMenuUI != null)
                    multiplayerMenuUI.ShowMultiplayerMenu();
                else
                    modeSelection.SetActive(true);
                break;
            default:
                modeSelection.SetActive(true);
                break;
        }
    }

    private void BuildNavigationBackButton(Transform canvasTransform)
    {
        Button back = CreateMenuButton(canvasTransform, "Menu Back", Vector2.zero, Vector2.zero,
            Vector2.zero, new Vector2(34f, 24f), new Vector2(138f, 44f), true);
        RectTransform rect = back.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(34f, 24f);
        rect.sizeDelta = new Vector2(138f, 44f);
        CreateMenuText("Menu Back Label", back.transform, "BACK", Vector2.zero, Vector2.one,
            13f, Ivory, FontStyles.Bold, TextAlignmentOptions.Center);
        back.onClick.AddListener(BackOneMenuStep);
        _navigationBackButton = back;
        back.gameObject.SetActive(false);
    }

    private void UpdateNavigationBackVisibility()
    {
        if (_navigationBackButton == null)
            return;

        bool visible = !boardManager.playing &&
            (_timeControlPanel.activeInHierarchy || modeSelection.activeInHierarchy || colorSelection.activeInHierarchy ||
             multiplayerColorSelection != null && multiplayerColorSelection.activeInHierarchy ||
             aiDifficulty.activeInHierarchy || multiplayerMenuUI != null &&
             multiplayerMenuUI.gameObject.activeInHierarchy);
        if (_navigationBackButton.gameObject.activeSelf != visible)
            _navigationBackButton.gameObject.SetActive(visible);
    }

    private void BackOneMenuStep()
    {
        if (_timeControlPanel.activeInHierarchy)
        {
            BackFromTimeControl();
            return;
        }
        if (multiplayerColorSelection != null && multiplayerColorSelection.activeInHierarchy)
        {
            BackFromMultiplayerColorSelection();
            return;
        }
        if (aiDifficulty.activeInHierarchy)
        {
            BackFromAiDifficulty();
            return;
        }
        if (colorSelection.activeInHierarchy)
        {
            colorSelection.SetActive(false);
            modeSelection.SetActive(true);
            return;
        }
        if (multiplayerMenuUI != null && multiplayerMenuUI.gameObject.activeInHierarchy)
        {
            ReturnToModeSelection();
            return;
        }
        if (modeSelection.activeInHierarchy)
        {
            modeSelection.SetActive(false);
            firstMenu.SetActive(true);
        }
    }

    private void BackFromAiDifficulty()
    {
        aiDifficulty.SetActive(false);
        if (_gameMode == GameMode.Pvai)
            colorSelection.SetActive(true);
        else
            modeSelection.SetActive(true);
    }

    private void BackFromMultiplayerColorSelection()
    {
        if (_isMultiplayerHost && networkManager != null && networkManager.IsConnected())
            networkManager.DisconnectFromGame();
        if (gameIdDisplayText != null)
            gameIdDisplayText.gameObject.SetActive(false);
        _waitingToStartGame = false;
        _pendingGameId = string.Empty;
        _isMultiplayerHost = false;
        boardManager.onlineMultiplayer = false;
        multiplayerColorSelection.SetActive(false);
        if (multiplayerMenuUI != null)
            multiplayerMenuUI.ShowMultiplayerMenu();
        else
            modeSelection.SetActive(true);
    }

    private void StyleMenuButtons()
    {
        var menuRoots = new List<GameObject> { firstMenu, modeSelection, colorSelection,
            multiplayerColorSelection, aiDifficulty };
        if (multiplayerMenuUI != null)
            menuRoots.Add(multiplayerMenuUI.gameObject);

        var visited = new HashSet<Button>();
        foreach (GameObject root in menuRoots)
        {
            if (root == null)
                continue;

            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                string objectName = image.gameObject.name;
                if (objectName.IndexOf("TitleBackground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objectName.IndexOf("GameSelectionTitle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    image.color = new Color(0.055f, 0.075f, 0.068f, 0.96f);
                    image.sprite = RoundedButtonSprite;
                    image.type = Image.Type.Sliced;
                }
            }

            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.gameObject.name.IndexOf("Back", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    button.gameObject.SetActive(false);
                    continue;
                }
                if (!visited.Add(button))
                    continue;
                ApplyButtonSurface(button, true);
                UnityEngine.UI.Text legacyLabel = button.GetComponentInChildren<UnityEngine.UI.Text>(true);
                TMP_Text tmpLabel = button.GetComponentInChildren<TMP_Text>(true);
                if (legacyLabel != null && !string.IsNullOrWhiteSpace(legacyLabel.text) &&
                    (tmpLabel == null || string.IsNullOrWhiteSpace(tmpLabel.text)))
                {
                    tmpLabel = CreateButtonTmpLabel(legacyLabel);
                    // Keep the source intact until its TMP replacement exists and is fully configured.
                    legacyLabel.enabled = false;
                }
                if (tmpLabel != null)
                    StyleTmpLabel(tmpLabel);
            }

            foreach (UnityEngine.UI.Text legacyText in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (legacyText == null || legacyText.GetComponentInParent<InputField>(true) != null)
                    continue;
                if (legacyText.GetComponentInParent<Button>(true) != null ||
                    string.IsNullOrWhiteSpace(legacyText.text))
                    continue;

                TMP_Text replacement = CreateMenuTmpReplacement(legacyText);
                if (replacement != null)
                    legacyText.enabled = false;
            }

            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label != null)
                    StyleTmpLabel(label, IsLargePageTitle(label) ? MenuPageTitleFontSize : 13f);
            }
        }
    }

    private TMP_Text CreateButtonTmpLabel(UnityEngine.UI.Text source)
    {
        TMP_Text replacement = CreateMenuTmpReplacement(source, "Styled Button Label");
        if (replacement == null)
            return null;
        StyleTmpLabel(replacement);
        return replacement;
    }

    private TMP_Text CreateMenuTmpReplacement(UnityEngine.UI.Text source, string objectName = "TMP Replacement")
    {
        if (source == null)
            return null;
        var labelObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(source.transform.parent, false);
        labelObject.layer = source.gameObject.layer;
        RectTransform rect = labelObject.GetComponent<RectTransform>();
        RectTransform sourceRect = source.rectTransform;
        rect.anchorMin = sourceRect.anchorMin;
        rect.anchorMax = sourceRect.anchorMax;
        rect.pivot = sourceRect.pivot;
        rect.anchoredPosition = sourceRect.anchoredPosition;
        rect.sizeDelta = sourceRect.sizeDelta;
        rect.offsetMin = sourceRect.offsetMin;
        rect.offsetMax = sourceRect.offsetMax;

        TMP_Text label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = _menuFont != null ? _menuFont : TMP_Settings.defaultFontAsset;
        label.text = source.text;
        label.fontSize = 13f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Ivory;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        label.raycastTarget = false;
        return label;
    }

    private static bool IsLargePageTitle(TMP_Text label)
    {
        string value = label.text != null ? label.text.Trim() : string.Empty;
        return string.Equals(value, "SELECT GAME MODE", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(value, "FANTASY CHESS", StringComparison.OrdinalIgnoreCase);
    }

    private void StyleTmpLabel(TMP_Text label, float fontSize = 13f)
    {
        if (label == null)
            return;
        if (_menuFont != null)
            label.font = _menuFont;
        label.color = Ivory;
        label.fontStyle = FontStyles.Bold;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.characterSpacing = 0f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        label.raycastTarget = false;
    }

    private static TextAlignmentOptions ConvertAlignment(TextAnchor alignment)
    {
        switch (alignment)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return TextAlignmentOptions.Center;
        }
    }

    private static void ApplyButtonSurface(Button button, bool filled)
    {
        Image image = button.targetGraphic as Image;
        if (image == null)
            image = button.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = RoundedButtonSprite;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            image.raycastTarget = true;
            button.targetGraphic = image;
        }

        ColorBlock colors = button.colors;
        colors.normalColor = filled ? ButtonInk : new Color(0f, 0f, 0f, 0f);
        colors.highlightedColor = filled ? ButtonHover : new Color(0.78f, 0.68f, 0.53f, 1f);
        colors.pressedColor = new Color(0.40f, 0.29f, 0.19f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.25f, 0.28f, 0.26f, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.12f;
        button.colors = colors;
        button.transition = Selectable.Transition.ColorTint;

        if (image != null)
        {
            Outline outline = button.GetComponent<Outline>();
            if (outline == null)
                outline = button.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(WoodAccent.r, WoodAccent.g, WoodAccent.b, 0.58f);
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;

            Shadow shadow = button.GetComponent<Shadow>();
            if (shadow == null)
                shadow = button.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -3f);
            shadow.useGraphicAlpha = true;
        }
    }

    private static Sprite RoundedButtonSprite
    {
        get
        {
            if (_roundedButtonSprite != null)
                return _roundedButtonSprite;

            const int size = 64;
            const float radius = 11f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Menu Rounded Button",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - x, 0f, x - (size - 1 - radius));
                float dy = Mathf.Max(radius - y, 0f, y - (size - 1 - radius));
                bool inside = dx * dx + dy * dy <= radius * radius || dx == 0f || dy == 0f;
                pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _roundedButtonSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect,
                new Vector4(16f, 16f, 16f, 16f));
            _roundedButtonSprite.name = "Menu Rounded Button Sprite";
            return _roundedButtonSprite;
        }
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Center(RectTransform rect, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
    }

    public void SelectDifficultyRandom()
    {
        AssignDifficulty(Difficulty.Random);
    }
    
    public void SelectDifficultyEasy()
    {
        AssignDifficulty(Difficulty.Easy);
    }
    
    public void SelectDifficultyMedium()
    {
        AssignDifficulty(Difficulty.Medium);
    }
    
    public void SelectDifficultyHard()
    {
        AssignDifficulty(Difficulty.Hard);
    }

    private void AssignDifficulty(Difficulty difficulty)
    {
        if (_gameMode == GameMode.Aivai)
        {
            _players[ChessColor.White] = CreatePlayer(ChessColor.White, difficulty);
            _players[ChessColor.Black] = CreatePlayer(ChessColor.Black, difficulty);
            aiDifficulty.SetActive(false);
            ShowTimeControlMenu(TimeControlReturn.AiDifficulty);
            return;
        }

        var aiColor = _playerColor.Reverse();
        _players[aiColor] = CreatePlayer(aiColor, difficulty);
        _players[_playerColor] = null;

        aiDifficulty.SetActive(false);
        ShowTimeControlMenu(TimeControlReturn.AiDifficulty);
    }

    private static Player.Player CreatePlayer(ChessColor color, Difficulty difficulty)
    {
        return difficulty == Difficulty.Random
            ? (Player.Player)new RandomPlayer(color)
            : new MinmaxPlayer(color, (int)difficulty);
    }
    

    private void SelectGameMode(GameMode gameMode)
    {
        modeSelection.SetActive(false);
        _gameMode = gameMode;
        ShowColorSelection();
    }

    public void SelectPvpGameMode()
    {
        SelectGameMode(GameMode.Pvp);
    }

    public void SelectPvAiGameMode()
    {
        SelectGameMode(GameMode.Pvai);
    }

    public void SelectAivaiGameMode()
    {
        SelectGameMode(GameMode.Aivai);
    }

    public void SelectOnlineMultiplayerMode()
    {
        // Check if using legacy testing mode (DEPRECATED)
        if (joinExistingGameForTesting && !string.IsNullOrEmpty(testGameId))
        {
            string joinColor = string.IsNullOrEmpty(testJoinColor) ? "white" : testJoinColor.ToLowerInvariant();
            if (joinColor != "white" && joinColor != "black")
            {
                joinColor = "white";
            }
            Debug.Log($"[Online] DEPRECATED: Join override enabled. Joining game {testGameId} as {joinColor}.");
            JoinOnlineGame(testGameId, joinColor);
            return;
        }

        // Show the new multiplayer menu UI
        _gameMode = GameMode.OnlineMultiplayer;
        modeSelection.SetActive(false);
        
        if (multiplayerMenuUI != null)
        {
            multiplayerMenuUI.ShowMultiplayerMenu();
        }
        else
        {
            Debug.LogError("MultiplayerMenuUI not assigned! Using fallback host flow.");
            // Fallback to old behavior
            colorSelection.SetActive(true);
            _isMultiplayerHost = true;
        }
    }

    public void ToMainMenuFromModeSelection()
    {
        firstMenu.SetActive(true);
        modeSelection.SetActive(false);
    }

    public void ToGameModeSelectionFromMainMenu()
    {
        firstMenu.SetActive(false);
        modeSelection.SetActive(true);
    }

    public void BeginOnlineHostTimeSelection()
    {
        _gameMode = GameMode.OnlineMultiplayer;
        ShowTimeControlMenu(TimeControlReturn.OnlineMenu);
    }
    
    /// <summary>
    /// Called by MultiplayerMenuUI to show color selection for host or join
    /// </summary>
    public void ShowColorSelectionForMultiplayer(bool isHost, string gameId = "")
    {
        _isMultiplayerHost = isHost;
        _pendingGameId = gameId;
        _gameMode = GameMode.OnlineMultiplayer;
        
        if (colorSelection != null)
        {
            colorSelection.SetActive(false);
        }
        if (multiplayerColorSelection != null)
        {
            multiplayerColorSelection.SetActive(true);
        }
        
        if (isHost)
        {
            // Host flow: Create game immediately and display ID
            Debug.Log("[Multiplayer] Host - Creating game as White...");
            
            // Hide black button for host
            if (blackColorButton != null)
            {
                blackColorButton.SetActive(false);
            }
            
            // Hide game ID initially, will show after creation
            if (gameIdDisplayText != null)
            {
                gameIdDisplayText.gameObject.SetActive(false);
            }
            
            // Create the game as white
            CreateOnlineGameAndDisplayId("white");
        }
        else
        {
            // Join flow: Show both buttons, hide game ID
            Debug.Log($"[Multiplayer] Join - Select your color to join game {gameId}");
            
            if (blackColorButton != null)
            {
                blackColorButton.SetActive(true);
            }
            
            if (gameIdDisplayText != null)
            {
                gameIdDisplayText.gameObject.SetActive(false);
            }
        }
    }
    
    /// <summary>
    /// Called by MultiplayerMenuUI back button
    /// </summary>
    public void ReturnToModeSelection()
    {
        firstMenu.SetActive(false);
        if (multiplayerMenuUI != null && multiplayerMenuUI.gameObject.activeSelf)
            multiplayerMenuUI.gameObject.SetActive(false);
        modeSelection.SetActive(true);
        colorSelection.SetActive(false);
        if (multiplayerColorSelection != null)
            multiplayerColorSelection.SetActive(false);
        aiDifficulty.SetActive(false);
        _isMultiplayerHost = false;
        _pendingGameId = "";
    }
    
    public void Exit()
    {
        Application.Quit();
    }

    // ========== ONLINE MULTIPLAYER METHODS ==========
    
    /// <summary>
    /// Create game and display ID on screen, wait for user to click Start Play
    /// </summary>
    private void CreateOnlineGameAndDisplayId(string color)
    {
        if (networkManager == null)
        {
            Debug.LogError("NetworkMultiplayerManager not assigned in Inspector!");
            return;
        }
        
        // Create game
        networkManager.CreateOnlineGame(color, boardManager.StartingClockMinutes,
            boardManager.StartingClockIncrementSeconds);
        
        // Display the game ID and wait for user to click Start Play
        StartCoroutine(DisplayGameIdAfterCreation());
    }
    
    private IEnumerator DisplayGameIdAfterCreation()
    {
        // Wait for game ID to be set by NetworkMultiplayerManager
        string gameId = null;
        float timeout = 5f;
        float elapsed = 0f;
        
        while (string.IsNullOrEmpty(gameId) && elapsed < timeout)
        {
            yield return new WaitForSeconds(0.1f);
            elapsed += 0.1f;
            gameId = networkManager.GetGameId();
        }
        
        if (string.IsNullOrEmpty(gameId))
        {
            Debug.LogError("Failed to get game ID after timeout!");
            yield break;
        }
        
        Debug.Log("═══════════════════════════════════════════════");
        Debug.Log($"🎮 GAME CREATED! Share this ID with your opponent:");
        Debug.Log($"📋 Game ID: {gameId}");
        Debug.Log("═══════════════════════════════════════════════");
        
        // Display game ID on screen
        if (gameIdDisplayText != null)
        {
            gameIdDisplayText.text = $"Game ID: {gameId}\n";
            gameIdDisplayText.gameObject.SetActive(true);
        }
        
        // Set flag so Start Play button will work
        _waitingToStartGame = true;
    }
    
    public void JoinOnlineGame(string gameId, string color)
    {
        if (networkManager == null)
        {
            Debug.LogError("NetworkMultiplayerManager not assigned in Inspector!");
            return;
        }
        
        networkManager.JoinOnlineGame(gameId, color);
        Debug.Log($"Joining game {gameId} as {color}");
        
        StartGame();
    }
    
    /// <summary>
    /// Join game directly without color selection - auto-picks available color
    /// </summary>
    public void JoinGameDirectly(string gameId)
    {
        if (networkManager == null)
        {
            Debug.LogError("NetworkMultiplayerManager not assigned in Inspector!");
            return;
        }
        
        _gameMode = GameMode.OnlineMultiplayer;
        _isMultiplayerHost = false;
        
        // Query server to determine available color and join
        StartCoroutine(JoinGameWithAutoColor(gameId));
    }
    
    private IEnumerator JoinGameWithAutoColor(string gameId)
    {
        Debug.Log($"🔗 Joining game {gameId} as Black (default joining color)");
        
        // Simply join as black - no server query needed
        networkManager.JoinOnlineGame(gameId, "black");
        
        // Wait a moment for connection
        yield return new WaitForSeconds(0.5f);
        
        Debug.Log($"✅ Joined game {gameId}");
        StartGame();
    }

    public enum GameMode {
        Pvp,
        Pvai,
        Aivai,
        OnlineMultiplayer
    }

    // Dedicated join action to wire to a button for Editor 2
    public void JoinOnlineNow()
    {
        if (!joinExistingGameForTesting || string.IsNullOrEmpty(testGameId))
        {
            Debug.LogError("[Online] JoinOnlineNow called but test join settings are not configured.");
            return;
        }
        var joinColor = string.IsNullOrEmpty(testJoinColor) ? "white" : testJoinColor.ToLowerInvariant();
        if (joinColor != "white" && joinColor != "black")
        {
            joinColor = "white";
        }
        Debug.Log($"[Online] Forcing join via button. Joining game {testGameId} as {joinColor}.");
        JoinOnlineGame(testGameId, joinColor);
    }
}
