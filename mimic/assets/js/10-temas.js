/* mimic — Temas (Fase 2): os fronts PS1/PS2/PS3 ganham todas as funções do mimic.
   • Ponte: com um front aberto, ConsoleHub.for(...) entrega o console escolhido no tema (SNES, N64…), não só o do front.
   • Menu do tema (botão "☰ mimic" ou F1 dentro do front): console, biblioteca, ports, buscar, downloads, loja, configurações.
   • Telas do mimic por cima: o tema é "minimizado" (fica carregado, no mesmo lugar) e o botão "Voltar ao tema" traz de volta. */
(function(){
 'use strict';
 const FRONTS={
  ps1:{shell:'ps1Shell',frame:'ps1Frame',away:'ps2-away',html:'assets/ps1-front.html',name:'Estante 32 Bits',accent:'#e8112d',tag:'PS1',
   get mode(){return ps1Mode},set mode(v){ps1Mode=v}},
  ps2:{shell:'ps2Shell',frame:'ps2Frame',away:'ps2-away',html:'assets/ps2-front.html',name:'Torre Azul',accent:'#3b82f6',tag:'PS2',
   get mode(){return ps2Mode},set mode(v){ps2Mode=v}},
  ps3:{shell:'ps3Shell',frame:'ps3Frame',away:'ps3-away',html:'assets/ps3-front.html',name:'Nostalgia OS',accent:'#cbd5e1',tag:'PS3',
   get mode(){return ps3Mode},set mode(v){ps3Mode=v}}};
 const $id=id=>document.getElementById(id);
 const VIEW_KEY=f=>'mimic_tema_console_'+f;
 let mini=null;   /* front minimizado (o jogador está numa tela do mimic) */

 const openFront=()=>Object.keys(FRONTS).find(k=>FRONTS[k].mode===k)||null;
 const viewOf=f=>{try{return localStorage.getItem(VIEW_KEY(f))||f}catch{return f}};
 const sysName=id=>{try{const s=sysById(id);return s?s.name:String(id).toUpperCase()}catch{return String(id).toUpperCase()}};
 const consoles=()=>{try{return [...gamesBySystem.keys()].filter(k=>(gamesBySystem.get(k)||[]).some(g=>!g.portId)).sort((a,b)=>sysName(a).localeCompare(sysName(b)))}catch{return[]}};

 /* ---------- ponte: o front pede "ps2", recebe o console escolhido no tema ---------- */
 const baseFor=window.ConsoleHub.for;
 window.ConsoleHub.for=sys=>baseFor(FRONTS[sys]?viewOf(sys):sys);
 Object.defineProperty(window,'PS1Hub',{configurable:true,get:()=>baseFor(viewOf('ps1'))});

 /* ---------- minimizar / voltar ---------- */
 const pill=document.createElement('button');
 pill.type='button';pill.className='mt-back';pill.hidden=true;pill.dataset.nav='1';
 pill.onclick=()=>restore();
 document.body.append(pill);
 /* pausa/volta igual para os 3 temas: música e sons que o tema criou (rastreados em watch) e o controle */
 function quiet(w,on){
  try{
   if(on){
    w.__mtResume=[];
    for(const m of w.__mtMedia||[])if(!m.paused){m.pause();w.__mtResume.push(m)}
    for(const c of w.__mtCtx||[])if(c.state==='running'){c.suspend().catch(()=>{});w.__mtResume.push(c)}
    Object.defineProperty(w.navigator,'getGamepads',{configurable:true,value:()=>[]});   /* o tema escondido não reage ao controle */
   }else{
    delete w.navigator.getGamepads;
    for(const x of w.__mtResume||[]){try{x.play?x.play().catch(()=>{}):x.resume().catch(()=>{})}catch{}}
    w.__mtResume=[];
   }}catch(e){console.warn('Tema (pausa):',e)}}
 function watch(w){
  if(w.__mtWatched)return;w.__mtWatched=true;w.__mtMedia=new Set();w.__mtCtx=new Set();
  const play=w.HTMLMediaElement.prototype.play;
  w.HTMLMediaElement.prototype.play=function(){w.__mtMedia.add(this);return play.apply(this,arguments)};
  for(const k of ['AudioContext','webkitAudioContext']){const C=w[k];if(!C)continue;
   w[k]=function(...a){const c=new C(...a);w.__mtCtx.add(c);return c};w[k].prototype=C.prototype}}
 function minimize(){
  const f=openFront();if(!f)return false;const F=FRONTS[f];
  $id(F.shell)?.classList.remove('open');document.querySelector('.app')?.classList.remove(F.away);
  try{const w=$id(F.frame).contentWindow;quiet(w,true);if(f==='ps2')w.postMessage({type:'ARCADE_HUB_SUSPEND_PS2'},'*')}catch{}
  F.mode='mini-'+f;mini=f;   /* o Esc do mimic não fecha o tema enquanto ele está minimizado */
  pill.innerHTML='<span>◀</span> Voltar ao tema <b></b>';pill.querySelector('b').textContent=F.name;pill.hidden=false;
  return true}
 function restore(){
  if(!mini)return;const f=mini,F=FRONTS[f];mini=null;pill.hidden=true;
  $id('settingsModal')?.classList.remove('open');
  document.querySelectorAll('.modal-backdrop.open').forEach(m=>m.classList.remove('open'));
  if(!$id('search')?.hidden)try{closeSearch()}catch{}
  F.mode=f;$id(F.shell)?.classList.add('open');document.querySelector('.app')?.classList.add(F.away);
  try{const w=$id(F.frame).contentWindow;quiet(w,false);if(f==='ps2')w.postMessage({type:'ARCADE_HUB_RESUME_PS2'},'*');w.focus()}catch{}}
 /* abre uma tela do mimic por cima do tema */
 function over(action){minimize();setTimeout(()=>{try{action()}catch(e){console.warn('Tema:',e)}},60)}

 /* ---------- trocar o console mostrado no tema (recarrega só o front) ---------- */
 async function setConsole(f,sys){
  try{localStorage.setItem(VIEW_KEY(f),sys)}catch{}
  const F=FRONTS[f],frame=$id(F.frame);if(!frame)return;
  try{const html=await fetch(F.html,{cache:'no-store'}).then(r=>r.text());
   /* mesmo aperto de mão da abertura normal: PING até o front responder READY, aí START */
   frame.addEventListener('load',()=>{
    const w=frame.contentWindow;let started=false,tries=0;
    const onMsg=e=>{if(e.source!==w||e.data?.type!=='ARCADE_HUB_'+F.tag+'_READY'||started)return;started=true;removeEventListener('message',onMsg);
     try{w.postMessage({type:'ARCADE_HUB_START_'+F.tag},'*');w.focus()}catch{}};
    addEventListener('message',onMsg);
    const ping=()=>{if(started||tries++>20){removeEventListener('message',onMsg);return}try{w.postMessage({type:'ARCADE_HUB_PING_'+F.tag},'*')}catch{}setTimeout(ping,300)};
    ping()},{once:true});
   frame.srcdoc=html;
   try{toast('Tema mostrando: '+sysName(sys))}catch{}
  }catch(e){try{toast('Não consegui trocar o console: '+e.message)}catch{}}}

 /* ---------- menu do tema, desenhado dentro do front (mesma origem) ---------- */
 function inject(f){
  const F=FRONTS[f],frame=$id(F.frame);let doc;try{doc=frame.contentDocument;watch(frame.contentWindow)}catch{return}
  if(!doc||!doc.body||doc.getElementById('mtMenuBtn'))return;
  const css=doc.createElement('style');
  css.textContent='#mtMenuBtn{position:fixed;bottom:14px;right:14px;z-index:2147483000;display:flex;align-items:center;gap:8px;padding:8px 14px;border-radius:999px;border:1px solid #ffffff40;background:#0009;color:#fff;font:700 13px "Segoe UI",system-ui,sans-serif;cursor:pointer;backdrop-filter:blur(8px);opacity:.75;transition:opacity .15s}'+
   '#mtMenuBtn:hover,#mtMenuBtn:focus-visible{opacity:1;outline:2px solid '+F.accent+'}#mtMenuBtn kbd{font:700 10px monospace;padding:1px 5px;border-radius:4px;background:#ffffff26}'+
   '#mtMenu{position:fixed;bottom:60px;right:14px;z-index:2147483000;width:300px;max-height:calc(100vh - 80px);overflow:auto;padding:12px;border-radius:14px;background:#0f0f14f2;border:1px solid #ffffff26;border-top:3px solid '+F.accent+';box-shadow:0 20px 60px #000c;color:#f2f0f5;font:14px "Segoe UI",system-ui,sans-serif;backdrop-filter:blur(10px)}'+
   '#mtMenu[hidden]{display:none}#mtMenu h4{margin:6px 6px 8px;font-size:11px;letter-spacing:.1em;text-transform:uppercase;color:#a9a5b3}'+
   '#mtMenu select{width:100%;padding:9px 10px;border-radius:9px;border:1px solid #ffffff2a;background:#1b1b22;color:#fff;font:inherit;margin-bottom:8px}'+
   '#mtMenu button{display:flex;align-items:center;gap:10px;width:100%;padding:10px 12px;border:0;border-radius:9px;background:transparent;color:inherit;font:600 14px "Segoe UI",system-ui,sans-serif;text-align:left;cursor:pointer}'+
   '#mtMenu button:hover,#mtMenu button:focus-visible{background:#ffffff14;outline:none;box-shadow:inset 3px 0 0 '+F.accent+'}#mtMenu .mt-i{width:20px;text-align:center}#mtMenu .mt-x{color:#ff9a9a}';
  doc.head.append(css);
  const btn=doc.createElement('button');btn.id='mtMenuBtn';btn.type='button';btn.innerHTML='☰ mimic <kbd>F1</kbd>';
  const menu=doc.createElement('div');menu.id='mtMenu';menu.hidden=true;menu.setAttribute('role','menu');
  const cur=viewOf(f),list=consoles();if(!list.includes(cur))list.unshift(cur);
  menu.innerHTML='<h4>Console mostrado no tema</h4><select aria-label="Console"></select><h4>mimic</h4>';
  const sel=menu.querySelector('select');
  for(const s of list){const o=doc.createElement('option');o.value=s;o.textContent=sysName(s)+((gamesBySystem.get(s)||[]).length?' ('+(gamesBySystem.get(s)||[]).filter(g=>!g.portId).length+')':'');if(s===cur)o.selected=true;sel.append(o)}
  sel.onchange=()=>{menu.hidden=true;setConsole(f,sel.value)};
  const item=(icon,label,fn,cls)=>{const b=doc.createElement('button');b.type='button';b.setAttribute('role','menuitem');if(cls)b.className=cls;b.innerHTML='<span class="mt-i">'+icon+'</span><span></span>';b.lastChild.textContent=label;b.onclick=()=>{menu.hidden=true;fn()};menu.append(b)};
  item('▦','Biblioteca completa',()=>over(()=>goTab('games')));
  item('🧩','Ports',()=>over(()=>goTab('ports')));
  item('🔍','Buscar',()=>over(()=>openSearch()));
  item('＋','Adicionar jogos',()=>over(()=>$id('bAdd')?.click()));
  item('⬇','Downloads',()=>over(()=>goTab('downloads')));
  item('🛍','Loja',()=>over(()=>goTab('loja')));
  item('🖼','Galeria',()=>over(()=>goTab('gallery')));
  item('⚙','Configurações',()=>over(()=>openSettings()));
  item('⏏','Sair do tema',()=>{const C=CONSOLE_FRONT[f];C?.close()},'mt-x');
  const toggle=()=>{menu.hidden=!menu.hidden;if(!menu.hidden)setTimeout(()=>sel.focus(),20)};
  btn.onclick=toggle;
  doc.addEventListener('keydown',e=>{
   if(e.key==='F1'){e.preventDefault();e.stopPropagation();toggle()}
   else if(e.key==='Escape'&&!menu.hidden){e.preventDefault();e.stopPropagation();menu.hidden=true;btn.focus()}},true);
  doc.body.append(btn,menu);
 }
 /* cada vez que um front carrega (ou recarrega com outro console), o menu é colocado nele */
 for(const f of Object.keys(FRONTS)){const fr=$id(FRONTS[f].frame);if(fr)fr.addEventListener('load',()=>setTimeout(()=>inject(f),300))}
 /* fechar o tema de vez também esconde o botão de voltar */
 setInterval(()=>{if(mini&&FRONTS[mini].mode!=='mini-'+mini){mini=null;pill.hidden=true}},1000);

 window.MimicThemes={minimize,restore,setConsole,isMinimized:()=>!!mini,
  /* para consoleApi de consoles sem front próprio (SNES, N64…): fechar = fechar o front aberto */
  frontOf(){const f=openFront()||mini;return f?{close:()=>{if(mini)restore();CONSOLE_FRONT[f].close()},mode:()=>FRONTS[f].mode===f,emu:''}:null}};
})();
