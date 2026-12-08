using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CustomLevelCardUI : MonoBehaviour
{
    [Header("UI Elements")]
    public TMP_Text levelNameText;
    public TMP_Text difficultyText;
    public Button selectCardButton;     
    public Button playButton;           
    public Image cardBackground;        
    public GameObject selectionHighlight;

    [Header("Selection Colors")]
    public Color normalBgColor = new Color(0.23f, 0.32f, 0.40f, 0.95f);
    public Color selectedBgColor = new Color(0.16f, 0.52f, 0.65f, 1f);

    private CustomLevelData boundData;

    public void Setup(
        CustomLevelData data,
        Action<CustomLevelData, CustomLevelCardUI> onSelect,
        Action<CustomLevelData> onPlay)
    {
        boundData = data;

        if (levelNameText != null)
            levelNameText.text = string.IsNullOrEmpty(data.levelName) ? "Màn chơi chưa đặt tên" : data.levelName;

        if (difficultyText != null)
        {
            if (!string.IsNullOrWhiteSpace(data.difficultyText))
            {
                difficultyText.text = data.difficultyText;
            }
        }

        if (selectCardButton == null)
            selectCardButton = GetComponent<Button>();

        if (selectCardButton != null)
        {
            selectCardButton.onClick.RemoveAllListeners();
            selectCardButton.onClick.AddListener(() => onSelect?.Invoke(boundData, this));
        }

        if (playButton != null)
        {
            playButton.onClick.RemoveAllListeners();
            playButton.onClick.AddListener(() => onPlay?.Invoke(boundData));
        }

        SetSelected(false);
    }

    public void SetSelected(bool isSelected)
    {
        if (cardBackground != null)
            cardBackground.color = isSelected ? selectedBgColor : normalBgColor;

        if (selectionHighlight != null)
            selectionHighlight.SetActive(isSelected);
    }
}