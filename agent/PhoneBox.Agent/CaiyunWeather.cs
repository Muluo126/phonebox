using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PhoneBox.Agent;

internal sealed class CaiyunWeatherException(string message) : Exception(message);

/// <summary>On-demand Caiyun v2.6 adapter. The phone receives the existing forecast schema, never API credentials.</summary>
internal sealed class CaiyunWeather(HttpClient? client = null, Func<DateTimeOffset>? clock = null)
{
    private static readonly HttpClient SharedClient = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, UseCookies = false,
        AutomaticDecompression = System.Net.DecompressionMethods.All,
    }) { Timeout = TimeSpan.FromSeconds(8) };
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? cachedKey;
    private JsonObject? cached;
    private DateTimeOffset expires;
    private string? failureKey;
    private DateTimeOffset retryAt;
    private string? failure;
    private DateTimeOffset Now => clock?.Invoke() ?? DateTimeOffset.UtcNow;

    internal async Task<JsonObject> GetAsync(WeatherConfig config, CancellationToken ct)
    {
        var token = config.CaiyunToken?.Trim();
        var secret = config.CaiyunSecret?.Trim();
        if (config.Provider != "caiyun") throw new CaiyunWeatherException("Select Caiyun in the weather settings first.");
        if (string.IsNullOrEmpty(token)) throw new CaiyunWeatherException("Enter your Caiyun Token / App Key in the weather settings.");
        if (token.Length > 256 || !token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') || secret?.Length > 1024)
            throw new CaiyunWeatherException("Invalid Caiyun credentials.");
        if (!double.IsFinite(config.Lat) || !double.IsFinite(config.Lon) || config.Lat is < -90 or > 90 || config.Lon is < -180 or > 180)
            throw new CaiyunWeatherException("Invalid weather coordinates.");
        // One cache across phones and settings tests; units and display language do not change the source data.
        var key = FormattableString.Invariant($"{config.Lat:R},{config.Lon:R}:{token}:{secret}");
        await gate.WaitAsync(ct);
        try
        {
            if (cachedKey == key && cached is not null && Now < expires) return (JsonObject)cached.DeepClone();
            if (failureKey == key && Now < retryAt) throw new CaiyunWeatherException(failure!);
            try
            {
                var (lon, lat) = CaiyunCoordinates(config.Lon, config.Lat);
                var path = FormattableString.Invariant($"/v2.6/{token}/{lon:F6},{lat:F6}/weather");
                const string query = "dailysteps=3&hourlysteps=48&lang=en_US&unit=metric%3Av2";
                using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.caiyunapp.com" + path + "?" + query);
                if (!string.IsNullOrEmpty(secret))
                {
                    var nonce = Guid.NewGuid().ToString();
                    var timestamp = Now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
                    request.Headers.Add("x-cy-nonce", nonce);
                    request.Headers.Add("x-cy-timestamp", timestamp);
                    request.Headers.Add("x-cy-signature", Sign(token, secret, path, query, nonce, timestamp));
                }
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(8));
                using var response = await (client ?? SharedClient).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if (!response.IsSuccessStatusCode)
                    throw new CaiyunWeatherException($"Caiyun HTTP {(int)response.StatusCode}: check credentials, API permissions and quota.");
                await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
                using var bytes = new MemoryStream();
                var buffer = new byte[16_384];
                int read;
                while ((read = await stream.ReadAsync(buffer, timeout.Token)) > 0)
                {
                    if (bytes.Length + read > 1_048_576) throw new CaiyunWeatherException("Caiyun response is too large.");
                    bytes.Write(buffer, 0, read);
                }
                var root = JsonNode.Parse(bytes.ToArray()) as JsonObject ?? throw new JsonException();
                var forecast = Normalize(root, Now);
                cachedKey = key;
                cached = forecast;
                expires = Now.AddMinutes(14);
                failureKey = null;
                return (JsonObject)forecast.DeepClone();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException or FormatException or ArgumentException or CaiyunWeatherException)
            {
                // Exceptions and upstream bodies can contain the credential-bearing URL. Never relay or log them.
                failure = ex is CaiyunWeatherException ? ex.Message : "Caiyun weather is unavailable. Check connectivity and API credentials.";
                failureKey = key;
                retryAt = Now.AddSeconds(30);
                throw new CaiyunWeatherException(failure);
            }
        }
        finally { gate.Release(); }
    }

    internal static string Sign(string token, string secret, string path, string query, string nonce, string timestamp)
    {
        var sortedQuery = string.Join('&', query.Split('&', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal));
        var input = Encoding.UTF8.GetBytes($"GET:{path}:{sortedQuery}:{token}:{nonce}:{timestamp}");
        return Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), input)).Replace('+', '-').Replace('/', '_');
    }

    private static double? Number(JsonNode? node)
    {
        if (node is JsonValue v && v.TryGetValue<double>(out var n) && double.IsFinite(n)) return n;
        return null;
    }
    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    private static IEnumerable<JsonObject> Rows(JsonNode? node) => node is JsonArray arr ? arr.OfType<JsonObject>() : [];
    private static string? DateKey(JsonNode? node)
    {
        var s = Text(node);
        return s is { Length: >= 10 }
            && DateOnly.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ? s : null;
    }
    private static Dictionary<string, JsonObject> ByTime(JsonNode? node, string property) =>
        Rows(node).Where(r => DateKey(r[property]) is not null).GroupBy(r => Text(r[property])!)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
    private static double? Probability(JsonNode? node) => Number(node) is { } n ? Math.Clamp(n, 0, 100) : null;
    internal static int WeatherCode(string? sky) => sky switch
    {
        "CLEAR_DAY" or "CLEAR_NIGHT" => 0,
        "PARTLY_CLOUDY_DAY" or "PARTLY_CLOUDY_NIGHT" => 2,
        "CLOUDY" => 3,
        "LIGHT_HAZE" or "MODERATE_HAZE" or "HEAVY_HAZE" => 4,
        "LIGHT_RAIN" => 61, "MODERATE_RAIN" => 63, "HEAVY_RAIN" or "STORM_RAIN" => 65,
        "FOG" => 45, "LIGHT_SNOW" => 71, "MODERATE_SNOW" => 73, "HEAVY_SNOW" or "STORM_SNOW" => 75,
        "DUST" => 6, "SAND" => 7, "WIND" => 18,
        _ => -1,
    };

    internal static JsonObject Normalize(JsonObject root, DateTimeOffset now)
    {
        if (Text(root["status"]) != "ok" || root["result"] is not JsonObject result
            || result["realtime"] is not JsonObject current || Text(current["status"]) != "ok"
            || Number(current["temperature"]) is not { } temperature)
            throw new CaiyunWeatherException("Caiyun returned no current weather. Check credentials, API permissions and quota.");
        var offset = Number(root["tzshift"]) is { } shift && Math.Abs(shift) <= 50_400 && shift % 60 == 0 ? TimeSpan.FromSeconds(shift) : TimeSpan.Zero;
        var localNow = now.ToOffset(offset);
        var dailySource = result["daily"] as JsonObject;
        var hourlySource = result["hourly"] as JsonObject;
        var astro = ByTime(dailySource?["astro"], "date");

        string? Solar(string date, string kind)
        {
            var row = astro.Values.FirstOrDefault(r => Text(r["date"])?.StartsWith(date[..10], StringComparison.Ordinal) == true);
            var time = Text(row?[kind]?["time"]);
            if (!TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var solar)) return null;
            return new DateTimeOffset(DateOnly.ParseExact(date[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture)
                .ToDateTime(solar), offset).ToString("yyyy-MM-dd'T'HH:mmzzz", CultureInfo.InvariantCulture);
        }
        int IsDay(string? sky, DateTimeOffset time)
        {
            if (sky?.EndsWith("_NIGHT", StringComparison.Ordinal) == true) return 0;
            if (sky?.EndsWith("_DAY", StringComparison.Ordinal) == true) return 1;
            var date = time.ToOffset(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var rise = Solar(date, "sunrise");
            var set = Solar(date, "sunset");
            if (rise is not null && set is not null)
                return time >= DateTimeOffset.Parse(rise, CultureInfo.InvariantCulture) && time < DateTimeOffset.Parse(set, CultureInfo.InvariantCulture) ? 1 : 0;
            return time.ToOffset(offset).Hour is >= 6 and < 18 ? 1 : 0;
        }

        var hourly = new JsonObject();
        foreach (var field in new[] { "time", "temperature_2m", "weather_code", "precipitation_probability", "is_day" }) hourly[field] = new JsonArray();
        var hourSky = ByTime(hourlySource?["skycon"], "datetime");
        var hourRain = ByTime(hourlySource?["precipitation"], "datetime");
        foreach (var row in Rows(hourlySource?["temperature"]).Take(168))
        {
            if (DateKey(row["datetime"]) is not { } date || Number(row["value"]) is not { } value) continue;
            var sky = Text(hourSky.GetValueOrDefault(date)?["value"]);
            hourly["time"]!.AsArray().Add(date);
            hourly["temperature_2m"]!.AsArray().Add(value);
            hourly["weather_code"]!.AsArray().Add(WeatherCode(sky));
            hourly["precipitation_probability"]!.AsArray().Add(Probability(hourRain.GetValueOrDefault(date)?["probability"]));
            hourly["is_day"]!.AsArray().Add(IsDay(sky, DateTimeOffset.Parse(date, CultureInfo.InvariantCulture)));
        }
        var daily = new JsonObject();
        foreach (var field in new[] { "time", "temperature_2m_max", "temperature_2m_min", "weather_code", "precipitation_probability_max", "sunrise", "sunset", "daylight_duration" }) daily[field] = new JsonArray();
        var daySky = ByTime(dailySource?["skycon"], "date");
        var dayRain = ByTime(dailySource?["precipitation"], "date");
        var detailFields = new[] { "temperature", "precipitation", "wind", "skycon", "humidity", "cloudrate", "pressure", "visibility" };
        var detailSources = (from field in detailFields
                             from suffix in new[] { "", "_08h_20h", "_20h_32h" }
                             select field + suffix).ToDictionary(field => field, field => ByTime(dailySource?[field], "date"));
        JsonObject Stats(JsonObject? source, double scale = 1, bool percent = false) => new(
            new[] { "min", "max", "avg" }.Select(field => new KeyValuePair<string, JsonNode?>(field,
                Number(source?[field]) is { } n ? JsonValue.Create(percent ? Math.Clamp(n * scale, 0, 100) : n * scale) : null)));
        JsonObject Part(string date, string suffix)
        {
            JsonObject? Source(string field) => detailSources[field + suffix].GetValueOrDefault(date);
            var rain = Source("precipitation");
            var wind = Source("wind");
            var winds = new JsonObject();
            foreach (var field in new[] { "min", "max", "avg" })
                winds[field] = new JsonObject { ["speed"] = Number(wind?[field]?["speed"]), ["direction"] = Number(wind?[field]?["direction"]) };
            var precipitation = Stats(rain);
            precipitation["probability"] = Probability(rain?["probability"]);
            return new JsonObject
            {
                ["temperature"] = Stats(Source("temperature")), ["precipitation"] = precipitation, ["wind"] = winds,
                ["weather_code"] = WeatherCode(Text(Source("skycon")?["value"])),
                ["humidity"] = Stats(Source("humidity"), 100, true), ["cloudrate"] = Stats(Source("cloudrate"), 100, true),
                ["pressure"] = Stats(Source("pressure"), 0.01), ["visibility"] = Stats(Source("visibility")),
            };
        }
        daily["caiyun_details"] = new JsonArray();
        foreach (var row in Rows(dailySource?["temperature"]).Take(3))
        {
            if (DateKey(row["date"]) is not { } date || Number(row["max"]) is not { } high || Number(row["min"]) is not { } low) continue;
            var rise = Solar(date, "sunrise");
            var set = Solar(date, "sunset");
            daily["time"]!.AsArray().Add(date[..10]);
            daily["temperature_2m_max"]!.AsArray().Add(high);
            daily["temperature_2m_min"]!.AsArray().Add(low);
            daily["caiyun_details"]!.AsArray().Add(new JsonObject
            {
                ["all"] = Part(date, ""), ["day"] = Part(date, "_08h_20h"), ["night"] = Part(date, "_20h_32h"),
            });
            daily["weather_code"]!.AsArray().Add(WeatherCode(Text(daySky.GetValueOrDefault(date)?["value"])));
            daily["precipitation_probability_max"]!.AsArray().Add(Probability(dayRain.GetValueOrDefault(date)?["probability"]));
            daily["sunrise"]!.AsArray().Add(rise);
            daily["sunset"]!.AsArray().Add(set);
            daily["daylight_duration"]!.AsArray().Add(rise is not null && set is not null
                ? (DateTimeOffset.Parse(set, CultureInfo.InvariantCulture) - DateTimeOffset.Parse(rise, CultureInfo.InvariantCulture)).TotalSeconds : (double?)null);
        }
        // Caiyun's life_index.ultraviolet is a category, not the numeric UV index Open-Meteo provides: leave it absent.
        return new JsonObject
        {
            ["provider"] = "caiyun", ["timezone"] = Text(root["timezone"]), ["utc_offset_seconds"] = offset.TotalSeconds,
            ["current"] = new JsonObject
            {
                ["time"] = localNow.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture),
                ["temperature_2m"] = temperature,
                ["apparent_temperature"] = Number(current["apparent_temperature"]),
                ["relative_humidity_2m"] = Number(current["humidity"]) is { } humidity ? Math.Clamp(humidity * 100, 0, 100) : null,
                ["weather_code"] = WeatherCode(Text(current["skycon"])),
                ["is_day"] = IsDay(Text(current["skycon"]), localNow),
            },
            ["hourly"] = hourly, ["daily"] = daily,
        };
    }

    // The existing city search supplies WGS84. Caiyun v2.6 expects GCJ-02 in mainland China, WGS84 elsewhere.
    // Exclude Hong Kong, Macao and Taiwan; the conversion is the standard approximate GCJ-02 forward transform.
    internal static (double Lon, double Lat) CaiyunCoordinates(double lon, double lat)
    {
        if (lon is < 72.004 or > 137.8347 || lat is < 0.8293 or > 55.8271
            || (lon is >= 119.3 and <= 122.2 && lat is >= 21.8 and <= 25.5)
            || (lon is >= 113.8 and <= 114.5 && lat is >= 22.1 and <= 22.6)
            || (lon is >= 113.5 and <= 113.7 && lat is >= 22.05 and <= 22.25)) return (lon, lat);
        var x = lon - 105; var y = lat - 35;
        var dlat = -100 + 2 * x + 3 * y + 0.2 * y * y + 0.1 * x * y + 0.2 * Math.Sqrt(Math.Abs(x));
        dlat += (20 * Math.Sin(6 * x * Math.PI) + 20 * Math.Sin(2 * x * Math.PI)) * 2 / 3;
        dlat += (20 * Math.Sin(y * Math.PI) + 40 * Math.Sin(y / 3 * Math.PI)) * 2 / 3;
        dlat += (160 * Math.Sin(y / 12 * Math.PI) + 320 * Math.Sin(y * Math.PI / 30)) * 2 / 3;
        var dlon = 300 + x + 2 * y + 0.1 * x * x + 0.1 * x * y + 0.1 * Math.Sqrt(Math.Abs(x));
        dlon += (20 * Math.Sin(6 * x * Math.PI) + 20 * Math.Sin(2 * x * Math.PI)) * 2 / 3;
        dlon += (20 * Math.Sin(x * Math.PI) + 40 * Math.Sin(x / 3 * Math.PI)) * 2 / 3;
        dlon += (150 * Math.Sin(x / 12 * Math.PI) + 300 * Math.Sin(x / 30 * Math.PI)) * 2 / 3;
        var rad = lat / 180 * Math.PI; var sin = Math.Sin(rad);
        var magic = 1 - 0.00669342162296594323 * sin * sin; var sqrt = Math.Sqrt(magic);
        dlat = dlat * 180 / ((6378245 * (1 - 0.00669342162296594323)) / (magic * sqrt) * Math.PI);
        dlon = dlon * 180 / (6378245 / sqrt * Math.Cos(rad) * Math.PI);
        return (lon + dlon, lat + dlat);
    }
}
