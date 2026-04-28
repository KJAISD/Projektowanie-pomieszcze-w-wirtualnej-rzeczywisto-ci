using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

public class VRMenuController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private UIDocument menuUIDocument; 
    [SerializeField] private MenuController menuController; 

    [Header("VR Settings")]
    [SerializeField] private Transform vrCamera;
    [SerializeField] private InputActionReference toggleMenuAction;

    [Header("Menu Positioning")]
    [SerializeField] private float distanceFromCamera = 1.0f;
    [SerializeField] private Vector3 menuOffset = new Vector3(0f, 0f, 0f);
    [SerializeField] private Vector2 menuSize = new Vector2(1920, 1080);
    [SerializeField] private float menuScale = 0.0015f;

    private RenderTexture renderTexture;
    private Canvas worldCanvas;
    private UnityEngine.UI.RawImage canvasImage;

    private bool isMenuVisible = false;
    private bool wasTogglePressed = false;

    void Start()
    {
        if (vrCamera == null)
        {
            vrCamera = Camera.main?.transform;
            if (vrCamera == null)
            {
                vrCamera = FindObjectOfType<Camera>()?.transform;
            }
        }

        if (vrCamera == null)
        {
            return;
        }

        if (menuUIDocument == null)
        {
            return;
        }

        if (menuController == null)
        {
        }

        SetupVRCanvas();
        SetMenuVisibility(false); 

    }

    void SetupVRCanvas()
    {
        renderTexture = new RenderTexture((int)menuSize.x, (int)menuSize.y, 0, RenderTextureFormat.ARGB32);
        renderTexture.Create();

        if (menuUIDocument.panelSettings == null)
        {
            menuUIDocument.panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        }

        menuUIDocument.panelSettings.targetTexture = renderTexture;
        menuUIDocument.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
        menuUIDocument.panelSettings.scale = 1f;


        GameObject canvasObj = new GameObject("VRMenuCanvas");
        canvasObj.transform.SetParent(vrCamera, false);

        worldCanvas = canvasObj.AddComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;

        RectTransform canvasRect = worldCanvas.GetComponent<RectTransform>();
        canvasRect.sizeDelta = menuSize;
        canvasRect.localScale = new Vector3(menuScale, menuScale, menuScale);

        canvasRect.localPosition = new Vector3(menuOffset.x, menuOffset.y, distanceFromCamera);
        canvasRect.localRotation = Quaternion.identity;

        GameObject imageObj = new GameObject("MenuImage");
        imageObj.transform.SetParent(canvasObj.transform, false);

        canvasImage = imageObj.AddComponent<UnityEngine.UI.RawImage>();
        canvasImage.texture = renderTexture;

        RectTransform imageRect = canvasImage.GetComponent<RectTransform>();
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.sizeDelta = Vector2.zero;

    }

    void Update()
    {
        if (vrCamera == null || worldCanvas == null) return;

        HandleToggleInput();
    }

    void HandleToggleInput()
    {
        if (toggleMenuAction == null) return;

        float toggleValue = toggleMenuAction.action.ReadValue<float>();
        bool isTogglePressed = toggleValue > 0.1f;

        if (isTogglePressed && !wasTogglePressed)
        {
            ToggleMenu();
        }

        wasTogglePressed = isTogglePressed;
    }

    public void ToggleMenu()
    {
        isMenuVisible = !isMenuVisible;
        SetMenuVisibility(isMenuVisible);

    }

    public void SetMenuVisibility(bool visible)
    {
        isMenuVisible = visible;

        if (worldCanvas != null)
        {
            worldCanvas.gameObject.SetActive(visible);
        }

        if (menuController != null)
        {
        }
    }

    public void ShowMenu()
    {
        SetMenuVisibility(true);
    }

    public void HideMenu()
    {
        SetMenuVisibility(false);
    }

    public bool IsMenuVisible()
    {
        return isMenuVisible;
    }

    void OnDestroy()
    {
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }

        if (worldCanvas != null)
        {
            Destroy(worldCanvas.gameObject);
        }
    }
}