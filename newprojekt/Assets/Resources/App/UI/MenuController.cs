using UnityEngine;
using UnityEngine.UIElements;

public class MenuController : MonoBehaviour
{
    private VisualElement leftMenu;
    private VisualElement rightMenu;

    private Button btnSciany;
    private Button btnPodloga;
    private Button btnMalowanie;
    private Button btnOkna;
    private Button btnDrzwi;
    private Button btnLazienka;
    private Button btnSalon;
    private Button btnKuchnia;
    private Button btnSypialnia;
    Button btnWybierz;
    Button btnSave;
    Button btnExit2;

    private ItemManager itemManager;
    private QuadWallManager quadWallManager;
    private WallBuilderVR wallBuilderManager;
    private FloorBuilder floorBuilderManager;
    private WallPaintManager wallPaintManager;
    private ObjectSelector objectSelector;
    private PerformanceStats performanceStats;
    private bool isPerformanceStatsEnabled = false;
    private ProjectSaveManager projectSaveManager;
    private WallTilesManager wallTilesManager;


    private Transform xrOrigin; 
    private int currentViewMode = 1; 
    private readonly float[] viewHeights = { 1.80f, 3.0f, 4.0f };

    private void OnEnable()
    {
        itemManager = FindObjectOfType<ItemManager>();
        quadWallManager = FindObjectOfType<QuadWallManager>();
        wallBuilderManager = FindObjectOfType<WallBuilderVR>();
        floorBuilderManager = FindObjectOfType<FloorBuilder>();
        wallPaintManager = FindObjectOfType<WallPaintManager>();
        objectSelector = FindObjectOfType<ObjectSelector>();
        performanceStats = FindObjectOfType<PerformanceStats>();
        projectSaveManager = FindObjectOfType<ProjectSaveManager>();
        wallTilesManager = FindObjectOfType<WallTilesManager>();

        if (wallTilesManager == null)
        {
            Debug.LogError("WallTilesManager nie został znaleziony w scenie");
        }

        if (itemManager == null)
        {
            Debug.LogError("ItemManager nie został znaleziony w scenie");
        }
        if (quadWallManager == null)
        {
            Debug.LogError("quadWallManager nie został znaleziony w scenie");
        }
        if (wallBuilderManager == null)
        {
            Debug.LogError("wallBuilderManager nie został znaleziony w scenie");
        }
        if (floorBuilderManager == null)
        {
            Debug.LogError("floorBuilderManager nie został znaleziony w scenie");
        }
        if (wallPaintManager == null)
        {
            Debug.LogError("wallPaintManager nie został znaleziony w scenie");
        }
        if (objectSelector == null)
        {
            Debug.LogError("objectSelector nie został znaleziony w scenie");
        }
        if (performanceStats == null)
        {
            Debug.LogError("PerformanceStats nie został znaleziony w scenie");
        }
        if (projectSaveManager == null)
        {
            Debug.LogError("ProjectSaveManager nie został znaleziony w scenie");
        }

        GameObject xrOriginObj = GameObject.Find("XR Origin Hands (XR Rig)");
        if (xrOriginObj == null)
        {
            xrOriginObj = GameObject.Find("XR Origin");
        }

        if (xrOriginObj != null)
        {
            xrOrigin = xrOriginObj.transform;
            Debug.Log($"Znaleziono XR Origin: {xrOrigin.name}");
        }
        else
        {
            Debug.LogError("XR Origin nie został znaleziony w scenie!");
        }
        var root = GetComponent<UIDocument>().rootVisualElement;

        leftMenu = root.Q<VisualElement>("leftMenu");
        rightMenu = root.Q<VisualElement>("rightMenu");

        btnSciany = leftMenu.Q<Button>("Sciany");
        btnPodloga = leftMenu.Q<Button>("Podloga");
        btnMalowanie = leftMenu.Q<Button>("Malowanie");
        btnOkna = leftMenu.Q<Button>("Okna");
        btnDrzwi = leftMenu.Q<Button>("Drzwi");
        btnWybierz = leftMenu.Q<Button>("Wybierz");
        btnSave = leftMenu.Q<Button>("SaveButton");
        btnLazienka = leftMenu.Q<Button>("Lazienka");
        btnSalon = leftMenu.Q<Button>("Salon");
        btnKuchnia = leftMenu.Q<Button>("Kuchnia");
        btnSypialnia = leftMenu.Q<Button>("Sypialnia");
        btnExit2 = leftMenu.Q<Button>("ExitButton");



        if (btnWybierz != null)
        {
            btnWybierz.clicked += () => { DisableItemMode(); objectSelector.ActivateSelectionMode(); };
        }
        if (btnSave != null)
        {
            btnSave.clicked += () =>
            {
                if (projectSaveManager != null)
                {
                    projectSaveManager.SaveProject("MyProject");
                    Debug.Log("Projekt zapisany!");
                }
            };
        }

        Button btnViewHeight = leftMenu.Q<Button>("ViewHeightButton");
        if (btnViewHeight != null)
        {
            btnViewHeight.clicked += () =>
            {
                CycleViewHeight(btnViewHeight);
            };
        }
        if (btnExit2 != null)
        {
            btnExit2.clicked += () =>
            {
                Application.Quit();
                Debug.Log("Aplikacja zamknięta");
            };
        }
        btnSciany.clicked += () => { DisableItemMode(); ShowScianyMenu(); quadWallManager.SetCollidersForAllQuadWalls(false);  };
        btnPodloga.clicked += () => { DisableItemMode(); ShowPodlogaMenu(); quadWallManager.SetCollidersForAllQuadWalls(true);  };
        btnMalowanie.clicked += () => { DisableItemMode(); ShowMalowanieMenu(); quadWallManager.SetCollidersForAllQuadWalls(true); };
        btnOkna.clicked += () => { DisableItemMode(); ShowWindowsList(); quadWallManager.SetCollidersForAllQuadWalls(true); };
        btnDrzwi.clicked += () => { DisableItemMode(); ShowDoorsList(); quadWallManager.SetCollidersForAllQuadWalls(true); };
        btnLazienka.clicked += () => { DisableItemMode(); ShowLazienkaMenu(); quadWallManager.SetCollidersForAllQuadWalls(true); };
        btnSalon.clicked += () => { DisableItemMode(); ShowSalonMenu(); quadWallManager.SetCollidersForAllQuadWalls(true); };
        btnKuchnia.clicked += () => { DisableItemMode(); ShowKuchniaMenu(); quadWallManager.SetCollidersForAllQuadWalls(true); };
        btnSypialnia.clicked += () => { DisableItemMode(); ShowSypialniaMenu(); quadWallManager.SetCollidersForAllQuadWalls(true); };

        Button performanceButton = leftMenu.Q<Button>("PerformanceButton");
        if (performanceButton != null && performanceStats != null)
        {
            performanceButton.clicked += () =>
            {
                isPerformanceStatsEnabled = !isPerformanceStatsEnabled;
                performanceStats.SetShowStats(isPerformanceStatsEnabled);

                performanceButton.text = isPerformanceStatsEnabled ? "FPS: ON" : "FPS: OFF";

                Debug.Log($"Performance Stats: {(isPerformanceStatsEnabled ? "WŁĄCZONE" : "WYŁĄCZONE")}");
            };
        }

    }
    private void CycleViewHeight(Button button)
    {
        if (xrOrigin == null)
        {
            Debug.LogError("XR Origin nie jest przypisany!");
            return;
        }

        currentViewMode++;
        if (currentViewMode > 3)
        {
            currentViewMode = 1;
        }

        Vector3 currentPosition = xrOrigin.position;

        float newHeight = viewHeights[currentViewMode - 1]; 
        Vector3 newPosition = new Vector3(currentPosition.x, newHeight, currentPosition.z);

        xrOrigin.position = newPosition;

        button.text = $"Widok {currentViewMode}";

        Debug.Log($"Zmieniono widok na: {currentViewMode} (wysokość: {newHeight}m)");
        Debug.Log($"Nowa pozycja XR Origin: {xrOrigin.position}");
    }

    private void ClearRight()
    {
        rightMenu.Clear();
    }

    private void DisableItemMode()
    {
        if (itemManager != null)
        {
            itemManager.IsItemModeEnabled = false;
            Debug.Log("Item Mode wyłączony");
        }
        if (quadWallManager != null)
        {
            quadWallManager.isW1ModeEnabled2 = false;
            quadWallManager.SetCutMode(false);

            Debug.Log("Item Mode wyłączony");
        }
        if (wallBuilderManager != null)
        {
            wallBuilderManager.DeactivateWallMode();
            Debug.Log("Wall Mode wyłączony");
        }
        if (floorBuilderManager != null)
        {
            floorBuilderManager.DeactivateRamkaMode();
            Debug.Log("Floor Mode wyłączony");
        }
        if (wallPaintManager != null)
        {
            wallPaintManager.DeactivatePaintMode();
            Debug.Log("Paint Mode wyłączony");
        }
        if (objectSelector != null)
        {
            objectSelector.DeactivateSelectionMode();
            Debug.Log("Selection Mode wyłączony");
        }
        if (wallTilesManager != null)
        {
            wallTilesManager.DeactivateTilesMode();
            Debug.Log("Wall Tiles Mode wyłączony");
        }

    }

    private void EnableItemMode()
    {
        if (itemManager != null)
        {
            itemManager.IsItemModeEnabled = true;
            Debug.Log("Item Mode włączony");
        }
    }

    private Button CreateButton(string text, System.Action onClick)
    {
        Button btn = new Button { text = text };
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.clicked += () =>
        {
            DisableItemMode(); 
            onClick?.Invoke();
        };
        return btn;
    }
    private Button CreateWallButton(string text, System.Action onClick)
    {
        Button btn = new Button { text = text };
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.clicked += () =>
        {
            DisableItemMode();
            wallBuilderManager.ActivateWallMode();
            onClick?.Invoke();
        };
        return btn;
    }
    private Button CreateCutButton(string text, System.Action onClick)
    {
        Button btn = new Button { text = text };
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.clicked += () =>
        {
            DisableItemMode();
            quadWallManager.SetCutMode(true);
            onClick?.Invoke();
        };
        return btn;
    }
    private Button CreateSelectButton(string text, System.Action onClick)
    {
        Button btn = new Button { text = text };
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.clicked += () =>
        {
            DisableItemMode();
            objectSelector.ActivateSelectionMode();
            onClick?.Invoke();
        };
        return btn;
    }


    private Button CreateMalowanieButton(string colorName, Texture2D texture, Color paintColor, System.Action onClick)
    {
        Button btn = new Button();
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.AddToClassList("neumo-button-image");

        var image = new Image();
        image.image = texture;
        image.style.width = 100;
        image.style.height = 100;
        btn.Add(image);

        btn.clicked += () =>
        {
            if (wallPaintManager != null)
            {
                wallPaintManager.SetPaintColor(paintColor);
                DisableItemMode();
                quadWallManager.SetCollidersForAllQuadWalls(true);
                wallPaintManager.ActivatePaintMode();
                Debug.Log($"Ustawiono kolor malowania na: {colorName} ({paintColor})");
            }
            else
            {
                Debug.LogError("WallPaintManager nie został znaleziony");
            }
            onClick?.Invoke();
        };

        return btn;
    }
    private Button CreateSeatButton(string seatName, Texture2D texture, string modelName, System.Action onClick)
    {
        Button btn = new Button();
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.AddToClassList("neumo-button-image");

        var image = new Image();
        image.image = texture;
        image.style.width = 100;
        image.style.height = 100;
        btn.Add(image);
        var label = new Label(seatName);
        label.style.color = Color.black;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        label.style.marginTop = 5;
        btn.Add(label);

        btn.clicked += () =>
        {
            GameObject model = Resources.Load<GameObject>($"SModels/{modelName}");

            if (model != null && itemManager != null)
            {
                itemManager.itemPrefab = model;
                EnableItemMode(); 
                quadWallManager.SetCollidersForAllQuadWalls(true);

                Debug.Log($"Ustawiono itemPrefab na: {modelName}");
            }
            else
            {
                Debug.LogError($"Nie można załadować modelu: SModels/{modelName}");
            }

            onClick?.Invoke();
        };

        return btn;
    }
   


    private Button CreateTileButton(string TileName, Texture2D texture, string modelName, System.Action onClick)
    {
        Button btn = new Button();
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.AddToClassList("neumo-button-image");

        var image = new Image();
        image.image = texture;
        image.style.width = 100;
        image.style.height = 100;
        btn.Add(image);

        var label = new Label(TileName);
        label.style.color = Color.white;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        label.style.marginTop = 5;
        btn.Add(label);

        btn.clicked += () =>
        {
            GameObject model = Resources.Load<GameObject>($"TModels/{modelName}");

            if (model != null && itemManager != null)
            {
                floorBuilderManager.SetQuadPrefab(model);
                floorBuilderManager.ActivateRamkaMode();
                Debug.Log($"Ustawiono QuadPrefab na: {modelName}");
            }
            else
            {
                Debug.LogError($"Nie można załadować modelu: TModels/{modelName}");
            }

            onClick?.Invoke();
        };

        return btn;
    }
    private Button CreateWindowButton(string windowName, Texture2D texture, string modelName, System.Action onClick)
    {
        Button btn = new Button();
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.AddToClassList("neumo-button-image");

        var image = new Image();
        image.image = texture;
        image.style.width = 100;
        image.style.height = 100;
        btn.Add(image);

        btn.clicked += () =>
        {
            GameObject model = Resources.Load<GameObject>($"WModels/{modelName}");

            if (model != null && quadWallManager != null)
            {

                quadWallManager.SetDoorOrWindowPrefab(model);
                quadWallManager.SetW1Mode(true);
                Debug.Log($"Ustawiono windowPrefab na: {modelName}");
            }
            else
            {
                Debug.LogError($"Nie można załadować modelu: WModels/{modelName}");
            }

            onClick?.Invoke();
        };

        return btn;
    }

    private Button CreateDoorButton(string doorName, Texture2D texture, string modelName, System.Action onClick)
    {
        Button btn = new Button();
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.AddToClassList("neumo-button-image");

        var image = new Image();
        image.image = texture;
        image.style.width = 100;
        image.style.height = 100;
        btn.Add(image);

        btn.clicked += () =>
        {
            GameObject model = Resources.Load<GameObject>($"DModels/{modelName}");

            if (model != null && quadWallManager != null)
            {

                quadWallManager.SetDoorOrWindowPrefab(model);
                quadWallManager.SetW1Mode(true);
                Debug.Log($"Ustawiono doorPrefab na: {modelName}");
            }
            else
            {
                Debug.LogError($"Nie można załadować modelu: DModels/{modelName}");
            }

            onClick?.Invoke();
        };

        return btn;
    }

    private void CreateBackButton(System.Action onClick)
    {
        Button back = new Button();
        back.text = "← Wróć";
        back.AddToClassList("neumo-button");
        back.AddToClassList("unity-button");
        back.AddToClassList("backButton");
        back.clicked += () =>
        {
            DisableItemMode(); 
            onClick?.Invoke();
        };
        rightMenu.Add(back);
    }

    // MENU : ŚCIANY
    private void ShowScianyMenu()
    {
        ClearRight();

        rightMenu.Add(CreateWallButton("Wstaw", () => Debug.Log("Wstaw ścianę")));
        rightMenu.Add(CreateCutButton("Wytnij", () => Debug.Log("Wytnij ścianę")));
    }

    // MENU : PODŁOGA
    private void ShowPodlogaMenu()
    {
        ClearRight();

        rightMenu.Add(CreateButton("Płytki", () => ShowTilesList()));
        rightMenu.Add(CreateButton("Panele", () => ShowTiles()));
    }

    private void ShowTiles()
    {
        ClearRight();

        CreateBackButton(ShowPodlogaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D tile2 = Resources.Load<Texture2D>("Tiles/t2");
        Texture2D tile3 = Resources.Load<Texture2D>("Tiles/t3");
        Texture2D tile4 = Resources.Load<Texture2D>("Tiles/t17");
        Texture2D tile5 = Resources.Load<Texture2D>("Tiles/t18");
        Texture2D tile6 = Resources.Load<Texture2D>("Tiles/t19");
        Texture2D tile7 = Resources.Load<Texture2D>("Tiles/t20");
        Texture2D tile8 = Resources.Load<Texture2D>("Tiles/t21");
        Texture2D tile9 = Resources.Load<Texture2D>("Tiles/t22");
        Texture2D tile10 = Resources.Load<Texture2D>("Tiles/t23");

        scroll.Add(CreateTileButton("panel 1", tile2, "tt2", () =>
        {
            Debug.Log("Wybrano: panel 1");
        }));
        scroll.Add(CreateTileButton("panel 2", tile3, "tt3", () =>
        {
            Debug.Log("Wybrano: panel 2");
        }));
        scroll.Add(CreateTileButton("panel 3", tile4, "tt17", () =>
        {
            Debug.Log("Wybrano: panel 3");
        }));
        scroll.Add(CreateTileButton("panel 4", tile5, "tt18", () =>
        {
            Debug.Log("Wybrano: panel 4");
        }));
        scroll.Add(CreateTileButton("panel 5", tile6, "tt19", () =>
        {
            Debug.Log("Wybrano: panel 5");
        }));
        scroll.Add(CreateTileButton("panel 6", tile7, "tt20", () =>
        {
            Debug.Log("Wybrano: panel 6");
        }));
        scroll.Add(CreateTileButton("panel 7", tile8, "tt21", () =>
        {
            Debug.Log("Wybrano: panel 7");
        }));
        scroll.Add(CreateTileButton("panel 8", tile9, "tt22", () =>
        {
            Debug.Log("Wybrano: panel 8");
        }));
        scroll.Add(CreateTileButton("panel 9", tile10, "tt23", () =>
        {
            Debug.Log("Wybrano: panel 9");
        }));

        rightMenu.Add(scroll);
    }
    private void ShowTilesList()
    {
        ClearRight();

        CreateBackButton(ShowPodlogaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D tile1 = Resources.Load<Texture2D>("Tiles/t1");
        Texture2D tile4 = Resources.Load<Texture2D>("Tiles/t4");
        Texture2D tile5 = Resources.Load<Texture2D>("Tiles/t5");
        Texture2D tile6 = Resources.Load<Texture2D>("Tiles/t6");
        Texture2D tile7 = Resources.Load<Texture2D>("Tiles/t7");
        Texture2D tile8 = Resources.Load<Texture2D>("Tiles/t8");
        Texture2D tile9 = Resources.Load<Texture2D>("Tiles/t9");
        Texture2D tile10 = Resources.Load<Texture2D>("Tiles/t10");
        Texture2D tile11 = Resources.Load<Texture2D>("Tiles/t11");
        Texture2D tile12 = Resources.Load<Texture2D>("Tiles/t12");
        Texture2D tile13 = Resources.Load<Texture2D>("Tiles/t13");
        Texture2D tile14 = Resources.Load<Texture2D>("Tiles/t14");
        Texture2D tile15 = Resources.Load<Texture2D>("Tiles/t15");
        Texture2D tile16 = Resources.Load<Texture2D>("Tiles/t16");


        scroll.Add(CreateTileButton("plytka 1", tile1, "tt1", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 1");
        }));
        scroll.Add(CreateTileButton("plytka 4", tile4, "tt4", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 4");
        }));
        scroll.Add(CreateTileButton("plytka 5", tile5, "tt5", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 5");
        }));
        scroll.Add(CreateTileButton("plytka 6", tile6, "tt6", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 6");
        }));
        scroll.Add(CreateTileButton("plytka 7", tile7, "tt7", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 7");
        }));
        scroll.Add(CreateTileButton("plytka 8", tile8, "tt8", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 8");
        }));
        scroll.Add(CreateTileButton("plytka 9", tile9, "tt9", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 9");
        }));
        scroll.Add(CreateTileButton("plytka 10", tile10, "tt10", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 10");
        }));
        scroll.Add(CreateTileButton("plytka 11", tile11, "tt11", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 11");
        }));
        scroll.Add(CreateTileButton("plytka 12", tile12, "tt12", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 12");
        }));
        scroll.Add(CreateTileButton("plytka 13", tile13, "tt13", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 13");
        }));
        scroll.Add(CreateTileButton("plytka 14", tile14, "tt14", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 14");
        }));
        scroll.Add(CreateTileButton("plytka 15", tile15, "tt15", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 15");
        }));
        scroll.Add(CreateTileButton("plytka 16", tile16, "tt16", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 16");
        }));

        rightMenu.Add(scroll);
    }


    // MENU: MALOWANIE
 
    private void ShowMalowanieMenu()
    {

        ClearRight();

        rightMenu.Add(CreateButton("Farba", () => ShowFarbaMenu()));
        rightMenu.Add(CreateButton("Płytki", () => ShowWallTilesList()));


    }

    private void ShowFarbaMenu()
    {
        ClearRight();

        CreateBackButton(ShowMalowanieMenu);

        ScrollView scroll = new ScrollView();

        Texture2D m1Texture = Resources.Load<Texture2D>("Colors/m1");
        Texture2D m2Texture = Resources.Load<Texture2D>("Colors/m2");
        Texture2D m3Texture = Resources.Load<Texture2D>("Colors/m3");
        Texture2D m4Texture = Resources.Load<Texture2D>("Colors/m4");
        Texture2D m5Texture = Resources.Load<Texture2D>("Colors/m5");
        Texture2D m6Texture = Resources.Load<Texture2D>("Colors/m6");
        Texture2D m7Texture = Resources.Load<Texture2D>("Colors/m7");
        Texture2D m8Texture = Resources.Load<Texture2D>("Colors/m8");
        Texture2D m9Texture = Resources.Load<Texture2D>("Colors/m9");
        Texture2D m10Texture = Resources.Load<Texture2D>("Colors/m10");
        Texture2D m11Texture = Resources.Load<Texture2D>("Colors/m11");
        Texture2D m12Texture = Resources.Load<Texture2D>("Colors/m12");
        Texture2D m13Texture = Resources.Load<Texture2D>("Colors/m13");
        Texture2D m14Texture = Resources.Load<Texture2D>("Colors/m14");
        Texture2D m15Texture = Resources.Load<Texture2D>("Colors/m15");
        Texture2D m16Texture = Resources.Load<Texture2D>("Colors/m16");
        Texture2D m17Texture = Resources.Load<Texture2D>("Colors/m17");
        Texture2D m18Texture = Resources.Load<Texture2D>("Colors/m18");
        Texture2D m19Texture = Resources.Load<Texture2D>("Colors/m19");
        Texture2D m20Texture = Resources.Load<Texture2D>("Colors/m20");




        Color color1 = new Color(1f, 1f, 1f);
        Color color2 = new Color(0.98f, 0.95f, 0.87f);
        Color color3 = new Color(0.95f, 0.93f, 0.84f);
        Color color4 = new Color(1.0f, 1.0f, 0.94f);
        Color color5 = new Color(0.9f, 0.9f, 0.9f);
        Color color6 = new Color(0.75f, 0.75f, 0.75f);
        Color color7 = new Color(0.5f, 0.5f, 0.5f);
        Color color8 = new Color(0.3f, 0.3f, 0.3f);
        Color color9 = new Color(0.93f, 0.87f, 0.73f);
        Color color10 = new Color(0.76f, 0.64f, 0.51f);
        Color color11 = new Color(0.72f, 0.67f, 0.62f);
        Color color12 = new Color(0.85f, 0.78f, 0.68f);
        Color color13 = new Color(0.66f, 0.56f, 0.48f);
        Color color14 = new Color(0.68f, 0.85f, 0.9f);
        Color color15 = new Color(0.53f, 0.81f, 0.92f);
        Color color16 = new Color(0.78f, 0.84f, 0.88f);
        Color color17 = new Color(0.68f, 0.93f, 0.82f);
        Color color18 = new Color(0.73f, 0.85f, 0.73f);
        Color color19 = new Color(0.8f, 0.82f, 0.64f);
        Color color20 = new Color(0.96f, 0.87f, 0.9f);

        scroll.Add(CreateMalowanieButton("m1", m1Texture, color1, () =>
        {
            Debug.Log("Wybrano kolor: m1");
        }));

        scroll.Add(CreateMalowanieButton("m2", m2Texture, color2, () =>
        {
            Debug.Log("Wybrano kolor: m2");
        }));

        scroll.Add(CreateMalowanieButton("m3", m3Texture, color3, () =>
        {
            Debug.Log("Wybrano kolor: m3");
        }));

        scroll.Add(CreateMalowanieButton("m4", m4Texture, color4, () =>
        {
            Debug.Log("Wybrano kolor: m4");
        }));

        scroll.Add(CreateMalowanieButton("m5", m5Texture, color5, () =>
        {
            Debug.Log("Wybrano kolor: m5");
        }));

        scroll.Add(CreateMalowanieButton("m6", m6Texture, color6, () =>
        {
            Debug.Log("Wybrano kolor: m6");
        }));
        scroll.Add(CreateMalowanieButton("m7", m7Texture, color7, () =>
        {
            Debug.Log("Wybrano kolor: m7");
        }));
        scroll.Add(CreateMalowanieButton("m8", m8Texture, color8, () =>
        {
            Debug.Log("Wybrano kolor: m8");
        }));
        scroll.Add(CreateMalowanieButton("m9", m9Texture, color9, () =>
        {
            Debug.Log("Wybrano kolor: m9");
        }));
        scroll.Add(CreateMalowanieButton("m10", m10Texture, color10, () =>
        {
            Debug.Log("Wybrano kolor: m10");
        }));
        scroll.Add(CreateMalowanieButton("m11", m11Texture, color11, () =>
        {
            Debug.Log("Wybrano kolor: m11");
        }));
        scroll.Add(CreateMalowanieButton("m12", m12Texture, color12, () =>
        {
            Debug.Log("Wybrano kolor: m12");
        }));
        scroll.Add(CreateMalowanieButton("m13", m13Texture, color13, () =>
        {
            Debug.Log("Wybrano kolor: m13");
        }));
        scroll.Add(CreateMalowanieButton("m14", m14Texture, color14, () =>
        {
            Debug.Log("Wybrano kolor: m14");
        }));
        scroll.Add(CreateMalowanieButton("m15", m15Texture, color15, () =>
        {
            Debug.Log("Wybrano kolor: m15");
        }));
        scroll.Add(CreateMalowanieButton("m16", m16Texture, color16, () =>
        {
            Debug.Log("Wybrano kolor: m16");
        }));
        scroll.Add(CreateMalowanieButton("m17", m17Texture, color17, () =>
        {
            Debug.Log("Wybrano kolor: m17");
        }));
        scroll.Add(CreateMalowanieButton("m18", m18Texture, color18, () =>
        {
            Debug.Log("Wybrano kolor: m18");
        }));
        scroll.Add(CreateMalowanieButton("m19", m19Texture, color19, () =>
        {
            Debug.Log("Wybrano kolor: m19");
        }));
        scroll.Add(CreateMalowanieButton("m20", m20Texture, color20, () =>
        {
            Debug.Log("Wybrano kolor: m20");
        }));

        rightMenu.Add(scroll);
    }

    private void ShowWallTilesList()
    {
        ClearRight();

        CreateBackButton(ShowMalowanieMenu);

        ScrollView scroll = new ScrollView();

        Texture2D tile1 = Resources.Load<Texture2D>("Tiles/t1");
        Texture2D tile4 = Resources.Load<Texture2D>("Tiles/t4");
        Texture2D tile5 = Resources.Load<Texture2D>("Tiles/t5");
        Texture2D tile6 = Resources.Load<Texture2D>("Tiles/t6");
        Texture2D tile7 = Resources.Load<Texture2D>("Tiles/t7");
        Texture2D tile8 = Resources.Load<Texture2D>("Tiles/t8");
        Texture2D tile9 = Resources.Load<Texture2D>("Tiles/t9");
        Texture2D tile10 = Resources.Load<Texture2D>("Tiles/t10");
        Texture2D tile11 = Resources.Load<Texture2D>("Tiles/t11");
        Texture2D tile12 = Resources.Load<Texture2D>("Tiles/t12");
        Texture2D tile13 = Resources.Load<Texture2D>("Tiles/t13");
        Texture2D tile14 = Resources.Load<Texture2D>("Tiles/t14");
        Texture2D tile15 = Resources.Load<Texture2D>("Tiles/t15");
        Texture2D tile16 = Resources.Load<Texture2D>("Tiles/t16");


        scroll.Add(CreateWallTileButton("plytka 1", tile1, "tt1", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 1");
        }));
        scroll.Add(CreateWallTileButton("plytka 4", tile4, "tt4", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 4");
        }));
        scroll.Add(CreateWallTileButton("plytka 5", tile5, "tt5", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 5");
        }));
        scroll.Add(CreateWallTileButton("plytka 6", tile6, "tt6", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 6");
        }));
        scroll.Add(CreateWallTileButton("plytka 7", tile7, "tt7", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 7");
        }));
        scroll.Add(CreateWallTileButton("plytka 8", tile8, "tt8", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 8");
        }));
        scroll.Add(CreateWallTileButton("plytka 9", tile9, "tt9", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 9");
        }));
        scroll.Add(CreateWallTileButton("plytka 10", tile10, "tt10", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 10");
        }));
        scroll.Add(CreateWallTileButton("plytka 11", tile11, "tt11", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 11");
        }));
        scroll.Add(CreateWallTileButton("plytka 12", tile12, "tt12", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 12");
        }));
        scroll.Add(CreateWallTileButton("plytka 13", tile13, "tt13", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 13");
        }));
        scroll.Add(CreateWallTileButton("plytka 14", tile14, "tt14", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 14");
        }));
        scroll.Add(CreateWallTileButton("plytka 15", tile15, "tt15", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 15");
        }));
        scroll.Add(CreateWallTileButton("plytka 16", tile16, "tt16", () =>
        {
            Debug.Log("Wybrano płytkę ścienną 16");
        }));
        rightMenu.Add(scroll);
    }

    private Button CreateWallTileButton(string tileName, Texture2D texture, string modelName, System.Action onClick)
    {
        Button btn = new Button();
        btn.AddToClassList("neumo-button");
        btn.AddToClassList("unity-button");
        btn.AddToClassList("neumo-button-image");

        var image = new Image();
        image.image = texture;
        image.style.width = 100;
        image.style.height = 100;
        btn.Add(image);

        btn.clicked += () =>
        {
            GameObject model = Resources.Load<GameObject>($"TModels/{modelName}");

            if (model != null && wallTilesManager != null)
            {
                wallTilesManager.SetTilePrefab(model);
                DisableItemMode();
                quadWallManager.SetCollidersForAllQuadWalls(true);
                wallTilesManager.ActivateTilesMode();
                Debug.Log($"Ustawiono wall tile prefab na: {modelName}");
            }
            else
            {
                Debug.LogError($"Nie można załadować modelu: TModels/{modelName}");
            }

            onClick?.Invoke();
        };

        return btn;
    }
   

    // MENU : Okna


    private void ShowWindowsList()
    {
        ClearRight();

        ScrollView scroll = new ScrollView();

        Texture2D window3 = Resources.Load<Texture2D>("Window/w3");
        Texture2D window4 = Resources.Load<Texture2D>("Window/w4");
        Texture2D window5 = Resources.Load<Texture2D>("Window/w5");
        Texture2D window6 = Resources.Load<Texture2D>("Window/w6");
        Texture2D window7 = Resources.Load<Texture2D>("Window/w7");
        Texture2D window8 = Resources.Load<Texture2D>("Window/w8");
        Texture2D window9 = Resources.Load<Texture2D>("Window/w9");
        Texture2D window10 = Resources.Load<Texture2D>("Window/w10");

        scroll.Add(CreateWindowButton("okno 3", window3, "Window_3_1_1_0.1_0.01", () =>
        {
            Debug.Log("Wybrano: okno 3");
        }));
        scroll.Add(CreateWindowButton("okno 4", window4, "Window_4_1.5_1_0.1_0.01", () =>
        {
            Debug.Log("Wybrano: okno 4");
        }));

        scroll.Add(CreateWindowButton("okno 5", window5, "Window_5_2_2_0.1_0.01", () =>
        {
            Debug.Log("Wybrano: okno 5");
        }));
        scroll.Add(CreateWindowButton("okno 6", window6, "Window_6_2.95_2_0.1_0.01", () =>
        {
            Debug.Log("Wybrano: okno 6");
        }));
        scroll.Add(CreateWindowButton("okno 7", window7, "Window_7_1_1_0.1_0.01", () =>
        {
            Debug.Log("Wybrano: okno 7");
        }));
        scroll.Add(CreateWindowButton("okno 8", window8, "Window_8_1.5_1_0.1_0.01", () =>
        {
            Debug.Log("Wybrano: okno 8");
        }));
        scroll.Add(CreateWindowButton("okno 9", window9, "Window_9_2_2_0.1_0.01", () =>
        {
            Debug.Log("Wybrano: okno 9");
        }));
        scroll.Add(CreateWindowButton("okno 10", window10, "Window_10_2.95_2_0.1_0.01", () =>
        {
            Debug.Log("Wybrano: okno 10");
        }));

        rightMenu.Add(scroll);
    }


    // MENU: ŁAZIENKA
    private void ShowLazienkaMenu()
    {
        ClearRight();

        rightMenu.Add(CreateButton("Wanna", () => ShowWannaList()));
        rightMenu.Add(CreateButton("Prysznic", () => ShowPrysznicList()));
        rightMenu.Add(CreateButton("Umywalka", () => ShowUmywalkaList()));
        rightMenu.Add(CreateButton("Toaleta", () => ShowToaletaList()));
    }

    private void ShowWannaList()
    {
        ClearRight();
        CreateBackButton(ShowLazienkaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D wanna1 = Resources.Load<Texture2D>("Bath/Wanna/w1");
        Texture2D wanna2 = Resources.Load<Texture2D>("Bath/Wanna/w2");


        scroll.Add(CreateSeatButton("Wanna 1 (czarna)", wanna1, "n_ss16", () =>
            Debug.Log("Wybrano: Wanna 1")));

        scroll.Add(CreateSeatButton("Wanna 1 (biala)", wanna2, "n_ss17", () =>
            Debug.Log("Wybrano: Wanna 2")));


        rightMenu.Add(scroll);
    }

    private void ShowPrysznicList()
    {
        ClearRight();
        CreateBackButton(ShowLazienkaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D prysznic1 = Resources.Load<Texture2D>("Bath/Prysznic/p1");
        Texture2D prysznic2 = Resources.Load<Texture2D>("Bath/Prysznic/p2");

        scroll.Add(CreateSeatButton("Prysznic (czarny)", prysznic1, "n_ss10", () =>
            Debug.Log("Wybrano: Prysznic czarny")));

        scroll.Add(CreateSeatButton("Prysznic (bialy)", prysznic2, "n_ss11", () =>
            Debug.Log("Wybrano: Prysznic bialy")));

        rightMenu.Add(scroll);
    }

    private void ShowUmywalkaList()
    {
        ClearRight();
        CreateBackButton(ShowLazienkaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D umywalka1 = Resources.Load<Texture2D>("Bath/Umywalka/u1");
        Texture2D umywalka2 = Resources.Load<Texture2D>("Bath/Umywalka/u2");
        Texture2D umywalka3 = Resources.Load<Texture2D>("Bath/Umywalka/u3");
        Texture2D umywalka4 = Resources.Load<Texture2D>("Bath/Umywalka/u4");

        scroll.Add(CreateSeatButton("Umywalka z szafka (czarna)", umywalka1, "n_ss12", () =>
            Debug.Log("Wybrano: Umywalka z szafka (czarna)")));

        scroll.Add(CreateSeatButton("Umywalka z szafka (biala)", umywalka2, "n_ss13", () =>
            Debug.Log("Wybrano: Umywalka z szafka (biala)")));
        scroll.Add(CreateSeatButton("Umywalka scienna (biala)", umywalka3, "s_ss14", () =>
    Debug.Log("Wybrano: Umywalka scienna (biala)")));
        scroll.Add(CreateSeatButton("Umywalka scienna (czarna)", umywalka4, "s_ss15", () =>
    Debug.Log("Wybrano: Umywalka scienna (czarna)")));

        rightMenu.Add(scroll);
    }

    private void ShowToaletaList()
    {
        ClearRight();
        CreateBackButton(ShowLazienkaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D toaleta1 = Resources.Load<Texture2D>("Bath/Toaleta/t1");
        Texture2D toaleta2 = Resources.Load<Texture2D>("Bath/Toaleta/t2");
        Texture2D toaleta3 = Resources.Load<Texture2D>("Bath/Toaleta/t3");
        Texture2D toaleta4 = Resources.Load<Texture2D>("Bath/Toaleta/t4");

        scroll.Add(CreateSeatButton("Toaleta stojaca (biala)", toaleta1, "n_ss6", () =>
            Debug.Log("Wybrano: Toaleta stojaca (biala)")));

        scroll.Add(CreateSeatButton("Toaleta stojaca (czarna)", toaleta2, "n_ss7", () =>
            Debug.Log("Wybrano: Toaleta stojaca (czarna)")));
        scroll.Add(CreateSeatButton("Toaleta scienna (biala)", toaleta3, "s_ss8", () =>
            Debug.Log("Wybrano: Toaleta scienna (biala)")));
        scroll.Add(CreateSeatButton("Toaleta scienna (czarna)", toaleta4, "s_ss9", () =>
            Debug.Log("Wybrano: Toaleta scienna (czarna)")));

        rightMenu.Add(scroll);
    }




    // MENU: SALON
    private void ShowSalonMenu()
    {
        ClearRight();

        rightMenu.Add(CreateButton("Kanapa", () => ShowSalonKanapaList()));
        rightMenu.Add(CreateButton("Szafka", () => ShowSalonSzafkaList()));
        rightMenu.Add(CreateButton("Stolik", () => ShowSalonStolikList()));
        rightMenu.Add(CreateButton("TV", () => ShowSalonTVList()));
    }

    private void ShowSalonKanapaList()
    {
        ClearRight();
        CreateBackButton(ShowSalonMenu);

        ScrollView scroll = new ScrollView();

        Texture2D kanapa1 = Resources.Load<Texture2D>("Salon/n38");
        Texture2D kanapa2 = Resources.Load<Texture2D>("Salon/n39");
        Texture2D kanapa3 = Resources.Load<Texture2D>("Salon/n40");
        Texture2D kanapa4 = Resources.Load<Texture2D>("Salon/n41");


        scroll.Add(CreateSeatButton("Kanapa 1", kanapa1, "n_ss38", () =>
            Debug.Log("Wybrano: Kanapa 1")));
        scroll.Add(CreateSeatButton("Kanapa 2", kanapa2, "n_ss39", () =>
            Debug.Log("Wybrano: Kanapa 2")));
        scroll.Add(CreateSeatButton("Kanapa 3", kanapa3, "n_ss40", () =>
            Debug.Log("Wybrano: Kanapa 3")));
        scroll.Add(CreateSeatButton("Kanapa 4", kanapa4, "n_ss41", () =>
            Debug.Log("Wybrano: Kanapa 4")));

        rightMenu.Add(scroll);
    }

    private void ShowSalonSzafkaList()
    {
        ClearRight();
        CreateBackButton(ShowSalonMenu);

        ScrollView scroll = new ScrollView();

        Texture2D szafka1 = Resources.Load<Texture2D>("Salon/n20");
        Texture2D szafka2 = Resources.Load<Texture2D>("Salon/n21");
        Texture2D szafka3 = Resources.Load<Texture2D>("Salon/n22");
        Texture2D szafka4 = Resources.Load<Texture2D>("Salon/n23");
        Texture2D szafka5 = Resources.Load<Texture2D>("Salon/n24");
        Texture2D szafka6 = Resources.Load<Texture2D>("Salon/n25");
        Texture2D szafka7 = Resources.Load<Texture2D>("Salon/n26");
        Texture2D szafka8 = Resources.Load<Texture2D>("Salon/n27");
        Texture2D szafka9 = Resources.Load<Texture2D>("Salon/n28");
        Texture2D szafka10 = Resources.Load<Texture2D>("Salon/n29");
        Texture2D szafka11 = Resources.Load<Texture2D>("Salon/n30");
        Texture2D szafka12 = Resources.Load<Texture2D>("Salon/n31");
        Texture2D szafka13 = Resources.Load<Texture2D>("Salon/n32");
        Texture2D szafka14 = Resources.Load<Texture2D>("Salon/n33");
        Texture2D szafka15 = Resources.Load<Texture2D>("Salon/n34");
        Texture2D szafka16 = Resources.Load<Texture2D>("Salon/n35");
        Texture2D szafka17 = Resources.Load<Texture2D>("Salon/n36");
        Texture2D szafka18 = Resources.Load<Texture2D>("Salon/n37");

        scroll.Add(CreateSeatButton("Szafka 1", szafka1, "n_ss20", () => Debug.Log("Wybrano: Szafka 1")));
        scroll.Add(CreateSeatButton("Szafka 2", szafka2, "n_ss21", () => Debug.Log("Wybrano: Szafka 2")));
        scroll.Add(CreateSeatButton("Szafka 3", szafka3, "n_ss22", () => Debug.Log("Wybrano: Szafka 3")));
        scroll.Add(CreateSeatButton("Szafka 4", szafka4, "n_ss23", () => Debug.Log("Wybrano: Szafka 4")));
        scroll.Add(CreateSeatButton("Szafka 5", szafka5, "n_ss24", () => Debug.Log("Wybrano: Szafka 5")));
        scroll.Add(CreateSeatButton("Szafka 6", szafka6, "n_ss25", () => Debug.Log("Wybrano: Szafka 6")));
        scroll.Add(CreateSeatButton("Szafka 7", szafka7, "n_ss26", () => Debug.Log("Wybrano: Szafka 7")));
        scroll.Add(CreateSeatButton("Szafka 8", szafka8, "n_ss27", () => Debug.Log("Wybrano: Szafka 8")));
        scroll.Add(CreateSeatButton("Szafka 9", szafka9, "n_ss28", () => Debug.Log("Wybrano: Szafka 9")));
        scroll.Add(CreateSeatButton("Szafka 10", szafka10, "n_ss29", () => Debug.Log("Wybrano: Szafka 10")));
        scroll.Add(CreateSeatButton("Szafka 11", szafka11, "n_ss30", () => Debug.Log("Wybrano: Szafka 11")));
        scroll.Add(CreateSeatButton("Szafka 12", szafka12, "n_ss31", () => Debug.Log("Wybrano: Szafka 12")));
        scroll.Add(CreateSeatButton("Szafka 13", szafka13, "n_ss32", () => Debug.Log("Wybrano: Szafka 13")));
        scroll.Add(CreateSeatButton("Szafka 14", szafka14, "n_ss33", () => Debug.Log("Wybrano: Szafka 14")));
        scroll.Add(CreateSeatButton("Szafka 15", szafka15, "n_ss34", () => Debug.Log("Wybrano: Szafka 15")));
        scroll.Add(CreateSeatButton("Szafka 16", szafka16, "n_ss35", () => Debug.Log("Wybrano: Szafka 16")));
        scroll.Add(CreateSeatButton("Szafka 17", szafka17, "n_ss36", () => Debug.Log("Wybrano: Szafka 17")));
        scroll.Add(CreateSeatButton("Szafka 18", szafka18, "n_ss37", () => Debug.Log("Wybrano: Szafka 18")));

        rightMenu.Add(scroll);
    }

    private void ShowSalonStolikList()
    {
        ClearRight();
        CreateBackButton(ShowSalonMenu);

        ScrollView scroll = new ScrollView();

        Texture2D stolik1 = Resources.Load<Texture2D>("Salon/n42");
        Texture2D stolik2 = Resources.Load<Texture2D>("Salon/n43");
        Texture2D stolik3 = Resources.Load<Texture2D>("Salon/n44");
        Texture2D stolik4 = Resources.Load<Texture2D>("Salon/n45");
        Texture2D stolik5 = Resources.Load<Texture2D>("Salon/n46");
        Texture2D stolik6 = Resources.Load<Texture2D>("Salon/n47");
        Texture2D stolik7 = Resources.Load<Texture2D>("Salon/n48");
        Texture2D stolik8 = Resources.Load<Texture2D>("Salon/n49");
        Texture2D stolik9 = Resources.Load<Texture2D>("Salon/n50");

        scroll.Add(CreateSeatButton("Stolik 1", stolik1, "n_ss42", () => Debug.Log("Wybrano: Stolik 1")));
        scroll.Add(CreateSeatButton("Stolik 2", stolik2, "n_ss43", () => Debug.Log("Wybrano: Stolik 2")));
        scroll.Add(CreateSeatButton("Stolik 3", stolik3, "n_ss44", () => Debug.Log("Wybrano: Stolik 3")));
        scroll.Add(CreateSeatButton("Stolik 4", stolik4, "n_ss45", () => Debug.Log("Wybrano: Stolik 4")));
        scroll.Add(CreateSeatButton("Stolik 5", stolik5, "n_ss46", () => Debug.Log("Wybrano: Stolik 5")));
        scroll.Add(CreateSeatButton("Stolik 6", stolik6, "n_ss47", () => Debug.Log("Wybrano: Stolik 6")));
        scroll.Add(CreateSeatButton("Stolik 7", stolik7, "n_ss48", () => Debug.Log("Wybrano: Stolik 7")));
        scroll.Add(CreateSeatButton("Stolik 8", stolik8, "n_ss49", () => Debug.Log("Wybrano: Stolik 8")));
        scroll.Add(CreateSeatButton("Stolik 9", stolik9, "n_ss50", () => Debug.Log("Wybrano: Stolik 9")));

        rightMenu.Add(scroll);
    }

    private void ShowSalonTVList()
    {
        ClearRight();
        CreateBackButton(ShowSalonMenu);

        ScrollView scroll = new ScrollView();

        Texture2D tv1 = Resources.Load<Texture2D>("Salon/n51");
        Texture2D tv2 = Resources.Load<Texture2D>("Salon/n51");
        Texture2D tv3 = Resources.Load<Texture2D>("Salon/n51");
        Texture2D tv4 = Resources.Load<Texture2D>("Salon/n51");
        Texture2D tv5 = Resources.Load<Texture2D>("Salon/n51");

        scroll.Add(CreateSeatButton("TV 1", tv1, "s_ss51", () => Debug.Log("Wybrano: TV 1")));
        scroll.Add(CreateSeatButton("TV 2", tv2, "s_ss52", () => Debug.Log("Wybrano: TV 2")));
        scroll.Add(CreateSeatButton("TV 3", tv3, "s_ss53", () => Debug.Log("Wybrano: TV 3")));
        scroll.Add(CreateSeatButton("TV 4", tv4, "s_ss54", () => Debug.Log("Wybrano: TV 4")));
        scroll.Add(CreateSeatButton("TV 5", tv5, "s_ss55", () => Debug.Log("Wybrano: TV 5")));

        rightMenu.Add(scroll);
    }


    // MENU: KUCHNIA
    private void ShowKuchniaMenu()
    {
        ClearRight();

        rightMenu.Add(CreateButton("Szafka", () => ShowKuchniaSzafkaList()));
        rightMenu.Add(CreateButton("AGD", () => ShowKuchniaAGDList()));
    }

    private void ShowKuchniaSzafkaList()
    {
        ClearRight();
        CreateBackButton(ShowKuchniaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D szafka1 = Resources.Load<Texture2D>("Kitchen/n56");
        Texture2D szafka2 = Resources.Load<Texture2D>("Kitchen/n57");
        Texture2D szafka3 = Resources.Load<Texture2D>("Kitchen/n58");
        Texture2D szafka4 = Resources.Load<Texture2D>("Kitchen/n59");
        Texture2D szafka5 = Resources.Load<Texture2D>("Kitchen/n60");
        Texture2D szafka6 = Resources.Load<Texture2D>("Kitchen/n61");
        Texture2D szafka7 = Resources.Load<Texture2D>("Kitchen/n62");
        Texture2D szafka8 = Resources.Load<Texture2D>("Kitchen/n63");

        scroll.Add(CreateSeatButton("Szafka 1", szafka1, "n_ss56", () => Debug.Log("Wybrano: Szafka 1")));
        scroll.Add(CreateSeatButton("Szafka 2", szafka2, "n_ss57", () => Debug.Log("Wybrano: Szafka 2")));
        scroll.Add(CreateSeatButton("Szafka 3", szafka3, "n_ss58", () => Debug.Log("Wybrano: Szafka 3")));
        scroll.Add(CreateSeatButton("Szafka 4", szafka4, "n_ss59", () => Debug.Log("Wybrano: Szafka 4")));
        scroll.Add(CreateSeatButton("Szafka 5", szafka5, "n_ss60", () => Debug.Log("Wybrano: Szafka 5")));
        scroll.Add(CreateSeatButton("Szafka 6", szafka6, "n_ss61", () => Debug.Log("Wybrano: Szafka 6")));
        scroll.Add(CreateSeatButton("Szafka 7 (scienna)", szafka7, "s_ss62", () => Debug.Log("Wybrano: Szafka 7")));
        scroll.Add(CreateSeatButton("Szafka 8 (scienna)", szafka8, "s_ss63", () => Debug.Log("Wybrano: Szafka 8")));


        rightMenu.Add(scroll);
    }

    private void ShowKuchniaAGDList()
    {
        ClearRight();
        CreateBackButton(ShowKuchniaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D agd1 = Resources.Load<Texture2D>("Kitchen/n64");
        Texture2D agd2 = Resources.Load<Texture2D>("Kitchen/n65");
        Texture2D agd3 = Resources.Load<Texture2D>("Kitchen/n66");
        Texture2D agd4 = Resources.Load<Texture2D>("Kitchen/n67");

        scroll.Add(CreateSeatButton("Piekarnik 1", agd1, "n_ss64", () => Debug.Log("Wybrano: AGD 1")));
        scroll.Add(CreateSeatButton("Piekarnik 2", agd2, "n_ss65", () => Debug.Log("Wybrano: AGD 2")));
        scroll.Add(CreateSeatButton("Lodowka 1", agd3, "n_ss66", () => Debug.Log("Wybrano: AGD 3")));
        scroll.Add(CreateSeatButton("Lodowka 2", agd4, "n_ss67", () => Debug.Log("Wybrano: AGD 4")));

        rightMenu.Add(scroll);
    }

    // MENU: SYPIALNIA
    private void ShowSypialniaMenu()
    {
        ClearRight();

        rightMenu.Add(CreateButton("Łóżko", () => ShowSypialniaLozkoList()));
    }

    private void ShowSypialniaLozkoList()
    {
        ClearRight();
        CreateBackButton(ShowSypialniaMenu);

        ScrollView scroll = new ScrollView();

        Texture2D lozko1 = Resources.Load<Texture2D>("Bedroom/n68");
        Texture2D lozko2 = Resources.Load<Texture2D>("Bedroom/n69");
        Texture2D lozko3 = Resources.Load<Texture2D>("Bedroom/n70");
        Texture2D lozko4 = Resources.Load<Texture2D>("Bedroom/n71");
        Texture2D lozko5 = Resources.Load<Texture2D>("Bedroom/n72");
        Texture2D lozko6 = Resources.Load<Texture2D>("Bedroom/n73");

        scroll.Add(CreateSeatButton("Lozko 1", lozko1, "n_ss68", () => Debug.Log("Wybrano: Łóżko 1")));
        scroll.Add(CreateSeatButton("Lozko 2", lozko2, "n_ss69", () => Debug.Log("Wybrano: Łóżko 2")));
        scroll.Add(CreateSeatButton("Lozko 3", lozko3, "n_ss70", () => Debug.Log("Wybrano: Łóżko 3")));
        scroll.Add(CreateSeatButton("Lozko 4", lozko4, "n_ss71", () => Debug.Log("Wybrano: Łóżko 4")));
        scroll.Add(CreateSeatButton("Lozko 5", lozko5, "n_ss72", () => Debug.Log("Wybrano: Łóżko 5")));
        scroll.Add(CreateSeatButton("Lozko 6", lozko6, "n_ss73", () => Debug.Log("Wybrano: Łóżko 6")));





        rightMenu.Add(scroll);
    }
    // MENU : Drzwi
    private void ShowDoorsList()
    {
        ClearRight();

        ScrollView scroll = new ScrollView();

        Texture2D door2 = Resources.Load<Texture2D>("Door/d2");
        Texture2D door3 = Resources.Load<Texture2D>("Door/d3");
        Texture2D door4 = Resources.Load<Texture2D>("Door/d4");
        Texture2D door5 = Resources.Load<Texture2D>("Door/d5");
        Texture2D door6 = Resources.Load<Texture2D>("Door/d6");
        Texture2D door7 = Resources.Load<Texture2D>("Door/d7");

        scroll.Add(CreateDoorButton("drzwi 2", door2, "Door_2_1.031_2.11_0.2_0.01", () =>
        {
            Debug.Log("Wybrano: drzwi 2");
        }));
        scroll.Add(CreateDoorButton("drzwi 3", door3, "Door_3_1.031_2.11_0.2_0.01", () =>
        {
            Debug.Log("Wybrano: drzwi 3");
        }));
        scroll.Add(CreateDoorButton("drzwi 4", door4, "Door_4_1.031_2.11_0.2_0.01", () =>
        {
            Debug.Log("Wybrano: drzwi 4");
        }));
        scroll.Add(CreateDoorButton("drzwi 5", door5, "Door_5_1.031_2.11_0.2_0.01", () =>
        {
            Debug.Log("Wybrano: drzwi 5");
        }));
        scroll.Add(CreateDoorButton("drzwi 6", door6, "Door_6_1.031_2.11_0.2_0.01", () =>
        {
            Debug.Log("Wybrano: drzwi 6");
        }));
        scroll.Add(CreateDoorButton("drzwi 7", door7, "Door_7_1.031_2.11_0.2_0.01", () =>
        {
            Debug.Log("Wybrano: drzwi 7");
        }));

        rightMenu.Add(scroll);
    }


}