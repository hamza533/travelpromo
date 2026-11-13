// Turns a free-text description ("5 days Hunza, couples, from 45k PKR, Attabad lake boating…")
// into structured tour details the agency reviews before generating content.
const job = $input.first().json.payload;

// ── Settings — edit here ──────────────────────────────────────────────────────
// Extraction is easy and the user is waiting: the fast lite model first, the full model as fallback.
const config = {
  geminiModel: 'gemini-flash-lite-latest',
  geminiFallbackModel: 'gemini-flash-latest',
};

const systemPrompt = `You extract tour package details for a travel agency from the agency's own notes.
Return only facts stated or clearly implied by the notes; never invent prices, dates, hotels or inclusions.
- title: a short marketable package name (e.g. "5 Days in Hunza"), max 80 characters.
- destination: "Place, Country", max 80 characters.
- durationDays: number of days (integer 1-60), 0 if unknown.
- priceFrom: the lowest price as a number, 0 if not given.
- priceBasis: "total" when the notes price the whole package or group (e.g. "for 4 people", "family package
  total", "per couple" counts as total for two); otherwise "perPerson".
- currency: ISO 4217 code of the price (e.g. PKR, USD); use "${job.defaultCurrency}" if no price or currency is given.
- itinerary: a clean day-by-day plan, one line per day starting "Day N:", from the notes only. If the
  notes have no day-by-day plan, summarize what they say in 2-4 lines instead.
- highlights: 3-8 short selling points, max 60 characters each.
- targetAudience: who it's for if stated, else an empty string.
Write the itinerary and highlights in ${job.language}.`;

const geminiRequest = {
  systemInstruction: { parts: [{ text: systemPrompt }] },
  contents: [{ role: 'user', parts: [{ text: String(job.prompt).slice(0, 6000) }] }],
  generationConfig: {
    temperature: 0.2,
    responseMimeType: 'application/json',
    responseSchema: {
      type: 'OBJECT',
      properties: {
        title: { type: 'STRING' },
        destination: { type: 'STRING' },
        durationDays: { type: 'INTEGER' },
        priceFrom: { type: 'NUMBER' },
        priceBasis: { type: 'STRING', format: 'enum', enum: ['perPerson', 'total'] },
        currency: { type: 'STRING' },
        itinerary: { type: 'STRING' },
        highlights: { type: 'ARRAY', items: { type: 'STRING' } },
        targetAudience: { type: 'STRING' },
      },
      required: ['title', 'destination', 'durationDays', 'priceFrom', 'priceBasis', 'currency', 'itinerary', 'highlights', 'targetAudience'],
      propertyOrdering: ['title', 'destination', 'durationDays', 'priceFrom', 'priceBasis', 'currency', 'itinerary', 'highlights', 'targetAudience'],
    },
  },
};

return [{ json: { job, config, geminiRequest } }];
