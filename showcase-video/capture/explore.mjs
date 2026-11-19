// Full-page layout survey of the screens the storyboard needs (1x, for planning only).
import { openApp, go, tidy } from './lib.mjs';
import fs from 'node:fs';

const OUT = '/work/capture/explore';
fs.mkdirSync(OUT, { recursive: true });
const { browser, page } = await openApp({ scale: 1 });
const shot = async (name) => { await page.evaluate(tidy); await page.screenshot({ path: `${OUT}/${name}.png`, fullPage: true }); console.log('ok', name); };

try {
  await go(page, '/tours');
  await shot('tours');
  await page.getByRole('button', { name: /New tour/i }).click();
  await page.waitForTimeout(800);
  await page.fill('#tour-title', '5 Days in Hunza');
  await page.fill('#tour-destination', 'Hunza, Pakistan');
  await page.fill('#tour-itinerary', 'Day 1: Arrive in Karimabad, sunset walk to Baltit Fort.\nDay 2: Attabad Lake boat ride and Hussaini suspension bridge.');
  await shot('tour-dialog');
  await page.keyboard.press('Escape');

  await go(page, '/create/new?tour=e72ccaab-be53-4d23-beee-1cc317a390a0', 4000);
  await shot('builder-0');
  for (const i of [1, 2]) {
    await page.getByRole('button', { name: /^Next/ }).click();
    await page.waitForTimeout(1200);
    await shot(`builder-${i}`);
  }
  for (const [name, path] of [['media', '/media'], ['calendar', '/calendar'], ['analytics', '/analytics'], ['brand', '/settings/brand'], ['samples', '/settings/samples'], ['ads', '/ads'], ['studio', '/create/01a1bb62-5553-7998-8d72-50a078fde615'], ['create', '/create']]) {
    await go(page, path, 4000);
    await shot(name);
  }
} catch (e) { console.log('fail', e.message.split('\n')[0]); }
await browser.close();
process.exit(0);
