namespace DisplayControl.Core;

public enum Feature { Brightness, Contrast, Volume, Temperature }

public readonly record struct Scale(uint Min, uint Max)
{
    public bool Includes(uint value) => Max > Min && Min <= value && value <= Max;

    public uint FromPercent(int percent)
    {
        if (Min >= Max) throw new InvalidOperationException("Intervalo inválido.");
        return Min + (uint)Math.Round(Math.Clamp(percent, 0, 100) * (double)(Max - Min) / 100,
            MidpointRounding.AwayFromZero);
    }

    public int ToPercent(uint value)
    {
        if (!Includes(value)) throw new ArgumentOutOfRangeException(nameof(value));
        return (int)Math.Round((value - Min) * 100.0 / (Max - Min), MidpointRounding.AwayFromZero);
    }
}

public record Setting(Feature Feature, int Value, IReadOnlyList<int>? Options = null)
{
    public bool Accepts(int value) => Feature == Feature.Temperature
        ? Options?.Contains(value) == true
        : value is >= 0 and <= 100;

    public string Label => Feature switch
    {
        Feature.Brightness => "Brilho",
        Feature.Contrast => "Contraste",
        Feature.Volume => "Volume",
        Feature.Temperature => "Temperatura de cor",
        _ => throw new ArgumentOutOfRangeException()
    };
}

public record MonitorInfo(string Name, string Connection, bool Primary, string? Note = null, string? DeviceKey = null);
public record WriteResult(int? Actual, string? Warning = null);

public interface IMonitor : IDisposable
{
    MonitorInfo Info { get; }
    IReadOnlyList<Setting> Settings { get; }
    // Values are percentages except for temperature, expressed in kelvin.
    WriteResult Apply(Feature feature, int value);
    WriteResult Restore(Feature feature, int value) => Apply(feature, value);
}

public interface IMonitorSource
{
    IReadOnlyList<IMonitor> Discover();
}

public static class Temperature
{
    private static readonly int[] Values = [4000, 5000, 6500, 7500, 8200, 9300, 10000, 11500];
    public static int FromCode(uint code) => code > 0 && code <= Values.Length ? Values[code - 1] : 0;
    public static uint ToCode(int kelvin) => (uint)(Array.IndexOf(Values, kelvin) + 1);
    public static int[] Available(uint mask) =>
        Values.Where((_, i) => (mask & (1u << i)) != 0).ToArray();
}
