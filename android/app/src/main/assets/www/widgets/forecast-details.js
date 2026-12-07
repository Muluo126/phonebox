import { h, t, wxDeg, wxIcon, emo, icon } from '../main.js';

const percent = value => typeof value === 'number' && Number.isFinite(value)
  ? `${Math.round(Math.max(0, Math.min(100, value)))}%` : '—';

/** Four rows per day: date/weather, temperatures, humidity, rain probability. */
export function forecastDay(daily, i, day) {
  // The fallback also supports an agent from before daily humidity used the shared forecast schema.
  const humidity = daily.relative_humidity_2m_mean?.[i] ?? daily.caiyun_details?.[i]?.all?.humidity?.avg;
  const rain = daily.precipitation_probability_max?.[i];
  const humidityRow = h('span', 'fc-humidity', icon('droplet', 's'), h('span', null, percent(humidity)));
  humidityRow.setAttribute('aria-label', `${t('fc.humidity')} ${percent(humidity)}`);
  const rainRow = h('span', 'fc-r', icon('umbrella', 's'), h('span', null, percent(rain)));
  rainRow.setAttribute('aria-label', `${t('fc.rainChance')} ${percent(rain)}`);
  return h('div', 'fc-i',
    h('div', 'fc-day-weather', h('span', 'fc-t', day), h('span', 'fc-ic', emo(wxIcon(daily.weather_code?.[i])))),
    h('span', 'fc-v', wxDeg(daily.temperature_2m_max[i]) + '°', h('small', null, ' ' + wxDeg(daily.temperature_2m_min[i]) + '°')),
    humidityRow, rainRow);
}
