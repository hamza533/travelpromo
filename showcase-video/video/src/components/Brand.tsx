// TravelPromo brand mark, rebuilt exactly from frontend/src/components/app-shell.tsx (BrandMark):
// rounded square, gradient teal-500 → coral-500 to the bottom-right, lucide Plane rotated −12°.
import React from 'react';
import { C, SANS } from '../theme';

export const LogoMark: React.FC<{ size: number; style?: React.CSSProperties }> = ({ size, style }) => (
  <div
    style={{
      width: size, height: size, flex: 'none', borderRadius: size * 0.467,
      background: `linear-gradient(to bottom right, ${C.teal500}, ${C.coral})`,
      boxShadow: `0 ${size * 0.05}px ${size * 0.2}px oklch(0.704 0.14 182.5 / 0.3)`,
      display: 'flex', alignItems: 'center', justifyContent: 'center', ...style,
    }}
  >
    <svg viewBox="0 0 24 24" width={size * 0.56} height={size * 0.56} fill="none" stroke="white" strokeWidth={2}
      strokeLinecap="round" strokeLinejoin="round" style={{ transform: 'rotate(-12deg)' }}>
      <path d="M17.8 19.2 16 11l3.5-3.5C21 6 21.5 4 21 3c-1-.5-3 0-4.5 1.5L13 8 4.8 6.2c-.5-.1-.9.1-1.1.5l-.3.5c-.2.5-.1 1 .3 1.3L9 12l-2 3H4l-1 1 3 2 2 3 1-1v-3l3-2 3.5 5.3c.3.4.8.5 1.3.3l.5-.2c.4-.3.6-.7.5-1.2z" />
    </svg>
  </div>
);

export const Wordmark: React.FC<{ size: number; color?: string; style?: React.CSSProperties }> = ({ size, color = C.ink, style }) => (
  <span style={{ fontFamily: SANS, fontWeight: 650, fontSize: size, letterSpacing: '-0.02em', color, lineHeight: 1, ...style }}>
    Travel<span style={{ color: C.coral }}>Promo</span>
  </span>
);
