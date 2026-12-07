using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using PhoneBox.Agent;
using Xunit;

public class CaiyunWeatherTests
{
    private const string Fixture = """
    {
      "status":"ok","timezone":"Asia/Shanghai","tzshift":28800,
      "result":{
        "realtime":{"status":"ok","temperature":22.4,"apparent_temperature":24.2,"humidity":0.83,"skycon":"CLOUDY"},
        "hourly":{"status":"ok",
          "temperature":[{"datetime":"2026-12-07T08:00+08:00","value":21},{"datetime":"2026-12-07T20:00+08:00","value":18}],
          "skycon":[{"datetime":"2026-12-07T20:00+08:00","value":"CLEAR_NIGHT"},{"datetime":"2026-12-07T08:00+08:00","value":"LIGHT_RAIN"}],
          "precipitation":[{"datetime":"2026-12-07T20:00+08:00","probability":0},{"datetime":"2026-12-07T08:00+08:00","probability":65}]
        },
        "daily":{"status":"ok",
          "temperature":[{"date":"2026-12-07T00:00+08:00","min":16,"max":24},{"date":"2026-12-08T00:00+08:00","min":17,"max":25}],
          "skycon":[{"date":"2026-12-08T00:00+08:00","value":"CLEAR_DAY"},{"date":"2026-12-07T00:00+08:00","value":"MODERATE_RAIN"}],
          "precipitation":[{"date":"2026-12-07T00:00+08:00","probability":80}],
          "astro":[{"date":"2026-12-07T00:00+08:00","sunrise":{"time":"06:30"},"sunset":{"time":"17:30"}}],
          "life_index":{"ultraviolet":[{"date":"2026-12-07T00:00+08:00","index":"3","desc":"moderate"}]}
        }
      }
    }
    """;
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-07T08:00:00+08:00");
    private static WeatherConfig Config(string key = "private-key") => new() { Provider = "caiyun", CaiyunToken = key, Lat = 26.077, Lon = 119.292 };
    private static JsonObject Data() => JsonNode.Parse(Fixture)!.AsObject();

    [Fact]
    public void ConvertsUnitsAndAlignsForecastFieldsByTimestamp()
    {
        var w = CaiyunWeather.Normalize(Data(), Now);
        Assert.Equal(83, w["current"]!["relative_humidity_2m"]!.GetValue<double>());
        Assert.Equal(24.2, w["current"]!["apparent_temperature"]!.GetValue<double>());
        Assert.Equal(1, w["current"]!["is_day"]!.GetValue<int>());
        Assert.Equal(61, w["hourly"]!["weather_code"]![0]!.GetValue<int>());
        Assert.Equal(65, w["hourly"]!["precipitation_probability"]![0]!.GetValue<double>());
        Assert.Equal(0, w["hourly"]!["is_day"]![1]!.GetValue<int>());
        Assert.Equal(63, w["daily"]!["weather_code"]![0]!.GetValue<int>());
        Assert.Equal(0, w["daily"]!["weather_code"]![1]!.GetValue<int>());
        Assert.Equal(80, w["daily"]!["precipitation_probability_max"]![0]!.GetValue<double>());
        Assert.Null(w["daily"]!["precipitation_probability_max"]![1]);
        Assert.Equal("2026-12-07T06:30+08:00", w["daily"]!["sunrise"]![0]!.GetValue<string>());
        Assert.Equal(39_600, w["daily"]!["daylight_duration"]![0]!.GetValue<double>());
        Assert.Null(w["daily"]!["sunrise"]![1]);
        Assert.Null(w["daily"]!["uv_index_max"]); // a UV severity grade must not masquerade as a measured index
    }

    [Fact]
    public void DailyDetailsKeepDayNightStatisticsAlignedAndDoNotInventPeriodHumidity()
    {
        var data = Data();
        var daily = data["result"]!["daily"]!.AsObject();
        daily["temperature"]![0]!["avg"] = 20;
        daily["temperature_08h_20h"] = JsonNode.Parse("""
            [{"date":"2026-12-08T00:00+08:00","min":19,"max":26,"avg":23},
             {"date":"2026-12-07T00:00+08:00","min":18,"max":24,"avg":21}]
            """);
        daily["temperature_20h_32h"] = JsonNode.Parse("""
            [{"date":"2026-12-07T00:00+08:00","min":16,"max":19,"avg":17.5}]
            """);
        daily["precipitation_08h_20h"] = JsonNode.Parse("""
            [{"date":"2026-12-07T00:00+08:00","min":0,"max":1.5,"avg":0.2,"probability":65}]
            """);
        daily["wind_20h_32h"] = JsonNode.Parse("""
            [{"date":"2026-12-07T00:00+08:00","min":{"speed":3,"direction":15},
              "max":{"speed":18,"direction":60},"avg":{"speed":9,"direction":30}}]
            """);
        daily["humidity"] = JsonNode.Parse("""
            [{"date":"2026-12-07T00:00+08:00","min":0.6,"max":0.9,"avg":0.8}]
            """);
        daily["pressure"] = JsonNode.Parse("""
            [{"date":"2026-12-07T00:00+08:00","min":100000,"max":102000,"avg":101325}]
            """);
        var details = CaiyunWeather.Normalize(JsonNode.Parse(data.ToJsonString())!.AsObject(), Now)["daily"]!["caiyun_details"]!.AsArray();
        Assert.Equal(2, details.Count);
        Assert.Equal(20, details[0]!["all"]!["temperature"]!["avg"]!.GetValue<double>());
        Assert.Equal(21, details[0]!["day"]!["temperature"]!["avg"]!.GetValue<double>());
        Assert.Equal(23, details[1]!["day"]!["temperature"]!["avg"]!.GetValue<double>());
        Assert.Equal(17.5, details[0]!["night"]!["temperature"]!["avg"]!.GetValue<double>());
        Assert.Equal(0.2, details[0]!["day"]!["precipitation"]!["avg"]!.GetValue<double>()); // mm/h, not a daily total
        Assert.Equal(65, details[0]!["day"]!["precipitation"]!["probability"]!.GetValue<double>());
        Assert.Equal(9, details[0]!["night"]!["wind"]!["avg"]!["speed"]!.GetValue<double>()); // km/h
        Assert.Equal(30, details[0]!["night"]!["wind"]!["avg"]!["direction"]!.GetValue<double>());
        Assert.Equal(80, details[0]!["all"]!["humidity"]!["avg"]!.GetValue<double>());
        Assert.Equal(1013.25, details[0]!["all"]!["pressure"]!["avg"]!.GetValue<double>());
        Assert.Null(details[0]!["night"]!["humidity"]!["avg"]);
        Assert.Null(details[1]!["night"]!["temperature"]!["avg"]);
    }

    [Fact]
    public void CaiyunDailyForecastIsLimitedToThreeDaysEvenWithLongerPlan()
    {
        var data = Data();
        data["result"]!["daily"]!["temperature"] = new JsonArray(Enumerable.Range(7, 7).Select(day => (JsonNode)new JsonObject
        {
            ["date"] = $"2026-12-{day:00}T00:00+08:00", ["min"] = 16, ["max"] = 24, ["avg"] = 20,
        }).ToArray());
        var daily = CaiyunWeather.Normalize(JsonNode.Parse(data.ToJsonString())!.AsObject(), Now)["daily"]!;
        Assert.Equal(3, daily["time"]!.AsArray().Count);
        Assert.Equal(3, daily["caiyun_details"]!.AsArray().Count);
    }

    [Fact]
    public void OptionalForecastsAndHumidityCanBeAbsent()
    {
        var data = Data(); var r = data["result"]!.AsObject();
        r.Remove("daily"); r.Remove("hourly"); r["realtime"]!.AsObject().Remove("humidity");
        var w = CaiyunWeather.Normalize(data, Now);
        Assert.Null(w["current"]!["relative_humidity_2m"]);
        Assert.Empty(w["daily"]!["time"]!.AsArray());
        Assert.Empty(w["hourly"]!["time"]!.AsArray());
    }

    [Theory]
    [InlineData("LIGHT_HAZE", 4)] [InlineData("DUST", 6)] [InlineData("SAND", 7)] [InlineData("WIND", 18)]
    [InlineData("STORM_SNOW", 75)] [InlineData("STORM_RAIN", 65)] [InlineData("NEW_UNKNOWN_CODE", -1)]
    public void PreservesDistinctWeatherConditions(string sky, int expected) => Assert.Equal(expected, CaiyunWeather.WeatherCode(sky));

    [Fact]
    public void SignatureMatchesCaiyunsPublishedAuthenticationExample() => Assert.Equal(
        "KfHsk3z2XfX6Yxox4Uf_VgyM0wHk6bWEyRqZ9QOJUYw=",
        CaiyunWeather.Sign("your_app_key", "your_app_secret", "/v2.6/your_app_key/116.3176,39.9760/weather",
            "hourlysteps=24&dailysteps=1&alert=true", "0195c68a-42e7-7243-bff2-ac97a78b837d", "1742791910"));

    [Fact]
    public async Task CachesAcrossPhonesAndInvalidatesOnLocationOrCredentialChange()
    {
        var now = Now; var calls = 0;
        using var client = new HttpClient(new Handler(async request =>
        {
            Interlocked.Increment(ref calls);
            Assert.Equal("api.caiyunapp.com", request.RequestUri!.Host);
            Assert.Contains("/119.", request.RequestUri.AbsolutePath); // longitude first
            Assert.True(request.Headers.Contains("x-cy-signature"));
            Assert.Contains("dailysteps=3", request.RequestUri.Query);
            await Task.Delay(10);
            return new(HttpStatusCode.OK) { Content = new StringContent(Fixture) };
        }));
        var service = new CaiyunWeather(client, () => now);
        var cfg = Config(); cfg.CaiyunSecret = "private-secret";
        var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => service.GetAsync(cfg, default)));
        Assert.Equal(1, calls);
        responses[0]["current"]!["temperature_2m"] = 999;
        Assert.Equal(22.4, (await service.GetAsync(cfg, default))["current"]!["temperature_2m"]!.GetValue<double>());
        cfg.Lat += 0.01; await service.GetAsync(cfg, default); Assert.Equal(2, calls);
        cfg.CaiyunToken = "another-key"; await service.GetAsync(cfg, default); Assert.Equal(3, calls);
        now += TimeSpan.FromMinutes(15); await service.GetAsync(cfg, default); Assert.Equal(4, calls);
    }

    [Fact]
    public async Task NetworkErrorsNeverExposeTheCredentialBearingUrlAndAreThrottled()
    {
        var calls = 0;
        using var client = new HttpClient(new Handler(_ =>
        {
            calls++;
            throw new HttpRequestException("https://api.caiyunapp.com/v2.6/private-key/0,0/weather private-secret");
        }));
        var service = new CaiyunWeather(client, () => Now);
        for (var i = 0; i < 2; i++)
        {
            var ex = await Assert.ThrowsAsync<CaiyunWeatherException>(() => service.GetAsync(Config(), default));
            Assert.DoesNotContain("private-key", ex.Message); Assert.DoesNotContain("private-secret", ex.Message);
        }
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task MissingCredentialsOrWrongProviderNeverContactCaiyun()
    {
        using var client = new HttpClient(new Handler(_ => throw new Exception("Must not contact the service")));
        var service = new CaiyunWeather(client);
        await Assert.ThrowsAsync<CaiyunWeatherException>(() => service.GetAsync(new WeatherConfig(), default));
        await Assert.ThrowsAsync<CaiyunWeatherException>(() => service.GetAsync(new WeatherConfig { Provider = "caiyun" }, default));
        await Assert.ThrowsAsync<CaiyunWeatherException>(() => service.GetAsync(Config("bad/key"), default));
    }

    [Fact]
    public void CredentialsAreWriteOnlyAndNeverPartOfThePhoneConfig()
    {
        var cfg = new AgentConfig { Weather = Config() }; cfg.Weather.CaiyunSecret = "private-secret";
        var phone = JsonSerializer.Serialize(cfg.ToPublic(), ConfigStore.WriteOpts);
        Assert.DoesNotContain("private-key", phone); Assert.DoesNotContain("private-secret", phone);
        Assert.DoesNotContain("caiyunToken", phone); Assert.Contains("caiyun", phone);
        var settings = JsonSerializer.SerializeToNode(cfg, ConfigStore.WriteOpts)!.AsObject(); WeatherConfig.Redact(settings);
        Assert.True(settings["weather"]!["caiyunTokenSet"]!.GetValue<bool>());
        Assert.True(settings["weather"]!["caiyunSecretSet"]!.GetValue<bool>());
        Assert.DoesNotContain("private-", settings.ToJsonString());
        var proposed = JsonSerializer.Deserialize<AgentConfig>(settings.ToJsonString(), ConfigStore.ReadOpts)!;
        Assert.True(ConfigStore.KeepWriteOnly(proposed, cfg));
        Assert.Equal("private-key", proposed.Weather.CaiyunToken); Assert.Equal("private-secret", proposed.Weather.CaiyunSecret);
        var changed = Config("different-key"); WeatherConfig.KeepCredentials(changed, cfg.Weather); Assert.Null(changed.CaiyunSecret);
        var removed = Config(""); removed.CaiyunSecret = ""; WeatherConfig.KeepCredentials(removed, cfg.Weather);
        Assert.Equal("", removed.CaiyunToken); Assert.Equal("", removed.CaiyunSecret);
    }

    [Fact]
    public void PairedPhonesMayReadWeatherButCannotTestCredentials()
    {
        Assert.True(Lan.AllowedOverLan("/api/weather"));
        Assert.False(Lan.AllowedOverLan("/api/weather/test"));
        Assert.False(Lan.AllowedOverLan("/api/weather/other"));
    }

    [Theory]
    [InlineData(24.745, 59.437)] [InlineData(121.56, 25.03)] [InlineData(114.17, 22.32)] [InlineData(113.55, 22.2)]
    public void LeavesNonMainlandCoordinatesUnchanged(double lon, double lat) => Assert.Equal((lon, lat), CaiyunWeather.CaiyunCoordinates(lon, lat));

    [Fact]
    public void ConvertsFuzhouCitySearchCoordinatesBeforeRequestingCaiyun()
    {
        var (lon, lat) = CaiyunWeather.CaiyunCoordinates(119.292, 26.077);
        Assert.InRange(lon, 119.295, 119.298); Assert.InRange(lat, 26.073, 26.076);
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }
}
