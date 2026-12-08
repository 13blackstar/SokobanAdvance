using UnityEngine;
using DG.Tweening;

[RequireComponent(typeof(CanvasGroup))]
public class MonumentPanelEffect : MonoBehaviour
{
    public float slideDistance = 40f;
    public float duration = 0.45f;

    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Vector2 originalPos;
    private bool isInitialized = false;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        originalPos = rectTransform.anchoredPosition;
        isInitialized = true;
    }

    void OnEnable()
    {
        if (!isInitialized) return;

        rectTransform.DOKill();
        canvasGroup.DOKill();

        canvasGroup.alpha = 0f;
        rectTransform.anchoredPosition = originalPos - new Vector2(0f, slideDistance);

        canvasGroup.DOFade(1f, duration * 0.8f).SetUpdate(true);
        rectTransform.DOAnchorPos(originalPos, duration)
                     .SetEase(Ease.OutExpo)
                     .SetUpdate(true);
    }
}