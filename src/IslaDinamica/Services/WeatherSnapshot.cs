namespace IslaDinamica.Services;

public sealed record WeatherSnapshot(
    bool HasData,
    string PlaceName,
    double TemperatureC,
    string Condition,
    string Symbol)
{
    public static WeatherSnapshot Empty { get; } = new(
        HasData: false,
        PlaceName: string.Empty,
        TemperatureC: 0,
        Condition: string.Empty,
        Symbol: "·");

    public string CollapsedText => HasData
        ? $"{TemperatureC:0}° {Symbol}"
        : string.Empty;
}
