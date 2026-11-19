import fs from 'node:fs';
const http = fs.readFileSync('/repo/backend/TravelApp.Api/TravelApp.Api.http', 'utf8');
const login = http.slice(http.indexOf('### Login'));
const creds = { email: login.match(/"email":\s*"([^"]+)"/)[1], password: login.match(/"password":\s*"([^"]+)"/)[1] };
const API = 'http://host.docker.internal:5000/api';
const t = (await (await fetch(API + '/auth/login', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(creds) })).json()).accessToken;
const ids = '01a1df59-1b8a-7818-9954-31003e1df914,01a1df59-045b-7560-a2da-4e76d8ccd78d,01a1df5b-6c92-722c-ae9a-e0ceedb9f964'.split(',');
const r = await fetch(API + '/posts/save', { method: 'POST', headers: { 'content-type': 'application/json', authorization: 'Bearer ' + t }, body: JSON.stringify({ postIds: ids }) });
console.log(r.status, await r.text());
