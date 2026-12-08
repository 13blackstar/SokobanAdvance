using FMODUnity;
using UnityEditor;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("Level Settings (Màn chơi gốc)")]
    public GameObject[] levelPrefabs;
    public int[] campaignLevelThemes; 
    private int currentLevelIndex = 0;
    private GameObject currentLevelInstance;

    [Header("Win Condition")]
    private int totalTargets = 0;
    public int filledTargets = 0;

    [Header("Win Panels")]
    public GameObject winPanel;          
    public GameObject mapVerifiedPanel;  

    [HideInInspector]
    public bool isPlaytestingCustomMap = false;

    [Header("Menu UI Settings")]
    public GameObject mainMenuPanel;
    public GameObject levelSelectPanel;
    public GameObject inGameUIPanel;
    public GameObject mainMenuSettingsPanel;

    [Header("In-Game UI Settings")]
    public GameObject pausePanel;

    [Header("Custom Level & Theme References")]
    public LevelEditorController levelEditorController;
    public LevelEditorUI levelEditorUI;
    public EnvironmentThemeManager themeManager;

    [Header("Tutorial Guide")]
    public TutorialSlimeGuide tutorialGuide;

    [Header("Audio Settings (FMOD)")]
    public EventReference bgmEvent;             
    public EventReference[] customBgmEvents;    
    public EventReference sfxWin;
    private FMOD.Studio.EventInstance bgmInstance;
    private EventReference currentPlayingBgm;

    private FMOD.Sound customAudioSound;
    private FMOD.Channel customAudioChannel;
    private string currentPlayingCustomFile = "";

    public bool isPaused = false;
    public bool isPlayingCustomLevel = false;
    public bool isTestPlayingInEditor = false;

    private CustomLevelData activeCustomLevelData;
    private const string UNLOCKED_LEVEL_KEY = "UnlockedLevel";

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    private void Start()
    {
        if (!bgmEvent.IsNull)
        {
            PlayBGM(bgmEvent);
        }
        ShowMainMenu();
    }

    private void Update()
    {
        bool isSaveDialogOpen = levelEditorUI != null
            && levelEditorUI.saveDialogPanel != null
            && levelEditorUI.saveDialogPanel.activeSelf;

        if (isSaveDialogOpen) return;

        bool isActivelyPlaying = inGameUIPanel.activeSelf || isTestPlayingInEditor;

        if (isActivelyPlaying)
        {
            if (Input.GetKeyDown(KeyCode.R) && !isPaused)
            {
                RestartLevel();
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (isPaused) ResumeGame();
                else PauseGame();
            }
        }
    }

    private void OnDestroy()
    {
        StopCustomAudioFile();
        if (bgmInstance.isValid())
        {
            bgmInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            bgmInstance.release();
        }
    }

    #region 1. Điều hướng Menu & Màn chơi gốc

    public void ShowMainMenu()
    {
        CancelInvoke(nameof(CheckWinCondition));

        mainMenuPanel.SetActive(true);
        levelSelectPanel.SetActive(false);
        inGameUIPanel.SetActive(false);
        winPanel.SetActive(false);
        if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(false);
        pausePanel.SetActive(false);
        if (mainMenuSettingsPanel != null) mainMenuSettingsPanel.SetActive(false);

        if (currentLevelInstance != null) Destroy(currentLevelInstance);

        if (levelEditorController != null)
        {
            levelEditorController.ClearAllObjects();
            levelEditorController.gameObject.SetActive(false);
        }

        isPlayingCustomLevel = false;
        isTestPlayingInEditor = false;
        isPlaytestingCustomMap = false;
        Time.timeScale = 1f;
        isPaused = false;

        if (tutorialGuide != null) tutorialGuide.HideTutorial();
        RestoreDefaultBGM();
        if (themeManager != null) themeManager.ApplyThemeByIndex(0);
    }

    public void ShowLevelSelect()
    {
        CancelInvoke(nameof(CheckWinCondition));
        Time.timeScale = 1f;
        isPaused = false;
        isPlayingCustomLevel = false;
        isTestPlayingInEditor = false;
        isPlaytestingCustomMap = false;

        if (currentLevelInstance != null) Destroy(currentLevelInstance);

        mainMenuPanel.SetActive(false);
        levelSelectPanel.SetActive(true);
        inGameUIPanel.SetActive(false);
        winPanel.SetActive(false);
        if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(false);
        pausePanel.SetActive(false);

        if (tutorialGuide != null) tutorialGuide.HideTutorial();
        RestoreDefaultBGM();
        if (themeManager != null) themeManager.ApplyThemeByIndex(0);
    }

    public void GoToMenu()
    {
        if (isPlayingCustomLevel)
        {
            ExitCustomLevelFlow();
            return;
        }
        ShowMainMenu();
    }
    public void BackToLevelSelect()
    {
        if (isPlayingCustomLevel)
        {
            ExitCustomLevelFlow();
            return;
        }

        ShowLevelSelect();
    }

    public void OpenMainMenuSettings()
    {
        mainMenuSettingsPanel.SetActive(true);
    }

    public void CloseMainMenuSettings()
    {
        mainMenuSettingsPanel.SetActive(false);
    }

    public void PauseGame()
    {
        if (winPanel.activeSelf || (mapVerifiedPanel != null && mapVerifiedPanel.activeSelf)) return;
        isPaused = true;
        pausePanel.SetActive(true);
        Time.timeScale = 0f;
    }

    public void ResumeGame()
    {
        isPaused = false;
        pausePanel.SetActive(false);
        Time.timeScale = 1f;
    }

    public void LoadLevel(int index)
    {
        CancelInvoke(nameof(CheckWinCondition));
        Time.timeScale = 1f;
        isPaused = false;
        isPlayingCustomLevel = false;
        isTestPlayingInEditor = false;
        isPlaytestingCustomMap = false;

        mainMenuPanel.SetActive(false);
        levelSelectPanel.SetActive(false);
        inGameUIPanel.SetActive(true);
        winPanel.SetActive(false);
        if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(false);
        pausePanel.SetActive(false);

        if (currentLevelInstance != null) Destroy(currentLevelInstance);

        totalTargets = 0;
        filledTargets = 0;

        if (index >= 0 && index < levelPrefabs.Length)
        {
            currentLevelInstance = Instantiate(levelPrefabs[index], Vector3.zero, Quaternion.identity);
            currentLevelIndex = index;

            foreach (var pc in currentLevelInstance.GetComponentsInChildren<PlayerController>(true))
            {
                pc.enabled = true;
            }

            int targetThemeIndex = 0;
            LevelMetadata meta = currentLevelInstance.GetComponent<LevelMetadata>();

            if (tutorialGuide != null)
            {
                if (meta != null && meta.tutorialLines != null && meta.tutorialLines.Length > 0)
                    tutorialGuide.ShowTutorial(meta.tutorialLines);
                else
                    tutorialGuide.HideTutorial();
            }

            if (meta != null)
            {
                targetThemeIndex = meta.themeIndex;
            }
            else if (campaignLevelThemes != null && index < campaignLevelThemes.Length)
            {
                targetThemeIndex = campaignLevelThemes[index];
            }

            if (themeManager != null)
            {
                themeManager.ApplyThemeByIndex(targetThemeIndex);
            }

            StopCustomAudioFile();
            PlayThemeBGM();
        }
        else
        {
            Debug.Log("ĐÃ PHÁ ĐẢO TOÀN BỘ GAME!");
            ShowMainMenu();
        }
    }

    public void RestartLevel()
    {
        if (isPlayingCustomLevel && activeCustomLevelData != null)
        {
            StartCustomLevel(activeCustomLevelData, isTestPlayingInEditor);
            return;
        }
        LoadLevel(currentLevelIndex);
    }

    public void NextLevel()
    {
        if (isPlayingCustomLevel)
        {
            ExitCustomLevelFlow();
            return;
        }
        LoadLevel(currentLevelIndex + 1);
    }

    public void LoadLevelByNumber(int levelNumber)
    {
        LoadLevel(levelNumber - 1);
    }

    public int GetUnlockedLevel()
    {
        return PlayerPrefs.GetInt(UNLOCKED_LEVEL_KEY, 1);
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
        StopCustomAudioFile();

#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
    Application.Quit();
#endif
    }

    #endregion

    #region 2. Điều phối Màn chơi tự tạo (Custom Level & Test Play)

    public void StartCustomLevel(CustomLevelData data, bool fromEditorTestPlay)
    {
        if (data == null || levelEditorController == null) return;

        CancelInvoke(nameof(CheckWinCondition));
        Time.timeScale = 1f;
        isPaused = false;

        activeCustomLevelData = data;
        isPlayingCustomLevel = true;
        isTestPlayingInEditor = fromEditorTestPlay;
        isPlaytestingCustomMap = fromEditorTestPlay;

        if (currentLevelInstance != null) Destroy(currentLevelInstance);

        totalTargets = 0;
        filledTargets = 0;

        mainMenuPanel.SetActive(false);
        levelSelectPanel.SetActive(false);
        winPanel.SetActive(false);
        if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(false);
        pausePanel.SetActive(false);

        inGameUIPanel.SetActive(!fromEditorTestPlay);
        if (tutorialGuide != null) tutorialGuide.HideTutorial();

        levelEditorController.gameObject.SetActive(true);
        levelEditorController.enabled = true;
        levelEditorController.LoadLevelIntoEditor(data, startInPlayMode: true);

        if (themeManager != null)
        {
            themeManager.ApplyThemeByIndex(data.themeIndex);
        }
        PlayLevelBGM(data.bgmIndex, data.customAudioFileName);
    }

    public void ResetTargetsForEditor()
    {
        CancelInvoke(nameof(CheckWinCondition));
        totalTargets = 0;
        filledTargets = 0;
        isPaused = false;
        isPlaytestingCustomMap = false;
        if (winPanel != null) winPanel.SetActive(false);
        if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(false);
    }

    private void ExitCustomLevelFlow()
    {
        CancelInvoke(nameof(CheckWinCondition));
        Time.timeScale = 1f;
        isPaused = false;
        winPanel.SetActive(false);
        pausePanel.SetActive(false);
        inGameUIPanel.SetActive(false);

        bool wasTestingInEditor = isTestPlayingInEditor;
        isPlayingCustomLevel = false;
        isTestPlayingInEditor = false;

        if (wasTestingInEditor && levelEditorUI != null)
        {
            levelEditorUI.ReturnToEditorAfterTestWin();
        }
        else if (levelEditorUI != null)
        {
            RestoreDefaultBGM();
            if (themeManager != null) themeManager.ApplyThemeByIndex(0);
            levelEditorUI.OpenMyLevelsScreen();
        }
        else
        {
            ShowMainMenu();
        }
    }

    public void OnClickContinueEditMap()
    {
        isPaused = false;
        isPlaytestingCustomMap = false;

        if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(false);
        if (inGameUIPanel != null) inGameUIPanel.SetActive(false);

        if (levelEditorUI != null)
        {
            levelEditorUI.gameObject.SetActive(true);
            levelEditorUI.ReturnToEditorAfterTestWin();
        }
    }

    public void OnClickReplayCustomMap()
    {
        isPaused = false;
        if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(false);

        RestartLevel();
    }

    public void OnClickSaveVerifiedMap()
    {
        isPaused = false;
        isPlaytestingCustomMap = false;

        if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(false);
        if (inGameUIPanel != null) inGameUIPanel.SetActive(false);

        if (levelEditorUI != null)
        {
            levelEditorUI.gameObject.SetActive(true);
            levelEditorUI.ReturnToEditorAfterTestWin();
            levelEditorUI.OpenSaveDialog();
        }
    }

    #endregion

    #region 3. Điều kiện thắng & Nhạc nền FMOD

    public void RegisterTarget() { totalTargets++; }

    public void TargetFilled()
    {
        filledTargets++;
        CancelInvoke(nameof(CheckWinCondition));
        Invoke(nameof(CheckWinCondition), 0.25f);
    }

    public void TargetEmptied() { filledTargets--; }

    private void CheckWinCondition()
    {
        if (levelEditorController != null && levelEditorController.gameObject.activeInHierarchy && !levelEditorController.isPlayTesting)
            return;

        if (filledTargets >= totalTargets && totalTargets > 0)
        {
            if (!isPlayingCustomLevel)
            {
                int nextUnlocked = currentLevelIndex + 2;
                if (nextUnlocked > GetUnlockedLevel())
                {
                    PlayerPrefs.SetInt(UNLOCKED_LEVEL_KEY, nextUnlocked);
                    PlayerPrefs.Save();
                }
            }

            HandleLevelWin();

            if (!sfxWin.IsNull)
            {
                RuntimeManager.PlayOneShot(sfxWin);
            }
        }
    }

    public void HandleLevelWin()
    {
        if (tutorialGuide != null) tutorialGuide.HideTutorial();
        isPaused = true;

        if (isPlaytestingCustomMap || isTestPlayingInEditor)
        {
            if (mapVerifiedPanel != null) mapVerifiedPanel.SetActive(true);
        }
        else
        {
            if (inGameUIPanel != null) inGameUIPanel.SetActive(false);
            if (winPanel != null) winPanel.SetActive(true);
        }
    }

    public void PlayLevelBGM(int bgmIndex, string customAudioFileName = "")
    {
        string fullPath = CustomLevelStorage.GetCustomAudioFullPath(customAudioFileName);
        if (!string.IsNullOrEmpty(fullPath))
        {
            PlayCustomAudioFromFile(fullPath, customAudioFileName);
            return;
        }

        StopCustomAudioFile();
        PlayThemeBGM();
    }
    public void PlayThemeBGM()
    {
        if (!string.IsNullOrEmpty(currentPlayingCustomFile))
            return;

        if (themeManager != null && themeManager.themes != null &&
            themeManager.CurrentThemeIndex >= 0 && themeManager.CurrentThemeIndex < themeManager.themes.Length)
        {
            StageThemeProfile activeTheme = themeManager.themes[themeManager.CurrentThemeIndex];
            if (activeTheme != null && !activeTheme.themeBgm.IsNull)
            {
                PlayBGM(activeTheme.themeBgm);
                return;
            }
        }

        RestoreDefaultBGM();
    }

    private void PlayCustomAudioFromFile(string fullPath, string fileKey)
    {
        if (customAudioChannel.hasHandle() && currentPlayingCustomFile == fileKey)
        {
            customAudioChannel.isPlaying(out bool isPlaying);
            if (isPlaying) return;
        }

        if (bgmInstance.isValid())
        {
            bgmInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            bgmInstance.release();
            currentPlayingBgm = default;
        }

        StopCustomAudioFile();

        FMOD.RESULT result = RuntimeManager.CoreSystem.createSound(
            fullPath,
            FMOD.MODE.CREATESTREAM | FMOD.MODE.LOOP_NORMAL,
            out customAudioSound
        );

        if (result == FMOD.RESULT.OK)
        {
            FMOD.ChannelGroup targetGroup;
            if (RuntimeManager.StudioSystem.getBus("bus:/BGM", out FMOD.Studio.Bus bgmBus) == FMOD.RESULT.OK)
            {
                bgmBus.lockChannelGroup();
                bgmBus.getChannelGroup(out targetGroup);
            }
            else
            {
                RuntimeManager.CoreSystem.getMasterChannelGroup(out targetGroup);
            }

            RuntimeManager.CoreSystem.playSound(customAudioSound, targetGroup, false, out customAudioChannel);
            currentPlayingCustomFile = fileKey;
        }
        else
        {
            Debug.LogWarning($"Không thể phát file nhạc {fullPath}: {result}");
            RestoreDefaultBGM();
        }
    }

    private void StopCustomAudioFile()
    {
        if (customAudioChannel.hasHandle())
        {
            customAudioChannel.stop();
            customAudioChannel.clearHandle();
        }
        if (customAudioSound.hasHandle())
        {
            customAudioSound.release();
            customAudioSound.clearHandle();
        }
        currentPlayingCustomFile = "";
    }

    public void RestoreDefaultBGM()
    {
        StopCustomAudioFile();
        if (!bgmEvent.IsNull)
        {
            PlayBGM(bgmEvent);
        }
    }

    public void PlayCustomBGM(int bgmIndex)
    {
        if (customBgmEvents != null && bgmIndex >= 0 && bgmIndex < customBgmEvents.Length && !customBgmEvents[bgmIndex].IsNull)
        {
            PlayBGM(customBgmEvents[bgmIndex]);
        }
        else
        {
            RestoreDefaultBGM();
        }
    }

    private void PlayBGM(EventReference targetEvent)
    {
        if (bgmInstance.isValid() && currentPlayingBgm.Guid == targetEvent.Guid)
            return;

        if (bgmInstance.isValid())
        {
            bgmInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            bgmInstance.release();
        }

        currentPlayingBgm = targetEvent;
        bgmInstance = RuntimeManager.CreateInstance(targetEvent);
        bgmInstance.start();
    }

    #endregion
}