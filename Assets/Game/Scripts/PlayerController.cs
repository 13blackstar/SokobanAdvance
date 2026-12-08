using UnityEngine;
using FMODUnity;

public class PlayerController : MonoBehaviour
{
    [Header("Grid & Movement Settings")]
    public float pivotOffset = 0.5f;
    public float moveDuration = 0.2f;
    public float maxJumpDownHeight = 5f;
    public float jumpDownArcHeight = 0.35f;
    public float slopeAngle = 45f;
    public float tiltSmoothSpeed = 18f;

    [Header("Ice Slide Settings")]
    public float iceSlideDuration = 0.1f;

    private bool isSlidingOnIce = false;

    [Header("Visual & Animation")]
    public SlimeAnimator slimeAnimator;

    [Header("SFX Settings")]
    public EventReference sfxMove;

    public StudioEventEmitter moveEmitter;

    private bool isMoving = false;
    private bool isJumpingDown = false;
    private float moveProgress = 0f;
    private Vector3 startPos;
    private Vector3 targetPos;
    private Vector3 currentDir;
    private Quaternion targetTiltRotation = Quaternion.identity;

    private BoxController activeBox;
    private Vector3 boxStartPos;
    private Vector3 boxTargetPos;
    private bool wasPushingLastTile = false;

    void Start()
    {
        if (RaycastSupportSurface(transform.position + Vector3.up * 0.8f, 2f, -999f, out RaycastHit hit, out _))
        {
            if (IsSlope(hit.collider))
            {
                Vector3 slopeUp = GetCardinalForward(GetSlopeTransform(hit.collider));
                targetTiltRotation = GetSlopeRotation(slopeUp);
                transform.rotation = targetTiltRotation;
            }
        }
    }

    void Update()
    {
        transform.rotation = Quaternion.Slerp(transform.rotation, targetTiltRotation, Time.deltaTime * tiltSmoothSpeed);

        if (GameManager.Instance != null && GameManager.Instance.isPaused) return;

        if (!isMoving)
        {
            if (isSlidingOnIce)
            {
                TryContinueIceSlide();
                return;
            }

            Vector3 inputDir = GetHeldDirection();
            if (inputDir != Vector3.zero)
            {
                TryStartStep(inputDir, 0f);
            }
            return;
        }

        float activeDuration = isSlidingOnIce ? iceSlideDuration : moveDuration;
        moveProgress += Time.deltaTime / Mathf.Max(0.01f, activeDuration);

        if (moveProgress >= 1f)
        {
            float overflow = moveProgress - 1f;
            FinishCurrentStep();

            if (!isSlidingOnIce)
            {
                Vector3 heldDir = GetHeldDirection();
                if (heldDir != Vector3.zero)
                {
                    TryStartStep(heldDir, Mathf.Min(overflow, 0.5f));
                }
                else if (wasPushingLastTile)
                {
                    wasPushingLastTile = false;
                    slimeAnimator?.StartIdle();
                }
            }
        }
        else
        {
            ApplyStepInterpolation(moveProgress);
            if (activeBox != null)
            {
                activeBox.UpdateSmoothPush(boxStartPos, boxTargetPos, moveProgress);
            }
        }
    }

    private void ApplyStepInterpolation(float t)
    {
        if (isJumpingDown)
        {
            float x = Mathf.Lerp(startPos.x, targetPos.x, t);
            float z = Mathf.Lerp(startPos.z, targetPos.z, t);
            float y = Mathf.Lerp(startPos.y, targetPos.y, t) + Mathf.Sin(t * Mathf.PI) * jumpDownArcHeight;
            transform.position = new Vector3(x, y, z);
        }
        else
        {
            transform.position = Vector3.Lerp(startPos, targetPos, t);
        }
    }

    Vector3 GetHeldDirection()
    {
        Vector3 rawDir = Vector3.zero;
        if (Input.GetKey(KeyCode.W)) rawDir = Vector3.forward;
        else if (Input.GetKey(KeyCode.S)) rawDir = Vector3.back;
        else if (Input.GetKey(KeyCode.A)) rawDir = Vector3.left;
        else if (Input.GetKey(KeyCode.D)) rawDir = Vector3.right;

        if (rawDir == Vector3.zero) return Vector3.zero;

        float camYaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : -45f;
        int step = Mathf.RoundToInt((camYaw + 45f) / 90f);
        Vector3 rotatedDir = Quaternion.Euler(0f, step * 90f, 0f) * rawDir;

        return new Vector3(
            Mathf.Round(rotatedDir.x),
            0f,
            Mathf.Round(rotatedDir.z)
        );
    }

    void TryStartStep(Vector3 direction, float initialProgress)
    {
        Vector3 gridPos = new Vector3(
            Mathf.Round(transform.position.x),
            transform.position.y,
            Mathf.Round(transform.position.z)
        );
        Vector3 nextGridXZ = gridPos + direction;

        float exitSurfaceY = gridPos.y - pivotOffset;
        bool isLateralOnSlope = false;
        Vector3 currentSlopeUp = Vector3.zero;
        float currentSlopeLowY = 0f;

        if (RaycastSupportSurface(gridPos + Vector3.up * 0.8f, 2f, exitSurfaceY - 0.1f, out RaycastHit groundHit, out float groundSurfaceY))
        {
            if (IsSlope(groundHit.collider))
            {
                currentSlopeUp = GetCardinalForward(GetSlopeTransform(groundHit.collider));
                float currentSlopeHighY = groundHit.collider.bounds.max.y;
                currentSlopeLowY = currentSlopeHighY - 1f;

                if (direction == currentSlopeUp)
                {
                    exitSurfaceY = currentSlopeHighY;
                }
                else if (direction == -currentSlopeUp)
                {
                    exitSurfaceY = currentSlopeLowY;
                }
                else
                {
                    exitSurfaceY = (currentSlopeLowY + currentSlopeHighY) * 0.5f;
                    isLateralOnSlope = true;
                }
            }
            else
            {
                exitSurfaceY = groundSurfaceY;
            }
        }

        Vector3 rayOrigin = new Vector3(nextGridXZ.x, exitSurfaceY + 1.15f, nextGridXZ.z);
        if (!RaycastSupportSurface(rayOrigin, maxJumpDownHeight + 2f, exitSurfaceY - 0.1f, out RaycastHit floorHit, out float targetSurfaceY))
        {
            HandleBlocked(direction);
            return;
        }

        Vector3 resolvedTargetPos;
        Quaternion nextTilt = Quaternion.identity;
        bool willJumpDown = false;
        float checkSupportSurfaceY;

        if (IsSlope(floorHit.collider))
        {
            Vector3 targetSlopeUp = GetCardinalForward(GetSlopeTransform(floorHit.collider));
            float slopeHighSurfaceY = floorHit.collider.bounds.max.y;
            float slopeLowSurfaceY = slopeHighSurfaceY - 1f;
            float slopeMidSurfaceY = (slopeLowSurfaceY + slopeHighSurfaceY) * 0.5f;
            float slopeRestingY = slopeMidSurfaceY + pivotOffset + 0.12f;
            Quaternion targetSlopeRot = GetSlopeRotation(targetSlopeUp);
            checkSupportSurfaceY = slopeLowSurfaceY;

            if (isLateralOnSlope && targetSlopeUp == currentSlopeUp && Mathf.Abs(slopeLowSurfaceY - currentSlopeLowY) <= 0.25f)
            {
                resolvedTargetPos = new Vector3(nextGridXZ.x, slopeRestingY, nextGridXZ.z);
                nextTilt = targetSlopeRot;
                willJumpDown = false;
            }
            else if (!isLateralOnSlope &&
                    ((direction == targetSlopeUp && Mathf.Abs(exitSurfaceY - slopeLowSurfaceY) <= 0.25f) ||
                     (direction == -targetSlopeUp && Mathf.Abs(exitSurfaceY - slopeHighSurfaceY) <= 0.25f)))
            {
                resolvedTargetPos = new Vector3(nextGridXZ.x, slopeRestingY, nextGridXZ.z);
                nextTilt = targetSlopeRot;
                willJumpDown = false;
            }
            else if (exitSurfaceY >= slopeHighSurfaceY - 0.15f && (exitSurfaceY - slopeMidSurfaceY) <= maxJumpDownHeight)
            {
                if (HasDropObstacleInColumn(nextGridXZ.x, nextGridXZ.z, slopeRestingY, gridPos.y, slopeLowSurfaceY))
                {
                    HandleBlocked(direction);
                    return;
                }

                resolvedTargetPos = new Vector3(nextGridXZ.x, slopeRestingY, nextGridXZ.z);
                nextTilt = targetSlopeRot;
                willJumpDown = true;
            }
            else
            {
                HandleBlocked(direction);
                return;
            }
        }
        else
        {
            float targetRestingY = targetSurfaceY + pivotOffset;
            checkSupportSurfaceY = targetSurfaceY;

            if (targetSurfaceY > exitSurfaceY + 0.2f)
            {
                HandleBlocked(direction);
                return;
            }

            if (targetSurfaceY < exitSurfaceY - 0.2f)
            {
                float dropHeight = exitSurfaceY - targetSurfaceY;
                if (dropHeight > maxJumpDownHeight)
                {
                    HandleBlocked(direction);
                    return;
                }

                if (HasDropObstacleInColumn(nextGridXZ.x, nextGridXZ.z, targetRestingY, gridPos.y, targetSurfaceY))
                {
                    HandleBlocked(direction);
                    return;
                }

                willJumpDown = true;
            }

            resolvedTargetPos = new Vector3(nextGridXZ.x, targetRestingY, nextGridXZ.z);
            nextTilt = Quaternion.identity;
        }

        BoxController sameFloorBox = FindPushableBoxAtSameFloor(nextGridXZ, direction, exitSurfaceY, isLateralOnSlope, currentSlopeUp, currentSlopeLowY);
        if (sameFloorBox != null)
        {
            BoxController.PushOutcome outcome = sameFloorBox.TryStartPush(direction, out Vector3 bStart, out Vector3 bTarget);
            if (outcome == BoxController.PushOutcome.Blocked)
            {
                HandleBlocked(direction);
            }
            else if (outcome == BoxController.PushOutcome.SmoothPush)
            {
                activeBox = sameFloorBox;
                boxStartPos = bStart;
                boxTargetPos = bTarget;
                BeginStep(gridPos, resolvedTargetPos, direction, true, false, nextTilt, initialProgress);
            }
            else
            {
                activeBox = null;
                BeginStep(gridPos, resolvedTargetPos, direction, true, false, nextTilt, initialProgress);
            }
            return;
        }

        if (HasBlockingObstacleAt(resolvedTargetPos, 0.35f, checkSupportSurfaceY))
        {
            HandleBlocked(direction);
            return;
        }

        activeBox = null;
        BeginStep(gridPos, resolvedTargetPos, direction, false, willJumpDown, nextTilt, initialProgress);
    }

    private BoxController FindPushableBoxAtSameFloor(
        Vector3 xzPos,
        Vector3 direction,
        float exitSurfaceY,
        bool isLateralOnSlope,
        Vector3 currentSlopeUp,
        float currentSlopeLowY)
    {
        Vector3 checkCenter = new Vector3(xzPos.x, exitSurfaceY + 0.6f, xzPos.z);
        Collider[] hits = Physics.OverlapBox(checkCenter, new Vector3(0.32f, 0.55f, 0.32f));

        foreach (Collider col in hits)
        {
            if (col.transform.IsChildOf(transform)) continue;
            BoxController box = col.GetComponentInParent<BoxController>();
            if (box == null) continue;

            if (box.IsOnSlope)
            {
                if (isLateralOnSlope && box.SlopeUpDir == currentSlopeUp && Mathf.Abs(box.SlopeLowSurfaceY - currentSlopeLowY) <= 0.25f)
                    return box;
                if (!isLateralOnSlope && direction == box.SlopeUpDir && Mathf.Abs(exitSurfaceY - box.SlopeLowSurfaceY) <= 0.25f)
                    return box;
                if (!isLateralOnSlope && direction == -box.SlopeUpDir && Mathf.Abs(exitSurfaceY - box.SlopeHighSurfaceY) <= 0.25f)
                    return box;
            }
            else
            {
                if (Mathf.Abs(box.GetBottomSurfaceY() - exitSurfaceY) <= 0.25f)
                    return box;
            }
        }

        return null;
    }

    private bool HasBlockingObstacleAt(Vector3 center, float halfHeight, float supportSurfaceY)
    {
        Collider[] hits = Physics.OverlapBox(center, new Vector3(0.32f, halfHeight, 0.32f));
        foreach (Collider col in hits)
        {
            if (col.transform.IsChildOf(transform)) continue;

            BoxController box = col.GetComponentInParent<BoxController>();
            if (box != null)
            {
                if (!box.IsOnSlope && box.GetTopSurfaceY() <= supportSurfaceY + 0.08f) continue;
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

    private bool HasDropObstacleInColumn(float x, float z, float bottomRestingY, float topRestingY, float supportSurfaceY)
    {
        float midY = (bottomRestingY + topRestingY) * 0.5f;
        float halfH = Mathf.Max(0.35f, (topRestingY - bottomRestingY) * 0.5f + 0.2f);
        return HasBlockingObstacleAt(new Vector3(x, midY, z), halfH, supportSurfaceY);
    }

    void BeginStep(Vector3 from, Vector3 to, Vector3 direction, bool isPushing, bool jumpDown, Quaternion nextTilt, float initialProgress)
    {
        Vector3 previousDir = currentDir;
        isMoving = true;
        isJumpingDown = jumpDown;
        moveProgress = initialProgress;
        startPos = from;
        targetPos = to;
        currentDir = direction;
        targetTiltRotation = nextTilt;

        ApplyStepInterpolation(moveProgress);
        if (activeBox != null)
        {
            activeBox.UpdateSmoothPush(boxStartPos, boxTargetPos, moveProgress);
        }

        if (moveEmitter != null)
        {
            moveEmitter.Play();
        }
        else if (!sfxMove.IsNull)
        {
            RuntimeManager.PlayOneShot(sfxMove, transform.position);
        }

        if (slimeAnimator != null)
        {
            if (isPushing)
            {
                if (!wasPushingLastTile || previousDir != direction)
                {
                    slimeAnimator.PlayPushSquash(direction, moveDuration);
                }
            }
            else
            {
                slimeAnimator.PlayMoveHop(direction, moveDuration);
            }
        }

        wasPushingLastTile = isPushing;
    }

    void FinishCurrentStep()
    {
        transform.position = targetPos;
        isMoving = false;
        isJumpingDown = false;
        moveProgress = 0f;

        if (activeBox != null)
        {
            activeBox.FinishSmoothPush(boxTargetPos);
            activeBox = null;
            isSlidingOnIce = false;
        }
        else
        {
            isSlidingOnIce = IsStandingOnIce();
        }

        Physics.SyncTransforms();
    }

    private bool IsStandingOnIce()
    {
        float bottomY = transform.position.y - pivotOffset;
        if (!RaycastSupportSurface(transform.position + Vector3.up * 0.8f, 2f, bottomY - 0.1f, out RaycastHit hit, out _))
            return false;

        if (hit.collider == null || IsSlope(hit.collider) || hit.collider.CompareTag("JumpPad"))
            return false;

        Transform t = hit.collider.transform;
        while (t != null)
        {
            if (t.CompareTag("Ice")) return true;
            t = t.parent;
        }
        return false;
    }

    private void TryContinueIceSlide()
    {
        Vector3 gridPos = new Vector3(
            Mathf.Round(transform.position.x),
            transform.position.y,
            Mathf.Round(transform.position.z)
        );
        Vector3 nextGridXZ = gridPos + currentDir;
        float exitSurfaceY = gridPos.y - pivotOffset;

        Vector3 rayOrigin = new Vector3(nextGridXZ.x, exitSurfaceY + 0.8f, nextGridXZ.z);
        if (!RaycastSupportSurface(rayOrigin, 1.5f, exitSurfaceY - 0.1f, out RaycastHit floorHit, out float targetSurfaceY) ||
            IsSlope(floorHit.collider) ||
            Mathf.Abs(targetSurfaceY - exitSurfaceY) > 0.2f)
        {
            isSlidingOnIce = false;
            slimeAnimator?.StartIdle();
            return;
        }

        Vector3 nextPos = new Vector3(nextGridXZ.x, targetSurfaceY + pivotOffset, nextGridXZ.z);

        BoxController boxAhead = FindPushableBoxAtSameFloor(nextGridXZ, currentDir, exitSurfaceY, false, Vector3.zero, 0f);
        if (boxAhead != null || HasBlockingObstacleAt(nextPos, 0.35f, targetSurfaceY))
        {
            isSlidingOnIce = false;
            slimeAnimator?.StartIdle();
            return;
        }

        isMoving = true;
        isJumpingDown = false;
        moveProgress = 0f;
        startPos = gridPos;
        targetPos = nextPos;
        targetTiltRotation = Quaternion.identity;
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

            if (hitBox != null)
            {
                if (hitBox.IsOnSlope) continue;
                if (hitBox.GetBottomSurfaceY() >= ignoreBoxBottomThreshold) continue;
                validHit = h;
                surfaceY = hitBox.GetTopSurfaceY();
                return true;
            }
            if (h.collider.CompareTag("JumpPad"))
            {
                validHit = h;
                surfaceY = h.collider.bounds.min.y;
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

    void HandleBlocked(Vector3 direction)
    {
        if (wasPushingLastTile)
        {
            wasPushingLastTile = false;
            slimeAnimator?.StartIdle();
        }
        else
        {
            slimeAnimator?.PlayBumpWall(direction);
        }
    }
}