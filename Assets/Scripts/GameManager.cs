using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameManager : MonoBehaviour
{
    public enum GameMode { Solo, PvP }
    public enum PvPState { Setup, Simulation, Paused, GameOver }

    [Header("Настройки")]
    public int initialDensity = 80;
    public int startCellCount = 50;
    public Color player1Color = Color.blue;
    public Color player2Color = Color.red;

    [Header("Ссылки на UI")]
    public RawImage displayImage;
    public Button startPauseButton;
    public TextMeshProUGUI startPauseButtonText;
    public Button randomButton;
    public Button clearButton;
    public Slider speedSlider;
    public Slider gridSizeSlider;
    public TextMeshProUGUI gridSizeText;
    public TMP_Dropdown modeDropdown;
    public TMP_InputField cellCountInput;
    public TextMeshProUGUI infoText;
    public TextMeshProUGUI scoreText;
    public GameObject settingsPanel;
    public RawImage gridOverlay;
    public Toggle gridToggle;

    private int width;
    private int height;
    private int[,] grid;
    private int[,] nextGrid;
    private Texture2D texture;
    private Texture2D gridTexture;
    private Color[] cellColors;

    private bool isRunning = false;
    private float simulationTimer = 0f;
    private float simulationSpeed = 0.1f;

    private GameMode currentMode = GameMode.Solo;
    private PvPState currentPvPState = PvPState.Setup;
    private int currentPlayer = 1;
    private int cellsToPlaceP1;
    private int cellsToPlaceP2;
    private int player1Score;
    private int player2Score;

    private ulong currentGridHash;
    private ulong prevGridHash;
    private ulong prevGridHash2;

    void Start()
    {
        if (displayImage == null || startPauseButton == null || startPauseButtonText == null ||
            randomButton == null || clearButton == null || speedSlider == null ||
            gridSizeSlider == null || gridSizeText == null ||
            modeDropdown == null || cellCountInput == null || infoText == null ||
            scoreText == null || settingsPanel == null || gridOverlay == null ||
            gridToggle == null)
        {
            Debug.LogError("Не весь UI назначен");
            this.enabled = false;
            return;
        }

        cellCountInput.text = startCellCount.ToString();
        modeDropdown.onValueChanged.AddListener(OnModeChanged);
        startPauseButton.onClick.AddListener(OnStartPauseToggle);
        speedSlider.onValueChanged.AddListener(OnSpeedChanged);
        speedSlider.value = 1f - (simulationSpeed / 0.5f);
        gridSizeSlider.value = initialDensity;

        gridSizeSlider.onValueChanged.AddListener(OnGridSizeChanged);
        cellCountInput.onEndEdit.AddListener((val) => { int.TryParse(val, out startCellCount); });
        randomButton.onClick.AddListener(OnRandomize);
        clearButton.onClick.AddListener(OnClear);
        gridToggle.onValueChanged.AddListener((isOn) => {
            if (gridOverlay != null) gridOverlay.gameObject.SetActive(isOn);
        });

        OnGridSizeChanged(gridSizeSlider.value);

        if (gridOverlay != null)
        {
            gridOverlay.gameObject.SetActive(gridToggle.isOn);
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            settingsPanel.SetActive(!settingsPanel.activeSelf);
        }

        if (Input.GetMouseButtonDown(0) && !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            HandleMouseInput();
        }

        if (isRunning)
        {
            simulationTimer += Time.deltaTime;
            if (simulationTimer >= simulationSpeed)
            {
                simulationTimer = 0f;
                SimulationStep();
                DrawGrid();
            }
        }
    }

    public void OnGridSizeChanged(float value)
    {
        if (isRunning)
        {
            gridSizeSlider.value = Mathf.Min(width, height);
            return;
        }

        int density = (int)value;

        float screenAspect = (float)Screen.width / Screen.height;

        if (screenAspect >= 1.0f)
        {
            height = density;
            width = Mathf.RoundToInt(density * screenAspect);
        }
        else
        {
            width = density;
            height = Mathf.RoundToInt(density / screenAspect);
        }

        if (gridSizeText != null)
        {
            gridSizeText.text = $"{width}x{height}";
        }

        ResetGame();
    }

    void ResetGame()
    {
        isRunning = false;
        startPauseButtonText.text = "Start";
        settingsPanel.SetActive(true);

        if (gridSizeText != null)
        {
            gridSizeText.text = $"{width}x{height}";
        }

        grid = new int[width, height];
        nextGrid = new int[width, height];
        cellColors = new Color[width * height];

        if (texture != null) Destroy(texture);
        texture = new Texture2D(width, height, TextureFormat.ARGB32, false);
        texture.filterMode = FilterMode.Point;
        displayImage.texture = texture;

        GenerateGridTexture();

        bool isPvP = currentMode == GameMode.PvP;
        cellCountInput.gameObject.SetActive(isPvP);
        scoreText.gameObject.SetActive(isPvP);
        randomButton.interactable = !isPvP;

        if (isPvP)
        {
            currentPvPState = PvPState.Setup;
            currentPlayer = 1;
            cellsToPlaceP1 = startCellCount;
            cellsToPlaceP2 = startCellCount;
            player1Score = 0;
            player2Score = 0;
            currentGridHash = 0;
            prevGridHash = 1;
            prevGridHash2 = 2;
            UpdateInfoText();
            UpdateScoreText();
        }
        else
        {
            infoText.text = "Режим Соло. Рисуйте клетки и запускайте симуляцию.";
        }

        DrawGrid();
    }

    void GenerateGridTexture()
    {

        if (gridTexture == null)
        {

            int textureSize = 16;
            gridTexture = new Texture2D(textureSize, textureSize, TextureFormat.ARGB32, false);

            gridTexture.filterMode = FilterMode.Bilinear;
            gridTexture.wrapMode = TextureWrapMode.Repeat;

            Color[] pixels = new Color[textureSize * textureSize];

            Color lineColor = new Color(0, 0, 0, 0.5f);

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color.clear;
            }

            for (int i = 0; i < textureSize; i++)
            {

                pixels[i + textureSize * (textureSize - 1)] = lineColor;

                pixels[(textureSize - 1) + textureSize * i] = lineColor;
            }

            gridTexture.SetPixels(pixels);
            gridTexture.Apply();

            gridOverlay.texture = gridTexture;
        }

        gridOverlay.uvRect = new Rect(0, 0, width, height);
    }

    void SimulationStep()
    {
        prevGridHash2 = prevGridHash;
        prevGridHash = currentGridHash;
        int livingCells = 0;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                (int p1Neighbors, int p2Neighbors) = CountNeighbors(x, y);
                int totalNeighbors = p1Neighbors + p2Neighbors;
                int currentState = grid[x, y];
                int nextState = currentState;

                if (currentState > 0 && (totalNeighbors < 2 || totalNeighbors > 3))
                {
                    nextState = 0;
                }
                else if (currentState == 0 && totalNeighbors == 3)
                {
                    if (currentMode == GameMode.Solo) { nextState = 1; }
                    else
                    {
                        if (p1Neighbors > p2Neighbors) { nextState = 1; player1Score++; }
                        else if (p2Neighbors > p1Neighbors) { nextState = 2; player2Score++; }
                    }
                }
                nextGrid[x, y] = nextState;
                if (nextState > 0) livingCells++;
            }
        }

        System.Array.Copy(nextGrid, grid, width * height);
        currentGridHash = CalculateGridHash();

        if (currentMode == GameMode.PvP)
        {
            UpdateScoreText();
            if (livingCells == 0) { EndPvPGame("Все клетки погибли."); }
            else if (currentGridHash == prevGridHash || currentGridHash == prevGridHash2) { EndPvPGame("Состояние поля зациклилось."); }
        }
    }

    (int, int) CountNeighbors(int x, int y)
    {
        int p1Count = 0;
        int p2Count = 0;
        for (int i = -1; i <= 1; i++)
        {
            for (int j = -1; j <= 1; j++)
            {
                if (i == 0 && j == 0) continue;
                int nx = (x + i + width) % width;
                int ny = (y + j + height) % height;
                if (grid[nx, ny] == 1) p1Count++;
                else if (grid[nx, ny] == 2) p2Count++;
            }
        }
        return (p1Count, p2Count);
    }

    void DrawGrid()
    {
        if (texture == null || cellColors == null || cellColors.Length != texture.width * texture.height) return;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int state = grid[x, y];
                if (state == 1) cellColors[y * width + x] = player1Color;
                else if (state == 2) cellColors[y * width + x] = player2Color;
                else cellColors[y * width + x] = Color.white;
            }
        }
        texture.SetPixels(cellColors);
        texture.Apply();
    }

    void HandleMouseInput()
    {
        Vector2 mousePos;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(displayImage.rectTransform, Input.mousePosition, null, out mousePos)) return;

        float normX = (mousePos.x + displayImage.rectTransform.pivot.x * displayImage.rectTransform.rect.width) / displayImage.rectTransform.rect.width;
        float normY = (mousePos.y + displayImage.rectTransform.pivot.y * displayImage.rectTransform.rect.height) / displayImage.rectTransform.rect.height;
        int x = Mathf.FloorToInt(normX * width);
        int y = Mathf.FloorToInt(normY * height);

        if (x < 0 || x >= width || y < 0 || y >= height) return;

        if (currentMode == GameMode.Solo && !isRunning)
        {
            grid[x, y] = grid[x, y] == 1 ? 0 : 1;
            DrawGrid();
        }
        else if (currentMode == GameMode.PvP && currentPvPState == PvPState.Setup)
        {
            if (grid[x, y] == 0)
            {
                if (currentPlayer == 1 && cellsToPlaceP1 > 0)
                {
                    grid[x, y] = 1;
                    cellsToPlaceP1--;
                    if (cellsToPlaceP1 == 0) currentPlayer = 2;
                }
                else if (currentPlayer == 2 && cellsToPlaceP2 > 0)
                {
                    grid[x, y] = 2;
                    cellsToPlaceP2--;
                    if (cellsToPlaceP2 == 0) currentPvPState = PvPState.Paused;
                }
                UpdateInfoText();
                DrawGrid();
            }
        }
        else if (currentMode == GameMode.PvP && currentPvPState == PvPState.Paused)
        {
            if (grid[x, y] == 0) grid[x, y] = 1;
            else if (grid[x, y] == 1) grid[x, y] = 2;
            else if (grid[x, y] == 2) grid[x, y] = 0;
            DrawGrid();
        }
    }

    void OnStartPauseToggle()
    {
        if (currentMode == GameMode.PvP && currentPvPState == PvPState.Setup) return;
        isRunning = !isRunning;
        startPauseButtonText.text = isRunning ? "Pause" : "Start";
        settingsPanel.SetActive(!isRunning);
        if (currentMode == GameMode.PvP)
        {
            currentPvPState = isRunning ? PvPState.Simulation : PvPState.Paused;
            UpdateInfoText();
        }
    }

    void OnRandomize()
    {
        if (isRunning) return;
        if (currentMode == GameMode.Solo)
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid[x, y] = (Random.value < 0.15f) ? 1 : 0;
                }
            }
            DrawGrid();
        }
    }

    void OnClear()
    {
        if (isRunning) OnStartPauseToggle();
        OnGridSizeChanged(gridSizeSlider.value);
    }

    void OnModeChanged(int modeIndex)
    {
        currentMode = (GameMode)modeIndex;
        OnGridSizeChanged(gridSizeSlider.value);
    }

    void OnSpeedChanged(float value)
    {
        simulationSpeed = (1.0f - value) * 0.5f;
    }

    void EndPvPGame(string reason)
    {
        isRunning = false;
        settingsPanel.SetActive(true);
        currentPvPState = PvPState.GameOver;
        string winner;
        if (player1Score > player2Score) winner = "Игрок 1 победил!";
        else if (player2Score > player1Score) winner = "Игрок 2 победил!";
        else winner = "Ничья!";
        infoText.text = $"Игра окончена! {reason}\n{winner}\nНажмите 'Clear' для новой игры.";
    }

    void UpdateInfoText()
    {
        if (currentMode != GameMode.PvP) return;
        switch (currentPvPState)
        {
            case PvPState.Setup:
                infoText.text = $"Расстановка. Игрок {currentPlayer}, осталось фишек: {(currentPlayer == 1 ? cellsToPlaceP1 : cellsToPlaceP2)}";
                break;
            case PvPState.Paused:
                infoText.text = "Пауза. Нажмите 'Start' для продолжения или 'Clear' для сброса.";
                break;
            case PvPState.Simulation:
                infoText.text = "Симуляция...";
                break;
            case PvPState.GameOver:
                break;
        }
    }

    void UpdateScoreText()
    {
        scoreText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(player1Color)}>Игрок 1: {player1Score}</color> | <color=#{ColorUtility.ToHtmlStringRGB(player2Color)}>Игрок 2: {player2Score}</color>";
    }

    ulong CalculateGridHash()
    {
        ulong hash = 17;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                hash = hash * 31 + (ulong)grid[x, y];
            }
        }
        return hash;
    }
}