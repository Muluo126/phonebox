const { test, expect } = require('@playwright/test');

async function seed(page, weather, widgets = [{ id: 'wx', type: 'weather', x: 0, y: 0, w: 6, h: 3, options: { humidity: true } }]) {
  await page.goto('/panel/style.css');
  await page.evaluate(({ weather, widgets }) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ weather: { city: '福州', lat: 26.077, lon: 119.292, unit: 'celsius', model: '', ...weather },
      display: { language: 'zh', idleReturnSec: 0, aod: false }, night: { enabled: false }, rules: [], shortcuts: [],
      pages: [{ id: 'one', title: 'One', widgets }] }));
  }, { weather, widgets });
}

test('Caiyun settings save credentials write-only, retain them on unrelated saves and allow removal', async ({ page }) => {
  await seed(page, {});
  await page.goto('/settings/#s/data/weather');
  // Static fields exist before load() attaches their handlers; wait for the saved settings baseline.
  await page.waitForFunction(() => saved !== '');
  await expect(page.locator('#weatherProvider')).toHaveValue('open-meteo');
  await expect(page.locator('#weatherCaiyun')).toBeHidden();
  await page.locator('#weatherProvider').selectOption('caiyun');
  await expect(page.locator('#caiyunToken')).toBeVisible();
  await expect(page.locator('#weatherModelField')).toBeHidden();
  await expect(page.locator('#weatherCaiyun')).toContainText('凭据仅保存在电脑上');
  await page.locator('#caiyunToken').fill('test-private-token');
  await page.locator('#caiyunSecret').fill('test-private-secret');
  await page.locator('#caiyunTest').click();
  await expect(page.locator('#caiyunStatus')).toHaveText('彩云天气: 23 °C');
  await page.locator('#save').click();
  await expect(page.locator('#caiyunToken')).toHaveValue('');
  await expect(page.locator('#caiyunToken')).toHaveAttribute('placeholder', '••••••••');
  await expect(page.locator('#caiyunSecret')).toHaveValue('');
  const redacted = await page.evaluate(async () => (await (await fetch('/api/settings')).json()).weather);
  expect(redacted.caiyunToken).toBeUndefined(); expect(redacted.caiyunSecret).toBeUndefined();
  expect(redacted.caiyunTokenSet).toBe(true); expect(redacted.caiyunSecretSet).toBe(true);
  await page.locator('[data-bind="weather.city"]').fill('Fuzhou');
  await page.locator('#save').click();
  await expect(page.locator('#caiyunToken')).toHaveAttribute('placeholder', '••••••••');
  await page.locator('#caiyunRemove').click();
  await page.locator('#save').click();
  await expect(page.locator('#caiyunToken')).toHaveAttribute('placeholder', '');
  const cleared = await page.evaluate(async () => (await (await fetch('/api/settings')).json()).weather);
  expect(cleared.caiyunTokenSet).toBe(false); expect(cleared.caiyunSecretSet).toBe(false);
});

async function recordWeather(page) {
  await page.addInitScript(() => {
    window.weatherCalls = [];
    let inner = window.fetch;
    Object.defineProperty(window, 'fetch', {
      configurable: true,
      get: () => {
        const fallback = inner;
        return (input, init) => {
          const url = typeof input === 'string' ? input : input.url;
          if (/\/api\/weather(?:\?|$)|api\.open-meteo\.com/.test(url)) window.weatherCalls.push(url);
          return fallback(input, init);
        };
      },
      set: value => { inner = value; },
    });
  });
}

test('the panel requests Caiyun weather through the agent, without credentials or a direct vendor request', async ({ page }) => {
  await seed(page, { provider: 'caiyun', caiyunToken: 'private-token', caiyunSecret: 'private-secret' });
  await recordWeather(page);
  await page.goto('/panel/');
  await expect(page.locator('.w-weather')).toContainText('23');
  await expect(page.locator('.wx-range')).toContainText('78%');
  const result = await page.evaluate(async () => ({ calls: window.weatherCalls, weather: (await import('/panel/main.js')).cfg.weather }));
  expect(result.calls.some(url => url.endsWith('/api/weather'))).toBe(true);
  expect(result.calls.some(url => /open-meteo|private-/.test(url))).toBe(false);
  expect(result.weather.caiyunToken).toBeUndefined(); expect(result.weather.caiyunSecret).toBeUndefined();
});

test('switching sources clears the previous provider forecast even for the same coordinates', async ({ page }) => {
  await seed(page, { provider: 'caiyun' });
  await page.route('https://api.open-meteo.com/**', route => route.fulfill({ json: { current: { temperature_2m: 9, apparent_temperature: 7, weather_code: 0, is_day: 1 }, hourly: { time: [] }, daily: { time: [], temperature_2m_max: [], temperature_2m_min: [] } } }));
  await page.goto('/panel/');
  await expect(page.locator('.w-weather')).toContainText('23');
  await page.evaluate(async () => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config'));
    cfg.weather.provider = 'open-meteo';
    localStorage.setItem('pb-demo-config', JSON.stringify(cfg));
    const main = await import('/panel/main.js'); await main.loadConfig(); await main.loadWeather();
  });
  await expect(page.locator('.w-weather')).toContainText('9');
  await expect(page.locator('.w-weather')).not.toContainText('23');
});

test('no weather widget and no AOD means no weather request', async ({ page }) => {
  await seed(page, { provider: 'caiyun' }, [{ id: 'cpu', type: 'stat', x: 0, y: 0, w: 3, h: 3, options: { metric: 'cpu' } }]);
  await recordWeather(page);
  await page.goto('/panel/');
  await expect(page.locator('.w-stat')).toBeVisible();
  await page.evaluate(async () => (await import('/panel/main.js')).loadWeather(true));
  expect(await page.evaluate(() => window.weatherCalls)).toEqual([]);
});

test('a legacy demo configuration without weather still uses the default Open-Meteo coordinates', async ({ page }) => {
  await seed(page, {});
  await page.evaluate(() => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config'));
    delete cfg.weather;
    localStorage.setItem('pb-demo-config', JSON.stringify(cfg));
  });
  const locations = [];
  await page.route('https://api.open-meteo.com/**', route => {
    const url = new URL(route.request().url());
    locations.push([url.searchParams.get('latitude'), url.searchParams.get('longitude')]);
    return route.fulfill({ json: { current: { temperature_2m: 9, apparent_temperature: 7, weather_code: 0, is_day: 1 }, hourly: { time: [] }, daily: { time: [], temperature_2m_max: [], temperature_2m_min: [] } } });
  });
  await page.goto('/panel/');
  await expect(page.locator('.w-weather')).toContainText('9');
  expect(locations).toContainEqual(['59.437', '24.745']);
});

test('daily forecast keeps the approved four rows, colors, provider ranges and settings city', async ({ page }) => {
  const dates = ['2026-12-07', '2026-12-08', '2026-12-09'];
  const forecast = { current: { time: dates[0] + 'T12:00', temperature_2m: 20 }, hourly: { time: [] },
    daily: { time: dates, temperature_2m_max: [24, 25, 26], temperature_2m_min: [16, 17, 18], weather_code: [61, 3, 0],
      relative_humidity_2m_mean: [75, 91, null], precipitation_probability_max: [60, 0, null] } };
  await seed(page, { provider: 'caiyun', city: '设置中搜索的城市' }, [{ id: 'fc', type: 'forecast', x: 0, y: 0, w: 12, h: 6, options: { mode: 'daily' } }]);
  await page.goto('/panel/');
  await page.locator('.w-forecast').waitFor();
  await page.evaluate(async data => { const m = await import('/panel/main.js'); m.D.weather = data; m.emit('weather'); }, forecast);
  const box = page.locator('.w-forecast');
  await expect(box.locator('.w-title')).toContainText('3天预报');
  await expect(box.locator('.fc-i')).toHaveCount(3);
  const first = box.locator('.fc-i').first();
  expect(await first.evaluate(e => e.children.length)).toBe(4);
  await expect(first.locator('.fc-v')).toHaveText('24° 16°');
  await expect(first.locator('.fc-humidity')).toHaveText('75%');
  await expect(first.locator('.fc-r')).toHaveText('60%');
  await expect(first.locator('.fc-humidity')).toHaveCSS('color', 'rgb(96, 165, 250)');
  await expect(first.locator('.fc-r')).toHaveCSS('color', 'rgb(250, 204, 21)');
  await expect(first.locator('.fc-humidity svg')).toHaveCount(1);
  await expect(first.locator('.fc-r svg')).toHaveCount(1);
  await expect(first.locator('.fc-r')).toHaveAttribute('aria-label', /60%/);
  await expect(box.locator('.fc-i').nth(1).locator('.fc-r')).toHaveText('0%');
  await expect(box.locator('.fc-i').nth(2).locator('.fc-humidity')).toHaveText('—');
  await expect(box.locator('.fc-i').nth(2).locator('.fc-r')).toHaveText('—');
  await expect(box.locator('.fc-period-tabs')).toHaveCount(0);
  await expect(box.locator('.w-sub')).toHaveText('设置中搜索的城市');
  await page.evaluate(async () => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config')); cfg.weather.city = '新搜索的城市';
    localStorage.setItem('pb-demo-config', JSON.stringify(cfg)); const m = await import('/panel/main.js'); await m.loadConfig();
  });
  await expect(box.locator('.w-sub')).toHaveText('新搜索的城市');
  await page.evaluate(async data => { const m = await import('/panel/main.js'); m.D.weather = data; m.emit('weather'); }, forecast);
  await page.setViewportSize({ width: 360, height: 640 });
  await expect(box.locator('.fc-i')).toHaveCount(3);
  await expect(box.locator('.fc')).not.toHaveClass(/\bvert\b/);
  expect(await box.locator('.fc').evaluate(e => e.scrollWidth > e.clientWidth + 1)).toBe(false);

  const open = { ...forecast, daily: { time: Array.from({ length: 7 }, (_, i) => `2026-12-${String(i + 7).padStart(2, '0')}`),
    temperature_2m_max: [24, 25, 26, 27, 28, 29, 30], temperature_2m_min: [16, 17, 18, 19, 20, 21, 22],
    relative_humidity_2m_mean: [70, 71, 72, 73, 74, 75, 76], precipitation_probability_max: [0, 10, 20, 30, 40, 50, 60], weather_code: [0, 0, 0, 0, 0, 0, 0] } };
  const urls = [];
  await page.route('https://api.open-meteo.com/**', route => { urls.push(route.request().url()); return route.fulfill({ json: open }); });
  await page.evaluate(async () => {
    const cfg = JSON.parse(localStorage.getItem('pb-demo-config')); cfg.weather.provider = 'open-meteo';
    localStorage.setItem('pb-demo-config', JSON.stringify(cfg)); const m = await import('/panel/main.js'); await m.loadConfig(); await m.loadWeather(true);
  });
  await expect(box.locator('.w-title')).toContainText('7天预报');
  await expect(box.locator('.fc-i')).toHaveCount(7);
  await expect(box.locator('.fc-humidity').last()).toHaveText('76%');
  expect(urls.some(url => new URL(url).searchParams.get('daily').includes('relative_humidity_2m_mean'))).toBe(true);
});
