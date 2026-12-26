function Palm({ x, y, scale }: { x:number; y:number; scale:number }) {
  return <g transform={`translate(${x} ${y}) scale(${scale})`} fill="#0c1225">
    <path d="M-6 0 Q-14 170 -78 510 H-38 Q5 140 6 0Z" />
    {[-105,-77,-50,-20,8,36,65,94,127,155].map((r,i) =>
      <path key={r} transform={`rotate(${r}) scale(${i%2 ? .76 : 1})`}
        d="M0 0 Q105 -88 185 27 Q154 0 143 5 L142 -4 137 4 119 -2 112 -14 114 -2 95 -6 90 -20 89 -5 68 -8 60 -21 62 -6 42 -4 37 -13 36 -3Z"/>)}
  </g>
}

export function Skyline() {
  return <svg aria-hidden="true" className="auth-art" viewBox="0 0 900 1000" preserveAspectRatio="xMidYMid slice">
    <defs>
      <linearGradient id="dusk" x2="0" y2="1">
        <stop stopColor="#10162f"/><stop offset=".28" stopColor="#594375"/>
        <stop offset=".52" stopColor="#df6978"/><stop offset=".7" stopColor="#ffac73"/><stop offset="1" stopColor="#25203f"/>
      </linearGradient>
      <linearGradient id="sun" x2="0" y2="1"><stop stopColor="#ffe6ae"/><stop offset="1" stopColor="#ff8662"/></linearGradient>
      <pattern id="windows" width="24" height="32" patternUnits="userSpaceOnUse">
        <path fill="#fda37c" opacity=".62" d="M3 4h6v3H3zM14 14h6v3h-6zM3 24h6v3H3z"/>
      </pattern>
    </defs>
    <path fill="url(#dusk)" d="M0 0H900V1000H0Z"/>
    {Array.from({length:82},(_,i)=><circle key={i} cx={i*193%900} cy={i*i*47%410} r={i%3===0?1.6:.8} fill="#fff" opacity=".5"/>)}
    <circle cx="502" cy="506" r="189" fill="url(#sun)"/>
    {[452,480,506,533,561,591].map((y,i)=><rect key={y} x="300" y={y} width="410" height={i*2+1} fill="#e36f78"/>)}
    <path fill="#a4516f" d="M0 477L120 526 187 500 321 581 433 546 560 605 742 490 900 532V800H0Z"/>
    <path fill="#633e64" d="M0 544L213 623 430 601 549 660 720 574 900 511V810H0Z"/>
    {Array.from({length:32},(_,i)=><rect key={i} x={i*30} y={630-i*37%96} width="33" height="220" fill="#433359"/>)}
    {[102,180,135,201,96,156,244,192,301,230,164,210,120,172,90,135].map((h,i)=>
      <g key={i} transform={`translate(${i*59-20} ${772-h})`}>
        <path d="M0 0H56V330H0Z M9 0V-9H47V0Z" fill="#201f40"/>
        {i===8 && <path d="M12 -9V-30H26V-71H29V-30H44V-9Z" fill="#201f40"/>}
        <rect x="6" y="8" width="44" height={h} fill="url(#windows)"/>
      </g>)}
    <path d="M0 684Q420 843 900 674V1000H0Z" fill="#11182e"/>
    <Palm x={91} y={297} scale={1.38}/><Palm x={778} y={553} scale={.88}/>
    <Palm x={230} y={634} scale={.56}/>
    <path fill="#0c1225" d="M0 754Q520 860 900 746V1000H0Z"/>
  </svg>
}
