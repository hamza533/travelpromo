// Creates the clean "5 Days in Hunza" tour + campaign for the showcase video, or requests a revision.
//   node gen.mjs create            -> creates it and waits for the round to finish
//   node gen.mjs revise <id> <notes...>
//   node gen.mjs wait <id>
// Test login is read from backend/TravelApp.Api/TravelApp.Api.http at runtime.
import fs from 'node:fs';

const API = 'http://host.docker.internal:5000/api';
const http = fs.readFileSync('/repo/backend/TravelApp.Api/TravelApp.Api.http', 'utf8');
const login = http.slice(http.indexOf('### Login'));
const creds = { email: login.match(/"email":\s*"([^"]+)"/)[1], password: login.match(/"password":\s*"([^"]+)"/)[1] };

const call = async (method, path, body, token) => {
  const r = await fetch(API + path, { method, headers: { 'content-type': 'application/json', ...(token && { authorization: `Bearer ${token}` }) }, body: body && JSON.stringify(body) });
  const text = await r.text();
  if (!r.ok) throw new Error(`${method} ${path} -> ${r.status} ${text.slice(0, 400)}`);
  return text ? JSON.parse(text) : null;
};
const { accessToken: token } = await call('POST', '/auth/login', creds);

async function wait(id) {
  const t0 = Date.now();
  for (;;) {
    const c = await call('GET', `/campaigns/${id}`, null, token);
    const posts = c.posts?.length ?? c.postCount ?? '?';
    console.log(`${Math.round((Date.now() - t0) / 1000)}s status=${c.status} posts=${posts}`);
    if (!['Generating', 'Revising', 'Draft'].includes(c.status)) return c;
    await new Promise((r) => setTimeout(r, 15000));
  }
}

const [cmd, id, ...rest] = process.argv.slice(2);
if (cmd === 'create') {
  const c = await call('POST', '/campaigns', {
    title: '5 Days in Hunza',
    destination: 'Hunza, Pakistan',
    durationDays: 5,
    priceFrom: 85000,
    currency: 'PKR',
    priceBasis: 'PerPerson',
    itinerary: [
      'Day 1: Arrive in Karimabad, sunset walk up to Baltit Fort.',
      "Day 2: Altit Fort and the Eagle's Nest viewpoint at sunrise.",
      'Day 3: Boat ride on turquoise Attabad Lake, then the Hussaini suspension bridge.',
      'Day 4: Passu Cones, Borith Lake and a drive up to Khunjerab Pass.',
      'Day 5: Breakfast with Rakaposhi views, then departure.',
    ].join('\n'),
    highlights: ['Boat ride on Attabad Lake', 'Sunset at Baltit Fort', 'Khunjerab Pass at 4,693 m', 'Local guide and 4x4 transport'],
    targetAudience: 'Couples and friends aged 25-45',
    saveAsTour: true,
    sourcingMode: 'HybridBlend',
    formats: ['Reel', 'Carousel', 'Story', 'ImagePost'],
    musicMode: 'Auto',
    reelStyle: 'Videos',
  }, token);
  console.log('campaign', c.id);
  const done = await wait(c.id);
  console.log('final', done.status, done.failureReason ?? done.error ?? '');
} else if (cmd === 'revise') {
  await call('POST', `/campaigns/${id}/revisions`, { notes: rest.join(' ') }, token);
  const done = await wait(id);
  console.log('final', done.status, done.failureReason ?? done.error ?? '');
} else if (cmd === 'wait') {
  const done = await wait(id);
  console.log('final', done.status);
}
process.exit(0);
