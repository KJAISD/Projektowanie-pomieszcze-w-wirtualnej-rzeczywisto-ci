using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class ObjectSelector : MonoBehaviour
{
    [Header("Selection Mode Control")]
    [SerializeField] public bool isSelectionModeEnabled = false;

    [Header("VR Settings")]
    [SerializeField] private Transform rightHandController;
    [SerializeField] private InputActionReference selectAction;
    [SerializeField] private InputActionReference deleteAction;
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private float rayMaxDistance = 100f;
    [SerializeField] private LayerMask raycastLayers = ~0;

    [Header("Visual Feedback")]
    [SerializeField] private Color highlightColor = new Color(0f, 1f, 0f, 1f); 
    [SerializeField] private Color hoverColor = new Color(1f, 1f, 0f, 1f);

    private GameObject selectedObject = null;
    private GameObject hoveredObject = null;

    private Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
    private List<Renderer> hoveredRenderers = new List<Renderer>();
    private List<Renderer> selectedRenderers = new List<Renderer>();

    private bool wasSelectPressed = false;
    private bool wasDeletePressed = false;
    private bool wasMovePressed = false;

    private ItemManager itemManager;
    private WallBuilderVR wallBuilder;
    private QuadWallManager quadWallManager;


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
                    Debug.Log($"[ObjectSelector] Znaleziono kontroler VR: {controller.name}");
                }
            }
        }

        itemManager = FindObjectOfType<ItemManager>();
        wallBuilder = FindObjectOfType<WallBuilderVR>();
        quadWallManager = FindObjectOfType<QuadWallManager>(); 

    }
    //Aktywuje tryb selekcji obiektów i włącza collidery ścian dla raycasta
    public void ActivateSelectionMode()
    {
        isSelectionModeEnabled = true;
        EnableWallColliders(true);
    }
    //Dezaktywuje tryb selekcji czyści zaznaczenie i hover
    public void DeactivateSelectionMode()
    {
        isSelectionModeEnabled = false;
        ClearSelection();
        ClearHover();
    }
    //Włącza lub wyłącza collidery QuadFront i QuadBack w ścianach dla raycasta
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
    }
    //Obsługuje input i aktualizuje hover nad obiektami
    void Update()
    {
        if (rightHandController == null || !isSelectionModeEnabled)
        {
            ClearHover();
            return;
        }

        HandleInput();
        UpdateHover();
    }
    // Obsługuje przyciski Select, Delete i Move czyli zaznaczanie, usuwanie i przenoszenie obiektów
    void HandleInput()
    {
        float selectValue = 0f;
        float deleteValue = 0f;
        float moveValue = 0f;

        if (selectAction != null)
            selectValue = selectAction.action.ReadValue<float>();
        if (deleteAction != null)
            deleteValue = deleteAction.action.ReadValue<float>();
        if (moveAction != null)
            moveValue = moveAction.action.ReadValue<float>();

        bool isSelectPressed = selectValue > 0.1f;
        bool isDeletePressed = deleteValue > 0.1f;
        bool isMovePressed = moveValue > 0.1f;

        if (isSelectPressed && !wasSelectPressed)
        {
            if (hoveredObject != null)
            {
                SelectObject(hoveredObject);
            }
            else
            {
                ClearSelection();
            }
        }

        if (isDeletePressed && !wasDeletePressed)
        {
            if (selectedObject != null)
            {
                DeleteSelectedObject();
            }
        }

        if (isMovePressed && !wasMovePressed)
        {
            if (selectedObject != null && selectedObject.CompareTag("item"))
            {
                MoveSelectedItem();
            }
        }

        wasSelectPressed = isSelectPressed;
        wasDeletePressed = isDeletePressed;
        wasMovePressed = isMovePressed;
    }
    //Wykonuje raycast i aktualizuje hover podświetla obiekt pod kursorem na żółto
    void UpdateHover()
    {
        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        RaycastHit hit;

        GameObject newHoveredObject = null;

        if (Physics.Raycast(ray, out hit, rayMaxDistance, raycastLayers))
        {
            GameObject hitObject = hit.collider.gameObject;
            newHoveredObject = GetSelectableObject(hitObject);
        }

        if (newHoveredObject != hoveredObject)
        {
            ClearHover();
            hoveredObject = newHoveredObject;
            if (hoveredObject != null && hoveredObject != selectedObject)
            {
                ApplyColorToObject(hoveredObject, hoverColor, hoveredRenderers);
            }
        }
    }
    //Przeszukuje hierarchię w górę od trafionego obiektu zwraca najwyższy obiekt z odpowiednim tagiem
    GameObject GetSelectableObject(GameObject hitObject)
    {
        GameObject highestValidObject = null;
        Transform current = hitObject.transform;
        int depth = 0;

        while (current != null && depth < 10)
        {
            if (current.CompareTag("Door") || current.CompareTag("Window"))
            {
                return current.gameObject;
            }

            if (current.CompareTag("item") || current.CompareTag("Wall") || current.CompareTag("QuadWall"))
            {
                highestValidObject = current.gameObject;
            }

            current = current.parent;
            depth++;
        }

        return highestValidObject;
    }
    //Zaznacza obiekt czyści poprzednie zaznaczenie i aplikuje kolor highlightColor
    void SelectObject(GameObject obj)
    {
        ClearSelection();

        if (obj == hoveredObject)
        {
            RestoreOriginalMaterials(hoveredRenderers);
            hoveredRenderers.Clear();
        }

        selectedObject = obj;
        Debug.Log($"Wybrano obiekt: {obj.name}, Tag: {obj.tag}");

        ApplyColorToObject(obj, highlightColor, selectedRenderers);
    }

    // Aplikuje kolor do wszystkich rendererów obiektu zapisuje oryginalne materiały i włącza emisję
    void ApplyColorToObject(GameObject obj, Color color, List<Renderer> rendererList)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();

        foreach (Renderer renderer in renderers)
        {
            if (!originalMaterials.ContainsKey(renderer))
            {
                originalMaterials[renderer] = renderer.materials;
            }

            Material[] coloredMaterials = new Material[renderer.materials.Length];
            for (int i = 0; i < renderer.materials.Length; i++)
            {
                coloredMaterials[i] = new Material(renderer.materials[i]);

                coloredMaterials[i].color = color;

                coloredMaterials[i].EnableKeyword("_EMISSION");
                coloredMaterials[i].SetColor("_EmissionColor", color * 3f);
            }

            renderer.materials = coloredMaterials;
            rendererList.Add(renderer);
        }
    }
    //Czyści zaznaczenie przywraca oryginalne materiały i resetuje selectedObject
    void ClearSelection()
    {
        if (selectedObject != null)
        {
            RestoreOriginalMaterials(selectedRenderers);
            selectedRenderers.Clear();
            selectedObject = null;
        }
    }
    //Czyści hover przywraca oryginalne materiały jeśli obiekt nie jest zaznaczony
    void ClearHover()
    {
        if (hoveredObject != null)
        {
            if (hoveredObject != selectedObject)
            {
                RestoreOriginalMaterials(hoveredRenderers);
            }

            hoveredRenderers.Clear();
            hoveredObject = null;
        }
    }
    //Przywraca oryginalne materiały dla listy rendererów ze słownika originalMaterials
    void RestoreOriginalMaterials(List<Renderer> rendererList)
    {
        foreach (Renderer renderer in rendererList)
        {
            if (renderer != null && originalMaterials.ContainsKey(renderer))
            {
                renderer.materials = originalMaterials[renderer];
            }
        }
    }
    //Usuwa zaznaczony obiekt wywołuje odpowiednie metody dla item/Wall/Door/Window i czyści referencje
    void DeleteSelectedObject()
    {
        if (selectedObject == null) return;

        string objectType = selectedObject.tag;
        string objectName = selectedObject.name;

        if (objectType == "item" && itemManager != null)
        {
            itemManager.RemoveItem(selectedObject);
        }
        else if ((objectType == "Wall" || objectType == "QuadWall") && wallBuilder != null)
        {
            RemoveWallTilesFromWall(selectedObject);

            wallBuilder.RemoveWall(selectedObject);
        }
        else if ((objectType == "Door" || objectType == "Window") && quadWallManager != null)
        {
            quadWallManager.RemoveDoorOrWindow(selectedObject);

            Renderer[] renderers = selectedObject.GetComponentsInChildren<Renderer>();
            foreach (Renderer renderer in renderers)
            {
                if (originalMaterials.ContainsKey(renderer))
                {
                    originalMaterials.Remove(renderer);
                }
            }

            selectedRenderers.Clear();
            selectedObject = null;

            return;
        }

        Renderer[] allRenderers = selectedObject.GetComponentsInChildren<Renderer>();
        foreach (Renderer renderer in allRenderers)
        {
            if (originalMaterials.ContainsKey(renderer))
            {
                originalMaterials.Remove(renderer);
            }
        }

        Destroy(selectedObject);

        selectedRenderers.Clear();
        selectedObject = null;
    }
    //suwa wszystkie płytki ścienne przypisane do usuwanej ściany sprawdza normalne i Bounds
    void RemoveWallTilesFromWall(GameObject wall)
    {
        GameObject tilesContainer = GameObject.Find("WallTilesContainer");
        if (tilesContainer == null)
        {
            Debug.Log("[ObjectSelector] Brak WallTilesContainer");
            return;
        }

        // Znajduje wszystkie ściany dzieci (QuadFront, QuadBack, QuadLeft, QuadRight)
        List<GameObject> wallChildren = new List<GameObject>();

        // Sprawdza czy to WallQuadTest (rodzic)
        if (wall.name.Contains("WallQuadTest"))
        {
            // Zbiera wszystkie dzieci z tagiem QuadWall
            foreach (Transform child in wall.transform)
            {
                if (child.CompareTag("QuadWall"))
                {
                    wallChildren.Add(child.gameObject);
                }
            }
        }
        else
        {
            wallChildren.Add(wall);
        }

        if (wallChildren.Count == 0)
        {
            return;
        }

        List<GameObject> tilesToRemove = new List<GameObject>();

        // Dla każdej ściany dziecka sprawdza płytki
        foreach (GameObject childWall in wallChildren)
        {
            Vector3 wallNormal = childWall.transform.forward;

            Renderer wallRenderer = childWall.GetComponent<Renderer>();
            if (wallRenderer == null)
            {
                continue;
            }

            Bounds wallBounds = wallRenderer.bounds;

            Bounds expandedBounds = new Bounds(wallBounds.center, wallBounds.size + Vector3.one * 0.5f);



            // Sprawdza wszystkie płytki
            foreach (Transform tile in tilesContainer.transform)
            {
                // Sprawdza czy płytka jest skierowana w tym samym kierunku co ściana
                Vector3 tileNormal = tile.forward;
                float dot = Vector3.Dot(wallNormal, tileNormal);

                // sprawdza czy płytka jest w granicach ściany
                bool isInsideBounds = expandedBounds.Contains(tile.position);


                // Jeśli normalne są podobne I płytka jest w granicach
                if (dot > 0.9f && isInsideBounds)
                {
                    if (!tilesToRemove.Contains(tile.gameObject))
                    {
                        tilesToRemove.Add(tile.gameObject);
                        Debug.Log($"Oznaczono do usunięcia {tile.name}");
                    }
                }
            }
        }

        // Usuwa znalezione płytki
        int removedCount = 0;
        foreach (GameObject tile in tilesToRemove)
        {
            Destroy(tile);
            removedCount++;
        }

        Debug.Log($"Usunięto {removedCount} płytek ");

        if (tilesContainer.transform.childCount == 0)
        {
            Destroy(tilesContainer);
        }
    }
    //Przenosi przedmiot do trybu umieszczania usuwa ze sceny, ładuje prefab i aktywuje ItemManager
    void MoveSelectedItem()
    {
        if (selectedObject == null || !selectedObject.CompareTag("item")) return;
        if (itemManager == null) return;

        string itemName = selectedObject.name.Replace("(Clone)", "").Trim();

        GameObject prefab = Resources.Load<GameObject>($"SModels/{itemName}");

        if (prefab == null)
        {
            return;
        }

        itemManager.RemoveItem(selectedObject);

        Renderer[] renderers = selectedObject.GetComponentsInChildren<Renderer>();
        foreach (Renderer renderer in renderers)
        {
            if (originalMaterials.ContainsKey(renderer))
            {
                originalMaterials.Remove(renderer);
            }
        }

        Destroy(selectedObject);

        selectedRenderers.Clear();
        selectedObject = null;

        DeactivateSelectionMode();

        itemManager.itemPrefab = prefab;
        itemManager.IsItemModeEnabled = true;

    }
    //Wyłącza collidery ścian, czyści zaznaczenie i hover, czyści słownik materiałów
    void OnDestroy()
    {
        EnableWallColliders(false);
        ClearSelection();
        ClearHover();

        originalMaterials.Clear();
    }
}