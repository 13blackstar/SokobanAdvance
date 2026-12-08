using System;
using System.Collections.Generic;
using UnityEngine;

public class CameraOcclusion : MonoBehaviour
{
    [Header("Fade Settings")]
    [Range(0f, 1f)] public float fadedAlpha = 0.2f;
    public float checkRadius = 1.3f;
    public Vector3 offset = new Vector3(-0.5f, 0, -0.5f);

    [Header("Transparent Materials (Bắt buộc đặt Surface Type = Transparent)")]
    public Material redFadeMaterial;
    public Material redDarkFadeMaterial;
    [Tooltip("Tùy chọn: Material mờ dùng cho Floor nếu muốn làm mờ sàn tầng trên")]
    public Material floorFadeMaterial;

    [Header("Tags To Fade (Vật bị làm mờ)")]
    public List<string> tagsToFade = new List<string> { "Wall" };

    [Header("Tags To Track (Được nhìn xuyên qua Wall)")]
    public List<string> tagsToTrack = new List<string> { "Player", "Box", "Target", "JumpPad" };

    [Header("Upper Floor Occlusion (Chỉ làm mờ sàn tầng trên khi Slime chui xuống dưới)")]
    public bool fadeUpperFloorsForPlayer = true;
    public List<string> floorTagsToFade = new List<string> { "Floor" };
    public float playerOverheadRadius = 1.2f;

    private readonly HashSet<Renderer> currentlyFadedRenderers = new HashSet<Renderer>();
    private readonly HashSet<Renderer> renderersToFadeThisFrame = new HashSet<Renderer>();
    private readonly Dictionary<Renderer, Material[]> originalSharedMaterials = new Dictionary<Renderer, Material[]>();
    private readonly Dictionary<Material, Material> runtimeFadeMaterialCache = new Dictionary<Material, Material>();

    private void OnDisable()
    {
        RestoreAllImmediately();
    }

    private void OnDestroy()
    {
        RestoreAllImmediately();
        foreach (var pair in runtimeFadeMaterialCache)
        {
            if (pair.Value != null)
            {
                Destroy(pair.Value);
            }
        }
        runtimeFadeMaterialCache.Clear();
    }

    private void Update()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null)
        {
            RestoreAllImmediately();
            return;
        }

        renderersToFadeThisFrame.Clear();

        // 1. Làm mờ Wall che khuất các đối tượng trong tagsToTrack
        for (int i = 0; i < tagsToTrack.Count; i++)
        {
            string trackTag = tagsToTrack[i];
            if (string.IsNullOrEmpty(trackTag)) continue;

            GameObject[] foundObjs = GameObject.FindGameObjectsWithTag(trackTag);
            for (int j = 0; j < foundObjs.Length; j++)
            {
                GameObject obj = foundObjs[j];
                if (obj == null) continue;

                Transform target = obj.transform;
                Vector3 checkPosition = target.position + offset;
                Collider[] hits = Physics.OverlapSphere(checkPosition, checkRadius);

                for (int k = 0; k < hits.Length; k++)
                {
                    Collider hit = hits[k];
                    if (hit == null || !HasMatchingTag(hit.transform, tagsToFade)) continue;

                    float distanceToWall = Vector3.Distance(transform.position, hit.transform.position);
                    float distanceToTarget = Vector3.Distance(transform.position, target.position);

                    if (distanceToWall < distanceToTarget)
                    {
                        MarkColliderRenderersToFade(hit, isFloor: false);
                    }
                }
            }
        }

        // 2. Làm mờ Floor ở tầng trên khi Player bị che khuất bên dưới
        if (fadeUpperFloorsForPlayer && floorTagsToFade != null && floorTagsToFade.Count > 0)
        {
            Transform playerTf = playerObj.transform;
            Vector3 playerCenter = playerTf.position;
            Vector3 toPlayer = playerCenter - transform.position;
            float distToPlayer = toPlayer.magnitude;

            if (distToPlayer > 0.001f)
            {
                RaycastHit[] rayHits = Physics.RaycastAll(transform.position, toPlayer.normalized, distToPlayer);
                for (int i = 0; i < rayHits.Length; i++)
                {
                    Collider col = rayHits[i].collider;
                    if (col == null || !HasMatchingTag(col.transform, floorTagsToFade)) continue;

                    if (col.bounds.max.y > playerCenter.y + 0.25f)
                    {
                        MarkColliderRenderersToFade(col, isFloor: true);
                    }
                }
            }

            Vector3 overheadCenter = playerCenter + Vector3.up * 1.1f;
            Collider[] overheadHits = Physics.OverlapSphere(overheadCenter, playerOverheadRadius);
            for (int i = 0; i < overheadHits.Length; i++)
            {
                Collider col = overheadHits[i];
                if (col == null || !HasMatchingTag(col.transform, floorTagsToFade)) continue;

                if (col.bounds.min.y >= playerCenter.y + 0.1f)
                {
                    MarkColliderRenderersToFade(col, isFloor: true);
                }
            }
        }

        // 3. Khôi phục các renderer không còn bị che khuất
        List<Renderer> toRestore = null;
        foreach (Renderer rend in currentlyFadedRenderers)
        {
            if (rend == null || !renderersToFadeThisFrame.Contains(rend))
            {
                if (toRestore == null) toRestore = new List<Renderer>();
                toRestore.Add(rend);
            }
        }

        if (toRestore != null)
        {
            for (int i = 0; i < toRestore.Count; i++)
            {
                Renderer rend = toRestore[i];
                RestoreRenderer(rend);
                currentlyFadedRenderers.Remove(rend);
            }
        }
    }

    private void MarkColliderRenderersToFade(Collider col, bool isFloor)
    {
        Renderer[] renderers = col.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer rend = renderers[i];
            if (rend == null || !rend.enabled) continue;

            renderersToFadeThisFrame.Add(rend);

            if (!currentlyFadedRenderers.Contains(rend))
            {
                currentlyFadedRenderers.Add(rend);
                ApplyFadeMaterials(rend, isFloor);
            }
        }
    }

    private void ApplyFadeMaterials(Renderer rend, bool isFloor)
    {
        Material[] currentMats = rend.sharedMaterials;
        if (currentMats == null || currentMats.Length == 0) return;

        if (!originalSharedMaterials.ContainsKey(rend))
        {
            originalSharedMaterials[rend] = currentMats;
        }

        Material[] fadedMats = new Material[currentMats.Length];
        for (int i = 0; i < currentMats.Length; i++)
        {
            Material origMat = currentMats[i];
            fadedMats[i] = GetFadeMaterialFor(origMat, isFloor);
        }

        rend.sharedMaterials = fadedMats;
    }

    private Material GetFadeMaterialFor(Material origMat, bool isFloor)
    {
        Material template = redFadeMaterial;

        if (isFloor && floorFadeMaterial != null)
        {
            template = floorFadeMaterial;
        }
        else if (origMat != null && origMat.name.IndexOf("Dark", StringComparison.OrdinalIgnoreCase) >= 0 && redDarkFadeMaterial != null)
        {
            template = redDarkFadeMaterial;
        }

        if (template == null)
        {
            return origMat;
        }

        if (origMat == null)
        {
            return template;
        }

        if (!runtimeFadeMaterialCache.TryGetValue(origMat, out Material cachedFadeMat) || cachedFadeMat == null)
        {
            cachedFadeMat = new Material(template);
            cachedFadeMat.name = origMat.name + "_FadedRuntime";
            runtimeFadeMaterialCache[origMat] = cachedFadeMat;
        }

        // Đồng bộ màu RGB theo material hiện tại (giữ màu khi đổi Theme) và gán độ mờ fadedAlpha
        if (origMat.HasProperty("_BaseColor") && cachedFadeMat.HasProperty("_BaseColor"))
        {
            Color origCol = origMat.GetColor("_BaseColor");
            cachedFadeMat.SetColor("_BaseColor", new Color(origCol.r, origCol.g, origCol.b, fadedAlpha));
        }
        else if (cachedFadeMat.HasProperty("_BaseColor"))
        {
            Color tplCol = cachedFadeMat.GetColor("_BaseColor");
            cachedFadeMat.SetColor("_BaseColor", new Color(tplCol.r, tplCol.g, tplCol.b, fadedAlpha));
        }

        return cachedFadeMat;
    }

    private void RestoreRenderer(Renderer rend)
    {
        if (rend == null)
        {
            originalSharedMaterials.Remove(rend);
            return;
        }

        if (originalSharedMaterials.TryGetValue(rend, out Material[] origMats) && origMats != null)
        {
            rend.sharedMaterials = origMats;
            originalSharedMaterials.Remove(rend);
        }
    }

    private void RestoreAllImmediately()
    {
        foreach (Renderer rend in currentlyFadedRenderers)
        {
            RestoreRenderer(rend);
        }
        currentlyFadedRenderers.Clear();
        renderersToFadeThisFrame.Clear();
        originalSharedMaterials.Clear();
    }

    private bool HasMatchingTag(Transform t, List<string> validTags)
    {
        while (t != null)
        {
            if (validTags.Contains(t.tag)) return true;
            t = t.parent;
        }
        return false;
    }
}