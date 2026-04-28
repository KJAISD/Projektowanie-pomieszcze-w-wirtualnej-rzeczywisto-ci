using UnityEngine;
using UnityEngine.InputSystem;

public class P1DragDropController : MonoBehaviour
{
    [Header("VR Settings")]
    public Transform rightHandController;
    public InputActionReference selectAction;
    public float rayMaxDistance = 100f;
    public LayerMask raycastLayers = ~0;

    [Header("Paint Settings")]
    public Color paintColor = Color.red;
    public int textureSize = 512;
    public int brushSize = 20; 

    [Header("Mode Control")]
    [SerializeField] private bool isP1ModeEnabled = false;

    private bool wasSelectPressed = false;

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
                    Debug.Log($"[P1Controller] Znaleziono kontroler VR: {controller.name}");
                }
            }
        }
    }

    // Publiczne metody do kontroli trybu (dla CustomButtonEvent)
    public void ActivateP1Mode()
    {
        isP1ModeEnabled = true;
        Debug.Log("[P1Controller] P1 mode AKTYWOWANY");
    }

    public void DeactivateP1Mode()
    {
        isP1ModeEnabled = false;
        Debug.Log("[P1Controller] P1 mode WY£¥CZONY");
    }

    void Update()
    {
        if (rightHandController == null || !isP1ModeEnabled)
        {
            return;
        }

        HandleVRInput();
    }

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
            PerformClick();
        }

        wasSelectPressed = isSelectPressed;
    }

    void PerformClick()
    {
        Ray ray = new Ray(rightHandController.position, rightHandController.forward);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, rayMaxDistance, raycastLayers))
        {
            if (hit.collider.CompareTag("QuadWall"))
            {
                PaintOnWall(hit.collider, hit.textureCoord);
            }
        }
    }

    void PaintOnWall(Collider wallCollider, Vector2 hitUV)
    {
        Renderer renderer = wallCollider.GetComponent<Renderer>();
        if (renderer == null) return;

        // Przygotuj teksturê do malowania jeœli jeszcze nie istnieje
        Texture2D paintTexture = PrepareWallForPainting(wallCollider, renderer);
        if (paintTexture == null) return;

        // Oblicz pozycjê w pikselach
        int centerX = Mathf.RoundToInt(hitUV.x * textureSize);
        int centerY = Mathf.RoundToInt(hitUV.y * textureSize);

        int halfBrush = brushSize / 2;

        for (int x = centerX - halfBrush; x <= centerX + halfBrush; x++)
        {
            for (int y = centerY - halfBrush; y <= centerY + halfBrush; y++)
            {
                // SprawdŸ czy piksel jest w granicach tekstury
                if (x >= 0 && x < textureSize && y >= 0 && y < textureSize)
                {
                    float distance = Vector2.Distance(
                        new Vector2(x, y),
                        new Vector2(centerX, centerY)
                    );

                    if (distance <= halfBrush)
                    {
                        paintTexture.SetPixel(x, y, paintColor);
                    }
                }
            }
        }

        paintTexture.Apply();

    }

    Texture2D PrepareWallForPainting(Collider wallCollider, Renderer renderer)
    {
        // SprawdŸ czy œciana ma ju¿ teksturê do malowania
        if (renderer.material.mainTexture == null ||
            !renderer.material.mainTexture.name.Contains("PaintTexture"))
        {
            // Stwórz now¹ teksturê do malowania
            Texture2D paintTexture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);

            // Wype³nij bia³ym kolorem (bazowa tekstura)
            Color[] pixels = new Color[textureSize * textureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color.white;
            }
            paintTexture.SetPixels(pixels);
            paintTexture.Apply();
            paintTexture.name = "PaintTexture_" + wallCollider.name;

            // Stwórz nowy materia³ z tekstur¹
            Material wallMaterial = new Material(renderer.material);
            wallMaterial.mainTexture = paintTexture;
            renderer.material = wallMaterial;

            return paintTexture;
        }
        else
        {
            // U¿yj istniej¹cej tekstury
            return (Texture2D)renderer.material.mainTexture;
        }
    }

    // Metoda do czyszczenia malunków na wszystkich œcianach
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

    // Metoda do zmiany koloru malowania
    public void SetPaintColor(Color newColor)
    {
        paintColor = newColor;
        Debug.Log($"[P1Controller] Paint color changed to: {paintColor}");
    }

    // Metoda do zmiany rozmiaru pêdzla
    public void SetBrushSize(int newSize)
    {
        brushSize = Mathf.Clamp(newSize, 1, 100);
        Debug.Log($"[P1Controller] Brush size changed to: {brushSize}");
    }
}