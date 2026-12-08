using UnityEngine;

public enum FloorKind
{
    GroundedPillar, // Nền cắm thẳng xuống đất (chỉnh độ cao Y tự do)
    FloatingIsland  // Nền đảo bay lơ lửng có khối đáy
}

[ExecuteAlways]
public class SmartFloorBlock : MonoBehaviour
{
    public FloorKind floorKind = FloorKind.GroundedPillar;

    [Header("Cấu hình Nền cắm đất (Pillar)")]
    public Transform dirtLayer;             // Kéo DirtLayer vào đây (lớp đất nằm dưới TopCap)
    public Transform pillarPivot;           // Kéo PillarPivot vào đây (lớp đá kéo dài xuống đáy)
    public Transform seamPivot;
    public float worldBottomY = -12f;       // Cao độ đáy vực mà mọi trụ đá đều cắm tới

    [Header("Tỉ lệ tầng Đất & Đá")]
    public float baseDirtThickness = 0.75f; // Độ dày trung bình của lớp đất
    public float dirtVariation = 0.25f;     // Độ nhấp nhô ranh giới đất - đá giữa các ô
    public float dirtWidth = 0.97f;         // Hơi thụt vào so với TopCap (1.0) tạo gờ bóng đổ
    public float pillarWidth = 0.95f;       // Thụt nhẹ thêm một bậc cho tầng đá bên dưới

    [Header("Cấu hình Đảo bay (Floating)")]
    public Transform islandBase;            // Kéo IslandBase vào đây (đặt tại Local Y = 0.1)
    public Transform[] floatingPebbles;     // 1-2 viên đá nhỏ lơ lửng dưới đáy
    public float edgeDepthScale = 0.85f;
    public float coreDepthScale = 1.65f;

    private Vector3[] pebblesStartLocalPos;
    private Vector3 lastWorldPos = new Vector3(float.NaN, float.NaN, float.NaN);
    private int currentNeighbors = 0;
    private float phaseSeed;

    void OnEnable()
    {
        UpdatePhaseSeed();

        if (floatingPebbles != null && floatingPebbles.Length > 0)
        {
            pebblesStartLocalPos = new Vector3[floatingPebbles.Length];
            for (int i = 0; i < floatingPebbles.Length; i++)
            {
                if (floatingPebbles[i] != null)
                    pebblesStartLocalPos[i] = floatingPebbles[i].localPosition;
            }
        }

        RefreshGeometry(currentNeighbors);
    }

    void Update()
    {
        // Cập nhật hình khối ngay khi vị trí X, Y, Z thay đổi trong Editor hoặc Level Editor
        if (transform.position != lastWorldPos)
        {
            lastWorldPos = transform.position;
            UpdatePhaseSeed();
            RefreshGeometry(currentNeighbors);
        }

        // Nhấp nhô nhẹ cho các viên đá vụn dưới đáy đảo bay khi chạy game
        if (Application.isPlaying && floorKind == FloorKind.FloatingIsland && floatingPebbles != null)
        {
            for (int i = 0; i < floatingPebbles.Length; i++)
            {
                Transform pebble = floatingPebbles[i];
                if (pebble == null || pebblesStartLocalPos == null || i >= pebblesStartLocalPos.Length) continue;

                float bob = Mathf.Sin(Time.time * 1.7f + phaseSeed + i * 1.4f) * 0.06f;
                pebble.localPosition = pebblesStartLocalPos[i] + new Vector3(0f, bob, 0f);
            }
        }
    }

    private void UpdatePhaseSeed()
    {
        phaseSeed = Mathf.Abs(transform.position.x * 1.37f + transform.position.z * 2.19f);
    }

    public void RefreshGeometry(int neighborCount)
    {
        currentNeighbors = Mathf.Clamp(neighborCount, 0, 4);

        if (floorKind == FloorKind.GroundedPillar)
        {
            UpdatePillarDepth();
        }
        else if (floorKind == FloorKind.FloatingIsland)
        {
            UpdateFloatingIslandShape();
        }
    }

    private void UpdatePillarDepth()
    {
        if (pillarPivot == null) return;

        float topStartLocalY = 0.1f; // Mặt dưới của TopCap

        if (dirtLayer != null)
        {
            // Tạo độ dày lớp đất biến thiên nhẹ theo tọa độ ô để đường phân tầng tự nhiên
            float wave = Mathf.Sin(phaseSeed * 1.6f) * dirtVariation;
            float actualDirtHeight = Mathf.Max(0.25f, baseDirtThickness + wave);

            dirtLayer.localPosition = new Vector3(0f, topStartLocalY - (actualDirtHeight * 0.5f), 0f);
            dirtLayer.localScale = new Vector3(dirtWidth, actualDirtHeight, dirtWidth);

            // Đặt điểm neo của tầng đá ngay sát mặt dưới của lớp đất
            float rockTopLocalY = topStartLocalY - actualDirtHeight;
            pillarPivot.localPosition = new Vector3(0f, rockTopLocalY, 0f);

            if (seamPivot != null)
            {
                seamPivot.localPosition = new Vector3(0f, rockTopLocalY, 0f);
                int rotStep = Mathf.RoundToInt(phaseSeed) % 4;
                seamPivot.localRotation = Quaternion.Euler(0f, rotStep * 90f, 0f);
            }

            float rockTopWorldY = transform.position.y + rockTopLocalY;
            float requiredRockDepth = Mathf.Max(0.3f, rockTopWorldY - worldBottomY);
            pillarPivot.localScale = new Vector3(pillarWidth, requiredRockDepth, pillarWidth);
        }
        else
        {
            pillarPivot.localPosition = new Vector3(0f, topStartLocalY, 0f);
            float topOfPillarWorldY = transform.position.y + topStartLocalY;
            float requiredDepth = Mathf.Max(0.5f, topOfPillarWorldY - worldBottomY);
            pillarPivot.localScale = new Vector3(pillarWidth, requiredDepth, pillarWidth);
        }
    }

    private void UpdateFloatingIslandShape()
    {
        if (islandBase == null) return;

        float t = currentNeighbors / 4f;
        float depthY = Mathf.Lerp(edgeDepthScale, coreDepthScale, t);
        float organicVariation = 1f + Mathf.Sin(phaseSeed) * 0.12f;

        islandBase.localScale = new Vector3(1f, depthY * organicVariation, 1f);

        int rotStep = Mathf.RoundToInt(phaseSeed) % 4;
        islandBase.localRotation = Quaternion.Euler(0f, rotStep * 90f, 0f);
    }
}