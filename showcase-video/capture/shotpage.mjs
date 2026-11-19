import { chromium } from 'playwright';
const [, , file, out, w = '1920'] = process.argv;
const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: +w, height: 800 } });
await p.goto('file://' + file); await p.waitForTimeout(800); await p.screenshot({ path: out, fullPage: true }); await b.close();
