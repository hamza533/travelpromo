import type { CSSProperties, FC } from 'react';
import {
  AbsoluteFill,
  Easing,
  Img,
  interpolate,
  OffthreadVideo,
  spring,
  useCurrentFrame,
  useVideoConfig,
} from 'remotion';
import { formatPrice, priceLabel } from './brand';
import type { BrandKitProps, MediaAsset, TourPromoProps } from './types';

// Instagram/Facebook Reels overlay their UI on the bottom ~20% and the right edge, so all
// text and branding stays inside this safe area.
const SAFE = { top: 140, side: 64, bottom: 420 };

const clamp = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' } as const;

const coverStyle: CSSProperties = { width: '100%', height: '100%', objectFit: 'cover' };

/** Slow zoom + drift; direction alternates per scene so consecutive shots don't move alike. */
export const KenBurnsMedia: FC<{ asset?: MediaAsset; index: number; durationInFrames: number }> = ({
  asset,
  index,
  durationInFrames,
}) => {
  const frame = useCurrentFrame();
  const zoomIn = index % 2 === 0;
  const [dx, dy] = ([[-1, -1], [1, -1], [-1, 1], [1, 1]] as const)[index % 4];

  return (
    <AbsoluteFill style={{ backgroundColor: 'var(--brand-secondary)', overflow: 'hidden' }}>
      {asset && (
        <AbsoluteFill
          style={{
            // Never below 1.08: at 1.08 there's ≥43px of overscan per side, more than the 30/40px
            // drift, so the drift can't uncover the background at the frame edge.
            scale: interpolate(frame, [0, durationInFrames], zoomIn ? [1.08, 1.2] : [1.2, 1.08], clamp),
            translate: interpolate(frame, [0, durationInFrames], ['0px 0px', `${dx * 30}px ${dy * 40}px`], clamp),
          }}
        >
          {asset.type === 'video' ? (
            <OffthreadVideo src={asset.url} muted style={coverStyle} />
          ) : (
            <Img src={asset.url} style={coverStyle} />
          )}
        </AbsoluteFill>
      )}
      {/* Top and bottom scrims keep white text legible on any footage. */}
      <AbsoluteFill
        style={{
          background:
            'linear-gradient(180deg, rgba(0,0,0,0.55) 0%, rgba(0,0,0,0) 28%, rgba(0,0,0,0) 55%, rgba(0,0,0,0.65) 100%)',
        }}
      />
    </AbsoluteFill>
  );
};

/** Words spring in one after another. */
const StaggeredWords: FC<{ text: string; delay?: number; stagger?: number }> = ({ text, delay = 0, stagger = 3 }) => {
  const frame = useCurrentFrame();
  const { fps } = useVideoConfig();

  return (
    <>
      {text.split(/\s+/).filter(Boolean).map((word, i) => {
        const progress = spring({ frame: frame - delay - i * stagger, fps, config: { damping: 200 } });
        return (
          <span
            key={`${word}-${i}`}
            style={{
              display: 'inline-block',
              marginRight: '0.28em',
              opacity: progress,
              translate: `0px ${interpolate(progress, [0, 1], [40, 0])}px`,
            }}
          >
            {word}
          </span>
        );
      })}
    </>
  );
};

/** Scene caption in a brand-colored box, lower third (above the Reels UI). */
export const AnimatedCaption: FC<{ text: string }> = ({ text }) => {
  const frame = useCurrentFrame();
  const { fps } = useVideoConfig();
  const enter = spring({ frame: frame - 6, fps, config: { damping: 200 } });

  return (
    <AbsoluteFill style={{ justifyContent: 'flex-end', alignItems: 'flex-start', padding: `0 ${SAFE.side}px ${SAFE.bottom}px` }}>
      <div
        style={{
          maxWidth: 820,
          padding: '22px 32px',
          borderRadius: 24,
          backgroundColor: 'var(--brand-primary)',
          color: 'var(--brand-on-primary)',
          fontSize: 68,
          fontWeight: 800,
          lineHeight: 1.1,
          boxShadow: '0 18px 50px rgba(0,0,0,0.35)',
          opacity: enter,
          scale: interpolate(enter, [0, 1], [0.9, 1]),
          transformOrigin: 'left bottom',
        }}
      >
        <StaggeredWords text={text} delay={8} />
      </div>
    </AbsoluteFill>
  );
};

/** Opening hook over the first shot. */
export const IntroScene: FC<{ asset?: MediaAsset; hook: string; destination: string; durationInFrames: number }> = ({
  asset,
  hook,
  destination,
  durationInFrames,
}) => {
  const frame = useCurrentFrame();

  return (
    <AbsoluteFill>
      <KenBurnsMedia asset={asset} index={0} durationInFrames={durationInFrames} />
      <AbsoluteFill style={{ justifyContent: 'center', padding: `0 ${SAFE.side}px`, color: '#FFFFFF' }}>
        <div
          style={{
            alignSelf: 'flex-start',
            padding: '10px 22px',
            borderRadius: 999,
            backgroundColor: 'var(--brand-accent)',
            color: 'var(--brand-on-accent)',
            fontSize: 38,
            fontWeight: 700,
            letterSpacing: '0.06em',
            textTransform: 'uppercase',
            marginBottom: 28,
            opacity: interpolate(frame, [0, 12], [0, 1], clamp),
          }}
        >
          {destination}
        </div>
        <div style={{ fontSize: 104, fontWeight: 800, lineHeight: 1.02, textShadow: '0 6px 30px rgba(0,0,0,0.45)' }}>
          <StaggeredWords text={hook} delay={6} stagger={4} />
        </div>
      </AbsoluteFill>
    </AbsoluteFill>
  );
};

/** Persistent "from $899 / person · 7 days" (or "$1,800 total · 7 days") badge. */
export const PriceBadge: FC<Pick<TourPromoProps, 'priceFrom' | 'currency' | 'durationDays' | 'priceBasis'>> = ({
  priceFrom,
  currency,
  durationDays,
  priceBasis,
}) => {
  const total = priceBasis === 'Total';
  const frame = useCurrentFrame();
  const { fps } = useVideoConfig();
  const enter = spring({ frame, fps, config: { damping: 14, mass: 0.6 } });

  return (
    <AbsoluteFill style={{ alignItems: 'flex-start', paddingTop: SAFE.top + 170, paddingLeft: SAFE.side }}>
      <div
        style={{
          display: 'flex',
          alignItems: 'baseline',
          gap: 14,
          padding: '14px 26px',
          borderRadius: 20,
          backgroundColor: 'var(--brand-accent)',
          color: 'var(--brand-on-accent)',
          boxShadow: '0 12px 36px rgba(0,0,0,0.3)',
          scale: interpolate(enter, [0, 1], [0.6, 1]),
          opacity: interpolate(enter, [0, 1], [0, 1]),
          transformOrigin: 'left center',
        }}
      >
        {!total && <span style={{ fontSize: 30, fontWeight: 700, textTransform: 'uppercase', letterSpacing: '0.05em' }}>from</span>}
        <span style={{ fontSize: 60, fontWeight: 800 }}>{formatPrice(priceFrom, currency)}</span>
        <span style={{ fontSize: 30, fontWeight: 700, textTransform: 'uppercase', letterSpacing: '0.05em' }}>{total ? 'total' : '/ person'}</span>
        <span style={{ fontSize: 34, fontWeight: 700, opacity: 0.85 }}>· {durationDays} days</span>
      </div>
    </AbsoluteFill>
  );
};

/**
 * Logo that fits any aspect ratio inside a fixed box (wide wordmarks and square marks end up
 * visually similar in size); falls back to the agency name when no logo is set.
 */
export const BrandLogo: FC<{ brand: BrandKitProps; maxWidth: number; maxHeight: number; plate?: boolean }> = ({
  brand,
  maxWidth,
  maxHeight,
  plate = true,
}) => (
  <div
    style={{
      display: 'flex',
      alignItems: 'center',
      justifyContent: 'center',
      maxWidth,
      maxHeight,
      padding: plate ? 18 : 0,
      borderRadius: 22,
      backgroundColor: plate ? 'rgba(255,255,255,0.88)' : 'transparent',
      boxShadow: plate ? '0 10px 30px rgba(0,0,0,0.25)' : 'none',
    }}
  >
    {brand.logoUrl ? (
      <Img
        src={brand.logoUrl}
        style={{ maxWidth: maxWidth - (plate ? 36 : 0), maxHeight: maxHeight - (plate ? 36 : 0), objectFit: 'contain' }}
      />
    ) : (
      <span style={{ fontSize: Math.round(maxHeight * 0.32), fontWeight: 800, color: plate ? '#111111' : 'inherit' }}>
        {brand.agencyName}
      </span>
    )}
  </div>
);

export const LogoCorner: FC<{ brand: BrandKitProps }> = ({ brand }) => {
  const frame = useCurrentFrame();
  return (
    <AbsoluteFill
      style={{
        alignItems: 'flex-start',
        padding: `${SAFE.top}px ${SAFE.side}px`,
        opacity: interpolate(frame, [0, 10], [0, 1], clamp),
      }}
    >
      <BrandLogo brand={brand} maxWidth={300} maxHeight={140} />
    </AbsoluteFill>
  );
};

/** Closing card: big logo, offer and call to action on the brand gradient. */
export const OutroScene: FC<TourPromoProps> = (props) => {
  const frame = useCurrentFrame();
  const { fps } = useVideoConfig();
  const pop = (delay: number) => spring({ frame: frame - delay, fps, config: { damping: 200 } });

  return (
    <AbsoluteFill
      style={{
        background: 'linear-gradient(160deg, var(--brand-primary) 0%, var(--brand-secondary) 100%)',
        color: 'var(--brand-on-primary)',
        alignItems: 'center',
        justifyContent: 'center',
        gap: 56,
        padding: `${SAFE.top}px ${SAFE.side}px ${SAFE.bottom - 120}px`,
        textAlign: 'center',
      }}
    >
      <div style={{ opacity: pop(0), scale: interpolate(pop(0), [0, 1], [0.8, 1]) }}>
        <BrandLogo brand={props.brandKit} maxWidth={620} maxHeight={300} />
      </div>
      <div style={{ fontSize: 76, fontWeight: 800, lineHeight: 1.1, opacity: pop(8) }}>{props.title}</div>
      <div style={{ fontSize: 52, fontWeight: 700, opacity: pop(14) }}>
        {props.durationDays} days · {priceLabel(props.priceFrom, props.currency, props.priceBasis)}
      </div>
      <div
        style={{
          padding: '26px 64px',
          borderRadius: 999,
          backgroundColor: 'var(--brand-accent)',
          color: 'var(--brand-on-accent)',
          fontSize: 58,
          fontWeight: 800,
          boxShadow: '0 16px 44px rgba(0,0,0,0.3)',
          opacity: pop(20),
          scale: interpolate(pop(20), [0, 1], [0.85, 1], { easing: Easing.out(Easing.back(2)) }),
        }}
      >
        {props.callToAction}
      </div>
      <ContactLine brand={props.brandKit} opacity={pop(26)} />
    </AbsoluteFill>
  );
};

/** "WhatsApp +92 300 1234567 · sunrisetours.pk" — whatever the agency profile has. */
export function contactParts(brand: BrandKitProps): string[] {
  const phone = brand.whatsAppNumber ? `WhatsApp ${brand.whatsAppNumber}` : brand.contactPhone ? `Call ${brand.contactPhone}` : null;
  const site = brand.website?.replace(/^https?:\/\//, '').replace(/\/$/, '') ?? null;
  return [phone, site].filter((part): part is string => Boolean(part));
}

const ContactLine: FC<{ brand: BrandKitProps; opacity: number }> = ({ brand, opacity }) => {
  const parts = contactParts(brand);
  if (parts.length === 0) return null;
  return (
    <div style={{ fontSize: 38, fontWeight: 600, opacity: opacity * 0.92, lineHeight: 1.3 }}>
      {parts.join('  ·  ')}
    </div>
  );
};
