using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class SaveData
{
    public int version, cycles;
    public string location, ending, message, inherited;
    public List<string> flags = new List<string>(), claimed = new List<string>(), restored = new List<string>(),
        completed = new List<string>(), abilities = new List<string>(), upgrades = new List<string>(),
        itemIds = new List<string>(), fateIds = new List<string>(), fates = new List<string>(), achievements = new List<string>();
    public List<int> itemCounts = new List<int>();
    public List<string> deaths = new List<string>(); // история гибелей, переживает новые ночи
    // Доска расследования: нити, переставленные карточки и уже показанные улики.
    public List<string> links = new List<string>(), pinned = new List<string>(), seen = new List<string>();
    public List<float> pinX = new List<float>(), pinY = new List<float>();
}

public static class SaveSystem
{
    // Версия 2: новый сценарий. Сохранения версии 1 (save.json) не читаются и не удаляются:
    // у новой истории свой файл, прогресс старой версии остаётся нетронутым.
    public const int Version = 2;
    public static readonly string[] Locations = { "Office", "London", "Clockmaker", "Asylum", "Archive", "Cathedral" };
    public static string FileName = "save_story.json"; // автопрохождение берёт свой файл и не трогает сохранение игрока
    public static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

    public static bool IsLocation(string name) => Array.IndexOf(Locations, name) >= 0;

    public static bool Write(SaveData data, string path = null)
    {
        path = path ?? DefaultPath;
        try
        {
            // Сначала временный файл: обрыв записи не портит прошлое сохранение.
            File.WriteAllText(path + ".tmp", JsonUtility.ToJson(data));
            if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
            else File.Move(path + ".tmp", path);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Сохранение не записано: " + e.Message);
            return false;
        }
    }

    // Старое сохранение прежнего сюжета: игре есть что сказать игроку, но загрузить его нельзя.
    public static bool HasLegacy() => File.Exists(Path.Combine(Application.persistentDataPath, "save.json"));

    // null = сохранения нет, оно повреждено или другой версии.
    public static SaveData Read(string path = null)
    {
        path = path ?? DefaultPath;
        try
        {
            if (!File.Exists(path)) return null;
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            return data != null && data.version == Version ? data : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Сохранение повреждено: " + e.Message);
            return null;
        }
    }

    public static void Erase(string path = null)
    {
        path = path ?? DefaultPath;
        if (File.Exists(path)) File.Delete(path);
    }
}
