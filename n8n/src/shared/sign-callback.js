// Serializes the callback payload once and signs those exact bytes; the next HTTP node sends
// `rawBody` verbatim (raw body mode), so the backend's HMAC check sees identical bytes.
const crypto = require('crypto');

const secret = $env.TRAVELAPP_WEBHOOK_HMAC_SECRET;
if (!secret) throw new Error('TRAVELAPP_WEBHOOK_HMAC_SECRET is not set on the n8n container.');

const rawBody = JSON.stringify($input.first().json.payload);
const timestamp = String(Math.floor(Date.now() / 1000));
const signature = 'sha256=' + crypto.createHmac('sha256', secret).update(`${timestamp}.${rawBody}`).digest('hex');

return [{ json: { rawBody, timestamp, signature } }];
