// AI footage: one item per clip to generate (clipsPerConcept per concept, never more than the
// backend reserved). Each carries the Gemini Omni request; a clip's id names its file in storage.
const crypto = require('crypto');
const { job, config } = $('Prepare job').first().json;
const ai = job.sourcing?.ai ?? { clipsPerConcept: 0 };
const concepts = $('Split concepts').all().map((i) => i.json);

const STYLE = {
  Adventure: 'dynamic, energetic camera movement, sense of thrill and discovery',
  Luxury: 'slow, elegant gimbal glide, golden-hour light, refined and premium',
  Value: 'bright, inviting wide establishing shot, clear sunny day',
};

const items = [];
for (const concept of concepts) {
  const keywords = concept.searchKeywords?.length ? concept.searchKeywords : [job.destination];
  for (let k = 0; k < Math.min(2, ai.clipsPerConcept ?? 0); k++) {
    const subject = keywords[k % keywords.length];
    const prompt = [
      `Vertical 9:16 cinematic travel b-roll of ${subject}, ${job.destination}.`,
      `${STYLE[concept.concept] ?? STYLE.Value}.`,
      'Photorealistic, natural colours, smooth continuous shot.',
      'No on-screen text, no logos, no watermarks, no close-up faces. Ambient sound only.',
    ].join(' ');
    items.push({
      json: {
        clipId: crypto.randomUUID(),
        concept: concept.concept,
        index: k,
        prompt,
        keywords: [subject],
        omniRequest: {
          model: config.omniModel,
          input: prompt,
          response_format: {
            type: 'video',
            aspect_ratio: ai.aspectRatio ?? '9:16',
            duration: `${ai.clipSeconds ?? 5}s`,
            resolution: ai.resolution ?? '720p',
            delivery: 'uri', // the file is downloaded separately with the API key header
          },
          background: false,
          store: false,
          stream: false,
        },
      },
    });
  }
}
return items;
