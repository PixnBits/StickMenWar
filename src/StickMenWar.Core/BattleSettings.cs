using System.Text.Json;
using System.Text.Json.Serialization;

namespace StickMenWar.Core;

public sealed class BattleSettings
{
    public int Version { get; set; } = 1;
    public BattleMode Mode { get; set; } = BattleMode.ClassicR;
    public ArmyPreset Army { get; set; } = ArmyPreset.Skirmish;
    public Aggression Aggression { get; set; } = Aggression.Medium;

    public bool BlueTommyGun { get; set; } = true;
    public bool BlueBomb { get; set; } = true;
    public bool BlueRocket { get; set; } = true;
    public bool BlueMachineGun { get; set; } = true;
    public bool BlueFlame { get; set; } = true;

    public bool PinkTommyGun { get; set; } = true;
    public bool PinkBomb { get; set; } = true;
    public bool PinkRocket { get; set; } = true;
    public bool PinkMachineGun { get; set; } = true;
    public bool PinkFlame { get; set; } = true;

    public bool Sound { get; set; } = true;
    public bool ResetBackgroundEachRound { get; set; }
    public bool CleanCarnage { get; set; } = true;
    public bool MouseReactions { get; set; } = true;
    public bool RandomEvents { get; set; } = true;
    public bool WindowsAsCover { get; set; } = true;
    public bool IconsAsCover { get; set; } = true;

    public SportKind Sport { get; set; } = SportKind.Soccer;
    public HolidayTheme Holiday { get; set; } = HolidayTheme.Auto;

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOpts);

    public static BattleSettings FromJson(string json)
    {
        var parsed = JsonSerializer.Deserialize<BattleSettings>(json, JsonOpts) ?? new BattleSettings();
        if (!Enum.IsDefined(parsed.Mode)) parsed.Mode = BattleMode.ClassicR;
        if (!Enum.IsDefined(parsed.Army)) parsed.Army = ArmyPreset.Skirmish;
        if (!Enum.IsDefined(parsed.Aggression)) parsed.Aggression = Aggression.Medium;
        if (!Enum.IsDefined(parsed.Sport)) parsed.Sport = SportKind.Soccer;
        if (!Enum.IsDefined(parsed.Holiday)) parsed.Holiday = HolidayTheme.Auto;
        return parsed;
    }

    public BattleSettings Clone() => FromJson(ToJson());

    public HolidayTheme ResolveHoliday(DateTime now)
    {
        if (Holiday != HolidayTheme.Auto) return Holiday;
        return now.Month switch
        {
            10 => HolidayTheme.Halloween,
            12 => HolidayTheme.Winter,
            1 or 7 => HolidayTheme.Fireworks,
            _ => HolidayTheme.Fireworks
        };
    }
}
