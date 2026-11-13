// Reads each Omni response (index-aligned with the prompts; failed calls are `error` items).
// A clip counts as made (billed) when the response contains a video; its URI is downloaded next.
const prompts = $('AI clip prompts').all().map((i) => i.json);

function findVideo(response) {
  for (const step of response?.steps ?? []) {
    for (const part of step?.content ?? []) {
      if (part?.type === 'video') return part;
    }
  }
  return null;
}

return $input.all().map((item, k) => {
  const response = item.json;
  const video = findVideo(response);
  const error = response?.error ? (typeof response.error === 'string' ? response.error : response.error.message ?? JSON.stringify(response.error)) : null;
  return {
    json: {
      ...prompts[k],
      omniRequest: undefined,
      made: !!video,
      // Inline (base64) delivery isn't stored: the request always asks for a URI.
      uri: video?.uri ?? null,
      error: video ? null : error ?? 'no video in the response',
    },
    pairedItem: { item: k },
  };
});
