/* mimic — sessão de jogo no estilo console.
   Abrir um jogo: a tela escurece sobre a arte do jogo ("Iniciando…") e o mimic sai da frente quando a janela do jogo aparece.
   Durante o jogo: Shift+Esc ou o botão Guia do controle (ou Back+Start segurados) traz o menu: voltar ao jogo,
   ir para o mimic com o jogo aberto, ou sair do jogo. Quando o jogo fecha, o mimic volta com a transição de retorno. */
(function(){
 'use strict';
 const LAUNCH=new Set(['/launch','/launch-file','/launch-app','/launch-shortcut','/ports/launch','/pc/launch']);
 const orig=window.bridgeRequest;if(typeof orig!=='function')return;
 const call=(r,d)=>orig(r,d||{});
 const reduced=()=>window.HubMotion?HubMotion.reduced():false;
 const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 // textos da sessão nos 3 idiomas do mimic
 if(window.HubLang&&HubLang.add)HubLang.add({
  'pt-BR':{'s.start':'Iniciando…','s.slow':'O jogo está demorando para abrir…','s.tip':'Durante o jogo, {k} ou o botão <b>Guia/PS</b> do controle abre o menu do mimic','s.ended':'Sessão encerrada','s.played':'Você jogou {t}','s.back':'Voltar ao jogo','s.paused':'Pausado','s.lt1':'menos de 1 minuto','s.min':'minuto','s.mins':'minutos','s.tr':'Traduzir para português'},
  en:{'s.start':'Starting…','s.slow':'The game is taking a while to open…','s.tip':'While playing, {k} or the <b>Guide/PS</b> button on the controller opens the mimic menu','s.ended':'Session ended','s.played':'You played {t}','s.back':'Back to game','s.paused':'Paused','s.lt1':'less than 1 minute','s.min':'minute','s.mins':'minutes','s.tr':'Translate'},
  es:{'s.start':'Iniciando…','s.slow':'El juego está tardando en abrir…','s.tip':'Durante el juego, {k} o el botón <b>Guía/PS</b> del mando abre el menú de mimic','s.ended':'Sesión terminada','s.played':'Jugaste {t}','s.back':'Volver al juego','s.paused':'En pausa','s.lt1':'menos de 1 minuto','s.min':'minuto','s.mins':'minutos','s.tr':'Traducir al español'}
 });
 const T=(k,v)=>{let s=window.HubLang?HubLang.t(k):k;for(const x in v||{})s=s.replace('{'+x+'}',v[x]);return s};
 const KEYNAME={'shift+esc':'<kbd>Shift</kbd> + <kbd>Esc</kbd>','shift+tab':'<kbd>Shift</kbd> + <kbd>Tab</kbd>','shift+f1':'<kbd>Shift</kbd> + <kbd>F1</kbd>'};
 let enabled=true,hotkey='shift+esc';call('/settings/get').then(x=>{enabled=x.consoleMode!==false;hotkey=x.sessionHotkey||'shift+esc'}).catch(()=>{});
 const PLAY='<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5.5v13l10.5-6.5z" fill="currentColor"/></svg>';

 const root=document.createElement('div');root.id='hubSession';root.hidden=true;
 root.innerHTML='<div class="hs-bg"><img class="hs-art" alt=""></div><div class="hs-shade"></div>'+
  '<section class="hs-launch"><img class="hs-logo" alt=""><h1 class="hs-title"></h1><div class="hs-load"><i></i></div><p class="hs-msg">Iniciando…</p>'+
   '<p class="hs-tip">Durante o jogo, <kbd>Shift</kbd> + <kbd>Esc</kbd> ou o botão <b>Guia</b> do controle abre o menu do mimic</p></section>'+
  '<section class="hs-menu" role="dialog" aria-modal="true" aria-label="Menu do jogo"><p class="hs-kick">Jogando agora</p><h1 class="hs-title"></h1><p class="hs-time"></p>'+
   '<div class="hs-btns"><button type="button" data-a="resume" class="hs-b main">'+PLAY+'<span>Voltar ao jogo</span></button>'+
   '<button type="button" data-a="hub" class="hs-b"><span>Ir para o mimic<small>o jogo continua aberto</small></span></button>'+
   '<button type="button" data-a="quit" class="hs-b warn"><span>Sair do jogo</span></button>'+
   '<button type="button" data-a="force" class="hs-b warn" hidden><span>Forçar fechamento<small>o que não foi salvo no jogo se perde</small></span></button></div>'+
   '<p class="hs-note" role="status" aria-live="polite"></p><p class="hs-keys"><kbd>Esc</kbd> volta ao jogo</p></section>'+
  '<section class="hs-back"><p class="hs-kick">Sessão encerrada</p><h1 class="hs-title"></h1><p class="hs-time"></p></section>'+
  '<div class="hs-black"></div>';
 document.body.append(root);
 const pill=document.createElement('button');pill.type='button';pill.id='hubSessionPill';pill.hidden=true;
 pill.innerHTML='<span class="hs-dot"></span><span class="hs-pt"></span><b>'+PLAY+'Voltar ao jogo</b>';document.body.append(pill);
 const q=s=>root.querySelector(s),qa=s=>root.querySelectorAll(s);
 let mode='',timer=0,cur=null,quitAsked=0,lastArt=null;   // arte guardada ao abrir: o menu e a volta usam a mesma

 const fmt=s=>{s=Math.max(0,Math.round(s||0));if(s<60)return T('s.lt1');const m=Math.round(s/60);if(m<60)return m+' '+(m===1?T('s.min'):T('s.mins'));const h=Math.floor(m/60),r=m%60;return h+'h'+(r?' '+String(r).padStart(2,'0')+'min':'')};
 // arte que o mimic já está mostrando no fundo (o jogo selecionado) e o logo, se houver
 // arte do jogo que está abrindo: port = arte do catálogo; outro jogo = a capa do card dele na tela; sem isso, o fundo do mimic
 function artFor(data,route){
  const id=String(data&&data.gameId||'');const H='http://127.0.0.1:47831/cover/port?id=';
  const pid=id.startsWith('rport_')?id.slice(6):(route==='/ports/launch'&&data&&data.id?data.id:'');
  if(pid)return{bg:H+encodeURIComponent(pid)+'&kind=hero',logo:H+encodeURIComponent(pid)+'&kind=logo',fb:art()};
  const t=id&&document.querySelector('.tile[data-id="'+CSS.escape(id)+'"] img');
  if(t&&t.naturalWidth)return{bg:t.currentSrc||t.src,logo:'',fb:art()};
  return art();
 }
 function art(){
  const snaps=[...document.querySelectorAll('#heroBg img.snap')].filter(i=>i.src&&i.naturalWidth);
  const vis=snaps.find(i=>parseFloat(getComputedStyle(i).opacity)>0.5)||snaps[0];
  const logo=document.querySelector('#hero img.hl:not([hidden]), #hero .hero-logo:not([hidden])');
  return{bg:vis?vis.src:'',logo:logo&&logo.naturalWidth?logo.src:''};
 }
 function setTitle(t){qa('.hs-title').forEach(h=>h.textContent=t||'')}
 function show(m){
  clearTimeout(timer);mode=m;root.hidden=false;const live=root.classList.contains('hs-cover')||root.className==='';root.className='hs-'+m+(m==='menu'&&root.dataset.live?' live':'');if(live&&m==='menu')root.classList.add('instant');
  void root.offsetWidth;root.classList.add('on');
 }
 function hide(after){
  root.classList.remove('on');mode='';
  setTimeout(()=>{if(!mode){root.hidden=true;root.className='';if(after)after()}},reduced()?0:650);
 }

 /* ---------- abrir o jogo ---------- */
 async function launching(data,route){
  const a=artFor(data,route);lastArt=a;const img=q('.hs-art'),logo=q('.hs-logo');
  // se a arte do jogo falhar, usa o fundo do mimic; se o logo falhar, mostra o nome
  img.onerror=()=>{if(a.fb&&a.fb.bg&&img.src!==a.fb.bg){img.src=a.fb.bg;lastArt=a.fb}else img.hidden=true};
  logo.onerror=()=>{logo.hidden=true;q('.hs-launch .hs-title').hidden=false};
  img.src=a.bg||'';img.hidden=!a.bg;logo.src=a.logo||'';logo.hidden=!a.logo;
  setTitle(data&&data.title||'');q('.hs-launch .hs-title').hidden=!!a.logo;
  q('.hs-msg').textContent=T('s.start');q('.hs-tip').innerHTML=T('s.tip',{k:KEYNAME[hotkey]||KEYNAME['shift+esc']});
  show('launch');
  const t0=Date.now();let seen=false;
  const tick=async()=>{
   if(mode!=='launch')return;
   let st=null;try{st=await call('/session/state')}catch(_){}
   const el=Date.now()-t0;
   if(st&&st.active)seen=true;
   if(!seen&&el>7000){hide();return}                         // o mimic não acompanha este jogo: só some
   if(st&&st.active&&el>20000)q('.hs-msg').textContent=T('s.slow');
   // fica pelo menos 1,8 s: a entrada termina antes da troca (nada corta no meio)
   if(st&&st.active&&(st.hasWindow||el>30000)&&el>1800){
    // saída em duas etapas: o texto some, a arte afunda no preto, e só então o jogo assume a tela
    root.classList.add('fade');
    setTimeout(async()=>{try{await call('/session/handoff')}catch(_){}setTimeout(()=>{if(mode==='launch')hide()},700)},reduced()?0:850);
    return;
   }
   if(seen&&st&&!st.active&&el>3000){hide();return}          // fechou logo de cara
   timer=setTimeout(tick,400);
  };
  timer=setTimeout(tick,500);
 }

 /* ---------- menu durante o jogo ---------- */
 async function overlay(){
  // cobre o mimic na hora (a janela vem para a frente logo em seguida): nada do catálogo pisca antes do menu
  if(root.hidden){root.hidden=false;root.className='hs-cover on'}
  let st=null,snap='';
  try{[st,snap]=await Promise.all([call('/session/state'),call('/session/snapshot').then(x=>x.img||'').catch(()=>'')])}catch(_){}
  if(!st||!st.active){hide();return}
  cur=st;pill.hidden=true;quitAsked=0;
  const img=q('.hs-art');
  // fundo = a tela do jogo como estava quando o menu foi chamado; sem ela, a arte do jogo
  if(snap){img.src=snap;img.hidden=false;root.dataset.live='1'}
  else{delete root.dataset.live;const a=lastArt&&lastArt.bg?lastArt:art();img.hidden=!a.bg;if(a.bg)img.src=a.bg}
  if(snap&&img.decode)try{await img.decode()}catch(_){}
  setTitle(st.title);q('.hs-menu .hs-title').hidden=false;
  q('.hs-menu .hs-time').textContent='Nesta sessão: '+fmt(st.seconds);
  q('.hs-note').textContent='';q('[data-a="force"]').hidden=true;
  q('[data-a="quit"] span').firstChild.textContent='Sair do jogo';
  show('menu');
  setTimeout(()=>q('[data-a="resume"]').focus({preventScroll:true}),30);
 }
 async function resume(){hide();try{await call('/session/resume')}catch(e){toastSafe(e.message)}}
 function toHub(){hide(()=>{pill.querySelector('.hs-pt').textContent=cur?cur.title:'';pill.hidden=false;watchPill()})}
 async function quit(force){
  const b=q('[data-a="quit"] span');
  if(!force&&!quitAsked){quitAsked=1;b.firstChild.textContent='Confirmar: sair do jogo';q('.hs-note').textContent='O jogo recebe o pedido de fechar, como no X da janela.';return}
  q('.hs-note').textContent=force?'Encerrando o jogo…':'Fechando o jogo…';
  try{const r=await call('/session/quit',{force:!!force});if(r.gone){q('.hs-note').textContent='O jogo já tinha fechado.';return}}
  catch(e){q('.hs-note').textContent=e.message;return}
  // o jogo pode pedir confirmação na tela dele; se não fechar em 6 s, oferece forçar
  const t0=Date.now();
  const w=async()=>{if(mode!=='menu')return;let st=null;try{st=await call('/session/state')}catch(_){}if(st&&!st.active)return;
   if(Date.now()-t0>6000){q('[data-a="force"]').hidden=false;q('.hs-note').textContent='O jogo não fechou. Ele pode estar pedindo confirmação na tela dele: volte ao jogo, ou force o fechamento.';return}
   setTimeout(w,700)};setTimeout(w,700);
 }
 function toastSafe(m){try{toast(m)}catch(_){}}
 root.addEventListener('click',e=>{const b=e.target.closest('[data-a]');if(!b)return;const a=b.dataset.a;
  if(a==='resume')resume();else if(a==='hub')toHub();else if(a==='quit')quit(false);else if(a==='force')quit(true)});
 // teclado/controle dentro do menu: setas andam, Enter escolhe, Esc volta ao jogo. Nada passa para a tela de trás.
 document.addEventListener('keydown',e=>{
  if(root.hidden)return;
  e.stopImmediatePropagation();
  if(mode==='launch'){if(e.key==='Escape'){e.preventDefault();hide()}return}
  if(mode==='back'){e.preventDefault();hide();return}
  if(mode!=='menu')return;
  const bs=[...qa('.hs-btns button')].filter(b=>!b.hidden),i=bs.indexOf(document.activeElement);
  if(e.key==='ArrowDown'||e.key==='ArrowRight'){e.preventDefault();bs[(i+1)%bs.length].focus()}
  else if(e.key==='ArrowUp'||e.key==='ArrowLeft'){e.preventDefault();bs[(i-1+bs.length)%bs.length].focus()}
  else if(e.key==='Enter'||e.key===' '){e.preventDefault();(document.activeElement&&bs.includes(document.activeElement)?document.activeElement:bs[0]).click()}
  else if(e.key==='Escape'||e.key==='Backspace'||e.key==='b'){e.preventDefault();resume()}
 },true);
 /* Hub -> jogo: o mimic escurece até o preto; o jogo entra coberto por uma cortina preta que clareia (feita no mimic em C#). */
 async function backToGame(){
  pill.hidden=true;
  if(reduced()){try{await call('/session/resume',{curtain:false})}catch(_){}return}
  clearTimeout(timer);root.hidden=false;root.className='hs-leave';void root.offsetWidth;root.classList.add('on');mode='leave';
  await new Promise(r=>setTimeout(r,400));
  try{await call('/session/resume',{curtain:true})}catch(e){toastSafe(e.message)}
  timer=setTimeout(()=>{if(mode==='leave'){mode='';root.hidden=true;root.className=''}},700);
 }
 /* jogo -> Hub (pelo menu do jogo): o mimic nasce do preto enquanto o menu some por cima */
 function arrive(){
  if(reduced())return;
  clearTimeout(timer);root.hidden=false;root.className='hs-arrive on';mode='arrive';
  void root.offsetWidth;timer=setTimeout(()=>{root.classList.remove('on');timer=setTimeout(()=>{if(mode==='arrive'){mode='';root.hidden=true;root.className=''}},560)},40);
 }
 pill.onclick=()=>backToGame();
 function watchPill(){clearTimeout(pill.__t);pill.__t=setTimeout(async()=>{if(pill.hidden)return;try{const st=await call('/session/state');if(!st.active){pill.hidden=true;return}}catch(_){}watchPill()},4000)}

 /* ---------- volta do jogo ---------- */
 function ended(info){
  pill.hidden=true;quitAsked=0;
  const a=lastArt&&lastArt.bg?lastArt:art(),img=q('.hs-art');img.hidden=!a.bg;if(a.bg)img.src=a.bg;lastArt=null;
  setTitle(info&&info.title||'');q('.hs-back .hs-title').hidden=false;
  q('.hs-back .hs-kick').textContent=T('s.ended');q('.hs-back .hs-time').textContent=T('s.played',{t:fmt(info&&info.seconds)});
  // volta: começa no preto (o jogo acabou de sumir) e a arte acende devagar por baixo do texto
  root.classList.add('from-black');show('back');root.classList.add('from-black');
  requestAnimationFrame(()=>requestAnimationFrame(()=>root.classList.remove('from-black')));
  timer=setTimeout(()=>{if(mode==='back')hide()},reduced()?1200:2800);
 }

 /* ---------- abrir pelo mimic: entra a transição ---------- */
 window.bridgeRequest=async function(route,data){
  const r=await orig.apply(this,arguments);
  if(enabled&&LAUNCH.has(route))launching(data||{},route).catch(()=>{});
  return r;
 };

 // "Ir para o mimic" no menu do jogo: o mimic aparece com a pílula "Voltar ao jogo" no topo
 function showPill(t,paused){arrive();pill.querySelector('.hs-pt').textContent=(paused?T('s.paused')+' · ':'')+(t||'');pill.querySelector('b').innerHTML=PLAY+esc(T('s.back'));pill.classList.toggle('paused',!!paused);pill.hidden=false;watchPill()}
 window.HubSession={overlay,ended,pill:showPill,hidePill(){pill.hidden=true},backToGame,toggle(){if(mode==='menu')resume();else overlay()},setEnabled(v){enabled=!!v}};
})();
