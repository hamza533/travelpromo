// Asks Gemini to tag and describe the sampled frames, for search and scene matching.
const { job } = $('Prepare media').first().json;
const processed = $input.first().json;

const hints = [
  job.title ? `Title given by the agency: "${job.title}".` : null,
  job.tags?.length ? `Agency tags: ${job.tags.join(', ')}.` : null,
].filter(Boolean).join(' ');

const prompt = `These are frames from a ${job.type === 'Video' ? 'video clip' : 'photo'} in a tour and travel agency's media library. ${hints}
Return:
- tags: 6-12 short lowercase English tags of 1-3 words each: the place or landmark if clearly recognizable, scenery, activities, objects, people (generic, never names), time of day, mood.
- description: one sentence (max 160 characters) describing what is shown, useful for picking footage for promo video scenes.
Only describe what is visible; do not guess locations you can't recognize.`;

const visionRequest = {
  contents: [{
    role: 'user',
    parts: [{ text: prompt }, ...(processed.frames ?? []).slice(0, 3).map((data) => ({ inline_data: { mime_type: 'image/jpeg', data } }))],
  }],
  generationConfig: {
    temperature: 0.2,
    responseMimeType: 'application/json',
    responseSchema: {
      type: 'OBJECT',
      properties: {
        tags: { type: 'ARRAY', items: { type: 'STRING' } },
        description: { type: 'STRING' },
      },
      required: ['tags', 'description'],
    },
  },
};

return [{ json: { visionRequest } }];
