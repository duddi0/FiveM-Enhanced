import { dispatchNuiEvent } from '../lib/nui';
import type { ChatVisibilityMode } from './types';

const MODES: ChatVisibilityMode[] = ['whenactive', 'visible', 'hidden'];

export function ChatDebugControls() {
  const sendSampleMessage = () => {
    dispatchNuiEvent('chat:message', {
      author: 'System',
      text: '^2Sample message ^7from debugger (^5/ui^7 available).',
      color: [56, 189, 248],
    });
  };

  return (
    <div className="flex flex-col gap-1.5 border-t border-white/10 pt-2.5">
      <p className="text-[10px] font-semibold tracking-wider text-zinc-400 uppercase">Chat</p>
      <div className="grid grid-cols-3 gap-1.5">
        <button
          type="button"
          onClick={() => dispatchNuiEvent('chat:open', { open: true })}
          className="rounded-md border border-sky-400/25 bg-sky-500/15 py-1 text-[11px] font-medium text-sky-100 hover:bg-sky-500/25"
        >
          Open Input
        </button>
        <button
          type="button"
          onClick={sendSampleMessage}
          className="rounded-md border border-white/10 bg-zinc-900 py-1 text-[11px] text-zinc-100 hover:bg-zinc-800"
        >
          Add Msg
        </button>
        <button
          type="button"
          onClick={() => dispatchNuiEvent('chat:clear', {})}
          className="rounded-md border border-white/10 bg-zinc-900 py-1 text-[11px] text-zinc-100 hover:bg-zinc-800"
        >
          Clear
        </button>
      </div>
      <div className="grid grid-cols-3 gap-1.5">
        {MODES.map((mode) => (
          <button
            key={mode}
            type="button"
            onClick={() => dispatchNuiEvent('chat:setVisibility', { mode })}
            className="rounded-md border border-white/10 bg-zinc-900 py-1 text-[10px] text-zinc-300 capitalize hover:bg-zinc-800"
          >
            {mode}
          </button>
        ))}
      </div>
    </div>
  );
}
