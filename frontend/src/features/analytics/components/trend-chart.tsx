'use client';

import { useEffect, useRef, useState } from 'react';
import { cn } from '@/lib/utils';
import { formatCount, type DailyMetrics } from '../api';

export type TrendMetric = 'reach' | 'views' | 'engagements' | 'clicks';

const HEIGHT = 240;
const PAD = { top: 12, right: 8, bottom: 26, left: 44 };
const dayLabel = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric', timeZone: 'UTC' });
const fullDay = new Intl.DateTimeFormat(undefined, { weekday: 'short', month: 'short', day: 'numeric', timeZone: 'UTC' });

/** Clean axis steps: 1, 2 or 5 × 10^n, about four of them. */
function niceTicks(max: number) {
  if (max <= 0) return [0, 1];
  const raw = max / 4;
  const pow = 10 ** Math.floor(Math.log10(raw));
  const step = [1, 2, 5, 10].map((m) => m * pow).find((s) => s >= raw) ?? raw;
  const ticks: number[] = [];
  for (let v = 0; v <= max + step * 0.001; v += step) ticks.push(Math.round(v));
  if (ticks[ticks.length - 1] < max) ticks.push(ticks[ticks.length - 1] + step);
  return ticks;
}

function useWidth<T extends HTMLElement>() {
  const ref = useRef<T>(null);
  const [width, setWidth] = useState(0);
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const observer = new ResizeObserver(([entry]) => setWidth(Math.floor(entry.contentRect.width)));
    observer.observe(el);
    return () => observer.disconnect();
  }, []);
  return [ref, width] as const;
}

/**
 * Daily activity as columns (one series: no legend; the card title names it). Each day's band is
 * the hover/focus target; the tooltip repeats the value that the axis approximates.
 */
export function TrendChart({ daily, metric, label }: { daily: DailyMetrics[]; metric: TrendMetric; label: string }) {
  const [ref, width] = useWidth<HTMLDivElement>();
  const [active, setActive] = useState<number | null>(null);

  const values = daily.map((d) => d[metric]);
  const ticks = niceTicks(Math.max(...values, 0));
  const top = ticks[ticks.length - 1] || 1;
  const plotW = Math.max(0, width - PAD.left - PAD.right);
  const plotH = HEIGHT - PAD.top - PAD.bottom;
  const band = daily.length ? plotW / daily.length : 0;
  const barW = Math.max(2, Math.min(24, band - 2)); // 2px surface gap between neighbours, 24px cap
  const y = (v: number) => PAD.top + plotH - (v / top) * plotH;
  const labelEvery = Math.max(1, Math.ceil(daily.length / Math.max(1, Math.floor(plotW / 64))));

  const activeDay = active !== null ? daily[active] : null;
  const tipLeft = active !== null ? PAD.left + band * active + band / 2 : 0;

  return (
    <div ref={ref} className="relative w-full" onPointerLeave={() => setActive(null)}>
      {width > 0 && (
        <svg width={width} height={HEIGHT} role="img" aria-label={`${label} per day`} className="block overflow-visible">
          {ticks.map((t) => (
            <g key={t}>
              <line x1={PAD.left} x2={width - PAD.right} y1={y(t)} y2={y(t)} className="stroke-border" strokeWidth={1} />
              <text x={PAD.left - 8} y={y(t)} dy="0.32em" textAnchor="end" className="fill-muted-foreground text-[11px] tabular-nums">
                {formatCount(t)}
              </text>
            </g>
          ))}

          {daily.map((d, i) => {
            const v = d[metric];
            const h = Math.max(0, y(0) - y(v));
            const x = PAD.left + band * i + (band - barW) / 2;
            const r = Math.min(4, barW / 2, h);
            return (
              <g key={d.date}>
                {h > 0 && (
                  <path
                    d={`M${x},${y(0)} V${y(v) + r} Q${x},${y(v)} ${x + r},${y(v)} H${x + barW - r} Q${x + barW},${y(v)} ${x + barW},${y(v) + r} V${y(0)} Z`}
                    className={cn('fill-[#2a78d6] transition-opacity dark:fill-[#3987e5]', active !== null && active !== i && 'opacity-55')}
                  />
                )}
                {i % labelEvery === 0 && (
                  <text x={PAD.left + band * i + band / 2} y={HEIGHT - 8} textAnchor="middle" className="fill-muted-foreground text-[11px]">
                    {dayLabel.format(new Date(d.date))}
                  </text>
                )}
                {/* Hit target: the whole day band, taller than the mark. */}
                <rect
                  x={PAD.left + band * i}
                  y={PAD.top}
                  width={band}
                  height={plotH}
                  fill="transparent"
                  tabIndex={0}
                  aria-label={`${fullDay.format(new Date(d.date))}: ${v.toLocaleString()} ${label.toLowerCase()}`}
                  onPointerEnter={() => setActive(i)}
                  onFocus={() => setActive(i)}
                  onBlur={() => setActive(null)}
                  className="outline-none"
                />
              </g>
            );
          })}
          <line x1={PAD.left} x2={width - PAD.right} y1={y(0)} y2={y(0)} className="stroke-muted-foreground/40" strokeWidth={1} />
        </svg>
      )}

      {activeDay && (
        <div
          className="pointer-events-none absolute z-10 -translate-x-1/2 rounded-lg border bg-popover px-2.5 py-1.5 text-xs shadow-md"
          style={{ left: Math.min(Math.max(tipLeft, 70), width - 70), top: 0 }}
          role="status"
        >
          <p className="text-sm font-semibold tabular-nums">{activeDay[metric].toLocaleString()}</p>
          <p className="text-muted-foreground">
            {label} · {fullDay.format(new Date(activeDay.date))}
          </p>
        </div>
      )}
    </div>
  );
}
