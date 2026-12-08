using UnityEngine;

public class IsometricCameraController : MonoBehaviour
{
    [Header("Orbit & Isometric Settings")]
    [Tooltip("Tâm xoay của bản đồ (mặc định là gốc tọa độ 0, 0, 0)")]
    public Vector3 pivotPoint = Vector3.zero;
    public float rotateSmoothTime = 0.15f;

    [Header("Input Keys (Không trùng Q/E nâng tầng)")]
    public KeyCode rotateLeftKey = KeyCode.Z;
    public KeyCode rotateRightKey = KeyCode.C;

    private Vector3 initialOffset;
    private float initialPitch;
    private float initialYaw;

    private int rotationStep = 0;
    private float currentAngleOffset = 0f;
    private float angleVelocity = 0f;

    void Start()
    {
        initialOffset = transform.position - pivotPoint;
        Vector3 euler = transform.eulerAngles;
        initialPitch = euler.x;
        initialYaw = euler.y;
    }

    void Update()
    {
        if (CanRotate())
        {
            if (Input.GetKeyDown(rotateLeftKey) || Input.GetKeyDown(KeyCode.LeftArrow))
            {
                RotateLeft();
            }
            else if (Input.GetKeyDown(rotateRightKey) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                RotateRight();
            }
        }

        float targetAngleOffset = rotationStep * 90f;
        currentAngleOffset = Mathf.SmoothDamp(currentAngleOffset, targetAngleOffset, ref angleVelocity, rotateSmoothTime);

        Quaternion orbitRot = Quaternion.Euler(0f, currentAngleOffset, 0f);
        transform.position = pivotPoint + (orbitRot * initialOffset);
        transform.rotation = Quaternion.Euler(initialPitch, initialYaw + currentAngleOffset, 0f);
    }

    private bool CanRotate()
    {
        if (GameManager.Instance == null) return true;
        if (GameManager.Instance.isPaused) return false;

        if (GameManager.Instance.mainMenuPanel != null && GameManager.Instance.mainMenuPanel.activeInHierarchy)
            return false;
        if (GameManager.Instance.levelSelectPanel != null && GameManager.Instance.levelSelectPanel.activeInHierarchy)
            return false;

        bool isPlaying = GameManager.Instance.inGameUIPanel != null && GameManager.Instance.inGameUIPanel.activeInHierarchy;
        bool isEditing = GameManager.Instance.levelEditorUI != null && GameManager.Instance.levelEditorUI.gameObject.activeInHierarchy;

        return isPlaying || isEditing;
    }

    public void RotateRight()
    {
        rotationStep++;
    }

    public void RotateLeft()
    {
        rotationStep--;
    }

    public void ResetView()
    {
        rotationStep = 0;
        currentAngleOffset = 0f;
        angleVelocity = 0f;
        transform.position = pivotPoint + initialOffset;
        transform.rotation = Quaternion.Euler(initialPitch, initialYaw, 0f);
    }
}