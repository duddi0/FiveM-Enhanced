import { useState } from "react";
import { useNuiEvent } from "../lib/nui";
import "./gameplay.css";

export function Prompt() {
  const [prompt,set] = useState({label:"",duration:0});
  useNuiEvent<typeof prompt>("world:prompt",set);
  const [slots,bar] = useState<string[]>([]);
  useNuiEvent<string[]>("world:bar",bar);
  if (!prompt.label) return slots.some(Boolean) ? <aside className="rp-bar" aria-label="Quick slots">{slots.map((name,index)=>
    <div key={index}><kbd>{index+1}</kbd>{name || "—"}</div>)}</aside> : null;
  return <div className="rp-prompt">
    <kbd>{prompt.duration ? "Backspace" : "E"}</kbd>
    {prompt.duration ? "Cancel" : prompt.label}
    {prompt.duration>0 && <i style={{animationDuration:prompt.duration+"ms"}}/>}
  </div>;
}

