// Shared capture helpers: localhost port forward, test login and on-screen tidying.
// The tidy step only edits the page in the headless browser; the database is untouched.
import { chromium } from 'playwright';
import fs from 'node:fs';
import { forwardPorts } from './hostproxy.mjs';

export const BASE = 'http://localhost:3000';

export async function openApp({ scale = 2 } = {}) {
  await forwardPorts();
  const http = fs.readFileSync('/repo/backend/TravelApp.Api/TravelApp.Api.http', 'utf8');
  const login = http.slice(http.indexOf('### Login'));
  const email = login.match(/"email":\s*"([^"]+)"/)[1];
  const password = login.match(/"password":\s*"([^"]+)"/)[1];
  const browser = await chromium.launch();
  const ctx = await browser.newContext({ viewport: { width: 1920, height: 1080 }, deviceScaleFactor: scale, colorScheme: 'light' });
  const page = await ctx.newPage();
  await page.goto(`${BASE}/login`, { waitUntil: 'networkidle' });
  await page.fill('#email', email);
  await page.fill('#password', password);
  await Promise.all([page.waitForURL((u) => !u.pathname.startsWith('/login'), { timeout: 30000 }), page.click('button[type=submit]')]);
  return { browser, ctx, page };
}

// Polling pages never go network-idle; wait for the DOM, then a settle delay.
export async function go(page, path, settle = 3000) {
  await page.goto(`${BASE}${path}`, { waitUntil: 'domcontentloaded', timeout: 60000 });
  await page.waitForTimeout(settle);
  await page.evaluate(tidy);
}

// Runs in the page. Personal data out, demo data tidied.
export function tidy() {
  const swaps = [
    [/[\w.+-]+@[\w-]+(\.[\w-]+)+/g, 'hello@sunrisetours.example'],
    [/(^|\s)@[A-Za-z0-9_.]{3,}/g, '$1@sunrisetours'],
    [/\bbonefire\b/gi, 'bonfire'],
    [/\b5 days in hunza\b/g, '5 Days in Hunza'],
    [/\bhunza, pakistan\b/g, 'Hunza, Pakistan'],
    [/\b7 days in china\b/g, '7 Days in China'],
    [/\b3 days in kashmir\b/g, '3 Days in Kashmir'],
    [/\bQuota test\b/g, '5 Days in Hunza'],
    [/\bRound-trip test\b/g, '5 Days in Kyoto'],
    [/\bGuard test\b/g, '3 Days in Lisbon'],
  ];
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n = walker.nextNode(); n; n = walker.nextNode()) {
    let v = n.nodeValue;
    for (const [re, to] of swaps) v = v.replace(re, to);
    if (/^pexels-[\w-]+/i.test(v.trim())) v = '';
    if (v !== n.nodeValue) n.nodeValue = v;
  }
  for (const el of document.querySelectorAll('input, textarea')) {
    for (const [re, to] of swaps) el.value = el.value.replace(re, to);
  }
  // Revision notes quote the user's own words; hide them.
  for (const el of document.querySelectorAll('p, div')) {
    if (el.children.length < 3 && /^Revised for:/.test(el.textContent.trim())) el.style.visibility = 'hidden';
  }
}
