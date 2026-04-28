using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;

public class StartMenuController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private UIDocument startMenuDocument;

    [Header("References")]
    [SerializeField] private Transform playerTransform; 
    [SerializeField] private ProjectSaveManager saveManager;

    [Header("Teleport Settings")]
    [SerializeField] private Vector3 gameStartPosition = new Vector3(0, 0, 0);

    private VisualElement root;
    private Button newProjectButton;
    private ScrollView savedProjectsScrollView;

    void Start()
    {
        if (playerTransform == null)
        {
            GameObject xrOrigin = GameObject.Find("XR Origin Hands (XR Rig)");
            if (xrOrigin == null)
                xrOrigin = GameObject.Find("XR Origin");

            if (xrOrigin != null)
                playerTransform = xrOrigin.transform;
        }

        if (saveManager == null)
            saveManager = FindObjectOfType<ProjectSaveManager>();

        SetupUI();
        ShowStartMenu();
    }

    void SetupUI()
    {
        root = startMenuDocument.rootVisualElement;

        newProjectButton = root.Q<Button>("NewProjectButton");
        savedProjectsScrollView = root.Q<ScrollView>("SavedProjectsScrollView");


        if (newProjectButton != null)
            newProjectButton.clicked += OnNewProjectClicked;

        LoadSavedProjectsList();
    }

    void LoadSavedProjectsList()
    {
        if (savedProjectsScrollView == null || saveManager == null) return;

        savedProjectsScrollView.Clear(); 

        List<string> savedProjects = saveManager.GetSavedProjects();

        if (savedProjects.Count == 0)
        {
            Label noSavesLabel = new Label("Brak zapisanych projektów");
            noSavesLabel.style.color = Color.gray;
            noSavesLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            noSavesLabel.style.marginTop = 20;
            savedProjectsScrollView.Add(noSavesLabel);
        }
        else
        {
            foreach (string projectFile in savedProjects)
            {
                Button projectButton = new Button();
                projectButton.text = FormatProjectName(projectFile);
                projectButton.AddToClassList("neumo-button");
                projectButton.AddToClassList("unity-button");
                projectButton.style.width = Length.Percent(95);
                projectButton.style.marginBottom = 5;
                projectButton.style.height = 40;

                string fileName = projectFile;
                projectButton.clicked += () => OnLoadProjectClicked(fileName);

                savedProjectsScrollView.Add(projectButton);
            }
        }
    }

    string FormatProjectName(string fileName)
    {
        string name = fileName.Replace(".json", "");

        int lastUnderscore = name.LastIndexOf('_');
        if (lastUnderscore > 0)
        {
            string datePart = name.Substring(lastUnderscore + 1);
            string namePart = name.Substring(0, lastUnderscore);

            int secondLastUnderscore = namePart.LastIndexOf('_');
            if (secondLastUnderscore > 0)
            {
                namePart = namePart.Substring(0, secondLastUnderscore);
            }

            return $"{namePart} ({FormatTimestamp(datePart)})";
        }

        return name;
    }

    string FormatTimestamp(string timestamp)
    {
        if (timestamp.Length >= 13)
        {
            string date = timestamp.Substring(6, 2) + "." + timestamp.Substring(4, 2) + "." + timestamp.Substring(0, 4);
            string time = timestamp.Substring(9, 2) + ":" + timestamp.Substring(11, 2);
            return $"{date} {time}";
        }
        return timestamp;
    }

    void OnNewProjectClicked()
    {

        TeleportPlayer(gameStartPosition);
        HideStartMenu();
    }

    void OnLoadProjectClicked(string fileName)
    {

        if (saveManager != null)
        {
            saveManager.LoadProject(fileName);
        }

        TeleportPlayer(gameStartPosition);
        HideStartMenu();
    }

    void TeleportPlayer(Vector3 position)
    {
        if (playerTransform != null)
        {
            playerTransform.position = position;
        }
        else
        {
            Debug.LogError("Nie można teleportować");
        }
    }

    void ShowStartMenu()
    {
        if (startMenuDocument != null)
        {
            startMenuDocument.gameObject.SetActive(true);
        }

    }

    void HideStartMenu()
    {
        if (startMenuDocument != null)
        {
            startMenuDocument.gameObject.SetActive(false);
        }

    }

    public void ReturnToStartMenu()
    {
        ShowStartMenu();
    }
}