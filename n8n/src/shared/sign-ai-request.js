// The agency's own AI model: wraps the request this workflow would send to the built-in model and
// signs it for the API's AI gateway, which calls the agency's provider with the agency's key
// (the key never comes through n8n). Expects `aiRequest = { agencyId, task, request }` from the
// file concatenated before this one.
const crypto = require('crypto');

const secret = $env.TRAVELAPP_WEBHOOK_HMAC_SECRET;
if (!secret) throw new Error('TRAVELAPP_WEBHOOK_HMAC_SECRET is not set on the n8n container.');

const rawBody = JSON.stringify(aiRequest);
const timestamp = String(Math.floor(Date.now() / 1000));
const signature = 'sha256=' + crypto.createHmac('sha256', secret).update(`${timestamp}.${rawBody}`).digest('hex');

return [{ json: { rawBody, timestamp, signature } }];
