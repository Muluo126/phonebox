const { test, expect } = require('@playwright/test');
test.use({ timezoneId: 'Asia/Shanghai' });

for (const enabled of [false, true]) {
  test(`the clock keeps ticking across midnight with scheduled night ${enabled}`, async ({ page }) => {
    await page.clock.install({ time: new Date('2026-12-10T23:59:58+08:00') });
    await page.goto('/panel/style.css');
    await page.evaluate(enabled => {
      localStorage.clear();
      localStorage.setItem('pb-demo-config', JSON.stringify({
        night: { enabled, start: '21:00', end: '07:30', brightness: 0.01 },
        display: { language: 'en', hour12: false, idleReturnSec: 0, eInk: true },
        rules: [], shortcuts: [], pages: [{ id: 'one', title: 'Clock', widgets: [
          { id: 'clock', type: 'clock', x: 0, y: 0, w: 12, h: 6, options: { weather: false, status: false } },
        ] }],
      }));
    }, enabled);
    await page.goto('/panel/');
    await expect(page.locator('.clock .hh')).toHaveCount(1);
    await page.clock.setFixedTime(new Date('2026-12-10T23:59:58+08:00'));
    await page.clock.runFor(1100);
    if (enabled) await expect(page.locator('body')).toHaveClass(/\bnight\b/);
    else await expect(page.locator('.clock .hh')).toHaveText('23');
    for (const instant of ['2026-12-11T00:00:02+08:00', '2026-12-11T00:15:03+08:00', '2026-12-12T00:16:04+08:00']) {
      await page.clock.setFixedTime(new Date(instant));
      await page.clock.runFor(1100);
      if (enabled) {
        await expect(page.locator('#nClock')).toContainText('00');
        await expect(page.locator('#nDate')).toContainText(instant.slice(8, 10).replace(/^0/, ''));
      } else {
        await expect(page.locator('body')).not.toHaveClass(/\bnight\b/);
        await expect(page.locator('.clock .hh')).toHaveText('00');
        await expect(page.locator('.clock .mm')).toHaveText(instant.slice(14, 16));
        await expect(page.locator('.clock .sec')).toHaveText(instant.slice(17, 19));
      }
    }
    await page.clock.setFixedTime(new Date('2026-12-12T07:31:00+08:00'));
    await page.clock.runFor(1100);
    await expect(page.locator('body')).not.toHaveClass(/\bnight\b/);
    await expect(page.locator('.clock .hh')).toHaveText('07');
    await expect(page.locator('.clock .mm')).toHaveText('31');
  });
}
