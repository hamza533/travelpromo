// Posts WhatsApp webhook payloads to the local backend, signed like Meta signs them (X-Hub-Signature-256
// with the app secret), to test the inbox without a phone. Usage (from the repo root):
//   docker run --rm -e META_APP_SECRET -e TARGET -e PNID -v "$PWD/scripts:/s" node:22-alpine node /s/whatsapp-simulate.mjs <scenario>
// Scenarios: link-chat, ad-chat, echo, stop, status <wamid>, say "<text>" (env USER_ID, PHONE, NAME pick the customer)
import crypto from 'node:crypto';
const secret = process.env.META_APP_SECRET;
const target = process.env.TARGET ?? 'http://host.docker.internal:5000/api/webhooks/meta/whatsapp';
const pnid = process.env.PNID ?? 'SIM-PNID-1';
if (!secret) { console.error('META_APP_SECRET is empty'); process.exit(1); }
const now = () => String(Math.floor(Date.now() / 1000));
const id = () => `wamid.SIM${crypto.randomBytes(8).toString('hex')}`;

const envelope = (field, value) => ({
  object: 'whatsapp_business_account',
  entry: [{ id: 'SIM-WABA', changes: [{ field, value: { messaging_product: 'whatsapp', metadata: { display_phone_number: '15550000000', phone_number_id: pnid }, ...value } }] }],
});
const customer = (userId, phone, name) => ({ contacts: [{ profile: { name }, wa_id: phone, user_id: userId }] });
const text = (userId, phone, body, extra = {}) => ({ from: phone, from_user_id: userId, id: id(), timestamp: now(), type: 'text', text: { body }, ...extra });

const [scenario, arg] = process.argv.slice(2);
const payloads = {
  'link-chat': [
    envelope('messages', { ...customer('PK.SIM1001', '923001110001', 'Ayesha Khan'), messages: [text('PK.SIM1001', '923001110001', "Hi Sunrise Tours! I'm interested in 5 Days in Hunza (ref T1F150).")] }),
    envelope('messages', { ...customer('PK.SIM1001', '923001110001', 'Ayesha Khan'), messages: [text('PK.SIM1001', '923001110001', 'How much for 2 people in early June?')] }),
  ],
  'ad-chat': [
    envelope('messages', { ...customer('PK.SIM2002', undefined, 'Bilal'), messages: [{ from_user_id: 'PK.SIM2002', id: id(), timestamp: now(), type: 'text',
      text: { body: 'Hello, is this still available?' },
      referral: { source_url: 'https://fb.me/sim', source_id: '120000000000000', source_type: 'ad', headline: 'Hunza in June', body: '5 days', ctwa_clid: 'SIMCLID' } }] }),
  ],
  echo: [envelope('smb_message_echoes', { message_echoes: [{ from: '15550000000', to: '923001110001', to_user_id: 'PK.SIM1001', id: id(), timestamp: now(), type: 'text', text: { body: 'Replied from the phone app 👋' } }] })],
  stop: [envelope('messages', { ...customer('PK.SIM2002', undefined, 'Bilal'), messages: [text('PK.SIM2002', undefined, 'STOP')] })],
  say: [envelope('messages', { ...customer(process.env.USER_ID ?? 'PK.SIM3003', process.env.PHONE ?? '923001113003', process.env.NAME ?? 'Zara'), messages: [text(process.env.USER_ID ?? 'PK.SIM3003', process.env.PHONE ?? '923001113003', arg ?? 'Hi')] })],
  status: [envelope('messages', { statuses: [{ id: arg ?? 'wamid.unknown', status: 'delivered', timestamp: now(), recipient_user_id: 'PK.SIM1001', pricing: { billable: false, category: 'service', pricing_model: 'PMP' } }] })],
};
if (!payloads[scenario]) { console.error(`Unknown scenario. Use: ${Object.keys(payloads).join(', ')}`); process.exit(1); }
for (const body of payloads[scenario]) {
  const raw = JSON.stringify(body);
  const signature = 'sha256=' + crypto.createHmac('sha256', secret).update(raw).digest('hex');
  const r = await fetch(target, { method: 'POST', headers: { 'content-type': 'application/json', 'x-hub-signature-256': signature }, body: raw });
  console.log(scenario, '→', r.status);
}
