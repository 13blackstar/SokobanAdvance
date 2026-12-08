using UnityEngine;
using UnityEngine.EventSystems;
using DG.Tweening;

public class MonumentButtonEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform decorativeFrame; 
    public float duration = 0.3f;

    private Vector3 originalScale;

    void Awake()
    {
        originalScale = transform.localScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        transform.DOKill();
        transform.DOScale(originalScale * 1.05f, duration).SetEase(Ease.OutQuart).SetUpdate(true);

        if (decorativeFrame != null)
        {
            decorativeFrame.DOKill();
            decorativeFrame.DOLocalRotate(new Vector3(0, 0, 45f), duration).SetEase(Ease.OutQuart).SetUpdate(true);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        transform.DOKill();
        transform.DOScale(originalScale, duration).SetEase(Ease.OutQuart).SetUpdate(true);

        if (decorativeFrame != null)
        {
            decorativeFrame.DOKill();
            decorativeFrame.DOLocalRotate(Vector3.zero, duration).SetEase(Ease.OutQuart).SetUpdate(true);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        transform.DOScale(originalScale * 0.96f, 0.12f).SetEase(Ease.OutQuad).SetUpdate(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        transform.DOScale(originalScale * 1.05f, 0.2f).SetEase(Ease.OutQuart).SetUpdate(true);
    }

    void OnDisable()
    {
        transform.DOKill();
        transform.localScale = originalScale;
        if (decorativeFrame != null) decorativeFrame.localRotation = Quaternion.identity;
    }
}