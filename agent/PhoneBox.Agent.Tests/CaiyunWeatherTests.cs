using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

public class CaiyunWeatherTests
{
    private const string Sample = """
    {
      "status":"ok","api_version":"v2.6","api_status":"active","tzshift":28800,"server_time":1797663600,
      "result":{
        "realtime":{"temperature":21.5,"apparent_temperature":20.1,"humidity":0.5,"skycon":"PARTLY_CLOUDY_DAY"},
        "hourly":{
          "temperature":[{"datetime":"2026-12-19T15:00+08:00","value":21.5},{"datetime":"2026-12-19T16:00+08:00","value":22}],
          "skycon":[{"datetime":"2026-12-19T15:00+08:00","value":"PARTLY_CLOUDY_DAY"},{"datetime":"2026-12-19T16:00+08:00","value":"CLEAR_NIGHT"}],
          "precipitation":[{"datetime":"2026-12-19T15:00+08:00","value":0,"probability":10},{"datetime":"2026-12-19T16:00+08:00","value":0,"probability":20}]
        },
        "daily":{
          "temperature":[{"date":"2026-12-19T00:00+08:00","max":24,"min":15,"avg":19}],
          "skycon":[{"date":"2026-12-19T00:00+08:00","value":"CLOUDY"}],
          "precipitation":[{"date":"2026-12-19T00:00+08:00","max":0,"min":0,"avg":0,"probability":35}],
          "astro":[{"date":"2026-12-19T00:00+08:00","sunrise":{"time":"07:01"},"sunset":{"time":"17:00"}}]
        }
      }
    }
    """;

    [Fact(DisplayName = "Caiyun is normalized into the Open-Meteo shape every weather widget reads")]
    public void NormalizeMatchesTheOpenMeteoShape()
    {
        var json = CaiyunWeather.Normalize(Sample);
        Assert.NotNull(json);
        using var doc = JsonDocument.Parse(json!);
        var root = doc.RootElement;
        Assert.Equal(21.5, root.GetProperty("current").GetProperty("temperature_2m").GetDouble());
        Assert.Equal(50, root.GetProperty("current").GetProperty("relative_humidity_2m").GetDouble());
        Assert.Equal(2, root.GetProperty("current").GetProperty("weather_code").GetInt32());
        Assert.Equal(1, root.GetProperty("current").GetProperty("is_day").GetInt32());
        Assert.Equal("2026-12-19T15:00", root.GetProperty("current").GetProperty("time").GetString());
        Assert.Equal("2026-12-19T15:00", root.GetProperty("hourly").GetProperty("time")[0].GetString());
        Assert.Equal(0, root.GetProperty("hourly").GetProperty("is_day")[1].GetInt32());
        Assert.Equal(20, root.GetProperty("hourly").GetProperty("precipitation_probability")[1].GetDouble());
        Assert.Equal(24, root.GetProperty("daily").GetProperty("temperature_2m_max")[0].GetDouble());
        Assert.Equal(15, root.GetProperty("daily").GetProperty("temperature_2m_min")[0].GetDouble());
        Assert.Equal(35, root.GetProperty("daily").GetProperty("precipitation_probability_max")[0].GetDouble());
        Assert.Equal("2026-12-19T07:01", root.GetProperty("daily").GetProperty("sunrise")[0].GetString());
        Assert.Equal("2026-12-19T17:00", root.GetProperty("daily").GetProperty("sunset")[0].GetString());
        Assert.Equal(35940, root.GetProperty("daily").GetProperty("daylight_duration")[0].GetDouble());
    }

    [Fact(DisplayName = "a failed Caiyun answer is not treated as a forecast")]
    public void FailedAnswerIsRejected()
    {
        Assert.Null(CaiyunWeather.Normalize("""{"status":"failed","error":"token is invalid"}"""));
        Assert.Null(CaiyunWeather.Normalize("""{"status":"ok","result":{}}"""));
    }
}
