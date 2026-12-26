import type { ReactNode } from 'react';

const GTA_COLOR_MAP: Record<string, string> = {
  '0': '#f4f4f5',
  '1': '#f87171',
  '2': '#4ade80',
  '3': '#facc15',
  '4': '#60a5fa',
  '5': '#38bdf8',
  '6': '#c084fc',
  '7': '#f4f4f5',
  '8': '#fb7185',
  '9': '#fb923c',
};

/**
 * Safely renders GTA ^0-^9 color codes as styled React spans without HTML injection.
 */
export function renderFormattedText(text: string): ReactNode {
  if (!text.includes('^')) {
    return text;
  }

  const segments: Array<{ color?: string; content: string }> = [];
  let currentColor: string | undefined;
  let buffer = '';

  for (let i = 0; i < text.length; i++) {
    if (text[i] === '^' && i + 1 < text.length) {
      const code = text[i + 1];
      if (Object.hasOwn(GTA_COLOR_MAP, code)) {
        if (buffer) {
          segments.push({ color: currentColor, content: buffer });
          buffer = '';
        }
        currentColor = code === '0' || code === '7' ? undefined : GTA_COLOR_MAP[code];
        i++;
        continue;
      }
    }
    buffer += text[i];
  }

  if (buffer) {
    segments.push({ color: currentColor, content: buffer });
  }

  return segments.map((seg, idx) =>
    seg.color ? (
      <span key={idx} style={{ color: seg.color }}>
        {seg.content}
      </span>
    ) : (
      <span key={idx}>{seg.content}</span>
    ),
  );
}
