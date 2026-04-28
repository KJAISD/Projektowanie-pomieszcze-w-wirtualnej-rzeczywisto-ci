using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class FloorBuilder : MonoBehaviour
{
    [Header("Ramka Mode Control")]
    [SerializeField] public bool isRamkaModeEnabled = false;

    [Header("VR Settings")]
    public Transform rightHandController;
    public InputActionReference selectAction;
    public InputActionReference deleteAction; 
    public float rayMaxDistance = 100f;
    public LayerMask raycastLayers = ~0;

    [Header("Ramka Settings")]
    [SerializeField] private float snapUnit = 0.5f;
    [SerializeField] private Color frameColor = Color.yellow;
    [SerializeField] private Color deleteFrameColor = Color.red; 
    [SerializeField] private float lineWidth = 0.05f;

    [Header("Magnetic Snap Settings")]
    [SerializeField] private float snapDistance = 0.15f;
    [SerializeField] private float unsnapThreshold = 0.3f;
    [SerializeField] private LayerMask floorQuadLayer = ~0;

    private bool isSnappedToEdge = false;
    private Vector3 snapTarget = Vector3.zero;
    private Vector3 lastEndPoint = Vector3.zero;

    [Header("Quad Fill Settings")]
    [SerializeField] private GameObject quadPrefab;

    [Header("Available Prefabs")]
    [SerializeField] private GameObject panel1Prefab;
    [SerializeField] private GameObject plytka1Prefab;

    private bool isDragging = false;
    private bool wasSelectPressed = false;
    private bool isDeleteMode = false; 

    private Vector3 startPoint;
    private Vector3 endPoint;
    private GameObject frameObject;
    private LineRenderer[] frameLines = new LineRenderer[4];
    private List<GameObject> spawnedQuads = new List<GameObject>();

    [Header("Cursor Preview")]
    private GameObject cursorPreview;
    private GameObject cursorDot;

    void Start()
    {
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

        Debug.Log($"Controller found: {rightHandController != null}");
        CreateCursorPreview();
        CreateFrameObject();
    }
    // Aktywuje tryb ramki umożliwiający rysowanie obszarów na podłodze
    public void ActivateRamkaMode()
    {
        isRamkaModeEnabled = true;
    }
    //Dezaktywuje tryb ramki i anuluje bieżące operacje przeciągania
    public void DeactivateRamkaMode()
    {
        isRamkaModeEnabled = false;
        CancelDrag();
    }
    //Główna pętla sprawdza tryb usuwania, obsługuje input VR i aktualizuje podgląd ramki lub kursora
    void Update()
    {
        if (rightHandController == null || !isRamkaModeEnabled)
        {
            if (isDragging)
            {
                CancelDrag();
            }
            HidePreview();
            HideCursorPreview();
            return;
        }

        CheckDeleteMode();

        HandleVRInput();

        if (isDragging)
        {
            UpdateDragPreview();
            HideCursorPreview();
        }
        else
        {
            UpdateCursorPreview();
        }
    }

    // Sprawdza czy jest w trybie usuwania
    void CheckDeleteMode()
    {
        if (deleteAction != null)
        {
            float deleteValue = deleteAction.action.ReadValue<float>();
            bool wasDeleteMode = isDeleteMode;
            isDeleteMode = deleteValue > 0.1f;

            // Jeśli zmienił się tryb, zaktualizuje kolor ramki
            if (wasDeleteMode != isDeleteMode)
            {
                Color currentColor = isDeleteMode ? deleteFrameColor : frameColor;
                UpdateAllLinesColor(currentColor);
                Debug.Log($"[FloorBuilder] Tryb usuwania: {(isDeleteMode ? "WŁĄCZONY" : "WYŁĄCZONY")}");
            }
        }
    }

    // Aktualizuje kolor wszystkich linii ramki
    void UpdateAllLinesColor(Color color)
    {
        if (frameLines != null && isDragging)
        {
            for (int i = 0; i < 4; i++)
            {
                if (frameLines[i] != null)
                {
                    UpdateLineColor(frameLines[i], color);
                }
            }
        }
    }
    //Aktualizuje pozycję i kolor podglądu kursora (żółty kropka) na podstawie raycasta i trybu
    void UpdateCursorPreview()
    {
        Vector3 worldPos = GetVRWorldPosition();

        if (worldPos != Vector3.zero)
        {
            cursorPreview.SetActive(true);
            //Vector3 snappedPos = SnapToGrid(worldPos);
            // cursorDot.transform.position = new Vector3(snappedPos.x, snappedPos.y + 0.05f, snappedPos.z);
            cursorDot.transform.position = new Vector3(worldPos.x, worldPos.y + 0.05f, worldPos.z);

            Renderer renderer = cursorDot.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material.color = isDeleteMode ? deleteFrameColor : Color.yellow;
            }
        }
        else
        {
            HideCursorPreview();
        }
    }
    //Ukrywa obiekt podglądu kursora gdy brak trafienia raycasta
    void HideCursorPreview()
    {
        if (cursorPreview != null)
        {
            cursorPreview.SetActive(false);
        }
    }
    //Obsługuje input przycisku Select z kontrolera VR rozpoczyna i kończy rysowanie ramki
    void HandleVRInput()
    {
        float selectValue = 0f;
        if (selectAction != null)
        {
            selectValue = selectAction.action.ReadValue<float>();
        }
        bool isSelectPressed = selectValue > 0.1f;

        if (isSelectPressed && !wasSelectPressed)
        {
            Vector3 worldPos = GetVRWorldPosition();
            if (worldPos != Vector3.zero)
            {
                StartDrawing(worldPos);
            }

        }
        else if (!isSelectPressed && wasSelectPressed)
        {
            StopDrawing();
        }

        wasSelectPressed = isSelectPressed;
    }
    //Ustawia aktualny prefab używany do wypełniania obszarów (płytki podłogowe)
    public void SetQuadPrefab(GameObject newPrefab)
    {
        if (newPrefab != null)
        {
            quadPrefab = newPrefab;
        }
        else
        {
            Debug.LogWarning(" Próba ustawienia null prefab");
        }
    }
    // Oblicza pozycję świata z raycasta kontrolera zwraca punkt trafienia w podłogę lub Vector3.zero
    Vector3 GetVRWorldPosition()
    {
        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, rayMaxDistance, raycastLayers))
        {
            if (hit.collider.CompareTag("floor"))
            {
                return hit.point;
            }
        }

        return Vector3.zero;
    }
    /*
    //Zaokrągla pozycję do siatki snapowania (domyślnie 0.5m) - zachowuje Y bez zmian
    Vector3 SnapToGrid(Vector3 position)
    {
        float snappedX = Mathf.Round(position.x / snapUnit) * snapUnit;
        float snappedZ = Mathf.Round(position.z / snapUnit) * snapUnit;
        return new Vector3(snappedX, position.y, snappedZ);
    }
    */
    //Rozpoczyna rysowanie ramki ustawia punkt startowy, aktywuje wizualizację i kolor według trybu
    void StartDrawing(Vector3 worldPos)
    {
        isDragging = true;
        startPoint = worldPos;
        endPoint = startPoint;

        isSnappedToEdge = false;
        snapTarget = Vector3.zero;
        lastEndPoint = endPoint;
        frameObject.SetActive(true);

        // kolor ramki w zależności od trybu
        Color currentColor = isDeleteMode ? deleteFrameColor : frameColor;
        UpdateAllLinesColor(currentColor);

        UpdateFrameVisuals();
    }

    //Kończy rysowanie ramki i wykonuje akcję wypełnienie quadami w trybie normalnym lub usuwanie w trybie Delete
    void StopDrawing()
    {
        if (isDragging)
        {
            isDragging = false;
            frameObject.SetActive(false);

            if (isDeleteMode)
            {
                Debug.Log(" Usuwanie quadów w obszarze");
                DeleteQuadsInArea();
            }
            else
            {
                Debug.Log(" Wypełnianie obszaru quadami");
                FillAreaWithQuads();
            }
        }
    }

    //Usuwa wszystkie quady znajdujące się w obszarze ramki
    void DeleteQuadsInArea()
    {
        GameObject quadParent = GameObject.Find("FloorQuadsContainer");
        if (quadParent == null)
        {
            Debug.Log("Brak FloorQuadsContainer");
            return;
        }

        // Oblicza granice obszaru ramki
        float minX = Mathf.Min(startPoint.x, endPoint.x);
        float maxX = Mathf.Max(startPoint.x, endPoint.x);
        float minZ = Mathf.Min(startPoint.z, endPoint.z);
        float maxZ = Mathf.Max(startPoint.z, endPoint.z);

        Bounds deleteArea = new Bounds(
            new Vector3((minX + maxX) / 2f, startPoint.y, (minZ + maxZ) / 2f),
            new Vector3(maxX - minX, 0.2f, maxZ - minZ)
        );

        Debug.Log($"Obszar usuwania: od ({minX}, {minZ}) do ({maxX}, {maxZ})");

        List<GameObject> quadsToDelete = new List<GameObject>();

        // Znajduje wszystkie quady w kontenerze
        foreach (Transform child in quadParent.transform)
        {
            Renderer renderer = child.GetComponent<Renderer>();
            if (renderer != null)
            {
                Bounds quadBounds = renderer.bounds;

                // Sprawdza czy quad przecina się z obszarem ramki
                if (deleteArea.Intersects(quadBounds))
                {
                    quadsToDelete.Add(child.gameObject);
                }
            }
        }

        // Usuwa znalezione quady
        int deletedCount = 0;
        foreach (GameObject quad in quadsToDelete)
        {
            spawnedQuads.Remove(quad);
            DestroyImmediate(quad);
            deletedCount++;
        }

        Debug.Log($"[FloorBuilder] Usunięto {deletedCount} quadów");

        if (quadParent.transform.childCount == 0)
        {
            DestroyImmediate(quadParent);
        }
    }
    //Anuluje bieżące przeciąganie ramki i ukrywa wizualizację
    void CancelDrag()
    {
        if (isDragging)
        {
            isDragging = false;
            frameObject.SetActive(false);
        }
    }
    //Wypełnia obszar ramki quadami 0.5×0.5m z obsługą częściowych quadów i skalowaniem tekstur
    void FillAreaWithQuads()
    {
        if (quadPrefab == null)
        {
            return;
        }

        float minX = Mathf.Min(startPoint.x, endPoint.x);
        float maxX = Mathf.Max(startPoint.x, endPoint.x);
        float minZ = Mathf.Min(startPoint.z, endPoint.z);
        float maxZ = Mathf.Max(startPoint.z, endPoint.z);


        GameObject quadParent = GameObject.Find("FloorQuadsContainer");
        if (quadParent == null)
        {
            quadParent = new GameObject("FloorQuadsContainer");
        }

        int quadCount = 0;
        float quadSize = 0.5f;

        for (float z = minZ; z < maxZ; z += quadSize)
        {
            float currentX = minX;

            while (currentX < maxX)
            {
                float remainingWidth = maxX - currentX;
                float currentQuadWidth;
                bool isPartialQuad = false;

                if (remainingWidth < quadSize)
                {
                    currentQuadWidth = remainingWidth;
                    isPartialQuad = true;
                }
                else
                {
                    currentQuadWidth = quadSize;
                }

                float remainingHeight = maxZ - z;
                float currentQuadHeight;
                bool isPartialHeight = false;

                if (remainingHeight < quadSize)
                {
                    currentQuadHeight = remainingHeight;
                    isPartialHeight = true;
                }
                else
                {
                    currentQuadHeight = quadSize;
                }

                Vector3 quadPosition = new Vector3(
                    currentX + currentQuadWidth / 2f,
                    startPoint.y + 0.05f,
                    z + currentQuadHeight / 2f
                );

                Quaternion quadRotation = Quaternion.Euler(90f, 0f, 0f);
                GameObject newQuad = Instantiate(quadPrefab, quadPosition, quadRotation);
                newQuad.transform.SetParent(quadParent.transform);

                Collider quadCollider = newQuad.GetComponent<Collider>();
                if (quadCollider != null)
                {
                    Destroy(quadCollider);
                }

                newQuad.transform.localScale = new Vector3(
                    currentQuadWidth,
                    currentQuadHeight,
                    1f
                );

                if (isPartialQuad || isPartialHeight)
                {
                    Renderer renderer = newQuad.GetComponent<Renderer>();
                    if (renderer != null && renderer.material != null)
                    {
                        Material mat = renderer.material;

                        float scaleX = currentQuadWidth / quadSize;
                        float scaleZ = currentQuadHeight / quadSize;

                        mat.mainTextureScale = new Vector2(scaleX, scaleZ);
                        mat.mainTextureOffset = new Vector2(1f - scaleX, 0f);
                    }
                }

                spawnedQuads.Add(newQuad);
                quadCount++;

                currentX += currentQuadWidth;
            }
        }

    }
    //Aktualizuje pozycję końcową ramki podczas przeciągania z magnetycznym snapowaniem do krawędzi
    void UpdateDragPreview()
    {
        Vector3 currentPos = GetVRWorldPosition();
        if (currentPos != Vector3.zero)
        {
            Vector3 proposedEndPoint = currentPos;

            if (isSnappedToEdge)
            {
                float distanceFromSnap = Vector3.Distance(proposedEndPoint, snapTarget);

                if (distanceFromSnap > unsnapThreshold)
                {
                    isSnappedToEdge = false;
                }
                else
                {
                    proposedEndPoint = snapTarget;
                }
            }
            else
            {
                Vector3 snappedPosition;
                if (TrySnapToNearbyEdge(startPoint, proposedEndPoint, out snappedPosition))
                {
                    isSnappedToEdge = true;
                    snapTarget = snappedPosition;
                    proposedEndPoint = snappedPosition;
                }
            }

            endPoint = proposedEndPoint;
            lastEndPoint = endPoint;
            UpdateFrameVisuals();
        }
    }
    //Próbuje przyciągnąć krawędź ramki do najbliższej krawędzi istniejących quadów lub ścian w promieniu snapDistance
    bool TrySnapToNearbyEdge(Vector3 start, Vector3 currentEnd, out Vector3 snappedPosition)
    {
        snappedPosition = currentEnd;

        float closestDistance = float.MaxValue;
        Vector3 closestEdgePoint = currentEnd;
        bool foundEdge = false;

        GameObject quadParent = GameObject.Find("FloorQuadsContainer");
        if (quadParent != null && quadParent.transform.childCount > 0)
        {
            foreach (Transform quadTransform in quadParent.transform)
            {
                Renderer renderer = quadTransform.GetComponent<Renderer>();
                if (renderer == null) continue;

                Bounds bounds = renderer.bounds;

                Vector3[] floorEdges = new Vector3[4]
                {
                    new Vector3(bounds.min.x, start.y, bounds.center.z),
                    new Vector3(bounds.max.x, start.y, bounds.center.z),
                    new Vector3(bounds.center.x, start.y, bounds.min.z),
                    new Vector3(bounds.center.x, start.y, bounds.max.z)
                };

                Vector3[] frameEdges = GetFrameEdgePoints(start, currentEnd);

                foreach (Vector3 frameEdge in frameEdges)
                {
                    foreach (Vector3 floorEdge in floorEdges)
                    {
                        float distance = Vector3.Distance(
                            new Vector3(frameEdge.x, 0, frameEdge.z),
                            new Vector3(floorEdge.x, 0, floorEdge.z)
                        );

                        if (distance < snapDistance && distance < closestDistance)
                        {
                            closestDistance = distance;
                            Vector3 offset = floorEdge - frameEdge;
                            closestEdgePoint = new Vector3(
                                currentEnd.x + offset.x,
                                currentEnd.y,
                                currentEnd.z + offset.z
                            );
                            foundEdge = true;
                        }
                    }
                }
            }
        }

        GameObject[] walls = GameObject.FindGameObjectsWithTag("QuadWall");

        if (walls.Length > 0)
        {
            foreach (GameObject wall in walls)
            {
                Renderer renderer = wall.GetComponent<Renderer>();
                if (renderer == null) continue;

                Bounds bounds = renderer.bounds;

                Vector3[] wallEdges = new Vector3[4]
                {
                    new Vector3(bounds.min.x, start.y, bounds.center.z),
                    new Vector3(bounds.max.x, start.y, bounds.center.z),
                    new Vector3(bounds.center.x, start.y, bounds.min.z),
                    new Vector3(bounds.center.x, start.y, bounds.max.z)
                };

                Vector3[] frameEdges = GetFrameEdgePoints(start, currentEnd);

                foreach (Vector3 frameEdge in frameEdges)
                {
                    foreach (Vector3 wallEdge in wallEdges)
                    {
                        float distance = Vector3.Distance(
                            new Vector3(frameEdge.x, 0, frameEdge.z),
                            new Vector3(wallEdge.x, 0, wallEdge.z)
                        );

                        if (distance < snapDistance && distance < closestDistance)
                        {
                            closestDistance = distance;
                            Vector3 offset = wallEdge - frameEdge;
                            closestEdgePoint = new Vector3(
                                currentEnd.x + offset.x,
                                currentEnd.y,
                                currentEnd.z + offset.z
                            );
                            foundEdge = true;
                        }
                    }
                }
            }
        }

        if (foundEdge)
        {
            snappedPosition = closestEdgePoint;
            return true;
        }

        return false;
    }
    //Oblicza cztery punkty środków krawędzi ramki (góra, dół, lewo, prawo)
    Vector3[] GetFrameEdgePoints(Vector3 start, Vector3 end)
    {
        return new Vector3[]
        {
            new Vector3(start.x, start.y, (start.z + end.z) / 2f),
            new Vector3(end.x, start.y, (start.z + end.z) / 2f),
            new Vector3((start.x + end.x) / 2f, start.y, start.z),
            new Vector3((start.x + end.x) / 2f, start.y, end.z)
        };
    }
    //Ukrywa obiekt ramki
    void HidePreview()
    {
        if (frameObject != null)
        {
            frameObject.SetActive(false);
        }
    }
    //Tworzy obiekt podglądu kursora  żółta sfera 0.1m bez collidera
    void CreateCursorPreview()
    {
        cursorPreview = new GameObject("CursorPreview");
        cursorPreview.SetActive(false);

        cursorDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cursorDot.transform.SetParent(cursorPreview.transform);
        cursorDot.transform.localScale = Vector3.one * 0.1f;

        Renderer renderer = cursorDot.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = Color.yellow;
        }

        Destroy(cursorDot.GetComponent<Collider>());

    }
    //Tworzy obiekt ramki z czterema komponentami LineRenderer tworzącymi prostokąt
    void CreateFrameObject()
    {
        frameObject = new GameObject("Frame");
        frameObject.SetActive(false);

        for (int i = 0; i < 4; i++)
        {
            GameObject lineObj = new GameObject($"FrameLine_{i}");
            lineObj.transform.SetParent(frameObject.transform);

            LineRenderer line = lineObj.AddComponent<LineRenderer>();
            line.material = CreateLineMaterial();

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(frameColor, 0.0f), new GradientColorKey(frameColor, 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) }
            );
            line.colorGradient = gradient;

            line.startWidth = lineWidth;
            line.endWidth = lineWidth;
            line.positionCount = 2;
            line.useWorldSpace = true;

            line.sortingOrder = 1;

            frameLines[i] = line;
        }

    }
    //Tworzy materiał dla LineRendererów używający shadera Sprites/Default
    Material CreateLineMaterial()
    {
        Material mat = new Material(Shader.Find("Sprites/Default"));
        mat.color = frameColor;
        return mat;
    }
    //Aktualizuje geometrię ramki oblicza cztery rogi i ustawia pozycje LineRendererów z offsetem Y
    void UpdateFrameVisuals()
    {
        if (frameLines[0] == null)
        {
            return;
        }

        Vector3 corner1 = new Vector3(startPoint.x, startPoint.y + 0.07f, startPoint.z);
        Vector3 corner2 = new Vector3(endPoint.x, startPoint.y + 0.07f, startPoint.z);
        Vector3 corner3 = new Vector3(endPoint.x, startPoint.y + 0.07f, endPoint.z);
        Vector3 corner4 = new Vector3(startPoint.x, startPoint.y + 0.07f, endPoint.z);

        frameLines[0].SetPosition(0, corner1);
        frameLines[0].SetPosition(1, corner2);

        frameLines[1].SetPosition(0, corner2);
        frameLines[1].SetPosition(1, corner3);

        frameLines[2].SetPosition(0, corner3);
        frameLines[2].SetPosition(1, corner4);

        frameLines[3].SetPosition(0, corner4);
        frameLines[3].SetPosition(1, corner1);

        Color currentColor = isDeleteMode ? deleteFrameColor : frameColor;
        for (int i = 0; i < 4; i++)
        {
            UpdateLineColor(frameLines[i], currentColor);
            frameLines[i].startWidth = lineWidth;
            frameLines[i].endWidth = lineWidth;
        }
    }
    //Aktualizuje kolor gradientu LineRenderera - tworzy nowy gradient z podanym kolorem
    void UpdateLineColor(LineRenderer line, Color color)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(color, 0.0f), new GradientColorKey(color, 1.0f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) }
        );
        line.colorGradient = gradient;
    }

    public void SetSnapUnit(float newSnapUnit)
    {
        snapUnit = newSnapUnit;
    }
    //Usuwa wszystkie wygenerowane quady ze sceny i czyści listę niszczy kontener jeśli pusty
    public void ClearAllQuads()
    {

        foreach (GameObject quad in spawnedQuads)
        {
            if (quad != null)
            {
                DestroyImmediate(quad);
            }
        }
        spawnedQuads.Clear();

        GameObject quadContainer = GameObject.Find("FloorQuadsContainer");
        if (quadContainer != null && quadContainer.transform.childCount == 0)
        {
            DestroyImmediate(quadContainer);
        }
    }
    //Ustawia kolor ramki i aktualizuje wszystkie LineRenderery
    public void SetFrameColor(Color newColor)
    {
        frameColor = newColor;

        if (frameLines != null)
        {
            for (int i = 0; i < 4; i++)
            {
                if (frameLines[i] != null)
                {
                    UpdateLineColor(frameLines[i], frameColor);
                    frameLines[i].material.color = frameColor;
                }
            }
        }
    }
    // Ustawia szerokość linii ramki i aktualizuje wszystkie LineRenderery
    public void SetLineWidth(float newWidth)
    {
        lineWidth = newWidth;

        if (frameLines != null)
        {
            for (int i = 0; i < 4; i++)
            {
                if (frameLines[i] != null)
                {
                    frameLines[i].startWidth = lineWidth;
                    frameLines[i].endWidth = lineWidth;
                }
            }
        }
    }
}