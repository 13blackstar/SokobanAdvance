using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class CustomLevelData
{
    public string levelId;              
    public string levelName = "My Level";
    public int difficultyStars = 1;     
    public string difficultyText = "";
    public int bgmIndex = 0;            
    public string customAudioFileName = ""; 
    public string customAudioDisplayName = ""; 
    public int themeIndex = 0;          
    public string lastModified;
    public List<PlacedObjectData> objects = new List<PlacedObjectData>();
}

[Serializable]
public class PlacedObjectData
{
    public string itemId;               
    public Vector3Int gridPos;          
    public int rotationY;               
}