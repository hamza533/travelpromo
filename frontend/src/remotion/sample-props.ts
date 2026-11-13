import type { TourPromoProps, TourStillProps } from './types';

/** Defaults for Remotion Studio and the brand-kit preview Player. */
export const sampleTourPromoProps: TourPromoProps = {
  brandKit: {
    agencyName: 'Sunrise Tours',
    logoUrl: null,
    primaryColor: '#0EA5E9',
    secondaryColor: '#0F172A',
    accentColor: '#F97316',
    fontFamily: 'Montserrat',
    whatsAppNumber: '+62 812 3456 7890',
    website: 'https://sunrisetours.example',
  },
  destination: 'Bali, Indonesia',
  title: '7 Days in Bali',
  durationDays: 7,
  priceFrom: 899,
  currency: 'USD',
  priceBasis: 'PerPerson',
  hook: 'Conquer Mount Batur before sunrise',
  captions: ['Private pool villa', 'Nusa Penida day trip', 'Sunrise volcano trek'],
  callToAction: 'Book your spot',
  targetDurationSeconds: 15,
  media: [
    { type: 'image', url: 'https://picsum.photos/id/1015/1080/1920' },
    { type: 'image', url: 'https://picsum.photos/id/1039/1080/1920' },
    { type: 'image', url: 'https://picsum.photos/id/1043/1080/1920' },
  ],
};

/** Defaults for the still formats (image post, carousel, story). */
export const sampleStillProps: TourStillProps = {
  brandKit: sampleTourPromoProps.brandKit,
  destination: sampleTourPromoProps.destination,
  title: sampleTourPromoProps.title,
  durationDays: sampleTourPromoProps.durationDays,
  priceFrom: sampleTourPromoProps.priceFrom,
  currency: sampleTourPromoProps.currency,
  priceBasis: sampleTourPromoProps.priceBasis,
  headline: 'Sunrise above the clouds',
  bullets: ['Mount Batur sunrise trek', 'Private pool villa', 'Nusa Penida day trip'],
  callToAction: 'Book your spot',
  media: sampleTourPromoProps.media,
  slides: [
    { kind: 'cover', title: '7 days of Bali magic', text: 'Volcanoes, villas and hidden beaches' },
    { kind: 'highlight', title: 'Sunrise on Mount Batur', text: 'Summit at dawn with a local guide and breakfast cooked by volcanic steam.' },
    { kind: 'highlight', title: 'Your private pool villa', text: 'Three nights in Ubud with daily breakfast.' },
    { kind: 'offer', title: '7 Days in Bali', text: 'Flights from Jakarta, transfers and guides included.' },
  ],
};
