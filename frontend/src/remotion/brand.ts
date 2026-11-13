import { useEffect, useRef, useState, type CSSProperties } from 'react';
import { continueRender, delayRender } from 'remotion';
import type { BrandKitProps } from './types';

const FALLBACK_STACK = 'system-ui, "DejaVu Sans", sans-serif';

/** Black or white, whichever reads better on `hex` (WCAG relative luminance). */
export function readableTextOn(hex: string): string {
  const n = Number.parseInt(hex.replace('#', ''), 16);
  if (Number.isNaN(n)) return '#FFFFFF';
  const channel = (c: number) => {
    const s = c / 255;
    return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
  };
  const luminance = 0.2126 * channel((n >> 16) & 255) + 0.7152 * channel((n >> 8) & 255) + 0.0722 * channel(n & 255);
  return luminance > 0.179 ? '#111111' : '#FFFFFF';
}

/** Brand colors as CSS custom properties; every scene styles itself with var(--brand-*). */
export function brandCssVariables(brand: BrandKitProps): CSSProperties {
  return {
    '--brand-primary': brand.primaryColor,
    '--brand-secondary': brand.secondaryColor,
    '--brand-accent': brand.accentColor,
    '--brand-on-primary': readableTextOn(brand.primaryColor),
    '--brand-on-secondary': readableTextOn(brand.secondaryColor),
    '--brand-on-accent': readableTextOn(brand.accentColor),
  } as CSSProperties;
}

export const fontStack = (family: string) => `"${family}", ${FALLBACK_STACK}`;

const fontLoads = new Map<string, Promise<void>>();

/**
 * Loads any Google Fonts family by name through the CSS API. Weight sets are tried from
 * richest to plainest because the API rejects a request naming a weight the family lacks.
 */
export function loadGoogleFont(family: string): Promise<void> {
  const key = family.trim().toLowerCase();
  let pending = fontLoads.get(key);
  if (!pending) {
    pending = (async () => {
      const name = family.trim().replace(/ /g, '+');
      for (const weights of [':wght@400;700;800', ':wght@400;700', '']) {
        const response = await fetch(`https://fonts.googleapis.com/css2?family=${name}${weights}&display=block`);
        if (!response.ok) continue;
        const style = document.createElement('style');
        style.dataset.brandFont = key;
        style.textContent = await response.text();
        document.head.appendChild(style);
        await Promise.all(['400', '700', '800'].map((w) => document.fonts.load(`${w} 64px "${family.trim()}"`)));
        return;
      }
      throw new Error(`Google Font "${family}" was not found.`);
    })();
    fontLoads.set(key, pending);
  }
  return pending;
}

/**
 * Blocks the first frame until the brand font is ready (renders never show a fallback font).
 * Later changes — e.g. editing the brand kit next to a live Player — load without blocking.
 * An unknown family falls back to the system font instead of failing the render.
 */
export function useBrandFont(family: string): void {
  const [handle] = useState(() => delayRender(`Loading Google Font "${family}"`, { timeoutInMilliseconds: 30_000 }));
  const released = useRef(false);

  useEffect(() => {
    loadGoogleFont(family)
      .catch((error: unknown) => console.warn(error))
      .finally(() => {
        if (!released.current) {
          released.current = true;
          continueRender(handle);
        }
      });
  }, [family, handle]);
}

export function formatPrice(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency, maximumFractionDigits: 0 }).format(amount);
  } catch {
    return `${Math.round(amount)} ${currency}`;
  }
}

/** What the price covers; older render jobs don't send it (= per person). */
export type PriceBasis = 'PerPerson' | 'Total';

/** "from $899 / person" or "$1,800 total": the price exactly as the customer pays it. */
export function priceLabel(amount: number, currency: string, basis: PriceBasis | undefined): string {
  return basis === 'Total' ? `${formatPrice(amount, currency)} total` : `from ${formatPrice(amount, currency)} / person`;
}
