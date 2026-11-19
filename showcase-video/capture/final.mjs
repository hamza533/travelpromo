// Final asset capture (pipeline stage 4): full-page 2x textures + element cutouts + layout.json.
//   node final.mjs <target...>   targets: tour builder studio media calendar montage
// Writes to video/public/textures and merges boxes into video/src/layout.json.
import fs from 'node:fs';
import { openApp, go, tidy } from './lib.mjs';

const OUT = '/work/video/public/textures';
const LAYOUT = '/work/video/src/layout.json';
const TOUR_ID = '01a1df50-3988-79cb-8932-c5a0fb59154b';
const CAMPAIGN_ID = '01a1df50-3a1e-7034-9e7a-3ddb094258e2';
fs.mkdirSync(OUT, { recursive: true });
const layout = fs.existsSync(LAYOUT) ? JSON.parse(fs.readFileSync(LAYOUT, 'utf8')) : {};
const targets = process.argv.slice(2);
const { browser, page } = await openApp({ scale: 2 });

const box = async (loc) => { const b = await loc.first().boundingBox({ timeout: 4000 }).catch(() => null); return b && { x: Math.round(b.x), y: Math.round(b.y + (await page.evaluate(() => scrollY))), w: Math.round(b.width), h: Math.round(b.height) }; };
const full = async (name) => {
  await page.evaluate(tidy);
  await page.evaluate(() => document.fonts.ready);
  await page.waitForTimeout(600);
  const pageH = await page.evaluate(() => document.documentElement.scrollHeight);
  await page.screenshot({ path: `${OUT}/${name}.png`, fullPage: true });
  return pageH;
};
const cut = async (loc, name, opts = {}) => { await loc.first().screenshot({ path: `${OUT}/${name}.png`, timeout: 8000, ...opts }).catch((e) => console.log('cut fail', name)); };

// Text lines inside a textarea (not elements): measure each line with the textarea's own font.
const textareaLines = (sel) => page.evaluate((sel) => {
  const ta = document.querySelector(sel);
  const r = ta.getBoundingClientRect();
  const cs = getComputedStyle(ta);
  const ctx = document.createElement('canvas').getContext('2d');
  ctx.font = `${cs.fontWeight} ${cs.fontSize} ${cs.fontFamily}`;
  const lh = parseFloat(cs.lineHeight) || parseFloat(cs.fontSize) * 1.5;
  const x0 = r.left + parseFloat(cs.paddingLeft) + parseFloat(cs.borderLeftWidth);
  const y0 = r.top + scrollY + parseFloat(cs.paddingTop) + parseFloat(cs.borderTopWidth);
  return ta.value.split('\n').map((line, i) => ({ text: line, x: Math.round(x0), y: Math.round(y0 + i * lh), w: Math.ceil(ctx.measureText(line).width), h: Math.round(lh) }));
}, sel);
const inputText = (sel) => page.evaluate((sel) => {
  const el = document.querySelector(sel);
  const r = el.getBoundingClientRect();
  const cs = getComputedStyle(el);
  const ctx = document.createElement('canvas').getContext('2d');
  ctx.font = `${cs.fontWeight} ${cs.fontSize} ${cs.fontFamily}`;
  const lh = parseFloat(cs.fontSize) * 1.4;
  return { text: el.value, x: Math.round(r.left + parseFloat(cs.paddingLeft) + parseFloat(cs.borderLeftWidth)), y: Math.round(r.top + scrollY + (r.height - lh) / 2), w: Math.ceil(ctx.measureText(el.value).width), h: Math.round(lh), box: { x: Math.round(r.left), y: Math.round(r.top + scrollY), w: Math.round(r.width), h: Math.round(r.height) } };
}, sel);

try {
  if (targets.includes('tour')) {
    await go(page, '/tours');
    await page.getByRole('button', { name: /New tour/i }).click();
    await page.waitForTimeout(800);
    await page.fill('#tour-title', '5 Days in Hunza');
    await page.fill('#tour-destination', 'Hunza, Pakistan');
    await page.fill('#tour-days', '5');
    await page.fill('#tour-price', '85000');
    await page.selectOption('#tour-currency', 'PKR').catch(() => {});
    await page.fill('#tour-itinerary', [
      'Day 1: Arrive in Karimabad, sunset walk up to Baltit Fort.',
      "Day 2: Altit Fort and the Eagle's Nest viewpoint at sunrise.",
      'Day 3: Boat ride on turquoise Attabad Lake, then the Hussaini bridge.',
      'Day 4: Passu Cones, Borith Lake and a drive up to Khunjerab Pass.',
      'Day 5: Breakfast with Rakaposhi views, then departure.',
    ].join('\n'));
    await page.fill('#tour-highlights', 'Boat ride on Attabad Lake\nSunset at Baltit Fort\nKhunjerab Pass at 4,693 m\nLocal guide and 4x4 transport');
    await page.fill('#tour-audience', 'Couples and friends aged 25-45');
    await page.locator('#tour-itinerary').evaluate((el) => el.blur());
    const pageH = await full('tour-dialog');
    layout.tour = {
      pageH,
      dialog: await box(page.getByRole('dialog')),
      fields: {
        title: await inputText('#tour-title'), destination: await inputText('#tour-destination'),
        days: await inputText('#tour-days'), price: await inputText('#tour-price'), audience: await inputText('#tour-audience'),
      },
      itinerary: await textareaLines('#tour-itinerary'),
      highlights: await textareaLines('#tour-highlights'),
      itineraryBox: await box(page.locator('#tour-itinerary')),
      save: await box(page.getByRole('button', { name: /Save tour/ })),
    };
    console.log('ok tour');
  }

  if (targets.includes('builder')) {
    await go(page, `/create/new?tour=${TOUR_ID}`, 4000);
    for (const _ of [1, 2]) { await page.getByRole('button', { name: /^Next/ }).click(); await page.waitForTimeout(1200); }
    for (const name of ['Image post', 'Carousel', 'Story']) await page.getByText(name, { exact: true }).first().click().catch((e) => console.log('click', name, e.message.split('\n')[0]));
    await page.waitForTimeout(600);
    await page.mouse.move(5, 5);
    const pageH = await full('builder-review');
    const card = (t) => box(page.locator('button, label, [role=radio], [role=checkbox]').filter({ hasText: t }));
    layout.builder = {
      pageH,
      formats: { reel: await card('9:16 video'), image: await card('4:5 photo'), carousel: await card('swipeable'), story: await card('9:16 image') },
      footage: { stock: await card('Royalty-free'), mine: await card('Your uploads only'), blend: await card('Yours first') },
      reelStyle: { videos: await card('Moving footage'), best: await card('Clip or photo'), photos: await card('photo slideshow') },
      music: { auto: await card('A track that fits'), track: await card('One of your own'), none: await card('Silent videos') },
      samples: await box(page.getByText('Style samples')),
      generate: await box(page.getByRole('button', { name: /^Generate/ })),
    };
    console.log('ok builder');
  }
  if (targets.includes('studio')) {
    layout.studio = {};
    for (const tab of ['Reel', 'Image post']) {
      await go(page, `/create/${CAMPAIGN_ID}`, 6000);
      if (tab !== 'Reel') { await page.mouse.click(960, 147); await page.waitForTimeout(2500); }
      await page.mouse.move(5, 5);
      await page.evaluate(() => document.querySelectorAll('video').forEach((v) => { v.pause(); v.currentTime = 2; }));
      await page.waitForTimeout(800);
      const key = tab === 'Reel' ? 'reel' : 'image';
      const pageH = await full(`studio-${key}`);
      const draftsCard = page.locator('main div').filter({ has: page.getByText('Drafts', { exact: true }) }).filter({ has: page.locator('button') }).last();
      const rows = draftsCard.locator('button').filter({ hasText: /Adventure|Luxury|Value/ });
      const n = await rows.count();
      const entry = { pageH, drafts: [], draftsCard: await box(draftsCard) };
      for (let i = 0; i < n; i++) { entry.drafts.push(await box(rows.nth(i))); await cut(rows.nth(i), `studio-${key}-draft-${i + 1}`); }
      entry.preview = await box(page.locator('main video, main img[alt]').filter({ visible: true }).first());
      entry.insight = await box(page.locator('main div').filter({ has: page.getByText('AI insight', { exact: true }) }).last());
      entry.copy = await box(page.locator('main div').filter({ has: page.getByText('On-screen hook', { exact: true }) }).last());
      entry.tabs = await box(page.getByText('Story', { exact: true }).first().locator('..').locator('..'));
      entry.status = await box(page.getByText(/Ready for review/).first());
      layout.studio[key] = entry;
      console.log('ok studio', key, n);
    }
  }

  if (targets.includes('media')) {
    await go(page, '/media', 5000);
    const pageH = await full('media-full');
    const cards = page.locator('main [class*="card"], main article').filter({ has: page.locator('img') });
    const n = Math.min(await cards.count(), 6);
    layout.media = { pageH, cards: [] };
    for (let i = 0; i < n; i++) { layout.media.cards.push(await box(cards.nth(i))); await cut(cards.nth(i), `media-card-${i + 1}`); }
    layout.media.tags = await box(page.getByText('#mountains').first().locator('..'));
    console.log('ok media', n);
  }

  if (targets.includes('calendar')) {
    await go(page, '/calendar', 5000);
    // Only Hunza drafts belong in this shot; hide the older demo items and the failed-publish chips.
    await page.evaluate(() => {
      const aside = document.querySelector('aside[aria-label="Ready to schedule"]');
      const keep = /Conquer the highest paved|Complete 5-Day Hunza Tour|Luxury in the Mountains/;
      const grid = aside?.querySelector('div.grid');
      [...(grid?.children ?? [])].forEach((el) => { if (keep.test(el.textContent)) el.setAttribute('data-keep', '1'); else el.style.display = 'none'; });
      // Past publications (incl. failed test publishes) are history, not part of this shot.
      document.querySelectorAll('section[aria-label="Schedule"] span').forEach((s) => {
        const cell = s.parentElement;
        if (/^\d+$/.test(s.textContent.trim()) && cell.className.includes('flex-col')) [...cell.children].slice(1).forEach((c) => (c.style.visibility = 'hidden'));
      });
    });
    const pageH = await full('calendar-full');
    const ready = page.locator('aside[aria-label="Ready to schedule"] [data-keep]');
    layout.calendar = { pageH, ready: [], days: {} };
    for (let i = 0; i < Math.min(await ready.count(), 4); i++) { layout.calendar.ready.push(await box(ready.nth(i))); await cut(ready.nth(i), `cal-ready-${i + 1}`); }
    layout.calendar.days = await page.evaluate(() => {
      const out = {};
      document.querySelectorAll('section[aria-label="Schedule"] span').forEach((s) => {
        const n = s.textContent.trim();
        if (/^(1[5-9]|2[0-2])$/.test(n) && s.parentElement.className.includes('flex-col')) { const r = s.parentElement.getBoundingClientRect(); out[n] = { x: Math.round(r.x), y: Math.round(r.y + scrollY), w: Math.round(r.width), h: Math.round(r.height) }; }
      });
      return out;
    });
    layout.calendar.kpis = await box(page.getByText('Scheduled, next 7 days').locator('../../..'));
    console.log('ok calendar', layout.calendar.ready.length, Object.keys(layout.calendar.days));
  }

  if (targets.includes('montage')) {
    await go(page, '/settings/brand', 8000);
    await full('brand-full');
    await go(page, '/settings/samples', 4000);
    await full('samples-full');
    await go(page, '/analytics', 5000);
    // Illustrative demo figures (the demo page has no real reach yet). Flagged to the user.
    await page.evaluate(() => {
      const vals = { Reach: '12.4K', Views: '8,930', Engagements: '1,214', Clicks: '342', 'Ad spend': '$48' };
      document.querySelectorAll('main *').forEach((el) => {
        const label = el.textContent?.trim();
        if (el.children.length === 0 && vals[label]) { const num = el.previousElementSibling; if (num && /^\d/.test(num.textContent.trim())) num.textContent = vals[label]; }
      });
    });
    await full('analytics-full');
    console.log('ok montage');
  }
} catch (e) { console.log('fail', e.message.split('\n')[0]); }

fs.writeFileSync(LAYOUT, JSON.stringify(layout, null, 1));
await browser.close();
process.exit(0);
