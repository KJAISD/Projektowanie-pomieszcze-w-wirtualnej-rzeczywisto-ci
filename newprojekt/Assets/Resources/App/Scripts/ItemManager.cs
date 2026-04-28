using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class ItemManager : MonoBehaviour
{
    [Header("VR Settings")]
    public Transform rightHandController;
    public InputActionReference selectAction;
    public InputActionReference rotateStepAction;
    public InputActionReference rotateContinuousAction; 
    public float rayMaxDistance = 100f;
    public LayerMask raycastLayers = ~0;

    [Header("Item Mode Control")]
    [SerializeField] private bool isItemModeEnabled = false;
    public bool IsItemModeEnabled
    {
        get { return isItemModeEnabled; }
        set { isItemModeEnabled = value; }
    }

    [Header("Settings")]
    public GameObject itemPrefab;

    [Header("Visual Feedback")]
    public Color validColor = Color.green;
    public Color invalidColor = Color.red;

    [Header("Placement Settings")]

    [Header("Rotation Settings")]
    [Range(10f, 180f)]
    public float continuousRotationSpeed = 90f;

    [Header("Wall Hanging Settings")]
    [SerializeField] private float wallHangOffset = 0.1f;

    private GameObject currentItem;
    private bool isPlacing = false;
    private bool isValidPosition = true;
    private Material originalMaterial;
    private Material previewMaterial;
    private List<GameObject> placedItems = new List<GameObject>();

    private float currentRotationY = 0f;
    private bool isRotatingContinuously = false;
    private bool wasSelectPressed = false;

    private bool hasMagneticSnap = false;  
    private bool isWallHanging = false;     
    private bool isSnappedToWall = false;
    private GameObject snappedWall = null;
    private float lastFloorY = 0f;
    private GameObject lastUsedPrefab = null;
    //Inicjalizacja komponentu  przygotowuje materiały preview i wyszukuje kontroler VR w hierarchii sceny
    void Start()
    {
        PreparePreviewMaterials();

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
                    Debug.Log($"[ItemManager] Znaleziono kontroler VR: {controller.name}");
                }
            }
        }
    }
    //Aktywuje tryb umieszczania przedmiotów i włącza collidery ścian dla raycasta
    public void ActivateItemMode()
    {
        isItemModeEnabled = true;
        EnableWallColliders(true);
        Debug.Log(" Item mode AKTYWOWANY");
    }
    //Wyłącza tryb umieszczania przedmiotów, dezaktywuje collidery ścian i anuluje bieżące umieszczanie
    public void DeactivateItemMode()
    {
        isItemModeEnabled = false;
        EnableWallColliders(false);
        CancelCurrentPlacement();
        Debug.Log("Item mode WYŁĄCZONY");
    }
    void PreparePreviewMaterials()
    {
        if (itemPrefab != null)
        {
            var renderer = itemPrefab.GetComponent<Renderer>();
            if (renderer != null)
            {
                originalMaterial = renderer.sharedMaterial;
                previewMaterial = new Material(originalMaterial);
                previewMaterial.color = new Color(previewMaterial.color.r, previewMaterial.color.g, previewMaterial.color.b, 0.7f);
            }
        }
    }
    //Anuluje bieżące umieszczanie  niszczy obiekt preview i resetuje wszystkie flagi stanu
    void CancelCurrentPlacement()
    {
        if (isPlacing && currentItem != null)
            Destroy(currentItem);

        isPlacing = false;
        currentItem = null;
        currentRotationY = 0f;
        isRotatingContinuously = false;
        isSnappedToWall = false;
        snappedWall = null;
        hasMagneticSnap = false;
        isWallHanging = false;
        lastFloorY = 0f;
    }

    void Update()
    {
        if (rightHandController == null || !isItemModeEnabled)
        {
            if (isPlacing) CancelCurrentPlacement();
            return;
        }

        float selectValue = 0f;
        if (selectAction != null)
            selectValue = selectAction.action.ReadValue<float>();
        bool isSelectPressed = selectValue > 0.1f;

        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        RaycastHit hit;
        bool hasHit = false;

        if (currentItem != null)
        {
            var itemCollider = currentItem.GetComponent<Collider>();
            if (itemCollider != null)
            {
                itemCollider.enabled = false;
                hasHit = Physics.Raycast(ray, out hit, rayMaxDistance, raycastLayers);
                itemCollider.enabled = true;
            }
            else
            {
                hasHit = Physics.Raycast(ray, out hit, rayMaxDistance, raycastLayers);
            }
        }
        else
        {
            hasHit = Physics.Raycast(ray, out hit, rayMaxDistance, raycastLayers);
        }

        // Jeśli prefab zmienił się w trakcie umieszczania zacznij od nowa
        if (isPlacing && itemPrefab != lastUsedPrefab)
        {
            CancelCurrentPlacement();
        }

        if (!isPlacing)
            StartPlacingItem();

        if (isPlacing && currentItem != null)
        {
            if (hasHit)
            {
                UpdateItemPosition(hit);
            }
            else
            {
                isValidPosition = false;
                UpdateItemColor();
            }

            HandleRotationInput();
            CheckWallCollisions();

            if (isSelectPressed && !wasSelectPressed)
            {
                if (isValidPosition)
                {
                    PlaceItem();
                    StartPlacingItem();
                }
                else
                {
                    Debug.Log("Nie można umieścić nieprawidłowa pozycja");
                }
            }
        }

        wasSelectPressed = isSelectPressed;
    }
    //Włącza lub wyłącza collidery ścian QuadFront i QuadBack dla raycasta w trybie umieszczania
    void EnableWallColliders(bool enable)
    {
        GameObject[] walls = GameObject.FindGameObjectsWithTag("Wall");
        GameObject[] quadWalls = GameObject.FindGameObjectsWithTag("QuadWall");

        List<GameObject> allWalls = new List<GameObject>();
        allWalls.AddRange(walls);
        allWalls.AddRange(quadWalls);

        int colliderCount = 0;

        foreach (GameObject wall in allWalls)
        {
            Transform[] children = wall.GetComponentsInChildren<Transform>();
            foreach (Transform child in children)
            {
                if (child.name == "QuadFront" || child.name == "QuadBack")
                {
                    Collider collider = child.GetComponent<Collider>();
                    if (collider != null)
                    {
                        collider.enabled = enable;
                        colliderCount++;
                    }
                }
            }
        }

        Debug.Log($"{(enable ? "Włączono" : "Wyłączono")} {colliderCount} colliderów w ścianach");
    }

    //Obsługuje wejście rotacji  rotacja skokowa (90°) i ciągła z konfigurowalna prędkością
    void HandleRotationInput()
    {
        if (currentItem == null) return;

        bool rotateStepPressed = false;
        if (rotateStepAction != null)
            rotateStepPressed = rotateStepAction.action.triggered;
        if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
            rotateStepPressed = true;

        if (rotateStepPressed)
        {
            currentRotationY = (currentRotationY + 90f) % 360f;
            ApplyRotationToItem();
        }

        bool rotateContinuousPressed = false;
        if (rotateContinuousAction != null)
            rotateContinuousPressed = rotateContinuousAction.action.ReadValue<float>() > 0.1f;
        if (Keyboard.current != null && Keyboard.current.kKey.isPressed)
            rotateContinuousPressed = true;

        if (rotateContinuousPressed)
        {
            if (!isRotatingContinuously)
            {
                isRotatingContinuously = true;
            }

            currentRotationY = (currentRotationY + continuousRotationSpeed * Time.deltaTime) % 360f;
            ApplyRotationToItem();
        }
        else if (isRotatingContinuously)
        {
            isRotatingContinuously = false;
        }
    }
    //Aplikuje rotację do przedmiotu  dla obiektów na ścianie rotacja względem normalnej ściany, dla podłogi wokół osi Y
    void ApplyRotationToItem()
    {
        if (currentItem == null) return;

        // Gdy przedmiot (s_ lub n_) jest przyciągnięty do ściany to rotacja względem ściany
        bool isOnWall = (isWallHanging || hasMagneticSnap) && isSnappedToWall && snappedWall != null;

        if (isOnWall)
        {
            Vector3 wallNormal = GetWallNormal(snappedWall, currentItem.transform.position);
            Quaternion wallRotation = Quaternion.LookRotation(wallNormal);
            Quaternion itemRotation = Quaternion.Euler(0, currentRotationY, 0);
            currentItem.transform.rotation = wallRotation * itemRotation;
        }
        else
        {
            currentItem.transform.rotation = Quaternion.Euler(0f, currentRotationY, 0f);
        }

        CheckWallCollisions();
    }
    //Tworzy instancję preview przedmiotu, rozpoznaje prefiks (m_/s_/n_) i inicjalizuje stan umieszczania
    void StartPlacingItem()
    {
        lastUsedPrefab = itemPrefab; 

        currentItem = Instantiate(itemPrefab);
        currentItem.tag = "item";

        string prefabName = itemPrefab.name;
        hasMagneticSnap = prefabName.StartsWith("n_");
        isWallHanging = prefabName.StartsWith("s_");

        Debug.Log($"Item {prefabName} - Hybrid (n_): {hasMagneticSnap}, Wall only (s_): {isWallHanging}");

        if (rightHandController != null)
            currentItem.transform.position = rightHandController.position + rightHandController.forward * 2f;
        else
            currentItem.transform.position = Vector3.zero;

        currentRotationY = 0f;
        currentItem.transform.rotation = Quaternion.identity;
        isRotatingContinuously = false;
        isSnappedToWall = false;
        snappedWall = null;
        lastFloorY = 0f;

        var collider = currentItem.GetComponent<Collider>();
        if (collider == null)
        {
            collider = currentItem.AddComponent<BoxCollider>();
        }
        collider.isTrigger = true;

        var itemRenderer = currentItem.GetComponent<Renderer>();
        if (itemRenderer != null && previewMaterial != null)
            itemRenderer.material = previewMaterial;

        isPlacing = true;
        isValidPosition = false;

    }
    // Aktualizuje pozycję przedmiotu na podstawie raycasta różna logika dla m_ (podłoga), s_ (ściana), n_ (hybrid)
    void UpdateItemPosition(RaycastHit hit)
    {
        if (currentItem == null) return;

        bool hitWall = hit.collider.CompareTag("Wall") || hit.collider.CompareTag("QuadWall");
        bool hitFloor = hit.collider.CompareTag("floor");

        // s_ : TYLKO ściana 
        if (isWallHanging)
        {
            if (hitWall)
            {
                SnapToWall(hit.collider.gameObject, hit.point, hit.normal);
                isValidPosition = true;
            }
            else
            {
                isSnappedToWall = false;
                snappedWall = null;
                isValidPosition = false;
                currentItem.transform.position = hit.point;
            }
            return;
        }

        //  n_ HYBRYDA — ściana jak s_, podłoga jak m_
        if (hasMagneticSnap)
        {
            if (hitWall)
            {
                // Zachowanie jak s_, ale Y zablokowane na poziomie podłogi
                SnapToWall(hit.collider.gameObject, hit.point, hit.normal);
                Vector3 pos = currentItem.transform.position;
                pos.y = lastFloorY;
                currentItem.transform.position = pos;
                isValidPosition = true;
            }
            else if (hitFloor)
            {
                // Zachowanie jak m_ — Y wprost z podłoża
                isSnappedToWall = false;
                snappedWall = null;

                lastFloorY = hit.point.y;
                currentItem.transform.position = new Vector3(hit.point.x, hit.point.y, hit.point.z);
                currentItem.transform.rotation = Quaternion.Euler(0f, currentRotationY, 0f);
                isValidPosition = true;
            }
            else
            {
                isSnappedToWall = false;
                snappedWall = null;
                isValidPosition = false;
                currentItem.transform.position = hit.point;
            }
            return;
        }

        // m_ brak prefixu TYLKO podłoga 
        if (hitFloor)
        {
            currentItem.transform.position = new Vector3(hit.point.x, hit.point.y, hit.point.z);
            isValidPosition = true;
        }
        else
        {
            isValidPosition = false;
        }
    }

    //Przyciąga przedmiot do ściany  oblicza rotację względem normalnej i pozycję z offsetem uwzględniającym głębokość OBB

    void SnapToWall(GameObject wall, Vector3 hitPoint, Vector3 wallNormal)
    {
        if (!isSnappedToWall || snappedWall != wall)
            Debug.Log($"[ItemManager] Przyciągnięto do ściany: {wall.name}");

        isSnappedToWall = true;
        snappedWall = wall;

        Quaternion wallRotation = Quaternion.LookRotation(wallNormal);
        Quaternion itemRotation = Quaternion.Euler(0, currentRotationY, 0);
        currentItem.transform.rotation = wallRotation * itemRotation;

        // OBB  głębokość wzdłuż normali po aktualnej rotacji
        float depthAlongNormal = 0f;
        BoxCollider box = currentItem.GetComponent<BoxCollider>();
        if (box != null)
        {
            Transform t = currentItem.transform;
            Vector3 h = Vector3.Scale(box.size, t.lossyScale) * 0.5f;
            depthAlongNormal =
                Mathf.Abs(Vector3.Dot(t.right, wallNormal)) * h.x +
                Mathf.Abs(Vector3.Dot(t.up, wallNormal)) * h.y +
                Mathf.Abs(Vector3.Dot(t.forward, wallNormal)) * h.z;
        }

        currentItem.transform.position = hitPoint + wallNormal * (depthAlongNormal + wallHangOffset);
    }

    Vector3 GetClosestPointOnWall(Vector3 point, GameObject wall)
    {
        Vector3 wallPos = wall.transform.position;
        Vector3 wallScale = wall.transform.localScale;
        Quaternion wallRot = wall.transform.rotation;

        Vector3 localPoint = Quaternion.Inverse(wallRot) * (point - wallPos);
        Vector3 halfSize = wallScale * 0.5f;
        Vector3 clampedLocal = new Vector3(
            Mathf.Clamp(localPoint.x, -halfSize.x, halfSize.x),
            Mathf.Clamp(localPoint.y, -halfSize.y, halfSize.y),
            Mathf.Clamp(localPoint.z, -halfSize.z, halfSize.z)
        );

        return wallPos + wallRot * clampedLocal;
    }
    //Zwraca normalną ściany skierowaną w stronę punktu wybiera forward lub -forward na podstawie iloczynu skalarnego
    Vector3 GetWallNormal(GameObject wall, Vector3 fromPoint)
    {
        Vector3 toPoint = fromPoint - wall.transform.position;
        float dot = Vector3.Dot(toPoint, wall.transform.forward);
        return dot > 0 ? wall.transform.forward : -wall.transform.forward;
    }
    //Sprawdza kolizje z ścianami (pomijane dla s_ i n_ na ścianie) i aktualizuje stan walidacji pozycji
    void CheckWallCollisions()
    {
        if (currentItem == null) return;

        bool colliding = false;
        bool isOnWall = (isWallHanging || (hasMagneticSnap && isSnappedToWall));

        var itemCollider = currentItem.GetComponent<Collider>();
        if (itemCollider != null)
        {
            Vector3 itemCenter = itemCollider.bounds.center;
            Vector3 itemSize = itemCollider.bounds.size;

            // Kolizje ze ścianami pomijamy gdy przedmiot wisi na ścianie (s_ lub n_ na ścianie)
            if (!isOnWall)
            {
                GameObject[] walls = GameObject.FindGameObjectsWithTag("Wall");
                GameObject[] quadWalls = GameObject.FindGameObjectsWithTag("QuadWall");

                List<GameObject> allWalls = new List<GameObject>();
                allWalls.AddRange(walls);
                allWalls.AddRange(quadWalls);

                foreach (GameObject wall in allWalls)
                {
                    if (IsItemCollidingWithWall(itemCenter, itemSize,
                        wall.transform.position, wall.transform.localScale, wall.transform.rotation))
                    {
                        colliding = true;
                        Debug.Log($"[ItemManager] KOLIZJA z ścianą: {wall.name}");
                        break;
                    }
                }
            }
        }

        // Kolizje z innymi itemami wyłączone celowo

        if (isOnWall)
        {
            // Na ścianie (s_ i n_) musi być przyciągnięty nie może kolidować z itemami
            if (!isSnappedToWall)
            {
                isValidPosition = false;
            }
            else
            {
                isValidPosition = !colliding;
            }
        }
        else
        {
            // Na podłodze (m_ i n_): nie może kolidować z niczym
            isValidPosition = !colliding;
        }

        if (!isValidPosition)
            Debug.Log("Pozycja NIEPRAWIDŁOWA ");
        else
            Debug.Log("Pozycja PRAWIDŁOWA ");

        UpdateItemColor();
    }

    //Test kolizji OBB przedmiot-ściana transformacja do przestrzeni lokalnej ściany i sprawdzenie nakładania 3 osi
    bool IsItemCollidingWithWall(Vector3 itemCenter, Vector3 itemSize,
        Vector3 wallPosition, Vector3 wallScale, Quaternion wallRotation)
    {
        Vector3 localItemCenter = Quaternion.Inverse(wallRotation) * (itemCenter - wallPosition);
        Vector3 wallHalfSize = wallScale / 2f;
        Vector3 itemHalfSize = itemSize / 2f;

        float zTolerance = 0.01f;

        bool xOverlap = Mathf.Abs(localItemCenter.x) < (wallHalfSize.x + itemHalfSize.x);
        bool yOverlap = Mathf.Abs(localItemCenter.y) < (wallHalfSize.y + itemHalfSize.y);
        bool zOverlap = Mathf.Abs(localItemCenter.z) < (wallHalfSize.z + itemHalfSize.z + zTolerance);

        return xOverlap && yOverlap && zOverlap;
    }

    void UpdateItemColor()
    {
        if (currentItem == null) return;

        var renderer = currentItem.GetComponent<Renderer>();
        if (renderer != null && previewMaterial != null)
        {
            Color c = isValidPosition ? validColor : invalidColor;
            previewMaterial.color = new Color(c.r, c.g, c.b, 0.7f);
            renderer.material = previewMaterial;
        }
    }
    //Finalizuje umieszczanie wyłącza trigger collidera i dodaje do listy umieszczonych
    void PlaceItem()
    {
        if (currentItem == null || !isValidPosition) return;

        bool isOnWall = isWallHanging || (hasMagneticSnap && isSnappedToWall);

        var renderer = currentItem.GetComponent<Renderer>();
        if (renderer != null && originalMaterial != null)
            renderer.material = originalMaterial;

        var collider = currentItem.GetComponent<Collider>();
        if (collider != null) collider.isTrigger = false;

        placedItems.Add(currentItem);

        string typeInfo = isOnWall
            ? $"zawieszony na ścianie ({snappedWall?.name})"
            : "stojący na podłodze";

        Debug.Log($"Item umieszczony: {currentItem.name} ({typeInfo}), rotacja Y: {currentRotationY:F1}°");

        currentItem = null;
        isPlacing = false;
        currentRotationY = 0f;
        isRotatingContinuously = false;
        isSnappedToWall = false;
        snappedWall = null;
        hasMagneticSnap = false;
        isWallHanging = false;
    }
    //Usuwa przedmiot z listy umieszczonych i niszczy GameObject (wywoływane przez ObjectSelector)
    public void RemoveItem(GameObject item)
    {
        if (placedItems.Contains(item))
        {
            placedItems.Remove(item);
            Destroy(item);
        }
    }
    //Usuwa wszystkie umieszczone przedmioty ze sceny i czyści listę
    public void ClearAllItems()
    {
        foreach (GameObject item in placedItems)
        {
            if (item != null) Destroy(item);
        }
        placedItems.Clear();
    }
    //niszczy materiał preview i wyłącza collidery ścian przy niszczeniu komponentu
    void OnDestroy()
    {
        if (previewMaterial != null) Destroy(previewMaterial);
        EnableWallColliders(false);
    }
}