using IslaDinamica.Services;

namespace IslaDinamica.Tests;

public class WeatherCodeCatalogTests
{
    [Theory]
    [InlineData(0, "Despejado", "☀")]
    [InlineData(61, "Lluvia", "🌧")]
    [InlineData(95, "Tormenta", "⛈")]
    public void Describe_maps_known_codes(int code, string condition, string symbol)
    {
        var result = WeatherCodeCatalog.Describe(code);
        Assert.Equal(condition, result.Condition);
        Assert.Equal(symbol, result.Symbol);
    }

    [Fact]
    public void CollapsedText_formats_temperature_and_symbol()
    {
        var snapshot = new WeatherSnapshot(true, "Tuxtla", 28.4, "Despejado", "☀");
        Assert.Equal("28° ☀", snapshot.CollapsedText);
    }
}
