using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
public class WallBuilderVR : MonoBehaviour
{
    [Header("VR Setup")]
    // Referencja do prawego kontrolera VR - źródło raycasta dla umieszczania ścian
    public Transform rightHandController;
    // Akcja wejściowa przycisku Grip - używana do rozpoczęcia i zakończenia stawiania ściany
    public InputActionReference gripAction;
    // Akcja wejściowa dla trybu prostej linii - ogranicza budowanie do osi X lub Z
    public InputActionReference straightLineAction; 

    public LayerMask raycastLayers = ~0;
    public float rayMaxDistance = 100f;

    [Header("Wall Settings")]
    // Prefab ściany używany do instancjonowania nowych obiektów
    public GameObject wallPrefab;
    public float snapDistance = 0.2f;

    [Header("Visual Feedback")]
    public Color validColor = Color.white;
    public Color invalidColor = Color.red;
    public LineRenderer rayVisual;

    private GameObject currentWall;
    private Vector3 startPoint;
    private bool isPlacing = false;
    private bool hasMoved = false;
    private bool isValidPosition = true;
    private bool wasGripPressed = false;
    private bool isWallModeActive = false; 
    private List<GameObject> existingWalls = new List<GameObject>();
    private Material originalMaterial;
    private Material previewMaterial;
    private float lastDebugTime = 0f;

    private GameObject wallPreviewFrame;
    private LineRenderer[] wallFrameLines = new LineRenderer[6]; 
    private float frameSize = 0.25f;

    
    // Flaga trybu prostej linii - aktywowana przez straightLineAction, ogranicza do osi X lub Z
    private bool isStraightLineMode = false;

    private GameObject lengthDisplay;
    private TextMesh lengthText;

    // Inicjalizacja komponentu - przygotowanie materiałów, wyszukanie kontrolera VR
    void Start()
    {
        PreparePreviewMaterials();
        if (rightHandController == null)
        {
            GameObject xrOrigin = GameObject.Find("XR Origin");
            if (xrOrigin != null)
            {
                Transform rightController = xrOrigin.transform.Find("Camera Offset/RightHand Controller");
                if (rightController == null)
                    rightController = xrOrigin.transform.Find("Camera Offset/Right Controller");
                if (rightController == null)
                    rightController = xrOrigin.transform.Find("RightHand Controller");
                if (rightController == null)
                    rightController = xrOrigin.transform.Find("Right Controller");

                if (rightController != null)
                {
                    rightHandController = rightController;
                }
            }
        }

        if (rightHandController == null)
        {
          Debug.LogError("nie znaleziono prawego kontrolera");
        }
        CreateWallPreviewFrame();
        CreateLengthDisplay(); 

    }

    /// <summary>
    /// Tworzy GameObject z komponentem TextMesh do wyświetlania długości budowanej ściany
    /// Wyświetlacz jest domyślnie ukryty i aktywuje się tylko podczas budowania
    /// </summary>
    void CreateLengthDisplay()
    {
        lengthDisplay = new GameObject("WallLengthDisplay");
        lengthDisplay.transform.SetParent(transform);
        lengthDisplay.SetActive(false);

        lengthText = lengthDisplay.AddComponent<TextMesh>();
        lengthText.fontSize = 100;
        lengthText.characterSize = 0.02f;
        lengthText.anchor = TextAnchor.MiddleCenter;
        lengthText.alignment = TextAlignment.Center;
        lengthText.color = Color.black;

        Debug.Log("[WallBuilder] Length display created");
    }
    void PreparePreviewMaterials()
    {
        if (wallPrefab != null)
        {
            var renderer = wallPrefab.GetComponent<Renderer>();
            if (renderer != null)
            {
                originalMaterial = renderer.sharedMaterial;

                previewMaterial = new Material(originalMaterial);
                previewMaterial.color = new Color(previewMaterial.color.r, previewMaterial.color.g, previewMaterial.color.b, 0.7f);
            }
        }
    }

    //Metoda aktywująca tryb budowania ścian wywoływana przez przycisk
    public void ActivateWallMode()
    {
        isWallModeActive = true;
      //  Debug.Log("Tryb stawiania ścian on");
    }

    // Metoda deaktywująca tryb budowania
    public void DeactivateWallMode()
    {
        isWallModeActive = false;
        CancelCurrentPlacement();

        if (wallPreviewFrame != null)
            wallPreviewFrame.SetActive(false);
    }

    //Anuluje stawianie ściany niszczy obiekt i resetuje flagi
    void CancelCurrentPlacement()
    {
        if (isPlacing && currentWall != null)
        {
            Destroy(currentWall);
        }

        isPlacing = false;
        hasMoved = false;
        currentWall = null;
        isValidPosition = true;
    }

    // Głowna pętla aktualizacji przetwarza input, wykonuje raycast , zarządza budowaniem
    void Update()
    {
        if (Time.time - lastDebugTime > 1f)
        {

            lastDebugTime = Time.time;
        }

        // Sprawdza czy tryb ścian jest aktywny i kontroler istnieje
        if (!isWallModeActive || rightHandController == null)
        {
            return;
        }

        // Sprawdza czy grip jest wciśnięty
        float gripValue = 0f;
        if (gripAction != null)
        {
            gripValue = gripAction.action.ReadValue<float>();
        }
        bool isGripPressed = gripValue > 0.1f;
        isStraightLineMode = straightLineAction != null && straightLineAction.action.ReadValue<float>() > 0.1f;

        if (Time.frameCount % 30 == 0)
        {
           // Debug.Log($"Grip Value: {gripValue}, Pressed: {isGripPressed}");
        }


        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        RaycastHit hit;
        bool hasValidTarget = false;

        if (Physics.Raycast(ray, out hit, rayMaxDistance, raycastLayers))
        {
            if (currentWall != null && hit.collider.gameObject == currentWall)
            {
                Vector3 newOrigin = hit.point + ray.direction * 0.01f;
                Ray newRay = new Ray(newOrigin, ray.direction);

                if (Physics.Raycast(newRay, out hit, rayMaxDistance, raycastLayers))
                {
                    hasValidTarget = true;
                }
            }
            else
            {
                hasValidTarget = true;
            }
        }


        UpdateRayVisual(ray, hasValidTarget, hit);

        // Aktualizuj ramkę podglądu (zielona ramka pokazująca gdzie stawiana jest sciana)
        if (!isPlacing && hasValidTarget)
        {
            Vector3 previewPosition = GetSnappedPoint(hit.point);
            UpdateWallPreviewFrame(previewPosition, true);
        }
        else if (!hasValidTarget)
        {
            if (wallPreviewFrame != null)
                wallPreviewFrame.SetActive(false);
        }

        if (isGripPressed && !wasGripPressed && hasValidTarget)
        {
            Vector3 clickPoint = hit.point;

            GameObject clickedWall = GetClickedWall(hit);
            if (clickedWall != null)
            {
                Vector3 continuationPoint = GetWallContinuationPoint(clickedWall, clickPoint);
                startPoint = continuationPoint;
            }
            else
            {
                //Środek ramki wyznacza snapped position
                Vector3 snappedCenter = GetSnappedPoint(clickPoint);

                startPoint = snappedCenter;
            }
        }
        //Przytrzymanie przycisku stawiania sciany
        if (isGripPressed && hasValidTarget)
        {
            // Jeśli to pierwsza klatka po naciśnięciu i nie ma jeszcze ściany
            if (currentWall == null && !wasGripPressed)
            {
                currentWall = Instantiate(wallPrefab, startPoint, Quaternion.identity);

                var renderer = currentWall.GetComponent<Renderer>();
                if (renderer != null && previewMaterial != null)
                {
                    renderer.material = previewMaterial;
                }

                isPlacing = true;
            }
            // Jesli ściana już istnieje, aktualizuj ją (jej rozmiar)
            if (currentWall != null)
            {
                Vector3 endPoint = hit.point;
                UpdateWall(startPoint, endPoint);
                CheckItemCollisions();
            }
        }

        // Puszczenie przycisku stawiania
        if (!isGripPressed && wasGripPressed && currentWall != null)
        {
            // Ukryj wyświetlacz długości
            if (lengthDisplay != null)
                lengthDisplay.SetActive(false);
            if (isValidPosition)
            {
                var renderer = currentWall.GetComponent<Renderer>();
                if (renderer != null && originalMaterial != null)
                {
                    renderer.material = originalMaterial;
                }

                existingWalls.Add(currentWall);
              //  Debug.Log($"sciana umieszczona:{currentWall.name}");
            }
            else
            {
                Destroy(currentWall);
              //  Debug.Log("Nie mozna umiescic sciany kolizja z meblem");
            }

            // Reset flag
            isPlacing = false;
            currentWall = null;
            isValidPosition = true;
        }

        wasGripPressed = isGripPressed;
    }
    void UpdateRayVisual(Ray ray, bool hasHit, RaycastHit hit)
    {
        if (rayVisual == null) return;

        if (isWallModeActive)
        {
            rayVisual.enabled = true;
            rayVisual.SetPosition(0, ray.origin);

            if (hasHit)
            {
                rayVisual.SetPosition(1, hit.point);
            }
            else
            {
                rayVisual.SetPosition(1, ray.origin + ray.direction * rayMaxDistance);
            }
        }
        else
        {
            rayVisual.enabled = false;
        }
    }
    //Aktualizuje pozycję ramki podglądu 
    void UpdateWallPreviewFrame(Vector3 position, bool isValid)
    {
        if (wallPreviewFrame == null) return;

        if (currentWall != null)
        {
            wallPreviewFrame.SetActive(false);
            return;
        }

        wallPreviewFrame.SetActive(true);

        float halfSize = frameSize / 2f;
        float heightOffset = 0.01f;

        Vector3 corner1 = new Vector3(position.x - halfSize, heightOffset, position.z - halfSize);
        Vector3 corner2 = new Vector3(position.x + halfSize, heightOffset, position.z - halfSize);
        Vector3 corner3 = new Vector3(position.x + halfSize, heightOffset, position.z + halfSize);
        Vector3 corner4 = new Vector3(position.x - halfSize, heightOffset, position.z + halfSize);

        wallFrameLines[0].SetPosition(0, corner1);
        wallFrameLines[0].SetPosition(1, corner2);

        wallFrameLines[1].SetPosition(0, corner2);
        wallFrameLines[1].SetPosition(1, corner3);

        wallFrameLines[2].SetPosition(0, corner3);
        wallFrameLines[2].SetPosition(1, corner4);

        wallFrameLines[3].SetPosition(0, corner4);
        wallFrameLines[3].SetPosition(1, corner1);

        Vector3 centerTop = new Vector3(position.x, heightOffset, position.z + halfSize);
        Vector3 centerBottom = new Vector3(position.x, heightOffset, position.z - halfSize);
        Vector3 centerLeft = new Vector3(position.x - halfSize, heightOffset, position.z);
        Vector3 centerRight = new Vector3(position.x + halfSize, heightOffset, position.z);

        wallFrameLines[4].SetPosition(0, centerBottom);
        wallFrameLines[4].SetPosition(1, centerTop);

        wallFrameLines[5].SetPosition(0, centerLeft);
        wallFrameLines[5].SetPosition(1, centerRight);

        Color frameColor = isValid ? Color.green : Color.red;
        foreach (var line in wallFrameLines)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(frameColor, 0.0f), new GradientColorKey(frameColor, 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) }
            );
            line.colorGradient = gradient;
        }
    }
    // Tworzy obiekt ramki podglądu
    void CreateWallPreviewFrame()
    {
        wallPreviewFrame = new GameObject("WallPreviewFrame");
        wallPreviewFrame.transform.SetParent(transform);
        wallPreviewFrame.SetActive(false);

        // 6 linii 4 dla kwadratu i 2 dla krzyzyka
        wallFrameLines = new LineRenderer[6];

        for (int i = 0; i < 6; i++)
        {
            GameObject lineObj = new GameObject($"WallFrameLine_{i}");
            lineObj.transform.SetParent(wallPreviewFrame.transform);

            LineRenderer line = lineObj.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.green, 0.0f), new GradientColorKey(Color.green, 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) }
            );
            line.colorGradient = gradient;

            line.startWidth = 0.03f;
            line.endWidth = 0.03f;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.sortingOrder = 10;

            wallFrameLines[i] = line;
        }
    }
    /// <summary>
    /// Wykrywa czy raycast trafił w istniejącą ścianę (tag "Wall")
    /// Używane do algorytmu kontynuacji ścian snapowanie do końców
    /// </summary>
    GameObject GetClickedWall(RaycastHit hit)
    {
        GameObject hitObject = hit.collider.gameObject;

        if (hitObject.CompareTag("Wall") || existingWalls.Contains(hitObject))
        {
            return hitObject;
        }

        return null;
    }

    // Oblicza punkt kontynuacji dla klikniętej ściany, wybiera bliższy koniec
    Vector3 GetWallContinuationPoint(GameObject wall, Vector3 clickPoint)
    {
        Vector3 wallPosition = wall.transform.position;
        Vector3 wallScale = wall.transform.localScale;
        Vector3 wallForward = wall.transform.forward;

        float wallLength = wallScale.z;

        Vector3 wallStart = wallPosition - wallForward * (wallLength / 2f);
        Vector3 wallEnd = wallPosition + wallForward * (wallLength / 2f);

        wallStart.y = 0;
        wallEnd.y = 0;
        clickPoint.y = 0;

        float distanceToStart = Vector3.Distance(clickPoint, wallStart);
        float distanceToEnd = Vector3.Distance(clickPoint, wallEnd);

        if (distanceToStart < distanceToEnd)
        {
          //  Debug.Log($" ściana kontynuowana od początku{wall.name}");
            return wallStart;
        }
        else
        {
          //  Debug.Log($"ściana kontynuowana od konca {wall.name}");
            return wallEnd;
        }
    }
    //Sprawdza kolizje budowanej ściany z meblami (tag "item")
    void CheckItemCollisions()
    {
        if (currentWall == null) return;

        bool colliding = false;

        Vector3 wallPosition = currentWall.transform.position;
        Vector3 wallScale = currentWall.transform.localScale;
        Quaternion wallRotation = currentWall.transform.rotation;

        GameObject[] items = GameObject.FindGameObjectsWithTag("item");

        foreach (GameObject item in items)
        {
            var itemCollider = item.GetComponent<Collider>();
            if (itemCollider != null)
            {
                Vector3 itemCenter = itemCollider.bounds.center;
                Vector3 itemSize = itemCollider.bounds.size;

                if (IsWallCollidingWithItem(wallPosition, wallScale, wallRotation, itemCenter, itemSize))
                {
                    colliding = true;
                  //Debug.Log($"Kolizja z meblem {item.name}");
                    break;
                }
            }
        }

        isValidPosition = !colliding;
        UpdateWallColor();
    }
    //Algorytm kolizji OBB(Oriented Bounding Box) miedzy ścianą a meblem
    bool IsWallCollidingWithItem(Vector3 wallPosition, Vector3 wallScale, Quaternion wallRotation, Vector3 itemCenter, Vector3 itemSize)
    {
        Vector3 localItemCenter = Quaternion.Inverse(wallRotation) * (itemCenter - wallPosition);

        Vector3 wallHalfSize = wallScale / 2f;
        Vector3 itemHalfSize = itemSize / 2f;

        bool xOverlap = Mathf.Abs(localItemCenter.x) < (wallHalfSize.x + itemHalfSize.x);
        bool yOverlap = Mathf.Abs(localItemCenter.y) < (wallHalfSize.y + itemHalfSize.y);
        bool zOverlap = Mathf.Abs(localItemCenter.z) < (wallHalfSize.z + itemHalfSize.z);
        return xOverlap && yOverlap && zOverlap;
    }

    void UpdateWallColor()
    {
        if (currentWall == null) return;

        var renderer = currentWall.GetComponent<Renderer>();
        if (renderer != null && previewMaterial != null)
        {
            if (isValidPosition)
            {
                previewMaterial.color = new Color(validColor.r, validColor.g, validColor.b, 0.7f);
            }
            else
            {
                previewMaterial.color = new Color(invalidColor.r, invalidColor.g, invalidColor.b, 0.7f);
            }
            renderer.material = previewMaterial;
        }
    }
    /// <summary>
    /// Główny algorytm snapowania ktory znajduje najbliższy punkt przyciągania ze wszystkich istniejących ścian
    /// Obsługuje snapowanie do: końców ścian (kontynuacja w linii) oraz wewnętrznych krawędzi (łączenie pod kątem)
    /// </summary>
    Vector3 GetSnappedPoint(Vector3 clickPoint)
    {
        clickPoint.y = 0;

        float closestDistance = float.MaxValue;
        Vector3 closestSnapPoint = clickPoint;

        foreach (GameObject wall in existingWalls)
        {
            if (wall == null) continue;

            Vector3 wallPosition = wall.transform.position;
            Vector3 wallScale = wall.transform.localScale;
            Vector3 wallForward = wall.transform.forward;
            Vector3 wallRight = wall.transform.right;

            float wallLength = wallScale.z;
            float wallThickness = wallScale.x;

            Vector3 wallStart = wallPosition - wallForward * (wallLength / 2f);
            Vector3 wallEnd = wallPosition + wallForward * (wallLength / 2f);

            wallStart.y = 0;
            wallEnd.y = 0;
            // Sprawdź snapowanie do początku ściany (środek dla kontynuacji w linii)
            CheckSnapPoint(clickPoint, wallStart, ref closestDistance, ref closestSnapPoint);
            // Sprawdź snapowanie do końca ściany (środek dla kontynuacji w linii)
            CheckSnapPoint(clickPoint, wallEnd, ref closestDistance, ref closestSnapPoint);


            // Oblicz lewą wewnętrzną krawędź - przesunięcie o połowę grubości w lewo + offset 0.5cm do przodu
            Vector3 leftSideStart = wallStart - wallRight * (wallThickness / 2f) + wallForward * (wallThickness / 2f) + wallForward * 0.005f; 
            Vector3 leftSideEnd = wallEnd - wallRight * (wallThickness / 2f) - wallForward * (wallThickness / 2f);
            // Sprawdź snapowanie do lewej wewnętrznej krawędzi
            CheckSnapToEdge(clickPoint, leftSideStart, leftSideEnd, ref closestDistance, ref closestSnapPoint);
            // Oblicz prawą wewnętrzną krawędź
            Vector3 rightSideStart = wallStart + wallRight * (wallThickness / 2f) + wallForward * (wallThickness / 2f) + wallForward * 0.005f; 
            Vector3 rightSideEnd = wallEnd + wallRight * (wallThickness / 2f) - wallForward * (wallThickness / 2f);
            // Sprawdź snapowanie do prawej wewnętrznej krawędzi
            CheckSnapToEdge(clickPoint, rightSideStart, rightSideEnd, ref closestDistance, ref closestSnapPoint);
            


        }
        // Jeśli znaleziono snap target w promieniu snapDistance (0.2m) to zwróć go
        if (closestDistance <= snapDistance)
        {
            return closestSnapPoint;
        }

        return clickPoint;
    }
    // Sprawdza pojedynczy punkt snapowania
    void CheckSnapPoint(Vector3 clickPoint, Vector3 snapPoint, ref float closestDistance, ref Vector3 closestSnapPoint)
    {
        float distance = Vector3.Distance(clickPoint, snapPoint);
        if (distance < closestDistance)
        {
            closestDistance = distance;
            closestSnapPoint = snapPoint;
        }
    }

    // Algorytm snapowania do krawędzi - projekcja punktu na odcinek liniowy
    void CheckSnapToEdge(Vector3 clickPoint, Vector3 edgeStart, Vector3 edgeEnd, ref float closestDistance, ref Vector3 closestSnapPoint)
    {
        Vector3 edgeDirection = (edgeEnd - edgeStart).normalized;
        Vector3 toClick = clickPoint - edgeStart;
        float projectionLength = Vector3.Dot(toClick, edgeDirection);

        projectionLength = Mathf.Clamp(projectionLength, 0f, Vector3.Distance(edgeStart, edgeEnd));

        Vector3 closestPointOnEdge = edgeStart + edgeDirection * projectionLength;

        float distance = Vector3.Distance(clickPoint, closestPointOnEdge);
        if (distance < closestDistance)
        {
            closestDistance = distance;
            closestSnapPoint = closestPointOnEdge;
        }
    }

    // Aktualizuje geometrię budowanej ściany ( pozycja, rotacja, skala )
    void UpdateWall(Vector3 start, Vector3 end)
    {
        start.y = 0;
        end.y = 0;
        if (isStraightLineMode)
        {
            Vector3 delta = end - start;
            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.z))
            {
                end.z = start.z;
            }
            else
            {
                end.x = start.x; 
            }
        }

        Vector3 center = (start + end) / 2f;
        float wallHeight = currentWall.transform.localScale.y;
        center.y = wallHeight / 2f;

        currentWall.transform.position = center;

        Vector3 direction = end - start;
        float length = direction.magnitude;

        if (direction != Vector3.zero)
            currentWall.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

        Vector3 newScale = currentWall.transform.localScale;
        newScale.z = length;
        currentWall.transform.localScale = newScale;

        UpdateLengthDisplay(center, length, direction);
    }
    // Aktualizuje wyświetlacz długości ściany, pokazuje wymiar w metrach (>=1m) lub milimetrach (<1m)
    void UpdateLengthDisplay(Vector3 wallCenter, float wallLength, Vector3 wallDirection)
    {
        if (lengthDisplay == null || !isPlacing) return;

        lengthDisplay.SetActive(true);

        Vector3 displayPosition = wallCenter;
        displayPosition.y = wallCenter.y + 0.3f;

        lengthText.transform.position = displayPosition;

        // Rotacja do kamery
        if (Camera.main != null)
        {
            lengthText.transform.LookAt(Camera.main.transform);
            lengthText.transform.Rotate(0, 180, 0);
        }

        float lengthInMeters = wallLength;
        float lengthInMM = wallLength * 1000f;

        if (lengthInMeters >= 1f)
        {
            lengthText.text = $"{lengthInMeters:F2} m";
        }
        else
        {
            lengthText.text = $"{lengthInMM:F0} mm";
        }
    }
    // Usuwa ścianę z listy existingWalls
    public void RemoveWall(GameObject wall)
    {
        if (existingWalls.Contains(wall))
        {
            existingWalls.Remove(wall);
        }
    }
    // Dodaje istniejącą ścianę do listy existingWalls
    public void AddExistingWall(GameObject wall)
    {
        if (!existingWalls.Contains(wall))
        {
            existingWalls.Add(wall);
        }
    }

    //Umożliwia snapowanie do załadowanych ścian
    public void RegisterExistingWallsFromScene()
    {
        existingWalls.Clear();

        // Znajdź wszystkie ściany w scenie z tagiem "Wall"
        GameObject[] walls = GameObject.FindGameObjectsWithTag("Wall");
        foreach (GameObject wall in walls)
        {
            if (!existingWalls.Contains(wall))
            {
                existingWalls.Add(wall);
            }
        }

        Debug.Log($"[WallBuilderVR] Zarejestrowano {existingWalls.Count} istniejących ścian dla snappingu");
    }
    //Niszczy stworzony materiał preview aby uniknąc memory leak
    void OnDestroy()
    {
        if (previewMaterial != null)
        {
            Destroy(previewMaterial);
        }
    }
}