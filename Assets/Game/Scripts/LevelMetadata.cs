using UnityEngine;

public class LevelMetadata : MonoBehaviour
{
    [Tooltip("Chỉ số Theme trong ThemeManager")]
    public int themeIndex = 0;

    [Header("Hướng dẫn cơ chế")]
    [TextArea(2, 4)]
    public string[] tutorialLines;
}