using UnityEngine;
using UnityEngine.InputSystem;

public class WallPaintManager : MonoBehaviour
{
    [Header("Paint Mode Control")]
    [SerializeField] public bool isPaintModeEnabled = false;

    [Header("Paint Settings")]
    public Color paintColor = Color.red;
    public int textureSize = 512;

    [Header("Preview Settings")]
    [SerializeField] private float rectangleWidth = 1.0f;
    [SerializeField] private float rectangleHeight = 0.6f;
    [SerializeField] private float distanceFromWall = 0.01f;
    [SerializeField] private float heightStep = 0.10f;
    [SerializeField] private float minHeight = 0.1f;
    [SerializeField] private float maxHeight = 5.0f;

    [Header("VR Settings")]
    [SerializeField] private Transform rightHandController;
    [SerializeField] private InputActionReference selectAction;
    [SerializeField] private InputActionReference increaseHeightAction;
    [SerializeField] private InputActionReference decreaseHeightAction;
    [SerializeField] private float rayMaxDistance = 100f;
    [SerializeField] private LayerMask raycastLayers = ~0;

    private Camera playerCamera;
    private Texture2D paintTexture;
    private Material wallMaterial;
    private GameObject previewQuad;
    private Material previewMaterial;
    private bool wasSelectPressed = false;
    private bool wasIncreasePressed = false;
    private bool wasDecreasePressed = false;

    void Start()
    {
        playerCamera = Camera.main;
        if (playerCamera == null)
        {
            playerCamera = FindObjectOfType<Camera>();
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
                    Debug.Log($"[WallPaintManager] Znaleziono kontroler VR: {controller.name}");
                }
            }
        }


        CreatePreviewQuad();
    }
    //Aktywuje tryb malowania œcian
    public void ActivatePaintMode()
    {
        isPaintModeEnabled = true;
    }
    //Dezaktywuje tryb malowania i ukrywa quad podgl¹du
    public void DeactivatePaintMode()
    {
        isPaintModeEnabled = false;
        HidePreview();
    }
    //obs³uguje regulacjê wysokoœci prostok¹ta i proces malowania
    void Update()
    {
        if (rightHandController == null || !isPaintModeEnabled)
        {
            HidePreview();
            return;
        }

        HandleHeightAdjustment();
        HandlePaintVR();
    }
    //Obs³uguje przyciski zwiêkszania/zmniejszania wysokoœci prostok¹ta zmienia o heightStep z ograniczeniem do min/max
    void HandleHeightAdjustment()
    {
        float increaseValue = 0f;
        float decreaseValue = 0f;

        if (increaseHeightAction != null)
        {
            increaseValue = increaseHeightAction.action.ReadValue<float>();
        }

        if (decreaseHeightAction != null)
        {
            decreaseValue = decreaseHeightAction.action.ReadValue<float>();
        }

        bool isIncreasePressed = increaseValue > 0.1f;
        bool isDecreasePressed = decreaseValue > 0.1f;

        if (isIncreasePressed && !wasIncreasePressed)
        {
            float newHeight = rectangleHeight + heightStep;
            newHeight = Mathf.Clamp(newHeight, minHeight, maxHeight);

            if (newHeight != rectangleHeight)
            {
                rectangleHeight = newHeight;
                UpdatePreviewScale();
            }
        }

        if (isDecreasePressed && !wasDecreasePressed)
        {
            float newHeight = rectangleHeight - heightStep;
            newHeight = Mathf.Clamp(newHeight, minHeight, maxHeight);

            if (newHeight != rectangleHeight)
            {
                rectangleHeight = newHeight;
                UpdatePreviewScale();
            }
        }

        wasIncreasePressed = isIncreasePressed;
        wasDecreasePressed = isDecreasePressed;
    }
    //Aktualizuje skalê lokaln¹ quada podgl¹du na podstawie rectangleWidth i rectangleHeight
    void UpdatePreviewScale()
    {
        if (previewQuad != null)
        {
            previewQuad.transform.localScale = new Vector3(rectangleWidth, rectangleHeight, 1f);
        }
    }
    //wykonuje raycast, wyœwietla podgl¹d na œcianie i maluje po naciœniêciu Select
    void HandlePaintVR()
    {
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
            ShowPreviewOnWall(hit);

            if (isSelectPressed && !wasSelectPressed)
            {
                PaintPreviewArea(hit);
            }
        }
        else
        {
            HidePreview();
        }

        wasSelectPressed = isSelectPressed;
    }
    //Wyœwietla quad podgl¹du na œcianie oblicza pozycjê z ograniczeniem i ustawia rotacjê wzglêdem normalnej
    void ShowPreviewOnWall(RaycastHit hit)
    {
        if (previewQuad == null) return;

        Vector3 hitPoint = hit.point;
        Vector3 wallNormal = hit.normal;
        Vector3 previewPosition = CalculatePreviewPosition(hitPoint, wallNormal, hit.transform);

        previewQuad.transform.position = previewPosition + wallNormal * distanceFromWall;
        previewQuad.transform.rotation = Quaternion.LookRotation(wallNormal);

        if (!previewQuad.activeInHierarchy)
        {
            previewQuad.SetActive(true);
        }
    }
    //Oblicza pozycjê œrodka prostok¹ta na œcianie z ograniczeniem do granic zapobiega wyjœciu poza krawêdzie
    Vector3 CalculatePreviewPosition(Vector3 hitPoint, Vector3 wallNormal, Transform wallTransform)
    {
        Vector3 localHitPoint = wallTransform.InverseTransformPoint(hitPoint);
        Vector3 wallScale = wallTransform.lossyScale;

        float wallLeft = -0.5f;
        float wallRight = 0.5f;
        float wallBottom = -0.5f;
        float wallTop = 0.5f;

        float halfRectWidth = (rectangleWidth / wallScale.x) * 0.5f;
        float halfRectHeight = (rectangleHeight / wallScale.y) * 0.5f;

        float localX = Mathf.Clamp(localHitPoint.x, wallLeft + halfRectWidth, wallRight - halfRectWidth);
        float localY = Mathf.Clamp(localHitPoint.y, wallBottom + halfRectHeight, wallTop - halfRectHeight);

        Vector3 localPreviewPosition = new Vector3(localX, localY, localHitPoint.z);
        Vector3 worldPosition = wallTransform.TransformPoint(localPreviewPosition);

        return worldPosition;
    }
    // Ukrywa quad podgl¹du jeœli jest aktywny
    void HidePreview()
    {
        if (previewQuad != null && previewQuad.activeInHierarchy)
        {
            previewQuad.SetActive(false);
        }
    }
    // Maluje obszar prostok¹ta na œcianie przygotowuje teksturê i wywo³uje malowanie pikseli
    void PaintPreviewArea(RaycastHit hit)
    {
        Transform wallTransform = hit.transform;
        Vector3 hitPoint = hit.point;
        Vector3 wallNormal = hit.normal;

        Vector3 previewPosition = CalculatePreviewPosition(hitPoint, wallNormal, wallTransform);
        Vector3 localPreviewPosition = wallTransform.InverseTransformPoint(previewPosition);

        PrepareWallForPainting(hit.collider);

        Vector3 wallScale = wallTransform.lossyScale;
        float halfRectWidth = (rectangleWidth / wallScale.x) * 0.5f;
        float halfRectHeight = (rectangleHeight / wallScale.y) * 0.5f;

        Vector2 minUV = new Vector2(
            localPreviewPosition.x - halfRectWidth + 0.5f,
            localPreviewPosition.y - halfRectHeight + 0.5f
        );

        Vector2 maxUV = new Vector2(
            localPreviewPosition.x + halfRectWidth + 0.5f,
            localPreviewPosition.y + halfRectHeight + 0.5f
        );

        PaintRectangleOnWall(minUV, maxUV);

    }
    //Przygotowuje œcianê do malowania tworzy now¹ teksturê 512x512 bia³¹ lub pobiera istniej¹c¹ PaintTexture
    void PrepareWallForPainting(Collider wallCollider)
    {
        Renderer renderer = wallCollider.GetComponent<Renderer>();
        if (renderer == null) return;

        if (renderer.material.mainTexture == null || !renderer.material.mainTexture.name.Contains("PaintTexture"))
        {
            // Tworzy now¹ teksturê do malowania
            paintTexture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);

            // Wype³nia bia³ym kolorem (bazowa tekstura)
            Color[] pixels = new Color[textureSize * textureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color.white;
            }
            paintTexture.SetPixels(pixels);
            paintTexture.Apply();
            paintTexture.name = "PaintTexture_" + wallCollider.name;

            // Tworzy nowy materia³ z tekstur¹
            wallMaterial = new Material(renderer.material);
            wallMaterial.mainTexture = paintTexture;
            renderer.material = wallMaterial;

        }
        else
        {
            paintTexture = (Texture2D)renderer.material.mainTexture;
            wallMaterial = renderer.material;
        }
    }
    //Maluje prostok¹t na teksturze œciany 
    void PaintRectangleOnWall(Vector2 minUV, Vector2 maxUV)
    {
        if (paintTexture == null || wallMaterial == null) return;

        Vector2 size = maxUV - minUV;
        if (size.x < 0.01f || size.y < 0.01f)
        {
            return;
        }

        int minX = Mathf.FloorToInt(minUV.x * textureSize);
        int minY = Mathf.FloorToInt(minUV.y * textureSize);
        int maxX = Mathf.CeilToInt(maxUV.x * textureSize);
        int maxY = Mathf.CeilToInt(maxUV.y * textureSize);

        minX = Mathf.Clamp(minX, 0, textureSize - 1);
        minY = Mathf.Clamp(minY, 0, textureSize - 1);
        maxX = Mathf.Clamp(maxX, 0, textureSize - 1);
        maxY = Mathf.Clamp(maxY, 0, textureSize - 1);

        // Maluje prostok¹t na teksturze u¿ywaj¹c paintColor
        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                paintTexture.SetPixel(x, y, paintColor);
            }
        }

        paintTexture.Apply();

    }
    //Tworzy GameObject quada podgl¹du z meshem
    void CreatePreviewQuad()
    {
        previewQuad = new GameObject("WallPaint_Preview_Quad");

        MeshFilter meshFilter = previewQuad.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = previewQuad.AddComponent<MeshRenderer>();

        meshFilter.mesh = CreateQuadMesh();

        previewMaterial = new Material(Shader.Find("Unlit/Color"));
        previewMaterial.color = paintColor;

        meshRenderer.material = previewMaterial;

        previewQuad.transform.localScale = new Vector3(rectangleWidth, rectangleHeight, 1f);
        previewQuad.SetActive(false);

    }
    //Tworzy mesh prostok¹ta 1x1 z wierzcho³kami
    Mesh CreateQuadMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "WallPaint_Preview_Quad_Mesh";

        Vector3[] vertices = new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f)
        };

        int[] triangles = new int[]
        {
            0, 1, 2,
            0, 2, 3
        };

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
    //Resetuje wszystkie tekstury malowania na œcianach QuadWall do bia³ego koloru
    public void ClearAllPaintings()
    {
        GameObject[] quadWalls = GameObject.FindGameObjectsWithTag("QuadWall");
        int count = 0;

        foreach (GameObject wall in quadWalls)
        {
            Renderer renderer = wall.GetComponent<Renderer>();
            if (renderer != null && renderer.material.mainTexture != null &&
                renderer.material.mainTexture.name.Contains("PaintTexture"))
            {
                // Przywróæ bia³¹ teksturê
                Texture2D tex = (Texture2D)renderer.material.mainTexture;
                Color[] pixels = new Color[tex.width * tex.height];
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = Color.white;
                }
                tex.SetPixels(pixels);
                tex.Apply();

                count++;
            }
        }

    }
    //Ustawia kolor malowania i aktualizuje kolor materia³u podgl¹du
    public void SetPaintColor(Color newColor)
    {
        paintColor = newColor;

        if (previewMaterial != null)
        {
            previewMaterial.color = paintColor; 
        }

    }
    //Ustawia wymiary prostok¹ta malowania i aktualizuje skalê podgl¹du
    public void SetRectangleDimensions(float width, float height)
    {
        rectangleWidth = width;
        rectangleHeight = height;
        UpdatePreviewScale();
    }

    //Ustawia krok zmiany wysokoœci dla przycisków regulacji
    public void SetHeightStep(float step)
    {
        heightStep = step;
    }
    //Ustawia limity min/max wysokoœci i clampuje aktualn¹ wysokoœæ do zakresu
    public void SetHeightLimits(float min, float max)
    {
        minHeight = min;
        maxHeight = max;
        rectangleHeight = Mathf.Clamp(rectangleHeight, minHeight, maxHeight);
        UpdatePreviewScale();
    }
    //Niszczy quad podgl¹du i materia³ preview
    void OnDestroy()
    {
        if (previewQuad != null)
        {
            DestroyImmediate(previewQuad);
        }

        if (previewMaterial != null)
        {
            DestroyImmediate(previewMaterial);
        }
    }
}