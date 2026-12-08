using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class CustomLevelStorage
{
    // Thư mục lưu riêng trên từng máy, tách biệt hoàn toàn với màn chơi gốc của game
    public static string CustomLevelsFolder
    {
        get
        {
            string path = Path.Combine(Application.persistentDataPath, "CustomLevels");
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
            return path;
        }
    }

    public static void SaveLevel(CustomLevelData data)
    {
        if (string.IsNullOrEmpty(data.levelId))
        {
            data.levelId = Guid.NewGuid().ToString("N");
        }

        data.lastModified = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        string json = JsonUtility.ToJson(data, true);
        string filePath = Path.Combine(CustomLevelsFolder, data.levelId + ".json");
        File.WriteAllText(filePath, json);
    }

    public static CustomLevelData LoadLevel(string levelId)
    {
        string filePath = Path.Combine(CustomLevelsFolder, levelId + ".json");
        if (!File.Exists(filePath)) return null;

        string json = File.ReadAllText(filePath);
        return JsonUtility.FromJson<CustomLevelData>(json);
    }

    public static List<CustomLevelData> GetAllLocalLevels()
    {
        List<CustomLevelData> list = new List<CustomLevelData>();
        string[] files = Directory.GetFiles(CustomLevelsFolder, "*.json");

        foreach (string file in files)
        {
            try
            {
                string json = File.ReadAllText(file);
                CustomLevelData data = JsonUtility.FromJson<CustomLevelData>(json);
                if (data != null) list.Add(data);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Bỏ qua file level lỗi {file}: {e.Message}");
            }
        }

        // Sắp xếp màn chơi mới sửa gần nhất lên đầu danh sách
        list.Sort((a, b) => string.Compare(b.lastModified, a.lastModified, StringComparison.Ordinal));
        return list;
    }

    public static void DeleteLevel(string levelId)
    {
        string filePath = Path.Combine(CustomLevelsFolder, levelId + ".json");
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
    }

    public static string CustomMusicFolder
    {
        get
        {
            string path = Path.Combine(Application.persistentDataPath, "CustomMusic");
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
            return path;
        }
    }

    /// <summary>
    /// Sao chép file nhạc người chơi chọn vào thư mục riêng của game và trả về tên file đã lưu
    /// </summary>
    public static string ImportAudioFileToLocal(string sourceFilePath)
    {
        if (string.IsNullOrEmpty(sourceFilePath) || !File.Exists(sourceFilePath))
            return null;

        string ext = Path.GetExtension(sourceFilePath);
        string safeFileName = Guid.NewGuid().ToString("N") + ext;
        string destPath = Path.Combine(CustomMusicFolder, safeFileName);

        File.Copy(sourceFilePath, destPath, true);
        return safeFileName;
    }

    public static string GetCustomAudioFullPath(string customAudioFileName)
    {
        if (string.IsNullOrEmpty(customAudioFileName)) return null;
        string fullPath = Path.Combine(CustomMusicFolder, customAudioFileName);
        return File.Exists(fullPath) ? fullPath : null;
    }
}