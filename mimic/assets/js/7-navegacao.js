/* mimic — navegação com mouse, touch e teclado (além do controle):
   - setas nas laterais de cada fileira (aparecem ao passar o mouse; somem quando não há mais nada daquele lado)
   - arrastar a fileira com o mouse/dedo, com embalo; um arraste nunca abre o jogo sem querer
   - Shift + roda (ou rolagem lateral do touchpad) anda para os lados
   - "Ver tudo" no título da fileira: mostra os cards em grade; "Ver em fileira" volta
   - botão "voltar ao topo", botão "voltar" do mouse = Voltar, botão direito no card = Opções
   - barra de dicas própria quando o mouse está em uso
   - respeita "reduzir movimento" do Windows */
(function(){
 'use strict';
 const $=s=>document.querySelector(s);
 const reduce={get matches(){return window.HubMotion?HubMotion.reduced():false}};   // mesma preferência do 8-suavidade.js
 const smooth=()=>reduce.matches?'auto':'smooth';
 const ICON=n=>window.HubIcon?HubIcon(n):'';
 const CHEV={l:'<svg class="hi" viewBox="0 0 24 24" aria-hidden="true"><path d="M14.5 5.5 8 12l6.5 6.5"/></svg>',r:'<svg class="hi" viewBox="0 0 24 24" aria-hidden="true"><path d="M9.5 5.5 16 12l-6.5 6.5"/></svg>',
  up:'<svg class="hi" viewBox="0 0 24 24" aria-hidden="true"><path d="M5.5 14.5 12 8l6.5 6.5"/></svg>',grid:'<svg class="hi" viewBox="0 0 24 24" aria-hidden="true"><rect x="4" y="4" width="6.5" height="6.5" rx="1.2"/><rect x="13.5" y="4" width="6.5" height="6.5" rx="1.2"/><rect x="4" y="13.5" width="6.5" height="6.5" rx="1.2"/><rect x="13.5" y="13.5" width="6.5" height="6.5" rx="1.2"/></svg>',
  rows:'<svg class="hi" viewBox="0 0 24 24" aria-hidden="true"><rect x="3.5" y="7" width="5" height="10" rx="1.2"/><rect x="9.5" y="7" width="5" height="10" rx="1.2"/><rect x="15.5" y="7" width="5" height="10" rx="1.2"/></svg>'};
 const isRow=el=>el&&el.classList&&el.classList.contains('row')&&el.closest('.shelf');

 /* ---------------- controles no cabeçalho da fileira (como no RecompLauncher): Ver tudo · ‹ · 1 de N · › ---------------- */
 function stepOf(row){
  const t=row.querySelector(':scope > .tile, :scope > button.tile, :scope > .gcard');if(!t)return Math.max(200,row.clientWidth*0.85);
  const w=t.getBoundingClientRect().width,gap=parseFloat(getComputedStyle(row).columnGap)||16,per=Math.max(1,Math.floor((row.clientWidth-gap)/(w+gap)));
  return per*(w+gap);
 }
 /* setas: desliza a fileira com aceleração/desaceleração (sem o encaixe brigar no meio do caminho) */
 function glide(row,dx){
  const max=row.scrollWidth-row.clientWidth,from=row.__glideTo!=null?row.__glideTo:row.scrollLeft,to=Math.max(0,Math.min(max,from+dx));
  if(reduce.matches){row.scrollLeft=to;return}
  // Obs.: a rolagem 'smooth' nativa vira instantânea quando o Windows está com "Mostrar animações" desligado,
  // por isso animamos aqui. Antes de andar, decodifica as capas da próxima página (era isso que engasgava).
  row.__glideTo=to;
  const L=Math.min(from,to)-50,R=Math.max(from,to)+row.clientWidth+50,base=row.getBoundingClientRect().left-row.scrollLeft,dec=[];
  for(const t of row.children){const x=t.offsetLeft;if(x+t.offsetWidth<L||x>R)continue;t.querySelectorAll('img').forEach(i=>{i.loading='eager';if(i.decode)dec.push(i.decode().catch(()=>{}))})}
  const go=()=>{
   cancelAnimationFrame(row.__glide);
   const start=row.scrollLeft,t0=performance.now(),dur=460,ease=t=>t<.5?4*t*t*t:1-Math.pow(-2*t+2,3)/2;
   row.style.scrollBehavior='auto';row.style.scrollSnapType='none';
   const step=now=>{const t=Math.min(1,(now-t0)/dur);row.scrollLeft=Math.round(start+(to-start)*ease(t));
    if(t<1)row.__glide=requestAnimationFrame(step);else{row.__glide=0;row.__glideTo=null;row.style.scrollBehavior='';row.style.scrollSnapType=''}};
   row.__glide=requestAnimationFrame(step);
  };
  Promise.race([Promise.all(dec),new Promise(r=>setTimeout(r,120))]).then(go);
 }
 /* Ver tudo / Ver em fileira: os cards entram em cascata */
 function popIn(row){
  if(reduce.matches||!row.animate)return;
  // espera o layout da grade assentar e anima só o que está visível (só opacidade/transform = GPU)
  requestAnimationFrame(()=>{
   const vh=innerHeight,vis=[];
   for(const t of row.children){const r=t.getBoundingClientRect();if(r.bottom>0&&r.top<vh&&r.right>0&&r.left<innerWidth)vis.push(t);if(vis.length>=24)break}
   vis.forEach((t,i)=>t.animate([{opacity:0,transform:'translateY(10px)'},{opacity:1,transform:'none'}],
    {duration:260,delay:i*14,easing:'cubic-bezier(.2,.7,.2,1)',fill:'backwards'}));
  });
 }
 function ensureArrows(shelf){
  if(!shelf||shelf.__nav)return shelf&&shelf.__nav;
  const row=shelf.querySelector(':scope > .row'),h=shelf.querySelector(':scope > h2');if(!row||!h)return null;
  const ctl=document.createElement('span');ctl.className='row-ctl';
  const all=document.createElement('button');all.type='button';all.className='row-all';all.tabIndex=-1;
  const mkB=(dir)=>{const b=document.createElement('button');b.type='button';b.className='row-btn '+dir;b.tabIndex=-1;b.innerHTML=dir==='prev'?CHEV.l:CHEV.r;
   b.setAttribute('aria-label',dir==='prev'?'Página anterior':'Próxima página');
   b.addEventListener('click',e=>{e.stopPropagation();glide(row,(dir==='prev'?-1:1)*stepOf(row))});return b};
  const prev=mkB('prev'),next=mkB('next'),count=document.createElement('span');count.className='row-count';
  ctl.append(all,prev,count,next);h.append(ctl);
  const grid=on=>{shelf.classList.toggle('as-grid',on);all.innerHTML=on?'Ver em fileira':'Ver tudo';all.setAttribute('aria-pressed',String(on))};
  all.addEventListener('click',e=>{e.stopPropagation();const on=!shelf.classList.contains('as-grid');grid(on);row.scrollLeft=0;if(!on)shelf.scrollIntoView({block:'start',behavior:smooth()});upd();popIn(row)});
  grid(false);
  const upd=()=>{
   const st=row.__st&&row.__stW===row.clientWidth?row.__st:(row.__stW=row.clientWidth,row.__st=stepOf(row)),extra=row.scrollWidth-row.clientWidth,pages=extra>4?Math.ceil(extra/st)+1:1;
   const cur=row.scrollLeft>=extra-2?pages:Math.min(pages,Math.round(row.scrollLeft/st)+1);
   const asGrid=shelf.classList.contains('as-grid');
   const set=(el,k,v)=>{if(el[k]!==v)el[k]=v};
   set(ctl,'hidden',pages<=1&&!asGrid);
   set(all,'hidden',!!row.__virtual);   // fileiras enormes (biblioteca) já têm "Carregar mais"
   set(prev,'hidden',asGrid);set(next,'hidden',asGrid);set(count,'hidden',asGrid);
   set(prev,'disabled',cur<=1);set(next,'disabled',cur>=pages);
   const txt=cur+' de '+pages;if(count.textContent!==txt)count.textContent=txt;
  };
  row.addEventListener('scroll',()=>{if(!shelf.__raf)shelf.__raf=requestAnimationFrame(()=>{shelf.__raf=0;upd()})},{passive:true});
  shelf.__nav={row,upd};upd();
  return shelf.__nav;
 }
 addEventListener('resize',()=>document.querySelectorAll('.shelf').forEach(s=>s.__nav&&s.__nav.upd()),{passive:true});
 // controles prontos em toda fileira que aparece
 const prep=()=>document.querySelectorAll('#shelves .shelf').forEach(s=>{const n=ensureArrows(s);if(n)n.upd()});
 let prepT=0;const schedulePrep=()=>{clearTimeout(prepT);prepT=setTimeout(prep,150)};
 const watchShelves=()=>{const s=document.getElementById('shelves');if(!s)return setTimeout(watchShelves,500);new MutationObserver(schedulePrep).observe(s,{childList:true});schedulePrep()};
 watchShelves();
 // o número de páginas muda quando a fileira ganha cards (catálogo carregando em partes): confere ao passar o mouse
 document.addEventListener('pointerenter',e=>{const sh=e.target&&e.target.classList&&e.target.classList.contains('shelf')?e.target:null;if(sh&&sh.__nav)sh.__nav.upd()},true);
 /* ---------------- arrastar com mouse/dedo (com embalo) ---------------- */
 let drag=null,suppressClick=false;
 document.addEventListener('pointerdown',e=>{
  if(e.button!==0)return;const row=e.target.closest&&e.target.closest('.row');if(!isRow(row)||row.closest('.as-grid'))return;
  if(e.target.closest('.row-ctl,input,select,textarea'))return;
  drag={row,id:e.pointerId,x:e.clientX,left:row.scrollLeft,moved:false,last:e.clientX,t:performance.now(),v:0,type:e.pointerType};
 },{passive:true});
 document.addEventListener('pointermove',e=>{
  if(!drag||e.pointerId!==drag.id)return;
  const dx=e.clientX-drag.x;
  if(!drag.moved){if(Math.abs(dx)<7)return;drag.moved=true;drag.row.classList.add('dragging');drag.row.style.scrollBehavior='auto';try{drag.row.setPointerCapture(e.pointerId)}catch(_){}}
  if(drag.type==='touch')return;   // no touch o navegador já rola sozinho
  drag.row.scrollLeft=drag.left-dx;
  const now=performance.now(),dt=now-drag.t;if(dt>0){drag.v=0.8*((drag.last-e.clientX)/dt)+0.2*drag.v;drag.last=e.clientX;drag.t=now}
 },{passive:true});
 const endDrag=e=>{
  if(!drag||(e&&e.pointerId!==drag.id))return;const d=drag;drag=null;
  if(!d.moved)return;
  suppressClick=true;setTimeout(()=>suppressClick=false,0);
  d.row.classList.remove('dragging');
  let v=d.v*16;   // px por quadro
  if(reduce.matches||Math.abs(v)<1||d.type==='touch'){d.row.style.scrollBehavior='';return}
  const step=()=>{d.row.scrollLeft+=v;v*=0.94;if(Math.abs(v)>0.5)requestAnimationFrame(step);else d.row.style.scrollBehavior=''};requestAnimationFrame(step);
 };
 document.addEventListener('pointerup',endDrag,{passive:true});document.addEventListener('pointercancel',endDrag,{passive:true});
 // depois de arrastar, o clique que vem junto não abre o card
 document.addEventListener('click',e=>{if(suppressClick){e.preventDefault();e.stopPropagation();suppressClick=false}},true);
 document.addEventListener('dragstart',e=>{if(e.target.closest&&e.target.closest('.row'))e.preventDefault()});

 /* roda: Shift + roda anda para os lados nativamente no Chromium (sem ouvinte que trave a rolagem) */

 /* ---------------- voltar ao topo ---------------- */
 const top=document.createElement('button');top.type='button';top.className='to-top';top.innerHTML=CHEV.up;top.title='Voltar ao topo';top.setAttribute('aria-label','Voltar ao topo');top.tabIndex=-1;
 document.body.append(top);
 top.addEventListener('click',()=>{const s=$('#shelves');if(s)s.scrollTo({top:0,behavior:smooth()});const f=s&&s.querySelector('.tile');if(f)f.focus({preventScroll:true})});
 document.addEventListener('scroll',e=>{if(e.target&&e.target.id==='shelves')top.classList.toggle('show',e.target.scrollTop>window.innerHeight*0.9)},{capture:true,passive:true});

 /* ---------------- botões do mouse ---------------- */
 const key=k=>document.dispatchEvent(new KeyboardEvent('keydown',{key:k,bubbles:true,cancelable:true}));
 addEventListener('mouseup',e=>{if(e.button===3){e.preventDefault();key('Escape')}},true);   // botão "voltar" do mouse = Voltar
 addEventListener('auxclick',e=>{if(e.button===3||e.button===4)e.preventDefault()},true);
 document.addEventListener('contextmenu',e=>{
  const t=e.target.closest&&e.target.closest('.tile[data-id]');if(!t||t.classList.contains('add'))return;
  e.preventDefault();t.focus({preventScroll:true});key('x');   // botão direito no card = Opções do jogo
 });

 /* ---------------- modo "mouse": dicas próprias ---------------- */
 let lastMove=0;
 addEventListener('pointermove',e=>{
  if(e.pointerType!=='mouse')return;const n=performance.now();if(n-lastMove<250)return;lastMove=n;
  if(typeof setMode==='function'&&window.inputMode!=='mouse')try{setMode('mouse')}catch(_){}
 },{passive:true});
 if(typeof renderHints==='function'){
  const orig=renderHints;
  window.renderHints=renderHints=function(){
   let mode='';try{mode=inputMode}catch(_){}
   if(mode!=='mouse')return orig();
   const it=(k,l)=>'<span><kbd>'+k+'</kbd>'+l+'</span>';
   $('#hints').innerHTML=it('Clique','Abrir')+it('Botão direito','Opções do jogo')+it('Arrastar a fileira','Ver mais jogos')+it('Shift + roda','Rolar a fileira')+it('Botão voltar do mouse','Voltar')+it('F1','Menu rápido');
  };
 }
})();
