using UnityEngine;
using DG.Tweening;
using FMODUnity;

public class BoxController : MonoBehaviour
{
    public enum PushOutcome
    {
        Blocked,
        SmoothPush,
        SpecialMove
    }

    [Header("Grid & Push Settings")]
    public float pivotOffset = 0.5f;
    public float pushDuration = 0.2f;
    public float fallDuration = 0.35f;
    public float maxDropHeight = 5f;
    public float slopeAngle = 45f;

    [Header("Ice Slide Settings")]
    public float iceSlideStepDuration = 0.1f;

    [Header("Color Settings")]
    public Color normalColor = Color.white;
    public Color onTargetColor = Color.green;

    [Header("SFX Settings")]
    public EventReference sfxPush;
    public EventReference sfxTarget;
    public EventReference sfxJumpPad;

    private Renderer boxRenderer;
    private bool isAirborne = false;
    private bool isExternallyDriven = false;
    private bool isOnSlope = false;
    private Vector3 currentSlopeUpDir = Vector3.zero;
    private float currentSlopeLowSurfaceY = 0f;

    public bool IsOnSlope => isOnSlope;
    public Vector3 SlopeUpDir => currentSlopeUpDir;
    public float SlopeLowSurfaceY => currentSlopeLowSurfaceY;
    public float SlopeHighSurfaceY => currentSlopeLowSurfaceY + 1f;
    public float GetBottomSurfaceY() => transform.position.y - pivotOffset;
    public float GetTopSurfaceY() => transform.position.y - pivotOffset + 1f;

    void Start()
    {
        boxRenderer = GetComponentInChildren<Renderer>();
        if (boxRenderer != null)
        {
            boxRenderer.material.SetColor("_BaseColor", normalColor);
        }

        if (RaycastSupportSurface(transform.position + Vector3.up * 0.8f, 2f, -999f, out RaycastHit hit, out _))
        {
            if (IsSlope(hit.collider))
            {
                isOnSlope = true;
                currentSlopeUpDir = GetCardinalForward(GetSlopeTransform(hit.collider));
                currentSlopeLowSurfaceY = hit.collider.bounds.max.y - 1f;
                transform.rotation = GetSlopeRotation(currentSlopeUpDir);
            }
        }
    }

    public PushOutcome TryStartPush(Vector3 direction, out Vector3 boxStartPos, out Vector3 boxTargetPos)
    {
        boxStartPos = new Vector3(
            Mathf.Round(transform.position.x),
            transform.position.y,
            Mathf.Round(transform.position.z)
        );
        boxTargetPos = boxStartPos + direction;

        if (isAirborne || isExternallyDriven)
            return PushOutcome.Blocked;

        if (HasBoxStackedOnTop())
            return PushOutcome.Blocked;

        float exitSurfaceY = boxStartPos.y - pivotOffset;
        bool isLateralOnSlope = false;
        Vector3 slopeUp = Vector3.zero;
        float slopeLowY = 0f;

        if (RaycastSupportSurface(boxStartPos + Vector3.up * 0.8f, 2f, exitSurfaceY - 0.1f, out RaycastHit groundHit, out float groundSurfaceY))
        {
            if (IsSlope(groundHit.collider))
            {
                slopeUp = GetCardinalForward(GetSlopeTransform(groundHit.collider));
                float slopeHighY = groundHit.collider.bounds.max.y;
                slopeLowY = slopeHighY - 1f;

                if (direction == slopeUp)
                {
                    exitSurfaceY = slopeHighY;
                }
                else if (direction == -slopeUp)
                {
                    exitSurfaceY = slopeLowY;
                }
                else
                {
                    exitSurfaceY = (slopeLowY + slopeHighY) * 0.5f;
                    isLateralOnSlope = true;
                }
            }
            else
            {
                exitSurfaceY = groundSurfaceY;
            }
        }

        Vector3 rayOrigin = new Vector3(boxTargetPos.x, exitSurfaceY + 1.15f, boxTargetPos.z);
        if (!RaycastSupportSurface(rayOrigin, maxDropHeight + 2f, exitSurfaceY - 0.1f, out RaycastHit floorHit, out float targetSurfaceY))
            return PushOutcome.Blocked;

        if (IsSlope(floorHit.collider))
        {
            Vector3 targetSlopeUp = GetCardinalForward(GetSlopeTransform(floorHit.collider));
            float targetSlopeHighY = floorHit.collider.bounds.max.y;
            float targetSlopeLowY = targetSlopeHighY - 1f;
            float targetSlopeMidY = (targetSlopeLowY + targetSlopeHighY) * 0.5f;
            float slopeRestingY = targetSlopeMidY + pivotOffset + 0.15f;
            Vector3 slopeTargetPos = new Vector3(boxTargetPos.x, slopeRestingY, boxTargetPos.z);
            Quaternion targetSlopeRot = GetSlopeRotation(targetSlopeUp);

            if (isLateralOnSlope && targetSlopeUp == slopeUp && Mathf.Abs(targetSlopeLowY - slopeLowY) <= 0.25f)
            {
                if (HasBlockingObstacleAt(slopeTargetPos, 0.35f, targetSlopeLowY))
                    return PushOutcome.Blocked;

                boxTargetPos = slopeTargetPos;
                SetSlopeState(true, targetSlopeUp, targetSlopeLowY);
                BeginSmoothPush(boxStartPos, targetSlopeRot);
                return PushOutcome.SmoothPush;
            }

            bool enterLow = !isLateralOnSlope && (direction == targetSlopeUp) && Mathf.Abs(exitSurfaceY - targetSlopeLowY) <= 0.25f;
            bool enterHigh = !isLateralOnSlope && (direction == -targetSlopeUp) && Mathf.Abs(exitSurfaceY - targetSlopeHighY) <= 0.25f;
            if (enterLow || enterHigh)
            {
                if (HasBlockingObstacleAt(slopeTargetPos, 0.35f, targetSlopeLowY))
                    return PushOutcome.Blocked;

                boxTargetPos = slopeTargetPos;
                SetSlopeState(true, targetSlopeUp, targetSlopeLowY);
                BeginSmoothPush(boxStartPos, targetSlopeRot);
                return PushOutcome.SmoothPush;
            }

            if (exitSurfaceY >= targetSlopeHighY - 0.15f && (exitSurfaceY - targetSlopeMidY) <= maxDropHeight)
            {
                if (HasBlockingObstacleInColumn(boxTargetPos.x, boxTargetPos.z, slopeRestingY, boxStartPos.y, targetSlopeLowY))
                    return PushOutcome.Blocked;

                SetSlopeState(true, targetSlopeUp, targetSlopeLowY);
                StartDropSequence(boxStartPos, slopeTargetPos, targetSlopeRot);
                return PushOutcome.SpecialMove;
            }

            return PushOutcome.Blocked;
        }

        float targetRestingY = targetSurfaceY + pivotOffset;

        if (targetSurfaceY > exitSurfaceY + 0.2f)
            return PushOutcome.Blocked;

        if (targetSurfaceY < exitSurfaceY - 0.2f)
        {
            if ((exitSurfaceY - targetSurfaceY) > maxDropHeight)
                return PushOutcome.Blocked;

            if (HasBlockingObstacleInColumn(boxTargetPos.x, boxTargetPos.z, targetRestingY, boxStartPos.y, targetSurfaceY))
                return PushOutcome.Blocked;

            SetSlopeState(false, Vector3.zero, 0f);
            Vector3 fallTarget = new Vector3(boxTargetPos.x, targetRestingY, boxTargetPos.z);
            StartDropSequence(boxStartPos, fallTarget, Quaternion.identity);
            return PushOutcome.SpecialMove;
        }

        Vector3 flatTargetPos = new Vector3(boxTargetPos.x, targetRestingY, boxTargetPos.z);
        if (HasBlockingObstacleAt(flatTargetPos, 0.35f, targetSurfaceY))
            return PushOutcome.Blocked;

        if (IsIceSurface(floorHit.collider))
        {
            StartBoxIceSlide(boxStartPos, flatTargetPos, targetSurfaceY, direction);
            return PushOutcome.SpecialMove;
        }

        if (floorHit.collider.CompareTag("JumpPad"))
        {
            Vector3 jumpXZ = flatTargetPos + (direction * 2f);
            if (!RaycastSupportSurface(jumpXZ + Vector3.up * 2f, maxDropHeight + 2f, 999f, out RaycastHit landHit, out float landSurfaceY))
                return PushOutcome.Blocked;

            Vector3 jumpLandingPos = new Vector3(jumpXZ.x, landSurfaceY + pivotOffset, jumpXZ.z);
            if (HasBlockingObstacleAt(jumpLandingPos, 0.35f, landSurfaceY))
                return PushOutcome.Blocked;

            transform.DOKill();
            transform.position = boxStartPos;
            isAirborne = true;
            SetSlopeState(false, Vector3.zero, 0f);

            if (!sfxJumpPad.IsNull) RuntimeManager.PlayOneShot(sfxJumpPad, transform.position);
            if (!sfxPush.IsNull) RuntimeManager.PlayOneShot(sfxPush, transform.position);

            Sequence jumpSeq = DOTween.Sequence();
            jumpSeq.Append(transform.DOMove(flatTargetPos, pushDuration * 0.5f).SetEase(Ease.Linear));
            jumpSeq.Join(transform.DORotateQuaternion(Quaternion.identity, pushDuration * 0.5f));
            jumpSeq.Append(transform.DOJump(jumpLandingPos, 1.5f, 1, 0.4f));
            jumpSeq.OnComplete(() =>
            {
                transform.position = jumpLandingPos;
                transform.rotation = Quaternion.identity;

                if (IsIceSurface(landHit.collider))
                {
                    ContinueBoxSlideAfterLanding(jumpLandingPos, landSurfaceY, direction);
                }
                else
                {
                    isAirborne = false;
                }
            });

            return PushOutcome.SpecialMove;
        }

        SetSlopeState(false, Vector3.zero, 0f);
        boxTargetPos = flatTargetPos;
        BeginSmoothPush(boxStartPos, Quaternion.identity);
        return PushOutcome.SmoothPush;
    }
    private bool IsIceSurface(Collider col)
    {
        if (col == null || IsSlope(col) || col.CompareTag("JumpPad")) return false;
        if (col.CompareTag("Ice")) return true;
        Transform p = col.transform.parent;
        while (p != null)
        {
            if (p.CompareTag("Ice")) return true;
            p = p.parent;
        }
        return false;
    }

    private void StartBoxIceSlide(Vector3 startPos, Vector3 firstIcePos, float surfaceY, Vector3 dir)
    {
        transform.DOKill();
        transform.position = startPos;
        isAirborne = true;
        SetSlopeState(false, Vector3.zero, 0f);

        if (!sfxPush.IsNull) RuntimeManager.PlayOneShot(sfxPush, transform.position);

        Sequence seq = DOTween.Sequence();
        seq.Append(transform.DOMove(firstIcePos, pushDuration).SetEase(Ease.Linear));
        seq.Join(transform.DORotateQuaternion(Quaternion.identity, pushDuration));

        AppendSlideStepsToSequence(seq, firstIcePos, surfaceY, dir);
    }

    private void ContinueBoxSlideAfterLanding(Vector3 currentPos, float surfaceY, Vector3 dir)
    {
        Sequence seq = DOTween.Sequence();
        AppendSlideStepsToSequence(seq, currentPos, surfaceY, dir);
    }

    private void AppendSlideStepsToSequence(Sequence seq, Vector3 currentPos, float surfaceY, Vector3 dir)
    {
        Vector3 simPos = currentPos;
        int safetyGuard = 0;

        while (safetyGuard++ < 50)
        {
            Vector3 nextXZ = simPos + dir;
            Vector3 rayOrigin = new Vector3(nextXZ.x, surfaceY + 0.8f, nextXZ.z);

            if (!RaycastSupportSurface(rayOrigin, 1.5f, surfaceY - 0.1f, out RaycastHit nextHit, out float nextSurfaceY))
                break;

            if (IsSlope(nextHit.collider) || Mathf.Abs(nextSurfaceY - surfaceY) > 0.2f)
                break;

            Vector3 nextPos = new Vector3(nextXZ.x, surfaceY + pivotOffset, nextXZ.z);

            if (HasBlockingObstacleAt(nextPos, 0.35f, surfaceY))
                break;

            if (nextHit.collider.CompareTag("JumpPad"))
            {
                Vector3 jumpXZ = nextPos + (dir * 2f);
                if (!RaycastSupportSurface(jumpXZ + Vector3.up * 2f, maxDropHeight + 2f, 999f, out RaycastHit landHit, out float landSurfaceY))
                    break;

                Vector3 jumpLandingPos = new Vector3(jumpXZ.x, landSurfaceY + pivotOffset, jumpXZ.z);
                if (HasBlockingObstacleAt(jumpLandingPos, 0.35f, landSurfaceY))
                    break;

                seq.Append(transform.DOMove(nextPos, iceSlideStepDuration).SetEase(Ease.Linear));
                seq.AppendCallback(() =>
                {
                    if (!sfxJumpPad.IsNull) RuntimeManager.PlayOneShot(sfxJumpPad, transform.position);
                });
                seq.Append(transform.DOJump(jumpLandingPos, 1.5f, 1, 0.4f));
                seq.OnComplete(() =>
                {
                    transform.position = jumpLandingPos;
                    transform.rotation = Quaternion.identity;
                    if (IsIceSurface(landHit.collider))
                        ContinueBoxSlideAfterLanding(jumpLandingPos, landSurfaceY, dir);
                    else
                        isAirborne = false;
                });
                return;
            }

            seq.Append(transform.DOMove(nextPos, iceSlideStepDuration).SetEase(Ease.Linear));
            simPos = nextPos;

            if (!IsIceSurface(nextHit.collider))
                break;
        }

        Vector3 finalPos = simPos;
        seq.OnComplete(() =>
        {
            transform.position = finalPos;
            transform.rotation = Quaternion.identity;
            isAirborne = false;
        });
    }
    private void SetSlopeState(bool onSlope, Vector3 slopeUp, float slopeLowY)
    {
        isOnSlope = onSlope;
        currentSlopeUpDir = slopeUp;
        currentSlopeLowSurfaceY = slopeLowY;
    }

    private bool HasBoxStackedOnTop()
    {
        Vector3 checkCenter = transform.position + Vector3.up * 0.9f;
        Collider[] cols = Physics.OverlapBox(checkCenter, new Vector3(0.28f, 0.35f, 0.28f));
        foreach (Collider col in cols)
        {
            if (col.transform.IsChildOf(transform)) continue;
            BoxController otherBox = col.GetComponentInParent<BoxController>();
            if (otherBox != null && otherBox.transform.position.y > transform.position.y + 0.6f)
                return true;
        }
        return false;
    }

    private void StartDropSequence(Vector3 startPos, Vector3 landingPos, Quaternion landingRot)
    {
        Vector3 midAirPos = new Vector3(landingPos.x, startPos.y, landingPos.z);

        transform.DOKill();
        transform.position = startPos;
        isAirborne = true;

        if (!sfxPush.IsNull) RuntimeManager.PlayOneShot(sfxPush, transform.position);

        Sequence fallSeq = DOTween.Sequence();
        fallSeq.Append(transform.DOMove(midAirPos, pushDuration).SetEase(Ease.Linear));
        fallSeq.Join(transform.DORotateQuaternion(landingRot, pushDuration));
        fallSeq.Append(transform.DOMoveY(landingPos.y, fallDuration).SetEase(Ease.InQuad));
        fallSeq.OnComplete(() =>
        {
            transform.position = landingPos;
            transform.rotation = landingRot;
            isAirborne = false;
        });
    }

    private bool RaycastSupportSurface(Vector3 origin, float maxDist, float ignoreBoxBottomThreshold, out RaycastHit validHit, out float surfaceY)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, maxDist, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;

            BoxController hitBox = h.collider.GetComponentInParent<BoxController>();
            if (h.collider.isTrigger && hitBox == null) continue;
            if (h.collider.CompareTag("JumpPad"))
            {
                validHit = h;
                surfaceY = h.collider.bounds.min.y;
                return true;
            }

            if (hitBox != null)
            {
                if (hitBox.IsOnSlope) continue;
                if (hitBox.GetBottomSurfaceY() >= ignoreBoxBottomThreshold) continue;
                validHit = h;
                surfaceY = hitBox.GetTopSurfaceY();
                return true;
            }

            validHit = h;
            surfaceY = h.point.y;
            return true;
        }

        validHit = default;
        surfaceY = 0f;
        return false;
    }

    private bool IsSlope(Collider col)
    {
        if (col == null) return false;
        if (col.CompareTag("Slope")) return true;
        Transform p = col.transform.parent;
        while (p != null)
        {
            if (p.CompareTag("Slope")) return true;
            p = p.parent;
        }
        return false;
    }

    private Transform GetSlopeTransform(Collider col)
    {
        Transform t = col.transform;
        while (t != null)
        {
            if (t.CompareTag("Slope")) return t;
            t = t.parent;
        }
        return col.transform;
    }

    private void BeginSmoothPush(Vector3 startPos, Quaternion targetRot)
    {
        transform.DOKill();
        transform.position = startPos;
        isExternallyDriven = true;
        transform.DORotateQuaternion(targetRot, pushDuration).SetEase(Ease.OutQuad);
        if (!sfxPush.IsNull) RuntimeManager.PlayOneShot(sfxPush, transform.position);
    }

    private Quaternion GetSlopeRotation(Vector3 slopeUpDir)
    {
        Vector3 tiltAxis = Vector3.Cross(Vector3.up, slopeUpDir).normalized;
        return Quaternion.AngleAxis(-slopeAngle, tiltAxis);
    }

    private Vector3 GetCardinalForward(Transform t)
    {
        Vector3 fwd = t.forward;
        return Mathf.Abs(fwd.x) > Mathf.Abs(fwd.z)
            ? new Vector3(Mathf.Sign(fwd.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(fwd.z));
    }

    private bool HasBlockingObstacleAt(Vector3 center, float halfHeight, float supportSurfaceY)
    {
        Collider[] cols = Physics.OverlapBox(center, new Vector3(0.3f, halfHeight, 0.3f));
        foreach (Collider col in cols)
        {
            if (col.transform.IsChildOf(transform)) continue;

            BoxController otherBox = col.GetComponentInParent<BoxController>();
            if (otherBox != null)
            {
                if (!otherBox.IsOnSlope && otherBox.GetTopSurfaceY() <= supportSurfaceY + 0.08f) continue;
                return true;
            }

            if (col.CompareTag("Wall"))
            {
                if (col.bounds.max.y <= supportSurfaceY + 0.08f) continue;
                return true;
            }
        }
        return false;
    }

    private bool HasBlockingObstacleInColumn(float x, float z, float bottomRestingY, float topRestingY, float supportSurfaceY)
    {
        float midY = (bottomRestingY + topRestingY) * 0.5f;
        float halfH = Mathf.Max(0.35f, (topRestingY - bottomRestingY) * 0.5f + 0.2f);
        return HasBlockingObstacleAt(new Vector3(x, midY, z), halfH, supportSurfaceY);
    }

    public void UpdateSmoothPush(Vector3 from, Vector3 to, float t)
    {
        transform.position = Vector3.Lerp(from, to, t);
    }

    public void FinishSmoothPush(Vector3 finalPos)
    {
        transform.position = finalPos;
        isExternallyDriven = false;
    }

    private int targetCount = 0;
    public void SetOnTarget(bool isOnTarget)
    {
        if (isOnTarget)
        {
            targetCount++;
            if (!sfxTarget.IsNull) RuntimeManager.PlayOneShot(sfxTarget, transform.position);
        }
        else
        {
            targetCount = Mathf.Max(0, targetCount - 1);
        }

        if (boxRenderer != null)
        {
            boxRenderer.material.DOColor(targetCount > 0 ? onTargetColor : normalColor, "_BaseColor", 0.3f);
        }
    }
}