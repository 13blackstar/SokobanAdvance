using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LevelEditorUI : MonoBehaviour
{
    [Header("Tham chiếu hệ thống")]
    public LevelEditorController editorController;
    public EnvironmentThemeManager themeManager; 

    [Header("Các Panel chính trên Canvas")]
    public GameObject mainMenuPanel;
    public GameObject myLevelsPanel;
    public GameObject createMapPanel;
    public GameObject saveDialogPanel;

    [Header("Danh sách My Levels (Lưu riêng trên máy)")]
    public Transform myLevelsContentRoot;         
    public CustomLevelCardUI levelCardPrefab;    
    public TMP_Text emptyListHintText;           

    [Header("Nút thao tác màn chơi đang chọn (Hàng dưới cùng)")]
    public Button editSelectedButton;            
    public Button deleteSelectedButton;          

    private CustomLevelData selectedCustomLevel;
    private CustomLevelCardUI selectedCardUI;

    [Header("Thanh công cụ Create Map")]
    public GameObject buildToolbarsGroup;        
    public TMP_Text elevationText;               
    public TMP_Text statusToastText;             
    public TMP_Text testPlayButtonText;          
    public Image testPlayButtonIcon;             
    public Sprite playTestIconSprite;            
    public Sprite editModeIconSprite;            

    [Header("Hộp thoại Lưu màn chơi (Save Dialog)")]
    public TMP_InputField levelNameInput;
    public TMP_InputField difficultyInput;
    public TMP_Dropdown difficultyDropdown;      
    public TMP_Dropdown bgmDropdown;             
    public TMP_Dropdown themeDropdown;           
    [Header("Create Map Theme Selector")]
    public Button btnCycleTheme;
    public TextMeshProUGUI currentThemeNameText; 
    private CustomLevelData currentEditingMeta;

    [Header("Nhạc nền tự chọn từ máy")]
    public TMP_Text selectedCustomAudioText; 
    private string pendingCustomAudioFile = "";
    private string pendingCustomAudioDisplay = "";

    public void OnBrowseCustomAudioButton()
    {
        string pickedPath = NativeAudioPicker.PickAudioFile();
        if (string.IsNullOrEmpty(pickedPath)) return;

        string importedFileName = CustomLevelStorage.ImportAudioFileToLocal(pickedPath);
        if (!string.IsNullOrEmpty(importedFileName))
        {
            pendingCustomAudioFile = importedFileName;
            pendingCustomAudioDisplay = System.IO.Path.GetFileName(pickedPath);

            if (currentEditingMeta != null)
            {
                currentEditingMeta.customAudioFileName = pendingCustomAudioFile;
                currentEditingMeta.customAudioDisplayName = pendingCustomAudioDisplay;
            }

            UpdateCustomAudioLabel();

            if (GameManager.Instance != null)
                GameManager.Instance.PlayLevelBGM(0, pendingCustomAudioFile);
        }
    }

    public void OnClearCustomAudioButton()
    {
        pendingCustomAudioFile = "";
        pendingCustomAudioDisplay = "";

        if (currentEditingMeta != null)
        {
            currentEditingMeta.customAudioFileName = "";
            currentEditingMeta.customAudioDisplayName = "";
        }

        UpdateCustomAudioLabel();

        int fallbackIdx = bgmDropdown != null ? bgmDropdown.value : 0;
        if (GameManager.Instance != null)
            GameManager.Instance.PlayLevelBGM(fallbackIdx, "");
    }

    private void UpdateCustomAudioLabel()
    {
        if (selectedCustomAudioText == null) return;

        if (!string.IsNullOrEmpty(pendingCustomAudioDisplay))
            selectedCustomAudioText.text = $"{pendingCustomAudioDisplay}";
        else
            selectedCustomAudioText.text = "Default";
    }

    void Start()
    {
        if (editorController != null)
        {
            editorController.OnElevationChanged += UpdateElevationDisplay;
            editorController.OnStatusMessage += ShowStatusMessage;
        }

        UpdateThemeButtonLabel();

        if (saveDialogPanel != null) saveDialogPanel.SetActive(false);
    }

    #region 1. Điều hướng giữa Main Menu -> My Levels -> Create Map

    public void OpenMyLevelsScreen()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (createMapPanel != null) createMapPanel.SetActive(false);
        if (saveDialogPanel != null) saveDialogPanel.SetActive(false);
        if (myLevelsPanel != null) myLevelsPanel.SetActive(true);

        if (editorController != null)
        {
            editorController.ClearAllObjects();
            editorController.gameObject.SetActive(false);
        }

        if (themeManager != null)
            themeManager.ApplyThemeByIndex(0);

        if (GameManager.Instance != null)
            GameManager.Instance.RestoreDefaultBGM();

        RefreshMyLevelsList();
    }

    public void BackToMainMenu()
    {
        if (myLevelsPanel != null) myLevelsPanel.SetActive(false);
        if (createMapPanel != null) createMapPanel.SetActive(false);
        if (saveDialogPanel != null) saveDialogPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);

        if (editorController != null)
        {
            editorController.ClearAllObjects();
            editorController.gameObject.SetActive(false);
        }

        if (themeManager != null)
            themeManager.ApplyThemeByIndex(0);

        if (GameManager.Instance != null)
            GameManager.Instance.RestoreDefaultBGM();
    }

    public void CreateNewBlankMap()
    {
        currentEditingMeta = new CustomLevelData
        {
            levelName = "",
            difficultyStars = 1,
            bgmIndex = 0,
            themeIndex = 0
        };

        EnterEditorWithData(currentEditingMeta, startInPlayMode: false);
    }
    public void EnsureEditorReadyOnPanelOpen()
    {
        if (currentEditingMeta == null)
            CreateNewBlankMap();
        else if (editorController != null)
        {
            editorController.gameObject.SetActive(true);
            editorController.enabled = true;
        }
    }

    private void EnterEditorWithData(CustomLevelData data, bool startInPlayMode)
    {
        currentEditingMeta = data;
        
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (myLevelsPanel != null) myLevelsPanel.SetActive(false);
        if (saveDialogPanel != null) saveDialogPanel.SetActive(false);

        if (startInPlayMode)
        {
            if (createMapPanel != null) createMapPanel.SetActive(false);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartCustomLevel(data, fromEditorTestPlay: false);
            }
            return;
        }

        if (createMapPanel != null) createMapPanel.SetActive(true);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetTargetsForEditor();
            GameManager.Instance.PlayLevelBGM(data.bgmIndex, data.customAudioFileName);
        }

        if (editorController != null)
        {
            editorController.gameObject.SetActive(true);
            editorController.enabled = true;
            editorController.LoadLevelIntoEditor(data, startInPlayMode: false);
        }

        if (themeManager != null)
            themeManager.ApplyThemeByIndex(data.themeIndex);
        UpdateThemeButtonLabel();

        pendingCustomAudioFile = data.customAudioFileName;
        pendingCustomAudioDisplay = data.customAudioDisplayName;
        UpdateCustomAudioLabel();

        UpdateElevationDisplay(editorController != null ? editorController.currentGridY : 0);
        SyncPlayTestUIState(false);
    }

    #endregion

    #region 2. Danh sách màn chơi lưu cục bộ trên máy

    public void RefreshMyLevelsList()
    {
        if (myLevelsContentRoot == null || levelCardPrefab == null) return;

        for (int i = myLevelsContentRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = myLevelsContentRoot.GetChild(i);
            if (emptyListHintText != null && child == emptyListHintText.transform) continue;
            Destroy(child.gameObject);
        }

        selectedCustomLevel = null;
        selectedCardUI = null;

        List<CustomLevelData> localLevels = CustomLevelStorage.GetAllLocalLevels();
        Debug.Log("Số map đã lưu: " + localLevels.Count);

        if (emptyListHintText != null)
            emptyListHintText.gameObject.SetActive(localLevels.Count == 0);

        CustomLevelCardUI firstCard = null;
        CustomLevelData firstLevel = null;

        foreach (CustomLevelData lvl in localLevels)
        {
            CustomLevelCardUI card = Instantiate(levelCardPrefab, myLevelsContentRoot);
            card.Setup(
                lvl,
                onSelect: (selectedData, clickedCard) => SelectCustomLevelCard(selectedData, clickedCard),
                onPlay: (playData) => EnterEditorWithData(playData, startInPlayMode: true)
            );

            if (firstCard == null)
            {
                firstCard = card;
                firstLevel = lvl;
            }
        }

        if (firstCard != null && firstLevel != null)
        {
            SelectCustomLevelCard(firstLevel, firstCard);
        }
        else
        {
            UpdateBottomActionButtonsState();
        }
    }
    private void SelectCustomLevelCard(CustomLevelData data, CustomLevelCardUI cardUI)
    {
        if (selectedCardUI != null)
            selectedCardUI.SetSelected(false);

        selectedCustomLevel = data;
        selectedCardUI = cardUI;

        if (selectedCardUI != null)
            selectedCardUI.SetSelected(true);

        UpdateBottomActionButtonsState();
    }
    private void UpdateBottomActionButtonsState()
    {
        bool hasSelection = selectedCustomLevel != null;
        if (editSelectedButton != null) editSelectedButton.interactable = hasSelection;
        if (deleteSelectedButton != null) deleteSelectedButton.interactable = hasSelection;
    }

    public void OnEditSelectedLevelButton()
    {
        if (selectedCustomLevel == null) return;
        EnterEditorWithData(selectedCustomLevel, startInPlayMode: false);
    }

    public void OnDeleteSelectedLevelButton()
    {
        if (selectedCustomLevel == null) return;
        CustomLevelStorage.DeleteLevel(selectedCustomLevel.levelId);
        RefreshMyLevelsList();
    }

    #endregion

    #region 3. Các nút bấm trên thanh công cụ Create Map

    public void OnSelectItemButton(string itemId)
    {
        if (editorController != null)
            editorController.SelectCatalogItem(itemId);
    }

    public void OnSelectBuildTool() => editorController?.SetToolMode(EditorToolMode.Build);
    public void OnSelectMoveTool() => editorController?.SetToolMode(EditorToolMode.Move);
    public void OnSelectDeleteTool() => editorController?.SetToolMode(EditorToolMode.Delete);
    public void OnRotateButton() => editorController?.RotateCurrentTarget();
    public void OnElevationUpButton() => editorController?.ChangeElevation(1);
    public void OnElevationDownButton() => editorController?.ChangeElevation(-1);

    public void OnToggleTestPlayButton()
    {
        if (editorController == null) return;

        if (!editorController.isPlayTesting)
        {
            CustomLevelData snapshot = editorController.BuildCurrentLevelData();

            bool hasPlayer = snapshot.objects.Exists(obj => obj.itemId == "Player");
            if (!hasPlayer)
            {
                ShowStatusMessage("Hãy đặt nhân vật Slime (Player) trước khi chơi thử!");
                return;
            }

            if (currentEditingMeta != null)
            {
                snapshot.themeIndex = currentEditingMeta.themeIndex;
                snapshot.bgmIndex = currentEditingMeta.bgmIndex;
            }

            if (GameManager.Instance != null)
            {
                snapshot.customAudioFileName = pendingCustomAudioFile;
                snapshot.customAudioDisplayName = pendingCustomAudioDisplay;
                GameManager.Instance.StartCustomLevel(snapshot, fromEditorTestPlay: true);
                GameManager.Instance.isPlaytestingCustomMap = true;
            }
            SyncPlayTestUIState(editorController.isPlayTesting);
        }
        else
        {
            ReturnToEditorAfterTestWin();
        }
    }

    public void ReturnToEditorAfterTestWin()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetTargetsForEditor();
            GameManager.Instance.isPlayingCustomLevel = false;
            GameManager.Instance.isTestPlayingInEditor = false;
        }

        if (editorController != null && editorController.isPlayTesting)
        {
            editorController.TogglePlayTest();
        }
        SyncPlayTestUIState(false);
    }

    private void SyncPlayTestUIState(bool isTesting)
    {
        if (buildToolbarsGroup != null)
            buildToolbarsGroup.SetActive(!isTesting);

        if (testPlayButtonText != null)
            testPlayButtonText.text = isTesting ? "Dừng thử" : "Chơi thử";

        if (testPlayButtonIcon != null)
        {
            Sprite targetSprite = isTesting ? editModeIconSprite : playTestIconSprite;
            if (targetSprite != null)
                testPlayButtonIcon.sprite = targetSprite;
        }
    }

    private void UpdateElevationDisplay(int gridY)
    {
        if (elevationText != null)
            elevationText.text = $"Floor: {gridY}";
    }

    private void ShowStatusMessage(string msg)
    {
        if (statusToastText != null)
            statusToastText.text = msg;
    }
    public void OnThemeDropdownChanged(int themeIndex)
    {
        if (currentEditingMeta != null)
            currentEditingMeta.themeIndex = themeIndex;

        if (themeManager != null)
            themeManager.ApplyThemeByIndex(themeIndex);
    }

    public void OnBgmDropdownChanged(int bgmIndex)
    {
        if (currentEditingMeta != null)
            currentEditingMeta.bgmIndex = bgmIndex;

        pendingCustomAudioFile = "";
        pendingCustomAudioDisplay = "";
        if (currentEditingMeta != null)
        {
            currentEditingMeta.customAudioFileName = "";
            currentEditingMeta.customAudioDisplayName = "";
        }
        UpdateCustomAudioLabel();

        if (GameManager.Instance != null)
            GameManager.Instance.PlayLevelBGM(bgmIndex, "");
    }
    public void OnCycleThemeClicked()
    {
        if (themeManager == null || themeManager.themes == null || themeManager.themes.Length == 0)
            return;

        int nextIndex = (themeManager.CurrentThemeIndex + 1) % themeManager.themes.Length;
        themeManager.ApplyThemeByIndex(nextIndex);

        if (currentEditingMeta != null)
            currentEditingMeta.themeIndex = nextIndex;

        UpdateThemeButtonLabel();

        if (GameManager.Instance != null)
            GameManager.Instance.PlayThemeBGM();
    }

    private void UpdateThemeButtonLabel()
    {
        if (themeManager == null || themeManager.themes == null || themeManager.themes.Length == 0)
            return;

        StageThemeProfile activeTheme = themeManager.themes[themeManager.CurrentThemeIndex];
        if (currentThemeNameText != null && activeTheme != null)
        {
            currentThemeNameText.text = activeTheme.themeName;
        }
    }

    #endregion

    #region 4. Hộp thoại Lưu màn chơi (Tên, Độ khó, Nhạc nền, Bối cảnh)

    public void OpenSaveDialog()
    {
        if (saveDialogPanel == null) return;

        if (editorController != null) editorController.enabled = false;

        if (currentEditingMeta != null)
        {
            if (levelNameInput != null) levelNameInput.text = currentEditingMeta.levelName;
            if (difficultyInput != null) difficultyInput.text = currentEditingMeta.difficultyText;
            if (difficultyDropdown != null) difficultyDropdown.value = Mathf.Clamp(currentEditingMeta.difficultyStars - 1, 0, 4);
            if (bgmDropdown != null) bgmDropdown.value = currentEditingMeta.bgmIndex;
            if (themeDropdown != null) themeDropdown.value = currentEditingMeta.themeIndex;
        }

        saveDialogPanel.SetActive(true);
    }

    public void CloseSaveDialog()
    {
        if (saveDialogPanel != null) saveDialogPanel.SetActive(false);
        if (editorController != null) editorController.enabled = true;
    }

    public void ConfirmSaveLevel()
    {
        if (editorController == null) return;

        string finalName = levelNameInput != null ? levelNameInput.text : "Custom Level";
        string diffText = difficultyInput != null ? difficultyInput.text.Trim() : "";
        int stars = difficultyDropdown != null ? (difficultyDropdown.value + 1) : 1;
        int bgmIdx = bgmDropdown != null ? bgmDropdown.value : 0;
        int themeIdx = themeManager != null ? themeManager.CurrentThemeIndex : 0;

        if (currentEditingMeta != null)
        {
            currentEditingMeta.levelName = finalName;
            currentEditingMeta.difficultyText = diffText;
            currentEditingMeta.difficultyStars = stars;
            currentEditingMeta.themeIndex = themeIdx;
        }

        editorController.SaveCurrentLevelToDevice(finalName, diffText, bgmIdx, themeIdx, pendingCustomAudioFile, pendingCustomAudioDisplay);

        CloseSaveDialog();
    }

    #endregion
}