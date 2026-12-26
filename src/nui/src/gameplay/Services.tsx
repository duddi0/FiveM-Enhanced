import { useEffect, useRef, useState } from 'react';
import { fetchNui, useNuiEvent } from '../lib/nui';

type Menu = { menu:string; title:string; account:number; ticket:string; cash:number; bank:number;
  message:string; options:{key:string;label:string}[]; lines:string[] };
const money = (n:number) => (n/100).toLocaleString('en-US',{style:'currency',currency:'USD'});

export function Services() {
  const ref=useRef<HTMLDialogElement>(null);
  const [data,set]=useState<Menu>();
  const [busy,wait]=useState(false);
  const [value,amount]=useState('');
  const [recipient,target]=useState('');
  useNuiEvent<Menu>('rp:menu',m=>{set(m);wait(false);amount('');target('')});
  useNuiEvent('rp:close',()=>{wait(false);set(undefined)});
  const open = data !== undefined;
  function close() {
    wait(false);
    set(undefined);
    void fetchNui('rp:close').catch(() => {});
  }
  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) return;
    if (!open) {
      if (dialog.open) dialog.close();
      return;
    }
    // A transaction refresh changes the data, not the lifetime of the modal.
    try {
      if (!dialog.open) dialog.showModal();
    } catch {
      close();
      return;
    }
    const heartbeat = window.setInterval(() => {
      if (dialog.open) void fetchNui('rp:alive').catch(() => {});
    }, 2000);
    return () => window.clearInterval(heartbeat);
  }, [open]);
  useEffect(()=>{
    if (!busy || !data) return;
    const timer=window.setTimeout(close,15000);
    return ()=>window.clearTimeout(timer);
  },[busy,data]);
  async function send(key:string){
    if(busy || !data)return;
    wait(true);
    try {
      const result = await fetchNui('rp:submit',{ticket:data.ticket,key,value,recipient});
      if (!result.ok) close();
    } catch { close() }
  }
  return <dialog className="rp-service" ref={ref}
    onCancel={event => { event.preventDefault(); close() }}
    onClose={() => { if (open && !ref.current?.open) close() }}>
    {data && <>
      <button className="rp-exit" onClick={close}>Esc ×</button>
      <small>ENHANCED &nbsp; / &nbsp; ACCOUNT #{data.account}</small>
      <h2>{data.title}</h2>
      <div className="rp-balances"><div>Cash<strong>{money(data.cash)}</strong></div><div>Bank<strong>{money(data.bank)}</strong></div></div>
      {(data.menu==='phone'||data.menu==='home') && <label>Account ID<input maxLength={18} inputMode="numeric" value={recipient} onChange={e=>target(e.target.value)}/></label>}
      {data.menu==='phone' && <label>Contact name or message<input maxLength={120} value={value} onChange={e=>amount(e.target.value)}/></label>}
      {data.menu==='atm' && <>
        <label>Amount ($)<input maxLength={12} inputMode="decimal" value={value} onChange={e=>amount(e.target.value)} placeholder="0.00"/></label>
        <label>Recipient account ID for transfers<input maxLength={18} inputMode="numeric" value={recipient} onChange={e=>target(e.target.value)}/></label>
      </>}
      <section>{data.options.map(o=><button disabled={busy} key={o.key} onClick={()=>void send(o.key)}>{o.label}</button>)}</section>
      <output>{busy?'Working…':data.message}</output>
      {data.lines.map((l,i)=><p key={i}>{l}</p>)}
    </>}
  </dialog>;
}


