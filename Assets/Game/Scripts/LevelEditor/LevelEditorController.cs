using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum EditorToolMode
{
    Build,  
    Move,   
    Delete  
}

[Serializable]
public class PlaceablePrefabEntry
{
    public string itemId;           
    public string displayName;      
    public GameObject prefab;       
    public bool isSingleInstance;   
    public float spawnYOffset = 0f; 
}

public class LevelEditorController : MonoBehaviour
{
    [Header("Danh sách Prefab người chơi được dùng")]
    public List<PlaceablePrefabEntry> catalog = new List<PlaceablePrefabEntry>();

    [Header("Tham chiếu hệ thống")]
    public Camera editorCamera;
    public Transform levelContainer;        
    public Material ghostValidMaterial;     
    public Material ghostInvalidMaterial;   
    public Transform gridCursorIndicator;   

    [Header("Giới hạn không gian xây dựng (Lưới 1x1)")]
    public int minGridXZ = -12;
    public int maxGridXZ = 12;
    public int minGridY = -2;
    public int maxGridY = 8;

    [Header("Điều khiển Camera trong Editor")]
    public float cameraPanSpeed = 12f;
    public float zoomSpeed = 3f;
    public float minOrthoSize = 4f;
    public float maxOrthoSize = 14f;

    public EditorToolMode currentMode = EditorToolMode.Build;
    public int currentGridY { get; private set; } = 0;
    public bool isPlayTesting { get; private set; } = false;

    private CustomLevelData workingData = new CustomLevelData();
    private Dictionary<string, PlaceablePrefabEntry> catalogLookup =
        new Dictionary<string, PlaceablePrefabEntry>(StringComparer.OrdinalIgnoreCase);

    private class SpawnedEntry
    {
        public PlacedObjectData data;
        public GameObject instance;
    }
    private Dictionary<Vector3Int, SpawnedEntry> floorMap = new Dictionary<Vector3Int, SpawnedEntry>();
    private Dictionary<Vector3Int, List<SpawnedEntry>> propMap = new Dictionary<Vector3Int, List<SpawnedEntry>>();

    private string selectedItemId;
    private GameObject ghostObject;
    private Renderer[] ghostRenderers;
    private Vector3Int hoveredGridPos;
    private bool hasValidHover;
    private SpawnedEntry selectedExistingEntry;
    private Vector3 lastMousePanPos;

    public event Action<int> OnElevationChanged;
    public event Action<string> OnStatusMessage;

    private bool isCatalogInitialized = false;

    private void EnsureCatalogInitialized()
    {
        if (isCatalogInitialized && catalogLookup.Count > 0) return;

        catalogLookup.Clear();
        if (catalog != null)
        {
            foreach (var entry in catalog)
            {
                if (entry == null || entry.prefab == null) continue;

                if (!string.IsNullOrWhiteSpace(entry.itemId))
                    catalogLookup[entry.itemId.Trim()] = entry;

                if (!string.IsNullOrWhiteSpace(entry.displayName))
                    catalogLookup[entry.displayName.Trim()] = entry;
            }
        }
        isCatalogInitialized = true;
    }

    void Awake()
    {
        if (editorCamera == null) editorCamera = Camera.main;
        EnsureCatalogInitialized();
        SelectDefaultFirstItem();
    }

    void OnEnable()
    {
        if (editorCamera == null) editorCamera = Camera.main;
        EnsureCatalogInitialized();
        if (string.IsNullOrEmpty(selectedItemId))
        {
            SelectDefaultFirstItem();
        }
    }
    void OnDisable()
    {
        if (ghostObject != null) ghostObject.SetActive(false);
        if (gridCursorIndicator != null) gridCursorIndicator.gameObject.SetActive(false);
    }

    private void SelectDefaultFirstItem()
    {
        if (catalog == null) return;
        foreach (var entry in catalog)
        {
            if (entry != null && entry.prefab != null)
            {
                string key = !string.IsNullOrWhiteSpace(entry.itemId) ? entry.itemId.Trim() : entry.displayName?.Trim();
                if (!string.IsNullOrEmpty(key))
                {
                    SelectCatalogItem(key);
                    break;
                }
            }
        }
    }

    void Update()
    {
        if (isPlayTesting) return;

        HandleCameraNavigation();
        HandleKeyboardShortcuts();
        UpdateGridHoverAndGhost();
        HandleMouseActions();
    }

    #region 1. Thao tác Chuột, Bàn phím & Lưới 1x1

    private void HandleCameraNavigation()
    {
        if (editorCamera == null) return;

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f && !IsPointerOverUI())
        {
            editorCamera.orthographicSize = Mathf.Clamp(
                editorCamera.orthographicSize - scroll * zoomSpeed,
                minOrthoSize,
                maxOrthoSize
            );
        }

        if (Input.GetKeyDown(KeyCode.F))
        {
            FocusCameraOnGridCenter();
        }

        if (Input.GetMouseButtonDown(2))
        {
            lastMousePanPos = Input.mousePosition;
        }
        else if (Input.GetMouseButton(2))
        {
            Vector3 delta = Input.mousePosition - lastMousePanPos;
            lastMousePanPos = Input.mousePosition;

            Vector3 right = editorCamera.transform.right;
            Vector3 forward = Vector3.ProjectOnPlane(editorCamera.transform.forward, Vector3.up).normalized;
            Vector3 move = (-right * delta.x - forward * delta.y) * (cameraPanSpeed * 0.002f * editorCamera.orthographicSize);
            editorCamera.transform.position += move;
        }
    }

    private void HandleKeyboardShortcuts()
    {
        if (Input.GetKeyDown(KeyCode.E)) ChangeElevation(1);
        if (Input.GetKeyDown(KeyCode.Q)) ChangeElevation(-1);
        if (Input.GetKeyDown(KeyCode.R)) RotateCurrentTarget();

        if (Input.GetKeyDown(KeyCode.Alpha1)) SetToolMode(EditorToolMode.Build);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SetToolMode(EditorToolMode.Move);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SetToolMode(EditorToolMode.Delete);
    }

    private void UpdateGridHoverAndGhost()
    {
        if (IsPointerOverUI() || editorCamera == null)
        {
            hasValidHover = false;
            if (ghostObject != null) ghostObject.SetActive(false);
            if (gridCursorIndicator != null) gridCursorIndicator.gameObject.SetActive(false);
            return;
        }

        Plane buildPlane = new Plane(Vector3.up, new Vector3(0f, currentGridY, 0f));
        Ray ray = editorCamera.ScreenPointToRay(Input.mousePosition);

        if (buildPlane.Raycast(ray, out float enterDist))
        {
            Vector3 hitPoint = ray.GetPoint(enterDist);
            int gx = Mathf.Clamp(Mathf.RoundToInt(hitPoint.x), minGridXZ, maxGridXZ);
            int gz = Mathf.Clamp(Mathf.RoundToInt(hitPoint.z), minGridXZ, maxGridXZ);

            hoveredGridPos = new Vector3Int(gx, currentGridY, gz);
            hasValidHover = true;

            if (gridCursorIndicator != null)
            {
                gridCursorIndicator.gameObject.SetActive(true);
                gridCursorIndicator.position = new Vector3(gx, currentGridY + 0.51f, gz);
            }

            UpdateGhostPreview();
        }
        else
        {
            hasValidHover = false;
            if (ghostObject != null) ghostObject.SetActive(false);
        }
    }

    private void UpdateGhostPreview()
    {
        if (ghostObject == null) return;

        bool showGhost = (currentMode == EditorToolMode.Build) ||
                         (currentMode == EditorToolMode.Move && selectedExistingEntry != null);

        ghostObject.SetActive(showGhost);
        if (!showGhost) return;

        string activeId = (currentMode == EditorToolMode.Move && selectedExistingEntry != null)
            ? selectedExistingEntry.data.itemId
            : selectedItemId;

        if (string.IsNullOrEmpty(activeId))
        {
            ghostObject.SetActive(false);
            return;
        }

        float yOffset = catalogLookup.TryGetValue(activeId, out var meta) ? meta.spawnYOffset : 0f;
        ghostObject.transform.position = new Vector3(hoveredGridPos.x, hoveredGridPos.y + yOffset, hoveredGridPos.z);

        SpawnedEntry ignoreEntry = (currentMode == EditorToolMode.Move) ? selectedExistingEntry : null;
        bool canPlaceHere = CanPlaceAt(activeId, hoveredGridPos, ignoreEntry);

        Material targetMat = canPlaceHere ? ghostValidMaterial : ghostInvalidMaterial;
        if (targetMat != null && ghostRenderers != null)
        {
            foreach (var r in ghostRenderers)
            {
                if (r != null) r.sharedMaterial = targetMat;
            }
        }
    }

    private void HandleMouseActions()
    {
        if (!hasValidHover) return;

        if (Input.GetMouseButtonDown(1))
        {
            RemoveObjectAt(hoveredGridPos);
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            switch (currentMode)
            {
                case EditorToolMode.Build:
                    PlaceNewObject(selectedItemId, hoveredGridPos, GetGhostRotationY());
                    break;
                case EditorToolMode.Move:
                    HandleMoveClick(hoveredGridPos);
                    break;
                case EditorToolMode.Delete:
                    RemoveObjectAt(hoveredGridPos);
                    break;
            }
        }
    }

    public void FocusCameraOnGridCenter()
    {
        if (editorCamera == null) return;
        editorCamera.orthographic = true;
        editorCamera.orthographicSize = 7f;
        editorCamera.transform.position = new Vector3(10f, 8f, -10f);
        editorCamera.transform.rotation = Quaternion.Euler(30f, -45f, 0f);
    }

    #endregion

    #region 2. Quy tắc 2 lớp Sàn / Vật thể & Thao tác Đặt, Di chuyển, Xóa

    private bool IsFloorItem(string itemId)
    {
        return string.Equals(itemId, "PillarFloor", StringComparison.OrdinalIgnoreCase)
            || string.Equals(itemId, "FloatingFloor", StringComparison.OrdinalIgnoreCase);
    }

    private bool CanPlaceAt(string itemId, Vector3Int gridPos, SpawnedEntry ignoreEntry = null)
    {
        if (string.IsNullOrEmpty(itemId)) return false;

        if (IsFloorItem(itemId))
        {
            if (floorMap.TryGetValue(gridPos, out var existingFloor) && existingFloor != ignoreEntry)
                return false;
            return true;
        }

        if (!propMap.TryGetValue(gridPos, out var list) || list.Count == 0)
            return true;

        int activeCount = 0;
        SpawnedEntry otherEntry = null;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == ignoreEntry) continue;
            activeCount++;
            otherEntry = list[i];
        }

        if (activeCount == 0) return true;

        if (activeCount == 1 && otherEntry != null)
        {
            string existingId = otherEntry.data.itemId;
            bool isTargetPair =
                (string.Equals(existingId, "Target", StringComparison.OrdinalIgnoreCase) &&
                 (string.Equals(itemId, "Box", StringComparison.OrdinalIgnoreCase) || string.Equals(itemId, "Player", StringComparison.OrdinalIgnoreCase))) ||
                (string.Equals(itemId, "Target", StringComparison.OrdinalIgnoreCase) &&
                 (string.Equals(existingId, "Box", StringComparison.OrdinalIgnoreCase) || string.Equals(existingId, "Player", StringComparison.OrdinalIgnoreCase)));
            return isTargetPair;
        }

        return false;
    }

    private bool TryGetTopEntryAt(Vector3Int gridPos, out SpawnedEntry entry)
    {
        if (propMap.TryGetValue(gridPos, out var list) && list.Count > 0)
        {
            entry = list[list.Count - 1];
            return true;
        }
        if (floorMap.TryGetValue(gridPos, out var floorEntry))
        {
            entry = floorEntry;
            return true;
        }
        entry = null;
        return false;
    }

    public void SetToolMode(EditorToolMode mode)
    {
        currentMode = mode;
        selectedExistingEntry = null;

        if (mode == EditorToolMode.Build && !string.IsNullOrEmpty(selectedItemId))
        {
            RebuildGhostObject(selectedItemId, 0);
        }
    }

    public void SelectCatalogItem(string itemId)
    {
        EnsureCatalogInitialized();
        string cleanKey = itemId != null ? itemId.Trim() : "";

        if (string.IsNullOrEmpty(cleanKey) || !catalogLookup.ContainsKey(cleanKey))
        {
            Debug.LogWarning($"[LevelEditor] Không tìm thấy '{cleanKey}' trong Catalog.");
            return;
        }

        selectedItemId = cleanKey;
        currentMode = EditorToolMode.Build;
        selectedExistingEntry = null;
        RebuildGhostObject(cleanKey, 0);
    }

    public void ChangeElevation(int deltaY)
    {
        int newY = Mathf.Clamp(currentGridY + deltaY, minGridY, maxGridY);
        if (newY == currentGridY) return;

        if (currentMode == EditorToolMode.Move && selectedExistingEntry != null)
        {
            Vector3Int targetPos = new Vector3Int(
                selectedExistingEntry.data.gridPos.x,
                newY,
                selectedExistingEntry.data.gridPos.z
            );

            if (CanPlaceAt(selectedExistingEntry.data.itemId, targetPos, selectedExistingEntry))
            {
                MoveEntryTo(selectedExistingEntry, targetPos);
            }
            else
            {
                OnStatusMessage?.Invoke("Ô phía trên/dưới đã có vật thể khác!");
                return;
            }
        }

        currentGridY = newY;
        OnElevationChanged?.Invoke(currentGridY);
    }

    public void RotateCurrentTarget()
    {
        if (currentMode == EditorToolMode.Move && selectedExistingEntry != null)
        {
            selectedExistingEntry.data.rotationY = (selectedExistingEntry.data.rotationY + 90) % 360;
            selectedExistingEntry.instance.transform.rotation = Quaternion.Euler(0f, selectedExistingEntry.data.rotationY, 0f);
            if (ghostObject != null)
                ghostObject.transform.rotation = selectedExistingEntry.instance.transform.rotation;
        }
        else if (ghostObject != null)
        {
            int nextRot = (GetGhostRotationY() + 90) % 360;
            ghostObject.transform.rotation = Quaternion.Euler(0f, nextRot, 0f);
        }
    }

    private void HandleMoveClick(Vector3Int clickedPos)
    {
        if (selectedExistingEntry == null)
        {
            if (TryGetTopEntryAt(clickedPos, out var found))
            {
                selectedExistingEntry = found;
                RebuildGhostObject(found.data.itemId, found.data.rotationY);
                OnStatusMessage?.Invoke($"Đã chọn {found.data.itemId}. Bấm ô khác để di chuyển hoặc Q/E để đổi độ cao.");
            }
            return;
        }

        if (clickedPos == selectedExistingEntry.data.gridPos)
        {
            selectedExistingEntry = null;
            if (ghostObject != null) ghostObject.SetActive(false);
            return;
        }

        if (CanPlaceAt(selectedExistingEntry.data.itemId, clickedPos, selectedExistingEntry))
        {
            MoveEntryTo(selectedExistingEntry, clickedPos);
            selectedExistingEntry = null;
            if (ghostObject != null) ghostObject.SetActive(false);
        }
        else if (TryGetTopEntryAt(clickedPos, out var other))
        {
            selectedExistingEntry = other;
            RebuildGhostObject(selectedExistingEntry.data.itemId, selectedExistingEntry.data.rotationY);
        }
    }

    private void MoveEntryTo(SpawnedEntry entry, Vector3Int newPos)
    {
        Vector3Int oldPos = entry.data.gridPos;
        bool isFloor = IsFloorItem(entry.data.itemId);

        if (isFloor)
        {
            floorMap.Remove(oldPos);
            entry.data.gridPos = newPos;
            floorMap[newPos] = entry;
        }
        else
        {
            if (propMap.TryGetValue(oldPos, out var oldList))
            {
                oldList.Remove(entry);
                if (oldList.Count == 0) propMap.Remove(oldPos);
            }
            entry.data.gridPos = newPos;
            if (!propMap.TryGetValue(newPos, out var newList))
            {
                newList = new List<SpawnedEntry>();
                propMap[newPos] = newList;
            }
            newList.Add(entry);
        }

        float yOffset = catalogLookup.TryGetValue(entry.data.itemId, out var meta) ? meta.spawnYOffset : 0f;
        entry.instance.transform.position = new Vector3(newPos.x, newPos.y + yOffset, newPos.z);

        if (isFloor)
        {
            RefreshNeighborsAround(oldPos);
            RefreshNeighborsAround(newPos);
        }
    }

    private void PlaceNewObject(string itemId, Vector3Int gridPos, int rotationY)
    {
        EnsureCatalogInitialized();
        if (string.IsNullOrEmpty(itemId) || !catalogLookup.TryGetValue(itemId, out var meta)) return;
        if (!CanPlaceAt(itemId, gridPos)) return;

        if (meta.isSingleInstance)
        {
            SpawnedEntry duplicate = FindFirstEntryByItemId(itemId);
            if (duplicate != null) RemoveSpecificEntry(duplicate);
        }

        PlacedObjectData objData = new PlacedObjectData
        {
            itemId = itemId,
            gridPos = gridPos,
            rotationY = rotationY
        };

        SpawnEntryFromData(objData);
        if (IsFloorItem(itemId)) RefreshNeighborsAround(gridPos);
    }

    private SpawnedEntry FindFirstEntryByItemId(string itemId)
    {
        foreach (var kvp in floorMap)
        {
            if (string.Equals(kvp.Value.data.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                return kvp.Value;
        }
        foreach (var kvp in propMap)
        {
            foreach (var entry in kvp.Value)
            {
                if (string.Equals(entry.data.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }
        }
        return null;
    }

    private void SpawnEntryFromData(PlacedObjectData objData)
    {
        EnsureCatalogInitialized();
        if (objData == null || string.IsNullOrEmpty(objData.itemId) || !catalogLookup.TryGetValue(objData.itemId, out var meta)) return;

        Vector3 worldPos = new Vector3(
            objData.gridPos.x,
            objData.gridPos.y + meta.spawnYOffset,
            objData.gridPos.z
        );

        GameObject go = Instantiate(meta.prefab, worldPos, Quaternion.Euler(0f, objData.rotationY, 0f), levelContainer);

        if (!isPlayTesting)
        {
            var playerCtrl = go.GetComponent<PlayerController>();
            if (playerCtrl != null) playerCtrl.enabled = false;
        }

        SpawnedEntry entry = new SpawnedEntry
        {
            data = objData,
            instance = go
        };

        if (IsFloorItem(objData.itemId))
        {
            floorMap[objData.gridPos] = entry;
        }
        else
        {
            if (!propMap.TryGetValue(objData.gridPos, out var list))
            {
                list = new List<SpawnedEntry>();
                propMap[objData.gridPos] = list;
            }
            list.Add(entry);
        }
    }

    private void RemoveObjectAt(Vector3Int gridPos)
    {
        if (TryGetTopEntryAt(gridPos, out var topEntry))
        {
            RemoveSpecificEntry(topEntry);
        }
    }

    private void RemoveSpecificEntry(SpawnedEntry entry)
    {
        if (entry == null) return;

        if (selectedExistingEntry == entry)
        {
            selectedExistingEntry = null;
            if (ghostObject != null) ghostObject.SetActive(false);
        }

        Vector3Int pos = entry.data.gridPos;
        bool wasFloor = IsFloorItem(entry.data.itemId);

        if (wasFloor)
        {
            if (floorMap.TryGetValue(pos, out var existing) && existing == entry)
                floorMap.Remove(pos);
        }
        else if (propMap.TryGetValue(pos, out var list))
        {
            list.Remove(entry);
            if (list.Count == 0) propMap.Remove(pos);
        }

        if (entry.instance != null) Destroy(entry.instance);

        if (wasFloor) RefreshNeighborsAround(pos);
    }

    #endregion

    #region 3. Cập nhật hình khối SmartFloorBlock & Ghost Preview

    private void RefreshNeighborsAround(Vector3Int centerPos)
    {
        Vector3Int[] offsets =
        {
            Vector3Int.zero,
            new Vector3Int(1, 0, 0),
            new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1)
        };

        foreach (var off in offsets)
        {
            Vector3Int pos = centerPos + off;
            if (!floorMap.TryGetValue(pos, out var entry)) continue;

            SmartFloorBlock floorBlock = entry.instance.GetComponent<SmartFloorBlock>();
            if (floorBlock == null) continue;

            floorBlock.RefreshGeometry(CountFloorNeighbors(pos));
        }
    }

    private int CountFloorNeighbors(Vector3Int pos)
    {
        int count = 0;
        Vector3Int[] dirs =
        {
            new Vector3Int(1, 0, 0),
            new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1)
        };

        foreach (var d in dirs)
        {
            if (floorMap.TryGetValue(pos + d, out var neighbor))
            {
                if (neighbor.instance.GetComponent<SmartFloorBlock>() != null)
                {
                    count++;
                }
            }
        }
        return count;
    }

    private void RebuildGhostObject(string itemId, int rotationY)
    {
        if (ghostObject != null) Destroy(ghostObject);
        EnsureCatalogInitialized();
        if (string.IsNullOrEmpty(itemId) || !catalogLookup.TryGetValue(itemId, out var meta)) return;

        ghostObject = Instantiate(meta.prefab);
        ghostObject.name = "EditorGhostPreview";
        ghostObject.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);

        foreach (var col in ghostObject.GetComponentsInChildren<Collider>()) Destroy(col);
        foreach (var mb in ghostObject.GetComponentsInChildren<MonoBehaviour>())
        {
            if (!(mb is SmartFloorBlock)) Destroy(mb);
        }

        ghostRenderers = ghostObject.GetComponentsInChildren<Renderer>();
        ghostObject.SetActive(false);
    }

    private int GetGhostRotationY()
    {
        return ghostObject != null ? Mathf.RoundToInt(ghostObject.transform.eulerAngles.y) % 360 : 0;
    }

    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);

        for (int i = 0; i < results.Count; i++)
        {
            if (results[i].gameObject.GetComponentInParent<Selectable>() != null)
                return true;
        }
        return false;
    }

    #endregion

    #region 4. Lưu/Tải trên máy & Chế độ Chơi thử (Test Play)

    public CustomLevelData BuildCurrentLevelData()
    {
        workingData.objects.Clear();

        foreach (var kvp in floorMap)
        {
            workingData.objects.Add(new PlacedObjectData
            {
                itemId = kvp.Value.data.itemId,
                gridPos = kvp.Value.data.gridPos,
                rotationY = kvp.Value.data.rotationY
            });
        }

        foreach (var kvp in propMap)
        {
            foreach (var entry in kvp.Value)
            {
                workingData.objects.Add(new PlacedObjectData
                {
                    itemId = entry.data.itemId,
                    gridPos = entry.data.gridPos,
                    rotationY = entry.data.rotationY
                });
            }
        }

        return workingData;
    }

    public void SaveCurrentLevelToDevice(
        string levelName,
        string difficultyText,
        int bgmIndex,
        int themeIndex,
        string customAudioFileName = "",
        string customAudioDisplayName = "")
    {
        CustomLevelData data = BuildCurrentLevelData();
        data.levelName = string.IsNullOrWhiteSpace(levelName) ? "Custom Level" : levelName.Trim();
        data.bgmIndex = bgmIndex;
        data.themeIndex = themeIndex;
        data.customAudioFileName = customAudioFileName;
        data.customAudioDisplayName = customAudioDisplayName;

        CustomLevelStorage.SaveLevel(data);
        OnStatusMessage?.Invoke($"Đã lưu \"{data.levelName}\" vào máy!");
    }

    public void LoadLevelIntoEditor(CustomLevelData data, bool startInPlayMode = false)
    {
        ClearAllObjects();
        workingData = data ?? new CustomLevelData();
        isPlayTesting = startInPlayMode;

        foreach (var objData in workingData.objects)
        {
            SpawnEntryFromData(objData);
        }

        foreach (var kvp in floorMap)
        {
            var floor = kvp.Value.instance.GetComponent<SmartFloorBlock>();
            if (floor != null)
            {
                floor.RefreshGeometry(CountFloorNeighbors(kvp.Key));
            }
        }

        if (ghostObject != null) ghostObject.SetActive(!isPlayTesting);
        if (gridCursorIndicator != null) gridCursorIndicator.gameObject.SetActive(!isPlayTesting);

        if (!startInPlayMode)
        {
            FocusCameraOnGridCenter();
        }
    }

    public void TogglePlayTest()
    {
        if (!isPlayTesting)
        {
            if (FindFirstEntryByItemId("Player") == null)
            {
                OnStatusMessage?.Invoke("Hãy đặt nhân vật Slime (Player) trước khi chơi thử!");
                return;
            }

            CustomLevelData snapshot = BuildCurrentLevelData();
            LoadLevelIntoEditor(snapshot, startInPlayMode: true);
            OnStatusMessage?.Invoke("Đang chơi thử! Bấm Stop Test để quay lại chỉnh sửa.");
        }
        else
        {
            LoadLevelIntoEditor(workingData, startInPlayMode: false);
            OnStatusMessage?.Invoke("Đã quay lại chế độ chỉnh sửa.");
        }
    }

    public void ClearAllObjects()
    {
        foreach (var kvp in floorMap)
        {
            if (kvp.Value.instance != null) Destroy(kvp.Value.instance);
        }
        floorMap.Clear();

        foreach (var kvp in propMap)
        {
            foreach (var entry in kvp.Value)
            {
                if (entry.instance != null) Destroy(entry.instance);
            }
        }
        propMap.Clear();

        selectedExistingEntry = null;
    }

    #endregion
}