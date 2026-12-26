import { useCallback, useEffect, useRef, useState } from "react";
import { useNuiEvent } from "../lib/nui";
import "./gameplay.css";

export function Prompt() {
  const [prompt,set] = useState({label:"",duration:0});
  useNuiEvent<typeof prompt>("world:prompt",set);
  const [slots,setSlots] = useState<string[]>([]);
  const [barVisible,setBarVisible] = useState(false);
  const timerRef = useRef<number | undefined>(undefined);

  const showBar = useCallback((durationMs = 4000) => {
    setBarVisible(true);
    if (timerRef.current !== undefined) window.clearTimeout(timerRef.current);
    timerRef.current = window.setTimeout(() => {
      setBarVisible(false);
      timerRef.current = undefined;
    }, durationMs);
  }, []);

  useEffect(() => () => {
    if (timerRef.current !== undefined) window.clearTimeout(timerRef.current);
  }, []);

  useNuiEvent<string[]>("world:bar", (next) => {
    const list = Array.isArray(next) ? next : [];
    setSlots(list);
    if (list.some(Boolean)) showBar(4000);
    else if (timerRef.current === undefined) setBarVisible(false);
  });

  useNuiEvent<{ durationMs?: number }>("world:barShow", (payload) => {
    showBar(payload?.durationMs ?? 4000);
  });

  return <>
    {prompt.label && <div className="rp-prompt">
      <kbd>{prompt.duration ? "Backspace" : "E"}</kbd>
      {prompt.duration ? "Cancel" : prompt.label}
      {prompt.duration>0 && <i style={{animationDuration:prompt.duration+"ms"}}/>}
    </div>}
    {barVisible && <aside className="rp-bar" aria-label="Quick slots">{slots.map((name,index)=>
      <div key={index}><kbd>{index+1}</kbd>{name || "—"}</div>)}</aside>}
  </>;
}

