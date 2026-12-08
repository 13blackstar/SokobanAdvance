using System.Collections;
using UnityEngine;
using DG.Tweening;

public class SlimeAnimator : MonoBehaviour
{
    [Header("References")]
    public Transform visualPivot; 
    public Transform eyesPivot;   

    [Header("Idle Settings")]
    public float breatheDuration = 0.9f;
    public float breatheSquash = 0.08f;

    [Header("Movement Settings")]
    public float hopHeight = 0.28f;
    public float stretchAmount = 0.25f;
    public float landSquashAmount = 0.25f;

    private Coroutine idleRoutine;
    private Tween activeActionTween;
    private bool isBusy = false;

    void Start()
    {
        StartIdle();
    }


    public void StartIdle()
    {
        isBusy = false;
        if (idleRoutine != null) StopCoroutine(idleRoutine);
        idleRoutine = StartCoroutine(IdleBehaviorLoop());
    }

    private IEnumerator IdleBehaviorLoop()
    {
        visualPivot.DOKill();
        visualPivot.DOLocalMove(new Vector3(0f, -0.5f, 0f), 0.15f).SetEase(Ease.OutQuad);
        visualPivot.localScale = Vector3.one;
        visualPivot.localRotation = Quaternion.identity;

        visualPivot.DOScale(new Vector3(1f + breatheSquash, 1f - breatheSquash, 1f + breatheSquash), breatheDuration)
                   .SetEase(Ease.InOutSine)
                   .SetLoops(-1, LoopType.Yoyo);

        while (true)
        {
            yield return new WaitForSeconds(Random.Range(2.5f, 4.5f));
            if (isBusy) continue;

            int randomAction = Random.Range(0, 3);
            if (randomAction == 0 && eyesPivot != null)
            {
                float randomYaw = Random.Range(-35f, 35f);
                eyesPivot.DOLocalRotate(new Vector3(0f, randomYaw, 0f), 0.25f).SetEase(Ease.OutQuad);
            }
            else if (randomAction == 1 && eyesPivot != null)
            {
                eyesPivot.DOScaleY(0.1f, 0.08f).SetLoops(2, LoopType.Yoyo);
            }
            else
            {
                visualPivot.DOPunchScale(new Vector3(0.12f, -0.15f, 0.12f), 0.45f, 6, 0.7f);
            }
        }
    }


    public void PlayMoveHop(Vector3 direction, float duration)
    {
        PrepareAction(direction);

        Vector3 baseLocalPos = new Vector3(0f, -0.5f, 0f);
        Sequence seq = DOTween.Sequence();

        seq.Append(visualPivot.DOScale(new Vector3(1f - stretchAmount * 0.6f, 1f + stretchAmount, 1f - stretchAmount * 0.6f), duration * 0.45f).SetEase(Ease.OutQuad));
        seq.Join(visualPivot.DOLocalJump(baseLocalPos, hopHeight, 1, duration * 0.85f).SetEase(Ease.OutQuad));

        Vector3 tiltAxis = Vector3.Cross(Vector3.up, direction);
        seq.Join(visualPivot.DOLocalRotate(tiltAxis * 12f, duration * 0.45f).SetEase(Ease.OutQuad));

        seq.Append(visualPivot.DOScale(new Vector3(1f + landSquashAmount, 1f - landSquashAmount, 1f + landSquashAmount), duration * 0.35f).SetEase(Ease.OutQuad));
        seq.Join(visualPivot.DOLocalRotate(Vector3.zero, duration * 0.35f).SetEase(Ease.OutQuad));

        seq.Append(visualPivot.DOScale(Vector3.one, 0.22f).SetEase(Ease.OutElastic));
        seq.OnComplete(StartIdle);

        activeActionTween = seq;
    }

    public void PlayPushSquash(Vector3 direction, float duration)
    {
        PrepareAction(direction, true);

        Vector3 pushOffset = new Vector3(0f, -0.5f, 0f) + direction * 0.08f;
        Vector3 squashScale = new Vector3(
            1f + Mathf.Abs(direction.z) * 0.16f - Mathf.Abs(direction.x) * 0.18f,
            0.86f,
            1f + Mathf.Abs(direction.x) * 0.16f - Mathf.Abs(direction.z) * 0.18f
        );

        Sequence seq = DOTween.Sequence();
        seq.Append(visualPivot.DOLocalMove(pushOffset, duration * 0.35f).SetEase(Ease.OutQuad));
        seq.Join(visualPivot.DOScale(squashScale, duration * 0.35f).SetEase(Ease.OutQuad));

        activeActionTween = seq;
    }

    public void PlayBumpWall(Vector3 direction)
    {
        if (isBusy) return;
        PrepareAction(direction);

        Sequence seq = DOTween.Sequence();
        seq.Append(visualPivot.DOPunchPosition(direction * 0.15f, 0.25f, 8, 0.6f));
        seq.Join(visualPivot.DOPunchScale(new Vector3(0.2f, -0.2f, 0.2f), 0.3f, 8, 0.7f));
        seq.OnComplete(StartIdle);

        activeActionTween = seq;
    }

    private void PrepareAction(Vector3 direction, bool keepOffset = false)
    {
        isBusy = true;
        if (idleRoutine != null) StopCoroutine(idleRoutine);
        activeActionTween?.Kill();
        visualPivot.DOKill();

        if (!keepOffset)
        {
            visualPivot.localPosition = new Vector3(0f, -0.5f, 0f);
        }

        if (eyesPivot != null && direction != Vector3.zero)
        {
            eyesPivot.DOKill();
            eyesPivot.localScale = Vector3.one;
            eyesPivot.DOLocalRotateQuaternion(Quaternion.LookRotation(direction), 0.1f);
        }
    }
}