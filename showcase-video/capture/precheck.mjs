// Stage-1 safe pre-check: a handful of 1920x1080 @2x screenshots for styleframes.
// Runs inside mcr.microsoft.com/playwright (host app reached via host.docker.internal).
// Login uses the project's test account (backend/TravelApp.Api/TravelApp.Api.http), read at runtime.
import { chromium } from 'playwright';
import fs from 'node:fs';
import { forwardPorts } from './hostproxy.mjs';

const BASE = 'http://localhost:3000';
const OUT = '/work/capture/precheck';
const http = fs.readFileSync('/repo/backend/TravelApp.Api/TravelApp.Api.http', 'utf8');
const login = http.slice(http.indexOf('### Login'));
const email = login.match(/"email":\s*"([^"]+)"/)[1];
const password = login.match(/"password":\s*"([^"]+)"/)[1];

const STUDIO = '01a1bb62-5553-7998-8d72-50a078fde615';
const PAGES = [
  ['tours', '/tours'],
  ['create', '/create'],
  ['studio', `/create/${STUDIO}`],
  ['media', '/media'],
  ['calendar', '/calendar'],
  ['brand-kit', '/brand-kit'],
  ['analytics', '/analytics'],
];

// Hide anything personal: emails anywhere on the page, and the connected Meta page / IG handle.
const scrub = () => {
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n = walker.nextNode(); n; n = walker.nextNode()) {
    n.nodeValue = n.nodeValue
      .replace(/[\w.+-]+@[\w-]+(\.[\w-]+)+/g, 'hello@sunrisetours.example')
      .replace(/@[A-Za-z0-9_.]{3,}/g, '@sunrisetours');
  }
};

fs.mkdirSync(OUT, { recursive: true });
await forwardPorts();
const browser = await chromium.launch();
const ctx = await browser.newContext({ viewport: { width: 1920, height: 1080 }, deviceScaleFactor: 2, colorScheme: 'light' });
const page = await ctx.newPage();
await page.goto(`${BASE}/login`, { waitUntil: 'networkidle' });
await page.fill('#email', email);
await page.fill('#password', password);
await Promise.all([page.waitForURL((u) => !u.pathname.startsWith('/login'), { timeout: 30000 }), page.click('button[type=submit]')]);

for (const [name, path] of PAGES) {
  try {
    await page.goto(`${BASE}${path}`, { waitUntil: 'networkidle', timeout: 60000 });
    await page.waitForTimeout(2500);
    await page.evaluate(scrub);
    await page.screenshot({ path: `${OUT}/${name}.png` });
    console.log('ok', name, page.url());
  } catch (e) {
    console.log('fail', name, e.message.split('\n')[0]);
  }
}
await browser.close();
process.exit(0); // the port forwards keep the event loop alive
