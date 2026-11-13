// Verifies the backend's webhook signature (see backend WebhookSignature.cs):
//   X-TravelApp-Signature = "sha256=" + hex(HMAC-SHA256(secret, `${timestamp}.${rawBody}`))
// over the exact bytes received (Webhook node "Raw Body" option), then parses the JSON payload.
const crypto = require('crypto');

const MAX_CLOCK_SKEW_SECONDS = 300;

const item = $input.first();
const headers = item.json.headers ?? {};
const timestamp = String(headers['x-travelapp-timestamp'] ?? '');
const signature = String(headers['x-travelapp-signature'] ?? '').toLowerCase();
const secret = $env.TRAVELAPP_WEBHOOK_HMAC_SECRET;

if (!secret) throw new Error('TRAVELAPP_WEBHOOK_HMAC_SECRET is not set on the n8n container.');
if (!item.binary?.data) throw new Error('Raw body missing: enable the Webhook node\'s "Raw Body" option.');

const rawBody = await this.helpers.getBinaryDataBuffer(0, 'data');

const fresh = /^\d+$/.test(timestamp) && Math.abs(Date.now() / 1000 - Number(timestamp)) <= MAX_CLOCK_SKEW_SECONDS;
const expected = 'sha256=' + crypto.createHmac('sha256', secret).update(`${timestamp}.`).update(rawBody).digest('hex');
const valid = fresh
  && expected.length === signature.length
  && crypto.timingSafeEqual(Buffer.from(expected), Buffer.from(signature));

return [{ json: { valid, payload: valid ? JSON.parse(rawBody.toString('utf8')) : null } }];
