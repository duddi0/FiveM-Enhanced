import { useEffect, useMemo, useRef, useState } from 'react';
import type { ChatSuggestion } from './types';

interface ChatInputProps {
  open: boolean;
  suggestions: ChatSuggestion[];
  history: string[];
  onSubmit: (message: string) => void;
  onCancel: () => void;
}

export function ChatInput({
  open,
  suggestions,
  history,
  onSubmit,
  onCancel,
}: ChatInputProps) {
  const [value, setValue] = useState('');
  const [historyIndex, setHistoryIndex] = useState(-1);
  const inputRef = useRef<HTMLInputElement | null>(null);

  useEffect(() => {
    if (open) {
      setValue('');
      setHistoryIndex(-1);
      window.setTimeout(() => inputRef.current?.focus(), 0);
    }
  }, [open]);

  const matchingSuggestions = useMemo(() => {
    if (!value.startsWith('/')) {
      return [];
    }

    const commandToken = value.split(/\s+/)[0].toLowerCase();
    return suggestions
      .filter((s) => s.name.toLowerCase().startsWith(commandToken))
      .slice(0, 6);
  }, [suggestions, value]);

  if (!open) {
    return null;
  }

  const applySuggestion = (name: string) => {
    setValue(`${name} `);
    inputRef.current?.focus();
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = value.trim();
    setValue('');
    onSubmit(trimmed);
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (e.nativeEvent.isComposing) {
      return;
    }

    if (e.key === 'Escape') {
      e.preventDefault();
      setValue('');
      onCancel();
      return;
    }

    if (e.key === 'Tab' && matchingSuggestions.length > 0) {
      e.preventDefault();
      applySuggestion(matchingSuggestions[0].name);
      return;
    }

    if (e.key === 'ArrowUp' && history.length > 0) {
      e.preventDefault();
      const nextIndex = Math.min(historyIndex + 1, history.length - 1);
      setHistoryIndex(nextIndex);
      setValue(history[nextIndex]);
      return;
    }

    if (e.key === 'ArrowDown') {
      e.preventDefault();
      if (historyIndex <= 0) {
        setHistoryIndex(-1);
        setValue('');
      } else {
        const nextIndex = historyIndex - 1;
        setHistoryIndex(nextIndex);
        setValue(history[nextIndex]);
      }
    }
  };

  return (
    <div className="pointer-events-auto mt-2 flex flex-col gap-1.5">
      <form
        onSubmit={handleSubmit}
        className="flex items-center gap-2 rounded-xl border border-white/15 bg-zinc-950/90 px-3 py-2"
      >
        <label htmlFor="fivem-chat-input" className="visually-hidden">
          Chat message or command
        </label>
        <span className="text-xs font-semibold text-sky-400" aria-hidden="true">
          &gt;
        </span>
        <input
          ref={inputRef}
          id="fivem-chat-input"
          type="text"
          value={value}
          maxLength={256}
          onChange={(e) => setValue(e.target.value)}
          onKeyDown={handleKeyDown}
          placeholder="Say something or type /command..."
          autoComplete="off"
          spellCheck={false}
          className="min-w-0 flex-1 bg-transparent text-sm text-zinc-100 placeholder:text-zinc-500 focus:outline-none"
        />
        <span className="text-[10px] text-zinc-500">Enter</span>
      </form>

      {matchingSuggestions.length > 0 && (
        <ul
          aria-label="Command suggestions"
          className="no-scrollbar flex max-h-56 flex-col gap-1 overflow-y-auto rounded-xl border border-white/12 bg-zinc-950/92 p-2 text-xs"
        >
          {matchingSuggestions.map((item) => (
            <li key={item.name}>
              <button
                type="button"
                onClick={() => applySuggestion(item.name)}
                className="flex w-full flex-col items-start rounded-lg px-2 py-1 text-left hover:bg-white/10"
              >
                <div className="flex flex-wrap items-center gap-1.5">
                  <span className="font-mono font-semibold text-sky-300">{item.name}</span>
                  {item.params?.map((param) => (
                    <span
                      key={param.name}
                      className="rounded bg-zinc-800 px-1.5 py-0.5 font-mono text-[10px] text-zinc-300"
                    >
                      [{param.name}]
                    </span>
                  ))}
                </div>
                {item.help && <p className="mt-0.5 text-[11px] text-zinc-400">{item.help}</p>}
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
