using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

public class PerformanceStats : MonoBehaviour
{
    [Header("Display Settings")]
    [SerializeField] private bool showStats = false;
    [SerializeField] private int fontSize = 24;
    [SerializeField] private Color textColor = Color.green;
    [SerializeField] private float updateInterval = 0.25f;

    private float deltaTime = 0.0f;
    private Canvas canvas;
    private Text statsText;
    private Camera vrCamera;

    private float updateTimer = 0f;
    private int cachedObjectCount = 0;

    void Start()
    {
        vrCamera = Camera.main;
        if (vrCamera == null)
        {
            vrCamera = FindObjectOfType<Camera>();
        }

        if (vrCamera == null)
        {
            return;
        }

        CreateVRCanvas();
    }

    void CreateVRCanvas()
    {
        GameObject canvasObj = new GameObject("PerformanceStatsCanvas");
        canvasObj.transform.SetParent(vrCamera.transform, false);

        canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(400, 200);
        canvasRect.localScale = new Vector3(0.0005f, 0.0005f, 0.0005f);
        canvasRect.localPosition = new Vector3(0.15f, 0.1f, 0.3f);
        canvasRect.localRotation = Quaternion.identity;

        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(canvasObj.transform, false);
        Image bg = bgObj.AddComponent<Image>();
        bg.color = new Color(0, 0, 0, 0.8f);
        RectTransform bgRect = bg.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.sizeDelta = Vector2.zero;

        GameObject textObj = new GameObject("StatsText");
        textObj.transform.SetParent(canvasObj.transform, false);

        statsText = textObj.AddComponent<Text>();
        statsText.fontSize = fontSize;
        statsText.color = textColor;
        statsText.alignment = TextAnchor.UpperLeft;

        Font arialFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (arialFont == null)
        {
            arialFont = Font.CreateDynamicFontFromOSFont("Arial", fontSize);
        }
        statsText.font = arialFont;
        statsText.material = new Material(Shader.Find("UI/Default"));

        RectTransform textRect = statsText.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;
        textRect.offsetMin = new Vector2(15, 15);
        textRect.offsetMax = new Vector2(-15, -15);

        canvas.gameObject.SetActive(false);

    }

    void Update()
    {
        if (!showStats) return;

        // Oblicza FPS co klatkê 
        deltaTime += (Time.unscaledDeltaTime - deltaTime) * 0.1f;

        // Aktualizuje tekst co updateInterval sekund
        updateTimer += Time.unscaledDeltaTime;
        if (updateTimer >= updateInterval)
        {
            updateTimer = 0f;
            UpdateStatsText();
        }
    }

    void UpdateStatsText()
    {
        if (statsText == null) return;

        float fps = 1.0f / deltaTime;
        float ms = deltaTime * 1000.0f;

        long totalMemory = Profiler.GetTotalAllocatedMemoryLong() / 1048576;
        long reservedMemory = Profiler.GetTotalReservedMemoryLong() / 1048576;

        statsText.text = string.Format(
            "FPS: {0:0.0} ({1:0.0} ms)\n" +
            "Mem: {2} MB\n" +
            "Reserved: {3} MB",
            fps, ms, totalMemory, reservedMemory
        );

    }

    public void SetShowStats(bool show)
    {
        showStats = show;

        if (canvas != null)
        {
            canvas.gameObject.SetActive(show);
        }
    }
}