using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Linq;

public class QuadWallManager : MonoBehaviour
{
    [System.Serializable]
    public class WallData
    {
        public GameObject wallObject;
        public MeshFilter meshFilter;
        public LineRenderer lineRenderer;
        public List<Vector3> wireframePoints = new List<Vector3>();
        public List<(Vector3 start, Vector3 end)> holes = new List<(Vector3, Vector3)>();
        public bool isWireframeVisible = false;
        public GameObject parentWallQuadTest;
        public WallData pairedWall;
    }

    [SerializeField] private List<WallData> walls = new List<WallData>();
    [SerializeField] private List<GameObject> floorObjects = new List<GameObject>();

    [Header("Cut Mode Control")]
    [SerializeField] private bool isCutModeEnabled = false;
    [Header("Surface Materials")]
    [SerializeField] private Material surfaceMaterial;
    [Header("W1 Mode Settings")]
    [SerializeField] private bool isW1ModeEnabled = false;
    public bool isW1ModeEnabled2
    {
        get { return isW1ModeEnabled; }
        set { isW1ModeEnabled = value; }
    }
    [SerializeField] private float rectangleWidth = 1.0f;     
    [SerializeField] private float rectangleHeight = 0.6f;     
    [SerializeField] private float heightFromGround = 1.0f;    
    [SerializeField] private float distanceFromWall = 0.01f;  
    [SerializeField] public GameObject DoorOrWindowPerfab;
    
    [Header("Visual Settings")]
    [SerializeField] private Color previewColor = Color.green;
    [SerializeField] private Material previewMaterial;

    [Header("Dynamic Wall Detection")]
    [SerializeField] private bool enableDynamicDetection = true;
    [SerializeField] private float detectionInterval = 1.0f; 

    [Header("VR Settings")]
    [SerializeField] private Transform rightHandController;
    [SerializeField] private InputActionReference selectAction; 
    [SerializeField] private InputActionReference undoAction; 
    [SerializeField] private InputActionReference increaseHeightAction; 
    [SerializeField] private InputActionReference decreaseHeightAction;
    [SerializeField] private float rayMaxDistance = 100f;
    [SerializeField] private LayerMask raycastLayers = ~0;

    private Dictionary<GameObject, (WallData wall, int holeIndex)> doorWindowToHole = new Dictionary<GameObject, (WallData, int)>();

    private bool wasIncreaseHeightPressed = false;
    private bool wasDecreaseHeightPressed = false;
    private GameObject previewQuad;
    private Camera playerCamera;

    private bool isDragging = false;
    private Vector3 dragStart;
    private Vector3 dragEnd;
    private WallData currentWall;
    private bool wasSelectPressed = false;
    private bool wasUndoPressed = false;


    private float lastDetectionTime = 0f;
    private float lastDebugTime = 0f;


    private GameObject cutFrameObject;
    private LineRenderer[] cutFrameLines = new LineRenderer[4];
    private Color cutFrameColor = Color.yellow;
    private float cutFrameLineWidth = 0.05f;

    private GameObject[] dimensionLines = new GameObject[4]; 
    private TextMesh[] dimensionTexts = new TextMesh[4]; 
   
    private GameObject[] w1DimensionLines = new GameObject[4];
    private TextMesh[] w1DimensionTexts = new TextMesh[4];

    private GameObject cursorPreviewObject;
    private LineRenderer[] cursorLines = new LineRenderer[4];
    private TextMesh[] cursorTexts = new TextMesh[4]; 
    private GameObject cursorDot; 
                                
    private Stack<UndoAction> undoStack = new Stack<UndoAction>();

    [System.Serializable]
    private class UndoAction
    {
        public enum ActionType { Cut, W1 }
        public ActionType type;
        public WallData wall;
        public Vector3 holeStart;
        public Vector3 holeEnd;
        public GameObject doorObject; 
        public GameObject[] floorObjects; 
    }
    //Inicjalizacja komponentu znajduje œciany w scenie, tworzy obiekty podgl¹du i wyszukuje kontroler VR
    void Start()
    {
        FindAndSetupWalls();
        InitializeW1Preview();
        CreateCutFrameObject();
        CreateCursorPreview();
        if (rightHandController == null)
        {
            GameObject xrOrigin = GameObject.Find("XR Origin");
            if (xrOrigin != null)
            {
                Transform controller = xrOrigin.transform.Find("Camera Offset/Right Controller");
                if (controller == null)
                    controller = xrOrigin.transform.Find("Camera Offset/RightHand Controller");

                if (controller != null)
                {
                    rightHandController = controller;
                    Debug.Log($"Znaleziono kontroler VR: {controller.name}");
                }
            }
        }
    }
    //Inicjalizuje system podgl¹du trybu W1 tworzy materia³ i prostok¹t podgl¹du dla okien/drzwi
    void InitializeW1Preview()
    {
        playerCamera = Camera.main;
        if (playerCamera == null)
            playerCamera = FindObjectOfType<Camera>();
       
        if (previewMaterial == null)
        {
            CreatePreviewMaterial();
        }

        CreatePreviewQuad();
    }

    //G³ówna pêtla obs³uguje tryby Cut/W1, przyciski VR i dynamiczne wykrywanie nowych œcian
    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            ToggleAllWireframes();
        }

        if (isW1ModeEnabled)
        {
            HandleW1VR();
            HandleHeightAdjustmentButtons();
        }
        else if (isCutModeEnabled)
        {
            HandleCutVR();
        }
        if (isCutModeEnabled || isW1ModeEnabled)
        {
            HandleUndoButton();
        }

        if (enableDynamicDetection && Time.time - lastDetectionTime >= detectionInterval)
        {
            CheckForNewWalls();
            lastDetectionTime = Time.time;
        }
    }
    void HandleHeightAdjustmentButtons()
    {
        if (!isW1ModeEnabled) return; 

        if (increaseHeightAction != null)
        {
            float increaseValue = increaseHeightAction.action.ReadValue<float>();
            bool isIncreasePressed = increaseValue > 0.1f;

            if (isIncreasePressed && !wasIncreaseHeightPressed)
            {
                heightFromGround += 0.1f;
            }

            wasIncreaseHeightPressed = isIncreasePressed;
        }

        if (decreaseHeightAction != null)
        {
            float decreaseValue = decreaseHeightAction.action.ReadValue<float>();
            bool isDecreasePressed = decreaseValue > 0.1f;

            if (isDecreasePressed && !wasDecreaseHeightPressed)
            {
                heightFromGround = Mathf.Max(0f, heightFromGround - 0.1f);
            }

            wasDecreaseHeightPressed = isDecreasePressed;
        }
    }
    //Ustawia aktywny prefab drzwi/okna i parsuje jego nazwê aby wyci¹gn¹æ wymiary i parametry
    public void SetDoorOrWindowPrefab(GameObject newPrefab)
    {
        if (newPrefab != null)
        {
            DoorOrWindowPerfab = newPrefab;
            ParsePrefabNameAndSetParameters(newPrefab.name);

            if (previewQuad != null)
            {
                previewQuad.transform.localScale = new Vector3(rectangleWidth, rectangleHeight, 1f);
            }

        }
        else
        {
            Debug.LogWarning("Próba ustawienia null prefab");
        }
    }
    //Parsuje nazwê prefabu w formacie Type_Number_Width_Height_HeightFromGround_DistanceFromWall i ustawia parametry
    private void ParsePrefabNameAndSetParameters(string prefabName)
    {
        // Format: Window_2_1_1.8_0.1_0.01 lub Door_1_1_2_0.1_0.01
        // Type_Number_Width_Height_HeightFromGround_DistanceFromWall"
        string[] parts = prefabName.Split('_');

        if (parts.Length < 6)
        {
            Debug.LogError($"Nieprawid³owy format nazwy prefabu: {prefabName}. Oczekiwano: Type_Number_Width_Height_HeightFromGround_DistanceFromWall");
            return;
        }

        try
        {

            rectangleWidth = float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
            rectangleHeight = float.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture);
            heightFromGround = float.Parse(parts[4], System.Globalization.CultureInfo.InvariantCulture);
            distanceFromWall = float.Parse(parts[5], System.Globalization.CultureInfo.InvariantCulture);

        }
        catch (System.Exception e)
        {
            Debug.LogError($"B³¹d podczas parsowania nazwy prefabu '{prefabName}': {e.Message}");
        }
    }
    // Sprawdza naciœniêcie przycisku Undo i wywo³uje cofniêcie ostatniej akcji
    void HandleUndoButton()
    {
        if (undoAction == null) return;

        float undoValue = undoAction.action.ReadValue<float>();
        bool isUndoPressed = undoValue > 0.1f;

        if (isUndoPressed && !wasUndoPressed)
        {
            UndoLastAction();
        }

        wasUndoPressed = isUndoPressed;
    }

    //Tworzy obiekty wizualizacyjne dla trybu Cut ¿ó³ta ramka, linie wymiarowe i teksty
    void CreateCutFrameObject()
    {
        cutFrameObject = new GameObject("CutFrame");
        cutFrameObject.transform.SetParent(transform);
        cutFrameObject.SetActive(false);

        for (int i = 0; i < 4; i++)
        {
            GameObject lineObj = new GameObject($"CutFrameLine_{i}");
            lineObj.transform.SetParent(cutFrameObject.transform);

            LineRenderer line = lineObj.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(cutFrameColor, 0.0f), new GradientColorKey(cutFrameColor, 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) }
            );
            line.colorGradient = gradient;

            line.startWidth = cutFrameLineWidth;
            line.endWidth = cutFrameLineWidth;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.sortingOrder = 10;

            cutFrameLines[i] = line;
        }
        for (int i = 0; i < 4; i++)
        {
            GameObject dimLineObj = new GameObject($"DimensionLine_{i}");
            dimLineObj.transform.SetParent(cutFrameObject.transform);

            LineRenderer dimLine = dimLineObj.AddComponent<LineRenderer>();
            dimLine.material = new Material(Shader.Find("Sprites/Default"));
            dimLine.startColor = Color.white;
            dimLine.endColor = Color.white;
            dimLine.startWidth = 0.02f;
            dimLine.endWidth = 0.02f;
            dimLine.positionCount = 0;
            dimLine.useWorldSpace = true;

            dimensionLines[i] = dimLineObj;

            GameObject textObj = new GameObject($"DimensionText_{i}");
            textObj.transform.SetParent(cutFrameObject.transform);

            TextMesh textMesh = textObj.AddComponent<TextMesh>();
            textMesh.fontSize = 100;
            textMesh.characterSize = 0.02f;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.color = Color.black;

            dimensionTexts[i] = textMesh;
        }
    }
    //Aktualizuje linie wymiarowe i teksty pokazuj¹ce odleg³oœci ramki Cut od krawêdzi œciany
    void UpdateDimensionLines()
    {
        if (currentWall == null || dimensionLines[0] == null) return;

        Transform wallTransform = currentWall.wallObject.transform;
        Vector3 wallNormal = -wallTransform.forward;
        float offset = 0.05f;

        // Oblicza rozmiary prostok¹ta w jednostkach Unity (metry)
        float width = Mathf.Abs(dragEnd.x - dragStart.x);
        float height = Mathf.Abs(dragEnd.y - dragStart.y);

        // Konwersja na milimetry (1 jednostka Unity = 1 metr = 1000 mm)
        float widthMM = width * 1000f;
        float heightMM = height * 1000f;

        float minX = Mathf.Min(dragStart.x, dragEnd.x);
        float maxX = Mathf.Max(dragStart.x, dragEnd.x);
        float minY = Mathf.Min(dragStart.y, dragEnd.y);
        float maxY = Mathf.Max(dragStart.y, dragEnd.y);
        float z = dragStart.z;

        Vector3 localCorner1 = new Vector3(minX, minY, z); 
        Vector3 localCorner2 = new Vector3(maxX, minY, z); 
        Vector3 localCorner3 = new Vector3(maxX, maxY, z); 
        Vector3 localCorner4 = new Vector3(minX, maxY, z); 

        Vector3 corner1 = wallTransform.TransformPoint(localCorner1) + wallNormal * offset;
        Vector3 corner2 = wallTransform.TransformPoint(localCorner2) + wallNormal * offset;
        Vector3 corner3 = wallTransform.TransformPoint(localCorner3) + wallNormal * offset;
        Vector3 corner4 = wallTransform.TransformPoint(localCorner4) + wallNormal * offset;

        // Linie wymiarowe (wymiar bêdzie obliczony  na podstawie d³ugoœci linii)
        CreateDimensionLine(0, corner1, corner2, wallTransform, wallNormal, true); // Dolna
        CreateDimensionLine(1, corner4, corner3, wallTransform, wallNormal, true); // Górna
        CreateDimensionLine(2, corner1, corner4, wallTransform, wallNormal, false); // Lewa
        CreateDimensionLine(3, corner2, corner3, wallTransform, wallNormal, false); // Prawa
    }

    //Tworzy pojedyncz¹ liniê wymiarow¹ z tekstem - oblicza kierunek i d³ugoœæ linii do krawêdzi œciany
    void CreateDimensionLine(int index, Vector3 start, Vector3 end, Transform wallTransform, Vector3 wallNormal, bool isHorizontal)
    {
        LineRenderer line = dimensionLines[index].GetComponent<LineRenderer>();
        TextMesh text = dimensionTexts[index];

        Vector3 midPoint = (start + end) * 0.5f;

        // Pobiera wymiary œciany w lokalnych wspó³rzêdnych
        MeshFilter meshFilter = currentWall.meshFilter;
        Bounds localBounds = meshFilter.sharedMesh.bounds;

        // Kierunek i d³ugoœæ linii
        Vector3 direction;
        float extensionLength;

        if (isHorizontal)
        {
            Vector3 localMid = wallTransform.InverseTransformPoint(midPoint);

            if (index == 0) 
            {
                direction = -wallTransform.up;
                // Oblicza odleg³oœæ od œrodka do do³u œciany
                extensionLength = Mathf.Abs(localMid.y - localBounds.min.y) * wallTransform.lossyScale.y;
            }
            else 
            {
                direction = wallTransform.up;
                // Oblicza odleg³oœæ od œrodka do góry œciany
                extensionLength = Mathf.Abs(localBounds.max.y - localMid.y) * wallTransform.lossyScale.y;
            }
        }
        else
        {
            Vector3 localMid = wallTransform.InverseTransformPoint(midPoint);

            if (index == 2) 
            {
                direction = -wallTransform.right;
                // Oblicza odleg³oœæ od œrodka do lewej krawêdzi
                extensionLength = Mathf.Abs(localMid.x - localBounds.min.x) * wallTransform.lossyScale.x;
            }
            else 
            {
                direction = wallTransform.right;
                // Oblicza odleg³oœæ od œrodka do prawej krawêdzi
                extensionLength = Mathf.Abs(localBounds.max.x - localMid.x) * wallTransform.lossyScale.x;
            }
        }

        // Punkt koñcowy linii
        Vector3 extensionPoint = midPoint + direction * extensionLength;

        line.positionCount = 2;
        line.SetPosition(0, midPoint);
        line.SetPosition(1, extensionPoint);

        // Ustawia tekst - w po³owie linii
        Vector3 textPosition = midPoint + direction * (extensionLength * 0.5f);

        if (!isHorizontal)
        {
            textPosition += wallTransform.up * 0.15f; 
        }

        text.transform.position = textPosition;

        // Rotacja tekstu
        if (Camera.main != null)
        {
            text.transform.LookAt(Camera.main.transform);
            text.transform.Rotate(0, 180, 0);
        }

        float lineLengthMM = extensionLength * 1000f;
        text.text = $"{lineLengthMM:F0} mm";
    }

    //Tworzy obiekt podgl¹du kursora - ¿ó³ta kulka i 4 linie z odleg³oœciami do krawêdzi œciany
    void CreateCursorPreview()
    {
        cursorPreviewObject = new GameObject("CursorPreview");
        cursorPreviewObject.transform.SetParent(transform);
        cursorPreviewObject.SetActive(false);

        cursorDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cursorDot.transform.SetParent(cursorPreviewObject.transform);
        cursorDot.transform.localScale = Vector3.one * 0.05f;
        cursorDot.GetComponent<Renderer>().material.color = Color.yellow;
        Destroy(cursorDot.GetComponent<Collider>());

        for (int i = 0; i < 4; i++)
        {
            GameObject lineObj = new GameObject($"CursorLine_{i}");
            lineObj.transform.SetParent(cursorPreviewObject.transform);

            LineRenderer line = lineObj.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = Color.cyan;
            line.endColor = Color.cyan;
            line.startWidth = 0.02f;
            line.endWidth = 0.02f;
            line.positionCount = 2;
            line.useWorldSpace = true;

            cursorLines[i] = line;

            GameObject textObj = new GameObject($"CursorText_{i}");
            textObj.transform.SetParent(cursorPreviewObject.transform);

            TextMesh textMesh = textObj.AddComponent<TextMesh>();
            textMesh.fontSize = 80;
            textMesh.characterSize = 0.015f;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.color = Color.cyan;

            cursorTexts[i] = textMesh;
        }
    }
    // Aktualizuje pozycjê kursora i wyœwietla odleg³oœci do granic œciany w milimetrach
    void UpdateCursorPreview(RaycastHit hit)
    {
        if (cursorPreviewObject == null || currentWall != null) return;

        WallData hitWall = walls.FirstOrDefault(w => w.wallObject.transform == hit.transform);
        if (hitWall == null)
        {
            cursorPreviewObject.SetActive(false);
            return;
        }

        cursorPreviewObject.SetActive(true);

        Transform wallTransform = hitWall.wallObject.transform;
        Vector3 wallNormal = -wallTransform.forward;
        float offset = 0.05f;

        // Pozycja kursora
        Vector3 cursorWorldPos = hit.point + wallNormal * offset;
        cursorDot.transform.position = cursorWorldPos;

        // Lokalna pozycja kursora
        Vector3 localCursorPos = wallTransform.InverseTransformPoint(hit.point);

        // Granice œciany
        Bounds bounds = hitWall.meshFilter.sharedMesh.bounds;

        // Oblicza odleg³oœci do granic
        float distToLeft = (localCursorPos.x - bounds.min.x) * wallTransform.lossyScale.x;
        float distToRight = (bounds.max.x - localCursorPos.x) * wallTransform.lossyScale.x;
        float distToBottom = (localCursorPos.y - bounds.min.y) * wallTransform.lossyScale.y;
        float distToTop = (bounds.max.y - localCursorPos.y) * wallTransform.lossyScale.y;

        // Punkty granic w œwiecie
        Vector3 leftBound = wallTransform.TransformPoint(new Vector3(bounds.min.x, localCursorPos.y, localCursorPos.z)) + wallNormal * offset;
        Vector3 rightBound = wallTransform.TransformPoint(new Vector3(bounds.max.x, localCursorPos.y, localCursorPos.z)) + wallNormal * offset;
        Vector3 bottomBound = wallTransform.TransformPoint(new Vector3(localCursorPos.x, bounds.min.y, localCursorPos.z)) + wallNormal * offset;
        Vector3 topBound = wallTransform.TransformPoint(new Vector3(localCursorPos.x, bounds.max.y, localCursorPos.z)) + wallNormal * offset;

        // Lewa linia
        cursorLines[0].SetPosition(0, cursorWorldPos);
        cursorLines[0].SetPosition(1, leftBound);
        cursorTexts[0].transform.position = (cursorWorldPos + leftBound) * 0.5f + wallTransform.up * 0.1f;
        cursorTexts[0].text = $"{distToLeft * 1000f:F0} mm";

        // Prawa linia
        cursorLines[1].SetPosition(0, cursorWorldPos);
        cursorLines[1].SetPosition(1, rightBound);
        cursorTexts[1].transform.position = (cursorWorldPos + rightBound) * 0.5f + wallTransform.up * 0.1f;
        cursorTexts[1].text = $"{distToRight * 1000f:F0} mm";

        // Dolna linia
        cursorLines[2].SetPosition(0, cursorWorldPos);
        cursorLines[2].SetPosition(1, bottomBound);
        cursorTexts[2].transform.position = (cursorWorldPos + bottomBound) * 0.5f;
        cursorTexts[2].text = $"{distToBottom * 1000f:F0} mm";

        // Górna linia
        cursorLines[3].SetPosition(0, cursorWorldPos);
        cursorLines[3].SetPosition(1, topBound);
        cursorTexts[3].transform.position = (cursorWorldPos + topBound) * 0.5f;
        cursorTexts[3].text = $"{distToTop * 1000f:F0} mm";

        // Rotacja tekstów do kamery
        if (Camera.main != null)
        {
            foreach (var text in cursorTexts)
            {
                text.transform.LookAt(Camera.main.transform);
                text.transform.Rotate(0, 180, 0);
            }
        }
    }
    void OnModeChanged(string newMode)
    {
        isCutModeEnabled = false;
        isW1ModeEnabled = false;

        if (newMode == "cut")
        {
            isCutModeEnabled = true;
            SetCollidersForAllQuadWalls(true);
        }
        else if (newMode == "w1")
        {
            isW1ModeEnabled = true;
            SetCollidersForAllQuadWalls(true);
        }
        else
        {
            SetCollidersForAllQuadWalls(false);
        }

        if (previewQuad != null)
        {
            previewQuad.SetActive(isW1ModeEnabled);
        }

    }
    //Obs³uguje tryb W1 w VR - raycast, podgl¹d okna/drzwi i tworzenie dziury po klikniêciu
    void HandleW1VR()
    {
        if (rightHandController == null)
        {
            if (Time.time - lastDebugTime > 1f)
            {
                Debug.LogError("Right Hand Controller jest NULL");
                lastDebugTime = Time.time;
            }
            return;
        }

        float selectValue = 0f;
        if (selectAction != null)
        {
            selectValue = selectAction.action.ReadValue<float>();
        }
        bool isSelectPressed = selectValue > 0.1f;

        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        bool hasHit = Physics.Raycast(ray, out RaycastHit hit, rayMaxDistance, raycastLayers);


        if (hasHit && hit.collider.CompareTag("QuadWall"))
        {
            ShowW1PreviewOnWall(hit);

            if (isSelectPressed && !wasSelectPressed)
            {
                Debug.Log(">>> [W1] PRZYCISK NACIŒNIÊTY! Tworzê dziurê.");
                CreateW1Hole(hit);
            }
        }
        else
        {
            HideW1Preview();
        }

        wasSelectPressed = isSelectPressed;
    }

    /// <summary>
    /// Tworzy dziurê w trybie W1 - okna/drzwi z automatycznym pozycjonowaniem
    /// Oblicza lokalne wspó³rzêdne na podstawie parametrów (szerokoœæ, wysokoœæ, wysokoœæ od pod³ogi)
    /// </summary>
    void CreateW1Hole(RaycastHit hit)
    {
        // Znajduje œcianê która zosta³a trafiona
        WallData hitWall = walls.FirstOrDefault(w => w.wallObject.transform == hit.transform);
        if (hitWall == null) return;

        // Oblicza pozycjê prostok¹ta na podstawie ustawieñ W1
        Vector3 previewPosition = CalculateW1PreviewPosition(hit.point, hit.normal, hit.transform);
        Vector3 localPreviewPosition = hitWall.wallObject.transform.InverseTransformPoint(previewPosition);

        // Oblicza lokalne wspó³rzêdne rogów prostok¹ta
        Vector3 wallScale = hitWall.wallObject.transform.lossyScale;
        float halfRectWidth = (rectangleWidth / wallScale.x) * 0.5f;
        float halfRectHeight = (rectangleHeight / wallScale.y) * 0.5f;

        Vector3 localStart = new Vector3(
            localPreviewPosition.x - halfRectWidth,
            localPreviewPosition.y - halfRectHeight,
            localPreviewPosition.z
        );

        Vector3 localEnd = new Vector3(
            localPreviewPosition.x + halfRectWidth,
            localPreviewPosition.y + halfRectHeight,
            localPreviewPosition.z
        );

        // tworzy dziurê u¿ywaj¹c istniej¹cej funkcji
        bool isDoor = DoorOrWindowPerfab.name.ToLower().Contains("door");
        CutRectangle(hitWall, localStart, localEnd, isDoor);
        GameObject createdDoor = CreateDoorInHoleCenter(hitWall, localStart, localEnd);

        // aktualizuje ostatni¹ akcjê Undo
        if (undoStack.Count > 0)
        {
            UndoAction lastAction = undoStack.Peek();
            lastAction.type = UndoAction.ActionType.W1;
            lastAction.doorObject = createdDoor;
        }

    }
    //Tworzy instancjê prefabu drzwi/okna w œrodku dziury i rejestruje w mapowaniu
    GameObject CreateDoorInHoleCenter(WallData wall, Vector3 localStart, Vector3 localEnd)
    {

        // Oblicza pozycjê
        float centerX = (localStart.x + localEnd.x) * 0.5f;
        float bottomY = Mathf.Min(localStart.y, localEnd.y);
        float centerZ = (localStart.z + localEnd.z) * 0.5f;

        Vector3 doorPosition = new Vector3(centerX, bottomY, centerZ);
        Vector3 worldPosition = wall.wallObject.transform.TransformPoint(doorPosition);

        GameObject doorCopy = Instantiate(DoorOrWindowPerfab);

        PrefabReference prefabRef = doorCopy.AddComponent<PrefabReference>();
        prefabRef.originalPrefabName = DoorOrWindowPerfab.name;

        doorCopy.name = $"Wood_Door_Copy_Hole_{wall.holes.Count}";

        // dodaje TAG "Door" lub "Window" w zale¿noœci od prefabu
        if (DoorOrWindowPerfab.name.ToLower().Contains("door"))
        {
            doorCopy.tag = "Door";
        }
        else if (DoorOrWindowPerfab.name.ToLower().Contains("window"))
        {
            doorCopy.tag = "Window";
        }

        doorCopy.transform.position = worldPosition;
        doorCopy.transform.rotation = wall.wallObject.transform.rotation;

        doorCopy.transform.Rotate(0f, -90f, 0f, Space.Self);


        if (wall.wallObject.transform.parent != null)
        {
            doorCopy.transform.SetParent(wall.wallObject.transform.parent, true);
        }

        doorWindowToHole[doorCopy] = (wall, wall.holes.Count - 1);

        return doorCopy;
    }

    //Wyœwietla podgl¹d prostok¹ta W1 na œcianie wraz z liniami wymiarowymi
    void ShowW1PreviewOnWall(RaycastHit hit)
    {
        if (previewQuad == null) return;

        Vector3 hitPoint = hit.point;
        Vector3 wallNormal = hit.normal;
        Vector3 previewPosition = CalculateW1PreviewPosition(hitPoint, wallNormal, hit.transform);

        previewQuad.transform.position = previewPosition + wallNormal * distanceFromWall;
        previewQuad.transform.rotation = Quaternion.LookRotation(wallNormal);

        if (!previewQuad.activeInHierarchy)
        {
            previewQuad.SetActive(true);
        }

        UpdateW1DimensionLines(hit);
    }
    //Rejestruje drzwi/okno w mapowaniu do dziury - znajduje najbli¿sz¹ dziurê po pozycji
    public void RegisterDoorOrWindow(GameObject doorOrWindow, Vector3 doorPosition)
    {

        WallData closestWall = null;
        int closestHoleIndex = -1;
        float closestDistance = float.MaxValue;

        foreach (var wall in walls)
        {
            if (wall.holes.Count == 0) continue;

            for (int i = 0; i < wall.holes.Count; i++)
            {
                var hole = wall.holes[i];

                Vector3 localCenter = (hole.start + hole.end) * 0.5f;
                Vector3 worldCenter = wall.wallObject.transform.TransformPoint(localCenter);

                float distance = Vector3.Distance(doorPosition, worldCenter);

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestWall = wall;
                    closestHoleIndex = i;
                }
            }
        }

        if (closestWall != null && closestHoleIndex >= 0)
        {
            doorWindowToHole[doorOrWindow] = (closestWall, closestHoleIndex);
        }
        else
        {
            Debug.LogWarning($"Nie znaleziono odpowiedniej dziury dla {doorOrWindow.name}");
        }
    }
    //Usuwa drzwi/okno wraz z dziur¹ z œciany g³ównej i sparowanej, aktualizuje mapowania
    public void RemoveDoorOrWindow(GameObject doorOrWindow)
    {
        if (!doorWindowToHole.ContainsKey(doorOrWindow))
        {
            Debug.LogWarning($"Nie znaleziono mapowania dla {doorOrWindow.name}");
            return;
        }

        var (wall, holeIndex) = doorWindowToHole[doorOrWindow];

        if (wall == null || holeIndex < 0 || holeIndex >= wall.holes.Count)
        {
            doorWindowToHole.Remove(doorOrWindow);
            return;
        }

        if (wall.pairedWall != null)
        {
            for (int i = 0; i < wall.pairedWall.holes.Count; i++)
            {
                var h = wall.pairedWall.holes[i];
            }
        }

        // Pobiera wspó³rzêdne dziury przed usuniêciem
        var hole = wall.holes[holeIndex];
        Vector3 holeStart = hole.start;
        Vector3 holeEnd = hole.end;

        // Usuwa z parowanej œciany przed usuniêciem z g³ównej œciany
        if (wall.pairedWall != null)
        {
            // Oblicza lustrzane wspó³rzêdne
            Vector3 mirroredStart = new Vector3(-holeStart.x, holeStart.y, holeStart.z);
            Vector3 mirroredEnd = new Vector3(-holeEnd.x, holeEnd.y, holeEnd.z);

            // Znajduje dziurê o tych wspó³rzêdnych w parowanej œcianie
            int pairedHoleIndex = -1;
            for (int i = 0; i < wall.pairedWall.holes.Count; i++)
            {
                var pairedHole = wall.pairedWall.holes[i];

                // Sprawdza czy to ta sama dziura (z tolerancj¹ 0.01)
                if (Vector3.Distance(pairedHole.start, mirroredStart) < 0.01f &&
                    Vector3.Distance(pairedHole.end, mirroredEnd) < 0.01f)
                {
                    pairedHoleIndex = i;
                    break;
                }
            }

            if (pairedHoleIndex >= 0)
            {
                Debug.Log($"Znaleziono parowan¹ dziurê na indeksie {pairedHoleIndex}");
                wall.pairedWall.holes.RemoveAt(pairedHoleIndex);
                RebuildMeshWithHoles(wall.pairedWall);

                // Aktualizacja mapowania w parowanej œcianie
                UpdateDoorWindowMappingsAfterRemoval(wall.pairedWall, pairedHoleIndex);
            }
            else
            {
                Debug.LogWarning($"Nie znaleziono parowanej dziury dla {doorOrWindow.name}");
            }
        }

        // Usuwa dziurê z g³ównej œciany
        wall.holes.RemoveAt(holeIndex);

        // Znajduje i usuwa powi¹zane ramki
        string floorPattern = $"Hole{holeIndex + 1}";
        List<GameObject> floorsToRemove = new List<GameObject>();

        foreach (var floor in floorObjects)
        {
            if (floor != null && floor.name.Contains(floorPattern))
            {
                floorsToRemove.Add(floor);
            }
        }

        foreach (var floor in floorsToRemove)
        {
            floorObjects.Remove(floor);
            Destroy(floor);
            Debug.Log($"Usuniêto ramke: {floor.name}");
        }


        for (int i = 0; i < wall.holes.Count; i++)
        {
            var h = wall.holes[i];
            Debug.Log($"  Pozosta³a dziura #{i}: start={h.start}, end={h.end}");
        }
        // Przebudowuje mesh g³ównej œciany
        RebuildMeshWithHoles(wall);

        // Aktualizuje mapowania dla g³ównej œciany
        UpdateDoorWindowMappingsAfterRemoval(wall, holeIndex);

        doorWindowToHole.Remove(doorOrWindow);

        // Usuwa sam obiekt drzwi/okna
        Destroy(doorOrWindow);

        Debug.Log($"Usuniêto drzwi/okno i dziurê #{holeIndex}");
    }

    //Aktualizuje indeksy dziur w mapowaniu po usuniêciu dziury (przesuniêcie o -1)
    void UpdateDoorWindowMappingsAfterRemoval(WallData wall, int removedHoleIndex)
    {
        // Aktualizuje mapowania dla pozosta³ych drzwi/okien w tej œcianie
        // (wszystkie dziury o wy¿szym indeksie maj¹ teraz indeks o 1 mniejszy)
        List<GameObject> keysToUpdate = new List<GameObject>();

        foreach (var kvp in doorWindowToHole)
        {
            if (kvp.Value.wall == wall && kvp.Value.Item2 > removedHoleIndex)
            {
                keysToUpdate.Add(kvp.Key);
            }
        }

        foreach (var key in keysToUpdate)
        {
            var (w, idx) = doorWindowToHole[key];
            doorWindowToHole[key] = (w, idx - 1);
            Debug.Log($"Zaktualizowano mapowanie dla {key.name}: indeks {idx} -> {idx - 1}");
        }
    }

    //Oblicza pozycjê podgl¹du W1 na œcianie uwzglêdniaj¹c heightFromGround i ograniczenia do granic
    Vector3 CalculateW1PreviewPosition(Vector3 hitPoint, Vector3 wallNormal, Transform wallTransform)
    {
        // Przekszta³ca punkt trafienia na lokalne wspó³rzêdne œciany
        Vector3 localHitPoint = wallTransform.InverseTransformPoint(hitPoint);

        // Pobiera rzeczywist¹ skalê œciany
        Vector3 wallScale = wallTransform.lossyScale;

        // Oblicza rzeczywiste lokalne granice
        float wallLeft = -0.5f;
        float wallRight = 0.5f;
        float wallBottom = -0.5f;
        float wallTop = 0.5f;

        float wallHeight = wallTop - wallBottom;
        float localY = wallBottom + (heightFromGround / (wallScale.y * wallHeight)) * wallHeight;

        float halfRectHeight = (rectangleHeight / wallScale.y) * 0.5f;
        localY = Mathf.Clamp(localY, wallBottom + halfRectHeight, wallTop - halfRectHeight);

        float halfRectWidth = (rectangleWidth / wallScale.x) * 0.5f;
        float localX = Mathf.Clamp(localHitPoint.x, wallLeft + halfRectWidth, wallRight - halfRectWidth);

        // Przekszta³ca z powrotem na wspó³rzêdne œwiatowe
        Vector3 localPreviewPosition = new Vector3(localX, localY, localHitPoint.z);
        Vector3 worldPosition = wallTransform.TransformPoint(localPreviewPosition);

        return worldPosition;
    }
    //Ukrywa podgl¹d prostok¹ta W1 i jego linie wymiarowe
    void HideW1Preview()
    {
        if (previewQuad != null && previewQuad.activeInHierarchy)
        {
            previewQuad.SetActive(false);
        }

        for (int i = 0; i < 4; i++)
        {
            if (w1DimensionLines[i] != null)
            {
                w1DimensionLines[i].GetComponent<LineRenderer>().positionCount = 0;
            }
        }
    }

    // Tworzy prostok¹t podgl¹du

    void CreatePreviewQuad()
    {
        previewQuad = new GameObject("W1_Preview_Quad");

        MeshFilter meshFilter = previewQuad.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = previewQuad.AddComponent<MeshRenderer>();

        meshFilter.mesh = CreateQuadMesh();

        meshRenderer.material = previewMaterial;

        // Ustawia skalê na podstawie wymiarów
        previewQuad.transform.localScale = new Vector3(rectangleWidth, rectangleHeight, 1f);

        previewQuad.SetActive(false);


        for (int i = 0; i < 4; i++)
        {
            // Linia wymiarowa
            GameObject dimLineObj = new GameObject($"W1_DimensionLine_{i}");
            dimLineObj.transform.SetParent(previewQuad.transform);

            LineRenderer dimLine = dimLineObj.AddComponent<LineRenderer>();
            dimLine.material = new Material(Shader.Find("Sprites/Default"));
            dimLine.startColor = Color.white;
            dimLine.endColor = Color.white;
            dimLine.startWidth = 0.02f;
            dimLine.endWidth = 0.02f;
            dimLine.positionCount = 0;
            dimLine.useWorldSpace = true;

            w1DimensionLines[i] = dimLineObj;

            // Tekst z wymiarem
            GameObject textObj = new GameObject($"W1_DimensionText_{i}");
            textObj.transform.SetParent(previewQuad.transform);

            TextMesh textMesh = textObj.AddComponent<TextMesh>();
            textMesh.fontSize = 100;
            textMesh.characterSize = 0.02f;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.color = Color.black;

            w1DimensionTexts[i] = textMesh;
        }
    }
    //Aktualizuje linie wymiarowe dla podgl¹du W1 odleg³oœci od krawêdzi œciany
    void UpdateW1DimensionLines(RaycastHit hit)
    {
        if (w1DimensionLines[0] == null || previewQuad == null) return;

        WallData hitWall = walls.FirstOrDefault(w => w.wallObject.transform == hit.transform);
        if (hitWall == null) return;

        Transform wallTransform = hitWall.wallObject.transform;
        Vector3 wallNormal = -wallTransform.forward;

        // Pozycja preview quada
        Vector3 previewPosition = CalculateW1PreviewPosition(hit.point, wallNormal, hit.transform);
        Vector3 localPreviewPosition = wallTransform.InverseTransformPoint(previewPosition);

        // Oblicza lokalne granice preview quada
        Vector3 wallScale = wallTransform.lossyScale;
        float halfRectWidth = (rectangleWidth / wallScale.x) * 0.5f;
        float halfRectHeight = (rectangleHeight / wallScale.y) * 0.5f;

        float minX = localPreviewPosition.x - halfRectWidth;
        float maxX = localPreviewPosition.x + halfRectWidth;
        float minY = localPreviewPosition.y - halfRectHeight;
        float maxY = localPreviewPosition.y + halfRectHeight;
        float z = localPreviewPosition.z;

        // Rogi w lokalnych wspó³rzêdnych
        Vector3 localCorner1 = new Vector3(minX, minY, z); // Lewy dolny
        Vector3 localCorner2 = new Vector3(maxX, minY, z); // Prawy dolny
        Vector3 localCorner3 = new Vector3(maxX, maxY, z); // Prawy górny
        Vector3 localCorner4 = new Vector3(minX, maxY, z); // Lewy górny

        float offset = 0.05f;
        Vector3 corner1 = wallTransform.TransformPoint(localCorner1) + wallNormal * offset;
        Vector3 corner2 = wallTransform.TransformPoint(localCorner2) + wallNormal * offset;
        Vector3 corner3 = wallTransform.TransformPoint(localCorner3) + wallNormal * offset;
        Vector3 corner4 = wallTransform.TransformPoint(localCorner4) + wallNormal * offset;

        // Tworzy linie wymiarowe
        CreateW1DimensionLine(0, corner1, corner2, wallTransform, wallNormal, true, hitWall);  // Dolna
        CreateW1DimensionLine(1, corner4, corner3, wallTransform, wallNormal, true, hitWall);  // Górna
        CreateW1DimensionLine(2, corner1, corner4, wallTransform, wallNormal, false, hitWall); // Lewa
        CreateW1DimensionLine(3, corner2, corner3, wallTransform, wallNormal, false, hitWall); // Prawa
    }
    //Tworzy pojedyncz¹ liniê wymiarow¹ dla podgl¹du W1
    void CreateW1DimensionLine(int index, Vector3 start, Vector3 end, Transform wallTransform, Vector3 wallNormal, bool isHorizontal, WallData wall)
    {
        LineRenderer line = w1DimensionLines[index].GetComponent<LineRenderer>();
        TextMesh text = w1DimensionTexts[index];

        Vector3 midPoint = (start + end) * 0.5f;
        MeshFilter meshFilter = wall.meshFilter;
        Bounds localBounds = meshFilter.sharedMesh.bounds;

        Vector3 direction;
        float extensionLength;

        if (isHorizontal)
        {
            Vector3 localMid = wallTransform.InverseTransformPoint(midPoint);
            if (index == 0) // Dolna
            {
                direction = -wallTransform.up;
                extensionLength = Mathf.Abs(localMid.y - localBounds.min.y) * wallTransform.lossyScale.y;
            }
            else // Górna
            {
                direction = wallTransform.up;
                extensionLength = Mathf.Abs(localBounds.max.y - localMid.y) * wallTransform.lossyScale.y;
            }
        }
        else
        {
            Vector3 localMid = wallTransform.InverseTransformPoint(midPoint);
            if (index == 2) // Lewa
            {
                direction = -wallTransform.right;
                extensionLength = Mathf.Abs(localMid.x - localBounds.min.x) * wallTransform.lossyScale.x;
            }
            else // Prawa
            {
                direction = wallTransform.right;
                extensionLength = Mathf.Abs(localBounds.max.x - localMid.x) * wallTransform.lossyScale.x;
            }
        }

        Vector3 extensionPoint = midPoint + direction * extensionLength;

        line.positionCount = 2;
        line.SetPosition(0, midPoint);
        line.SetPosition(1, extensionPoint);

        Vector3 textPosition = midPoint + direction * (extensionLength * 0.5f);
        if (!isHorizontal)
        {
            textPosition += wallTransform.up * 0.15f;
        }

        text.transform.position = textPosition;

        if (Camera.main != null)
        {
            text.transform.LookAt(Camera.main.transform);
            text.transform.Rotate(0, 180, 0);
        }

        float lineLengthMM = extensionLength * 1000f;
        text.text = $"{lineLengthMM:F0} mm";
    }
    Mesh CreateQuadMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "Preview_Quad_Mesh";

        // Wierzcho³ki prostok¹ta
        Vector3[] vertices = new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, 0f), // Lewy dolny
            new Vector3(0.5f, -0.5f, 0f),  // Prawy dolny
            new Vector3(0.5f, 0.5f, 0f),   // Prawy górny
            new Vector3(-0.5f, 0.5f, 0f)   // Lewy górny
        };

        // Trójk¹ty 
        int[] triangles = new int[]
        {
            0, 1, 2,
            0, 2, 3
        };

        // UV mapping
        Vector2[] uv = new Vector2[]
        {
            new Vector2(0, 0),
            new Vector2(1, 0),
            new Vector2(1, 1),
            new Vector2(0, 1)
        };

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uv;

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }

    void CreatePreviewMaterial()
    {
        previewMaterial = new Material(Shader.Find("Standard"));
        previewMaterial.color = previewColor;

        previewMaterial.SetFloat("_Mode", 2);
        previewMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        previewMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        previewMaterial.SetInt("_ZWrite", 0);
        previewMaterial.DisableKeyword("_ALPHATEST_ON");
        previewMaterial.EnableKeyword("_ALPHABLEND_ON");
        previewMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        previewMaterial.renderQueue = 3000;

        Color color = previewColor;
        color.a = 0.7f; 
        previewMaterial.color = color;

    }
    //Obs³uguje tryb Cut w VR przeci¹ganie prostok¹ta na œcianie metod¹ drag and drop
    void HandleCutVR()
    {
        if (rightHandController == null)
        {
            if (Time.time - lastDebugTime > 1f)
            {
                lastDebugTime = Time.time;
            }
            return;
        }

        float selectValue = 0f;
        if (selectAction != null)
        {
            selectValue = selectAction.action.ReadValue<float>();
        }
        bool isSelectPressed = selectValue > 0.1f;


        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        bool hasHit = Physics.Raycast(ray, out RaycastHit hit, rayMaxDistance, raycastLayers);


        if (!isDragging && hasHit && hit.collider.CompareTag("QuadWall"))
        {
            UpdateCursorPreview(hit);
        }
        else
        {
            if (cursorPreviewObject != null)
                cursorPreviewObject.SetActive(false);
        }
        if (isSelectPressed && !wasSelectPressed)
        {
            if (hasHit)
            {
                WallData hitWall = walls.FirstOrDefault(w => w.wallObject.transform == hit.transform);
                if (hitWall != null)
                {
                    isDragging = true;
                    currentWall = hitWall;
                    dragStart = currentWall.wallObject.transform.InverseTransformPoint(hit.point);

                    if (cutFrameObject != null)
                    {
                        cutFrameObject.SetActive(true);
                    }
                }
            }
        }

        // Podczas przeciagania kursora aktualizuje ramkê
        if (isDragging && hasHit && currentWall != null)
        {
            if (hit.transform == currentWall.wallObject.transform)
            {
                dragEnd = currentWall.wallObject.transform.InverseTransformPoint(hit.point);
                UpdateCutFrameVisuals();
            }
        }
        // Puszczenie koniec przeciagania
        if (!isSelectPressed && wasSelectPressed)
        {
            if (isDragging && hasHit && currentWall != null)
            {
                if (hit.transform == currentWall.wallObject.transform)
                {
                    dragEnd = currentWall.wallObject.transform.InverseTransformPoint(hit.point);
                    CutRectangle(currentWall, dragStart, dragEnd);
                }
            }

            // Ukrywa ramkê
            if (cutFrameObject != null)
            {
                cutFrameObject.SetActive(false);
                for (int i = 0; i < 4; i++)
                {
                    if (dimensionLines[i] != null)
                    {
                        dimensionLines[i].GetComponent<LineRenderer>().positionCount = 0;
                    }
                }
            }


            isDragging = false;
            currentWall = null;
        }

        wasSelectPressed = isSelectPressed;
    }

    //W³¹cza/wy³¹cza tryb Cut i zarz¹dza colliderami oraz podgl¹dem
    public void SetCutMode(bool enabled)
    {
        isCutModeEnabled = enabled;
        isW1ModeEnabled = false; 

        Debug.Log($"Cut mode {(enabled ? "ENABLED" : "DISABLED")}");
        SetCollidersForAllQuadWalls(enabled);

        if (previewQuad != null)
            previewQuad.SetActive(false);
    }
    //W³¹cza/wy³¹cza tryb W1 i zarz¹dza colliderami oraz podgl¹dem
    public void SetW1Mode(bool enabled)
    {
        isW1ModeEnabled = enabled;
        isCutModeEnabled = false; 

        Debug.Log($"W1 mode {(enabled ? "ENABLED" : "DISABLED")}");
        SetCollidersForAllQuadWalls(enabled);

        if (previewQuad != null)
            previewQuad.SetActive(enabled);
    }
    //Publiczna metoda do aktywacji trybu Cut (wywo³ywana przez przyciski UI)
    public void ActivateCutMode()
    {
        isCutModeEnabled = true;
        isW1ModeEnabled = false;
        Debug.Log("Cut mode AKTYWOWANY");
        SetCollidersForAllQuadWalls(true);
    }
    //Publiczna metoda do aktywacji trybu W1 (wywo³ywana przez przyciski UI)
    public void ActivateW1Mode()
    {
        isW1ModeEnabled = true;
        isCutModeEnabled = false;
        Debug.Log("W1 mode AKTYWOWANY");
        SetCollidersForAllQuadWalls(true);

        if (previewQuad != null)
            previewQuad.SetActive(true);
    }
    //Wy³¹cza wszystkie tryby QuadWallManager i ukrywa wizualizacje
    public void DeactivateAllModes()
    {
        isCutModeEnabled = false;
        isW1ModeEnabled = false;
        Debug.Log("Wszystkie tryby QuadWallManager WY£¥CZONE");

        if (previewQuad != null)
            previewQuad.SetActive(false);

        if (isDragging)
        {
            isDragging = false;
            currentWall = null;
        }
        if (cutFrameObject != null)
        {
            cutFrameObject.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                if (dimensionLines[i] != null)
                {
                    dimensionLines[i].GetComponent<LineRenderer>().positionCount = 0;
                }
            }
        }
    }
    //Sprawdza kolizje krawêdzi ramki Cut z granicami œciany i zmienia kolor na czerwony
    void UpdateFrameEdgeColors()
    {
        if (currentWall == null || cutFrameLines[0] == null) return;

        Transform wallTransform = currentWall.wallObject.transform;
        Bounds bounds = currentWall.meshFilter.sharedMesh.bounds;

        // Przekszta³ca punkty ramki na lokalne wspó³rzêdne
        float minX = Mathf.Min(dragStart.x, dragEnd.x);
        float maxX = Mathf.Max(dragStart.x, dragEnd.x);
        float minY = Mathf.Min(dragStart.y, dragEnd.y);
        float maxY = Mathf.Max(dragStart.y, dragEnd.y);

        float threshold = 0.01f; // Próg kolizji (1cm)

     
        // Dolna krawêdŸ (index 0)
        bool bottomCollision = Mathf.Abs(minY - bounds.min.y) < threshold;
        UpdateLineColor(cutFrameLines[0], bottomCollision ? Color.red : cutFrameColor);

        // Górna krawêdŸ (index 2)
        bool topCollision = Mathf.Abs(maxY - bounds.max.y) < threshold;
        UpdateLineColor(cutFrameLines[2], topCollision ? Color.red : cutFrameColor);

        // Lewa krawêdŸ (index 3)
        bool leftCollision = Mathf.Abs(minX - bounds.min.x) < threshold;
        UpdateLineColor(cutFrameLines[3], leftCollision ? Color.red : cutFrameColor);

        // Prawa krawêdŸ (index 1)
        bool rightCollision = Mathf.Abs(maxX - bounds.max.x) < threshold;
        UpdateLineColor(cutFrameLines[1], rightCollision ? Color.red : cutFrameColor);
    }

    void UpdateLineColor(LineRenderer line, Color color)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(color, 0.0f), new GradientColorKey(color, 1.0f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) }
        );
        line.colorGradient = gradient;
    }
    //Aktualizuje pozycje linii ramki Cut na podstawie dragStart i dragEnd w czasie rzeczywistym
    void UpdateCutFrameVisuals()
    {
        if (cutFrameLines[0] == null || currentWall == null) return;

        //  transform œciany
        Transform wallTransform = currentWall.wallObject.transform;

        // Normalna œciany 
        Vector3 wallNormal = -wallTransform.forward;
        // Offset od œciany
        float offset = 0.05f; 

        // Oblicza minimalne i maksymalne wspó³rzêdne lokalne 
        float minX = Mathf.Min(dragStart.x, dragEnd.x);
        float maxX = Mathf.Max(dragStart.x, dragEnd.x);
        float minY = Mathf.Min(dragStart.y, dragEnd.y);
        float maxY = Mathf.Max(dragStart.y, dragEnd.y);
        float z = dragStart.z; 

        //  4 rogi w lokalnych wspó³rzêdnych
        Vector3 localCorner1 = new Vector3(minX, minY, z);
        Vector3 localCorner2 = new Vector3(maxX, minY, z);
        Vector3 localCorner3 = new Vector3(maxX, maxY, z);
        Vector3 localCorner4 = new Vector3(minX, maxY, z);

        // Przekszta³ca na wspó³rzêdne œwiatowe
        Vector3 corner1 = wallTransform.TransformPoint(localCorner1) + wallNormal * offset;
        Vector3 corner2 = wallTransform.TransformPoint(localCorner2) + wallNormal * offset;
        Vector3 corner3 = wallTransform.TransformPoint(localCorner3) + wallNormal * offset;
        Vector3 corner4 = wallTransform.TransformPoint(localCorner4) + wallNormal * offset;

        // Ustawia pozycje linii (tworz¹c prostok¹t)
        // Dolna linia
        cutFrameLines[0].SetPosition(0, corner1);
        cutFrameLines[0].SetPosition(1, corner2);

        // Prawa linia
        cutFrameLines[1].SetPosition(0, corner2);
        cutFrameLines[1].SetPosition(1, corner3);

        // Górna linia
        cutFrameLines[2].SetPosition(0, corner3);
        cutFrameLines[2].SetPosition(1, corner4);

        // Lewa linia
        cutFrameLines[3].SetPosition(0, corner4);
        cutFrameLines[3].SetPosition(1, corner1);

        // Sprawdza kolizje krawêdzi z granicami œciany
        UpdateFrameEdgeColors();
        UpdateDimensionLines();
    }
    //Ustawia wymiary prostok¹ta W1 (szerokoœæ i wysokoœæ)
    public void SetRectangleDimensions(float width, float height)
    {
        rectangleWidth = width;
        rectangleHeight = height;

        if (previewQuad != null)
        {
            previewQuad.transform.localScale = new Vector3(rectangleWidth, rectangleHeight, 1f);
        }

    }
    // Ustawia wysokoœæ umieszczania prostok¹ta W1 od pod³ogi
    public void SetHeightFromGround(float height)
    {
        heightFromGround = height;
    }
    //Zmienia kolor materia³u podgl¹du W1
    public void SetPreviewColor(Color color)
    {
        previewColor = color;
        if (previewMaterial != null)
        {
            color.a = 0.7f; 
            previewMaterial.color = color;
        }
    }
    //Sprawdza czy w scenie pojawi³y siê nowe œciany z tagiem QuadWall i je rejestruje
    void CheckForNewWalls()
    {
        // Znajduje wszystkie obiekty z tagiem "QuadWall"
        GameObject[] allWallObjects = GameObject.FindGameObjectsWithTag("QuadWall");

        // Sprawdza które œciany ju¿ s¹ zarejestrowane
        HashSet<GameObject> existingWalls = new HashSet<GameObject>();
        foreach (var wall in walls)
        {
            if (wall.wallObject != null)
                existingWalls.Add(wall.wallObject);
        }

        // Znajduje nowe œciany
        List<GameObject> newWalls = new List<GameObject>();
        foreach (GameObject wallObj in allWallObjects)
        {
            if (!existingWalls.Contains(wallObj))
            {
                newWalls.Add(wallObj);
            }
        }

        // Dodaje nowe œciany
        if (newWalls.Count > 0)
        {
            SetupNewWalls(newWalls);
        }

        // Usuwa œciany które zosta³y usuniête ze sceny
        CleanupDestroyedWalls();
    }
    //Konfiguruje nowo znalezione œciany dodaje komponenty, tworzy WallData i sprawdza parowanie
    void SetupNewWalls(List<GameObject> newWallObjects)
    {
        // Grupuje nowe œciany wed³ug ich rodzica WallQuadTest
        Dictionary<Transform, List<WallData>> newWallGroups = new Dictionary<Transform, List<WallData>>();
        List<WallData> newWallsData = new List<WallData>();

        foreach (GameObject wallObj in newWallObjects)
        {
            // Sprawdza czy obiekt ma wymagane komponenty
            MeshFilter meshFilter = wallObj.GetComponent<MeshFilter>();
            if (meshFilter == null)
            {
                continue;
            }

            if (wallObj.GetComponent<MeshRenderer>() == null)
            {
                wallObj.AddComponent<MeshRenderer>();
            }

            if (wallObj.GetComponent<MeshCollider>() == null)
            {
                MeshCollider mc = wallObj.AddComponent<MeshCollider>();
                mc.sharedMesh = meshFilter.mesh;
            }

            // Znajduje rodzica WallQuadTest
            Transform parent = wallObj.transform.parent;
            GameObject parentWallQuadTest = null;
            if (parent != null && parent.name.Contains("WallQuadTest"))
            {
                parentWallQuadTest = parent.gameObject;
            }

            WallData wallData = new WallData
            {
                wallObject = wallObj,
                meshFilter = meshFilter,
                parentWallQuadTest = parentWallQuadTest
            };

            SetupLineRenderer(wallData);
            GenerateWireframePoints(wallData);
            wallData.lineRenderer.enabled = false;

            newWallsData.Add(wallData);
            walls.Add(wallData);

            // Grupuje wed³ug rodzica dla póŸniejszego parowania
            if (parentWallQuadTest != null)
            {
                if (!newWallGroups.ContainsKey(parent))
                    newWallGroups[parent] = new List<WallData>();
                newWallGroups[parent].Add(wallData);
            }

            Debug.Log($"Dodano now¹ œcianê: {wallObj.name}");
        }

        // Sprawdza parowanie dla nowych œcian
        CheckPairingForNewWalls(newWallGroups);

        Debug.Log($"Skonfigurowano {newWallsData.Count} nowych œcian");
    }

    //Sparowuje nowe œciany QuadFront z QuadBack w ramach tego samego rodzica
    void CheckPairingForNewWalls(Dictionary<Transform, List<WallData>> newWallGroups)
    {
        // Sprawdza parowanie w nowych grupach
        foreach (var group in newWallGroups)
        {
            var groupWalls = group.Value;
            WallData quadRight = groupWalls.FirstOrDefault(w => w.wallObject.name.Contains("QuadRight"));
            WallData quadLeft = groupWalls.FirstOrDefault(w => w.wallObject.name.Contains("QuadLeft"));

            if (quadRight != null && quadLeft != null)
            {
                quadRight.pairedWall = quadLeft;
                quadLeft.pairedWall = quadRight;
                Debug.Log($"Sparowano nowe œciany: {quadRight.wallObject.name} z {quadLeft.wallObject.name}");
            }
        }

        // Sprawdza czy nowe œciany mog¹ byæ sparowane z istniej¹cymi
        foreach (var group in newWallGroups)
        {
            Transform parentTransform = group.Key;
            var newGroupWalls = group.Value;

            // Znajduje wszystkie œciany z tego samego rodzica (w³¹czaj¹c stare)
            var allWallsInGroup = walls.Where(w => w.parentWallQuadTest != null &&
                                                 w.parentWallQuadTest.transform == parentTransform).ToList();

            WallData quadRight = allWallsInGroup.FirstOrDefault(w => w.wallObject.name.Contains("QuadFront"));
            WallData quadLeft = allWallsInGroup.FirstOrDefault(w => w.wallObject.name.Contains("QuadBack"));

            if (quadRight != null && quadLeft != null &&
                (quadRight.pairedWall == null || quadLeft.pairedWall == null))
            {
                quadRight.pairedWall = quadLeft;
                quadLeft.pairedWall = quadRight;
            }
        }
    }
    //Usuwa z listy œciany które zosta³y zniszczone i czyœci niewa¿ne parowania
    void CleanupDestroyedWalls()
    {
        // Usuwa z listy œciany które zosta³y zniszczone
        var wallsToRemove = walls.Where(w => w.wallObject == null).ToList();

        foreach (var wallToRemove in wallsToRemove)
        {
            walls.Remove(wallToRemove);
        }

        // Sprawdza czy parowane œciany nadal istniej¹
        foreach (var wall in walls)
        {
            if (wall.pairedWall != null && wall.pairedWall.wallObject == null)
            {
                wall.pairedWall = null;
            }
        }
    }
    //W³¹cza/wy³¹cza automatyczne wykrywanie nowych œcian
    public void SetDynamicDetection(bool enabled)
    {
        enableDynamicDetection = enabled;
    }
    //Ustawia interwa³ sprawdzania nowych œcian
    public void SetDetectionInterval(float interval)
    {
        detectionInterval = Mathf.Max(0.1f, interval);
    }

    // Metoda do rêcznego wymuszenia sprawdzenia nowych œcian
    public void ForceCheckForNewWalls()
    {
        CheckForNewWalls();
    }
    //Znajduje wszystkie œciany QuadWall w scenie przy starcie i konfiguruje komponenty
    void FindAndSetupWalls()
    {
        // Znajduje wszystkie obiekty z tagiem "QuadWall"
        GameObject[] wallObjects = GameObject.FindGameObjectsWithTag("QuadWall");

        walls.Clear();

        // Grupuje œciany wed³ug ich rodzica WallQuadTest
        Dictionary<Transform, List<WallData>> wallGroups = new Dictionary<Transform, List<WallData>>();

        foreach (GameObject wallObj in wallObjects)
        {
            // Sprawdza czy obiekt ma wymagane komponenty
            MeshFilter meshFilter = wallObj.GetComponent<MeshFilter>();
            if (meshFilter == null)
            {
                Debug.LogError($"Obiekt {wallObj.name} nie ma MeshFilter!");
                continue;
            }

            if (wallObj.GetComponent<MeshRenderer>() == null)
            {
                wallObj.AddComponent<MeshRenderer>();
            }

            if (wallObj.GetComponent<MeshCollider>() == null)
            {
                MeshCollider mc = wallObj.AddComponent<MeshCollider>();
                mc.sharedMesh = meshFilter.mesh;
            }

            Transform parent = wallObj.transform.parent;
            GameObject parentWallQuadTest = null;
            if (parent != null && parent.name.Contains("WallQuadTest"))
            {
                parentWallQuadTest = parent.gameObject;
            }

            WallData wallData = new WallData
            {
                wallObject = wallObj,
                meshFilter = meshFilter,
                parentWallQuadTest = parentWallQuadTest
            };

            SetupLineRenderer(wallData);
            GenerateWireframePoints(wallData);
            wallData.lineRenderer.enabled = false;

            walls.Add(wallData);

            // Grupuje wed³ug rodzica
            if (parentWallQuadTest != null)
            {
                if (!wallGroups.ContainsKey(parent))
                    wallGroups[parent] = new List<WallData>();
                wallGroups[parent].Add(wallData);
            }
        }

        foreach (var group in wallGroups)
        {
            var groupWalls = group.Value;
            WallData quadRight = groupWalls.FirstOrDefault(w => w.wallObject.name.Contains("QuadFront"));
            WallData quadLeft = groupWalls.FirstOrDefault(w => w.wallObject.name.Contains("QuadBack"));

            if (quadRight != null && quadLeft != null)
            {
                quadRight.pairedWall = quadLeft;
                quadLeft.pairedWall = quadRight;
                Debug.Log($"Sparowano {quadRight.wallObject.name} z {quadLeft.wallObject.name}");
            }
        }

    }

    // Metoda do w³¹czania/wy³¹czania colliderów dla wszystkich œcian QuadWall
    public void SetCollidersForAllQuadWalls(bool enabled)
    {
        // Ustawia collidery dla œcian w liœcie
        foreach (var wall in walls)
        {
            if (wall.wallObject != null)
            {
                MeshCollider mc = wall.wallObject.GetComponent<MeshCollider>();
                if (mc != null)
                {
                    mc.enabled = enabled;
                }
            }
        }

        // Dodatkowo znajduje wszystkie obiekty z tagiem QuadWall i ustawia ich collidery
        // (na wypadek gdyby by³y œciany nie zarejestrowane wliœcie)
        GameObject[] allQuadWalls = GameObject.FindGameObjectsWithTag("QuadWall");
        foreach (GameObject wallObj in allQuadWalls)
        {
            MeshCollider mc = wallObj.GetComponent<MeshCollider>();
            if (mc != null)
            {
                mc.enabled = enabled;
            }
        }

        Debug.Log($"Ustawiono MeshCollider.enabled = {enabled} dla wszystkich obiektów QuadWall");
    }

    //Tworzy dziurê prostok¹tn¹ w œcianie synchronizuje ze sparowan¹ œcian¹ i tworzy powierzchnie wype³niaj¹ce
    void CutRectangle(WallData wall, Vector3 start, Vector3 end, bool isDoor = false)
    {
        
        // zapisuje now¹ dziurê w aktualnej œcianie
        wall.holes.Add((start, end));

        PrintHoleWorldCoordinates(wall, start, end, wall.wallObject.name);

        // Przebudowuje mesh aktualnej œciany
        RebuildMeshWithHoles(wall);

        // Jeœli ma sparowan¹ œcianê, dodaje lustrzane odbicie dziury
        if (wall.pairedWall != null)
        {
            // odbija wspó³rzêdne X dla lustrzanego efektu
            Vector3 mirroredStart = new Vector3(-start.x, start.y, start.z);
            Vector3 mirroredEnd = new Vector3(-end.x, end.y, end.z);

            wall.pairedWall.holes.Add((mirroredStart, mirroredEnd));

            PrintHoleWorldCoordinates(wall.pairedWall, mirroredStart, mirroredEnd, wall.pairedWall.wallObject.name);

            RebuildMeshWithHoles(wall.pairedWall);

            Debug.Log($"Dziura dodana do {wall.wallObject.name} i zsynchronizowana (lustrzanie) z {wall.pairedWall.wallObject.name}");
        }



        //zapisuje akcjê do Undo wykonania operacji
        UndoAction undoAction = new UndoAction
        {
            type = UndoAction.ActionType.Cut,
            wall = wall,
            holeStart = start,
            holeEnd = end
        };
        undoStack.Push(undoAction);

        if (wall.pairedWall != null)
        {
            CreateFloorsForHole(wall, wall.holes.Count, isDoor);
        }

    }
    // Generuje 4 powierzchnie wype³niaj¹ce dla dziury (pod³oga, sufit, lewa, prawa)
    void CreateFloorsForHole(WallData rightWall, int holeNumber, bool isDoor = false)
    {
        var rightHole = rightWall.holes[holeNumber - 1];
        var leftHole = rightWall.pairedWall.holes[holeNumber - 1];

        var rightCorners = GetHoleCorners(rightWall, rightHole.start, rightHole.end);
        var leftCorners = GetHoleCorners(rightWall.pairedWall, leftHole.start, leftHole.end);

        GameObject floor = isDoor ? null : CreateFloorSurface(rightCorners, leftCorners, holeNumber, "Floor", rightWall);
        GameObject top = CreateTopSurface(rightCorners, leftCorners, holeNumber, "Top", rightWall);
        GameObject right = CreateRightSurface(rightCorners, leftCorners, holeNumber, "Right", rightWall);
        GameObject left = CreateLeftSurface(rightCorners, leftCorners, holeNumber, "Left", rightWall);

        if (undoStack.Count > 0)
        {
            UndoAction lastAction = undoStack.Peek();
            lastAction.floorObjects = new GameObject[] { floor, top, right, left };
        }
    }
    // Struktura do przechowywania rogów dziury
    public struct HoleCorners
    {
        public Vector3 lewoDol;
        public Vector3 prawoDol;
        public Vector3 lewoGora;
        public Vector3 prawoGora;
    }

    //Oblicza wspó³rzêdne 4 rogów dziury w przestrzeni
    HoleCorners GetHoleCorners(WallData wall, Vector3 localStart, Vector3 localEnd)
    {
        // okresla minimalne i maksymalne wspó³rzêdne lokalne
        float minX = Mathf.Min(localStart.x, localEnd.x);
        float maxX = Mathf.Max(localStart.x, localEnd.x);
        float minY = Mathf.Min(localStart.y, localEnd.y);
        float maxY = Mathf.Max(localStart.y, localEnd.y);
        float z = localStart.z;

        // Definiuje rogi w uk³adzie lokalnym
        Vector3 lewoDol = new Vector3(minX, minY, z);
        Vector3 prawoDol = new Vector3(maxX, minY, z);
        Vector3 lewoGora = new Vector3(minX, maxY, z);
        Vector3 prawoGora = new Vector3(maxX, maxY, z);

        // Przekszta³ca na wspó³rzêdne œwiatowe
        return new HoleCorners
        {
            lewoDol = wall.wallObject.transform.TransformPoint(lewoDol),
            prawoDol = wall.wallObject.transform.TransformPoint(prawoDol),
            lewoGora = wall.wallObject.transform.TransformPoint(lewoGora),
            prawoGora = wall.wallObject.transform.TransformPoint(prawoGora)
        };
    }

    //Tworzy powierzchniê pod³ogi (dolne rogi dziury)
    GameObject CreateFloorSurface(HoleCorners rightCorners, HoleCorners leftCorners, int holeNumber, string surfaceName, WallData sourceWall)
    {
        // Pod³oga - dolne rogi
        Vector3 pos1 = rightCorners.prawoDol;
        Vector3 pos2 = rightCorners.lewoDol;
        Vector3 pos3 = leftCorners.prawoDol;
        Vector3 pos4 = leftCorners.lewoDol;

        return CreateSurface(pos1, pos2, pos3, pos4, holeNumber, surfaceName, sourceWall);
    }
    //Tworzy powierzchniê sufitu (górne rogi dziury)
    GameObject CreateTopSurface(HoleCorners rightCorners, HoleCorners leftCorners, int holeNumber, string surfaceName, WallData sourceWall)
    {
        // Górna powierzchnia - górne rogi
        Vector3 pos1 = leftCorners.lewoGora;
        Vector3 pos2 = leftCorners.prawoGora;
        Vector3 pos3 = rightCorners.lewoGora;
        Vector3 pos4 = rightCorners.prawoGora;

        return CreateSurface(pos1, pos2, pos3, pos4, holeNumber, surfaceName, sourceWall);
    }
    //Tworzy praw¹ powierzchniê boczn¹ dziury
    GameObject CreateRightSurface(HoleCorners rightCorners, HoleCorners leftCorners, int holeNumber, string surfaceName, WallData sourceWall)
    {
        // Prawa powierzchnia
        Vector3 pos1 = rightCorners.lewoGora;
        Vector3 pos2 = leftCorners.prawoGora;
        Vector3 pos3 = leftCorners.prawoDol;
        Vector3 pos4 = rightCorners.lewoDol;

        return CreateSurface(pos1, pos2, pos3, pos4, holeNumber, surfaceName, sourceWall);
    }
    // Tworzy lew¹ powierzchniê boczn¹ dziury
    GameObject CreateLeftSurface(HoleCorners rightCorners, HoleCorners leftCorners, int holeNumber, string surfaceName, WallData sourceWall)
    {
        // Lewa powierzchnia
        Vector3 pos1 = rightCorners.prawoDol;
        Vector3 pos2 = leftCorners.lewoDol;
        Vector3 pos3 = leftCorners.lewoGora;
        Vector3 pos4 = rightCorners.prawoGora;

     return  CreateSurface(pos1, pos2, pos3, pos4, holeNumber, surfaceName, sourceWall);
    }
    //Tworzy GameObject z meshem dla powierzchni wype³niaj¹cej dziurê
    GameObject CreateSurface(Vector3 pos1, Vector3 pos2, Vector3 pos3, Vector3 pos4, int holeNumber, string surfaceName, WallData sourceWall)
    {
        // GameObject dla powierzchni
        GameObject surface = new GameObject($"{surfaceName}Hole{holeNumber}");

        MeshFilter meshFilter = surface.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = surface.AddComponent<MeshRenderer>();

        // Wyznacza œrodek
        Vector3 center = (pos1 + pos2 + pos3 + pos4) / 4f;
        surface.transform.position = center;

        // Oblicza orientacjê powierzchni na podstawie punktów
        Vector3 edge1 = (pos2 - pos1).normalized;
        Vector3 edge2 = (pos4 - pos1).normalized;
        Vector3 normal = Vector3.Cross(edge1, edge2).normalized;

        // Ustawia rotacjê powierzchni
        surface.transform.rotation = Quaternion.LookRotation(normal, edge1);

        // Przelicza punkty na lokalne wzglêdem œrodka I orientacji
        Vector3 localPos1 = surface.transform.InverseTransformPoint(pos1);
        Vector3 localPos2 = surface.transform.InverseTransformPoint(pos2);
        Vector3 localPos3 = surface.transform.InverseTransformPoint(pos3);
        Vector3 localPos4 = surface.transform.InverseTransformPoint(pos4);

        Mesh surfaceMesh = CreateCustomQuadMesh(localPos1, localPos2, localPos3, localPos4);
        meshFilter.mesh = surfaceMesh;

        if (surfaceMaterial != null)
        {
            meshRenderer.material = surfaceMaterial;
        }
        else
        {
            Debug.LogWarning("Brak przypisanego Surface Material");
        }

        MeshCollider surfaceCollider = surface.AddComponent<MeshCollider>();
        surfaceCollider.sharedMesh = surfaceMesh;

        // Dodaje do listy powierzchni
        floorObjects.Add(surface);

        surface.transform.SetParent(sourceWall.wallObject.transform.parent, true);

        Debug.Log($"Utworzono powierzchniê {surfaceName} dla dziury {holeNumber}: {surface.name}");
        return surface;

    }
    //Tworzy mesh prostok¹ta z 4 wierzcho³ków i 2 trójk¹tów
    Mesh CreateCustomQuadMesh(Vector3 corner1, Vector3 corner2, Vector3 corner3, Vector3 corner4)
    {
        Mesh mesh = new Mesh();

        // Wierzcho³ki
        Vector3[] vertices = new Vector3[]
        {
            corner1, // 0
            corner2, // 1
            corner3, // 2
            corner4  // 3
        };

        // Trójk¹ty
        int[] triangles = new int[]
        {
            0, 1, 2,  
            0, 2, 3   
        };

        // UV mapping
        Vector2[] uv = new Vector2[]
        {
            new Vector2(0, 0),
            new Vector2(1, 0),
            new Vector2(0, 1),
            new Vector2(1, 1)
        };

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uv;

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }

    // Metoda do usuwania wszystkich powierzchni
    public void ClearAllFloors()
    {
        foreach (var floor in floorObjects)
        {
            if (floor != null) DestroyImmediate(floor);
        }
        floorObjects.Clear();
        Debug.Log("Wszystkie powierzchnie zosta³y usuniête");
    }

    //Usuwa wszystkie dziury ze wszystkich œcian i czyœci powierzchnie
    public void ClearAllHoles()
    {
        foreach (var wall in walls)
        {
            wall.holes.Clear();
            RebuildMeshWithHoles(wall);
        }

        // Usuñ wszystkie pod³ogi
        ClearAllFloors();

        Debug.Log("Wszystkie dziury i powierzchnie zosta³y usuniête ze wszystkich œcian");
    }

    // Usuwa dziury z pary œcian (g³ówna + sparowana)
    public void ClearHolesForWallPair(GameObject wallObject)
    {
        WallData wall = walls.FirstOrDefault(w => w.wallObject == wallObject);
        if (wall != null)
        {
            wall.holes.Clear();
            RebuildMeshWithHoles(wall);

            if (wall.pairedWall != null)
            {
                wall.pairedWall.holes.Clear();
                RebuildMeshWithHoles(wall.pairedWall);
            }

            ClearAllFloors();

            Debug.Log($"Dziury i powierzchnie usuniête z pary œcian: {wall.wallObject.name}");
        }
    }
    //Cofa ostatni¹ akcjê (Cut lub W1) usuwa dziurê, drzwi/okna i powierzchnie
    public void UndoLastAction()
    {
        if (undoStack.Count == 0)
        {
            Debug.Log("Brak akcji do cofniêcia");
            return;
        }

        UndoAction action = undoStack.Pop();

        // Usuwa dziurê ze œciany
        if (action.wall != null && action.wall.holes.Count > 0)
        {
            // Znajduje i usuwa konkretn¹ dziurê
            for (int i = action.wall.holes.Count - 1; i >= 0; i--)
            {
                var hole = action.wall.holes[i];
                if (Vector3.Distance(hole.start, action.holeStart) < 0.01f &&
                    Vector3.Distance(hole.end, action.holeEnd) < 0.01f)
                {
                    action.wall.holes.RemoveAt(i);
                    break;
                }
            }

            // Usuwa te¿ z parowanej œciany jeœli istnieje
            if (action.wall.pairedWall != null && action.wall.pairedWall.holes.Count > 0)
            {
                Vector3 mirroredStart = new Vector3(-action.holeStart.x, action.holeStart.y, action.holeStart.z);
                Vector3 mirroredEnd = new Vector3(-action.holeEnd.x, action.holeEnd.y, action.holeEnd.z);

                for (int i = action.wall.pairedWall.holes.Count - 1; i >= 0; i--)
                {
                    var hole = action.wall.pairedWall.holes[i];
                    if (Vector3.Distance(hole.start, mirroredStart) < 0.01f &&
                        Vector3.Distance(hole.end, mirroredEnd) < 0.01f)
                    {
                        action.wall.pairedWall.holes.RemoveAt(i);
                        break;
                    }
                }

                RebuildMeshWithHoles(action.wall.pairedWall);
            }

            RebuildMeshWithHoles(action.wall);
        }

        // Usuwa drzwi jeœli by³y (W1 mode)
        if (action.doorObject != null)
        {
            DestroyImmediate(action.doorObject);
        }

        // Usuwa powierzchnie (obramowanie)
        if (action.floorObjects != null)
        {
            foreach (var floor in action.floorObjects)
            {
                if (floor != null)
                {
                    floorObjects.Remove(floor);
                    DestroyImmediate(floor);
                }
            }
        }

        Debug.Log($"Cofniêto akcjê: {action.type}");
    }

    void PrintHoleWorldCoordinates(WallData wall, Vector3 localStart, Vector3 localEnd, string wallName)
    {
        var corners = GetHoleCorners(wall, localStart, localEnd);

        Debug.Log($"WSPÓ£RZÊDNE ŒWIATOWE DZIURY {wallName}");
        Debug.Log($"Lewo-gora = {corners.lewoGora.x:F3}, {corners.lewoGora.y:F3}, {corners.lewoGora.z:F3}");
        Debug.Log($"Prawo-gora = {corners.prawoGora.x:F3}, {corners.prawoGora.y:F3}, {corners.prawoGora.z:F3}");
        Debug.Log($"Lewo-dol = {corners.lewoDol.x:F3}, {corners.lewoDol.y:F3}, {corners.lewoDol.z:F3}");
        Debug.Log($"Prawo-dol = {corners.prawoDol.x:F3}, {corners.prawoDol.y:F3}, {corners.prawoDol.z:F3}");
        Debug.Log("===============================================");
    }
    //Przebudowuje mesh œciany z uwzglêdnieniem wszystkich dziur u¿ywaj¹c algorytmu siatki prostok¹tów
    void RebuildMeshWithHoles(WallData wall)
    {

        Mesh mesh = new Mesh();

        // Granice zewnêtrzne
        float outerLeft = -0.5f;
        float outerRight = 0.5f;
        float outerBottom = -0.5f;
        float outerTop = 0.5f;

        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();
        List<Vector2> uvs = new List<Vector2>();

        if (wall.holes.Count == 0)
        {
            // Brak dziur - zwyk³y quad
            CreateQuad(verts, tris, uvs, outerLeft, outerRight, outerBottom, outerTop);
        }
        else
        {
            // Tworzy mesh z dziurami u¿ywaj¹c algorytmu prostok¹tnych pasków
            CreateMeshWithRectangularHoles(wall, verts, tris, uvs, outerLeft, outerRight, outerBottom, outerTop);
        }

        mesh.vertices = verts.ToArray();
        mesh.triangles = tris.ToArray();
        mesh.uv = uvs.ToArray(); 
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        wall.meshFilter.mesh = mesh;

        // Aktualizuje collider
        MeshCollider mc = wall.wallObject.GetComponent<MeshCollider>();
        if (mc != null) mc.sharedMesh = mesh;

        GenerateWireframePoints(wall);
        if (wall.isWireframeVisible) ShowWireframe(wall);
    }

    void CreateQuad(List<Vector3> verts, List<int> tris, List<Vector2> uvs, float left, float right, float bottom, float top)
    {
        int baseIndex = verts.Count;
        verts.Add(new Vector3(left, bottom, 0f));   
        verts.Add(new Vector3(right, bottom, 0f));  
        verts.Add(new Vector3(right, top, 0f));     
        verts.Add(new Vector3(left, top, 0f));      

        float uLeft = (left + 0.5f);
        float uRight = (right + 0.5f);
        float vBottom = (bottom + 0.5f);
        float vTop = (top + 0.5f);

        uvs.Add(new Vector2(uLeft, vBottom));   
        uvs.Add(new Vector2(uRight, vBottom));  
        uvs.Add(new Vector2(uRight, vTop));    
        uvs.Add(new Vector2(uLeft, vTop));     

        tris.AddRange(new int[] {
        baseIndex, baseIndex + 2, baseIndex + 1,
        baseIndex, baseIndex + 3, baseIndex + 2
    });
    }
    //Algorytm prostok¹tnej siatki dzieli œcianê na siatkê i pomija prostok¹ty w dziurach
    void CreateMeshWithRectangularHoles(WallData wall, List<Vector3> verts, List<int> tris, List<Vector2> uvs, float outerLeft, float outerRight, float outerBottom, float outerTop)
    {
        // Zbiera wszystkie unikalne wspó³rzêdne X i Y
        HashSet<float> xCoords = new HashSet<float> { outerLeft, outerRight };
        HashSet<float> yCoords = new HashSet<float> { outerBottom, outerTop };

        foreach (var hole in wall.holes)
        {
            float minX = Mathf.Min(hole.start.x, hole.end.x);
            float maxX = Mathf.Max(hole.start.x, hole.end.x);
            float minY = Mathf.Min(hole.start.y, hole.end.y);
            float maxY = Mathf.Max(hole.start.y, hole.end.y);

            // Ogranicza dziury do granic quada
            minX = Mathf.Clamp(minX, outerLeft, outerRight);
            maxX = Mathf.Clamp(maxX, outerLeft, outerRight);
            minY = Mathf.Clamp(minY, outerBottom, outerTop);
            maxY = Mathf.Clamp(maxY, outerBottom, outerTop);

            xCoords.Add(minX);
            xCoords.Add(maxX);
            yCoords.Add(minY);
            yCoords.Add(maxY);
        }

        // Sortuje wspó³rzêdne
        List<float> sortedX = new List<float>(xCoords);
        List<float> sortedY = new List<float>(yCoords);
        sortedX.Sort();
        sortedY.Sort();

        // Sprawdza ka¿dy prostok¹t w siatce
        for (int i = 0; i < sortedX.Count - 1; i++)
        {
            for (int j = 0; j < sortedY.Count - 1; j++)
            {
                float left = sortedX[i];
                float right = sortedX[i + 1];
                float bottom = sortedY[j];
                float top = sortedY[j + 1];

                // Sprawdza czy ten prostok¹t nie jest wewn¹trz ¿adnej dziury
                bool isInsideHole = false;
                foreach (var hole in wall.holes)
                {
                    float holeMinX = Mathf.Min(hole.start.x, hole.end.x);
                    float holeMaxX = Mathf.Max(hole.start.x, hole.end.x);
                    float holeMinY = Mathf.Min(hole.start.y, hole.end.y);
                    float holeMaxY = Mathf.Max(hole.start.y, hole.end.y);

                    // Ogranicza dziury do granic quada
                    holeMinX = Mathf.Clamp(holeMinX, outerLeft, outerRight);
                    holeMaxX = Mathf.Clamp(holeMaxX, outerLeft, outerRight);
                    holeMinY = Mathf.Clamp(holeMinY, outerBottom, outerTop);
                    holeMaxY = Mathf.Clamp(holeMaxY, outerBottom, outerTop);

                    // Sprawdza czy prostok¹t jest ca³kowicie wewn¹trz dziury
                    if (left >= holeMinX && right <= holeMaxX && bottom >= holeMinY && top <= holeMaxY)
                    {
                        isInsideHole = true;
                        break;
                    }
                }

                // Jeœli nie jest w dziurze dodaje ten prostok¹t do mesha
                if (!isInsideHole)
                {
                    CreateQuad(verts, tris, uvs, left, right, bottom, top);
                }
            }
        }
    }
    // Konfiguruje LineRenderer dla wizualizacji wireframe œciany
    void SetupLineRenderer(WallData wall)
    {
        wall.lineRenderer = wall.wallObject.GetComponent<LineRenderer>();
        if (wall.lineRenderer == null)
        {
            wall.lineRenderer = wall.wallObject.AddComponent<LineRenderer>();
        }

        wall.lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        wall.lineRenderer.startColor = Color.green;
        wall.lineRenderer.endColor = Color.green;
        wall.lineRenderer.startWidth = 0.02f;
        wall.lineRenderer.endWidth = 0.02f;
        wall.lineRenderer.useWorldSpace = false;
    }
    //Generuje punkty wireframe z trójk¹tów mesh dla wizualizacji krawêdzi
    void GenerateWireframePoints(WallData wall)
    {
        if (wall.meshFilter.mesh == null) return;
        Mesh mesh = wall.meshFilter.mesh;
        Vector3[] vertices = mesh.vertices;
        int[] triangles = mesh.triangles;
        wall.wireframePoints.Clear();

        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 v1 = vertices[triangles[i]];
            Vector3 v2 = vertices[triangles[i + 1]];
            Vector3 v3 = vertices[triangles[i + 2]];

            wall.wireframePoints.Add(v1); wall.wireframePoints.Add(v2);
            wall.wireframePoints.Add(v2); wall.wireframePoints.Add(v3);
            wall.wireframePoints.Add(v3); wall.wireframePoints.Add(v1);
        }
    }

    void ToggleAllWireframes()
    {
        foreach (var wall in walls)
        {
            wall.isWireframeVisible = !wall.isWireframeVisible;
            if (wall.isWireframeVisible)
                ShowWireframe(wall);
            else
                HideWireframe(wall);
        }
    }

    void ShowWireframe(WallData wall)
    {
        if (wall.wireframePoints.Count == 0) return;
        wall.lineRenderer.positionCount = wall.wireframePoints.Count;
        wall.lineRenderer.SetPositions(wall.wireframePoints.ToArray());
        wall.lineRenderer.enabled = true;
        Debug.Log($"Wireframe {wall.wallObject.name} pokazany - {wall.wireframePoints.Count} punktów");
    }

    void HideWireframe(WallData wall)
    {
        wall.lineRenderer.enabled = false;
        Debug.Log($"Wireframe {wall.wallObject.name} ukryty");
    }
    //publiczna metoda do dodawania œciany do listy
    public void AddWall(GameObject wallObject)
    {
        if (wallObject.tag != "QuadWall") return;

        MeshFilter meshFilter = wallObject.GetComponent<MeshFilter>();
        if (meshFilter == null) return;

        WallData wallData = new WallData
        {
            wallObject = wallObject,
            meshFilter = meshFilter
        };

        SetupLineRenderer(wallData);
        GenerateWireframePoints(wallData);
        wallData.lineRenderer.enabled = false;

        walls.Add(wallData);
    }
    //Publiczna metoda do usuwania œciany z listy
    public void RemoveWall(GameObject wallObject)
    {
        WallData wallToRemove = walls.FirstOrDefault(w => w.wallObject == wallObject);
        if (wallToRemove != null)
        {
            walls.Remove(wallToRemove);
        }
    }
    // Zwraca liczbê zarejestrowanych œcian
    public int GetWallCount() => walls.Count;
    //Zwraca liczbê dziur w okreœlonej œcianie
    public int GetHoleCount(GameObject wallObject)
    {
        WallData wall = walls.FirstOrDefault(w => w.wallObject == wallObject);
        return wall?.holes.Count ?? 0;
    }
    //Publiczna metoda do dodawania dziury do œciany
    public void AddManualHole(GameObject wallObject, Vector3 start, Vector3 end)
    {
        WallData wall = walls.FirstOrDefault(w => w.wallObject == wallObject);
        if (wall != null)
        {
            CutRectangle(wall, start, end);
        }
    }
    //niszczy obiekt podgl¹du przy niszczeniu komponentu
    void OnDestroy()
    {

        // Niszczy obiekt podgl¹du
        if (previewQuad != null)
        {
            DestroyImmediate(previewQuad);
        }
    }
}