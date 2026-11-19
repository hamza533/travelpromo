// Narration, one line per shot (approved script; line 6 and 9 adjusted to what the demo data can truthfully show).
// Each line is recorded to public/audio/vo/<shot>.wav and placed at the shot start + `at`.
export type Line = { shot: string; at: number; text: string };

export const VO: Line[] = [
  { shot: 'hook', at: 10, text: "You plan unforgettable trips. Turning each one into fresh posts takes hours you don't have." },
  { shot: 'tour', at: 12, text: 'With TravelPromo, add your tour once: the price, and the day-by-day itinerary.' },
  { shot: 'builder', at: 14, text: 'Choose your formats, your footage, stock, your own library, or both, and music that fits the mood.' },
  { shot: 'stream', at: 8, text: "Hit generate, and posts appear as they're made: three concepts, Adventure, Luxury and Value." },
  { shot: 'hero', at: 10, text: 'Each one written, cut and branded for you, and scored, so you know which to post first.' },
  { shot: 'footage', at: 12, text: 'Every stop on the itinerary gets footage that matches it, from your own media library first, then royalty-free stock.' },
  { shot: 'revise', at: 10, text: 'Want a change? Just say it, and a fresh round is ready in minutes.' },
  { shot: 'publish', at: 12, text: 'Drag your favourites onto the calendar. They go out to Facebook and Instagram on time, with a Meta ad ready when you are.' },
  { shot: 'montage', at: 8, text: 'Your brand kit and sample posts keep everything on brand, and analytics show what works.' },
  { shot: 'outro', at: 46, text: 'TravelPromo. Your tours, ready to post.' },
];
