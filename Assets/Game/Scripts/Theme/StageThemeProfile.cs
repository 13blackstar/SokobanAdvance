using UnityEngine;
using FMODUnity;

[CreateAssetMenu(fileName = "NewStageTheme", menuName = "Sokoban/Stage Theme Profile")]
public class StageThemeProfile : ScriptableObject
{
    public string themeName = "Đồng cỏ ban mai";

    [Header("1. Màu vật liệu khối gạch & địa hình")]
    public Color topCapColor = new Color(0.45f, 0.78f, 0.34f);      
    public Color dirtBaseColor = new Color(0.52f, 0.35f, 0.23f);    
    public Color dirtSecondaryColor = new Color(0.41f, 0.26f, 0.17f);
    public Color rockBaseColor = new Color(0.35f, 0.39f, 0.46f);    
    public Color rockSecondaryColor = new Color(0.24f, 0.28f, 0.34f);
    public Color wallColor = Color.white;      
    public Color wallDarkColor = Color.gray;   

    [Header("2. Màu nền trời Gradient (Monument Valley)")]
    public Color skyTopColor = new Color(0.53f, 0.81f, 0.98f);
    public Color skyMidColor = new Color(0.78f, 0.93f, 0.88f);
    public Color skyBottomColor = new Color(0.95f, 0.96f, 0.86f);

    [Header("3. Ánh sáng, Sương mù & Hiệu ứng môi trường")]
    public Color directionalLightColor = new Color(1f, 0.96f, 0.88f);
    public float lightIntensity = 1.2f;
    public Color fogColor = new Color(0.95f, 0.96f, 0.86f);
    public GameObject ambientParticlesPrefab; 
    public GameObject surroundingPropsPrefab; 

    [Header("4. Nhạc nền của Theme (FMOD)")]
    public EventReference themeBgm;
}