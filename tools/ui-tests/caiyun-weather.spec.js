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
