// Screen-space pointer + click ripple (cursor-flyover demo: 26px ring 0.3→1.9, head flashes on click).
import React from 'react';

export const Cursor: React.FC<{ x: number; y: number; click?: number; opacity?: number; scale?: number }> = ({ x, y, click = -1, opacity = 1, scale = 1.6 }) => {
  const active = click >= 0 && click < 1;
  return (
    <>
      {active ? (
        <div style={{ position: 'absolute', left: x, top: y, width: 30 * scale, height: 30 * scale, borderRadius: '50%', border: `${2 * scale}px solid oklch(0.665 0.18 35)`,
          transform: `translate(-50%,-50%) scale(${0.3 + click * 1.6})`, opacity: (1 - click) * 0.85, pointerEvents: 'none' }} />
      ) : null}
      <svg viewBox="0 0 24 24" style={{ position: 'absolute', left: x, top: y, width: 22 * scale, height: 22 * scale, opacity, transformOrigin: '0 0',
        filter: 'drop-shadow(0 3px 5px rgba(0,0,0,.35))', pointerEvents: 'none' }}>
        <path d="M4 2 L4 19 L9 14.4 L12.2 21.5 L15.4 20 L12.2 13 L19 12.6 Z" fill={active && click < 0.4 ? '#ffe6dc' : '#fff'} stroke="#1a2228" strokeWidth={1.1} />
      </svg>
    </>
  );
};
