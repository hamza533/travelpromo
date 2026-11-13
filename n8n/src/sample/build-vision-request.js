// Asks the AI to describe an example post's style (never its facts), so new posts of that format
// can match it: hook and headline style, tone, text amount, emoji/hashtag use, call to action,
// and for Reels the pace and the music mood.
const { job } = $('Prepare sample').first().json;
const sample = $input.first().json;

const FORMAT = {
  Reel: 'a vertical short video (Instagram/Facebook Reel)',
  ImagePost: 'a single feed image post',
  Carousel: 'a carousel post (the images are its slides, in order)',
  Story: 'a vertical Story image',
};
const isReel = job.format === 'Reel';
const facts = [
  isReel && sample.durationSeconds ? `The video is ${Math.round(sample.durationSeconds)} s long` : null,
  isReel && sample.sceneCuts !== null && sample.sceneCuts !== undefined ? `with about ${sample.sceneCuts} hard cuts in its first minute` : null,
].filter(Boolean).join(' ');

const prompt = `A travel agency likes this example of ${FORMAT[job.format] ?? 'a social post'} and wants its future posts in the same style. ${facts ? facts + '.' : ''}
${isReel ? 'The images are frames sampled across the video.' : ''}
${job.exampleCaption ? `Its caption was:\n"""${String(job.exampleCaption).slice(0, 2200)}"""` : 'No caption was given.'}

Describe its STYLE so a copywriter and designer can match it, never its facts (places, prices and dates belong to the agency's own tours):
- styleNotes: 4-8 short bullet-like sentences (max 900 characters in total) about the hook/headline style and length, tone of voice, how much text is on screen and where, emoji and hashtag use, the call to action, the visual mood and colours, and${isReel ? ' the pacing and how scenes change' : ' the layout'}.
- textDensity: how much text is on the image(s): minimal, moderate or heavy.
${isReel ? '- pace: fast (quick cuts, under 2 s per shot), medium or slow (calm, long shots).\n- musicMood: the music mood that would fit it: upbeat, cinematic, chill, epic or romantic.' : ''}
Write in English, in plain words.`;

const properties = {
  styleNotes: { type: 'STRING' },
  textDensity: { type: 'STRING', format: 'enum', enum: ['minimal', 'moderate', 'heavy'] },
  ...(isReel ? {
    pace: { type: 'STRING', format: 'enum', enum: ['fast', 'medium', 'slow'] },
    musicMood: { type: 'STRING', format: 'enum', enum: ['upbeat', 'cinematic', 'chill', 'epic', 'romantic'] },
  } : {}),
};

const visionRequest = {
  contents: [{
    role: 'user',
    parts: [{ text: prompt }, ...(sample.frames ?? []).slice(0, 5).map((data) => ({ inline_data: { mime_type: 'image/jpeg', data } }))],
  }],
  generationConfig: {
    temperature: 0.3,
    responseMimeType: 'application/json',
    responseSchema: { type: 'OBJECT', properties, required: Object.keys(properties) },
  },
};

return [{ json: { visionRequest } }];
