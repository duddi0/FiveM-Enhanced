import type { HudState } from '../types';

interface HudProps {
  hud: HudState;
}

function MeterBar({ label, value, colorClass }: { label: string; value: number; colorClass: string }) {
  const clamped = Math.max(0, Math.min(100, Math.round(value)));
  return (
    <div className="flex flex-col gap-1">
      <div className="flex items-center justify-between text-[11px] font-medium tracking-wide text-zinc-300 uppercase">
        <span>{label}</span>
        <span className="tabular-nums text-zinc-100">{clamped}%</span>
      </div>
      <div className="h-1.5 w-full overflow-hidden rounded-full bg-zinc-800/90" aria-hidden="true">
        <div
          className={`h-full rounded-full transition-[width] duration-150 ${colorClass}`}
          style={{ width: `${clamped}%` }}
        />
      </div>
    </div>
  );
}

export function Hud({ hud }: HudProps) {
  if (!hud.visible) {
    return null;
  }

  return (
    <aside
      aria-label="Player HUD"
      className="pointer-events-none fixed bottom-6 left-[clamp(19rem,18vw,24rem)] flex w-60 flex-col gap-2.5 rounded-xl border border-white/15 bg-zinc-950/85 p-3.5"
    >
      <div className="flex items-center justify-between border-b border-white/10 pb-2">
        <div className="min-w-0">
          <p className="truncate text-sm font-semibold text-zinc-100">{hud.playerName}</p>
          <p className="text-[11px] text-zinc-400 tabular-nums">ID #{hud.serverId}</p>
        </div>
        <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-500/15 px-2 py-0.5 text-[10px] font-semibold tracking-wide text-emerald-300 uppercase">
          <span className="size-1.5 rounded-full bg-emerald-400" aria-hidden="true" />
          {hud.talking ? "Speaking" : "Voice"} · {hud.range ?? 8} m
        </span>
      </div>

      <MeterBar label="Health" value={hud.health} colorClass="bg-emerald-400" />
      <MeterBar label="Armor" value={hud.armor} colorClass="bg-sky-400" />
      <MeterBar label="Hunger" value={hud.hunger ?? 100} colorClass="bg-amber-400" />
      <MeterBar label="Thirst" value={hud.thirst ?? 100} colorClass="bg-sky-300" />
    </aside>
  );
}

