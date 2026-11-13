import { z } from 'zod';

const hex = z.string().regex(/^#[0-9A-Fa-f]{6}$/, 'Use a #RRGGBB color.');

export const brandKitSchema = z.object({
  primaryColor: hex,
  secondaryColor: hex,
  accentColor: hex,
  fontFamily: z
    .string()
    .trim()
    .min(1, 'Pick a font.')
    .max(100)
    .regex(/^[A-Za-z0-9 ]+$/, "Use a Google Fonts family name, e.g. 'Playfair Display'."),
});

export type BrandKitFormValues = z.infer<typeof brandKitSchema>;

export const BRAND_KIT_FIELDS = ['primaryColor', 'secondaryColor', 'accentColor', 'fontFamily'] as const;

/** Suggestions only — any Google Fonts family works. */
export const FONT_SUGGESTIONS = [
  'Montserrat', 'Poppins', 'Playfair Display', 'Inter', 'Raleway', 'Lato', 'Oswald', 'Bebas Neue',
  'DM Serif Display', 'Nunito', 'Merriweather', 'Archivo Black', 'Josefin Sans', 'Pacifico',
];
