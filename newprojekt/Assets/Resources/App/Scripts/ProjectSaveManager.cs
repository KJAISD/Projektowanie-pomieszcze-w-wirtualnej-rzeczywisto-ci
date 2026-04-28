using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System;
using System.Linq;

public class ProjectSaveManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WallBuilderVR wallBuilder;
    [SerializeField] private QuadWallManager quadWallManager;
    [SerializeField] private ItemManager itemManager;
    [SerializeField] private FloorBuilder floorBuilder;
    [SerializeField] private WallPaintManager wallPaintManager;

    [Header("Prefabs")]
    [SerializeField] private GameObject basicWallPrefab;
    [SerializeField] private GameObject wallQuadTestPrefab;

    private string savePath;

    void Start()
    {
        savePath = Application.persistentDataPath + "/Saves/";

        if (!Directory.Exists(savePath))
        {
            Directory.CreateDirectory(savePath);
        }

        // Automatycznie znajduje komponenty
        if (wallBuilder == null) wallBuilder = FindObjectOfType<WallBuilderVR>();
        if (quadWallManager == null) quadWallManager = FindObjectOfType<QuadWallManager>();
        if (itemManager == null) itemManager = FindObjectOfType<ItemManager>();
        if (floorBuilder == null) floorBuilder = FindObjectOfType<FloorBuilder>();
        if (wallPaintManager == null) wallPaintManager = FindObjectOfType<WallPaintManager>();

        if (basicWallPrefab == null && wallBuilder != null)
        {
            var prefabField = wallBuilder.GetType().GetField("wallPrefab",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (prefabField != null)
            {
                basicWallPrefab = prefabField.GetValue(wallBuilder) as GameObject;
            }
        }
        if (wallQuadTestPrefab == null && wallBuilder != null)
        {
            var prefabField = wallBuilder.GetType().GetField("wallPrefab",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (prefabField != null)
            {
                wallQuadTestPrefab = prefabField.GetValue(wallBuilder) as GameObject;
            }
        }

        Debug.Log($"s: {savePath}");
    }

    public void SaveProject(string projectName)
    {
        ProjectData data = new ProjectData
        {
            projectName = projectName,
            saveDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        SaveQuadWallTests(data);
        SaveHoles(data);
        SaveDoorsAndWindows(data);
        SaveItems(data);
        SaveFloorQuads(data);
        SaveWallPaints(data);
        SaveWallTiles(data);

        // Zapis do pliku
        string fileName = $"{projectName}_{DateTime.Now:yyyyMMdd_HHmmss}.json";
        string fullPath = Path.Combine(savePath, fileName);

        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(fullPath, json);

        Debug.Log($"Projekt zapisany: {fullPath}");
    }

    void SaveQuadWallTests(ProjectData data)
    {
        GameObject[] allObjects = FindObjectsOfType<GameObject>();
        HashSet<GameObject> processedParents = new HashSet<GameObject>();

        foreach (GameObject obj in allObjects)
        {
            if (obj.name.Contains("WallQuadTest") && !processedParents.Contains(obj))
            {
                processedParents.Add(obj);

                WallQuadTestSaveData quadData = new WallQuadTestSaveData
                {
                    parentName = obj.name,
                    parentPosition = new SerializableVector3(obj.transform.position),
                    parentRotation = new SerializableQuaternion(obj.transform.rotation),
                    parentScale = new SerializableVector3(obj.transform.localScale)
                };

                // Zapisze wszystkie dzieci (QuadRight, QuadLeft, QuadFront, QuadBack, QuadTop)
                foreach (Transform child in obj.transform)
                {
                    if (child.CompareTag("QuadWall"))
                    {
                        quadData.children.Add(new WallChildData
                        {
                            childName = child.name,
                            position = new SerializableVector3(child.localPosition),
                            rotation = new SerializableQuaternion(child.localRotation),
                            scale = new SerializableVector3(child.localScale)
                        });
                    }
                }

                data.quadWallTests.Add(quadData);
            }
        }
    }

    void SaveHoles(ProjectData data)
    {
        if (quadWallManager == null) return;

        var wallsField = typeof(QuadWallManager).GetField("walls",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        if (wallsField != null)
        {
            var walls = wallsField.GetValue(quadWallManager) as System.Collections.IList;
            if (walls != null)
            {
                HashSet<object> processedWalls = new HashSet<object>();

                foreach (var wallObj in walls)
                {
                    if (processedWalls.Contains(wallObj))
                        continue;

                    var wallObjectProp = wallObj.GetType().GetField("wallObject");
                    var holesProp = wallObj.GetType().GetField("holes");
                    var pairedWallProp = wallObj.GetType().GetField("pairedWall");

                    if (wallObjectProp != null && holesProp != null)
                    {
                        GameObject wall = wallObjectProp.GetValue(wallObj) as GameObject;
                        var holes = holesProp.GetValue(wallObj) as System.Collections.IList;
                        object pairedWall = pairedWallProp?.GetValue(wallObj);

                        if (wall != null && holes != null && holes.Count > 0)
                        {
                            string parentName = wall.transform.parent != null ? wall.transform.parent.name : "";
                            Vector3 parentPos = wall.transform.parent != null ? wall.transform.parent.position : Vector3.zero;
                            foreach (var hole in holes)
                            {
                                var holeType = hole.GetType();
                                var startField = holeType.GetField("start") ?? holeType.GetField("Item1");
                                var endField = holeType.GetField("end") ?? holeType.GetField("Item2");

                                if (startField != null && endField != null)
                                {
                                    Vector3 start = (Vector3)startField.GetValue(hole);
                                    Vector3 end = (Vector3)endField.GetValue(hole);

                                    data.holes.Add(new HoleSaveData
                                    {
                                        wallName = wall.name,
                                        parentWallName = parentName,
                                        parentPosition = new SerializableVector3(parentPos),
                                        holeStart = new SerializableVector3(start),
                                        holeEnd = new SerializableVector3(end)
                                    });
                                }
                            }
                            processedWalls.Add(wallObj);
                            if (pairedWall != null)
                            {
                                processedWalls.Add(pairedWall);
                                Debug.Log($"Pominiêto parowan¹ œcianê (duplikat)");
                            }
                        }
                    }
                }
            }
        }

        Debug.Log($"Zapisano {data.holes.Count} dziur");
    }
    void SaveDoorsAndWindows(ProjectData data)
    {
        GameObject[] doors = GameObject.FindGameObjectsWithTag("Door");
        GameObject[] windows = GameObject.FindGameObjectsWithTag("Window");

        foreach (GameObject door in doors)
        {
            string prefabName = GetOriginalPrefabName(door);
            string parentName = door.transform.parent != null ? door.transform.parent.name : "";
            Vector3 parentPos = door.transform.parent != null ? door.transform.parent.position : Vector3.zero;

            Vector3 localPos = door.transform.localPosition;
            Quaternion localRot = door.transform.localRotation;
            Vector3 localScale = door.transform.localScale;

            data.doorsWindows.Add(new DoorWindowSaveData
            {
                prefabName = prefabName,
                position = new SerializableVector3(localPos), 
                rotation = new SerializableQuaternion(localRot), 
                scale = new SerializableVector3(localScale),
                tag = "Door",
                parentWallName = parentName,
                parentPosition = new SerializableVector3(parentPos)
            });
        }

        foreach (GameObject window in windows)
        {
            string prefabName = GetOriginalPrefabName(window);
            string parentName = window.transform.parent != null ? window.transform.parent.name : "";
            Vector3 parentPos = window.transform.parent != null ? window.transform.parent.position : Vector3.zero;

            Vector3 localPos = window.transform.localPosition;
            Quaternion localRot = window.transform.localRotation;
            Vector3 localScale = window.transform.localScale;

            data.doorsWindows.Add(new DoorWindowSaveData
            {
                prefabName = prefabName,
                position = new SerializableVector3(localPos), 
                rotation = new SerializableQuaternion(localRot), 
                scale = new SerializableVector3(localScale), 
                tag = "Window",
                parentWallName = parentName,
                parentPosition = new SerializableVector3(parentPos)
            });
        }

        Debug.Log($"Zapisano {data.doorsWindows.Count} drzwi/okien");
    }
    string GetOriginalPrefabName(GameObject obj)
    {
        PrefabReference prefabRef = obj.GetComponent<PrefabReference>();
        if (prefabRef != null && !string.IsNullOrEmpty(prefabRef.originalPrefabName))
        {
            return prefabRef.originalPrefabName;
        }

        return ExtractPrefabName(obj.name);
    }
    void SaveItems(ProjectData data)
    {
        GameObject[] items = GameObject.FindGameObjectsWithTag("item");

        foreach (GameObject item in items)
        {
            string prefabName = ExtractPrefabName(item.name);

            data.items.Add(new ItemSaveData
            {
                prefabName = prefabName,
                position = new SerializableVector3(item.transform.position),
                rotation = new SerializableQuaternion(item.transform.rotation),
                scale = new SerializableVector3(item.transform.localScale)
            });
        }

        Debug.Log($"Zapisano {data.items.Count} przedmiotów");
    }

    void SaveFloorQuads(ProjectData data)
    {
        GameObject floorContainer = GameObject.Find("FloorQuadsContainer");
        if (floorContainer == null) return;

        foreach (Transform child in floorContainer.transform)
        {
            string prefabName = ExtractPrefabName(child.name);

            data.floorQuads.Add(new FloorQuadSaveData
            {
                prefabName = prefabName,
                position = new SerializableVector3(child.position),
                rotation = new SerializableQuaternion(child.rotation),
                scale = new SerializableVector3(child.localScale)
            });
        }

        Debug.Log($"Zapisano {data.floorQuads.Count} p³ytek pod³ogi");
    }

    void SaveWallPaints(ProjectData data)
    {
        if (wallPaintManager == null)
        {
            return;
        }

        GameObject[] walls = GameObject.FindGameObjectsWithTag("Wall");
        GameObject[] quadWalls = GameObject.FindGameObjectsWithTag("QuadWall");

        List<GameObject> allWalls = new List<GameObject>();
        allWalls.AddRange(walls);
        allWalls.AddRange(quadWalls);

        foreach (GameObject wall in allWalls)
        {
            Renderer renderer = wall.GetComponent<Renderer>();
            if (renderer == null || renderer.material == null)
                continue;

            Material mat = renderer.material;

            Texture2D paintTexture = null;

            if (mat.HasProperty("_MainTex"))
                paintTexture = mat.GetTexture("_MainTex") as Texture2D;

            if (paintTexture == null && mat.HasProperty("_PaintTexture"))
                paintTexture = mat.GetTexture("_PaintTexture") as Texture2D;

            if (paintTexture == null && mat.mainTexture != null)
                paintTexture = mat.mainTexture as Texture2D;

            if (paintTexture != null && paintTexture.name.Contains("PaintTexture"))
            {
                try
                {
                    string parentName = wall.transform.parent != null ? wall.transform.parent.name : "";
                    Vector3 parentPos = wall.transform.parent != null ? wall.transform.parent.position : Vector3.zero;

                    byte[] pngData = paintTexture.EncodeToPNG();
                    if (pngData != null && pngData.Length > 0)
                    {
                        string base64 = Convert.ToBase64String(pngData);

                        data.paints.Add(new WallPaintSaveData
                        {
                            wallName = wall.name,
                            parentWallName = parentName, 
                            parentPosition = new SerializableVector3(parentPos),
                            textureData = base64
                        });
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Blad konwersji tekstury dla {wall.name}: {e.Message}");
                }
            }
        }

        Debug.Log($"Zapisano {data.paints.Count} malowañ œcian");
    }
    void SaveWallTiles(ProjectData data)
    {
        GameObject tilesContainer = GameObject.Find("WallTilesContainer");
        if (tilesContainer == null)
        {
            return;
        }

        foreach (Transform tile in tilesContainer.transform)
        {
            string prefabName = ExtractPrefabName(tile.name);
            Transform parent = tile.parent;
            string parentWallName = "";
            Vector3 parentPos = Vector3.zero;

            data.wallTiles.Add(new WallTileSaveData
            {
                prefabName = prefabName,
                position = new SerializableVector3(tile.position),
                rotation = new SerializableQuaternion(tile.rotation),
                scale = new SerializableVector3(tile.localScale),
                parentWallName = parentWallName,
                parentPosition = new SerializableVector3(parentPos)
            });
        }

        Debug.Log($"Zapisano {data.wallTiles.Count} p³ytek œciennych");
    }
    string ExtractPrefabName(string objectName)
    {
        string cleaned = objectName;

        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\(Clone\)", "");
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"_Copy", "");
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"_\d+$", "");
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @" \d+$", "");

        return cleaned.Trim();
    }

    public List<string> GetSavedProjects()
    {
        if (!Directory.Exists(savePath))
            return new List<string>();

        string[] files = Directory.GetFiles(savePath, "*.json");
        return files.Select(f => Path.GetFileName(f)).ToList();
    }

    //////////////////////
    // LOADING
    ///////////////////////

    public void LoadProject(string fileName)
    {
        string fullPath = Path.Combine(savePath, fileName);

        if (!File.Exists(fullPath))
        {
            Debug.LogError($"Plik nie istnieje: {fullPath}");
            return;
        }

        try
        {
            string json = File.ReadAllText(fullPath);
            ProjectData data = JsonUtility.FromJson<ProjectData>(json);

            LoadBasicWalls(data);
            LoadQuadWallTests(data);
            LoadHoles(data);
            LoadDoorsAndWindows(data);
            LoadItems(data);
            LoadFloorQuads(data);
            LoadWallPaints(data);
            LoadWallTiles(data);
            if (wallBuilder != null)
            {
                wallBuilder.RegisterExistingWallsFromScene();
            }
            GameObject[] floors = GameObject.FindGameObjectsWithTag("floor");
            foreach (GameObject floor in floors)
            {
                Collider floorCollider = floor.GetComponent<Collider>();
                if (floorCollider != null)
                {
                    floorCollider.isTrigger = false;
                    floorCollider.enabled = true;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"B³¹d podczas wczytywania {e.Message}\n{e.StackTrace}");
        }
    }

    void LoadBasicWalls(ProjectData data)
    {
        if (basicWallPrefab == null)
        {
            return;
        }

        foreach (var wallData in data.basicWalls)
        {
            GameObject wall = Instantiate(basicWallPrefab);
            wall.transform.position = wallData.position.ToVector3();
            wall.transform.rotation = wallData.rotation.ToQuaternion();
            wall.transform.localScale = wallData.scale.ToVector3();
            wall.tag = "Wall";
            wall.name = wallData.wallName;
            if (wallBuilder != null)
            {
                wallBuilder.AddExistingWall(wall);
            }
        }

        Debug.Log($"Za³adowano {data.basicWalls.Count} podstawowych œcian");
    }

    void LoadQuadWallTests(ProjectData data)
    {
        if (wallQuadTestPrefab == null)
        {
            return;
        }

        foreach (var quadData in data.quadWallTests)
        {
            GameObject wallQuadTest = Instantiate(wallQuadTestPrefab);
            wallQuadTest.transform.position = quadData.parentPosition.ToVector3();
            wallQuadTest.transform.rotation = quadData.parentRotation.ToQuaternion();
            wallQuadTest.transform.localScale = quadData.parentScale.ToVector3();
            wallQuadTest.name = quadData.parentName;
            foreach (var childData in quadData.children)
            {
                Transform child = wallQuadTest.transform.Find(childData.childName);
                if (child != null)
                {
                    child.localPosition = childData.position.ToVector3();
                    child.localRotation = childData.rotation.ToQuaternion();
                    child.localScale = childData.scale.ToVector3();
                }
            }
        }
        if (quadWallManager != null)
        {
            quadWallManager.ForceCheckForNewWalls();
        }

        Debug.Log($"Za³adowano {data.quadWallTests.Count} WallQuadTest");
    }
    GameObject FindWallQuadTestByPosition(Vector3 position, float tolerance = 0.01f)
    {
        GameObject[] allObjects = FindObjectsOfType<GameObject>();

        foreach (GameObject obj in allObjects)
        {
            if (obj.name.Contains("WallQuadTest"))
            {
                float distance = Vector3.Distance(obj.transform.position, position);
                if (distance < tolerance)
                {
                    return obj;
                }
            }
        }
        return null;
    }
    void LoadHoles(ProjectData data)
    {
        if (quadWallManager == null)
        {
            Debug.LogWarning("QuadWallManager nie znaleziony nie mo¿na wczytaæ dziur");
            return;
        }
        Dictionary<Vector3, List<HoleSaveData>> holesByPosition = new Dictionary<Vector3, List<HoleSaveData>>();

        foreach (var hole in data.holes)
        {
            Vector3 pos = hole.parentPosition.ToVector3();

            Vector3? matchingKey = null;
            foreach (var key in holesByPosition.Keys)
            {
                if (Vector3.Distance(key, pos) < 0.01f)
                {
                    matchingKey = key;
                    break;
                }
            }

            if (matchingKey.HasValue)
            {
                holesByPosition[matchingKey.Value].Add(hole);
            }
            else
            {
                holesByPosition[pos] = new List<HoleSaveData> { hole };
            }
        }

        foreach (var kvp in holesByPosition)
        {
            Vector3 parentPos = kvp.Key;
            List<HoleSaveData> holes = kvp.Value;

            GameObject parentWall = FindWallQuadTestByPosition(parentPos);

            if (parentWall == null)
            {
                Debug.LogWarning($"Nie znaleziono WallQuadTest na pozycji {parentPos}");
                continue;
            }


            // Dla ka¿dej dziury znajduje odpowiedni¹ œcianê dziecko
            foreach (var hole in holes)
            {
                Transform wallTransform = parentWall.transform.Find(hole.wallName);
                if (wallTransform == null)
                {
                    Debug.LogWarning($"Nie znaleziono œciany: {hole.wallName} w {parentWall.name}");
                    continue;
                }

                GameObject wallObj = wallTransform.gameObject;

                Debug.Log($"Dodajê dziurê do {wallObj.name}, start={hole.holeStart.ToVector3()}, end={hole.holeEnd.ToVector3()}");

                // Dodaj dziurê
                quadWallManager.AddManualHole(
                    wallObj,
                    hole.holeStart.ToVector3(),
                    hole.holeEnd.ToVector3()
                );
            }
        }

        Debug.Log($"Zakoñczono ³adowanie dziur");
    }
    void LoadDoorsAndWindows(ProjectData data)
    {
        foreach (var doorWindowData in data.doorsWindows)
        {

            GameObject prefab = null;

            if (doorWindowData.tag == "Door")
            {
                prefab = Resources.Load<GameObject>($"DModels/{doorWindowData.prefabName}");
                if (prefab != null)
                    Debug.Log($"l : {doorWindowData.prefabName}");
            }
            else if (doorWindowData.tag == "Window")
            {
                prefab = Resources.Load<GameObject>($"WModels/{doorWindowData.prefabName}");
                if (prefab != null)
                    Debug.Log($"l : {doorWindowData.prefabName}");
            }

            if (prefab != null)
            {
                GameObject obj = Instantiate(prefab);
                obj.tag = doorWindowData.tag;
                PrefabReference prefabRef = obj.AddComponent<PrefabReference>();
                prefabRef.originalPrefabName = doorWindowData.prefabName;

                GameObject parent = null;
                if (!string.IsNullOrEmpty(doorWindowData.parentWallName))
                {
                    Vector3 parentPos = doorWindowData.parentPosition.ToVector3();
                    parent = FindWallQuadTestByPosition(parentPos);

                }
                if (parent != null)
                {
                    obj.transform.SetParent(parent.transform, false);
                }

                obj.transform.localPosition = doorWindowData.position.ToVector3();
                obj.transform.localRotation = doorWindowData.rotation.ToQuaternion();
                obj.transform.localScale = doorWindowData.scale.ToVector3();

                if (quadWallManager != null)
                {
                    Vector3 worldPos = obj.transform.position;
                    quadWallManager.RegisterDoorOrWindow(obj, worldPos);
                }
            }
            else
            {
                Debug.LogError($"Nie znaleziono: {doorWindowData.prefabName}");
            }
        }

        Debug.Log($"Za³adowano {data.doorsWindows.Count} drzwi/okien");
    }
    void LoadItems(ProjectData data)
    {
        foreach (var itemData in data.items)
        {
            GameObject prefab = Resources.Load<GameObject>($"SModels/{itemData.prefabName}");
            if (prefab != null)
            {
                GameObject obj = Instantiate(prefab);
                obj.transform.position = itemData.position.ToVector3();
                obj.transform.rotation = itemData.rotation.ToQuaternion();
                obj.transform.localScale = itemData.scale.ToVector3();
                obj.tag = "item";
                Collider itemCollider = obj.GetComponent<Collider>();
                if (itemCollider == null)
                {
                    itemCollider = obj.AddComponent<BoxCollider>();
                }
                itemCollider.enabled = true;
                itemCollider.isTrigger = false;

            }
            else
            {
                Debug.LogWarning($"Nie znaleziono prefabu: {itemData.prefabName}");
            }
        }
        Debug.Log($"Za³adowano {data.items.Count} mebli");
    }

    void LoadFloorQuads(ProjectData data)
    {
        GameObject floorContainer = new GameObject("FloorQuadsContainer");

        foreach (var quadData in data.floorQuads)
        {
            GameObject prefab = Resources.Load<GameObject>($"TModels/{quadData.prefabName}");
            if (prefab != null)
            {
                GameObject obj = Instantiate(prefab);
                obj.transform.position = quadData.position.ToVector3();
                obj.transform.rotation = quadData.rotation.ToQuaternion();
                obj.transform.localScale = quadData.scale.ToVector3();
                obj.transform.SetParent(floorContainer.transform);
                Collider quadCollider = obj.GetComponent<Collider>();
                if (quadCollider != null)
                {
                    quadCollider.enabled = false;
                }
            }
            else
            {
                Debug.LogWarning($" Nie znaleziono prefabu TModels/{quadData.prefabName}");
            }
        }

        Debug.Log($"Za³adowano {data.floorQuads.Count} p³ytek pod³ogi");
    }

    void LoadWallPaints(ProjectData data)
    {
        foreach (var paintData in data.paints)
        {
            GameObject parent = null;
            if (!string.IsNullOrEmpty(paintData.parentWallName))
            {
                Vector3 parentPos = paintData.parentPosition.ToVector3();
                parent = FindWallQuadTestByPosition(parentPos);

                if (parent != null)
                {
                    Debug.Log($"Znaleziono parenta: {parent.name} - {parent.transform.position}");
                }
                else
                {
                    Debug.LogWarning($"Nie znaleziono parenta na pozycji {parentPos}");
                    continue;
                }
            }
            GameObject wall = null;
            if (parent != null)
            {
                Transform wallTransform = parent.transform.Find(paintData.wallName);
                if (wallTransform != null)
                {
                    wall = wallTransform.gameObject;
                }
                else
                {
                    Debug.LogWarning($"Nie znaleziono œciany {paintData.wallName} w {parent.name}");
                    continue;
                }
            }
            else
            {
                wall = GameObject.Find(paintData.wallName);
            }

            if (wall == null)
            {
                Debug.LogWarning($"Nie znaleziono œciany: {paintData.wallName}");
                continue;
            }

            Renderer renderer = wall.GetComponent<Renderer>();
            if (renderer == null)
            {
                Debug.LogWarning($"Brak Renderer w {wall.name}");
                continue;
            }

            try
            {
                // Dekoduje Base64 do tekstury
                byte[] pngData = Convert.FromBase64String(paintData.textureData);
                Texture2D texture = new Texture2D(2, 2);

                if (texture.LoadImage(pngData))
                {
                    texture.name = $"PaintTexture_{paintData.wallName}";

                    if (renderer.material.HasProperty("_MainTex"))
                    {
                        renderer.material.mainTexture = texture;
                    }
                    else
                    {
                        Debug.LogWarning($"Blad materialu");
                    }
                }
                else
                {
                    Debug.LogError($"Nie mo¿na zaladowaæ obrazu dla {wall.name}");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"B³¹d podczas ladowania malowania dla {wall.name}: {e.Message}");
            }
        }

        Debug.Log($"Zakoñczono ³adowanie malowañ");
    }
    void LoadWallTiles(ProjectData data)
    {
        if (data.wallTiles.Count == 0)
        {
            return;
        }

        GameObject tilesContainer = GameObject.Find("WallTilesContainer");
        if (tilesContainer == null)
        {
            tilesContainer = new GameObject("WallTilesContainer");
        }

        foreach (var tileData in data.wallTiles)
        {
            GameObject prefab = Resources.Load<GameObject>($"TModels/{tileData.prefabName}");
            if (prefab != null)
            {
                GameObject tile = Instantiate(prefab);
                tile.transform.position = tileData.position.ToVector3();
                tile.transform.rotation = tileData.rotation.ToQuaternion();
                tile.transform.localScale = tileData.scale.ToVector3();
                tile.transform.SetParent(tilesContainer.transform);

                Collider tileCollider = tile.GetComponent<Collider>();
                if (tileCollider != null)
                {
                    Destroy(tileCollider);
                }
            }
            else
            {
                Debug.LogWarning($"Nie znaleziono prefabu: TModels/{tileData.prefabName}");
            }
        }

        Debug.Log($"Za³adowano {data.wallTiles.Count} p³ytek œciennych");
    }
}

[System.Serializable]
public class ProjectData
{
    public string projectName;
    public string saveDate;

    public List<WallSaveData> basicWalls = new List<WallSaveData>();
    public List<WallQuadTestSaveData> quadWallTests = new List<WallQuadTestSaveData>();
    public List<HoleSaveData> holes = new List<HoleSaveData>();
    public List<DoorWindowSaveData> doorsWindows = new List<DoorWindowSaveData>();
    public List<ItemSaveData> items = new List<ItemSaveData>();
    public List<FloorQuadSaveData> floorQuads = new List<FloorQuadSaveData>();
    public List<WallPaintSaveData> paints = new List<WallPaintSaveData>();
    public List<WallTileSaveData> wallTiles = new List<WallTileSaveData>();
}

[System.Serializable]
public class WallSaveData
{
    public string wallName;
    public SerializableVector3 position;
    public SerializableQuaternion rotation;
    public SerializableVector3 scale;
    public string tag;
}

[System.Serializable]
public class WallQuadTestSaveData
{
    public string parentName;
    public SerializableVector3 parentPosition;
    public SerializableQuaternion parentRotation;
    public SerializableVector3 parentScale;
    public List<WallChildData> children = new List<WallChildData>();
}

[System.Serializable]
public class WallChildData
{
    public string childName;
    public SerializableVector3 position;
    public SerializableQuaternion rotation;
    public SerializableVector3 scale;
}

[System.Serializable]
public class HoleSaveData
{
    public string wallName; 
    public string parentWallName;
    public SerializableVector3 parentPosition;
    public SerializableVector3 holeStart;
    public SerializableVector3 holeEnd;
}

[System.Serializable]
public class DoorWindowSaveData
{
    public string prefabName;
    public SerializableVector3 position;
    public SerializableQuaternion rotation;
    public SerializableVector3 scale;
    public string tag;
    public string parentWallName;
    public SerializableVector3 parentPosition;
}

[System.Serializable]
public class ItemSaveData
{
    public string prefabName;
    public SerializableVector3 position;
    public SerializableQuaternion rotation;
    public SerializableVector3 scale;
}

[System.Serializable]
public class FloorQuadSaveData
{
    public string prefabName;
    public SerializableVector3 position;
    public SerializableQuaternion rotation;
    public SerializableVector3 scale;
}

[System.Serializable]
public class WallPaintSaveData
{
    public string wallName;
    public string parentWallName; 
    public SerializableVector3 parentPosition;
    public string textureData; 
}
[System.Serializable]
public class WallTileSaveData
{
    public string prefabName;
    public SerializableVector3 position;
    public SerializableQuaternion rotation;
    public SerializableVector3 scale;
    public string parentWallName; 
    public SerializableVector3 parentPosition;
}

[System.Serializable]
public class SerializableVector3
{
    public float x, y, z;

    public SerializableVector3(Vector3 v)
    {
        x = v.x;
        y = v.y;
        z = v.z;
    }

    public Vector3 ToVector3()
    {
        return new Vector3(x, y, z);
    }
}

[System.Serializable]
public class SerializableQuaternion
{
    public float x, y, z, w;

    public SerializableQuaternion(Quaternion q)
    {
        x = q.x;
        y = q.y;
        z = q.z;
        w = q.w;
    }

    public Quaternion ToQuaternion()
    {
        return new Quaternion(x, y, z, w);
    }
}