using System;
using System.Collections.Generic;
using ChessModel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Compact match information built into the scene's existing UI canvas.</summary>
public sealed class GameHUD : MonoBehaviour
{
    private static readonly Color FrameBlack = new Color(0.025f, 0.032f, 0.03f, 1f);
    private static readonly Color WarmWhite = new Color(0.94f, 0.92f, 0.86f, 1f);
    private static readonly Color MutedText = new Color(0.68f, 0.72f, 0.69f, 1f);
    private static readonly Color SettingsSurface = new Color(0.055f, 0.071f, 0.065f, 0.98f);
    private static readonly Color SettingsButton = new Color(0.12f, 0.15f, 0.135f, 1f);

    public event Action<ChessColor> OnFlagFall;
    public event Action OnBoardViewToggleRequested;
    public event Action OnQuitToMainMenuRequested;

    private RectTransform _root;
    private TMP_Text _whiteClock;
    private TMP_Text _blackClock;
    private TMP_Text _whiteLabel;
    private TMP_Text _blackLabel;
    private TMP_Text _turnText;
    private TMP_Text _timeControlText;
    private RectTransform _whiteCaptureGrid;
    private RectTransform _blackCaptureGrid;
    private readonly List<Image> _whiteCaptureIcons = new List<Image>();
    private readonly List<Image> _blackCaptureIcons = new List<Image>();
    private ChessBoard _board;
    private Camera _gameCamera;
    private Rect _originalCameraRect;
    private static readonly Rect MatchCameraRect = new Rect(0.10f, 0.055f, 0.80f, 0.84f);
    private float _whiteSeconds;
    private float _blackSeconds;
    private float _incrementSeconds;
    private float _refreshIn;
    private ChessColor _clockColor = ChessColor.White;
    private bool _matchStarted;
    private bool _finished;
    private bool _serverClock;
    private bool _flagged;
    private string _resultText;
    private string _timeControlLabel;
    private GameObject _settingsOverlay;
    private Button _settingsGearButton;
    private Button _quitToMenuButton;
    private TMP_Text _quitToMenuLabel;
    private static Sprite _gearSprite;
    private static Sprite _circleSprite;
    private static Sprite _settingsRoundedSprite;

    private void Awake()
    {
        BuildOverlay();
    }

    public void Initialize(ChessBoard board, float minutesPerSide)
    {
        _board = board;
        _whiteSeconds = _blackSeconds = Mathf.Max(1f, minutesPerSide * 60f);
        RefreshLabels();
    }

    public void BeginMatch(float minutesPerSide, bool useServerClock = false, float incrementSeconds = 0f)
    {
        _whiteSeconds = _blackSeconds = Mathf.Max(1f, minutesPerSide * 60f);
        _incrementSeconds = Mathf.Max(0f, incrementSeconds);
        SetTimeControlLabel(minutesPerSide * 60f, incrementSeconds);
        _clockColor = ChessColor.White;
        _serverClock = useServerClock;
        _matchStarted = true;
        _finished = false;
        _flagged = false;
        _resultText = null;
        _refreshIn = 0f;
        CloseSettings();
        ClearCapturedPieces();
        if (_quitToMenuButton != null)
            _quitToMenuButton.gameObject.SetActive(false);
        SetFramedLayout(true);
        _root.transform.SetAsLastSibling();
        _root.gameObject.SetActive(true);
        RefreshLabels();
    }

    public void SetServerTimeControl(float clockSeconds, float incrementSeconds)
    {
        SetTimeControlLabel(clockSeconds, incrementSeconds);
    }

    private void SetTimeControlLabel(float baseSeconds, float incrementSeconds)
    {
        float effectiveSeconds = baseSeconds + incrementSeconds * 60f;
        string category = effectiveSeconds < 180f ? "BULLET - CASUAL" :
            effectiveSeconds < 900f ? "BLITZ" : effectiveSeconds < 3600f ? "RAPID" : "CLASSICAL";
        _timeControlLabel = $"{Mathf.RoundToInt(baseSeconds / 60f)} + {Mathf.RoundToInt(incrementSeconds)}  |  {category}";
        if (_timeControlText != null)
            _timeControlText.text = _timeControlLabel;
    }

    public void AddIncrement(ChessColor mover)
    {
        if (!_matchStarted || _finished || _serverClock || _incrementSeconds <= 0f)
            return;
        if (mover == ChessColor.White)
            _whiteSeconds += _incrementSeconds;
        else if (mover == ChessColor.Black)
            _blackSeconds += _incrementSeconds;
        RefreshLabels();
    }

    public void UseServerClock()
    {
        _serverClock = true;
    }

    public void SetServerClock(float whiteSeconds, float blackSeconds)
    {
        _serverClock = true;
        _whiteSeconds = Mathf.Max(0f, whiteSeconds);
        _blackSeconds = Mathf.Max(0f, blackSeconds);
        RefreshLabels();
    }

    public void Tick(float deltaTime, bool clockRunning, ChessColor sideToMove)
    {
        if (!_matchStarted || _finished || _board == null)
            return;

        _clockColor = sideToMove;
        if (!_serverClock && clockRunning && !_flagged)
        {
            if (_clockColor == ChessColor.White)
                _whiteSeconds = Mathf.Max(0f, _whiteSeconds - deltaTime);
            else
                _blackSeconds = Mathf.Max(0f, _blackSeconds - deltaTime);

            float activeTime = _clockColor == ChessColor.White ? _whiteSeconds : _blackSeconds;
            if (activeTime <= 0f)
            {
                _flagged = true;
                _resultText = $"{_clockColor.ToString().ToUpperInvariant()} FLAGGED";
                OnFlagFall?.Invoke(_clockColor);
            }
        }

        _refreshIn -= deltaTime;
        if (_refreshIn <= 0f)
        {
            _refreshIn = 0.1f;
            RefreshLabels();
        }
    }

    public void Finish(string result)
    {
        _finished = true;
        _resultText = result;
        if (_quitToMenuButton != null)
            _quitToMenuButton.gameObject.SetActive(true);
        RefreshLabels();
    }

    public void Hide()
    {
        _matchStarted = false;
        CloseSettings();
        if (_quitToMenuButton != null)
            _quitToMenuButton.gameObject.SetActive(false);
        SetFramedLayout(false);
        if (_root != null)
            _root.gameObject.SetActive(false);
    }

    public void SetVisible(bool visible)
    {
        if (_root != null && _matchStarted)
        {
            if (!visible)
                CloseSettings();
            _root.gameObject.SetActive(visible);
        }
    }

    private void ToggleSettings()
    {
        if (_settingsOverlay != null)
            _settingsOverlay.SetActive(!_settingsOverlay.activeSelf);
    }

    private void CloseSettings()
    {
        if (_settingsOverlay != null)
            _settingsOverlay.SetActive(false);
    }

    public void AddCapturedPiece(ChessColor capturedColor, ChessType type)
    {
        if (capturedColor != ChessColor.White && capturedColor != ChessColor.Black)
            return;

        bool capturedWhitePiece = capturedColor == ChessColor.White;
        List<Image> icons = capturedWhitePiece ? _blackCaptureIcons : _whiteCaptureIcons;
        RectTransform grid = capturedWhitePiece ? _blackCaptureGrid : _whiteCaptureGrid;
        if (icons == null || grid == null)
            return;

        var iconObject = new GameObject($"Captured {capturedColor} {type}", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(grid, false);
        Image icon = iconObject.GetComponent<Image>();
        RectTransform rect = icon.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        int slot = icons.Count;
        // The side rails are narrow. Centering each small icon in its slot leaves
        // enough breathing room for tall pieces and prevents their crowns being clipped.
        rect.anchoredPosition = new Vector2(22f + (slot % 2) * 28f, -50f - (slot / 2) * 29f);
        rect.sizeDelta = new Vector2(18f, 22f);
        icon.sprite = CapturedPieceSprite(type);
        icon.color = capturedWhitePiece ? WarmWhite : new Color(0.60f, 0.63f, 0.62f, 1f);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icons.Add(icon);
    }

    private void ClearCapturedPieces()
    {
        foreach (Image icon in _whiteCaptureIcons)
            if (icon != null) Destroy(icon.gameObject);
        foreach (Image icon in _blackCaptureIcons)
            if (icon != null) Destroy(icon.gameObject);
        _whiteCaptureIcons.Clear();
        _blackCaptureIcons.Clear();
    }

    private static readonly Dictionary<ChessType, Sprite> PieceSprites = new Dictionary<ChessType, Sprite>();

    private static Sprite CapturedPieceSprite(ChessType type)
    {
        if (PieceSprites.TryGetValue(type, out Sprite sprite))
            return sprite;

        const int width = 128;
        const int height = 160;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = $"Captured {type} Icon",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        FillIconShape(type, pixels, width, height);
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 128f);
        sprite.name = $"Captured {type} Sprite";
        PieceSprites[type] = sprite;
        return sprite;
    }

    private static void FillIconShape(ChessType type, Color32[] pixels, int width, int height)
    {
        switch (type)
        {
            case ChessType.Rook:
                FillPolygon(pixels, width, height, new Vector2[] { new Vector2(.28f,.22f), new Vector2(.40f,.22f), new Vector2(.40f,.32f), new Vector2(.48f,.32f), new Vector2(.48f,.22f), new Vector2(.56f,.22f), new Vector2(.56f,.32f), new Vector2(.64f,.32f), new Vector2(.64f,.22f), new Vector2(.76f,.22f), new Vector2(.74f,.44f), new Vector2(.68f,.72f), new Vector2(.32f,.72f), new Vector2(.26f,.44f) });
                break;
            case ChessType.Knight:
                FillPolygon(pixels, width, height, new Vector2[] { new Vector2(.24f,.76f), new Vector2(.28f,.60f), new Vector2(.38f,.50f), new Vector2(.33f,.40f), new Vector2(.36f,.27f), new Vector2(.50f,.18f), new Vector2(.52f,.30f), new Vector2(.69f,.35f), new Vector2(.77f,.47f), new Vector2(.68f,.50f), new Vector2(.60f,.46f), new Vector2(.57f,.60f), new Vector2(.70f,.72f) });
                break;
            case ChessType.Bishop:
                FillEllipse(pixels, width, height, .50f, .27f, .15f, .15f);
                FillPolygon(pixels, width, height, new Vector2[] { new Vector2(.50f,.35f), new Vector2(.66f,.55f), new Vector2(.71f,.71f), new Vector2(.29f,.71f), new Vector2(.34f,.55f) });
                FillPolygon(pixels, width, height, new Vector2[] { new Vector2(.48f,.33f), new Vector2(.54f,.31f), new Vector2(.47f,.49f), new Vector2(.43f,.47f) });
                break;
            case ChessType.Queen:
                FillEllipse(pixels, width, height, .31f, .28f, .07f, .07f);
                FillEllipse(pixels, width, height, .50f, .22f, .07f, .07f);
                FillEllipse(pixels, width, height, .69f, .28f, .07f, .07f);
                FillPolygon(pixels, width, height, new Vector2[] { new Vector2(.27f,.34f), new Vector2(.43f,.45f), new Vector2(.50f,.31f), new Vector2(.57f,.45f), new Vector2(.73f,.34f), new Vector2(.68f,.68f), new Vector2(.32f,.68f) });
                break;
            case ChessType.King:
                FillPolygon(pixels, width, height, new Vector2[] { new Vector2(.43f,.18f), new Vector2(.57f,.18f), new Vector2(.57f,.29f), new Vector2(.68f,.29f), new Vector2(.68f,.41f), new Vector2(.57f,.41f), new Vector2(.57f,.49f), new Vector2(.70f,.70f), new Vector2(.30f,.70f), new Vector2(.43f,.49f), new Vector2(.43f,.41f), new Vector2(.32f,.41f), new Vector2(.32f,.29f), new Vector2(.43f,.29f) });
                break;
            default:
                FillEllipse(pixels, width, height, .50f, .25f, .13f, .13f);
                FillPolygon(pixels, width, height, new Vector2[] { new Vector2(.43f,.36f), new Vector2(.57f,.36f), new Vector2(.58f,.47f), new Vector2(.70f,.70f), new Vector2(.30f,.70f), new Vector2(.42f,.47f) });
                break;
        }

        FillPolygon(pixels, width, height, new Vector2[] { new Vector2(.28f,.70f), new Vector2(.72f,.70f), new Vector2(.78f,.78f), new Vector2(.88f,.82f), new Vector2(.84f,.91f), new Vector2(.16f,.91f), new Vector2(.12f,.82f), new Vector2(.22f,.78f) });
    }

    private static void FillEllipse(Color32[] pixels, int width, int height, float centerX, float centerY, float radiusX, float radiusY)
    {
        int left = Mathf.FloorToInt((centerX - radiusX) * width);
        int right = Mathf.CeilToInt((centerX + radiusX) * width);
        int top = Mathf.FloorToInt((centerY - radiusY) * height);
        int bottom = Mathf.CeilToInt((centerY + radiusY) * height);
        for (int y = top; y <= bottom; y++)
        for (int x = left; x <= right; x++)
        {
            float dx = ((x + 0.5f) / width - centerX) / radiusX;
            float dy = ((y + 0.5f) / height - centerY) / radiusY;
            if (dx * dx + dy * dy <= 1f)
                SetIconPixel(pixels, width, height, x, y);
        }
    }

    private static void FillPolygon(Color32[] pixels, int width, int height, Vector2[] points)
    {
        int minX = width - 1;
        int maxX = 0;
        int minY = height - 1;
        int maxY = 0;
        foreach (Vector2 point in points)
        {
            int x = Mathf.RoundToInt(point.x * (width - 1));
            int y = Mathf.RoundToInt(point.y * (height - 1));
            minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
            minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
        }

        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            float px = (x + 0.5f) / width;
            float py = (y + 0.5f) / height;
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[j];
                if ((a.y > py) != (b.y > py) && px < (b.x - a.x) * (py - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            if (inside)
                SetIconPixel(pixels, width, height, x, y);
        }
    }

    private static void SetIconPixel(Color32[] pixels, int width, int height, int x, int topOriginY)
    {
        if (x >= 0 && x < width && topOriginY >= 0 && topOriginY < height)
            pixels[(height - 1 - topOriginY) * width + x] = Color.white;
    }

    private void RefreshLabels()
    {
        if (_board == null || _turnText == null)
            return;

        _whiteClock.text = FormatClock(_whiteSeconds);
        _blackClock.text = FormatClock(_blackSeconds);
        bool whiteActive = _clockColor == ChessColor.White && !_finished;
        bool blackActive = _clockColor == ChessColor.Black && !_finished;
        _whiteLabel.text = whiteActive ? "WHITE  /  TO MOVE" : "WHITE";
        _blackLabel.text = blackActive ? "BLACK  /  TO MOVE" : "BLACK";
        _whiteLabel.color = whiteActive ? WarmWhite : MutedText;
        _blackLabel.color = blackActive ? WarmWhite : MutedText;
        _whiteClock.color = WarmWhite;
        _blackClock.color = WarmWhite;

        int moveNumber = _board.MoveCount / 2 + 1;
        if (_resultText != null)
        {
            _turnText.text = _resultText;
        }
        else
        {
            string check = _board.IsCheck(_board.NextToPlay) ? "  |  CHECK" : "";
            _turnText.text = $"MOVE {moveNumber:00}  |  {_board.NextToPlay.ToString().ToUpperInvariant()} TO MOVE{check}";
        }

    }

    private static string FormatClock(float seconds)
    {
        int total = Mathf.CeilToInt(seconds);
        return $"{total / 60:00}:{total % 60:00}";
    }

    private void BuildOverlay()
    {
        Canvas sceneCanvas = FindAnyObjectByType<Canvas>();
        if (sceneCanvas == null)
        {
            Debug.LogError("Match HUD needs the scene UI Canvas.", this);
            enabled = false;
            return;
        }

        var rootObject = new GameObject("Match HUD", typeof(RectTransform));
        rootObject.transform.SetParent(sceneCanvas.transform, false);
        rootObject.transform.SetAsFirstSibling();
        _root = rootObject.GetComponent<RectTransform>();
        _root.anchorMin = Vector2.zero;
        _root.anchorMax = Vector2.one;
        _root.offsetMin = Vector2.zero;
        _root.offsetMax = Vector2.zero;

        _gameCamera = Camera.main;
        if (_gameCamera != null)
            _originalCameraRect = _gameCamera.rect;

        // These rails occupy only the camera's unused margins, so the board view itself stays clear.
        CreateRail("Top Frame", _root, new Vector2(0f, 0.895f), Vector2.one);
        CreateRail("Bottom Frame", _root, Vector2.zero, new Vector2(1f, 0.055f));
        CreateRail("Left Frame", _root, Vector2.zero, new Vector2(0.10f, 0.895f));
        CreateRail("Right Frame", _root, new Vector2(0.90f, 0.055f), Vector2.one);

        CreateCaptureRail("White Captures", _root, false, out _whiteCaptureGrid);
        CreateCaptureRail("Black Captures", _root, true, out _blackCaptureGrid);
        CreateClockCard("White Clock Card", _root, false, WarmWhite, out _whiteLabel, out _whiteClock);
        CreateClockCard("Black Clock Card", _root, true, MutedText, out _blackLabel, out _blackClock);
        CreateCenterStatus(_root);
        CreateEndGameMenuButton(_root);
        CreateSettingsPopup(_root);
        _root.gameObject.SetActive(false);
    }

    private void CreateSettingsPopup(RectTransform parent)
    {
        var gearObject = new GameObject("Match Settings Gear", typeof(RectTransform), typeof(Image), typeof(Button));
        gearObject.transform.SetParent(parent, false);
        RectTransform gearRect = gearObject.GetComponent<RectTransform>();
        gearRect.anchorMin = gearRect.anchorMax = new Vector2(1f, 0f);
        gearRect.pivot = new Vector2(1f, 0f);
        gearRect.anchoredPosition = new Vector2(-14f, 7f);
        gearRect.sizeDelta = new Vector2(46f, 46f);

        Image gearBackground = gearObject.GetComponent<Image>();
        gearBackground.sprite = CircleSprite;
        gearBackground.color = Color.white;
        _settingsGearButton = gearObject.GetComponent<Button>();
        _settingsGearButton.targetGraphic = gearBackground;
        ConfigureSettingsButton(_settingsGearButton);
        _settingsGearButton.onClick.AddListener(ToggleSettings);

        var gearIconObject = new GameObject("Gear Icon", typeof(RectTransform), typeof(Image));
        gearIconObject.transform.SetParent(gearObject.transform, false);
        RectTransform iconRect = gearIconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(23f, 23f);
        Image gearIcon = gearIconObject.GetComponent<Image>();
        gearIcon.sprite = GearSprite;
        gearIcon.color = WarmWhite;
        gearIcon.raycastTarget = false;

        _settingsOverlay = new GameObject("Match Settings Popup", typeof(RectTransform), typeof(Image), typeof(Button));
        _settingsOverlay.transform.SetParent(parent, false);
        RectTransform overlayRect = _settingsOverlay.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        Image dim = _settingsOverlay.GetComponent<Image>();
        dim.color = Color.white;
        Button dimButton = _settingsOverlay.GetComponent<Button>();
        dimButton.targetGraphic = dim;
        ConfigureSettingsButton(dimButton);
        dimButton.colors = new ColorBlock
        {
            normalColor = new Color(0f, 0f, 0f, 0.48f),
            highlightedColor = new Color(0f, 0f, 0f, 0.48f),
            pressedColor = new Color(0f, 0f, 0f, 0.48f),
            selectedColor = new Color(0f, 0f, 0f, 0.48f),
            disabledColor = new Color(0f, 0f, 0f, 0.48f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f
        };
        dimButton.onClick.AddListener(CloseSettings);

        var panelObject = new GameObject("Settings Card", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(_settingsOverlay.transform, false);
        RectTransform panel = panelObject.GetComponent<RectTransform>();
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(370f, 320f);
        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = SettingsSurface;
        panelImage.raycastTarget = true;
        Outline panelOutline = panelObject.AddComponent<Outline>();
        panelOutline.effectColor = new Color(0.36f, 0.27f, 0.18f, 0.75f);
        panelOutline.effectDistance = new Vector2(1.5f, -1.5f);

        CreateText("Settings Title", panel, new Vector2(0.06f, 0.81f), new Vector2(0.94f, 0.96f),
            Vector2.zero, Vector2.zero, 25f, TextAlignmentOptions.Center, WarmWhite, true).text = "SETTINGS";
        CreateText("Settings Subtitle", panel, new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.81f),
            Vector2.zero, Vector2.zero, 10f, TextAlignmentOptions.Center, MutedText, false).text = "MATCH PREFERENCES";
        CreateText("Volume Label", panel, new Vector2(0.10f, 0.61f), new Vector2(0.90f, 0.70f),
            Vector2.zero, Vector2.zero, 12f, TextAlignmentOptions.Left, WarmWhite, true).text = "MASTER VOLUME";

        var volumeObject = new GameObject("Master Volume Slider", typeof(RectTransform), typeof(Slider));
        volumeObject.transform.SetParent(panel, false);
        RectTransform volumeRect = volumeObject.GetComponent<RectTransform>();
        volumeRect.anchorMin = volumeRect.anchorMax = new Vector2(0.5f, 0.5f);
        volumeRect.pivot = new Vector2(0.5f, 0.5f);
        volumeRect.anchoredPosition = new Vector2(0f, 34f);
        volumeRect.sizeDelta = new Vector2(290f, 20f);
        var trackObject = new GameObject("Volume Track", typeof(RectTransform), typeof(Image));
        trackObject.transform.SetParent(volumeObject.transform, false);
        RectTransform trackRect = trackObject.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 0.35f);
        trackRect.anchorMax = new Vector2(1f, 0.65f);
        trackRect.offsetMin = Vector2.zero;
        trackRect.offsetMax = Vector2.zero;
        Image trackImage = trackObject.GetComponent<Image>();
        trackImage.color = new Color(0.20f, 0.23f, 0.21f, 1f);
        trackImage.raycastTarget = true;

        var fillAreaObject = new GameObject("Volume Fill Area", typeof(RectTransform));
        fillAreaObject.transform.SetParent(volumeObject.transform, false);
        RectTransform fillAreaRect = fillAreaObject.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0.35f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.65f);
        fillAreaRect.offsetMin = new Vector2(8f, 0f);
        fillAreaRect.offsetMax = new Vector2(-8f, 0f);
        var fillObject = new GameObject("Volume Fill", typeof(RectTransform), typeof(Image));
        fillObject.transform.SetParent(fillAreaObject.transform, false);
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        fillObject.GetComponent<Image>().color = new Color(0.69f, 0.54f, 0.34f, 1f);

        var handleAreaObject = new GameObject("Volume Handle Area", typeof(RectTransform));
        handleAreaObject.transform.SetParent(volumeObject.transform, false);
        RectTransform handleAreaRect = handleAreaObject.GetComponent<RectTransform>();
        handleAreaRect.anchorMin = new Vector2(0f, 0f);
        handleAreaRect.anchorMax = new Vector2(1f, 1f);
        handleAreaRect.offsetMin = new Vector2(8f, 0f);
        handleAreaRect.offsetMax = new Vector2(-8f, 0f);
        var handleObject = new GameObject("Volume Handle", typeof(RectTransform), typeof(Image));
        handleObject.transform.SetParent(handleAreaObject.transform, false);
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.anchorMin = handleRect.anchorMax = new Vector2(0.5f, 0.5f);
        handleRect.pivot = new Vector2(0.5f, 0.5f);
        handleRect.sizeDelta = new Vector2(20f, 20f);
        handleObject.GetComponent<Image>().color = WarmWhite;

        Slider volumeSlider = volumeObject.GetComponent<Slider>();
        volumeSlider.fillRect = fillRect;
        volumeSlider.handleRect = handleRect;
        volumeSlider.targetGraphic = handleObject.GetComponent<Image>();
        volumeSlider.minValue = 0f;
        volumeSlider.maxValue = 1f;
        volumeSlider.value = AudioListener.volume;
        volumeSlider.onValueChanged.AddListener(value => AudioListener.volume = value);

        Button flipView = CreateSettingsActionButton(panel, "FLIP BOARD VIEW", new Vector2(0f, -15f),
            new Vector2(286f, 42f));
        flipView.onClick.AddListener(() => OnBoardViewToggleRequested?.Invoke());
        Button quitToMenu = CreateSettingsActionButton(panel, "QUIT TO MAIN MENU", new Vector2(0f, -69f),
            new Vector2(286f, 42f));
        quitToMenu.onClick.AddListener(() => OnQuitToMainMenuRequested?.Invoke());
        Button close = CreateSettingsActionButton(panel, "DONE", new Vector2(0f, -128f),
            new Vector2(150f, 38f));
        close.onClick.AddListener(CloseSettings);

        _settingsOverlay.SetActive(false);
        _settingsGearButton.transform.SetAsLastSibling();
    }

    private Button CreateSettingsActionButton(RectTransform parent, string label, Vector2 position, Vector2 size)
    {
        var buttonObject = new GameObject(label + " Button", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = buttonObject.GetComponent<Image>();
        image.sprite = SettingsRoundedSprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        ConfigureSettingsButton(button);
        Outline outline = buttonObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.36f, 0.27f, 0.18f, 0.65f);
        outline.effectDistance = new Vector2(1f, -1f);
        Shadow shadow = buttonObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -2f);
        CreateText(label + " Label", rect, Vector2.zero, Vector2.one, new Vector2(8f, 2f),
            new Vector2(-8f, -2f), 12f, TextAlignmentOptions.Center, WarmWhite, true).text = label;
        return button;
    }

    private static void ConfigureSettingsButton(Button button)
    {
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = SettingsButton;
        colors.highlightedColor = new Color(0.24f, 0.20f, 0.14f, 1f);
        colors.pressedColor = new Color(0.40f, 0.29f, 0.19f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.12f;
        button.colors = colors;
    }

    private static Sprite CircleSprite
    {
        get
        {
            if (_circleSprite != null)
                return _circleSprite;
            _circleSprite = CreateRadialSprite("Settings Circle", (radius, angle) => radius <= 31f);
            return _circleSprite;
        }
    }

    private static Sprite SettingsRoundedSprite
    {
        get
        {
            if (_settingsRoundedSprite != null)
                return _settingsRoundedSprite;
            const int size = 64;
            const float radius = 11f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Settings Rounded Button",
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
            _settingsRoundedSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect,
                new Vector4(14f, 14f, 14f, 14f));
            _settingsRoundedSprite.name = "Settings Rounded Button Sprite";
            return _settingsRoundedSprite;
        }
    }

    private static Sprite GearSprite
    {
        get
        {
            if (_gearSprite != null)
                return _gearSprite;
            _gearSprite = CreateRadialSprite("Settings Gear", (radius, angle) =>
            {
                float toothAngle = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg,
                    Mathf.Round(angle / (Mathf.PI / 4f)) * 45f));
                float outerRadius = toothAngle < 9f ? 25f : 20f;
                return radius >= 8f && radius <= outerRadius;
            });
            return _gearSprite;
        }
    }

    private static Sprite CreateRadialSprite(string spriteName, Func<float, float, bool> isOpaque)
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = spriteName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x + 0.5f - size * 0.5f;
            float dy = y + 0.5f - size * 0.5f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            float angle = Mathf.Atan2(dy, dx);
            pixels[y * size + x] = isOpaque(radius, angle)
                ? new Color32(255, 255, 255, 255)
                : new Color32(255, 255, 255, 0);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        sprite.name = spriteName + " Sprite";
        return sprite;
    }

    private void SetFramedLayout(bool framed)
    {
        if (_gameCamera == null)
            _gameCamera = Camera.main;
        if (_gameCamera == null)
            return;

        if (framed)
        {
            if (_originalCameraRect.width <= 0f || _originalCameraRect.height <= 0f)
                _originalCameraRect = _gameCamera.rect;
            _gameCamera.rect = MatchCameraRect;
        }
        else
        {
            _gameCamera.rect = _originalCameraRect;
        }
    }

    private static void CreateRail(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        var railObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        railObject.transform.SetParent(parent, false);
        var rect = railObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var image = railObject.GetComponent<Image>();
        image.color = FrameBlack;
        image.raycastTarget = false;
    }

    private void CreateCaptureRail(string name, RectTransform parent, bool rightSide, out RectTransform grid)
    {
        float minX = rightSide ? 0.90f : 0f;
        float maxX = rightSide ? 1f : 0.10f;
        var rail = CreatePanel(name, parent);
        rail.anchorMin = new Vector2(minX, 0.055f);
        rail.anchorMax = new Vector2(maxX, 0.895f);
        rail.offsetMin = Vector2.zero;
        rail.offsetMax = Vector2.zero;

        TMP_Text title = CreateText(name + " Title", rail, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(2f, -28f), new Vector2(-2f, -6f), 5f, TextAlignmentOptions.Center,
            MutedText, true);
        title.text = rightSide ? "BLACK TAKES" : "WHITE TAKES";

        var gridObject = new GameObject(name + " Pieces", typeof(RectTransform));
        gridObject.transform.SetParent(rail, false);
        grid = gridObject.GetComponent<RectTransform>();
        grid.anchorMin = Vector2.zero;
        grid.anchorMax = Vector2.one;
        grid.offsetMin = Vector2.zero;
        grid.offsetMax = Vector2.zero;
    }

    private void CreateClockCard(string name, RectTransform parent, bool rightAligned, Color labelColor,
        out TMP_Text sideLabel, out TMP_Text clock)
    {
        var card = CreatePanel(name, parent);
        card.anchorMin = rightAligned ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
        card.anchorMax = card.anchorMin;
        card.pivot = rightAligned ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
        card.anchoredPosition = rightAligned ? new Vector2(-8f, -8f) : new Vector2(8f, -8f);
        card.sizeDelta = new Vector2(84f, 36f);

        TextAlignmentOptions alignment = rightAligned ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        sideLabel = CreateText(name + " Side", card, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(4f, -15f), new Vector2(-4f, -4f), 5.5f, alignment, labelColor, true);
        clock = CreateText(name + " Time", card, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(4f, 3f), new Vector2(-4f, -14f), 15f, alignment, WarmWhite, true);

    }

    private void CreateCenterStatus(RectTransform parent)
    {
        var status = CreatePanel("Move Status", parent);
        status.anchorMin = new Vector2(0.5f, 1f);
        status.anchorMax = status.anchorMin;
        status.pivot = new Vector2(0.5f, 1f);
        status.anchoredPosition = new Vector2(0f, -8f);
        status.sizeDelta = new Vector2(900f, 38f);

        _turnText = CreateText("Move Status", status, Vector2.zero, Vector2.one,
            new Vector2(4f, 0f), new Vector2(-520f, 0f), 7.2f, TextAlignmentOptions.Right, WarmWhite, true);
        _timeControlText = CreateText("Time Control", status, Vector2.zero, Vector2.one,
            new Vector2(300f, 0f), new Vector2(-190f, 0f), 8f, TextAlignmentOptions.Center, WarmWhite, true);
        _timeControlText.text = _timeControlLabel ?? string.Empty;
    }

    private void CreateEndGameMenuButton(RectTransform parent)
    {
        var buttonObject = new GameObject("End Game Quit To Menu Button",
            typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        buttonObject.layer = parent.gameObject.layer;
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-104f, -10f);
        rect.sizeDelta = new Vector2(174f, 32f);

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = SettingsRoundedSprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        ConfigureSettingsButton(button);
        _quitToMenuLabel = CreateText("End Game Quit To Menu Label", rect, Vector2.zero, Vector2.one,
            new Vector2(6f, 2f), new Vector2(-6f, -2f), 11f,
            TextAlignmentOptions.Center, WarmWhite, true);
        _quitToMenuLabel.text = "QUIT TO MENU";
        button.onClick.AddListener(() => OnQuitToMainMenuRequested?.Invoke());
        _quitToMenuButton = button;
        _quitToMenuButton.gameObject.SetActive(false);
    }

    private static RectTransform CreatePanel(string name, RectTransform parent)
    {
        var panelObject = new GameObject(name, typeof(RectTransform));
        panelObject.transform.SetParent(parent, false);
        return panelObject.GetComponent<RectTransform>();
    }

    private static TMP_Text CreateText(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax, float fontSize, TextAlignmentOptions alignment, Color color, bool bold)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        var rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;

        var text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.alignment = alignment;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.outlineWidth = 0.15f;
        text.outlineColor = new Color(0f, 0f, 0f, 0.85f);
        text.raycastTarget = false;
        return text;
    }
}
