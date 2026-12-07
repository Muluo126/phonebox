import { h, t, wxDeg, wxIcon, emo } from '../main.js';

const number = (value, unit = '') => typeof value === 'number' && Number.isFinite(value)
  ? `${Math.round(value * 10) / 10}${unit ? ' ' + unit : ''}` : '—';
const temperature = value => typeof value === 'number' && Number.isFinite(value) ? `${wxDeg(value)}°` : '—';
const wind = value => value?.speed == null ? '—' : `${number(value.speed, 'km/h')}${value.direction == null ? '' : ` · ${number(value.direction)}°`}`;

function metric(label, value) {
  return h('div', 'fc-metric', h('span', null, label), h('b', null, value));
}

/** The provider's three real daily records, with separate 08–20 and 20–08 forecasts. Missing values stay missing. */
export function caiyunDay(daily, i, day, period) {
  const details = daily.caiyun_details?.[i];
  const part = details?.[period] || (period === 'all' ? {
    temperature: { max: daily.temperature_2m_max?.[i], min: daily.temperature_2m_min?.[i] },
    precipitation: { probability: daily.precipitation_probability_max?.[i] }, weather_code: daily.weather_code?.[i],
  } : {});
  const humidity = details?.all?.humidity; // Caiyun does not return separate day/night humidity.
  const range = (stats, unit) => stats?.min == null || stats?.max == null ? '—' : `${number(stats.min)}–${number(stats.max, unit)}`;
  const temperatures = h('div', 'fc-temps', ...['max', 'min', 'avg'].map(key =>
    h('div', null, h('span', null, t(`fc.${key}`)), h('b', null, temperature(part.temperature?.[key])))));
  const more = h('details', 'fc-more', h('summary', null, t('fc.more')),
    metric(t('fc.rainRange'), range(part.precipitation, 'mm/h')),
    metric(t('fc.windMin'), wind(part.wind?.min)), metric(t('fc.windMax'), wind(part.wind?.max)),
    metric(t('fc.humidityRange'), range(humidity, '%')),
    metric(t('fc.cloud'), number(details?.all?.cloudrate?.avg, '%')),
    metric(t('fc.pressure'), number(details?.all?.pressure?.avg, 'hPa')),
    metric(t('fc.visibility'), number(details?.all?.visibility?.avg, 'km')));
  const icon = h('span', 'fc-ic', emo(wxIcon(part.weather_code ?? -1, period === 'night' ? 0 : 1)));
  return h('article', 'fc-i fc-day', h('div', 'fc-day-heading', h('span', 'fc-t', day), icon), temperatures,
    metric(t('fc.rainChance'), number(part.precipitation?.probability, '%')),
    metric(t('fc.rainIntensity'), number(part.precipitation?.avg, 'mm/h')),
    metric(t('fc.wind'), wind(part.wind?.avg)),
    metric(t('fc.humidity'), number(humidity?.avg, '%')), more);
}
