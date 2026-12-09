const { test, expect } = require('@playwright/test');

test('the selected update repository is displayed and survives saving and reloading', async ({ page }) => {
  await page.goto('/settings/#s/system/updates');
  await page.waitForFunction(() => saved !== '');
  const repo = page.locator('#updateRepo');
  await expect(repo).toHaveValue(/.+\/.+/);
  await repo.fill('Muluo126/phonebox');
  await expect(page.locator('#updRepo')).toHaveText('Muluo126/phonebox');
  await page.locator('#save').click();
  await expect(page.locator('#save')).toBeDisabled();
  await page.reload();
  await page.waitForFunction(() => saved !== '');
  await expect(repo).toHaveValue('Muluo126/phonebox');
  await expect(page.locator('#updRepo')).toHaveText('Muluo126/phonebox');
  await repo.fill('example/another-fork');
  await page.locator('#save').click();
  await expect(page.locator('#save')).toBeDisabled();
  await page.reload();
  await page.waitForFunction(() => saved !== '');
  await expect(repo).toHaveValue('example/another-fork');
  await expect(page.locator('#updRepo')).toHaveText('example/another-fork');
});
