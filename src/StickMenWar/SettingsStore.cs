using StickMenWar.Core;

namespace StickMenWar;

static class SettingsStore
{
    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "StickMenWar",
        "settings.json");

    public static BattleSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new BattleSettings();
            return BattleSettings.FromJson(File.ReadAllText(FilePath));
        }
        catch
        {
            return new BattleSettings();
        }
    }

    public static void Save(BattleSettings settings)
    {
        var dir = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(FilePath, settings.ToJson());
    }
}
