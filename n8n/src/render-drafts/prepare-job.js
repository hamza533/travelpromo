// Ready-made posts from a connected tool (Claude, Cursor, Codex…): the backend already built every
// renderer request (brand kit, the chosen library media, the tool's words), so this workflow only
// renders them one by one and reports each post like the generation workflow does.
// Input: the verified payload (Respond to Webhook passes its input through).
const job = $input.first().json.payload;

const config = {
  rendererUrl: $env.TRAVELAPP_RENDERER_URL || 'http://renderer:3100',
  backendUrl: $env.TRAVELAPP_BACKEND_URL || 'http://backend:5000',
};

return [{ json: { job, config } }];
