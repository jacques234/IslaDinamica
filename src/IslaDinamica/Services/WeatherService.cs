using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;
using Windows.Devices.Geolocation;

namespace IslaDinamica.Services;

public sealed class WeatherService : IDisposable
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(12)
    };

    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _refreshTimer;
    private bool _started;
    private bool _disposed;

    public WeatherService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _refreshTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMinutes(20)
        };
        _refreshTimer.Tick += async (_, _) => await RefreshAsync().ConfigureAwait(true);
    }

    public event EventHandler<WeatherSnapshot>? Changed;

    public WeatherSnapshot Current { get; private set; } = WeatherSnapshot.Empty;

    public async Task StartAsync()
    {
        if (_started || _disposed)
        {
            return;
        }

        _started = true;
        await RefreshAsync().ConfigureAwait(true);
        _refreshTimer.Start();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _refreshTimer.Stop();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var location = await ResolveLocationAsync().ConfigureAwait(true);
            if (location is null)
            {
                Publish(WeatherSnapshot.Empty);
                return;
            }

            var url =
                $"https://api.open-meteo.com/v1/forecast?latitude={location.Value.Latitude.ToString(CultureInfo.InvariantCulture)}" +
                $"&longitude={location.Value.Longitude.ToString(CultureInfo.InvariantCulture)}" +
                "&current=temperature_2m,weather_code&timezone=auto";

            var forecast = await Http.GetFromJsonAsync<OpenMeteoForecastResponse>(url).ConfigureAwait(true);
            if (forecast?.Current is null)
            {
                Publish(WeatherSnapshot.Empty);
                return;
            }

            var (condition, symbol) = WeatherCodeCatalog.Describe(forecast.Current.WeatherCode);
            Publish(new WeatherSnapshot(
                HasData: true,
                PlaceName: location.Value.PlaceName,
                TemperatureC: forecast.Current.Temperature2m,
                Condition: condition,
                Symbol: symbol));
        }
        catch
        {
            // Keep last good snapshot on transient failures.
        }
    }

    private void Publish(WeatherSnapshot snapshot)
    {
        Current = snapshot;
        Changed?.Invoke(this, snapshot);
    }

    private static async Task<(double Latitude, double Longitude, string PlaceName)?> ResolveLocationAsync()
    {
        var fromDevice = await TryWindowsLocationAsync().ConfigureAwait(false);
        if (fromDevice is not null)
        {
            return fromDevice;
        }

        return await TryIpLocationAsync().ConfigureAwait(false);
    }

    private static async Task<(double Latitude, double Longitude, string PlaceName)?> TryWindowsLocationAsync()
    {
        try
        {
            var access = await Geolocator.RequestAccessAsync();
            if (access != GeolocationAccessStatus.Allowed)
            {
                return null;
            }

            var locator = new Geolocator
            {
                DesiredAccuracy = PositionAccuracy.Default
            };
            var position = await locator.GetGeopositionAsync();
            var coord = position.Coordinate.Point.Position;
            return (coord.Latitude, coord.Longitude, "Aquí");
        }
        catch
        {
            return null;
        }
    }

    private static async Task<(double Latitude, double Longitude, string PlaceName)?> TryIpLocationAsync()
    {
        try
        {
            var ip = await Http.GetFromJsonAsync<IpApiResponse>("http://ip-api.com/json/?fields=status,city,lat,lon")
                .ConfigureAwait(false);
            if (ip is null || !string.Equals(ip.Status, "success", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var place = string.IsNullOrWhiteSpace(ip.City) ? "Tu ubicación" : ip.City!;
            return (ip.Lat, ip.Lon, place);
        }
        catch
        {
            return null;
        }
    }

    private sealed class OpenMeteoForecastResponse
    {
        [JsonPropertyName("current")]
        public OpenMeteoCurrent? Current { get; set; }
    }

    private sealed class OpenMeteoCurrent
    {
        [JsonPropertyName("temperature_2m")]
        public double Temperature2m { get; set; }

        [JsonPropertyName("weather_code")]
        public int WeatherCode { get; set; }
    }

    private sealed class IpApiResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("city")]
        public string? City { get; set; }

        [JsonPropertyName("lat")]
        public double Lat { get; set; }

        [JsonPropertyName("lon")]
        public double Lon { get; set; }
    }
}
