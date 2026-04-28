using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class WallTilesManager : MonoBehaviour
{
    [Header("Tiles Mode Control")]
    [SerializeField] public bool isTilesModeEnabled = false;

    [Header("VR Settings")]
    [SerializeField] private Transform rightHandController;
    [SerializeField] private InputActionReference selectAction;
    [SerializeField] private InputActionReference deleteAction;
    [SerializeField] private float rayMaxDistance = 100f;
    [SerializeField] private LayerMask raycastLayers = ~0;

    [Header("Tile Settings")]
    [SerializeField] private GameObject tilePrefab;
    [SerializeField] private float tileSize = 0.5f;
    [SerializeField] private float distanceFromWall = 0.01f;

    [Header("Preview Settings")]
    [SerializeField] private Color frameColor = Color.cyan;
    [SerializeField] private float lineWidth = 0.03f;



    private GameObject cursorPreview;
    private GameObject cursorDot;
    private QuadWallManager quadWallManager;
    private Camera playerCamera;

    private bool isDragging = false;
    private bool wasSelectPressed = false;
    private bool isDeleteMode = false;

    private Vector3 dragStartLocal;
    private Vector3 dragEndLocal;
    private Transform currentWall;

    private GameObject frameObject;
    private LineRenderer[] frameLines = new LineRenderer[4];

    private List<GameObject> spawnedTiles = new List<GameObject>();

    void Start()
    {
        playerCamera = Camera.main;
        if (playerCamera == null)
            playerCamera = FindObjectOfType<Camera>();

        quadWallManager = FindObjectOfType<QuadWallManager>();
        if (quadWallManager == null)
        {
            Debug.LogError("QuadWallManager nie znaleziony");
        }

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
                    Debug.Log($"[WallTilesManager] Znaleziono kontroler VR: {controller.name}");
                }
            }
        }
        CreateCursorPreview();
        CreateFrameObject();
    }
    //Tworzy obiekt podgl¹du kursora
    void CreateCursorPreview()
    {
        cursorPreview = new GameObject("WallTilesCursorPreview");
        cursorPreview.SetActive(false);

        cursorDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cursorDot.transform.SetParent(cursorPreview.transform);
        cursorDot.transform.localScale = Vector3.one * 0.1f; 

        Renderer renderer = cursorDot.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = frameColor; 
        }

        Destroy(cursorDot.GetComponent<Collider>());

        Debug.Log("[WallTilesManager] Cursor preview created");
    }
    //Aktualizuje pozycjê podgl¹du kursora na œcianie  wyœwietla tylko przy trafieniu w QuadWall
    void UpdateCursorPreview()
    {
        if (isDragging)
        {
            HideCursorPreview();
            return;
        }

        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, rayMaxDistance, raycastLayers))
        {
            if (hit.collider.CompareTag("QuadWall"))
            {
                cursorPreview.SetActive(true);

                // Pozycja kursora na œcianie
                Vector3 wallNormal = hit.normal;
                Vector3 cursorPos = hit.point + wallNormal * 0.05f; 

                cursorDot.transform.position = cursorPos;
            }
            else
            {
                HideCursorPreview();
            }
        }
        else
        {
            HideCursorPreview();
        }
    }
    // Ukrywa obiekt podgl¹du kursora
    void HideCursorPreview()
    {
        if (cursorPreview != null)
        {
            cursorPreview.SetActive(false);
        }
    }
    //Aktywuje tryb uk³adania p³ytek na œcianach
    public void ActivateTilesMode()
    {
        isTilesModeEnabled = true;
        Debug.Log("[WallTilesManager] Tiles mode AKTYWOWANY");
    }
    //Dezaktywuje tryb uk³adania p³ytek i anuluje bie¿¹ce operacje
    public void DeactivateTilesMode()
    {
        isTilesModeEnabled = false;
        CancelDrag();
        Debug.Log("[WallTilesManager] Tiles mode WY£¥CZONY");
    }
    //Ustawia aktualny prefab p³ytki u¿ywany do wype³niania obszarów
    public void SetTilePrefab(GameObject newPrefab)
    {
        if (newPrefab != null)
        {
            tilePrefab = newPrefab;
            Debug.Log($"[WallTilesManager] Zmieniono prefab na: {newPrefab.name}");
        }
    }

    void Update()
    {
        if (rightHandController == null || !isTilesModeEnabled)
        {
            if (isDragging)
                CancelDrag();
            HidePreview();
            return;
        }

        // DODANE - sprawdŸ czy przycisk delete jest wciœniêty
        CheckDeleteMode();

        HandleVRInput();

        if (isDragging)
        {
            UpdateDragPreview();
        }
        if (!isDragging)
        {
            UpdateCursorPreview();
        }
        else
        {
            HideCursorPreview();
        }
    }
    //Sprawdza stan przycisku Delete i prze³¹cza tryb usuwania
    void CheckDeleteMode()
    {
        if (deleteAction != null)
        {
            float deleteValue = deleteAction.action.ReadValue<float>();
            bool wasDeleteMode = isDeleteMode;
            isDeleteMode = deleteValue > 0.1f;

            if (wasDeleteMode != isDeleteMode && isDragging)
            {
                Color currentColor = isDeleteMode ? Color.red : frameColor;
                UpdateAllLinesColor(currentColor);
                Debug.Log($"[WallTilesManager] Tryb usuwania: {(isDeleteMode ? "W£¥CZONY" : "WY£¥CZONY")}");
            }
        }
    }
    //Aktualizuje kolor wszystkich czterech linii ramki
    void UpdateAllLinesColor(Color color)
    {
        if (frameLines != null) 
        {
            for (int i = 0; i < 4; i++)
            {
                if (frameLines[i] != null)
                {
                    Gradient gradient = new Gradient();
                    gradient.SetKeys(
                        new GradientColorKey[] { new GradientColorKey(color, 0.0f), new GradientColorKey(color, 1.0f) },
                        new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) }
                    );
                    frameLines[i].colorGradient = gradient;
                }
            }
        }
    }
    //Obs³uguje input przycisku Select  rozpoczyna i koñczy rysowanie ramki na œcianie
    void HandleVRInput()
    {
        float selectValue = 0f;
        if (selectAction != null)
        {
            selectValue = selectAction.action.ReadValue<float>();
        }
        bool isSelectPressed = selectValue > 0.1f;

        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        bool hasHit = Physics.Raycast(ray, out RaycastHit hit, rayMaxDistance, raycastLayers);

        if (isSelectPressed && !wasSelectPressed)
        {
            if (hasHit && hit.collider.CompareTag("QuadWall"))
            {
                StartDragging(hit);
            }
        }
        else if (!isSelectPressed && wasSelectPressed)
        {
            if (isDragging)
            {
                StopDragging();
            }
        }

        wasSelectPressed = isSelectPressed;
    }

    void HandleDeleteMode()
    {
        float selectValue = 0f;
        if (selectAction != null)
        {
            selectValue = selectAction.action.ReadValue<float>();
        }
        bool isSelectPressed = selectValue > 0.1f;

        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, rayMaxDistance, raycastLayers))
        {
            GameObject hitObject = hit.collider.gameObject;

            if (hitObject.transform.parent != null &&
                hitObject.transform.parent.name == "WallTilesContainer")
            {
                HighlightTile(hitObject);

                if (isSelectPressed && !wasSelectPressed)
                {
                    DeleteTile(hitObject);
                }
            }
            else
            {
                RestoreOriginalColor(); 
            }
        }
        else
        {
            RestoreOriginalColor();
        }

        wasSelectPressed = isSelectPressed;
    }
    //Usuwa pojedyncz¹ p³ytkê ze sceny i listy niszczy kontener jeœli pusty
    void DeleteTile(GameObject tile)
    {
        if (tile == null) return;


        // Usuwa z listy spawned tiles
        if (spawnedTiles.Contains(tile))
        {
            spawnedTiles.Remove(tile);
        }

        Destroy(tile);

        // Sprawdza czy kontener jest pusty
        GameObject tilesContainer = GameObject.Find("WallTilesContainer");
        if (tilesContainer != null && tilesContainer.transform.childCount == 0)
        {
            Destroy(tilesContainer);
        }
    }

    private GameObject highlightedTile = null;
    private Color originalColor;

    void HighlightTile(GameObject tile)
    {
        if (highlightedTile != null && highlightedTile != tile)
        {
            RestoreOriginalColor();
        }

        if (tile == null) return;

        Renderer renderer = tile.GetComponent<Renderer>();
        if (renderer != null)
        {
            if (highlightedTile != tile)
            {
                originalColor = renderer.material.color;
                highlightedTile = tile;
            }
            renderer.material.color = Color.red; 
        }
    }

    void RestoreOriginalColor()
    {
        if (highlightedTile != null)
        {
            Renderer renderer = highlightedTile.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material.color = originalColor;
            }
            highlightedTile = null;
        }
    }
    //Rozpoczyna rysowanie ramki na œcianie
    void StartDragging(RaycastHit hit)
    {
        currentWall = hit.transform;
        dragStartLocal = currentWall.InverseTransformPoint(hit.point);
        dragEndLocal = dragStartLocal;
        isDragging = true;
        frameObject.SetActive(true);

        UpdateFrameVisuals();
    }

    //Aktualizuje punkt koñcowy ramki podczas przeci¹gania na tej samej œcianie
    void UpdateDragPreview()
    {
        if (currentWall == null) return;

        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, rayMaxDistance, raycastLayers))
        {
            if (hit.transform == currentWall)
            {
                dragEndLocal = currentWall.InverseTransformPoint(hit.point);
                UpdateFrameVisuals();
            }
        }
    }
    //Koñczy rysowanie ramki i wykonuje akcjê uk³adanie p³ytek w trybie normalnym lub usuwanie w trybie Delete
    void StopDragging()
    {
        if (!isDragging) return;

        isDragging = false;
        frameObject.SetActive(false);

        if (isDeleteMode)
        {
            Debug.Log("Usuwanie p³ytek");
            DeleteTilesInArea();
        }
        else
        {
            Debug.Log("Uk³adanie p³ytek");
            PlaceTilesOnWall();
        }

        currentWall = null;
    }
    //Usuwa wszystkie p³ytki znajduj¹ce siê w obszarze ramki na danej œcianie sprawdza wspó³rzêdne lokalne i normalne
    void DeleteTilesInArea()
    {
        GameObject tilesContainer = GameObject.Find("WallTilesContainer");
        if (tilesContainer == null)
        {
            return;
        }

        if (currentWall == null) return;

        // Oblicza granice w lokalnych wspó³rzêdnych
        float minX = Mathf.Min(dragStartLocal.x, dragEndLocal.x);
        float maxX = Mathf.Max(dragStartLocal.x, dragEndLocal.x);
        float minY = Mathf.Min(dragStartLocal.y, dragEndLocal.y);
        float maxY = Mathf.Max(dragStartLocal.y, dragEndLocal.y);


        List<GameObject> tilesToDelete = new List<GameObject>();

        // Sprawdza ka¿d¹ p³ytkê
        foreach (Transform tile in tilesContainer.transform)
        {
            // Sprawdza czy p³ytka jest na tej samej œcianie
            // Konwertuje pozycjê p³ytki do lokalnych wspó³rzêdnych œciany
            Vector3 tileLocalPos = currentWall.InverseTransformPoint(tile.position);

            // Sprawdza czy p³ytka jest w obszarze zaznaczenia
            if (tileLocalPos.x >= minX && tileLocalPos.x <= maxX &&
                tileLocalPos.y >= minY && tileLocalPos.y <= maxY)
            {
                // sprawdza czy to ta sama œciana (podobna normalna)
                Vector3 wallNormal = currentWall.forward;
                Vector3 tileNormal = tile.forward;
                float dot = Vector3.Dot(wallNormal, tileNormal);
                // Ten sam kierunek
                if (dot > 0.9f) 
                {
                    tilesToDelete.Add(tile.gameObject);
                }
            }
        }

        // Usuwa p³ytki
        int deletedCount = 0;
        foreach (GameObject tile in tilesToDelete)
        {
            spawnedTiles.Remove(tile);
            Destroy(tile);
            deletedCount++;
        }

        // Jeœli kontener pusty, usuwa go
        if (tilesContainer.transform.childCount == 0)
        {
            Destroy(tilesContainer);
        }
    }
    //nuluje bie¿¹ce przeci¹ganie ramki, ukrywa wizualizacjê i resetuje referencjê do œciany
    void CancelDrag()
    {
        isDragging = false;
        if (frameObject != null)
            frameObject.SetActive(false);
        currentWall = null;
    }
    //Uk³ada p³ytki w obszarze ramki pobiera dziury ze œciany, dzieli obszar i wype³nia segmenty
    void PlaceTilesOnWall()
    {
        if (tilePrefab == null)
        {
            return;
        }

        if (currentWall == null) return;

        // Oblicza granice zaznaczenia w lokalnych wspó³rzêdnych
        float minX = Mathf.Min(dragStartLocal.x, dragEndLocal.x);
        float maxX = Mathf.Max(dragStartLocal.x, dragEndLocal.x);
        float minY = Mathf.Min(dragStartLocal.y, dragEndLocal.y);
        float maxY = Mathf.Max(dragStartLocal.y, dragEndLocal.y);


        // Pobiera otwory z tej œciany
        List<(Vector3 start, Vector3 end)> holes = GetHolesForWall(currentWall.gameObject);
        Debug.Log($"Znaleziono {holes.Count} otworow w œcianie");

        // Znajdzie lub stwórzy kontener
        GameObject tilesContainer = GameObject.Find("WallTilesContainer");
        if (tilesContainer == null)
        {
            tilesContainer = new GameObject("WallTilesContainer");
        }

        Vector3 wallScale = currentWall.lossyScale;
        int tilesPlaced = 0;

        // Kierunki œciany
        Vector3 wallNormal = currentWall.forward;
        Vector3 wallUp = currentWall.up;

        // Podzia³ obszaru na segmenty wokó³ dziur
        List<Rect> tileableAreas = DivideAreaAroundHoles(minX, maxX, minY, maxY, holes);

        Debug.Log($"Podzielono obszar na {tileableAreas.Count} segmentów");

        // Uk³ada p³ytki w ka¿dym segmencie
        foreach (Rect area in tileableAreas)
        {
            tilesPlaced += FillAreaWithTiles(area, wallScale, wallNormal, wallUp, tilesContainer);
        }

        Debug.Log($"U³o¿ono {tilesPlaced} p³ytek");
    }

    //Dzieli prostok¹tny obszar na mniejsze segmenty omijaj¹ce dziury zwraca listê Rect do wype³nienia
    List<Rect> DivideAreaAroundHoles(float minX, float maxX, float minY, float maxY, List<(Vector3 start, Vector3 end)> holes)
    {
        List<Rect> areas = new List<Rect>();
        areas.Add(new Rect(minX, minY, maxX - minX, maxY - minY));

        // Jeœli nie ma dziur, zwraca ca³y obszar
        if (holes.Count == 0)
        {
            return areas;
        }

        // Dla ka¿dej dziury wycina j¹ z istniej¹cych obszarów
        foreach (var hole in holes)
        {
            float holeMinX = Mathf.Min(hole.start.x, hole.end.x);
            float holeMaxX = Mathf.Max(hole.start.x, hole.end.x);
            float holeMinY = Mathf.Min(hole.start.y, hole.end.y);
            float holeMaxY = Mathf.Max(hole.start.y, hole.end.y);

            Debug.Log($"[DivideArea] Przetwarzam dziurê: X({holeMinX:F2}, {holeMaxX:F2}), Y({holeMinY:F2}, {holeMaxY:F2})");

            // Lista nowych obszarów po wyciêciu dziury
            List<Rect> newAreas = new List<Rect>();

            // Dla ka¿dego istniej¹cego obszaru
            foreach (Rect area in areas)
            {
                // Sprawdza czy dziura przecina ten obszar
                bool intersects = !(holeMaxX <= area.xMin || holeMinX >= area.xMax ||
                                   holeMaxY <= area.yMin || holeMinY >= area.yMax);

                if (!intersects)
                {
                    // Dziura nie przecina tego obszaru = zachowaj go
                    newAreas.Add(area);
                    continue;
                }

                // Dziura przecina obszar = podziel go na max 4 czêœci (góra, dó³, lewo, prawo dziury)

                // Lewa czêœæ (od lewej krawêdzi obszaru do lewej krawêdzi dziury)
                if (area.xMin < holeMinX)
                {
                    Rect leftPart = new Rect(
                        area.xMin,
                        area.yMin,
                        holeMinX - area.xMin,
                        area.height
                    );
                    newAreas.Add(leftPart);
                    Debug.Log($"  Dodano lew¹ czêœæ: X({leftPart.xMin:F2}, {leftPart.xMax:F2})");
                }

                // Prawa czêœæ (od prawej krawêdzi dziury do prawej krawêdzi obszaru)
                if (area.xMax > holeMaxX)
                {
                    Rect rightPart = new Rect(
                        holeMaxX,
                        area.yMin,
                        area.xMax - holeMaxX,
                        area.height
                    );
                    newAreas.Add(rightPart);
                    Debug.Log($"  Dodano praw¹ czêœæ: X({rightPart.xMin:F2}, {rightPart.xMax:F2})");
                }

                // Górna czêœæ (nad dziur¹, tylko w obszarze X dziury)
                if (area.yMax > holeMaxY)
                {
                    float topXMin = Mathf.Max(area.xMin, holeMinX);
                    float topXMax = Mathf.Min(area.xMax, holeMaxX);

                    if (topXMin < topXMax)
                    {
                        Rect topPart = new Rect(
                            topXMin,
                            holeMaxY,
                            topXMax - topXMin,
                            area.yMax - holeMaxY
                        );
                        newAreas.Add(topPart);
                        Debug.Log($"  Dodano górn¹ czêœæ: Y({topPart.yMin:F2}, {topPart.yMax:F2})");
                    }
                }

                // Dolna czêœæ (pod dziur¹, tylko w obszarze X dziury)
                if (area.yMin < holeMinY)
                {
                    float bottomXMin = Mathf.Max(area.xMin, holeMinX);
                    float bottomXMax = Mathf.Min(area.xMax, holeMaxX);

                    if (bottomXMin < bottomXMax)
                    {
                        Rect bottomPart = new Rect(
                            bottomXMin,
                            area.yMin,
                            bottomXMax - bottomXMin,
                            holeMinY - area.yMin
                        );
                        newAreas.Add(bottomPart);
                        Debug.Log($"  Dodano doln¹ czêœæ: Y({bottomPart.yMin:F2}, {bottomPart.yMax:F2})");
                    }
                }
            }

            areas = newAreas;
        }

        // Usuwa zbyt ma³e obszary
        List<Rect> filteredAreas = new List<Rect>();
        foreach (Rect area in areas)
        {
            if (area.width > 0.01f && area.height > 0.01f)
            {
                filteredAreas.Add(area);
            }
        }

        Debug.Log($"Koñcowa liczba segmentów: {filteredAreas.Count}");
        return filteredAreas;
    }
    //Wype³nia pojedynczy segment p³ytkami w siatce obs³uguje czêœciowe p³ytki na krawêdziach z UV adjustment
    int FillAreaWithTiles(Rect area, Vector3 wallScale, Vector3 wallNormal, Vector3 wallUp, GameObject tilesContainer)
    {
        int count = 0;
        float minX = area.x;
        float maxX = area.x + area.width;
        float minY = area.y;
        float maxY = area.y + area.height;

        // Uk³ada p³ytki w siatce
        for (float y = minY; y < maxY; y += tileSize / wallScale.y)
        {
            for (float x = minX; x < maxX; x += tileSize / wallScale.x)
            {
                // Oblicza rozmiar p³ytki (mo¿e byæ przyciêta na krawêdziach)
                float tileWidth = Mathf.Min(tileSize / wallScale.x, maxX - x);
                float tileHeight = Mathf.Min(tileSize / wallScale.y, maxY - y);

                // Œrodek p³ytki w lokalnych wspó³rzêdnych
                Vector3 tileCenterLocal = new Vector3(
                    x + tileWidth / 2f,
                    y + tileHeight / 2f,
                    dragStartLocal.z
                );

                Vector3 worldPosition = currentWall.TransformPoint(tileCenterLocal);
                worldPosition += wallNormal * distanceFromWall;

                Quaternion tileRotation = Quaternion.LookRotation(wallNormal, wallUp);

                GameObject newTile = Instantiate(tilePrefab, worldPosition, tileRotation);
                newTile.transform.SetParent(tilesContainer.transform);
                Collider tileCollider = newTile.GetComponent<Collider>();
                if (tileCollider != null)
                {
                    Destroy(tileCollider);
                }
                // Ustawia skalê p³ytki
                newTile.transform.localScale = new Vector3(
                    tileWidth * wallScale.x,
                    tileHeight * wallScale.y,
                    1f
                );

                // Dopasowuje UV dla przyciêtych p³ytek
                if (tileWidth < tileSize / wallScale.x || tileHeight < tileSize / wallScale.y)
                {
                    AdjustTileUV(newTile, tileWidth * wallScale.x / tileSize, tileHeight * wallScale.y / tileSize);
                }

                spawnedTiles.Add(newTile);
                count++;
            }
        }

        return count;
    }
    //Pobiera listê dziur (okien/drzwi) z QuadWallManager dla danej œciany 
    List<(Vector3 start, Vector3 end)> GetHolesForWall(GameObject wall)
    {
        List<(Vector3 start, Vector3 end)> result = new List<(Vector3 start, Vector3 end)>();

        if (quadWallManager == null) return result;

        var wallsField = typeof(QuadWallManager).GetField("walls",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        if (wallsField != null)
        {
            var walls = wallsField.GetValue(quadWallManager) as System.Collections.IList;
            if (walls != null)
            {
                foreach (var wallObj in walls)
                {
                    var wallObjectProp = wallObj.GetType().GetField("wallObject");
                    var holesProp = wallObj.GetType().GetField("holes");

                    if (wallObjectProp != null && holesProp != null)
                    {
                        GameObject wallGameObject = wallObjectProp.GetValue(wallObj) as GameObject;
                        if (wallGameObject == wall)
                        {
                            var holes = holesProp.GetValue(wallObj) as System.Collections.IList;
                            if (holes != null)
                            {
                                foreach (var hole in holes)
                                {
                                    var holeType = hole.GetType();
                                    var startField = holeType.GetField("start") ?? holeType.GetField("Item1");
                                    var endField = holeType.GetField("end") ?? holeType.GetField("Item2");

                                    if (startField != null && endField != null)
                                    {
                                        Vector3 start = (Vector3)startField.GetValue(hole);
                                        Vector3 end = (Vector3)endField.GetValue(hole);
                                        result.Add((start, end));
                                    }
                                }
                            }
                            break;
                        }
                    }
                }
            }
        }

        return result;
    }

    bool DoesTileCollideWithHoles(Vector3 tileCenterLocal, float tileWidth, float tileHeight, List<(Vector3 start, Vector3 end)> holes)
    {
        float tileMinX = tileCenterLocal.x - tileWidth / 2f;
        float tileMaxX = tileCenterLocal.x + tileWidth / 2f;
        float tileMinY = tileCenterLocal.y - tileHeight / 2f;
        float tileMaxY = tileCenterLocal.y + tileHeight / 2f;

        foreach (var hole in holes)
        {
            float holeMinX = Mathf.Min(hole.start.x, hole.end.x);
            float holeMaxX = Mathf.Max(hole.start.x, hole.end.x);
            float holeMinY = Mathf.Min(hole.start.y, hole.end.y);
            float holeMaxY = Mathf.Max(hole.start.y, hole.end.y);

            bool xOverlap = tileMinX < holeMaxX && tileMaxX > holeMinX;
            bool yOverlap = tileMinY < holeMaxY && tileMaxY > holeMinY;

            if (xOverlap && yOverlap)
            {
                return true;
            }
        }

        return false;
    }
    //Dostosowuje skalê UV materia³u p³ytki dla czêœciowych p³ytek na krawêdziach
    void AdjustTileUV(GameObject tile, float scaleX, float scaleY)
    {
        Renderer renderer = tile.GetComponent<Renderer>();
        if (renderer != null && renderer.material != null)
        {
            Material mat = renderer.material;
            mat.mainTextureScale = new Vector2(scaleX, scaleY);
        }
    }
    //Tworzy obiekt ramki z czterema komponentami LineRenderer tworz¹cymi prostok¹t na œcianie
    void CreateFrameObject()
    {
        frameObject = new GameObject("WallTilesFrame");
        frameObject.SetActive(false);

        for (int i = 0; i < 4; i++)
        {
            GameObject lineObj = new GameObject($"FrameLine_{i}");
            lineObj.transform.SetParent(frameObject.transform);

            LineRenderer line = lineObj.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));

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
            line.sortingOrder = 10;

            frameLines[i] = line;
        }
    }
    //Aktualizuje geometriê ramki oblicza rogi w lokalnych wspó³rzêdnych i transformuje do œwiata z offsetem
    void UpdateFrameVisuals()
    {
        if (currentWall == null || frameLines[0] == null) return;

        Vector3 wallNormal = -currentWall.forward;
        float offset = 0.05f;

        // Oblicza rogi w lokalnych wspó³rzêdnych
        float minX = Mathf.Min(dragStartLocal.x, dragEndLocal.x);
        float maxX = Mathf.Max(dragStartLocal.x, dragEndLocal.x);
        float minY = Mathf.Min(dragStartLocal.y, dragEndLocal.y);
        float maxY = Mathf.Max(dragStartLocal.y, dragEndLocal.y);
        float z = dragStartLocal.z;

        Vector3 localCorner1 = new Vector3(minX, minY, z);
        Vector3 localCorner2 = new Vector3(maxX, minY, z);
        Vector3 localCorner3 = new Vector3(maxX, maxY, z);
        Vector3 localCorner4 = new Vector3(minX, maxY, z);

        // Przekszta³ca na wspó³rzêdne œwiatowe
        Vector3 corner1 = currentWall.TransformPoint(localCorner1) + wallNormal * offset;
        Vector3 corner2 = currentWall.TransformPoint(localCorner2) + wallNormal * offset;
        Vector3 corner3 = currentWall.TransformPoint(localCorner3) + wallNormal * offset;
        Vector3 corner4 = currentWall.TransformPoint(localCorner4) + wallNormal * offset;

        // Ustawia linie ramki
        frameLines[0].SetPosition(0, corner1);
        frameLines[0].SetPosition(1, corner2);

        frameLines[1].SetPosition(0, corner2);
        frameLines[1].SetPosition(1, corner3);

        frameLines[2].SetPosition(0, corner3);
        frameLines[2].SetPosition(1, corner4);

        frameLines[3].SetPosition(0, corner4);
        frameLines[3].SetPosition(1, corner1);

        Color currentColor = isDeleteMode ? Color.red : frameColor;
        UpdateAllLinesColor(currentColor);
    }
    //Ukrywa obiekt ramki
    void HidePreview()
    {
        if (frameObject != null)
            frameObject.SetActive(false);
    }
    //Usuwa wszystkie wygenerowane p³ytki ze sceny i czyœci listê
    public void ClearAllTiles()
    {
        foreach (GameObject tile in spawnedTiles)
        {
            if (tile != null)
                DestroyImmediate(tile);
        }
        spawnedTiles.Clear();

        GameObject tilesContainer = GameObject.Find("WallTilesContainer");
        if (tilesContainer != null && tilesContainer.transform.childCount == 0)
        {
            DestroyImmediate(tilesContainer);
        }

    }
}