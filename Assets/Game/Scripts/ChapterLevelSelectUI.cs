using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

[Serializable]
public class ChapterData
{
    public string chapterName = "CHAPTER 1";
    public int startLevel = 1;
    public int endLevel = 10;
}

public class ChapterLevelSelectUI : MonoBehaviour
{
    [Header("Danh sách các Chapter")]
    public List<ChapterData> chapters = new List<ChapterData>
    {
        new ChapterData { chapterName = "CHAPTER 1", startLevel = 1, endLevel = 10 },
        new ChapterData { chapterName = "CHAPTER 2", startLevel = 11, endLevel = 20 },
        new ChapterData { chapterName = "CHAPTER 3", startLevel = 21, endLevel = 30 }
    };

    [Header("Tham chiếu cột Chapter bên trái")]
    public Transform chapterContentRoot;   
    public Button chapterButtonPrefab;     
    public Color selectedChapterColor = new Color(1f, 0.85f, 0.2f, 1f); 
    public Color normalChapterColor = Color.white;

    [Header("3 Prefab trạng thái màn chơi")]
    public Button completedLevelPrefab; 
    public Button currentLevelPrefab;   
    public Button lockedLevelPrefab;    

    [Header("Tham chiếu lưới Level bên phải")]
    public Transform levelGridRoot;

    [Header("Sự kiện khi bấm vào một màn chơi (truyền số thứ tự Level)")]
    public UnityEvent<int> onLevelSelected;

    private readonly List<Button> spawnedChapterButtons = new List<Button>();
    private int currentChapterIndex = 0;

    private void OnEnable()
    {
        BuildChapterList();
        if (chapters.Count > 0)
        {
            SelectChapter(Mathf.Clamp(currentChapterIndex, 0, chapters.Count - 1));
        }
    }

    public void BuildChapterList()
    {
        if (chapterContentRoot == null || chapterButtonPrefab == null) return;

        for (int i = chapterContentRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(chapterContentRoot.GetChild(i).gameObject);
        }
        spawnedChapterButtons.Clear();

        for (int i = 0; i < chapters.Count; i++)
        {
            int chapterIdx = i;
            ChapterData chap = chapters[i];

            Button btn = Instantiate(chapterButtonPrefab, chapterContentRoot);
            TMP_Text label = btn.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = chap.chapterName;

            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => SelectChapter(chapterIdx));

            spawnedChapterButtons.Add(btn);
        }
    }

    public void SelectChapter(int chapterIndex)
    {
        if (chapterIndex < 0 || chapterIndex >= chapters.Count) return;
        currentChapterIndex = chapterIndex;

        for (int i = 0; i < spawnedChapterButtons.Count; i++)
        {
            Image bg = spawnedChapterButtons[i].GetComponent<Image>();
            if (bg != null)
            {
                bg.color = (i == chapterIndex) ? selectedChapterColor : normalChapterColor;
            }
        }

        if (levelGridRoot == null) return;

        for (int i = levelGridRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(levelGridRoot.GetChild(i).gameObject);
        }

        int highestUnlockedLevel = GetHighestUnlockedLevel();
        ChapterData selected = chapters[chapterIndex];

        for (int lvl = selected.startLevel; lvl <= selected.endLevel; lvl++)
        {
            int levelNumber = lvl;
            bool isCompleted = levelNumber < highestUnlockedLevel;
            bool isCurrent = levelNumber == highestUnlockedLevel;

            Button prefabToUse = isCompleted ? completedLevelPrefab
                               : isCurrent ? currentLevelPrefab
                                             : lockedLevelPrefab;

            if (prefabToUse == null) continue;

            Button lvlBtn = Instantiate(prefabToUse, levelGridRoot);

            TMP_Text lvlText = lvlBtn.GetComponentInChildren<TMP_Text>();
            if (lvlText != null)
            {
                lvlText.text = $"LEVEL {levelNumber:00}";
            }

            lvlBtn.interactable = isCompleted || isCurrent;
            lvlBtn.onClick.RemoveAllListeners();
            if (lvlBtn.interactable)
            {
                lvlBtn.onClick.AddListener(() => OnClickLevel(levelNumber));
            }
        }
    }

    private void OnClickLevel(int levelNumber)
    {
        onLevelSelected?.Invoke(levelNumber);
    }

    private int GetHighestUnlockedLevel()
    {
        if (GameManager.Instance != null)
            return GameManager.Instance.GetUnlockedLevel();

        return PlayerPrefs.GetInt("UnlockedLevel", 1);
    }
}