using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FMODUnity;

public class TutorialSlimeGuide : MonoBehaviour
{
    [Header("UI References")]
    public GameObject guidePanel;
    public RectTransform slimePortraitTransform;
    public TMP_Text dialogueText;

    [Header("Hiệu ứng chạy chữ & FMOD SFX")]
    public float charInterval = 0.035f;
    public int soundEveryNChars = 2;
    public EventReference sfxTextBlip;

    [Header("Hiệu ứng nhún ảnh Slime 2D")]
    public float bounceHeight = 10f;
    public float bounceSpeed = 8f;

    private string[] currentLines;
    private int currentLineIndex = 0;
    private Coroutine typingCoroutine;
    private bool isTyping = false;
    private Vector2 basePortraitPos;
    private bool hasCachedPos = false;

    void Awake()
    {
        if (slimePortraitTransform != null)
        {
            basePortraitPos = slimePortraitTransform.anchoredPosition;
            hasCachedPos = true;
        }
    }

    void Update()
    {
        if (guidePanel == null || !guidePanel.activeSelf) return;

        if (slimePortraitTransform != null && hasCachedPos)
        {
            if (isTyping)
            {
                float offsetY = Mathf.Abs(Mathf.Sin(Time.time * bounceSpeed)) * bounceHeight;
                slimePortraitTransform.anchoredPosition = basePortraitPos + new Vector2(0f, offsetY);
            }
            else
            {
                slimePortraitTransform.anchoredPosition = Vector2.Lerp(
                    slimePortraitTransform.anchoredPosition, basePortraitPos, Time.deltaTime * 12f);
            }
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            OnAdvanceDialogue();
        }
    }

    public void ShowTutorial(string[] lines)
    {
        if (lines == null || lines.Length == 0)
        {
            HideTutorial();
            return;
        }

        currentLines = lines;
        currentLineIndex = 0;

        if (guidePanel != null) guidePanel.SetActive(true);
        StartTypingLine(currentLines[0]);
    }

    public void HideTutorial()
    {
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        isTyping = false;

        if (slimePortraitTransform != null && hasCachedPos)
            slimePortraitTransform.anchoredPosition = basePortraitPos;

        if (guidePanel != null) guidePanel.SetActive(false);
    }

    public void OnAdvanceDialogue()
    {
        if (currentLines == null || currentLines.Length == 0) return;

        if (isTyping)
        {
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            dialogueText.text = currentLines[currentLineIndex];
            isTyping = false;
            return;
        }

        currentLineIndex++;
        if (currentLineIndex < currentLines.Length)
        {
            StartTypingLine(currentLines[currentLineIndex]);
        }
        else
        {
            HideTutorial();
        }
    }

    private void StartTypingLine(string line)
    {
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        typingCoroutine = StartCoroutine(TypeTextRoutine(line));
    }

    private IEnumerator TypeTextRoutine(string line)
    {
        isTyping = true;
        dialogueText.text = "";
        int visibleCharCount = 0;

        foreach (char c in line)
        {
            dialogueText.text += c;

            if (!char.IsWhiteSpace(c))
            {
                visibleCharCount++;
                if (visibleCharCount % Mathf.Max(1, soundEveryNChars) == 0 && !sfxTextBlip.IsNull)
                {
                    RuntimeManager.PlayOneShot(sfxTextBlip);
                }
            }

            yield return new WaitForSeconds(charInterval);
        }

        isTyping = false;
    }
}