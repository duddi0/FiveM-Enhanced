import type { HudState, VehicleHudState } from '../types';
import './hud.css';

const icons = {
  Health: 'M12 21 3.5 12.5C-2 6 7 0 12 7 17 0 26 6 20.5 12.5Z M5 12h4l2-3 2 6 2-3h4',
  Armor: 'M12 2 3.5 5v6q0 7 8.5 11 8.5-4 8.5-11V5Z M12 6v11',
  Hunger: 'M3 10a9 7 0 0 1 18 0Z M2 13h6l3 2 3-2h8 M3 17h18q0 4-4 4H7q-4 0-4-4Z',
  Thirst: 'M12 2Q5 11 5 15a7 7 0 0 0 14 0Q19 11 12 2Z M9 15q0 3 3 3',
  Stamina: 'M14 2 4 14h7l-1 8 10-13h-7Z',
  Stress: 'M2 12h5l3-9 4 18 3-9h5',
  Oxygen: 'M3 12h10a4 4 0 1 0-4-4 M2 16h15a3 3 0 1 1-3 3 M17 10h2a3 3 0 1 0-3-3',
  Voice: 'M9 5a3 3 0 0 1 6 0v7a3 3 0 0 1-6 0Z M5 10v2a7 7 0 0 0 14 0v-2 M12 19v3',
  Radio: 'M7 7V2 M5 7h14v14H5Z M9 11h6 M9 15h6 M9 18h3',
  Parachute: 'M2 12a10 10 0 0 1 20 0Z M2 12l10 10 10-10 M8 12q0-8 4-10 4 2 4 10 M12 22 8 12 M12 22l4-10',
  Belt: 'M7 9a3 3 0 1 0 0-6 3 3 0 0 0 0 6 M4 21v-6q0-4 4-4h5q4 0 4 4v6 M3 18h15 M6 21 21 4',
  Cash: 'M2 5h20v14H2Z M9 12a3 3 0 1 0 6 0 3 3 0 1 0-6 0 M5 12h.1M19 12h.1',
  Bank: 'M2 8 12 2l10 6Z M5 11v7 M12 11v7 M19 11v7 M2 21h20',
};

function Icon({name}:{name:keyof typeof icons}) {
  return <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor"
    strokeWidth="1.85" strokeLinejoin="round" strokeLinecap="round"><path d={icons[name]}/></svg>;
}

const dollars = new Intl.NumberFormat('en-US',{style:'currency', currency:'USD'});
const money = (n?:number|null) => n == null ? '—' : dollars.format(n/100);
const pct = (n:number) => Math.min(100,Math.max(0,Math.round(n)));
const metrics = [
  ['health','Health','#ff777f'],['armor','Armor','#81acff'],['hunger','Hunger','#ffc372'],
  ['thirst','Thirst','#56d3ff'],['stamina','Stamina','#99e48b'],['stress','Stress','#ce9bff'],
  ['oxygen','Oxygen','#74e8de']
] as const;

function Vehicle({car}:{car:VehicleHudState}) {
  const showGear = car.belt !== 'N/A' || car.nitro;
  const lines = [
    ['Engine health', car.engine],
    ['Fuel', car.fuel],
    ...(car.belt !== 'N/A' ? [['Harness health', car.harness] as const] : []),
  ] as const;
  return <aside aria-label="Vehicle HUD" className="eh-panel eh-drive">
    <div className="eh-speed">
      <strong>{String(Math.round(car.speed)).padStart(3,'0')}</strong><span>km/h</span>
      {car.altitude != null && <div><small>Altitude</small><b>{car.altitude} m</b></div>}
    </div>
    <div className="eh-track"><i style={{width:pct(car.speed/3)+'%'}}/></div>
    {showGear && <div className="eh-gear">
      {car.belt !== 'N/A' && <span className={car.belt==='Off'?'eh-alert':''}><Icon name="Belt"/>Seatbelt <b>{car.belt}</b></span>}
      {car.nitro && <span className="eh-on">Nitro <b>Active</b></span>}
    </div>}
    {lines.map(([label,v])=>
      <div className="eh-line" key={label}>
        <span>{label}</span>
        <div className="eh-track"><i style={{width:pct(v??0)+'%',background:v!=null && v<=20?'#ff777f':undefined}}/></div>
        <b>{v==null?'N/A':pct(v)+'%'}</b>
      </div>)}
  </aside>;
}

export function Hud({hud}:{hud:HudState}) {
  if(!hud.visible) return null;
  const visibleMetrics = metrics.filter(([key]) => {
    const raw = hud[key];
    switch (key) {
      case 'armor':
      case 'stress':
        return raw != null && pct(raw) > 0;
      case 'stamina':
        return raw != null && pct(raw) < 100;
      case 'oxygen':
        return Boolean(hud.underwater) || (raw != null && pct(raw) < 100);
      default:
        return true;
    }
  });
  const showVoice = Boolean(hud.talking || hud.voiceVisible);
  const showRadio = (hud.radio ?? 0) > 0 || Boolean(hud.transmitting);
  const showParachute = hud.parachute != null && hud.parachute !== 'None';
  const showFooter = showVoice || showRadio || showParachute;

  return <div className="eh" aria-label="Player HUD">
    {hud.walletVisible && <aside className="eh-panel eh-wallet">
      <header><strong>{hud.playerName}</strong><small>ID {hud.serverId}</small></header>
      <div><Icon name="Cash"/>Cash<b>{money(hud.cash)}</b></div>
      <div><Icon name="Bank"/>Bank<b>{money(hud.bank)}</b></div>
    </aside>}
    <aside className="eh-panel eh-player">
      <section className="eh-vitals">
        {visibleMetrics.map(([key,name,color])=>{
          const raw=hud[key];
          const value=pct(raw??0);
          const warn=raw!=null && (key==='stress'?value>=80:key!=='armor' && value<=15);
          return <div key={key} className={warn?'eh-alert':''} aria-label={name}>
            <div className="eh-gauge" style={{color:warn?'#ff777f':color}}>
              <svg viewBox="0 0 44 44" aria-hidden="true">
                <circle cx="22" cy="22" r="19" fill="none" stroke="#364054" strokeWidth="3"/>
                <circle cx="22" cy="22" r="19" pathLength="100" fill="none" stroke="currentColor"
                  strokeWidth="3" strokeLinecap="round" strokeDasharray={value+' 100'} transform="rotate(-90 22 22)"/>
              </svg>
              <Icon name={name}/>
            </div>
            <b>{raw==null?'—':value+'%'}</b><small>{name}</small>
          </div>;
        })}
      </section>
      {showFooter && <footer>
        {showVoice && <span className={hud.talking?'eh-on':''}><Icon name="Voice"/>Voice
          <i aria-label="Voice volume">{[3,8,20].map(n=><em key={n} style={{opacity:n<=(hud.range??8)?1:.25}}/>)}</i>
          <b>{hud.range??8} m</b></span>}
        {showRadio && <span className={hud.transmitting?'eh-on':''}><Icon name="Radio"/>Radio <b>{hud.radio?'CH '+hud.radio:'Off'}</b></span>}
        {showParachute && <span><Icon name="Parachute"/>Parachute <b>{hud.parachute}</b></span>}
      </footer>}
    </aside>
    {hud.vehicle && <Vehicle car={hud.vehicle}/>}
  </div>;
}
