// Screenshot each 1920x1080 styleframe section, plus a side-by-side contact sheet.
import { chromium } from 'playwright';
const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, deviceScaleFactor: 1 });
await page.goto('file:///work/styleframes/styleframes.html', { waitUntil: 'networkidle' });
await page.evaluate(() => document.fonts.ready);
for (const id of ['a1', 'a2', 'a3', 'c1', 'c2', 'c3']) {
  await page.locator('#' + id).screenshot({ path: `/work/styleframes/out/${id}.png` });
  console.log('ok', id);
}
await browser.close();
