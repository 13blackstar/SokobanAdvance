using System.Collections.Generic;
using UnityEngine;

public class EnvironmentThemeManager : MonoBehaviour
{
    [Header("Material các khối gạch dùng chung trong game")]
    public Material topCapMaterial;
    public Material dirtMaterial;
    public Material rockMaterial;
    public Material[] wallMaterials;

    [Header("Hệ thống nền & ánh sáng")]
    public Material gradientSkyMaterial;
    public Light mainDirectionalLight;
    public Transform environmentContainer;

    [Header("Danh sách các Theme có sẵn")]
    public StageThemeProfile[] themes;

    private readonly Dictionary<Material, Material> runtimeMaterialMap = new Dictionary<Material, Material>();
    private readonly Dictionary<Material, Material> reverseLookupMap = new Dictionary<Material, Material>();

    public int CurrentThemeIndex { get; private set; } = 0;

    void Awake()
    {
        RegisterRuntimeMaterial(topCapMaterial);
        RegisterRuntimeMaterial(dirtMaterial);
        RegisterRuntimeMaterial(rockMaterial);
        RegisterRuntimeMaterial(gradientSkyMaterial);

        if (wallMaterials != null)
        {
            foreach (Material mat in wallMaterials)
            {
                RegisterRuntimeMaterial(mat);
            }
        }

        ReplaceRendererMaterials();
    }

    void Start()
    {
        if (themes != null && themes.Length > 0)
        {
            ApplyThemeByIndex(0);
        }
    }

    private void RegisterRuntimeMaterial(Material sourceMat)
    {
        if (sourceMat == null || runtimeMaterialMap.ContainsKey(sourceMat)) return;

        Material instanceMat = new Material(sourceMat);
        instanceMat.name = sourceMat.name + " (Runtime)";
        runtimeMaterialMap[sourceMat] = instanceMat;
        reverseLookupMap[instanceMat] = sourceMat;
    }

    private Material GetRuntimeMat(Material sourceMat)
    {
        if (sourceMat == null) return null;
        if (runtimeMaterialMap.TryGetValue(sourceMat, out Material inst)) return inst;

        RegisterRuntimeMaterial(sourceMat);
        return runtimeMaterialMap[sourceMat];
    }

    private void ReplaceRendererMaterials()
    {
        foreach (Renderer rend in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            Material[] sharedMats = rend.sharedMaterials;
            bool changed = false;

            for (int i = 0; i < sharedMats.Length; i++)
            {
                Material m = sharedMats[i];
                if (m != null && runtimeMaterialMap.TryGetValue(m, out Material instMat))
                {
                    sharedMats[i] = instMat;
                    changed = true;
                }
            }

            if (changed)
            {
                rend.sharedMaterials = sharedMats;
            }
        }
    }

    public void ApplyThemeByIndex(int index)
    {
        if (themes == null || themes.Length == 0) return;
        CurrentThemeIndex = Mathf.Clamp(index, 0, themes.Length - 1);
        ApplyTheme(themes[CurrentThemeIndex]);
    }

    public void ApplyTheme(StageThemeProfile theme)
    {
        if (theme == null) return;

        Material runtimeTopCap = GetRuntimeMat(topCapMaterial);
        if (runtimeTopCap != null)
            runtimeTopCap.SetColor("_BaseColor", theme.topCapColor);

        Material runtimeDirt = GetRuntimeMat(dirtMaterial);
        if (runtimeDirt != null)
        {
            runtimeDirt.SetColor("_BaseColor", theme.dirtBaseColor);
            runtimeDirt.SetColor("_SecondaryColor", theme.dirtSecondaryColor);
        }

        Material runtimeRock = GetRuntimeMat(rockMaterial);
        if (runtimeRock != null)
        {
            runtimeRock.SetColor("_BaseColor", theme.rockBaseColor);
            runtimeRock.SetColor("_SecondaryColor", theme.rockSecondaryColor);
        }

        if (wallMaterials != null)
        {
            if (wallMaterials.Length > 0 && wallMaterials[0] != null)
                GetRuntimeMat(wallMaterials[0]).SetColor("_BaseColor", theme.wallColor);

            if (wallMaterials.Length > 1 && wallMaterials[1] != null)
                GetRuntimeMat(wallMaterials[1]).SetColor("_BaseColor", theme.wallDarkColor);
        }

        Material runtimeSky = GetRuntimeMat(gradientSkyMaterial);
        if (runtimeSky != null)
        {
            runtimeSky.SetColor("_TopColor", theme.skyTopColor);
            runtimeSky.SetColor("_MidColor", theme.skyMidColor);
            runtimeSky.SetColor("_BottomColor", theme.skyBottomColor);
        }
        else if (Camera.main != null)
        {
            Camera.main.backgroundColor = theme.skyMidColor;
        }

        if (mainDirectionalLight != null)
        {
            mainDirectionalLight.color = theme.directionalLightColor;
            mainDirectionalLight.intensity = theme.lightIntensity;
        }
        RenderSettings.fog = true;
        RenderSettings.fogColor = theme.fogColor;

        if (environmentContainer != null)
        {
            for (int i = environmentContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(environmentContainer.GetChild(i).gameObject);
            }

            if (theme.ambientParticlesPrefab != null)
                Instantiate(theme.ambientParticlesPrefab, environmentContainer);

            if (theme.surroundingPropsPrefab != null)
                Instantiate(theme.surroundingPropsPrefab, environmentContainer);
        }
    }

    void OnDestroy()
    {
        foreach (Material instMat in runtimeMaterialMap.Values)
        {
            if (instMat != null) Destroy(instMat);
        }
        runtimeMaterialMap.Clear();
        reverseLookupMap.Clear();
    }
}