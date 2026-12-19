using System.Globalization;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// The optional Caiyun source for the panel's weather widgets. The token stays on this computer: the phone asks this
/// endpoint for a forecast for the one place in the settings, and gets the same shape Open-Meteo returns, so all the
/// existing weather, forecast, sun and clock widgets work without a second implementation.
/// </summary>
public static class CaiyunWeather
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(8),
        AutomaticDecompression = System.Net.DecompressionMethods.All,
    })
    {
        Timeout = TimeSpan.FromSeconds(12),
    };

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(3);
    private static string? _cacheKey, _cache;
    private static DateTimeOffset _cacheAt;

    public static async Task<IResult> FetchAsync(WeatherConfig weather, CancellationToken ct)
    {
        if (!string.Equals(weather.Source, "caiyun", StringComparison.OrdinalIgnoreCase))
            return Results.BadRequest(new { error = "Weather source is not Caiyun" });

        var token = (weather.Token ?? "").Trim();
        if (token.Length == 0)
            return Results.BadRequest(new { error = "Caiyun token is missing" });

        var lat = weather.Lat.ToString("R", CultureInfo.InvariantCulture);
        var lon = weather.Lon.ToString("R", CultureInfo.InvariantCulture);
        var key = $"{token}|{lat}|{lon}";

        await Gate.WaitAsync(ct);
        try
        {
            if (_cache is not null && _cacheKey == key && DateTimeOffset.UtcNow - _cacheAt < CacheTime)
                return Results.Content(_cache, "application/json; charset=utf-8");
        }
        finally { Gate.Release(); }

        string body;
        try
        {
            // Caiyun takes longitude first, then latitude. The token is in the path: never log this URL.
            var url = $"https://api.caiyunapp.com/v2.6/{Uri.EscapeDataString(token)}/{lon},{lat}/weather" +
                      "?alert=false&dailysteps=7&hourlysteps=24&lang=zh_CN&unit=metric";
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd($"PhoneBox/{AppPaths.Version} (+https://github.com/ersinkoc/phonebox)");
            using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!resp.IsSuccessStatusCode)
                return Results.Json(new { error = "Caiyun weather unavailable" }, statusCode: StatusCodes.Status502BadGateway);
            body = await resp.Content.ReadAsStringAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Results.Json(new { error = "Caiyun weather timed out" }, statusCode: StatusCodes.Status504GatewayTimeout);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return Results.Json(new { error = "Caiyun weather unavailable" }, statusCode: StatusCodes.Status502BadGateway);
        }

        string? normalized;
        try { normalized = Normalize(body); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            normalized = null;
        }
        if (normalized is null)
            return Results.Json(new { error = "Caiyun returned an unexpected response" }, statusCode: StatusCodes.Status502BadGateway);

        await Gate.WaitAsync(ct);
        try
        {
            _cacheKey = key;
            _cache = normalized;
            _cacheAt = DateTimeOffset.UtcNow;
        }
        finally { Gate.Release(); }
        return Results.Content(normalized, "application/json; charset=utf-8");
    }

    internal static string? Normalize(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || Str(root, "status") != "ok") return null;
        if (!root.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object) return null;
        if (!result.TryGetProperty("realtime", out var realtime) || realtime.ValueKind != JsonValueKind.Object) return null;

        var tz = Number(root, "tzshift") ?? 0;
        var server = Number(root, "server_time") ?? 0;
        var currentTime = DateTimeOffset.FromUnixTimeSeconds((long)server)
            .ToOffset(TimeSpan.FromSeconds(tz))
            .ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

        var rtSky = MapSkycon(Str(realtime, "skycon"));
        var temperature = Number(realtime, "temperature");
        var humidity = Number(realtime, "humidity");
        var current = new Dictionary<string, object?>
        {
            ["time"] = currentTime,
            ["temperature_2m"] = temperature,
            ["apparent_temperature"] = Number(realtime, "apparent_temperature") ?? temperature,
            ["relative_humidity_2m"] = humidity * 100,
            ["weather_code"] = rtSky.Code,
            ["is_day"] = rtSky.IsDay,
        };

        var hourly = result.TryGetProperty("hourly", out var hourlyEl) && hourlyEl.ValueKind == JsonValueKind.Object ? hourlyEl : default;
        var hTemp = Arr(hourly, "temperature");
        var hSky = Arr(hourly, "skycon");
        var hPrecip = Arr(hourly, "precipitation");
        var hn = hTemp.Count > 0 ? hTemp.Count : hSky.Count;
        var hTimes = new List<string>();
        var hTemps = new List<double?>();
        var hCodes = new List<int>();
        var hDays = new List<int>();
        var hRain = new List<double?>();
        for (var i = 0; i < hn; i++)
        {
            var temp = Item(hTemp, i);
            var sky = Item(hSky, i);
            var rain = Item(hPrecip, i);
            var shortTime = ShortTime(temp ?? sky);
            if (shortTime is null) continue;
            var map = MapSkycon(sky is { } s ? Str(s, "value") : null);
            hTimes.Add(shortTime);
            hTemps.Add(Num(temp, "value"));
            hCodes.Add(map.Code);
            hDays.Add(map.IsDay);
            hRain.Add(rain is { } r ? Number(r, "probability") : null);
        }

        var daily = result.TryGetProperty("daily", out var dailyEl) && dailyEl.ValueKind == JsonValueKind.Object ? dailyEl : default;
        var dTemp = Arr(daily, "temperature");
        var dSky = Arr(daily, "skycon");
        var dPrecip = Arr(daily, "precipitation");
        var dAstro = Arr(daily, "astro");
        var dn = dTemp.Count > 0 ? dTemp.Count : dSky.Count;
        var dTimes = new List<string>();
        var dMax = new List<double?>();
        var dMin = new List<double?>();
        var dCodes = new List<int>();
        var dRain = new List<double?>();
        var dSunrise = new List<string?>();
        var dSunset = new List<string?>();
        var dDaylight = new List<double?>();
        for (var i = 0; i < dn; i++)
        {
            var temp = Item(dTemp, i);
            var sky = Item(dSky, i);
            var rain = Item(dPrecip, i);
            var astro = Item(dAstro, i);
            var date = ShortDate(temp ?? sky);
            if (date is null) continue;
            var map = MapSkycon(sky is { } s ? Str(s, "value") : null);
            dTimes.Add(date);
            dMax.Add(Num(temp, "max"));
            dMin.Add(Num(temp, "min"));
            dCodes.Add(map.Code);
            dRain.Add(rain is { } r ? Number(r, "probability") : null);
            var rise = Combine(date, NestedTime(astro, "sunrise"));
            var set = Combine(date, NestedTime(astro, "sunset"));
            dSunrise.Add(rise);
            dSunset.Add(set);
            dDaylight.Add(Duration(rise, set));
        }

        var hourlyObj = new Dictionary<string, object?>
        {
            ["time"] = hTimes,
            ["temperature_2m"] = hTemps,
            ["weather_code"] = hCodes,
            ["precipitation_probability"] = hRain,
            ["is_day"] = hDays,
        };
        var dailyObj = new Dictionary<string, object?>
        {
            ["time"] = dTimes,
            ["weather_code"] = dCodes,
            ["temperature_2m_max"] = dMax,
            ["temperature_2m_min"] = dMin,
            ["precipitation_probability_max"] = dRain,
            ["sunrise"] = dSunrise,
            ["sunset"] = dSunset,
            ["daylight_duration"] = dDaylight,
        };
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["current"] = current,
            ["hourly"] = hourlyObj,
            ["daily"] = dailyObj,
        });
    }

    private static (int Code, int IsDay) MapSkycon(string? skycon) => (skycon ?? "").ToUpperInvariant() switch
    {
        "CLEAR_DAY" => (0, 1),
        "CLEAR_NIGHT" => (0, 0),
        "PARTLY_CLOUDY_DAY" => (2, 1),
        "PARTLY_CLOUDY_NIGHT" => (2, 0),
        "CLOUDY" => (3, 1),
        "LIGHT_HAZE" or "MODERATE_HAZE" or "HEAVY_HAZE" or "FOG" or "DUST" or "SAND" => (45, 1),
        "LIGHT_RAIN" => (61, 1),
        "MODERATE_RAIN" => (63, 1),
        "HEAVY_RAIN" => (65, 1),
        "STORM_RAIN" => (82, 1),
        "LIGHT_SNOW" => (71, 1),
        "MODERATE_SNOW" => (73, 1),
        "HEAVY_SNOW" => (75, 1),
        "STORM_SNOW" => (86, 1),
        "WIND" => (3, 1),
        _ => (3, 1),
    };

    private static List<JsonElement> Arr(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToList() : [];

    private static JsonElement? Item(List<JsonElement> items, int i) => i >= 0 && i < items.Count ? items[i] : null;

    private static double? Num(JsonElement? item, string name) => item is { } e ? Number(e, name) : null;

    private static string? Str(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double? Number(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) ? number : null;

    private static string? ShortTime(JsonElement? entry)
    {
        if (entry is not { } e) return null;
        var text = Str(e, "datetime");
        return text is { Length: >= 16 } ? text[..16] : text;
    }

    private static string? ShortDate(JsonElement? entry)
    {
        if (entry is not { } e) return null;
        var text = Str(e, "date") ?? Str(e, "datetime");
        return text is { Length: >= 10 } ? text[..10] : text;
    }

    private static string? NestedTime(JsonElement? astro, string name)
    {
        if (astro is not { } a || !a.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Object) return null;
        return Str(value, "time");
    }

    private static string? Combine(string date, string? time) =>
        time is { Length: >= 5 } ? $"{date}T{time[..5]}" : null;

    private static double? Duration(string? rise, string? set)
    {
        if (rise is null || set is null) return null;
        if (!DateTime.TryParse(rise, CultureInfo.InvariantCulture, DateTimeStyles.None, out var r)
            || !DateTime.TryParse(set, CultureInfo.InvariantCulture, DateTimeStyles.None, out var s)) return null;
        return (s - r).TotalSeconds;
    }
}
