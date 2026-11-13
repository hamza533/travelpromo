import type { CSSProperties, FC, ReactNode } from 'react';
import { AbsoluteFill, Img, OffthreadVideo } from 'remotion';
import { brandCssVariables, fontStack, priceLabel, useBrandFont } from './brand';
import { BrandLogo, contactParts } from './scenes';
import type { MediaAsset, TourStillProps } from './types';

// Still formats rendered as JPEGs: 4:5 image post, 4:5 carousel slides and a 9:16 story.
// Same brand kit, fonts and logo treatment as the Reel so a campaign looks like one family.

export const FEED = { width: 1080, height: 1350 };
export const STORY = { width: 1080, height: 1920 };

const cover: CSSProperties = { width: '100%', height: '100%', objectFit: 'cover' };

/** A photo, or a frame 1.5 s into a clip (skips black lead-ins). */
const StillMedia: FC<{ asset?: MediaAsset }> = ({ asset }) => {
  if (!asset) return <AbsoluteFill style={{ background: 'linear-gradient(160deg, var(--brand-primary), var(--brand-secondary))' }} />;
  return (
    <AbsoluteFill>
      {asset.type === 'video' ? <OffthreadVideo src={asset.url} muted startFrom={45} style={cover} /> : <Img src={asset.url} style={cover} />}
    </AbsoluteFill>
  );
};

/** Brand variables + font on the root of every still. */
const Frame: FC<{ props: TourStillProps; children: ReactNode }> = ({ props, children }) => {
  useBrandFont(props.brandKit.fontFamily);
  return (
    <AbsoluteFill
      style={{
        ...brandCssVariables(props.brandKit),
        backgroundColor: 'var(--brand-secondary)',
        fontFamily: fontStack(props.brandKit.fontFamily),
        color: '#FFFFFF',
      }}
    >
      {children}
    </AbsoluteFill>
  );
};

const Pill: FC<{ children: ReactNode; tone: 'accent' | 'primary' | 'glass'; size?: number; style?: CSSProperties }> = ({ children, tone, size = 36, style }) => (
  <div
    style={{
      display: 'inline-flex',
      alignItems: 'center',
      gap: 12,
      padding: `${Math.round(size * 0.4)}px ${Math.round(size * 0.85)}px`,
      borderRadius: 999,
      fontSize: size,
      fontWeight: 800,
      lineHeight: 1,
      whiteSpace: 'nowrap',
      boxShadow: '0 12px 32px rgba(0,0,0,0.28)',
      ...(tone === 'accent'
        ? { backgroundColor: 'var(--brand-accent)', color: 'var(--brand-on-accent)' }
        : tone === 'primary'
          ? { backgroundColor: 'var(--brand-primary)', color: 'var(--brand-on-primary)' }
          : { backgroundColor: 'rgba(255,255,255,0.18)', color: '#FFFFFF', border: '2px solid rgba(255,255,255,0.45)', boxShadow: 'none' }),
      ...style,
    }}
  >
    {children}
  </div>
);

const Contact: FC<{ props: TourStillProps; size?: number; dark?: boolean }> = ({ props, size = 30, dark }) => {
  const parts = contactParts(props.brandKit);
  if (parts.length === 0) return null;
  return <div style={{ fontSize: size, fontWeight: 600, opacity: 0.92, color: dark ? 'var(--brand-on-primary)' : '#FFFFFF' }}>{parts.join('  ·  ')}</div>;
};

const priceLine = (p: TourStillProps) => `${priceLabel(p.priceFrom, p.currency, p.priceBasis)} · ${p.durationDays} days`;

// ── Image post (4:5) ──────────────────────────────────────────────────────────

export const TourImagePost: FC<TourStillProps> = (props) => {
  const bullets = (props.bullets ?? []).slice(0, 3);
  return (
    <Frame props={props}>
      <StillMedia asset={props.media[0]} />
      <AbsoluteFill style={{ background: 'linear-gradient(180deg, rgba(0,0,0,0.45) 0%, rgba(0,0,0,0) 26%, rgba(0,0,0,0.15) 45%, rgba(0,0,0,0.88) 100%)' }} />
      <AbsoluteFill style={{ padding: 64, justifyContent: 'space-between' }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
          <BrandLogo brand={props.brandKit} maxWidth={260} maxHeight={120} />
          <Pill tone="accent" size={30} style={{ textTransform: 'uppercase', letterSpacing: '0.06em' }}>
            {props.destination}
          </Pill>
        </div>
        <div style={{ display: 'flex', flexDirection: 'column', gap: 30 }}>
          <div style={{ fontSize: 86, fontWeight: 800, lineHeight: 1.02, textShadow: '0 6px 30px rgba(0,0,0,0.45)' }}>{props.headline}</div>
          {bullets.length > 0 && (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
              {bullets.map((b) => (
                <div key={b} style={{ display: 'flex', alignItems: 'center', gap: 18, fontSize: 40, fontWeight: 700 }}>
                  <span
                    style={{
                      display: 'inline-flex',
                      width: 46,
                      height: 46,
                      flexShrink: 0,
                      alignItems: 'center',
                      justifyContent: 'center',
                      borderRadius: 999,
                      backgroundColor: 'var(--brand-accent)',
                      color: 'var(--brand-on-accent)',
                      fontSize: 28,
                    }}
                  >
                    ✓
                  </span>
                  {b}
                </div>
              ))}
            </div>
          )}
          <div style={{ display: 'flex', alignItems: 'center', gap: 20, flexWrap: 'wrap' }}>
            <Pill tone="accent" size={38}>
              {priceLine(props)}
            </Pill>
            <Pill tone="primary" size={38}>
              {props.callToAction}
            </Pill>
          </div>
          <Contact props={props} />
        </div>
      </AbsoluteFill>
    </Frame>
  );
};

// ── Carousel slide (4:5) ──────────────────────────────────────────────────────

const Counter: FC<{ index: number; total: number }> = ({ index, total }) => (
  <Pill tone="glass" size={28} style={{ backgroundColor: 'rgba(0,0,0,0.35)' }}>
    {index + 1}/{total}
  </Pill>
);

export const TourCarouselSlide: FC<TourStillProps> = (props) => {
  const slides = props.slides?.length ? props.slides : [{ kind: 'cover' as const, title: props.headline }];
  const index = Math.min(Math.max(props.slideIndex ?? 0, 0), slides.length - 1);
  const slide = slides[index];
  const asset = props.media.length ? props.media[index % props.media.length] : undefined;

  if (slide.kind === 'offer') {
    return (
      <Frame props={props}>
        <AbsoluteFill
          style={{
            background: 'linear-gradient(160deg, var(--brand-primary) 0%, var(--brand-secondary) 100%)',
            color: 'var(--brand-on-primary)',
            alignItems: 'center',
            justifyContent: 'center',
            gap: 44,
            padding: 80,
            textAlign: 'center',
          }}
        >
          <BrandLogo brand={props.brandKit} maxWidth={520} maxHeight={240} />
          <div style={{ fontSize: 72, fontWeight: 800, lineHeight: 1.08 }}>{slide.title || props.title}</div>
          {slide.text && <div style={{ fontSize: 40, fontWeight: 600, lineHeight: 1.3, opacity: 0.92, maxWidth: 860 }}>{slide.text}</div>}
          <Pill tone="accent" size={44}>
            {priceLine(props)}
          </Pill>
          <Pill tone="glass" size={44} style={{ color: 'var(--brand-on-primary)', borderColor: 'currentColor' }}>
            {props.callToAction}
          </Pill>
          <Contact props={props} size={32} dark />
        </AbsoluteFill>
        <AbsoluteFill style={{ alignItems: 'flex-end', padding: 48 }}>
          <Counter index={index} total={slides.length} />
        </AbsoluteFill>
      </Frame>
    );
  }

  if (slide.kind === 'highlight') {
    return (
      <Frame props={props}>
        <StillMedia asset={asset} />
        <AbsoluteFill style={{ background: 'linear-gradient(180deg, rgba(0,0,0,0.35) 0%, rgba(0,0,0,0) 30%)' }} />
        <AbsoluteFill style={{ padding: 56, justifyContent: 'space-between' }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <BrandLogo brand={props.brandKit} maxWidth={220} maxHeight={100} />
            <Counter index={index} total={slides.length} />
          </div>
          <div
            style={{
              borderRadius: 40,
              padding: '44px 48px',
              backgroundColor: 'rgba(255,255,255,0.94)',
              color: '#111111',
              boxShadow: '0 20px 60px rgba(0,0,0,0.3)',
            }}
          >
            <div style={{ fontSize: 34, fontWeight: 800, color: 'var(--brand-primary)', letterSpacing: '0.08em' }}>{String(index).padStart(2, '0')}</div>
            <div style={{ fontSize: 64, fontWeight: 800, lineHeight: 1.05, marginTop: 8 }}>{slide.title}</div>
            {slide.text && <div style={{ fontSize: 38, fontWeight: 500, lineHeight: 1.35, marginTop: 16, color: '#333333' }}>{slide.text}</div>}
          </div>
        </AbsoluteFill>
      </Frame>
    );
  }

  return (
    <Frame props={props}>
      <StillMedia asset={asset} />
      <AbsoluteFill style={{ background: 'linear-gradient(180deg, rgba(0,0,0,0.5) 0%, rgba(0,0,0,0) 30%, rgba(0,0,0,0.1) 50%, rgba(0,0,0,0.85) 100%)' }} />
      <AbsoluteFill style={{ padding: 64, justifyContent: 'space-between' }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
          <BrandLogo brand={props.brandKit} maxWidth={260} maxHeight={120} />
          <Counter index={index} total={slides.length} />
        </div>
        <div style={{ display: 'flex', flexDirection: 'column', gap: 28 }}>
          <Pill tone="accent" size={32} style={{ alignSelf: 'flex-start', textTransform: 'uppercase', letterSpacing: '0.06em' }}>
            {props.destination}
          </Pill>
          <div style={{ fontSize: 96, fontWeight: 800, lineHeight: 1.0, textShadow: '0 6px 30px rgba(0,0,0,0.45)' }}>{slide.title}</div>
          {slide.text && <div style={{ fontSize: 42, fontWeight: 600, lineHeight: 1.3 }}>{slide.text}</div>}
          <Pill tone="glass" size={34} style={{ alignSelf: 'flex-end' }}>
            Swipe →
          </Pill>
        </div>
      </AbsoluteFill>
    </Frame>
  );
};

// ── Story (9:16) ──────────────────────────────────────────────────────────────

// Instagram/Facebook stories cover the top ~250 px (progress bar, profile) and bottom ~340 px (reply bar).
const STORY_SAFE = { top: 250, bottom: 340, side: 72 };

export const TourStory: FC<TourStillProps> = (props) => (
  <Frame props={props}>
    <StillMedia asset={props.media[0]} />
    <AbsoluteFill style={{ background: 'linear-gradient(180deg, rgba(0,0,0,0.55) 0%, rgba(0,0,0,0) 30%, rgba(0,0,0,0.1) 55%, rgba(0,0,0,0.8) 100%)' }} />
    <AbsoluteFill
      style={{
        padding: `${STORY_SAFE.top}px ${STORY_SAFE.side}px ${STORY_SAFE.bottom}px`,
        justifyContent: 'space-between',
        alignItems: 'center',
        textAlign: 'center',
      }}
    >
      <BrandLogo brand={props.brandKit} maxWidth={360} maxHeight={150} />
      <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 40 }}>
        <Pill tone="glass" size={34} style={{ textTransform: 'uppercase', letterSpacing: '0.08em' }}>
          {props.destination}
        </Pill>
        <div style={{ fontSize: 112, fontWeight: 800, lineHeight: 1.0, textShadow: '0 8px 36px rgba(0,0,0,0.5)' }}>{props.headline}</div>
        <Pill tone="accent" size={50} style={{ rotate: '-3deg' }}>
          {priceLine(props)}
        </Pill>
      </div>
      <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 24 }}>
        <Pill tone="primary" size={54}>
          {props.callToAction}
        </Pill>
        <Contact props={props} size={34} />
      </div>
    </AbsoluteFill>
  </Frame>
);
