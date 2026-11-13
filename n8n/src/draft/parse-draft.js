// Validates Gemini's draft into the shape the API returns to the form (unknowns become null).
const { job } = $('Prepare draft').first().json;
const response = $input.first().json;

const text = (response.candidates?.[0]?.content?.parts ?? []).map((p) => p.text ?? '').join('');
let d;
try {
  d = JSON.parse(text);
} catch {
  throw new Error("The AI couldn't turn your notes into a tour. Try rewording them, or fill in the form yourself.");
}

const clean = (v, max) => String(v ?? '').trim().slice(0, max);
const days = Number.parseInt(d.durationDays, 10);
const price = Number(d.priceFrom);
const currency = clean(d.currency, 3).toUpperCase();

const draft = {
  title: clean(d.title, 200) || null,
  destination: clean(d.destination, 200) || null,
  durationDays: days >= 1 && days <= 60 ? days : null,
  priceFrom: Number.isFinite(price) && price > 0 ? Math.round(price * 100) / 100 : null,
  currency: /^[A-Z]{3}$/.test(currency) ? currency : job.defaultCurrency,
  // Only meaningful with a price; the form keeps its own choice otherwise.
  priceBasis: Number.isFinite(price) && price > 0 ? (d.priceBasis === 'total' ? 'Total' : 'PerPerson') : null,
  itinerary: clean(d.itinerary, 20000) || null,
  highlights: (Array.isArray(d.highlights) ? d.highlights : []).map((h) => clean(h, 200)).filter(Boolean).slice(0, 10),
  targetAudience: clean(d.targetAudience, 500) || null,
};

return [{ json: { draft } }];
