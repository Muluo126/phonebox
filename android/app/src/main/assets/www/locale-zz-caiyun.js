// Settings › Weather: the Caiyun weather source and its token (the token is handled by the agent, never by a widget).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": { "strings": {
    "s.weather.source": "Weather source",
    "s.weather.sourceOpenMeteo": "Open-Meteo (phone)",
    "s.weather.sourceCaiyun": "Caiyun Weather (computer)",
    "s.weather.caiyunToken": "Caiyun API token",
    "s.weather.caiyunTokenPlaceholder": "Paste the Caiyun token",
    "s.weather.caiyunHint": "Caiyun forecasts are fetched by this computer; the token stays here. Save, then reopen the phone panel."
  } },
  "zh": { "strings": {
    "s.weather.source": "天气源",
    "s.weather.sourceOpenMeteo": "Open-Meteo（手机直连）",
    "s.weather.sourceCaiyun": "彩云天气（电脑获取）",
    "s.weather.caiyunToken": "彩云天气 API Token",
    "s.weather.caiyunTokenPlaceholder": "粘贴彩云天气 Token",
    "s.weather.caiyunHint": "彩云天气由电脑端获取，Token 只保存在电脑上。保存后重新打开手机面板。"
  } },
  "zh-Hant": { "strings": {
    "s.weather.source": "天氣來源",
    "s.weather.sourceOpenMeteo": "Open-Meteo（手機直連）",
    "s.weather.sourceCaiyun": "彩雲天氣（電腦取得）",
    "s.weather.caiyunToken": "彩雲天氣 API Token",
    "s.weather.caiyunTokenPlaceholder": "貼上彩雲天氣 Token",
    "s.weather.caiyunHint": "彩雲天氣由電腦端取得，Token 只保存在電腦上。儲存後重新開啟手機面板。"
  } }
}));
