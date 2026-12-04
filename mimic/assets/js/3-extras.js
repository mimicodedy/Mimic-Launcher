/* ===== Recursos extras (Nov/2026), inspirados no fluxo do Hydra: tempo de jogo, favoritos, coleções,
   Central de Ports, capas online, saves, conquistas, atalhos e configurações extras.
   Módulo isolado: o visual do Big Picture continua o mesmo; só ganha prateleiras e opções. ===== */
(function(){
 const FAV='arcade_favorites',COL='arcade_collections',BRIDGE=location.port==='47831';
 const hx={stats:{},running:new Set(),settings:null,recentSig:'',jobs:new Map()};
 const RA_SYSTEMS=new Set(['genesis','n64','snes','gameboy','gba','gbc','nes','pcengine','turbografx16','segacd','sega32x','mastersystem','ps1','lynx','neogeopocket','neogeopocketcolor','gamegear','gamecube','jaguar','nds','ps2','odyssey2','atari2600','arcade','mame','neogeo','virtualboy','msx','msx2','sg1000','amstradcpc','saturn','dreamcast','psp','3do','colecovision','intellivision','vectrex','pcfx','atari7800','wonderswan','wonderswancolor','pcenginecd']);
 const esc=s=>escapeHtml(s==null?'':s);
 const el=(tag,cls,html)=>mk(tag,cls,html);
 function load(k,d){try{const v=JSON.parse(localStorage.getItem(k)||'null');return v==null?d:v}catch{return d}}
 function store(k,v){try{localStorage.setItem(k,JSON.stringify(v))}catch(e){toast('Não foi possível salvar: '+e.message)}}
 const favs=()=>{const v=load(FAV,[]);return new Set(Array.isArray(v)?v:[])};
 const cols=()=>{const c=load(COL,{});return c&&typeof c==='object'&&!Array.isArray(c)?c:{}};
 function btn(parent,text,cls,fn){const b=el('button',cls||'secondary');b.type='button';b.textContent=text;b.addEventListener('click',fn);parent.append(b);return b}
 function fmtTime(sec){sec=Math.round(Number(sec)||0);if(sec<60)return 'menos de 1 min';const h=Math.floor(sec/3600),m=Math.floor(sec%3600/60);return h?h+'h'+(m?' '+m+'min':''):m+' min'}
 function ago(iso){const t=Date.parse(iso);if(!t)return '';const d=(Date.now()-t)/1000;if(d<3600)return 'jogado agora há pouco';if(d<86400)return 'jogado há '+Math.floor(d/3600)+' h';const days=Math.floor(d/86400);if(days===1)return 'jogado ontem';if(days<30)return 'jogado há '+days+' dias';return 'jogado em '+new Date(t).toLocaleDateString('pt-BR')}
 function persistGames(){try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch(e){toast('Não foi possível salvar a biblioteca: '+e.message)}}
 function rerender(){const a=document.activeElement?.dataset||{};rebuildGames();if(!$('.modal-backdrop.open'))renderMain(a.kind?{kind:a.kind,id:a.id}:null)}

 /* ---------- prateleiras e chips ---------- */
 function recentGames(){return Object.entries(hx.stats).filter(([id])=>gameById.has(id)).sort((a,b)=>(Date.parse(b[1].lastPlayed)||0)-(Date.parse(a[1].lastPlayed)||0)).slice(0,16).map(([id])=>gameById.get(id))}
 /* ---------- Início (como a tela inicial de um console): seus jogos primeiro ---------- */
 const portGames=()=>customGames.filter(g=>g.portId&&gameById.has(g.id));
 function homeGoTile(id,icon,label,colors){
  const b=el('button','tile game add','<span class="gs">'+icon+'</span><span class="gn">'+esc(label)+'</span>');
  b.type='button';b.dataset.nav=1;b.dataset.kind='homego';b.dataset.id=id;colorize(b,colors);
  b.onclick=()=>{if(id==='ports'){goTab('ports')}else if(id==='add'){openPicker()}else{selectedSystem='all';switchTab('games')}};return b;
 }
 /* Fileiras de descoberta com o catálogo de ports (como RecompLauncher/Hydra): um card por jogo, a versão recomendada */
 function homeCatalogReps(){
  const m=new Map();
  for(const p of pt.list||[]){if(p.installed||p.soon||p.archived)continue;const k=portGroupKey(p),cur=m.get(k);if(!cur||portRank(p)>portRank(cur))m.set(k,p)}
  return [...m.values()];
 }
 /* metric: texto do dado real mostrado no card (ex.: "⬇ 3,7 mi", "★ 6,1 mil", "18/10/2026") */
 const compact=n=>new Intl.NumberFormat('pt-BR',{notation:'compact',maximumFractionDigits:1}).format(Number(n)||0);
 const dateBR=s=>{const t=Date.parse(/^\d{4}-\d\d-\d\d$/.test(s||'')?s+'T12:00':s||'');return t?new Date(t).toLocaleDateString('pt-BR'):''};
 function homePortRow(title,meta,list,ranked,metric){
  if(!list.length)return null;
  const tiles=list.map((p,i)=>{const t=portTile(p,portVersions(p).length);if(ranked)t.prepend(el('span','gr','#'+(i+1)));const m=metric&&metric(p);if(m)t.append(el('span','gd',esc(m)));return t});
  tiles.push(homeGoTile('ports','→','Ver tudo no catálogo',['#2f4a6e','#121c2b']));
  return shelf(title,meta,tiles);
 }
 /* ---------- Destaques: carrossel de banners largos com arte, logo e dados reais ---------- */
 const featInfo=new Map();   /* imagens do projeto (README) por port, buscadas só quando o banner aparece */
 let featTimer=0;
 /* o jogador já mexeu (tecla, clique, rolagem ou controle)? então o Início não tira mais o foco do lugar */
 let homeTouched=false;
 ['keydown','pointerdown','wheel'].forEach(t=>addEventListener(t,e=>{if(e.isTrusted)homeTouched=true},{capture:true,passive:true}));
 function homeFeatured(reps,num,by,date){
  const recent=Date.now()-120*864e5,picked=new Map();
  /* só o que dá para confiar: autor verificado pelo catálogo, sem "feito com IA" e sem projeto arquivado
     (sem isso o topo do Início mostrava coisas como um "GTA VI para PC" — isca comum de vírus) */
  const trusted=reps.filter(p=>p.devVerified&&!p.ai&&!p.archived);
  const pool=trusted.length>=4?trusted:reps.filter(p=>!p.ai&&!p.archived&&(p.devVerified||(p.sources||0)>=2));
  pool.filter(p=>num('downloads')(p)>=20000&&date('updated')(p)>recent).sort(by(date('updated'))).slice(0,4).forEach(p=>picked.set(p.id,{p,why:'⟳ Versão nova em '+dateBR(p.updated)}));
  pool.filter(num('downloads')).sort(by(num('downloads'))).forEach((p,i)=>{if(picked.size<10&&!picked.has(p.id))picked.set(p.id,{p,why:'⬇ '+(i+1)+'º mais baixado'})});
  const items=[...picked.values()];if(!items.length)return null;
  /* cards largos numa fileira comum: o topo da tela mostra o destaque selecionado (sem repetir um banner gigante) */
  const sec=el('section','shelf feat-shelf','<h2>Destaques<small>ports de desenvolvedores verificados · catálogo do RecompLauncher</small></h2>');
  const wrap=el('div','feat-wrap'),row=el('div','row feat-row');
  items.forEach(({p,why})=>row.append(featBanner(p,why)));
  clearInterval(featTimer);
  wrap.append(row);sec.append(wrap);
  return sec;
 }
 function featBanner(p,why){
  const s=sysById(p.system),author=p.author||String(p.repo||'').split('/')[0]||'',nv=portVersions(p).length;
  const b=el('button','tile game feat',
   '<img class="feat-bg" alt="" loading="lazy" decoding="async">'
   +'<div class="feat-main"><img class="feat-logo" alt="" decoding="async"><b class="feat-name">'+esc(p.name)+'</b>'
   +'<span class="feat-sub">'+esc((p.game?'Baseado em '+p.game:'')+(author?' · De '+author:''))+'</span>'
   +'<span class="feat-tags">'+(s?'<i class="solid">'+esc(s.short||s.name)+'</i>':'')+'<i class="why">'+esc(why)+'</i></span></div>'
   +'<div class="feat-side"><b class="feat-why">'+esc(why)+'</b><p class="feat-blurb">'+esc(p.blurb||'')+'</p><div class="feat-shots"></div>'
   +'<span class="feat-stats">'+(p.downloads?'<i>⬇ '+compact(p.downloads)+' downloads</i>':'')+(p.stars?'<i>★ '+compact(p.stars)+'</i>':'')+(p.updated?'<i>'+esc(dateBR(p.updated))+'</i>':'')+'</span></div>');
  b.type='button';b.dataset.nav=1;b.dataset.kind='port';b.dataset.id=p.id;colorize(b,s?.colors||['#2f4a6e','#121c2b']);b.setAttribute('aria-label',p.name+' — '+why);
  const bg=b.querySelector('.feat-bg');bg.onerror=()=>{bg.src='http://127.0.0.1:47831/cover/port?id='+encodeURIComponent(p.id)+'&v=grid';bg.onerror=()=>bg.remove()};bg.src=portHeroUrl(p.id);
  const lg=b.querySelector('.feat-logo');lg.onload=()=>b.classList.add('has-logo');lg.onerror=()=>lg.remove();lg.src='http://127.0.0.1:47831/cover/port?id='+encodeURIComponent(p.id)+'&kind=logo';
  b.onclick=()=>{if(b.closest('#search'))closeSearch();openPort(p.id)};
  return b;
 }
 /* até 4 imagens do projeto (do README no GitHub), como as capturas do banner da Steam */
 async function featLoadShots(b){
  const id=b?.dataset.id,box=b?.querySelector('.feat-shots');if(!id||!box||box.dataset.done)return;box.dataset.done='1';
  let imgs=featInfo.get(id);
  if(!imgs){
   imgs=[];
   try{const i=await bridgeRequest('/ports/info',{id});imgs.push(...(i.images||[]).filter(u=>/^https:\/\//.test(u)))}catch{}
   /* poucos projetos têm imagens no README: completa com a tela de título e um print do jogo original (Libretro) */
   const p=portById(id);
   if(p?.game&&imgs.length<4&&typeof thumbIndex==='function')for(const folder of ['Named_Titles','Named_Snaps']){
    try{const idx=await thumbIndex(p.system,folder),name=idx&&thumbPick(idx,p.game);if(name)imgs.push(thumbUrl(COVER_TEST_REPOS[p.system],folder,name))}catch{}}
   imgs=[...new Set(imgs)].slice(0,4);featInfo.set(id,imgs);
  }
  if(!imgs.length){b.classList.add('no-shots');return}
  for(const u of imgs){const im=el('img');im.alt='';im.loading='lazy';im.decoding='async';im.referrerPolicy='no-referrer';im.onerror=()=>im.remove();im.src=u;box.append(im)}
 }
 let homeWaitingPorts=false;
 function renderHome(box){
  const recent=recentGames(),f=[...favs()].map(id=>gameById.get(id)).filter(Boolean);
  const recentIds=new Set(recent.map(g=>g.id)),ports=portGames().filter(g=>!recentIds.has(g.id));   /* sem repetir o que já está em "Continuar jogando" */
  const populated=systemsInOrder().filter(s=>(gamesBySystem.get(s.id)||[]).length>0);
  const add=s=>{if(s)box.append(s)};
  // 1. Seus jogos primeiro
  if(recent.length)box.append(shelf('Continuar jogando',recent.length+(recent.length===1?' jogo recente':' jogos recentes'),recent.map(gameTile)));
  else if(games.length)box.append(shelf('Seus jogos','escolha um para começar',games.slice(0,16).map(gameTile)));
  else box.append(shelf('Bem-vindo ao mimic','comece adicionando seus jogos ou escolhendo um port',[homeGoTile('add','＋','Adicionar jogos',['#34343c','#19191e']),homeGoTile('ports','🧩','Explorar ports',['#2f4a6e','#121c2b'])]));
  if(f.length)box.append(shelf('★ Favoritos',f.length+(f.length===1?' jogo':' jogos'),f.slice(0,40).map(gameTile)));
  if(ports.length)box.append(shelf('🧩 Ports instalados',ports.length+(ports.length===1?' port':' ports'),ports.map(gameTile)));
  // Atualizações dos ports instalados (o mimic confere no GitHub no máximo a cada 30 min)
  if(pt.list){
   if(pt.list.some(p=>p.installed))checkPortUpdates();
   const ups=pt.list.filter(p=>p.installed&&pt.updates[p.id]);
   if(ups.length){const tiles=ups.map(p=>{const t=portTile(p,0);t.append(el('span','gd','⟳ '+esc(pt.updates[p.id])));return t});if(ups.length>1)tiles.unshift(updateAllTile(ups.length));
    box.append(shelf('⟳ Atualizações disponíveis',ups.length+(ups.length===1?' port com versão nova':' ports com versão nova')+' · Enter para ver, Enter de novo para atualizar',tiles))}
  }
  // Ports para os jogos que você já tem: mesmo jogo (nome do jogo original) e mesmo sistema da sua ROM
  if(pt.list&&games.length){
   const owned=new Map();for(const g of customGames){if(g.portId||!g.title)continue;const k=gameKey(g.title);if(k.length>2)owned.set(g.system+'|'+k,g)}
   if(owned.size){
    const hits=homeCatalogReps().filter(p=>p.game&&owned.has(p.system+'|'+gameKey(p.game))).sort((a,b)=>portRank(b)-portRank(a)).slice(0,20);
    if(hits.length)box.append(shelf('🎮 Ports para os seus jogos','você já tem a ROM: o port usa a sua cópia',hits.map(p=>{const t=portTile(p,portVersions(p).length);t.append(el('span','gd','✓ ROM: '+esc(owned.get(p.system+'|'+gameKey(p.game)).title)));return t})));
   }
  }
  // 2. Descoberta no catálogo de ports
  /* Rankings só com o catálogo completo: antes dele chegar só existem os ports embutidos, sem números (a ordem saía errada) */
  const catReady=pt.list&&pt.catalogInfo&&!pt.catalogInfo.loading&&(pt.catalogInfo.count||0)>0;
  if(catReady){
   const reps=homeCatalogReps(),num=k=>p=>Number(p[k])||0,by=f=>(a,b)=>f(b)-f(a),date=k=>p=>Date.parse(p[k]||'')||0;
   const src='catálogo do RecompLauncher'+(pt.catalogInfo.loaded?' de '+dateBR(pt.catalogInfo.loaded):'');
   /* Destaques (como o "Destaques e recomendados" da Steam): o primeiro da lista do Início */
   const feat=homeFeatured(reps,num,by,date);
   /* Destaques logo depois do que é seu ("Continuar jogando"/"Seus jogos"): o mais útil ao abrir o mimic é voltar ao jogo */
   /* (o foco inicial fica com o mimic: ele já seleciona o primeiro jogo de "Continuar jogando" ao abrir) */
   if(feat){const first=box.firstElementChild;box.insertBefore(feat,first?first.nextSibling:null)}
   add(homePortRow('⬇ Mais baixados','total de downloads das versões publicadas no GitHub · '+src,reps.filter(num('downloads')).sort(by(num('downloads'))).slice(0,15),true,p=>'⬇ '+compact(p.downloads)));
   add(homePortRow('🆕 Recém-adicionados','entraram por último no catálogo',reps.filter(date('added')).sort(by(date('added'))).slice(0,15),false,p=>'+ '+dateBR(p.added)));
   add(homePortRow('⟳ Atualizados recentemente','data da última versão publicada',reps.filter(date('updated')).sort(by(date('updated'))).slice(0,15),false,p=>dateBR(p.updated)));
   add(homePortRow('★ Mais estrelas no GitHub','estrelas que o projeto recebeu no GitHub',reps.filter(num('stars')).sort(by(num('stars'))).slice(0,15),true,p=>'★ '+compact(p.stars)));
   add(homePortRow('✔ Desenvolvedores verificados','autores verificados pelo catálogo · por downloads',reps.filter(p=>p.devVerified&&num('downloads')(p)).sort(by(num('downloads'))).slice(0,15),false,p=>'⬇ '+compact(p.downloads)));
  }else if(!homeWaitingPorts){
   homeWaitingPorts=true;   /* o catálogo ainda está chegando: mostra o resto e completa quando ele chegar */
   let tries=0;
   const wait=()=>{
    const ready=pt.list&&pt.catalogInfo&&!pt.catalogInfo.loading&&(pt.catalogInfo.count||0)>0;
    /* só redesenha quando o catálogo completo existir (evita ciclo); quem atualiza a lista é o próprio loadPorts */
    /* o catálogo é baixado em segundo plano ao abrir o app: pergunta de novo a cada ~3 s até ele ficar pronto */
    if(!ready){if(!pt.loading&&(!pt.list||tries%2===1))loadPorts(true,true).catch(()=>{});if(++tries<120)setTimeout(wait,1500);else homeWaitingPorts=false;return}
    homeWaitingPorts=false;if(tab==='home'&&!$('.modal-backdrop.open')&&$('#search').hidden){const a=document.activeElement?.dataset||{};renderMain(a.kind?{kind:a.kind,id:a.id}:null)}};
   setTimeout(wait,300);
  }
  // 3. O que é seu
  for(const [name,ids] of Object.entries(cols())){const l=(Array.isArray(ids)?ids:[]).map(id=>gameById.get(id)).filter(Boolean);if(l.length)box.append(shelf('▤ '+esc(name),l.length+(l.length===1?' jogo':' jogos'),l.slice(0,40).map(gameTile)))}
  if(populated.length)box.append(shelf('Seus sistemas',populated.length+(populated.length===1?' sistema com jogos':' sistemas com jogos'),populated.map(sysTile)));
  box.append(shelf('Atalhos','',[homeGoTile('library','▦','Biblioteca completa',['#334b75','#141e35']),homeGoTile('ports','🧩','Catálogo de ports',['#2f4a6e','#121c2b']),homeGoTile('add','＋','Adicionar jogos',['#34343c','#19191e'])]));
 }

 /* ---------- Biblioteca: tudo o que você tem, com filtros em pílulas ---------- */
 function libFilters(){
  /* "Emuladores" = biblioteca sem os ports (eles têm a aba própria) */
  const out=[['all','Emuladores',games.filter(g=>!g.portId).length,'🎮']];
  const nf=[...favs()].filter(id=>gameById.has(id)).length,np=portGames().length;
  if(nf)out.push(['@fav','Favoritos',nf,'★']);
  if(np)out.push(['@ports','Ports instalados',np,'🧩']);
  for(const s of systemsInOrder()){const n=(gamesBySystem.get(s.id)||[]).length;if(n)out.push([s.id,s.name,n,s.short||s.name])}
  return out;
 }
 /* Mesmo estilo da barra dos Ports: símbolo (ou sigla do sistema) + quantidade; o nome aparece ao focar/passar o mouse */
 function libChip([id,label,n,icon]){
  const on=selectedSystem===id;
  const b=el('button','ib'+(on?' sel':'')+(icon.length>2?' txt':''),'<span class="i">'+esc(icon)+'</span><span class="t">'+esc(label)+'</span><span class="n">'+n+'</span>');
  b.type='button';b.dataset.nav=1;b.dataset.kind='libf';b.dataset.id=id;b.title=label;b.setAttribute('aria-label',label+' ('+n+')');b.setAttribute('aria-pressed',String(on));
  b.onclick=()=>{selectedSystem=id;renderMain(null,true)};return b;
 }
 /* ---------- Gaveta de filtros (abre pela direita) ----------
    Na tela fica só o essencial; o resto mora aqui. Funciona com controle/teclado (é um "modal": setas navegam, Esc fecha). */
 let drawerReturn=null;
 function filterDrawer(){
  let d=$('#hxDrawer');if(d)return d;
  d=el('div','modal-backdrop drawer');d.id='hxDrawer';d.setAttribute('role','dialog');d.setAttribute('aria-modal','true');
  d.innerHTML='<aside class="drawer-panel"><header><h2 id="hxDrawerTitle">Filtros</h2><button type="button" class="drawer-x" aria-label="Fechar">✕</button></header><div class="drawer-body"></div></aside>';
  d.addEventListener('click',e=>{if(e.target===d)closeDrawer()});d.querySelector('.drawer-x').onclick=closeDrawer;
  new MutationObserver(()=>{if(!d.classList.contains('open')&&drawerReturn){const r=drawerReturn;drawerReturn=null;const t=r.isConnected?r:$('.lib-bar .lb-filter');t?.focus({preventScroll:true})}}).observe(d,{attributes:true,attributeFilter:['class']});
  document.body.append(d);return d}
 function closeDrawer(){$('#hxDrawer')?.classList.remove('open')}
 /* sections: [{title, items:[{id,label,icon,count,on,pick,keep}]}] — "keep" deixa a gaveta aberta (liga/desliga) */
 function openDrawer(title,sections,from){
  const d=filterDrawer(),body=d.querySelector('.drawer-body');d.querySelector('#hxDrawerTitle').textContent=title;
  const draw=focusId=>{
   body.replaceChildren();
   for(const s of sections()){
    const sec=el('section','drawer-sec','<h3>'+esc(s.title)+'</h3>'),list=el('div','drawer-list');
    for(const it of s.items){
     const b=el('button','drawer-item'+(it.on?' on':''),'<span class="di">'+esc(it.icon||'')+'</span><span class="dl">'+esc(it.label)+'</span>'+(it.count!=null?'<span class="dn">'+it.count+'</span>':'')+'<span class="dc">'+(it.toggle?(it.on?'●':'○'):(it.on?'✓':''))+'</span>');
     b.type='button';b.dataset.did=it.id;b.setAttribute('aria-pressed',String(!!it.on));
     b.onclick=()=>{it.pick();if(it.keep){draw(it.id)}else closeDrawer()};list.append(b)}
    sec.append(list);body.append(sec)}
   const f=(focusId&&body.querySelector('[data-did="'+CSS.escape(focusId)+'"]'))||body.querySelector('.drawer-item.on')||body.querySelector('.drawer-item');
   f?.focus({preventScroll:true});f?.scrollIntoView({block:'nearest'});
   /* o desenho da tela por trás pode puxar o foco: devolve para a gaveta */
   if(f)setTimeout(()=>{if(d.classList.contains('open')&&!d.contains(document.activeElement))f.focus({preventScroll:true})},80)};
  drawerReturn=from||document.activeElement;d.classList.add('open');draw();
 }
 function filterBtn(kind,active,onclick){
  /* só o símbolo; filtro ativo = botão branco com um ponto (o que está ativo aparece na dica) */
  const b=el('button','ib lb-filter only-ico'+(active?' act':''),'<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 6h16M7 12h10M10 18h4"/></svg>'+(active?'<i class="dot"></i>':''));
  b.type='button';b.dataset.nav=1;b.dataset.kind=kind;b.dataset.id='filters';b.title=active?'Filtros · '+active:'Filtros e ordenação';b.setAttribute('aria-label','Abrir filtros'+(active?' (ativo: '+active+')':''));b.onclick=onclick;return b}

 /* ---------- Biblioteca em grade (como Hydra/Steam): todos os jogos organizados, com ordenação ---------- */
 const LIB_SORTS=[['az','Título (A–Z)'],['recent','Jogados recentemente'],['time','Mais tempo jogado'],['system','Por sistema']];
 let libView=(()=>{try{return localStorage.getItem('arcade_lib_view')||'rows'}catch{return 'rows'}})();   /* padrão: fileiras por sistema */
 let libSort=(()=>{try{return localStorage.getItem('arcade_lib_sort')||'az'}catch{return 'az'}})();
 function libToolBtn(id,icon,label,on,fn){const b=el('button','ib'+(on?' sel':''),'<span class="i">'+icon+'</span><span class="t">'+esc(label)+'</span>');b.type='button';b.dataset.nav=1;b.dataset.kind='libf';b.dataset.id=id;b.title=label;b.setAttribute('aria-label',label);b.onclick=fn;return b}
 function libSorted(list){
  const st=id=>hx.stats[id]||{},a=list.slice();
  if(libSort==='recent')a.sort((x,y)=>(Date.parse(st(y.id).lastPlayed)||0)-(Date.parse(st(x.id).lastPlayed)||0));
  else if(libSort==='time')a.sort((x,y)=>(st(y.id).seconds||0)-(st(x.id).seconds||0));
  else if(libSort==='system'){const ord=new Map(systemsInOrder().map((s,i)=>[s.id,i]));a.sort((x,y)=>(ord.get(x.system)??999)-(ord.get(y.system)??999))}
  return a}   /* sort estável: dentro de cada grupo continua A–Z (as listas já vêm em ordem alfabética) */
 let libGridToken=0;
 function renderLibGrid(box,list,title){
  const sec=el('section','shelf lib-grid-sec'),grid=el('div','lib-grid');   /* título e contagem ficam na barra de cima */
  sec.append(grid);box.append(sec);
  /* 1.800+ cards: os primeiros na hora, o resto em pedaços, sem travar */
  const token=++libGridToken,items=libSorted(list);let pos=0;
  const pump=()=>{if(token!==libGridToken||!grid.isConnected)return;const end=Math.min(items.length,pos+(pos?160:60)),fr=document.createDocumentFragment();
   for(;pos<end;pos++){const g=items[pos],t=gameTile(g),s=hx.stats[g.id];if(s?.seconds>=60)t.append(el('span','gpt','⏱ '+esc(fmtTime(s.seconds))));fr.append(t)}
   grid.append(fr);if(pos<items.length)portIdle(pump)};
  pump();
 }
 function openLibDrawer(from){
  const go=id=>()=>{selectedSystem=id;renderMain(null,true)};
  const setSort=v=>()=>{libSort=v;try{localStorage.setItem('arcade_lib_sort',v)}catch{}renderMain({kind:'libf',id:'filters'})};
  const setView=v=>()=>{libView=v;try{localStorage.setItem('arcade_lib_view',v)}catch{}renderMain({kind:'libf',id:'filters'})};
  openDrawer('Filtros da biblioteca',()=>{
   const f=libFilters(),out=[];
   out.push({title:'Mostrar',items:f.filter(x=>x[0]==='all'||x[0].startsWith('@')).map(x=>({id:x[0],label:x[1],icon:x[3],count:x[2],on:selectedSystem===x[0],pick:go(x[0])}))});
   const sys=f.filter(x=>x[0]!=='all'&&!x[0].startsWith('@'));
   if(sys.length)out.push({title:'Sistema',items:sys.map(x=>({id:x[0],label:x[1],icon:'',count:x[2],on:selectedSystem===x[0],pick:go(x[0])}))});
   out.push({title:'Visualização',items:[{id:'v-grid',label:'Grade',icon:'▦',on:libView==='grid',pick:setView('grid')},{id:'v-rows',label:'Fileiras por sistema',icon:'☰',on:libView==='rows',pick:setView('rows')}]});
   if(libView==='grid')out.push({title:'Ordenar por',items:LIB_SORTS.map(([v,l])=>({id:'s-'+v,label:l,icon:'⇅',on:libSort===v,pick:setSort(v)}))});
   return out},from);
 }
 function renderLibrary(box){
  if(selectedSystem!=='all'&&!String(selectedSystem).startsWith('@')&&!sysById(selectedSystem))selectedSystem='all';
  /* Barra única e fina no topo da lista (fixa ao rolar), fora do painel de cima: a arte do jogo fica livre.
     Esquerda: o que está sendo mostrado. Meio: filtros (todos/favoritos/ports + sistemas, rolando de lado).
     Direita: grade/fileiras e ordenação. */
  /* "Todos os jogos", "Ports" e Filtros ficam no painel de cima, na mesma linha do JOGAR, à direita.
     Sistemas, favoritos, ordem e visualização ficam na gaveta de filtros. */
  {const f=libFilters(),cur=f.find(x=>x[0]===selectedSystem)||f[0];
   const all=f.find(x=>x[0]==='all'),ports=f.find(x=>x[0]==='@ports');
   const chip=(x,label)=>{const b=libChip(x);b.classList.add('lb-main');b.querySelector('.t').textContent=label;return b};
   const sortName=LIB_SORTS.find(s=>s[0]===libSort)[1];
   const active=[selectedSystem!=='all'&&selectedSystem!=='@ports'?cur[1]:'',libView==='grid'?'Grade':'',libView==='grid'&&libSort!=='az'?sortName:''].filter(Boolean).join(' · ');   /* fileiras é o padrão: só a grade conta como filtro ativo */
   const fb=filterBtn('libf',active,()=>openLibDrawer(fb));
   /* ordenação à vista (um toque passa para a próxima) e "Escanear jogos" sempre disponível */
   const nextSort=()=>{const i=LIB_SORTS.findIndex(s=>s[0]===libSort);libSort=LIB_SORTS[(i+1)%LIB_SORTS.length][0];try{localStorage.setItem('arcade_lib_sort',libSort)}catch{}renderMain({kind:'libf',id:'sort'})};
   const sb=libView==='grid'?libToolBtn('sort','⇅','Ordem: '+sortName,false,nextSort):null;
   if(sb)sb.classList.add('lb-wide');
   const scan=libToolBtn('scan','＋','Escanear jogos',false,()=>openPicker());scan.classList.add('lb-wide','lb-scan');
   /* biblioteca vazia: o cartão grande "Adicionar jogos" já faz isso (sem dois botões iguais) */
   ctaLine([chip(all,'Emuladores'),...(ports?[chip(ports,'Ports')]:[]),...(sb&&games.length?[sb]:[]),fb,...(games.length?[scan]:[])])}
  if(!games.length){box.append(shelf('Nada por aqui ainda','adicione a pasta dos seus jogos',[addTile()]));return}
  if(libView==='grid'){
   const s=sysById(selectedSystem);
   const list=selectedSystem==='@fav'?[...favs()].map(id=>gameById.get(id)).filter(Boolean):selectedSystem==='@ports'?portGames():s?(gamesBySystem.get(s.id)||[]):systemsInOrder().flatMap(x=>gamesBySystem.get(x.id)||[]).concat(games.filter(g=>!sysById(g.system))).filter(g=>!g.portId);
   const all=selectedSystem==='all'?list.map(g=>[titleSortKey(g.title),g]).sort((a,b)=>titleCollator.compare(a[0],b[0])).map(x=>x[1]):list;
   renderLibGrid(box,all,selectedSystem==='@fav'?'★ Favoritos':selectedSystem==='@ports'?'🧩 Ports instalados':s?s.name:'Emuladores');
   return}
  if(selectedSystem==='@fav'){const l=[...favs()].map(id=>gameById.get(id)).filter(Boolean);appendGameShelf(box,{id:'fav',name:'★ Favoritos'},l,GAME_SHELF_SINGLE_INITIAL,false);return}
  if(selectedSystem==='@ports'){appendGameShelf(box,{id:'ports',name:'🧩 Ports instalados'},portGames(),GAME_SHELF_SINGLE_INITIAL,false);return}
  if(selectedSystem!=='all'){const s=sysById(selectedSystem);appendGameShelf(box,s,gamesBySystem.get(s.id)||[],GAME_SHELF_SINGLE_INITIAL,true);return}
  const emuOf=id=>(gamesBySystem.get(id)||[]).filter(g=>!g.portId);   /* Emuladores: sem os ports */
  const populated=systemsInOrder().filter(s=>emuOf(s.id).length>0);
  const perShelf=Math.min(32,Math.max(4,Math.floor(GAME_SHELF_INITIAL_CAP/Math.max(1,populated.length))));
  populated.forEach(s=>appendGameShelf(box,s,emuOf(s.id),perShelf,false));
 }
 function libHero(d){
  if(d.kind==='homego'){
   if(d.id==='ports')return{title:'Catálogo de ports',meta:'Central de Ports',desc:'Versões para PC de jogos clássicos, direto do GitHub de cada desenvolvedor. Você usa sua própria cópia do jogo.',cta:'Abrir catálogo',ghost:'🧩'};
   if(d.id==='add')return{title:'Adicionar jogos',meta:'Biblioteca',desc:'Escolha o emulador e a pasta dos seus jogos. O mimic separa cada jogo no sistema certo sozinho.',cta:'Adicionar',ghost:'+'};
   return{title:'Biblioteca completa',meta:'Todos os seus jogos',desc:'Todos os jogos e ports, com filtros por sistema, favoritos e ports.',chips:'<b>'+games.length+' jogos</b>',cta:'Abrir biblioteca',ghost:'▦'};
  }
  const f=libFilters().find(x=>x[0]===d.id)||['all','Todos',games.length,''],s=sysById(d.id),on=selectedSystem===d.id;
  const desc=d.id==='all'?'Todos os jogos da biblioteca, separados por sistema.':d.id==='@fav'?'Os jogos que você marcou como favoritos (Opções do jogo > Favoritar).':d.id==='@ports'?'Ports e recompilações instalados pela Central de Ports.':(s?s.name+' · '+s.brand:'');
  return{title:d.id==='all'?'Emuladores':s?s.name:f[1],meta:'Filtro da biblioteca',desc,chips:'<b>'+f[2]+(f[2]===1?' jogo':' jogos')+'</b>'+(on?'<b class="hot">Mostrando agora</b>':''),cta:on?'Mostrando':'Mostrar',ghost:s?.short||f[3]||'▦',colors:s?.colors,media:s?{kind:'system',id:s.id}:null};
 }

 function heroChips(g){
  const st=hx.stats[g.id],out=[];
  if(hx.running.has(g.id))out.push('<b class="hot">● Em execução</b>');
  if(favs().has(g.id))out.push('<b class="hot">★ Favorito</b>');
  if(st)out.push('<b>⏱ '+esc(fmtTime(st.seconds))+'</b>','<b>'+esc(ago(st.lastPlayed))+'</b>');
  return out.join('');
 }

 /* ---------- tempo de jogo, atalhos e downloads (consultas leves à ponte local) ---------- */
 async function refreshPlaytime(){
  if(!BRIDGE)return;
  try{
   const r=await bridgeRequest('/playtime/list',{});const before=JSON.stringify([hx.stats,[...hx.running]]);
   hx.stats=r.stats||{};hx.running=new Set(r.running||[]);
   if(JSON.stringify([hx.stats,[...hx.running]])===before)return;
   const sig=recentGames().map(g=>g.id).join(',');
   if(sig!==hx.recentSig&&tab==='home'&&!$('.modal-backdrop.open')&&$('#search').hidden){hx.recentSig=sig;rerender()}
   else{hx.recentSig=sig;const a=document.activeElement;if(a?.dataset?.kind==='game')heroFor(a)}
  }catch{}
 }
 /* Pedidos dos atalhos da área de trabalho. Se o mimic.exe parar de responder: aviso "Reconectando…" e
    tentativas cada vez mais espaçadas (até 30 s), em vez de encher o console de erros a cada 2,5 s. */
 let pendDelay=2500,offline=false;
 function setOffline(on){
  if(on===offline)return;offline=on;
  let b=$('#offlineBar');if(!b){b=el('div','offline-bar','⟳ Reconectando ao mimic…');b.id='offlineBar';b.setAttribute('role','status');document.body.append(b)}
  b.classList.toggle('on',on);if(!on){toast('Conexão com o mimic restabelecida.');refreshPlaytime()}
 }
 async function pollPending(){
  if(!BRIDGE)return;
  try{const r=await bridgeRequest('/ui/pending',{});setOffline(false);pendDelay=2500;for(const id of r.launch||[]){const g=gameById.get(id);if(g){toast('Abrindo '+g.title+' pelo atalho.');launchGame(g,null)}else toast('O jogo deste atalho não está mais na biblioteca.')}
   for(const n of r.notices||[]){toast(n.title+(n.text?' — '+n.text:''));if(String(n.kind||'').startsWith('port:')){pt.list=null}}
   /* tela do mimic mudou no disco (atualização/edição): recarrega sozinha, mas não no meio de uma digitação ou janela aberta */
   if(r.assets){if(!window.__assetsStamp)window.__assetsStamp=r.assets;else if(r.assets!==window.__assetsStamp){const busy=document.querySelector('.modal-backdrop.open,.ob-backdrop,.cs-modal,input:focus,textarea:focus');if(!busy){window.__assetsStamp=r.assets;location.reload()}}}}
  catch{setOffline(true);pendDelay=Math.min(30000,Math.round(pendDelay*1.8))}
  setTimeout(pollPending,pendDelay);
 }

 /* ---------- opções do jogo ---------- */
 let box=null,panel=null,current=null;
 function ensureBox(){
  if(box)return;
  box=el('div','hx-box');box.id='hxGameBox';
  $('#gameActionsModal .modal-actions').before(box);
 }
 function onGameActions(game){
  ensureBox();current=game;box.replaceChildren();
  const st=hx.stats[game.id];
  const info=el('p','hx-note',st?'⏱ '+esc(fmtTime(st.seconds))+' · '+esc(String(st.sessions||1))+' sessão(ões) · '+esc(ago(st.lastPlayed)):'Ainda sem tempo de jogo registrado pelo mimic.');
  const row=el('div','hx-row');
  const isFav=favs().has(game.id);
  btn(row,isFav?'★ Remover dos favoritos':'☆ Favoritar','secondary',()=>{const f=favs();f.has(game.id)?f.delete(game.id):f.add(game.id);store(FAV,[...f]);onGameActions(game);rerender();toast(f.has(game.id)?'Adicionado aos favoritos.':'Removido dos favoritos.')});
  btn(row,'▤ Coleções…','secondary',()=>showCollections(game));
  btn(row,'Capa online…','secondary',()=>showCovers(game));
  if(!game.portId)btn(row,'Saves…','secondary',()=>showSaves(game));
  if(RA_SYSTEMS.has(game.system))btn(row,'🏆 Conquistas','secondary',()=>showAchievements(game));
  btn(row,'Atalho na área de trabalho','secondary',async()=>{try{const r=await bridgeRequest('/shortcut/create',{gameId:game.id,title:game.title});toast('Atalho criado: '+r.path)}catch(e){toast('Não foi possível criar o atalho: '+e.message)}});
  if(window.Integracoes&&!game.pcStore&&/^[A-Za-z0-9_-]{1,120}$/.test(game.id))btn(row,Integracoes.onSteam(game.id)?'Remover da Steam':'Adicionar à Steam','secondary',async()=>{await Integracoes.toggleSteam(game);onGameActions(game)});
  if(st)btn(row,'Zerar tempo de jogo','secondary',async()=>{try{await bridgeRequest('/playtime/reset',{gameId:game.id});await refreshPlaytime();onGameActions(game)}catch(e){toast(e.message)}});
  panel=el('div');
  const portBox=game.portId?portOptions(game):null;
  box.append(...(portBox?[portBox]:[]),info,row,...(!game.portId&&window.HubEmu?[emuBox(game)]:[]),panel);
 }
 /* Emulador do console deste jogo: qual programa abre e onde está o executável (trocar aqui vale para todo o sistema) */
 function emuBox(game){
  const sys=game.system,sn=sysById(sys)?.name||sys,wrap=el('div','hx-emubox');
  const draw=()=>{
   const i=HubEmu.info(sys),own=HubEmu.gameExe(game.id);wrap.replaceChildren();
   const run=async(fn,label,b)=>{b.disabled=true;const old=b.textContent;b.textContent=label;try{const res=await fn();toast(res.message);if(res.ok){draw();rerender()}}catch(e){toast(e.message)}finally{if(b.isConnected){b.disabled=false;b.textContent=old}}};
   /* executável próprio do jogo (versão para PC / port): tem prioridade sobre o emulador */
   if(own){
    wrap.append(el('div','hx-emu-head','<b>Executável deste jogo</b><span>Abre direto (versão PC)</span>'),el('p','hx-emu-path',esc(own)));
    const r0=el('div','hx-row');
    const ch=btn(r0,'Trocar executável…','secondary',()=>run(()=>HubEmu.chooseGameExe(game.id),'Escolhendo…',ch));
    btn(r0,'Usar o emulador','secondary',()=>{const res=HubEmu.setGameExe(game.id,'');toast(res.message);draw();rerender()});
    wrap.append(r0,el('hr','hx-emu-sep'))}
   wrap.append(el('div','hx-emu-head','<b>Emulador de '+esc(sn)+'</b><span'+(i.path?'':' class="off"')+'>'+(i.path?esc(i.name):'Não configurado')+'</span>'));
   wrap.append(el('p','hx-emu-path',i.path?esc(i.path):'Escolha o executável do emulador para abrir os jogos de '+esc(sn)+'. Se este jogo tem uma versão para PC (port), escolha o .exe dela: ele passa a abrir direto.'));
   const r=el('div','hx-row');
   const pick=btn(r,i.path?'Trocar executável…':'Escolher executável…','secondary',()=>run(()=>HubEmu.choose(sys,game.id),'Escolhendo…',pick));
   if(i.canFind){const f=btn(r,'Procurar no PC','secondary',()=>run(()=>HubEmu.find(sys),'Procurando…',f))}
   if(!own){const o=btn(r,'Executável próprio do jogo…','secondary',()=>run(()=>HubEmu.chooseGameExe(game.id),'Escolhendo…',o))}
   wrap.append(r)};
  draw();return wrap}
 /* Port em "Opções do jogo": versões instaladas deste jogo (🗑 apaga os arquivos baixados) e as configurações
    do port (vídeo, áudio, controles…), saves, mods e capturas — tudo nesta mesma janela. */
 function portOptions(game){
  const p=portById(game.portId);if(!p)return null;
  const wrap=el('div','hx-portopts');
  const tools=el('div','hx-row');
  const open=fn=>()=>{portPanelHost=panel;fn(portById(p.id)||p)};
  btn(tools,'⚙ Configurações do port','primary',open(showPortSettings));
  btn(tools,'Saves…','secondary',open(showPortSaves));
  if(p.mods)btn(tools,'🧩 Mods…','secondary',open(showPortMods));
  btn(tools,'📷 Capturas','secondary',open(showPortShots));
  if(p.setup!=='self')btn(tools,'Arquivo do jogo…','secondary',open(showPortSetup));
  btn(tools,'Versões e betas…','secondary',open(showPortVersions));
  btn(tools,'Abrir pasta','secondary',()=>bridgeRequest('/ports/open-folder',{id:p.id}).catch(e=>toast(e.message)));
  wrap.append(el('h3','','Port · '+esc(p.name)+(p.tag?' · '+esc(p.tag):'')),tools);
  // versões instaladas do mesmo jogo (mesmo jogo e mesma plataforma)
  const inst=portVersions(p).filter(o=>o.installed);
  if(inst.length){
   const list=el('div','hx-instlist');
   for(const o of inst){
    const it=el('div','hx-inst'+(o.id===p.id?' cur':''),'<div><b>'+esc(o.name)+'</b><small>'+esc([o.tag,o.author||String(o.repo||'').split('/')[0],o.adopted?'pasta importada (não é apagada)':''].filter(Boolean).join(' · '))+(o.id===p.id?' · esta':'')+'</small></div>');
    const del=el('button','hx-trash','🗑');del.type='button';
    const label=o.adopted?'Tirar '+o.name+' da lista (a sua pasta não é apagada)':'Desinstalar '+o.name+' e apagar os arquivos baixados';
    del.title=label;del.setAttribute('aria-label',label);
    del.onclick=async()=>{
     if(del.dataset.c!=='1'){del.dataset.c='1';del.classList.add('confirm');del.textContent=o.adopted?'Confirmar: tirar da lista':'Confirmar: apagar';toast(o.adopted?'Clique de novo para tirar da lista.':'Clique de novo para apagar. Os saves são guardados antes.');setTimeout(()=>{if(del.isConnected){del.dataset.c='';del.classList.remove('confirm');del.textContent='🗑'}},5000);return}
     del.disabled=true;del.textContent='Apagando…';
     try{await bridgeRequest('/ports/uninstall',{id:o.id});await loadPorts(true);toast(o.name+(o.adopted?' tirado da lista.':' desinstalado. Arquivos apagados; backup dos saves guardado.'));
      if(o.id===p.id){$('#gameActionsModal').classList.remove('open');rerender()}else{onGameActions(game);rerender()}}
     catch(e){toast(e.message);del.disabled=false;del.textContent='🗑'}
    };
    it.append(del);list.append(it);
   }
   wrap.append(el('p','hx-note',inst.length>1?inst.length+' versões deste jogo instaladas. Apague as que você não quiser:':'Versão instalada:'),list);
  }
  return wrap;
 }
 function setPanel(title,...nodes){panel.replaceChildren();const h=el('h3','',esc(title));panel.append(h,...nodes)}

 function showCollections(game){
  const c=cols(),list=el('div','hx-row'),names=Object.keys(c);
  for(const n of names){const has=(c[n]||[]).includes(game.id);btn(list,(has?'✓ ':'+ ')+n,'secondary',()=>{const all=cols(),ids=new Set(all[n]||[]);ids.has(game.id)?ids.delete(game.id):ids.add(game.id);if(ids.size)all[n]=[...ids];else delete all[n];store(COL,all);showCollections(game);rerender()})}
  if(!names.length)list.append(el('p','hx-note','Você ainda não tem coleções.'));
  const input=el('input');input.placeholder='Nome da nova coleção';input.maxLength=40;
  const add=el('div','hx-row');add.append(input);btn(add,'Criar e adicionar','primary',()=>{const n=input.value.trim();if(!n)return toast('Digite um nome.');const all=cols();all[n]=[...new Set([...(all[n]||[]),game.id])];store(COL,all);showCollections(game);rerender();toast('Adicionado à coleção '+n+'.')});
  setPanel('Coleções',list,add);
 }

 async function showCovers(game){
  const status=el('p','hx-note','Procurando capas no Libretro'+(hx.settings?.sgdbKeySet?', SteamGridDB':'')+'…'),grid=el('div','hx-grid');
  setPanel('Capa online',status,grid);
  try{
   const r=await bridgeRequest('/covers/candidates',{system:game.system,title:game.title});
   const items=r.items||[];
   status.textContent=items.length?'Escolha a capa:':'Nenhuma capa encontrada com esse nome. Corrija o nome do jogo ou escolha uma imagem do computador.';
   if(!r.sgdb)status.textContent+=' Dica: com uma chave gratuita do SteamGridDB (⚙ > Recursos extras) aparecem mais opções.';
   for(const it of items){const b=el('button');b.type='button';const img=el('img');img.loading='lazy';img.alt='';img.src=it.thumb||it.url;img.onerror=()=>b.remove();b.append(img,el('span','',esc(it.source)+' · '+esc(it.label||'')));b.onclick=()=>applyCover(game,it.url,status);grid.append(b)}
  }catch(e){status.textContent='Não foi possível buscar capas: '+e.message}
 }
 async function applyCover(game,url,status){
  const g=customGames.find(x=>x.id===game.id);if(!g)return;
  const name=g.coverName||g.title;status.textContent='Aplicando capa…';
  try{
   await bridgeRequest('/covers/apply',{system:g.system,name,url});
   const native='http://127.0.0.1:47831/cover?system='+encodeURIComponent(g.system)+'&name='+encodeURIComponent(name);
   const key='pick|'+g.system+'|'+name.toLowerCase()+'|'+Date.now();
   const resp=await fetch(native+'&t='+Date.now());if(resp.ok)await saveCoverBlob(key,await resp.blob());
   g.coverName=name;g.coverUrl=native;g.coverCacheKey=key;g.coverAuto=false;delete g.coverSerial;
   if(g.folderPath){const o=ovLoad(),k=ovKey(g.folderPath);o[k]=Object.assign(o[k]||{},{coverName:name});ovSave(o)}
   persistGames();rebuildGames();status.textContent='Capa aplicada.';toast('Capa de '+g.title+' atualizada.');
  }catch(e){status.textContent='Não foi possível aplicar: '+e.message}
 }

 async function showSaves(game){
  const status=el('p','hx-note','Procurando saves…'),list=el('div','hx-list'),row=el('div','hx-row');
  setPanel('Saves',status,row,list);
  const body={gameId:game.id,system:game.system,path:game.folderPath||''};
  const render=r=>{
   const n=(r.files||[]).length;
   status.textContent=n?n+' arquivo(s) de save encontrado(s)'+(r.folder?' na pasta escolhida.':r.retroarch?' nas pastas do RetroArch.':'.'):'Nenhum save encontrado ainda.'+(r.retroarch?'':' Para jogos de PC e outros emuladores, escolha a pasta onde o jogo salva.');
   if(r.autoBackup)status.textContent+=' Backup automático ligado: uma cópia é feita sempre que o jogo é aberto pelo mimic.';
   row.replaceChildren();
   btn(row,'Fazer backup agora','primary',async()=>{try{const x=await bridgeRequest('/saves/backup',body);toast('Backup criado: '+x.file);showSaves(game)}catch(e){status.textContent=e.message}});
   btn(row,r.folder?'Trocar pasta de saves…':'Escolher pasta de saves…','secondary',async()=>{try{const p=await bridgeRequest('/pick',{kind:'folder'});if(!p.path)return;await bridgeRequest('/saves/set-folder',{gameId:game.id,folder:p.path});showSaves(game)}catch(e){status.textContent=e.message}});
   if(r.folder)btn(row,'Usar detecção automática','secondary',async()=>{await bridgeRequest('/saves/set-folder',{gameId:game.id,folder:''});showSaves(game)});
   btn(row,'Abrir pasta de backups','secondary',()=>bridgeRequest('/saves/open',{gameId:game.id}).catch(e=>toast(e.message)));
   list.replaceChildren();
   if(!(r.backups||[]).length)list.append(el('p','hx-note','Nenhum backup ainda.'));
   for(const b of r.backups||[]){
    const it=el('div','hx-item','<div><b>'+esc(b.date.replace('T',' '))+'</b><small>'+esc(b.file)+' · '+Math.max(1,Math.round(b.size/1024))+' KB</small></div>');
    const r2=btn(it,'Restaurar','secondary',async()=>{
     if(window.CloudSaves&&CloudSaves.confirmRestore){if(!(await CloudSaves.confirmRestore(body,b.file,game.title)))return}   /* mostra os arquivos que serão substituídos */
     else if(r2.dataset.confirm!=='1'){r2.dataset.confirm='1';r2.textContent='Confirmar? (o save atual será guardado antes)';return}
     try{const x=await bridgeRequest('/saves/restore',Object.assign({backup:b.file},body));toast(x.restored+' arquivo(s) restaurado(s).');showSaves(game)}catch(e){status.textContent='Falha ao restaurar: '+e.message}});
    list.append(it);
   }
   if(window.CloudSaves)CloudSaves.decorate({status,row,list,body,info:r,refresh:()=>showSaves(game)});
  };
  try{render(await bridgeRequest('/saves/info',body))}catch(e){status.textContent='Não foi possível ler os saves: '+e.message}
 }

 async function showAchievements(game){
  const status=el('p','hx-note','Consultando o RetroAchievements…'),list=el('div','hx-list');
  setPanel('Conquistas (RetroAchievements)',status,list);
  try{
   const r=await bridgeRequest('/ra/progress',{system:game.system,title:game.title});
   if(!r.supported){status.textContent='Este sistema não tem conquistas no RetroAchievements.';return}
   if(!r.found){status.textContent='Não encontrei este jogo no RetroAchievements pelo nome. Corrija o nome oficial do jogo e tente de novo.';return}
   status.innerHTML='<b>'+esc(r.earned)+' de '+esc(r.total)+'</b> conquistas · '+esc(r.completion||'0%')+' — '+esc(r.title)+'<br>Associação feita pelo nome do jogo; ao jogar, o RetroArch confere pelo arquivo da ROM.';
   const open=el('div','hx-row');btn(open,'Abrir página do jogo','secondary',()=>bridgeRequest('/open-url',{url:r.url}).catch(e=>toast(e.message)));status.after(open);
   const items=(r.achievements||[]).sort((a,b)=>(b.earned?1:0)-(a.earned?1:0));
   for(const a of items){const it=el('div','hx-item hx-ach'+(a.earned?'':' off'));const img=el('img');img.alt='';img.loading='lazy';img.src=a.badge;it.append(img,el('div','','<b>'+esc(a.title)+'</b><small>'+esc(a.description)+'</small>'),el('small','',esc(a.points)+' pts'));list.append(it)}
  }catch(e){status.textContent=e.message}
 }

 /* ---------- configurações extras ---------- */
 function buildSettings(){
  if($('#hxSettings'))return;
  const s=el('div','library-scan hx-fields');s.id='hxSettings';
  s.innerHTML='<h3 style="margin:0 0 4px;font-size:15px">Recursos extras</h3>'+
   '<label for="hxRaUser">Usuário do RetroAchievements</label><input id="hxRaUser" autocomplete="off">'+
   '<label for="hxRaKey">Chave da API web do RetroAchievements (em Configurações do site)</label><input id="hxRaKey" type="password" autocomplete="off">'+
   '<label style="display:flex;gap:10px;align-items:center;margin:12px 0"><input type="checkbox" id="hxAutoBackup" style="width:18px;height:18px"> Fazer backup dos saves sempre que abrir um jogo</label>'+
   '<label style="display:flex;gap:10px;align-items:center;margin:12px 0"><input type="checkbox" id="hxAutoUpd" style="width:18px;height:18px"> Atualizar ports sozinho (baixa a versão nova quando nenhum jogo está aberto; versões fixadas ficam como estão)</label>'+
   '<label style="display:flex;gap:10px;align-items:center;margin:12px 0"><input type="checkbox" id="hxAutoCores" style="width:18px;height:18px"> Atualizar núcleos do RetroArch sozinho (1 vez por dia, só com o RetroArch fechado; o núcleo antigo fica guardado em cores\_anteriores)</label>'+
   '<label for="hxUpdateUrl">Endereço do manifesto de atualização (opcional, https)</label><input id="hxUpdateUrl" autocomplete="off" placeholder="https://.../arcadehub-update.json">'+
   '<p class="bridge-help">As chaves ficam só neste computador, protegidas pelo Windows, e nunca aparecem de novo na tela. Deixe o campo vazio para manter a chave atual ou digite - para apagar.</p>'+
   '<div class="hx-row"><button class="primary" type="button" id="hxSave">Salvar recursos extras</button><button class="secondary" type="button" id="hxRaTest">Testar RetroAchievements</button><button class="secondary" type="button" id="hxUpdate">Verificar atualização</button><button class="secondary" type="button" id="hxDiag">Exportar diagnóstico</button></div>'+
   '<p class="hx-note" id="hxStatus" role="status"></p>';
  $('#settingsModal .modal-actions').before(s);
  buildEmuUpdates();buildEmuInstall();buildBios();buildConvert();
  const st=t=>$('#hxStatus').textContent=t;
  $('#hxSave').onclick=async()=>{try{hx.settings=await bridgeRequest('/settings/set',{raKey:$('#hxRaKey').value,raUser:$('#hxRaUser').value,autoBackup:$('#hxAutoBackup').checked,autoUpdatePorts:$('#hxAutoUpd').checked,autoUpdateCores:$('#hxAutoCores').checked,updateUrl:$('#hxUpdateUrl').value});fillSettings();syncPortGames();st('Recursos extras salvos.')}catch(e){st(e.message)}};
  $('#hxRaTest').onclick=async()=>{st('Testando…');try{const r=await bridgeRequest('/ra/test',{});st(r.ok?'Conectado como '+r.user+' ('+r.points+' pontos).':'Usuário ou chave não reconhecidos.')}catch(e){st(e.message)}};
  $('#hxDiag').onclick=async()=>{try{const r=await bridgeRequest('/diag/export',{});st('Diagnóstico salvo em '+r.path+'. Ele inclui o log e os caminhos configurados, sem as chaves.')}catch(e){st(e.message)}};
  $('#hxUpdate').onclick=async()=>{
   st('Verificando…');
   try{
    const r=await bridgeRequest('/update/check',{});
    if(!r.configured)return st('Versão '+r.current+'. Informe o endereço do manifesto de atualização para verificar novas versões.');
    if(!r.available)return st('Você já tem a versão mais recente ('+r.current+').');
    st('Nova versão '+r.latest+' disponível (atual '+r.current+'). '+(r.notes||''));
    const b=$('#hxUpdate');b.textContent='Instalar '+r.latest;b.onclick=async()=>{
     if(b.dataset.confirm!=='1'){b.dataset.confirm='1';b.textContent='Confirmar: fechar e atualizar';return}
     st('Baixando e conferindo o SHA-256…');try{await bridgeRequest('/update/install',{});st('Atualização conferida. O mimic vai fechar e abrir de novo.')}catch(e){st(e.message)}};
   }catch(e){st('Não foi possível verificar: '+e.message)}
  };
 }
 /* ---------- emuladores e núcleos: versões novas ---------- */
 function buildEmuUpdates(){
  if($('#hxEmuUpd'))return;
  const s=el('div','library-scan hx-fields');s.id='hxEmuUpd';
  s.innerHTML='<h3 style="margin:0 0 4px;font-size:15px">Emuladores e núcleos</h3>'+
   '<p class="bridge-help">Confere se existe versão nova dos seus emuladores e dos complementos do RetroArch.</p>'+
   '<div class="hx-row"><button class="secondary" type="button" id="hxEmuCheck">Verificar agora</button><button class="primary" type="button" id="hxCoreUpd" hidden>Atualizar núcleos</button></div>'+
   '<div id="hxEmuList" class="hx-emu-list"></div><p class="hx-note" id="hxEmuStatus" role="status"></p>';
  $('#hxSettings').after(s);
  const st=t=>$('#hxEmuStatus').textContent=t;
  let outdated=[];
  async function check(fresh){
   st('Verificando…');
   try{
    const r=await bridgeRequest('/emus/updates',{fresh});
    const list=$('#hxEmuList');list.innerHTML='';
    for(const e of r.emulators||[]){
     const row=el('div','hx-emu');
     const ver=e.local?'versão '+esc(e.local):'instalado em '+dateBR(e.localDate);
     const tag=e.status==='update'?'<b class="up">Nova: '+esc(e.latest)+(e.date?' ('+dateBR(e.date)+')':'')+'</b>':e.status==='ok'?'<span class="okv">Atualizado</span>':'<span class="unk">'+(e.latest?'Última: '+esc(e.latest):e.error?'Sem resposta agora':'Confira no site')+'</span>';
     row.innerHTML='<span class="n">'+esc(e.name)+'</span><small>'+ver+'</small>'+tag;
     const b=el('button','secondary','Baixar');b.type='button';b.onclick=()=>bridgeRequest('/open-url',{url:e.page}).catch(x=>st(x.message));row.append(b);list.append(row)}
    const cores=r.cores||[];outdated=cores.filter(c=>c.update);
    const row=el('div','hx-emu');
    row.innerHTML='<span class="n">Núcleos do RetroArch</span><small>'+cores.length+' instalados</small>'+(outdated.length?'<b class="up">'+outdated.length+' com versão nova: '+esc(outdated.map(c=>c.core).join(', '))+'</b>':'<span class="okv">Todos atualizados</span>');
    if(cores.length)list.append(row);
    $('#hxCoreUpd').hidden=!outdated.length;
    if(r.coreError)st('Lista de núcleos indisponível agora: '+r.coreError);
    else if(r.job?.state==='running'){st(r.job.message);follow()}
    else st(!r.emulators?.length&&!cores.length?'Nenhum emulador configurado ainda.':'Verificado agora.');
   }catch(e){st('Não foi possível verificar: '+e.message)}
  }
  async function follow(){
   for(;;){await new Promise(r=>setTimeout(r,1500));let j;try{j=await bridgeRequest('/emus/update-status',{})}catch{return}
    st(j.message+(j.total?' ['+j.done+'/'+j.total+']':''));if(j.state!=='running'){toast(j.message);return check(false)}}
  }
  $('#hxEmuCheck').onclick=()=>check(true);
  $('#hxCoreUpd').onclick=async()=>{
   const b=$('#hxCoreUpd'),mb=outdated.reduce((a,c)=>a+(c.sizeMb||0),0);
   if(b.dataset.confirm!=='1'){b.dataset.confirm='1';b.textContent='Confirmar ('+outdated.length+' núcleos, ~'+Math.round(mb)+' MB)';return}
   b.dataset.confirm='';b.textContent='Atualizar núcleos';
   try{await bridgeRequest('/emus/update-cores',{});follow()}catch(e){st(e.message)}};
  check(false);
 }
 /* ---------- Instalar emuladores (portáteis, conferidos, já configurados no mimic) ---------- */
 function buildEmuInstall(){
  if($('#hxEmuInst'))return;
  const s=el('div','library-scan hx-fields');s.id='hxEmuInst';
  s.innerHTML='<h3 style="margin:0 0 4px;font-size:15px">Instalar emuladores</h3><p class="bridge-help">Clique em Instalar: o mimic baixa o emulador do site oficial, guarda na pasta dele e já deixa tudo pronto para jogar.</p><div id="hxEmuInstList" class="hx-emu-list"></div><p class="hx-note" id="hxEmuInstSt" role="status"></p>';
  ($('#hxEmuUpd')||$('#hxSettings')).before(s);
  /* caminho único para o leigo: o assistente faz emulador, BIOS e jogos em ordem */
  if(window.HubSetup){const g=el('button','primary','Configurar um console passo a passo');g.type='button';
   g.onclick=()=>{$('#settingsModal')?.classList.remove('open');HubSetup.open('')};s.querySelector('h3').after(g)}
  const st=t=>$('#hxEmuInstSt').textContent=t;
  const configure=async(src,exe)=>{
   const done=[];
   for(const sys of src.systems){
    const has=(gamesBySystem.get(sys)||[]).length>0,prof=emulatorProfiles[sys];
    if(src.id==='retroarch'){if(!has||prof?.exePath)continue;try{await bridgeRequest('/emus/install-core',{exe,system:sys})}catch(e){continue}}
    else if(prof?.exePath&&prof.emulatorId&&prof.emulatorId!==src.id)continue;   /* não troca o que o jogador já escolheu */
    try{const r=await HubEmu.setupPath(sys,exe);if(r.ok)done.push(sysById(sys)?.name||sys)}catch{}
   }
   return done};
  const draw=async()=>{
   let r;try{r=await bridgeRequest('/emus/install-list',{})}catch(e){st(e.message);return}
   const list=$('#hxEmuInstList');list.innerHTML='';
   for(const e of r.emulators){
    const row=el('div','hx-emu');row.innerHTML='<span class="n">'+esc(e.name)+'</span><small>'+esc(e.systems.map(x=>sysById(x)?.short||x).slice(0,6).join(' · '))+'</small>'+(e.installed?'<span class="okv">Instalado'+(e.external?' · '+esc(String(e.exe).replace(/\\[^\\]+$/,'')):'')+'</span>':'');
    /* instalado pelo jogador em outra pasta: não oferece baixar de novo (as versões novas ficam em "Emuladores e núcleos") */
    if(e.external){const o=el('button','secondary','Abrir pasta');o.type='button';o.onclick=()=>bridgeRequest('/emus/bios-open',{dir:String(e.exe).replace(/\\[^\\]+$/,'')}).catch(x=>st(x.message));row.append(o);list.append(row);continue}
    const b=el('button','secondary',e.installed?'Atualizar':'Instalar');b.type='button';
    if(e.installed){b.hidden=true;row.dataset.emu=e.id}   /* "Atualizar" só aparece se houver versão nova (conferido logo abaixo) */
    b.onclick=async()=>{b.disabled=true;try{await bridgeRequest('/emus/install',{id:e.id})}catch(x){st(x.message);b.disabled=false;return}
     for(;;){await new Promise(z=>setTimeout(z,900));let j;try{j=await bridgeRequest('/emus/install-status',{id:e.id})}catch{break}
      b.textContent=(j.percent||0)+'%';st(j.message||'');if(j.state==='running')continue;
      if(j.state==='done'){const c=await configure(e,j.exe);st(e.name+' instalado'+(c.length?' e configurado para '+c.join(', '):'')+'.');toast(e.name+' pronto.')}
      else st(j.error||j.message);break}
     draw()};
    row.append(b);list.append(row)}
   /* confere a versão dos instalados: em dia = sem botão; versão nova = "Atualizar para vX"; sem resposta = "Atualizar" */
   let v={};try{v=await bridgeRequest('/emus/install-versions',{})}catch{}
   for(const row of list.querySelectorAll('[data-emu]')){
    const info=v[row.dataset.emu]||{},b=row.querySelector('button'),ok=row.querySelector('.okv');
    const tag=String(info.latest||'').replace(/^v/i,''),local=String(info.local||'').replace(/(\.0)+$/,'');
    if(info.status==='ok'){if(ok)ok.textContent='✓ Atualizado'+(local?' · v'+local:'');b.remove()}
    else{if(info.status==='update'&&tag){b.textContent='Atualizar para v'+tag;if(ok&&local)ok.textContent='Instalado · v'+local}b.hidden=false}
   }};
  draw();
 }
 /* ---------- BIOS e firmware: confere o que cada console configurado pede ---------- */
 function buildBios(){
  if($('#hxBios'))return;
  const s=el('div','library-scan hx-fields');s.id='hxBios';
  s.innerHTML='<h3 style="margin:0 0 4px;font-size:15px">BIOS e firmware</h3><p class="bridge-help">Alguns consoles precisam de um arquivo do próprio aparelho (a BIOS) para ligar. Escolha o arquivo e o mimic confere e coloca no lugar certo. O mimic não baixa BIOS: ela é da fabricante.</p><div id="hxBiosList" class="hx-emu-list"></div><p class="hx-note" id="hxBiosSt"></p>';
  ($('#hxEmuUpd')||$('#hxSettings')).before(s);
  const st=t=>$('#hxBiosSt').textContent=t;
  const draw=async()=>{
   let r;try{r=await bridgeRequest('/emus/bios',{})}catch(e){st(e.message);return}
   const list=$('#hxBiosList');list.innerHTML='';
   if(!r.bios.length){list.append(el('p','hx-note','Configure um emulador de PS1, PS2, Saturn, Sega CD, Dreamcast, DS, GBA ou PS3 para conferir a BIOS.'));return}
   for(const b of r.bios){
    const row=el('div','hx-emu');
    row.innerHTML='<span class="n">'+esc(sysById(b.system)?.name||b.system.toUpperCase())+'</span><small>'+esc(b.emulator)+'</small>'+(b.ok?'<span class="okv">✓ '+esc(b.model||b.files.join(', ')||'instalado')+'</span>':'<b class="'+(b.optional?'unk':'up')+'" style="color:'+(b.optional?'':'#ffcf6b')+'">'+(b.optional?'Opcional: ':'Falta: ')+esc(b.label)+'</b>');
    if(!b.firmware){const p=el('button','secondary','Escolher arquivo…');p.type='button';p.onclick=async()=>{try{const f=await bridgeRequest('/pick',{kind:'file',title:b.label});if(!f.path)return;const res=await bridgeRequest('/emus/bios-place',{system:b.system,path:f.path});toast('BIOS colocada: '+res.file);draw()}catch(e){st(e.message)}};row.append(p)}
    const o=el('button','secondary','Abrir pasta');o.type='button';o.onclick=()=>bridgeRequest('/emus/bios-open',{dir:b.dir}).catch(e=>st(e.message));row.append(o);
    list.append(row)}};
  draw();
 }
 /* ---------- Converter imagens de disco ---------- */
 function buildConvert(){
  if($('#hxConv'))return;
  const s=el('div','library-scan hx-fields');s.id='hxConv';
  s.innerHTML='<h3 style="margin:0 0 4px;font-size:15px">Converter imagens de disco</h3><p class="bridge-help">Se um jogo não abre por causa do formato do arquivo, escolha ele aqui e o mimic cria uma cópia no formato comum (.iso). O arquivo original não é alterado.</p><div class="hx-row"><button class="secondary" type="button" id="hxConvPick">Escolher imagem…</button></div><p class="hx-note" id="hxConvSt"></p>';
  ($('#hxEmuUpd')||$('#hxSettings')).before(s);
  const st=t=>$('#hxConvSt').textContent=t;
  bridgeRequest('/convert/info',{}).then(i=>st((i.dolphinTool?'DolphinTool encontrado. ':'RVZ/WBFS: instale o Dolphin acima. ')+(i.chdman?'chdman encontrado.':'CHD: precisa do chdman (MAME).'))).catch(()=>{});
  $('#hxConvPick').onclick=async()=>{
   let f;try{f=await bridgeRequest('/pick',{kind:'file',extensions:['cso','zso','iso','xiso','rvz','wia','wbfs','gcz','ciso','chd'],title:'Imagem para converter'})}catch(e){return st(e.message)}
   if(!f.path)return;let j;try{j=await bridgeRequest('/convert/start',{path:f.path})}catch(e){return st(e.message)}
   for(;;){await new Promise(z=>setTimeout(z,1000));let s2;try{s2=await bridgeRequest('/convert/status',{job:j.job})}catch{break}
    st((s2.percent?s2.percent+'% · ':'')+(s2.message||''));if(s2.state!=='running'){if(s2.state==='done')toast('Convertido: '+String(s2.output).split(/[\\/]/).pop());break}}};
 }
 function fillSettings(){
  const s=hx.settings;if(!s)return;
  $('#hxRaKey').value='';$('#hxRaKey').placeholder=s.raKeySet?'Configurada (vazio = manter)':'Não configurada';
  $('#hxRaUser').value=s.raUser||'';$('#hxAutoBackup').checked=!!s.autoBackup;$('#hxAutoUpd').checked=s.autoUpdatePorts!==false;$('#hxAutoCores').checked=s.autoUpdateCores!==false;$('#hxUpdateUrl').value=s.updateUrl||'';
 }

 /* ---------- entradas na interface existente ---------- */
 function wire(){
  if(!BRIDGE)return;
  buildSettings();
  new MutationObserver(()=>{if($('#settingsModal').classList.contains('open')){fillSettings();bridgeRequest('/settings/get',{}).then(s=>{hx.settings=s;fillSettings()}).catch(()=>{})}}).observe($('#settingsModal'),{attributes:true,attributeFilter:['class']});
  bridgeRequest('/settings/get',{}).then(s=>{hx.settings=s}).catch(()=>{});
  const lp=$('#libOpenPorts');if(lp)lp.addEventListener('click',()=>{$('#libModal').classList.remove('open');goTab('ports')});
  loadPorts();
  refreshPlaytime();pollPending();
  setInterval(()=>{if(!document.hidden)refreshPlaytime()},15000);
  setTimeout(pollPending,2500);
  addEventListener('focus',refreshPlaytime);
 }
 /* ---------- Central de Ports (ports nativos e recompilações; ideias do RecompLauncher) ---------- */
 const pt={list:null,dir:'',sevenZip:true,loading:false,timer:0,openId:null,release:{},updates:{},watch:new Set()};
 /* Avise-me: ports "em breve" que o jogador quer acompanhar (o mimic avisa quando lançarem) */
 async function loadWatch(){try{const r=await bridgeRequest('/ports/watch',{});pt.watch=new Set(r.watch||[])}catch(e){}}
 async function toggleWatch(p){const on=!pt.watch.has(p.id);try{const r=await bridgeRequest('/ports/watch',{id:p.id,on});pt.watch=new Set(r.watch||[]);toast(on?'Pronto: aviso quando '+p.name+' for lançado.':'Aviso de '+p.name+' desligado.')}catch(e){toast(e.message)}}
 loadWatch();
 bridgeRequest('/radar/status',{}).then(r=>{pt.radarSources=(r.sources||[]).filter(s=>s.items>0).length;pt.radarStatus=r;radarNotifyOnce(r)}).catch(()=>{});
 const portLibId=id=>'rport_'+id;
 const portArtKind=()=>hx.settings?.sgdbKeySet?'grid':'box';
 const portCover=p=>'http://127.0.0.1:47831/cover/port?id='+encodeURIComponent(p.id)+'&v='+portArtKind();
 // Arte vertical (SteamGridDB) preenche o card; caixa deitada (Libretro) aparece inteira, sem faixas cinza.
 function fitPortArt(img,tile){const tall=img.naturalHeight>=img.naturalWidth*1.2;img.classList.toggle('port-fill',tall);tile.classList.toggle('port-box',!tall)}
 function portById(id){return (pt.list||[]).find(p=>p.id===id)}
 function portStatus(p){
  if(p.job&&p.job.state==='queued')return{txt:'Na fila de instalação',cls:'hot'};
  if(p.job&&p.job.state==='running')return{txt:'Instalando… '+(p.job.percent||0)+'%',cls:'hot'};
  if(!p.installed)return{txt:'Não instalado',cls:''};
  if(pt.updates[p.id])return{txt:'Atualização: '+pt.updates[p.id],cls:'warn'};
  if(p.setupState==='firstRun')return{txt:'1ª vez: o jogo pede o arquivo no menu dele',cls:'warn'};
  if(!p.ready)return{txt:'Falta configurar o arquivo do jogo',cls:'warn'};
  return{txt:'Pronto para jogar · '+p.tag,cls:'hot'};
 }
 // A lista completa vem uma vez; depois, só os ports instalados/em andamento são atualizados (leve).
 async function loadPorts(force,full){
  if(!BRIDGE)return null;
  if(pt.loading&&!force)return pt.list;pt.loading=true;
  try{
   const light=!!pt.list&&!full;
   const r=await bridgeRequest('/ports/catalog',{light});
   if(light){const map=new Map(r.ports.map(p=>[p.id,p]));pt.list=pt.list.map(p=>map.get(p.id)||(p.installed||p.job?Object.assign({},p,{installed:false,job:null}):p));for(const p of r.ports)if(!pt.list.some(x=>x.id===p.id))pt.list.push(p)}
   else pt.list=r.ports||[];
   pt.dir=r.dir;pt.sevenZip=r.sevenZip;
   const verChanged=pt.catalogInfo&&r.catalog&&r.catalog.version!==pt.catalogInfo.version;
   pt.catalogInfo=r.catalog;syncPortGames();
   if(light&&verChanged)return loadPorts(true,true);
   if(r.catalog?.loading)setTimeout(async()=>{await loadPorts(true,true);if(tab==='ports'&&!$('.modal-backdrop.open')){const a=document.activeElement?.dataset||{};renderMain(a.kind?{kind:a.kind,id:a.id}:null)}},3000);
   return pt.list;
  }
  catch(e){toast('Central de Ports: '+e.message);return pt.list}finally{pt.loading=false}
 }
 // Port instalado vira jogo da biblioteca (tempo de jogo, favoritos, saves, atalho).
 function syncPortGames(){
  let changed=false;
  for(const p of pt.list||[]){
   const id=portLibId(p.id),ex=customGames.find(g=>g.id===id);
   if(p.installed&&!ex){customGames.push({id,system:p.system,title:p.name,genre:'Port nativo · '+(p.game||p.repo),year:p.tag,symbol:'🧩',colors:sysById(p.system)?.colors||['#2f4a6e','#121c2b'],custom:true,portId:p.id,launchOptions:[{id:'rport',label:'Port: '+p.name,kind:'rport',portId:p.id}],coverUrl:portCover(p),coverCacheKey:'port|'+p.id+'|'+portArtKind()});changed=true}
   else if(!p.installed&&ex){customGames=customGames.filter(g=>g.id!==id);changed=true}
   else if(ex&&(ex.year!==p.tag||ex.coverUrl!==portCover(p))){ex.year=p.tag;ex.coverUrl=portCover(p);ex.coverCacheKey='port|'+p.id+'|'+portArtKind();changed=true}
  }
  if(changed){persistGames();rebuildGames()}
 }
 // Filtros e "Ver mais" da Central de Ports (lembrados neste computador).
 const portFilters=(()=>{try{return JSON.parse(localStorage.getItem('arcade_ports_filters')||'{}')}catch{return {}}})();
 // Barra de ícones da Central de Ports (canto superior direito): só o símbolo; o texto aparece ao focar/passar o mouse.
 const PORT_FILTERS=[['ai','Feitos com IA','Ports gerados com ajuda de IA. Podem ter mais erros que os feitos à mão.','🤖'],['archived','Arquivados','Projetos encerrados pelo autor: não recebem mais atualizações.','🗄'],['soon','Em breve','Ports anunciados que ainda não têm versão para baixar.','⏳'],['radar','Só do Radar (sem curadoria)','Ports que só outros catálogos conhecem: ainda sem a configuração curada do RecompLauncher.','📡'],['single','Citados por só 1 catálogo','Ports que nenhum outro catálogo confirmou ainda.','①']];
 function iconBtn(cls,icon,label,id,onclick,count){
  const b=el('button','ib '+cls,'<span class="i">'+icon+'</span><span class="t">'+esc(label)+'</span>'+(count!=null?'<span class="n">'+count+'</span>':''));
  b.type='button';b.dataset.nav=1;b.dataset.kind='portadd';b.dataset.id=id;b.title=label;b.setAttribute('aria-label',label+(count!=null?' ('+count+')':''));b.onclick=onclick;return b}
 function portFilterChip([key,label,,icon]){
  const hidden=!!portFilters[key];
  const b=iconBtn(hidden?'off':'',icon,(hidden?'Escondendo: ':'Mostrando: ')+label,'pf-'+key,()=>{portFilters[key]=!hidden;try{localStorage.setItem('arcade_ports_filters',JSON.stringify(portFilters))}catch{}renderMain({kind:'portadd',id:'pf-'+key})});
  b.setAttribute('aria-pressed',String(!hidden));return b;
 }
 // Catálogo (para baixar) e Instalados ficam em telas separadas; a escolha é lembrada.
 let portView=(()=>{try{return localStorage.getItem('arcade_ports_view')||''}catch{return ''}})();
 function setPortView(v){portView=v;try{localStorage.setItem('arcade_ports_view',v)}catch{}renderMain(null,true)}
 /* saiu da aba Ports: na volta, começa do padrão (sem a tela Instalados/Em breve escolhida antes) */
 function resetPortView(){if(!portView)return;portView='';try{localStorage.setItem('arcade_ports_view','')}catch{}}
 /* Mesma barra fina da Biblioteca, fixa no topo da lista: a arte do port fica livre no painel de cima */
 function renderPortBar(box,nInst,nCat,nSoon){
  const btns=[];
  for(const [v,icon,label,n] of [['catalog','▦','Catálogo',nCat],['library','✓','Instalados',nInst],['soon','⏳','Em breve',nSoon]]){
   const b=iconBtn(portView===v?'sel':'',icon,label,'pv-'+v,()=>{if(portView!==v)setPortView(v)},n);b.setAttribute('aria-pressed',String(portView===v));b.classList.add('lb-main');btns.push(b);
  }
  const hidden=PORT_FILTERS.filter(x=>portFilters[x[0]]).length;
  const fb=filterBtn('portadd',hidden?hidden+(hidden===1?' oculto':' ocultos'):'',()=>openPortDrawer(fb));btns.push(fb);
  ctaLine(btns);
 }
 /* Botões da aba no painel de cima, alinhados com o JOGAR (mesma altura, à direita) */
 function ctaLine(nodes){
  const ctx=$('#ctxBar');if(!ctx)return;
  ctx.replaceChildren(...nodes);ctx.className='ctx-bar cta-line';ctx.hidden=false;alignCtaLine();
 }
 function alignCtaLine(){
  const ctx=$('#ctxBar');if(!ctx||ctx.hidden||!ctx.classList.contains('cta-line'))return;
  const c=[...document.querySelectorAll('#hero .cta-main,#hero .cta')].find(x=>x.getClientRects().length&&x.offsetHeight);
  if(!c)return;   /* sem botão visível: mantém a última posição */
  const par=(ctx.offsetParent||document.body).getBoundingClientRect(),r=c.getBoundingClientRect();
  ctx.style.top=Math.round(r.top-par.top)+'px';
 }
 addEventListener('resize',()=>requestAnimationFrame(alignCtaLine));
 {const h=document.getElementById('hero');if(h){new MutationObserver(()=>requestAnimationFrame(alignCtaLine)).observe(h,{childList:true,subtree:true,attributes:true,attributeFilter:['class','hidden']});
  /* a medida feita no meio da animação do painel sai deslocada: alinha de novo quando ela termina */
  h.addEventListener('animationend',()=>requestAnimationFrame(alignCtaLine));h.addEventListener('transitionend',()=>requestAnimationFrame(alignCtaLine))}}
 function openPortDrawer(from){
  openDrawer('Filtros dos ports',()=>[
   {title:'Mostrar no catálogo',items:PORT_FILTERS.map(([key,label,,icon])=>({id:'pf-'+key,label,icon,toggle:true,keep:true,on:!portFilters[key],
     pick:()=>{portFilters[key]=!portFilters[key];try{localStorage.setItem('arcade_ports_filters',JSON.stringify(portFilters))}catch{}if(portView!=='catalog'){portView='catalog';try{localStorage.setItem('arcade_ports_view','catalog')}catch{}}renderMain({kind:'portadd',id:'filters'})}}))},
   {title:'Adicionar',items:[{id:'add',label:'Adicionar port do GitHub',icon:'＋',pick:()=>setTimeout(openPortAdd,0)},{id:'adopt',label:'Importar port que já tenho',icon:'📂',pick:()=>setTimeout(adoptPort,0)}]}
  ],from);
 }
 /* Versões do mesmo jogo: o catálogo mostra um card por jogo (a versão recomendada) e o jogador escolhe na página. */
 const portRank=p=>(p.builtIn?1e13:0)+(p.devVerified?1e12:0)+(p.ai?0:1e11)+(p.archived?0:1e10)+(p.soon?0:1e9)+(Number(p.downloads)||0);
 /* Versões = o MESMO jogo da MESMA plataforma de origem, recompilado por autores diferentes
    (ex.: Ocarina of Time de N64 não se mistura com ports de Switch 2 do mesmo jogo). */
 const gkMemo=new Map();
 const portGroupKey=p=>{const raw=(p.game||'')+'\u0001'+(p.origin||p.system||'');let k=gkMemo.get(raw);if(k===undefined){const g=gameKey(p.game);k=g?g+'|'+String(p.origin||p.system||'').toLowerCase():'';gkMemo.set(raw,k)}return k||'#'+p.id};
 /* Grupos de versões calculados uma vez por lista (antes: cada card varria o catálogo inteiro = milhões de comparações) */
 let groupCache={list:null,map:null};
 function versionMap(){
  const list=pt.list||[];if(groupCache.list===list)return groupCache.map;
  const m=new Map();for(const p of list){const k=portGroupKey(p);let a=m.get(k);if(!a){a=[];m.set(k,a)}a.push(p)}
  for(const a of m.values())a.sort((x,y)=>portRank(y)-portRank(x));
  groupCache={list,map:m};return m}
 function portVersions(p){return versionMap().get(portGroupKey(p))||[p]}
 function groupPorts(list){const m=new Map();for(const p of list){const k=portGroupKey(p);if(!m.has(k))m.set(k,[]);m.get(k).push(p)}return [...m.values()].map(v=>v.sort((a,b)=>portRank(b)-portRank(a)))}
 const searchNorm=s=>String(s||'').normalize('NFD').replace(/[̀-ͯ]/g,'').toLowerCase();
 function searchPorts(q){
  if(!q||!pt.list)return [];
  const hits=pt.list.filter(p=>!p.installed&&searchNorm(p.name+' '+(p.game||'')+' '+(p.originName||'')).includes(q));
  return groupPorts(hits).sort((a,b)=>portRank(b[0])-portRank(a[0])).slice(0,40).map(v=>portTile(v[0],portVersions(v[0]).length));
 }
 function portBadges(p){return (p.devVerified?' · ✔':'')+(p.ai?' · IA':'')+(p.soon?' · em breve':'')+(p.archived?' · arquivado':'')+(p.trending?' · em alta':'')+(p.isNew?' · novo':'')}
 function portTile(p,versions){
  const st=portStatus(p),b=el('button','tile game',(versions>1?'<span class="gv">⧉ '+versions+' versões</span>':'')+'<img class="cover-art" alt=""><span class="gt">'+esc((sysById(p.system)?.short||p.originName||p.system)+portBadges(p))+'</span><span class="gs">🧩</span><span class="gn">'+esc(p.name)+'</span>');
  b.type='button';b.dataset.nav=1;b.dataset.kind='port';b.dataset.id=p.id;colorize(b,sysById(p.system)?.colors||['#2f4a6e','#121c2b']);b.setAttribute('aria-label',p.name+' — '+st.txt);
  // A imagem fica visível (só transparente até carregar): com "hidden" o lazy-load do Chromium nunca dispara.
  const img=b.querySelector('img');img.loading='lazy';img.decoding='async';img.onload=()=>{fitPortArt(img,b);b.classList.add('has-cover')};
  // A capa pode ainda estar sendo baixada (primeira vez): tenta de novo algumas vezes antes de desistir.
  let tries=0;img.onerror=()=>{if(++tries>3||!b.isConnected){img.remove();return}setTimeout(()=>{if(b.isConnected)img.src=portCover(p)+'&r='+tries},2500*tries)};img.src=portCover(p);
  if(p.job&&(p.job.state==='running'||p.job.state==='queued')){const pc=Math.max(0,Math.min(100,p.job.percent||0));b.append(el('span','gp','<i style="width:'+pc+'%"></i><em>'+(p.job.state==='queued'?'Na fila':pc+'%')+'</em>'))}
  if(pinnedPortId===p.id)b.classList.add('sel');
  b.onclick=()=>{if(b.closest('#search'))closeSearch();openPort(p.id)};return b;
 }
 // Avisos de atualização: consulta o GitHub no máximo a cada 30 minutos.
 let portUpdAt=0,portUpdBusy=false,portPoll=0;
 async function checkPortUpdates(force){
  if(portUpdBusy||(!force&&Date.now()-portUpdAt<30*60e3)||!(pt.list||[]).some(p=>p.installed))return;
  portUpdBusy=true;
  try{const r=await bridgeRequest('/ports/updates',{});const before=JSON.stringify(pt.updates);pt.updates={};for(const u of r.updates||[])if(u.update)pt.updates[u.id]=u.latest;portUpdAt=Date.now();if(JSON.stringify(pt.updates)!==before&&(tab==='ports'||tab==='home')&&!$('.modal-backdrop.open')){const a=document.activeElement?.dataset||{};renderMain(a.kind?{kind:a.kind,id:a.id}:null)}}
  catch{}finally{portUpdBusy=false}
 }
 // Novidades com o programa aberto: o serviço do mimic renova o catálogo e atualiza os ports sozinho;
 // aqui a tela só acompanha (catálogo novo → recarrega; port atualizando → aviso e barra de progresso).
 let autoSeen=null,autoInstSeen='',emuToastShown=false,coreToastShown=false;
 async function watchAutoUpdates(){
  if(!BRIDGE||document.hidden)return;
  try{
   const s=await bridgeRequest('/ports/auto-status',{});
   if(autoSeen!==null&&s.catalogVersion!==autoSeen&&pt.list){await loadPorts(true,true);if((tab==='ports'||tab==='home')&&!$('.modal-backdrop.open')){const a=document.activeElement?.dataset||{};renderMain(a.kind?{kind:a.kind,id:a.id}:null)}}
   autoSeen=s.catalogVersion;
   const inst=(s.installed||[]).join(',');
   if(inst&&inst!==autoInstSeen&&autoInstSeen!==''){const names=(s.installed||[]).map(id=>portById(id)?.name||id);toast('⟳ Atualizando sozinho: '+names.join(', '));await loadPorts(true);watchQueue?.()}
   autoInstSeen=inst||autoInstSeen||'-';
   if(!emuToastShown&&(s.emuUpdates||[]).length){emuToastShown=true;toast('Emulador com versão nova: '+s.emuUpdates.join(', ')+' — veja em Configurações → Emuladores e núcleos')}
   if(s.coreJob==='running'&&!coreToastShown){coreToastShown=true;toast('⟳ Atualizando núcleos do RetroArch em segundo plano')}
   checkPortUpdates();
   if((pt.list||[]).some(isBusy)&&!portPoll)watchQueue();   /* instalação que já estava rodando (ex.: mimic reaberto) */
  }catch{}
 }
 setTimeout(watchAutoUpdates,8000);setInterval(watchAutoUpdates,10*60e3);
 function updateAllTile(n){const b=el('button','tile game add','<span class="gs">⟳</span><span class="gn">Atualizar tudo ('+n+')</span>');b.type='button';b.dataset.nav=1;b.dataset.kind='portadd';b.dataset.id='portupdate';colorize(b,['#2f6b55','#122a22']);b.onclick=updateAllPorts;return b}
 async function updateAllPorts(){
  try{const r=await bridgeRequest('/ports/update-all',{});toast((r.started||[]).length?'Atualizando '+r.started.length+' port(s), um de cada vez.':'Nenhuma atualização para instalar.');watchQueue()}catch(e){toast(e.message)}
 }
 // Enquanto houver instalação na fila, a aba Ports se atualiza sozinha.
 /* Durante a instalação só o card e o painel do port mudam (barra de progresso no card). Redesenhar a aba inteira
    (~1.500 cards) a cada 2 s deixava tudo lento e fazia o foco "pular", atrapalhando o Cancelar. */
 const isBusy=p=>!!(p.job&&(p.job.state==='running'||p.job.state==='queued'));
 function updatePortCards(){
  for(const p of pt.list||[]){
   const tiles=document.querySelectorAll('#shelves [data-kind="port"][data-id="'+CSS.escape(p.id)+'"]');if(!tiles.length)continue;
   const st=portStatus(p),busy=isBusy(p);
   tiles.forEach(t=>{
    t.setAttribute('aria-label',p.name+' — '+st.txt);
    let g=t.querySelector('.gp');
    if(busy){if(!g){g=el('span','gp','<i></i><em></em>');t.append(g)}const pc=Math.max(0,Math.min(100,p.job.percent||0));g.firstChild.style.width=pc+'%';g.lastChild.textContent=p.job.state==='queued'?'Na fila':pc+'%'}
    else if(g)g.remove();
   });
  }
  if(heroItem?.isConnected&&heroItem.dataset.kind==='port'&&!$('#hero').classList.contains('cta-off'))heroFor(heroItem,true);
 }
 /* Aviso no fim de cada instalação, esteja o jogador onde estiver (uma vez por instalação) */
 const jobWas=new Map();
 function noticeJobs(list){
  for(const p of list){const was=jobWas.get(p.id),now=p.job?.state||'';
   if(isBusy(p)){jobWas.set(p.id,now);continue}
   if(!was)continue;jobWas.delete(p.id);
   if(now==='done'){delete pt.updates[p.id];toast(p.name+': '+(p.job.message||'instalado.')+' Pronto para jogar.')}
   else if(now==='failed'&&!/^cancelad/i.test(String(p.job.message||'').trim()))toast('Falha ao instalar '+p.name+': '+(p.job.message||'erro desconhecido'))}
 }
 function watchQueue(){
  clearInterval(portPoll);for(const p of pt.list||[])if(isBusy(p))jobWas.set(p.id,p.job.state);updatePortCards();
  portPoll=setInterval(async()=>{
   const before=new Map((pt.list||[]).map(p=>[p.id,!!p.installed]));
   await loadPorts(true);
   const list=pt.list||[],busy=list.some(isBusy),changed=list.some(p=>before.get(p.id)!==!!p.installed);
   noticeJobs(list);
   if((tab==='ports'||tab==='home')&&!$('.modal-backdrop.open')){
    if(changed||!busy){const a=document.activeElement?.dataset||{};renderMain(a.kind?{kind:a.kind,id:a.id}:null);const done=list.filter(p=>p.installed&&before.get(p.id)===false).map(p=>p.id);if(done.length&&window.HubCelebrate)HubCelebrate(done)}   /* só redesenha quando uma instalação termina */
    else updatePortCards();
   }else updatePortCards();   /* outras abas (Biblioteca, busca): só a barra dos cards */
   if(!busy){clearInterval(portPoll);portPoll=0;for(const p of list)if(p.job?.state==='done')delete pt.updates[p.id]}
  },1500);
 }
 /* ---------- "Ports e recomps que você já tem" (como o RecompLauncher) ----------
    O mimic procura sozinho nas pastas comuns; cada pasta reconhecida aparece com capa, caminho, versão e o projeto sugerido.
    Marque, troque o projeto em "Alterar…" se precisar e adicione todos de uma vez. As pastas ficam onde estão. */
 async function adoptPort(){
  let m=$('#hxAdopt');
  if(!m){m=el('div','modal-backdrop');m.id='hxAdopt';m.innerHTML='<div class="modal hx-adopt" role="dialog" aria-modal="true" aria-labelledby="hxAdoptT"><h2 id="hxAdoptT">Ports e recomps que você já tem</h2>'+
   '<p class="hx-adopt-lead">Confira o projeto sugerido para cada pasta. Projetos do catálogo recebem atualizações aqui; o mimic não move nem copia nada — suas pastas continuam onde estão.</p>'+
   '<div class="hx-adopt-list" id="hxAdoptList"></div><p class="hx-adopt-st" id="hxAdoptSt" role="status"></p>'+
   '<div class="hx-adopt-foot"><button type="button" class="secondary" id="hxAdoptPick">Escolher uma pasta…</button><span></span><button type="button" class="secondary" id="hxAdoptCancel">Cancelar</button><button type="button" class="primary" id="hxAdoptGo" disabled>Adicionar</button></div></div>';
   document.body.append(m);
   m.addEventListener('click',e=>{if(e.target===m)m.classList.remove('open')});
   $('#hxAdoptCancel').onclick=()=>m.classList.remove('open')}
  const list=$('#hxAdoptList'),st=t=>$('#hxAdoptSt').textContent=t,go=$('#hxAdoptGo');
  const rows=[];
  const count=()=>{const n=rows.filter(r=>r.on&&!r.blocked).length;go.disabled=!n;go.textContent=n?'Adicionar '+n+(n===1?' jogo':' jogos'):'Adicionar'};
  const allPorts=()=>(pt.list||[]).filter(p=>!p.installed).slice().sort((a,b)=>String(a.name).localeCompare(String(b.name),'pt'));
  const addRow=(f,top)=>{
   if(rows.some(r=>r.folder.toLowerCase()===String(f.folder).toLowerCase()))return;
   const r={folder:f.folder,exe:f.exe,id:f.id,on:!f.installed,blocked:!!f.installed};rows.push(r);
   const it=el('div','hx-adopt-item'+(r.blocked?' off':''));
   const cb=el('input');cb.type='checkbox';cb.checked=r.on;cb.disabled=r.blocked;cb.setAttribute('aria-label','Adicionar '+f.name);cb.onchange=()=>{r.on=cb.checked;count()};
   const img=el('img','hx-adopt-cover');img.alt='';img.loading='lazy';img.onerror=()=>img.classList.add('none');
   const info=el('div','hx-adopt-info');
   const draw=()=>{const p=portById(r.id)||{name:f.name,repo:f.repo};img.classList.remove('none');img.src=portCover({id:r.id});
    info.innerHTML='<b>'+esc(p.name||f.name)+'</b><code>'+esc(r.folder)+'</code><small>'+(f.manifest?'Reconhecido pelo recomplauncher.json':'Uma pasta que você já tem')+' · '+(f.version?'versão '+esc(f.version):'versão desconhecida')+' · '+esc(p.repo||f.repo||'')+(r.blocked?' · <em>já está na sua lista</em>':'')+'</small>'};
   draw();
   const alt=el('button','secondary hx-adopt-alt','Alterar…');alt.type='button';alt.disabled=r.blocked;
   alt.onclick=()=>{const sel=el('select','hx-adopt-sel');const opts=[...(f.others||[]).filter(o=>!o.installed),...allPorts().map(p=>({id:p.id,name:p.name}))];const seen=new Set();
    sel.innerHTML='<option value="">Escolha o projeto…</option>'+opts.filter(o=>!seen.has(o.id)&&seen.add(o.id)).map(o=>'<option value="'+esc(o.id)+'"'+(o.id===r.id?' selected':'')+'>'+esc(o.name)+'</option>').join('');
    sel.onchange=()=>{if(!sel.value)return;r.id=sel.value;draw();sel.replaceWith(alt);alt.focus()};alt.replaceWith(sel);sel.focus()};
   it.append(cb,img,info,alt);top?list.prepend(it):list.append(it);count()};
  $('#hxAdoptPick').onclick=async()=>{
   let pick;try{pick=await bridgeRequest('/pick',{kind:'folder',title:'Escolha a pasta do port ou recomp que você já tem'})}catch(e){return st(e.message)}
   if(!pick?.path)return;st('Lendo a pasta…');
   try{const s=await bridgeRequest('/ports/adopt-scan',{folder:pick.path});const sug=(s.suggestions||[]).filter(x=>!x.installed);
    if(!sug.length){st('Não reconheci esse port. Escolha o projeto em "Alterar…".')}else st('');
    const b=sug[0]||{};addRow({folder:s.folder,exe:(s.exes||[])[0]||'',id:b.id||'',name:b.name||'Escolha o projeto',repo:'',version:'',manifest:!!s.manifestRepo,others:sug.slice(1)},true)}
   catch(e){st(e.message)}};
  go.onclick=async()=>{
   const todo=rows.filter(r=>r.on&&!r.blocked);if(!todo.length)return;
   if(todo.some(r=>!r.id))return st('Escolha o projeto de cada pasta marcada (botão "Alterar…").');
   go.disabled=true;let ok=0;const fails=[];
   for(const r of todo){st('Adicionando '+(portById(r.id)?.name||r.id)+'…');
    try{const res=await bridgeRequest('/ports/adopt',{id:r.id,folder:r.folder,exe:r.exe});pt.list=res.ports||pt.list;ok++}catch(e){fails.push((portById(r.id)?.name||r.id)+': '+e.message)}}
   syncPortGames();
   if(fails.length){st(fails.join(' · '));count()}else{m.classList.remove('open');toast(ok+(ok===1?' jogo adicionado':' jogos adicionados')+' à sua lista de ports.');if(tab==='ports'||tab==='home')renderMain()}};
  list.replaceChildren();count();st('Procurando ports e recomps nas suas pastas…');m.classList.add('open');setTimeout(()=>$('#hxAdoptPick').focus(),50);
  if(!pt.list){try{await loadPorts()}catch{}}
  try{const r=await bridgeRequest('/ports/adopt-find',{});(r.found||[]).forEach(f=>addRow(f,false));
   st(rows.length?rows.length+(rows.length===1?' pasta encontrada':' pastas encontradas')+' na Área de Trabalho, Downloads, Documentos e pastas de jogos.':'Não encontrei ports nas pastas de sempre. Use "Escolher uma pasta…".');
   const first=list.querySelector('input:not(:disabled)');if(first)first.focus()}
  catch(e){st('Não consegui procurar: '+e.message)}
 }
 async function adoptPortOld(){
  let pick;try{pick=await bridgeRequest('/pick',{kind:'folder',title:'Escolha a pasta do port que você já tem no PC'})}catch(e){return toast(e.message)}
  if(!pick.path)return;
  let scan;try{scan=await bridgeRequest('/ports/adopt-scan',{folder:pick.path})}catch(e){return toast(e.message)}
  buildPortModal();pt.openId=null;resetPortDownloads();$('#hxPortHero').hidden=true;$('#hxPortName').classList.remove('hx-hide-name');$('#hxPortName').textContent='Importar port';
  $('#hxPortMeta').textContent=scan.folder;$('#hxPortNeeds').textContent='O mimic passa a cuidar desta pasta sem mover nem copiar os arquivos. Se você tirar o port da lista depois, a pasta continua intacta.';
  $('#hxPortChips').replaceChildren();$('#hxPortStatus').textContent='';$('#hxPortActions').replaceChildren();$('#hxPortAbout').replaceChildren();$('#hxPortProgress').hidden=true;
  const exeSel=el('select');for(const e of scan.exes){const o=el('option');o.value=e;o.textContent=e.slice(scan.folder.length+1);exeSel.append(o)}
  const list=el('div','hx-list');
  const sug=(scan.suggestions||[]).filter(s=>!s.installed);
  const doAdopt=async id=>{try{const r=await bridgeRequest('/ports/adopt',{id,folder:scan.folder,exe:exeSel.value});pt.list=r.ports;syncPortGames();toast('Port importado.');openPort(id)}catch(e){toast(e.message)}};
  if(sug.length)for(const s of sug){const it=el('div','hx-item','<div><b>'+esc(s.name)+'</b><small>'+(s.score>=100?'Reconhecido pelo recomplauncher.json':'Reconhecido pelo nome do programa')+'</small></div>');btn(it,'É este','primary',()=>doAdopt(s.id));list.append(it)}
  else list.append(el('p','hx-note','Não reconheci qual port é. Escolha na lista abaixo ou adicione o projeto pelo GitHub primeiro.'));
  const other=el('select');for(const p of (pt.list||[]).filter(p=>!p.installed)){const o=el('option');o.value=p.id;o.textContent=p.name+' ('+(sysById(p.system)?.short||p.system)+')';other.append(o)}
  const row=el('div','hx-row');row.append(other);btn(row,'Importar como este','secondary',()=>doAdopt(other.value));
  setPortPanel('Qual port é este?',el('label','','Programa do port'),exeSel,list,el('label','','Ou escolha da lista'),row);
  $('#hxPortModal').classList.add('open');
 }
 function portAddTile(){const b=el('button','tile game add','<span class="gs">＋</span><span class="gn">Adicionar port do GitHub</span>');b.type='button';b.dataset.nav=1;b.dataset.kind='portadd';b.dataset.id='portadd';colorize(b,['#34343c','#19191e']);b.onclick=openPortAdd;return b}
 function renderPorts(box){
  if(!pt.list){box.append(shelf('Ports','carregando…',[portAddTile()]));loadPorts().then(()=>{if(tab==='ports'&&!$('.modal-backdrop.open'))renderMain()});return}
  const inst=pt.list.filter(p=>p.installed),avail=pt.list.filter(p=>!p.installed);
  const busy=avail.filter(p=>p.job&&(p.job.state==='running'||p.job.state==='queued'));
  checkPortUpdates();
  const nUp=inst.filter(p=>pt.updates[p.id]).length;
  const soon=avail.filter(p=>p.soon);
  if(portView==='radar')portView='catalog';   /* o Radar agora fica dentro do Catálogo */
  if(portView!=='catalog'&&portView!=='library'&&portView!=='soon')portView=inst.length?'library':'catalog';
  for(const p of pt.list)p.single=(p.sources||0)<2;
  renderPortBar(box,inst.length+busy.length,avail.length,soon.length);
  if(pt.catalogInfo?.error)box.append(el('p','hx-note port-cat-err',esc(pt.catalogInfo.error)));
  if(portView==='soon'){
   // Anunciados e ainda sem versão para baixar: os que o jogador marcou "Avise-me" vêm primeiro.
   const watched=soon.filter(p=>pt.watch.has(p.id)),rest=soon.filter(p=>!pt.watch.has(p.id)).sort((a,b)=>(b.stars||0)-(a.stars||0)||String(a.name).localeCompare(String(b.name)));
   if(watched.length)box.append(shelf('🔔 Você será avisado',watched.length+' port(s) · o mimic avisa quando sair',watched.map(p=>portTile(p))));
   if(rest.length)box.append(shelf('Em breve',rest.length+' port(s) anunciados · abra um e toque em Avise-me',rest.map(p=>portTile(p))));
   if(!soon.length)box.append(el('p','hx-note','Nenhum port anunciado no momento.'));
   return;
  }
  if(portView==='library'){
   if(busy.length)box.append(shelf('Instalando',busy.length+' port(s)',busy.map(portTile)));
   if(inst.length){const tiles=inst.sort((a,b)=>String(a.name).localeCompare(String(b.name))).map(portTile);if(nUp)tiles.unshift(updateAllTile(nUp));box.append(shelf('Ports instalados',inst.length+' port(s)'+(nUp?' · '+nUp+(nUp===1?' atualização disponível':' atualizações disponíveis'):''),tiles))}
   if(!inst.length&&!busy.length){const b=el('button','tile game add','<span class="gs">🔍</span><span class="gn">Explorar o catálogo</span>');b.type='button';b.dataset.nav=1;b.dataset.kind='portadd';b.dataset.id='pv-catalog';colorize(b,['#2f4a6e','#121c2b']);b.onclick=()=>setPortView('catalog');box.append(shelf('Nenhum port instalado','escolha um no catálogo',[b]))}
   return;
  }
  // Catálogo: só o que ainda não está instalado, com os filtros (como no RecompLauncher).
  const visible=avail.filter(p=>(!portFilters.ai||!p.ai)&&(!portFilters.archived||!p.archived)&&(!portFilters.soon||!p.soon)&&(!portFilters.radar||!p.radar)&&(!portFilters.single||!p.single));
  // 1ª parte: destaques do Radar (o que está acontecendo na cena, cruzando vários catálogos)
  const hl=radarShelves(visible);
  /* o título de cada seção vai DENTRO da 1ª prateleira dela: assim ele rola junto com os cards e nunca fica escondido */
  if(hl.length)hl.forEach(s=>box.append(s));
  // 2ª parte: tudo, por console
  const allHead=portSection('🎮 Todos os ports por console',visible.length.toLocaleString('pt-BR')+' ports para baixar');
  // Uma prateleira por console: clássicos primeiro, modernos depois.
  const ORDER=['n64','snes','nes','gb','gameboy','gbc','gba','genesis','s32x','sega32x','segacd','saturn','dc','dreamcast','ps1','ps2','psp','gc','gamecube','ds','nds','xbox','arcade','amiga','cdi','wii','3ds','x360','ps3','wiiu','ps4','ps5','switch','switch2','pc','pcport','other'];
  const keyOf=p=>p.origin||p.system;
  const bySys=new Map();for(const p of visible){const k=keyOf(p);if(!bySys.has(k))bySys.set(k,[]);bySys.get(k).push(p)}
  const rank=k=>{const i=ORDER.indexOf(k);return i<0?ORDER.length-1:i};
  const order=[...bySys.keys()].sort((a,b)=>rank(a)-rank(b)||bySys.get(b).length-bySys.get(a).length);
  /* Abre na hora: as 2 primeiras fileiras ganham os primeiros cards já; o resto (~1.500 cards) entra em segundo plano,
     em pedaços pequenos, sem travar a navegação. Um novo desenho da aba cancela o anterior. */
  const token=++portRenderToken,alive=()=>token===portRenderToken&&box.isConnected,jobs=[];
  const make=v=>{const rep=v.find(x=>x.id===pt.pick?.[portGroupKey(v[0])])||v[0];return portTile(rep,portVersions(rep).length)};
  order.forEach((k,i)=>{
   const l=bySys.get(k).sort((a,b)=>(b.builtIn?1:0)-(a.builtIn?1:0)||(b.downloads||0)-(a.downloads||0)||String(a.name).localeCompare(String(b.name)));
   // Um card por jogo (a versão recomendada); as outras versões aparecem no botão Versões.
   const groups=groupPorts(l),label=l[0]?.originName||sysById(l[0]?.system)?.name||k;
   const so=sysById(l[0]?.system),ttl=so&&so.logo?'<img class="sys-ttl" src="'+logoDataUri(so.logo)+'" alt="'+esc(label)+'" title="'+esc(label)+'" onerror="this.replaceWith(document.createTextNode(this.alt))">':esc(label);
   const sec=shelf(ttl,groups.length+(groups.length===1?' jogo':' jogos')+(l.length>groups.length?' · '+l.length+' versões':''),[]),row=sec.querySelector('.row');
   if(i===0)sec.prepend(allHead);
   const first=i<2?14:0;groups.slice(0,first).forEach(v=>row.append(make(v)));
   if(groups.length>first){row.classList.add('port-row-pending');jobs.push({row,groups,pos:first})}
   box.append(sec);
  });
  const pump=()=>{
   if(!alive())return;const t0=performance.now();
   while(jobs.length&&performance.now()-t0<10){
    const j=jobs[0],end=Math.min(j.groups.length,j.pos+20),fr=document.createDocumentFragment();
    for(;j.pos<end;j.pos++)fr.append(make(j.groups[j.pos]));
    j.row.append(fr);if(j.pos>=j.groups.length){j.row.classList.remove('port-row-pending');jobs.shift()}
   }
   if(jobs.length)portIdle(pump);
  };
  if(jobs.length)portIdle(pump);
 }
 /* Destaques do Radar dentro do Catálogo: prateleiras curtas (20 cards) com os sinais que os catálogos dão */
 function radarShelves(list){
  const ago=d=>d?Math.floor((Date.now()-Date.parse(d))/864e5):9999,top=l=>l.slice(0,20).map(p=>portTile(p)),out=[];
  const pick=(title,sub,l)=>{if(l.length)out.push(shelf(title,l.length+' · '+sub,top(l)))};
  pick('🔥 Em alta','mais estrelas ganhas na semana',list.filter(p=>p.trending||p.starsWeek>0).sort((a,b)=>(b.starsWeek||0)-(a.starsWeek||0)||(b.stars||0)-(a.stars||0)));
  pick('🆕 Versões novas','lançaram versão nos últimos 14 dias · os mais relevantes primeiro',list.filter(p=>!p.soon&&p.lastRelease&&ago(p.lastRelease)<=14).sort((a,b)=>((b.sources||0)-(a.sources||0))||((b.stars||0)-(a.stars||0))));
  pick('✨ Novos no Radar','apareceram nos catálogos esta semana',list.filter(p=>p.isNew).sort((a,b)=>(b.stars||0)-(a.stars||0)));
  pick('✔ Mais confirmados','citados por 4 ou mais catálogos',list.filter(p=>p.sources>=4&&!p.archived&&!p.soon).sort((a,b)=>(b.sources-a.sources)||(b.stars||0)-(a.stars||0)));
  pick('🧪 Promissores','experimentais com atividade nas últimas 3 semanas',list.filter(p=>p.consensus==='Experimental'&&!p.archived&&ago(p.updated)<=21).sort((a,b)=>(b.starsWeek||0)-(a.starsWeek||0)||(b.stars||0)-(a.stars||0)));
  return out;
 }
 /* Catálogo do Radar fora do ar: avisa UMA vez (notificação rápida); os detalhes ficam em Configurações › Recursos extras.
    Quando o catálogo volta, ele sai da lista, e uma nova queda avisa de novo. */
 function radarNotifyOnce(r){
  let seen=[];try{seen=JSON.parse(localStorage.getItem('arcade_radar_avisados')||'[]')}catch(_){}
  const days=d=>d?(Date.now()-Date.parse(d))/864e5:9999;
  const down=(r.sources||[]).filter(s=>s.items>0&&(s.state!=='ok'||days(s.lastOk)>3));
  const fresh=down.filter(s=>!seen.includes(s.id));
  const keep=seen.filter(id=>down.some(s=>s.id===id)).concat(fresh.map(s=>s.id));
  try{localStorage.setItem('arcade_radar_avisados',JSON.stringify(keep))}catch(_){}
  if(fresh.length)setTimeout(()=>toast((fresh.length===1?'O catálogo '+(fresh[0].name||fresh[0].id)+' está fora do ar':fresh.length+' catálogos estão fora do ar')+'. O mimic continua com o último dado bom. Detalhes em Configurações › Recursos extras.'),2500);
 }
 function portSection(title,sub){const h=el('div','port-section');h.innerHTML='<h2>'+esc(title)+'</h2><span>'+esc(sub)+'</span>';return h}
 let portRenderToken=0;
 const portIdle=fn=>window.requestIdleCallback?requestIdleCallback(fn,{timeout:100}):setTimeout(fn,16);
 function portHero(d){
  if(d.kind==='portadd'&&(d.id==='pv-catalog'||d.id==='pv-library')){const lib=d.id==='pv-library',list=pt.list||[],n=lib?list.filter(p=>p.installed).length:list.filter(p=>!p.installed).length;
   return lib?{title:'Ports instalados',meta:'Central de Ports',desc:'Os ports que já estão no seu PC: jogar, atualizar, mods e configurações.',chips:'<b class="hot">'+n+' instalado(s)</b>',cta:portView==='library'?'Abrir':'Ver instalados',ghost:'✓'}
     :{title:'Catálogo de ports',meta:'Central de Ports',desc:'Cada port vem direto do GitHub do desenvolvedor. Você usa sua própria cópia do jogo.',chips:'<b>'+n.toLocaleString('pt-BR')+' para baixar</b>',cta:portView==='catalog'?'Abrir':'Ver catálogo',ghost:'🔍'}}
  if(d.kind==='portadd'&&String(d.id).startsWith('pf-')){const f=PORT_FILTERS.find(x=>'pf-'+x[0]===d.id)||['','Filtro',''],hidden=!!portFilters[f[0]],n=(pt.list||[]).filter(p=>!p.installed&&p[f[0]]).length;
   return{title:f[1],meta:'Filtro da Central de Ports',desc:f[2],chips:'<b class="'+(hidden?'warn':'hot')+'">'+(hidden?'Escondidos':'Mostrando')+'</b><b>'+n+' ports</b>',cta:hidden?'Mostrar':'Esconder',ghost:hidden?'✕':'✓'}}
  if(d.kind==='portadd'&&d.id==='portadopt')return{title:'Importar port que já tenho',meta:'Central de Ports',desc:'Escolha a pasta de um port que você já baixou. O mimic passa a abrir, atualizar e contar o tempo de jogo dele.',chips:'<b>Pasta local</b>',cta:'Importar',ghost:'📂'};
  if(d.kind==='portadd'&&d.id==='portupdate')return{title:'Atualizar todos os ports',meta:'Central de Ports',desc:'Baixa a versão mais nova de cada port instalado que tem atualização.',chips:'',cta:'Atualizar',ghost:'⟳'};
  if(d.kind==='portadd')return{title:'Adicionar port do GitHub',meta:'Central de Ports',desc:'Cole o endereço do projeto (dono/projeto). O mimic instala a versão para Windows publicada pelo próprio desenvolvedor.',chips:'<b>GitHub</b>',cta:'Adicionar',ghost:'+'};
  const p=portById(d.id)||{},st=portStatus(p),s=sysById(p.system),stats=hx.stats[portLibId(p.id)],nv=p.id?portVersions(p).length:0;
  const running=p.job&&(p.job.state==='running'||p.job.state==='queued'),a=p.id?portMainAction(p,running):{label:'Abrir'};
  const author=p.author||String(p.repo||'').split('/')[0]||'';
  /* Estilo Steam/PS5: selos de plataforma, logo do jogo, "Baseado em … · De …", botão de ação e botão de versões */
  return{title:p.name||'Port',
   logo:p.id?'http://127.0.0.1:47831/cover/port?id='+encodeURIComponent(p.id)+'&kind=logo':'',
   /* selos enxutos: o console e só o que muda a decisão (verificado, avisos, em alta); "PC · Windows" e fontes ficam na ficha do jogo */
   metaHtml:'<span class="hx-tags">'+(s?'<b class="solid">'+esc(s.short||s.name)+'</b>':'')+(p.devVerified?'<b>✔ Verificado</b>':'')+(p.ai?'<b class="warn">Feito com IA</b>':'')+(p.archived?'<b class="warn">Arquivado</b>':'')+(p.trending&&!p.ai?'<b class="hot">🔥 Em alta</b>':'')+'</span>',
   descHtml:(p.game?'Baseado em <b>'+esc(p.game)+'</b>':'')+(author?(p.game?' · ':'')+'De <b>'+esc(author)+'</b>':''),
   sub:p.blurb||p.needs||'',ghost:s?.short||'',colors:s?.colors,
   /* só 3 selos no painel (o que ajuda a decidir); o resto fica na ficha do jogo */
   chips:'<b class="'+st.cls+'">'+esc(st.txt)+'</b>'+(p.installed
     ?[stats?'<b>⏱ '+esc(fmtTime(stats.seconds))+' jogados</b>':'',p.updated&&dateBR(p.updated)?'<b>Versão de '+dateBR(p.updated)+'</b>':'',p.consensus?'<b>Estágio: '+esc(p.consensus)+'</b>':'']
     :[p.consensus?'<b>Estágio: '+esc(p.consensus)+'</b>':'',p.downloads?'<b>⬇ '+Number(p.downloads).toLocaleString('pt-BR')+' downloads</b>':p.stars?'<b>★ '+Number(p.stars).toLocaleString('pt-BR')+' no GitHub</b>':'',p.updated&&dateBR(p.updated)?'<b>Versão de '+dateBR(p.updated)+'</b>':'']).filter(Boolean).slice(0,1).join(''),
   cta:a.label.trim(),ctaCls:a.cls==='play'?'play':a.cls==='busy'?'busy':'install',cta2:nv>1?'⧉ Versões ('+nv+')':'Mais opções',
   installed:!!p.installed,libId:p.id?portLibId(p.id):'',nv,
   media:p.id?{kind:'art',url:portHeroUrl(p.id),system:s?.id}:s?{kind:'system',id:s.id}:null};
 }
 // Acompanha a partida: quando o port fecha com erro, mostra a tela de erro com o log.
 function watchPortSession(portId,gameId){
  const t0=Date.now();let seenRunning=false;
  const tick=async()=>{
   try{
    const c=await bridgeRequest('/ports/crash',{id:portId});
    if(c.message){showPortCrash(portId,c);return}
    const pl=await bridgeRequest('/playtime/list',{});const running=(pl.running||[]).includes(gameId);
    if(running)seenRunning=true;
    if(!running&&(seenRunning||Date.now()-t0>60e3)){setTimeout(async()=>{const c2=await bridgeRequest('/ports/crash',{id:portId}).catch(()=>({}));if(c2.message)showPortCrash(portId,c2)},1500);return}
   }catch{}
   if(Date.now()-t0<6*3600e3)setTimeout(tick,4000);
  };
  setTimeout(tick,3000);
 }
 async function showPortCrash(portId,c){
  await openPort(portId);
  const p=portById(portId);if(!p)return;
  const wrap=el('div','hx-crash');
  wrap.append(el('p','hx-warnline','<b>'+esc(c.message)+'</b>'));
  /* diagnóstico: o que o código de erro quer dizer, DLLs que faltam e a correção (de fonte oficial) */
  const dr=c.doctor;
  if(dr&&(dr.causes||[]).length){
   const box=el('div','hx-doctor');box.append(el('p','hx-note','<b>Provável causa</b>'));
   const ul=el('ul');for(const t of dr.causes)ul.append(el('li','',esc(t)));box.append(ul);
   for(const f of dr.fixes||[]){if(f.id==='vcredist'){const b=btn(box,f.label,'primary',async()=>{b.disabled=true;b.textContent='Baixando da Microsoft…';try{await bridgeRequest('/system/vcredist',{});b.textContent='Instalador aberto: confirme e depois jogue de novo'}catch(e){toast(e.message);b.disabled=false;b.textContent=f.label}})}}
   wrap.append(box)}
  if(c.log){const pre=el('pre','hx-notes');pre.textContent=c.log;wrap.append(el('p','hx-note','Últimas linhas do log do port:'),pre)}
  else wrap.append(el('p','hx-note','O port não deixou um arquivo de log nesta partida.'));
  const row=el('div','hx-row');
  if(c.logFile)btn(row,'Abrir o arquivo de log','secondary',()=>bridgeRequest('/ports/crash-log',{id:portId}).catch(e=>toast(e.message)));
  btn(row,'Jogar de novo','primary',async()=>{await bridgeRequest('/ports/crash-clear',{id:portId});const g=gameById.get(portLibId(portId));if(g)launchPort(g,portId)});
  if(p.setup!=='self')btn(row,'Trocar arquivo do jogo…','secondary',()=>showPortSetup(p));
  btn(row,'Fechar aviso','secondary',async()=>{await bridgeRequest('/ports/crash-clear',{id:portId});$('#hxPortPanel').replaceChildren();loadPorts(true).then(renderPortPage)});
  wrap.append(row);
  setPortPanel('O jogo fechou com erro',wrap);
  $('#hxPortPanel').scrollIntoView({block:'nearest'});
 }
 /* JOGAR num port: o mimic confere antes se ele está pronto.
    - falta o arquivo: abre a configuração do mimic (escolher arquivo → conferido → colocado onde o port espera);
    - o port pede o arquivo no menu dele na 1ª vez: o mimic explica antes e deixa marcar "Já configurei". */
 async function launchPort(game,portId,firstRunOk){
  try{await bridgeRequest('/ports/launch',{id:portId,gameId:game.id,title:game.title,firstRunOk:!!firstRunOk});toast('Abrindo '+game.title+'.');watchPortSession(portId,game.id)}
  catch(e){
   const msg=String(e.message||'');
   if(/^SETUP:/.test(msg)){openPort(portId);setTimeout(()=>{const p=portById(portId);if(p)showPortSetup(p)},350);toast('Antes de jogar, escolha o arquivo do jogo. O mimic coloca no lugar certo.');return}
   if(/^FIRSTRUN:/.test(msg)){portFirstRun(game,portId,msg.replace(/^FIRSTRUN:\s*/,''));return}
   toast(msg);if(/configurar|instalad/i.test(msg))openPort(portId)}
 }
 function portFirstRun(game,portId,what){
  let m=$('#hxFirstRun');
  if(!m){m=el('div','modal-backdrop');m.id='hxFirstRun';m.innerHTML='<div class="modal hx-firstrun" role="dialog" aria-modal="true"><h2>Primeira vez deste port</h2><p class="fr-what"></p><p class="hx-note">Depois de configurado, o mimic abre o jogo direto, sem essa etapa.</p><div class="modal-actions"><button type="button" class="secondary" data-fr="cancel">Cancelar</button><button type="button" class="secondary" data-fr="done">Já configurei</button><button type="button" class="primary" data-fr="open">Abrir e configurar</button></div></div>';document.body.append(m);m.addEventListener('click',e=>{if(e.target===m)m.classList.remove('open')})}
  m.querySelector('.fr-what').textContent=what.replace(/^na primeira vez o próprio jogo pede:\s*/i,'Na primeira vez, o próprio '+(portById(portId)?.name||'port')+' abre a tela dele pedindo: ');
  m.querySelectorAll('[data-fr]').forEach(b=>b.onclick=async()=>{const a=b.dataset.fr;m.classList.remove('open');
   if(a==='open')launchPort(game,portId,true);
   else if(a==='done'){try{const r=await bridgeRequest('/ports/mark-ready',{id:portId,ready:true});pt.list=r.ports||pt.list}catch{}launchPort(game,portId,true)}});
  m.classList.add('open');setTimeout(()=>m.querySelector('[data-fr="open"]').focus(),40);
 }

 function buildPortModal(){
  if($('#hxPortModal'))return;
  const m=el('div','modal-backdrop');m.id='hxPortModal';
  /* Página completa do jogo: cabeçalho com as ações, e embaixo duas colunas —
     à esquerda imagens/vídeos, sobre, como configurar, versões e "mais como este"; à direita "antes de jogar" e a ficha. */
  m.classList.add('gp-backdrop');
  m.innerHTML='<div class="modal hx-port gp" role="dialog" aria-modal="true" aria-labelledby="hxPortName">'+
   '<button class="gp-back" type="button" id="hxPortClose"><svg class="hi" viewBox="0 0 24 24" aria-hidden="true"><path d="M14.5 5.5 8 12l6.5 6.5"/></svg>Voltar</button>'+
   '<header class="gp-hero" id="hxPortHero"><img id="hxPortHeroImg" alt=""><div class="gp-shade"></div>'+

    '<div class="hero gp-shared-hero" id="hxPortSharedHero"></div><div class="gp-prog gp-hero-progress"><progress id="hxPortProgress" max="100" value="0" hidden></progress><p class="hx-note" id="hxPortStatus" role="status" aria-live="polite"></p></div></header>'+
   '<h2 id="hxPortName" class="hx-sr-only"></h2><p id="hxPortMeta" hidden></p>'+
   '<div class="gp-body"><div class="gp-main"><section class="gp-card gp-tools"><h3>Opções do port</h3><div class="hx-row" id="hxPortActions"></div></section><div id="hxPortDownloads" class="download-picker-host" hidden></div><div id="hxPortPanel"></div><div id="hxPortMedia"></div><div id="hxPortAbout"></div><div id="hxPortRelated"></div><div id="hxPortMore"></div></div>'+
   '<aside class="gp-side"><section class="gp-card"><h3>Antes de jogar</h3><p id="hxPortNeeds"></p><ul class="gp-check" id="hxPortCheck"></ul></section>'+
   '<section class="gp-card"><h3>Ficha</h3><img id="hxPortCover" class="gp-cover gp-facts-cover" alt=""><div class="hx-row gp-chips" id="hxPortChips"></div><dl class="gp-facts" id="hxPortFacts"></dl></section></aside></div></div>';
  document.body.append(m);
  const a=el('div','modal-backdrop');a.id='hxPortAdd';
  a.innerHTML='<div class="modal" role="dialog" aria-modal="true"><h2>Adicionar port do GitHub</h2><p>Use só projetos que publicam o programa e pedem o seu próprio arquivo do jogo. O mimic nunca baixa arquivos de jogo.</p><label for="hxPortRepo">Repositório (dono/projeto ou endereço do GitHub)</label><input id="hxPortRepo" maxlength="200" autocomplete="off" placeholder="Ex.: HarbourMasters/Shipwright"><label for="hxPortRepoName">Nome (opcional)</label><input id="hxPortRepoName" maxlength="80" autocomplete="off"><label for="hxPortRepoSys">Sistema do jogo original</label><select id="hxPortRepoSys"></select><p class="hx-note" id="hxPortAddStatus" role="status"></p><div class="modal-actions"><button class="secondary" type="button" id="hxPortAddCancel">Cancelar</button><button class="primary" type="button" id="hxPortAddGo">Adicionar</button></div></div>';
  document.body.append(a);
  $('#hxPortClose').onclick=closePort;m.addEventListener('click',e=>{if(e.target===m)closePort()});
  // clicar na barra lateral (Sistemas, Biblioteca…) com a página do jogo aberta: fecha a página e deixa a navegação seguir
  document.addEventListener('click',e=>{if(!m.classList.contains('open')||e.target.closest('#hxPortModal,.modal-backdrop'))return;
   m.classList.remove('open');pt.openId=null;clearInterval(pt.timer);pt.timer=0},true);
  $('#hxPortAddCancel').onclick=()=>a.classList.remove('open');
  $('#hxPortAddGo').onclick=async()=>{const st=$('#hxPortAddStatus');st.textContent='Consultando o GitHub…';try{const r=await bridgeRequest('/ports/add-repo',{repo:$('#hxPortRepo').value,name:$('#hxPortRepoName').value,system:$('#hxPortRepoSys').value});pt.list=r.ports;a.classList.remove('open');toast('Port adicionado à Central.');renderMain()}catch(e){st.textContent=e.message}};
 }
 function resetPortDownloads(){
  const pane=$('#hxPortDownloads');
  if(pane){pane.hidden=true;pane.replaceChildren()}
 }
 window.addEventListener('arcade-download-source-change',()=>{
  resetPortDownloads();
  if(pt.openId&&$('#hxPortModal')?.classList.contains('open'))renderPortPage();
 });
 function openPortAdd(){buildPortModal();$('#hxPortRepoSys').innerHTML=systems.map(s=>'<option value="'+s.id+'">'+esc(s.name)+'</option>').join('');$('#hxPortAddStatus').textContent='';$('#hxPortAdd').classList.add('open');setTimeout(()=>$('#hxPortRepo').focus(),30)}
 function closePort(){$('#hxPortModal').classList.remove('open');pt.openId=null;clearInterval(pt.timer);pt.timer=0;if(tab==='ports')renderMain(null,true);else backToTop()}
 // README do GitHub em texto simples e seguro: tudo é escapado; só títulos, listas, negrito e código viram formato.
 function mdLite(md){
  const lines=String(md||'').replace(/\r/g,'').replace(/<!--[\s\S]*?-->/g,'').replace(/<[^>]+>/g,'').split('\n');
  const out=[];let code=false;
  for(let raw of lines){
   if(/^\s*```/.test(raw)){code=!code;continue}
   if(code){out.push('<code class="hx-md-code">'+esc(raw)+'</code>');continue}
   let l=raw.replace(/!\[[^\]]*\]\([^)]*\)/g,'').replace(/\[([^\]]*)\]\([^)]*\)/g,'$1');
   if(!l.trim()){if(out.length&&out[out.length-1]!=='<br>')out.push('<br>');continue}
   let h=l.match(/^\s*(#{1,6})\s+(.*)$/);
   let t=esc(h?h[2]:l.replace(/^\s*[-*+]\s+/,'• ').replace(/^\s*>\s?/,'')).replace(/\*\*([^*]+)\*\*/g,'<b>$1</b>').replace(/`([^`]+)`/g,'<code>$1</code>');
   out.push(h?'<h4>'+t+'</h4>':'<p>'+t+'</p>');
  }
  return out.join('');
 }
 // Outras versões do mesmo jogo (outros ports e a ROM no emulador) e o aviso do RetroAchievements.
 const gameKey=t=>String(t||'').normalize('NFD').replace(/[̀-ͯ]/g,'').toLowerCase().replace(/\(.*?\)|\[.*?\]/g,'').replace(/,\s*the\b/g,'').replace(/^\s*the\s+/,'').replace(/[^a-z0-9]/g,'');
 async function renderPortRelated(p){
  const box=$('#hxPortRelated');box.replaceChildren();if(!p.game)return;
  const k=gameKey(p.game);
  const roms=customGames.filter(g=>!g.portId&&g.system===p.system&&(gameKey(g.title).includes(k)||k.includes(gameKey(g.title))&&gameKey(g.title).length>4));
  if(portVersions(p).length<2&&!roms.length&&!RA_SYSTEMS.has(p.system))return;
  const vb=versionButtons(p,o=>{if(o.id!==p.id)openPort(o.id)});
  if(vb.length>1){const list=el('div','hx-vers');vb.forEach(b=>list.append(b));box.append(el('h3','hx-rel-title','⧉ '+vb.length+' versões de '+esc(p.game)),list)}
  const row=el('div','hx-row');
  for(const g of roms.slice(0,3))btn(row,'🎮 '+g.title+' no emulador','secondary',()=>{closePort();launchGame(g,null)});
  const ra=el('p','hx-note');
  if(roms.length)box.append(el('h3','hx-rel-title','Também na sua biblioteca'));
  box.append(row,ra);
  if(!RA_SYSTEMS.has(p.system))return;
  if(!hx.settings?.raKeySet){ra.textContent='🏆 Ports não têm conquistas do RetroAchievements. Jogando a ROM no emulador (RetroArch) elas valem — configure seu usuário em ⚙ > Recursos extras para ver quantas há.';return}
  ra.textContent='🏆 Consultando o RetroAchievements…';
  try{const r=await bridgeRequest('/ra/progress',{system:p.system,title:p.game});if(pt.openId!==p.id)return;
   ra.textContent=r.found?'🏆 '+r.total+' conquistas no RetroAchievements jogando a ROM no emulador (você tem '+r.earned+'). Ports não contam conquistas.':'🏆 Este jogo não tem conquistas no RetroAchievements.'}
  catch(e){ra.textContent='🏆 '+e.message}
 }
 async function loadPortAbout(p){
  const box=$('#hxPortAbout');box.replaceChildren(el('p','hx-note','Carregando informações do projeto…'));
  try{
   const i=await Promise.race([bridgeRequest('/ports/info',{id:p.id}),new Promise((_,no)=>setTimeout(()=>no(new Error('O GitHub está demorando para responder. Feche e abra a página de novo daqui a pouco.')),25000))]);if(pt.openId!==p.id)return;
   box.replaceChildren();
   // ficha (coluna da direita)
   const f=pt.facts||(pt.facts={});
   if(i.stars)f['Estrelas no GitHub']=Number(i.stars).toLocaleString('pt-BR');if(i.license&&i.license!=='NOASSERTION')f['Licença']=i.license;
   if(i.updated)f['Atualizado em']=new Date(i.updated).toLocaleDateString('pt-BR');if(i.released){const d=new Date(i.released);f['Primeira versão']=isNaN(d)?String(i.released):d.toLocaleDateString('pt-BR')}
   if(i.genre)f['Gênero']=i.genre.charAt(0).toUpperCase()+i.genre.slice(1);if(i.players)f['Jogadores ativos']=Number(i.players).toLocaleString('pt-BR');if(i.size&&!(pt.release[p.id]?.size>0))f['Tamanho']=i.size;
   if(i.archived)f['Situação']='Arquivado (sem novas versões)';
   renderPortFacts(p);
   // mídia: vídeos primeiro, depois imagens do README
   renderPortMedia(i.videos||[],i.images||[]);
   const card=(title,cls)=>{const s=el('section','gp-sec'+(cls?' '+cls:''));if(title)s.append(el('h3','',title));box.append(s);return s};
   const about=card('Sobre');
   if(i.blurb)about.append(el('p','gp-lead',esc(i.blurb)));
   const d1=i.catalogDescription||'',d2=i.description||'';
   if(d1)about.append(el('p','',esc(d1)));if(d2&&d2!==d1&&d2!==i.blurb)about.append(el('p','hx-note',esc(d2)));
   const tags=[...new Set([...(i.catalogTags||[]),...(i.topics||[]).slice(0,6)])].slice(0,12);
   if(tags.length){const t=el('div','hx-row gp-tags');tags.forEach(x=>t.append(el('span','gp-tag',esc(x))));about.append(t)}
   if(!about.children.length||about.children.length===1&&!i.blurb&&!d1&&!d2)about.append(el('p','hx-note','O projeto não tem descrição.'));
   // descrições vêm em inglês dos catálogos e do GitHub: um toque abre a tradução no navegador
   const txt=[i.blurb,d1,d2&&d2!==d1?d2:''].filter(Boolean).join('\n\n');
   const lg=window.HubLang?HubLang.current().slice(0,2):'pt';
   if(lg!=='en'&&txt&&/\b(the|and|with|game|for|to)\b/i.test(txt)){const tr=el('div','hx-row');btn(tr,window.HubLang?HubLang.t('s.tr'):'Traduzir','secondary',()=>bridgeRequest('/open-url',{url:'https://translate.google.com/?sl=auto&tl='+lg+'&op=translate&text='+encodeURIComponent(txt.slice(0,4500))}).catch(e=>toast(e.message)));about.append(tr)}
   if(i.aiNote){const s=card('','gp-warn');s.append(el('p','',HubIcon('warn')+' <b>'+esc(i.aiNote)+'.</b> Programas de autores não verificados podem ter problemas; o mimic confere o SHA-256 que o GitHub publica, mas não o conteúdo do programa.'))}
   if(i.setupSteps){const s=card('Como configurar');const pz=el('p','hx-md');pz.style.whiteSpace='pre-wrap';pz.textContent=i.setupSteps;s.append(pz)}
   if(i.about&&typeof i.about==='string'&&!/^System\./.test(i.about)){const s=card('Do desenvolvedor');const pz=el('p','hx-md');pz.style.whiteSpace='pre-wrap';pz.textContent=i.about;s.append(pz)}
   if(i.readme){const s=card('','gp-readme');const h=el('button','gp-fold','<b>README</b><span>do GitHub do projeto</span><svg class="hi" viewBox="0 0 24 24" aria-hidden="true"><path d="M9.5 5.5 16 12l-6.5 6.5"/></svg>');h.type='button';
    const r=el('div','hx-md');r.hidden=true;h.onclick=()=>{if(!r.innerHTML)r.innerHTML=mdLite(i.readme);r.hidden=!r.hidden;h.classList.toggle('open',!r.hidden)};s.append(h,r)}
   if(i.error)card('').append(el('p','hx-note',esc(i.error)));
  }catch(e){box.replaceChildren(el('p','hx-note',esc(e.message)))}
 }
 /* Imagens e vídeos com um palco grande e miniaturas (como na Hydra), sem tocar nada sozinho. */
 function renderPortMedia(videos,images){
  const box=$('#hxPortMedia');box.replaceChildren();
  const items=[];
  for(const v of videos){if(v.startsWith('yt:'))items.push({t:'yt',id:v.slice(3),thumb:'https://i.ytimg.com/vi/'+v.slice(3)+'/hqdefault.jpg'});else items.push({t:'video',src:v})}
  for(const s of images)items.push({t:'img',src:s});
  if(!items.length)return;
  const stage=el('div','gp-stage'),thumbs=el('div','gp-thumbs');let cur=0;
  const show=n=>{cur=(n+items.length)%items.length;const it=items[cur];stage.replaceChildren();
   if(it.t==='img'){const im=el('img');im.src=it.src;im.alt='';im.decoding='async';im.onerror=()=>{const x=thumbs.children[cur];if(x)x.remove();items.splice(cur,1);if(items.length)show(cur);else box.replaceChildren()};stage.append(im)}
   else if(it.t==='video'){const v=el('video');v.src=it.src;v.controls=true;v.preload='metadata';v.playsInline=true;stage.append(v)}
   else{const b=el('button','gp-yt','<img src="'+it.thumb+'" alt=""><span class="gp-play"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5.5v13l10.5-6.5z" fill="currentColor"/></svg></span><small>Abrir no YouTube</small>');b.type='button';b.onclick=()=>bridgeRequest('/open-url',{url:'https://www.youtube.com/watch?v='+it.id}).catch(e=>toast(e.message));stage.append(b)}
   if(items.length>1){const pv=el('button','gp-nav prev','<svg class="hi" viewBox="0 0 24 24"><path d="M14.5 5.5 8 12l6.5 6.5"/></svg>'),nx=el('button','gp-nav next','<svg class="hi" viewBox="0 0 24 24"><path d="M9.5 5.5 16 12l-6.5 6.5"/></svg>');pv.type=nx.type='button';pv.setAttribute('aria-label','Anterior');nx.setAttribute('aria-label','Próxima');pv.onclick=()=>show(cur-1);nx.onclick=()=>show(cur+1);stage.append(pv,nx)}
   [...thumbs.children].forEach((t,i)=>t.classList.toggle('cur',i===cur));
   /* só a fileira de miniaturas anda (na horizontal); a página continua onde o jogador está */
   const ct=thumbs.children[cur];if(ct){const r=ct.getBoundingClientRect(),p=thumbs.getBoundingClientRect();if(r.left<p.left)thumbs.scrollLeft-=p.left-r.left+8;else if(r.right>p.right)thumbs.scrollLeft+=r.right-p.right+8}
  };
  items.forEach((it,i)=>{const b=el('button','gp-th'+(it.t!=='img'?' vid':''));b.type='button';
   if(it.t==='video')b.innerHTML='<span class="gp-play sm"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5.5v13l10.5-6.5z" fill="currentColor"/></svg></span>';
   else{const im=el('img');im.loading='lazy';im.alt='';im.src=it.t==='yt'?it.thumb:it.src;im.onerror=()=>b.remove();b.append(im);if(it.t==='yt')b.insertAdjacentHTML('beforeend','<span class="gp-play sm"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5.5v13l10.5-6.5z" fill="currentColor"/></svg></span>')}
   b.onclick=()=>show(items.indexOf(it));thumbs.append(b)});
  box.append(el('h3','gp-h','Imagens'+(videos.length?' e vídeos':'')),stage,thumbs);show(0);
 }
 /* Ficha (coluna da direita): só o que existe, sem linhas vazias. */
 function renderPortFacts(p){
  const dl=$('#hxPortFacts');if(!dl)return;const rel=pt.release[p.id],f=Object.assign({},pt.facts||{}),s=sysById(p.system);
  const o={};
  if(rel&&rel.tag)o['Última versão']=rel.tag+(rel.size&&rel.size!=='0'?' · '+Math.round(Number(rel.size)/1048576)+' MB':'');
  if(p.installed&&p.tag)o['Instalada']=p.tag;
  if(p.downloads)o['Downloads']=Number(p.downloads).toLocaleString('pt-BR');
  if(s||p.originName)o['Jogo original']=(p.game?p.game+' · ':'')+(s?s.name:p.originName);
  o['Autor']=p.author||String(p.repo||'').split('/')[0];
  o['Repositório']=p.repo;
  if(p.sources)o['Catálogos que listam']=String(p.sources);
  if(p.consensus)o['Estágio (segundo os catálogos)']=p.consensus;
  Object.assign(o,f);o['Funciona em']='Windows';
  dl.innerHTML=Object.entries(o).filter(([,v])=>v).map(([k,v])=>'<div><dt>'+esc(k)+'</dt><dd>'+esc(v)+'</dd></div>').join('');
  // checklist "antes de jogar": o que falta, em ordem
  const ok=(c,t,sub)=>'<li class="'+(c===true?'ok':c===false?'todo':'na')+'"><span class="gp-ck"></span><div><b>'+t+'</b>'+(sub?'<small>'+sub+'</small>':'')+'</div></li>';
  const ck=$('#hxPortCheck');if(!ck)return;
  ck.innerHTML=ok(!!p.installed,'Programa instalado',p.installed?'Versão '+esc(p.tag||'')+(p.verified?' · Download conferido':''):'O mimic baixa só o programa do GitHub, nunca o jogo')+
   (p.setup==='self'?ok(null,'Arquivo do jogo','O próprio port pede o arquivo na primeira vez'):ok(p.installed?!!p.ready:null,'Sua cópia do jogo',p.ready?(p.copyVerified?'Cópia verificada: '+esc(p.copyVerified):'Configurada'):'Você escolhe o arquivo e o mimic coloca no lugar certo'))+
   ok(p.installed?true:null,'Backup dos saves','Feito sozinho antes de atualizar ou desinstalar')+
   ok(p.devVerified?true:null,'Autor verificado',p.devVerified?'Desenvolvedor confirmado':'Ainda não confirmado pelos catálogos');
 }
 /* Mais como este: mesmo console primeiro, depois o mesmo gênero; os mais baixados. */
 function renderPortMore(p){
  const box=$('#hxPortMore');box.replaceChildren();
  const seen=new Set([gameKey(p.game||p.name)]);
  const pool=(pt.list||[]).filter(o=>o.id!==p.id&&!o.soon&&(o.system===p.system||(p.genre&&o.genre===p.genre))).sort((a,b)=>(b.system===p.system)-(a.system===p.system)||(b.downloads||0)-(a.downloads||0));
  const pick=[];for(const o of pool){const k=gameKey(o.game||o.name);if(seen.has(k))continue;seen.add(k);pick.push(o);if(pick.length>=12)break}
  if(!pick.length)return;
  const row=el('div','gp-more');
  for(const o of pick){const b=el('button','gp-mc');b.type='button';const s=sysById(o.system);
   b.innerHTML='<span class="gp-mc-art"><img loading="lazy" alt="" src="http://127.0.0.1:47831/cover/port?id='+encodeURIComponent(o.id)+'" onerror="this.remove()">'+(o.installed?'<i class="bd inst">Instalado</i>':'')+'</span><b>'+esc(o.name)+'</b><small>'+esc(o.game||s?.name||'')+'</small>';
   b.onclick=()=>openPort(o.id);row.append(b)}
  const sec=el('section','gp-sec');const h=el('div','gp-more-h');h.append(el('h3','','Mais como este'));
  const pv=el('button','row-btn','<svg class="hi" viewBox="0 0 24 24"><path d="M14.5 5.5 8 12l6.5 6.5"/></svg>'),nx=el('button','row-btn','<svg class="hi" viewBox="0 0 24 24"><path d="M9.5 5.5 16 12l-6.5 6.5"/></svg>');pv.type=nx.type='button';
  pv.onclick=()=>row.scrollBy({left:-row.clientWidth*0.9,behavior:'smooth'});nx.onclick=()=>row.scrollBy({left:row.clientWidth*0.9,behavior:'smooth'});
  h.append(el('span','gp-sp'),pv,nx);sec.append(h,row);box.append(sec);
 }
 async function openPort(id){
  buildPortModal();pt.openId=id;pt.facts={};
  window.HubRetro?.prefetchPortDownloads(portById(id));
  // limpa tudo do jogo anterior antes de qualquer coisa (nada dele pode sobrar na tela)
  resetPortDownloads();
  ['#hxPortPanel','#hxPortAbout','#hxPortMedia','#hxPortMore','#hxPortRelated','#hxPortActions','#hxPortSharedHero','#hxPortChips','#hxPortFacts','#hxPortCheck'].forEach(s=>$(s).replaceChildren());
  ['#hxPortName','#hxPortMeta','#hxPortNeeds','#hxPortStatus'].forEach(s=>$(s).textContent='');
  ['#hxPortHeroImg','#hxPortCover'].forEach(s=>{const im=$(s);im.onload=im.onerror=null;im.removeAttribute('src')});$('#hxPortProgress').hidden=true;
  const pm=$('#hxPortModal');pm.classList.add('open');const sc=pm.querySelector('.gp');if(sc)sc.scrollTop=0;pageTop(pm);
  const hero=$('#hxPortHeroImg'),heroBox=$('#hxPortHero'),cov=$('#hxPortCover');heroBox.classList.add('noart');hero.hidden=true;
  cov.hidden=true;cov.onload=()=>{cov.hidden=false};cov.onerror=()=>{cov.hidden=true};cov.src='http://127.0.0.1:47831/cover/port?id='+encodeURIComponent(id);
  hero.onload=()=>{hero.hidden=false;heroBox.classList.remove('noart')};hero.onerror=()=>{hero.hidden=true;heroBox.classList.add('noart')};hero.src='http://127.0.0.1:47831/cover/port?id='+encodeURIComponent(id)+'&kind=hero';
  await loadPorts(true);renderPortPage();pageTop(pm);
  const p=portById(id);if(!p)return;
  loadPortAbout(p);renderPortRelated(p);renderPortMore(p);
  bridgeRequest('/ports/release',{id}).then(r=>{pt.release[id]=r;if(p.installed&&r.tag&&r.tag!==p.tag)pt.updates[id]=r.tag;else delete pt.updates[id];if(pt.openId===id)renderPortPage()}).catch(e=>{if(pt.openId===id)$('#hxPortStatus').textContent=e.message});
 }
 /* Página do port aberta: redesenha a página a cada segundo. O acompanhamento geral (cards em qualquer aba e o aviso
    no fim) fica com o watchQueue, que continua depois que o jogador sai da página. */
 function watchJob(){watchQueue();clearInterval(pt.timer);pt.timer=setInterval(async()=>{const p=portById(pt.openId);if(!p){clearInterval(pt.timer);pt.timer=0;return}renderPortPage();if(!isBusy(p)){clearInterval(pt.timer);pt.timer=0}},1000)}
 function portPageStatus(p,release,running){
  const job=p.job;
  if(running)return job.message||'';
  if(job?.state==='failed'&&job.message&&!/^cancelado(?:\.|\s|$)/i.test(job.message.trim()))
   return 'Falhou: '+job.message;
  return p.lastExit||(release&&!release.asset?'A última versão não tem arquivo para Windows.':'');
 }
 function renderPortPage(){
  const p=portById(pt.openId);if(!p)return;
  const s=sysById(p.system),rel=pt.release[p.id],st=portStatus(p),running=p.job&&(p.job.state==='running'||p.job.state==='queued');
  $('#hxPortName').textContent=p.name;
  const action=portMainAction(p,running);
  heroFor({dataset:{kind:'port',id:p.id}},false,true,{
   node:$('#hxPortSharedHero'),disabled:action.disabled,
   primary:()=>!running&&p.installed&&pt.updates[p.id]?installPort(p.id,false):action.run?.(),
   menu:trigger=>openVersionMenu(p.id,trigger,true),
   opts:()=>showPortSettings(p)
  });
  renderPortFacts(p);
  $('#hxPortNeeds').innerHTML='<b>Você precisa de:</b> '+esc(p.needs)+(p.setup==='self'?' <span class="hx-note">(o port pede o arquivo dentro dele mesmo)</span>':'');
  $('#hxPortChips').innerHTML='<b class="hx-chip '+st.cls+'">'+esc(st.txt)+'</b>'+(p.devVerified?'<b class="hx-chip hot">✔ Desenvolvedor verificado</b>':'')+(p.sources>1?'<b class="hx-chip hot" title="'+esc(p.sourceNames||'')+'">📡 Confirmado por '+p.sources+' catálogos</b>':p.radar?'<b class="hx-chip" title="'+esc(p.sourceNames||'')+'">📡 Encontrado pelo Radar ('+esc(p.sourceNames||'')+')</b>':'')+(p.consensus?'<b class="hx-chip">Estágio: '+esc(p.consensus)+'</b>':'')+(p.trending?'<b class="hx-chip hot">🔥 Em alta'+(p.starsWeek?' (+'+p.starsWeek+' ★ na semana)':'')+'</b>':'')+(p.isNew?'<b class="hx-chip">Novo no Radar</b>':'')+(p.ai?'<b class="hx-chip warn">Feito com IA</b>':'')+(p.archived?'<b class="hx-chip warn">Projeto arquivado/encerrado</b>':'')+(p.complete?'<b class="hx-chip">Projeto concluído</b>':'')+(p.remote&&!p.devVerified&&!p.builtIn?'<b class="hx-chip">Autor não verificado</b>':'')+(p.installed?'<b class="hx-chip '+(p.verified?'hot':'warn')+'">'+(p.verified?'Download conferido':'Sem SHA-256 do GitHub')+'</b>':'')+(p.copyVerified?'<b class="hx-chip hot">Cópia verificada: '+esc(p.copyVerified)+'</b>':'')+(p.adopted?'<b class="hx-chip">Importado da sua pasta</b>':'')+(p.pinned?'<b class="hx-chip">Versão fixa</b>':'')+(p.manifest?'<b class="hx-chip">Configuração do desenvolvedor (recomplauncher.json)</b>':'')+(rel?'<b class="hx-chip">Última versão: '+esc(rel.tag)+(rel.size&&rel.size!=='0'?' · '+Math.round(Number(rel.size)/1048576)+' MB':'')+'</b>':'');
  const bar=$('#hxPortProgress');bar.hidden=!running;bar.value=p.job?.percent||0;
  $('#hxPortStatus').textContent=portPageStatus(p,rel,running);
  const row=$('#hxPortActions');row.replaceChildren();
  if(!p.installed&&p.soon)btn(row,pt.watch.has(p.id)?'🔕 Não avisar mais':'🔔 Avise-me quando lançar','secondary',async()=>{await toggleWatch(p);openPort(p.id)});
  if(p.installed&&p.setup!=='self')btn(row,p.ready?'Trocar arquivo do jogo…':'Configurar arquivo do jogo…',p.ready?'secondary':'primary',()=>showPortSetup(p));
  if(p.installed&&p.previous)btn(row,'Voltar para '+p.previous,'secondary',()=>installPort(p.id,true));
  if(p.installed)btn(row,'⚙ Configurações','secondary',()=>showPortSettings(p));
  if(p.installed)btn(row,'Saves…','secondary',()=>showPortSaves(p));
  if(p.installed&&p.mods)btn(row,'🧩 Mods…','secondary',()=>showPortMods(p));
  if(p.installed)btn(row,'📷 Capturas','secondary',()=>showPortShots(p));
  if(p.installed)btn(row,'Abrir pasta','secondary',()=>bridgeRequest('/ports/open-folder',{id:p.id}).catch(e=>toast(e.message)));
  btn(row,'Página do projeto','secondary',()=>bridgeRequest('/open-url',{url:'https://github.com/'+p.repo}).catch(e=>toast(e.message)));
  btn(row,'Versões e betas…','secondary',()=>showPortVersions(p));
  if(p.game&&p.system&&configuredDownloadSource()){
   btn($('#hxPortSharedHero .cta-row'),'↓ Ver downloads','secondary gp-download-trigger',()=>window.HubRetro.showPortDownloads(p,$('#hxPortDownloads'),
    ()=>pt.openId===p.id&&$('#hxPortModal').classList.contains('open')));
  }
  if(rel?.notes)btn(row,'Novidades da versão','secondary',()=>{const pre=el('pre','hx-notes');pre.textContent=rel.notes;setPortPanel('Novidades — '+rel.tag,pre)});
  if(p.installed){const u=btn(row,p.adopted?'Tirar da lista':'Desinstalar','secondary',async()=>{if(u.dataset.c!=='1'){u.dataset.c='1';u.textContent=p.adopted?'Confirmar: tirar da lista (a sua pasta não é apagada)':'Confirmar: apagar a pasta do port (os saves são guardados antes)';return}try{await bridgeRequest('/ports/uninstall',{id:p.id});await loadPorts(true);renderPortPage();toast(p.name+' desinstalado. Backup dos saves guardado.')}catch(e){toast(e.message)}})}
  else if(p.custom)btn(row,'Tirar da lista','secondary',async()=>{try{const r=await bridgeRequest('/ports/remove-repo',{id:p.id});pt.list=r.ports;closePort()}catch(e){toast(e.message)}});
 }
 /* Botão principal (como na Steam): [ ⬇ INSTALAR | ▾ ]. A seta abre a escolha de versão deste jogo. */
 function portMainAction(p,running){
  if(running)return{label:'Cancelar instalação',cls:'busy',run:async()=>{try{await bridgeRequest('/ports/cancel',{id:p.id});toast('Instalação cancelada: '+p.name);await loadPorts(true);updatePortCards()}catch(e){toast(e.message)}}};
  /* atualização disponível: o botão do port vira Atualizar (o jogo continua abrindo pelo card na Biblioteca/Início) */
  if(p.installed&&pt.updates[p.id])return{label:'⟳  ATUALIZAR para '+pt.updates[p.id],cls:'',run:()=>quietInstall(p,'Atualizando')};
  if(p.installed&&p.ready)return{label:'▶  JOGAR',cls:'play',run:()=>{const g=gameById.get(portLibId(p.id));if(g)launchPort(g,p.id)}};
  if(p.installed&&p.setupState==='needsFile')return{label:'Configurar arquivo do jogo',cls:'',run:()=>showPortSetup(p)};
  if(p.installed)return{label:'▶  JOGAR',cls:'play',run:()=>{const g=gameById.get(portLibId(p.id));if(g)launchPort(g,p.id)}};
  if(p.soon)return{label:'Em breve',cls:'',disabled:true};
  if(p.gitlab)return{label:'Abrir página do projeto',cls:'',run:()=>bridgeRequest('/open-url',{url:'https://github.com/'+p.repo}).catch(e=>toast(e.message))};
  return{label:'⬇  INSTALAR',cls:'',run:()=>installPort(p.id,false)};
 }
 /* Lista de versões do mesmo jogo (recomendada primeiro). Usada no menu do painel de cima e na janela de detalhes. */
 function versionButtons(p,onPick){
  return portVersions(p).map((o,i)=>{
   const sys=sysById(o.system),au=o.author||String(o.repo||'').split('/')[0]||'';
   const badges=(i===0?'<span class="bd rec">Recomendada</span>':'')+(o.installed?'<span class="bd inst">Instalada</span>':'')+(o.devVerified?'<span class="bd">✔ Verificado</span>':'')+(o.ai?'<span class="bd warn">IA</span>':'')+(o.archived?'<span class="bd warn">Arquivado</span>':'')+(o.soon?'<span class="bd">Em breve</span>':'')+(o.id===p.id?'<span class="bd">Selecionada</span>':'');
   const b=el('button','hx-ver'+(o.id===p.id?' cur':''),'<span class="vn">'+esc(o.name)+' '+badges+'</span><span class="va">'+esc([au,sys?.name||o.originName||''].filter(Boolean).join(' · '))+'</span><span class="vd">'+(o.downloads?Number(o.downloads).toLocaleString('pt-BR'):'—')+'<small>downloads</small></span>');
   b.type='button';b.onclick=()=>onPick(o);return b;
  });
 }
 /* Instalar/atualizar sem abrir outra tela: progresso no card e no painel (watchQueue) */
 async function quietInstall(p,verb){
  try{await bridgeRequest('/ports/install',{id:p.id});toast(verb+' '+p.name+'… Enter de novo cancela.');await loadPorts(true);watchQueue()}catch(e){toast(e.message)}
 }
 /* Ação principal do card/painel (Enter / A): instala, joga ou configura, sem abrir outra tela. */
 async function portPrimary(id){
  const p=portById(id);if(!p)return;const running=p.job&&(p.job.state==='running'||p.job.state==='queued');
  if(!p.installed&&!running&&!p.soon&&!p.gitlab){
   if(!pt.sevenZip&&/\.7z$/i.test(pt.release[id]?.asset||''))return toast('Este port vem em .7z: instale o 7-Zip primeiro.');
   return quietInstall(p,'Instalando')}
  if(p.installed&&p.setup!=='self'&&!p.ready){openPort(id);setTimeout(()=>{const q=portById(id);if(q)showPortSetup(q)},300);return}
  const a=portMainAction(p,running);if(a.run)a.run();
 }
 /* Menu de versões (X / Opções, ou o botão "Versões" do painel): escolher outra versão a coloca no card e no painel. */
 function openVersionMenu(id,trigger,detail=false){
  const p=portById(id);if(!p)return;
  let m=$('#hxVerMenu');if(!m){m=el('div','modal-backdrop');m.id='hxVerMenu';document.body.append(m);m.addEventListener('click',e=>{if(e.target===m)m.classList.remove('open')})}
  const menu=el('div','hx-vmenu'),vers=portVersions(p),card=document.querySelector('#shelves [data-kind="port"][data-id="'+CSS.escape(id)+'"]');
  const close=()=>m.classList.remove('open');
  if(vers.length>1){
   menu.append(el('h4','',vers.length+' versões de '+esc(p.game||p.name)));
   versionButtons(p,o=>{close();if(o.id===p.id)return;if(detail){openPort(o.id);return}pt.pick=pt.pick||{};pt.pick[portGroupKey(p)]=o.id;
     /* troca só este card (antes redesenhava a aba inteira) */
     const old=document.querySelector('#shelves [data-kind="port"][data-id="'+CSS.escape(p.id)+'"]');
     if(old){const nt=portTile(o,portVersions(o).length);old.replaceWith(nt);selectPort(nt,true)}
     else{renderMain({kind:'port',id:o.id});const c=document.querySelector('#shelves [data-kind="port"][data-id="'+CSS.escape(o.id)+'"]');if(c)selectPort(c,true)}}).forEach(b=>menu.append(b));
   menu.append(el('div','sep'));
  }
  const item=(t,fn)=>{const b=el('button','more',t);b.type='button';b.onclick=()=>{close();fn()};menu.append(b)};
  if(!detail)item('Detalhes, configurações e saves…',()=>openPort(p.id));
  item('Versões anteriores e betas deste port…',()=>{openPort(p.id);setTimeout(()=>{const q=portById(p.id);if(q)showPortVersions(q)},300)});
  item('Página do projeto no GitHub',()=>bridgeRequest('/open-url',{url:'https://github.com/'+p.repo}).catch(e=>toast(e.message)));
  m.replaceChildren(menu);
  const anchor=trigger?.closest('.cta-row')||document.querySelector('#hero .cta-row')||card,r=anchor?anchor.getBoundingClientRect():{left:40,bottom:120};
  menu.style.left=Math.max(12,Math.min(r.left,innerWidth-660))+'px';menu.style.top=Math.max(12,Math.min(r.bottom+10,innerHeight*.55))+'px';menu.style.maxHeight=Math.max(220,innerHeight-Math.min(r.bottom+10,innerHeight*.55)-24)+'px';
  m.classList.add('open');setTimeout(()=>(menu.querySelector('.hx-ver.cur')||menu.querySelector('button'))?.focus(),30);
 }
 /* As telas do port (configurações, saves, mods, capturas, versões) podem aparecer na janela de detalhes do port
    ou dentro de "Opções do jogo" (portPanelHost aponta para o painel em uso). */
 let portPanelHost=null;
 const portPanelEl=()=>portPanelHost&&portPanelHost.isConnected&&portPanelHost.offsetParent!==null?portPanelHost:$('#hxPortPanel');
 function setPortPanel(title,...nodes){const pn=portPanelEl();pn.replaceChildren(el('h3','',esc(title)),...nodes)} async function installPort(id,rollback){
  const p=portById(id);if(!rollback&&p&&!p.installed&&!pt.sevenZip&&/\.7z$/i.test(pt.release[id]?.asset||''))return toast('Este port vem em .7z: instale o 7-Zip primeiro.');
  try{await bridgeRequest(rollback?'/ports/rollback':'/ports/install',{id});await loadPorts(true);renderPortPage();watchJob()}catch(e){toast(e.message)}
 }
 /* Easy Setup de ports com vários arquivos (formato novo: jogo base, atualização, DLC, chaves).
    Arquivos "compartilhados" (ex.: prod.keys do Switch) vêm preenchidos: o jogador informa uma vez para todos os ports. */
 async function showInputsSetup(p){
  const wrap=el('div','hx-inputs'),status=el('p','hx-note');
  setPortPanel('Configurar '+p.name,el('p','hx-note','Escolha cada arquivo pedido pelo port. Eles ficam onde estão; o mimic só passa o caminho.'),wrap,status);
  const draw=async info=>{
   if(!info){try{info=await bridgeRequest('/ports/inputs',{id:p.id})}catch(e){status.textContent=e.message;return}}
   wrap.replaceChildren();
   for(const it of info.inputs){
    const row=el('div','hx-input'+(it.ok?' ok':''));
    row.append(el('div','hx-input-t','<b>'+(it.ok?'✓ ':'')+esc(it.label||it.id)+'</b>'+(it.optional?' <small>(opcional)</small>':'')+(it.shared?' <small class="shared">compartilhado com outros ports</small>':'')+'<code>'+esc(it.value||'não escolhido')+'</code>'));
    const pick=async kind=>{try{const r=await bridgeRequest('/pick',{kind,extensions:kind==='file'?it.extensions:[],title:it.label||it.id});if(!r.path)return;status.textContent='Conferindo…';draw(await bridgeRequest('/ports/set-input',{id:p.id,input:it.id,path:r.path}));status.textContent=''}catch(e){status.textContent=e.message}};
    const acts=el('div','hx-row');btn(acts,it.ok?'Trocar…':'Escolher arquivo…','secondary',()=>pick('file'));if(it.folder)btn(acts,'Escolher pasta…','secondary',()=>pick('folder'));
    row.append(acts);wrap.append(row)}
   const need=info.inputs.filter(i=>!i.optional&&!i.ok).length,go=el('div','hx-row');
   if(info.prepare)btn(go,need?'Faltam '+need+' arquivo(s)':'▶ Preparar o jogo'+(info.prepareLabel?' · '+info.prepareLabel:''),'primary',async()=>{try{await bridgeRequest('/ports/prepare-inputs',{id:p.id});await loadPorts(true);renderPortPage();watchJob();status.textContent='Preparando… acompanhe a barra de progresso.'}catch(e){status.textContent=e.message}}).disabled=!!need;
   if(info.ready)go.append(el('span','hx-note','✓ Pronto para jogar'));
   wrap.append(go)};
  draw();
 }
 async function showPortSetup(p){
  if(p.setupMode==='inputs')return showInputsSetup(p);
  const where=p.setupMode==='bootfolder'?(p.setupTarget?' O mimic confere e coloca como '+p.setupTarget+(p.setupDir&&p.setupDir!=='.'?' na pasta '+p.setupDir:'')+' dentro do port.':' O mimic coloca o arquivo dentro da pasta do port.'):(p.setupMode==='bootflag'||p.setupMode==='bootenv')?' O arquivo fica onde está; o mimic passa ao port quando você jogar.':'';
  const note=el('p','hx-note','Escolha o seu arquivo do jogo: '+(p.setupWhat||p.needs)+where),row=el('div','hx-row'),sug=el('div','hx-list'),status=el('p','hx-note');
  setPortPanel('Configurar arquivo do jogo',note,row,sug,status);
  const apply=async path=>{status.textContent='Conferindo…';try{const r=await bridgeRequest('/ports/setup',{id:p.id,path});await loadPorts(true);renderPortPage();watchJob();setPortPanel('Configurar arquivo do jogo',el('p','hx-note','Pronto. '+(r.note||'Arquivo configurado.')))}catch(e){status.textContent=e.message}};
  btn(row,'Escolher arquivo…','primary',async()=>{try{const r=await bridgeRequest('/pick',{kind:'file',extensions:p.kinds||[],title:'Escolha o arquivo do jogo para '+p.name});if(r.path)apply(r.path)}catch(e){status.textContent=e.message}});
  if(!(p.kinds||[]).length||p.setup==='manifest'||p.setupMode==='bootfolder')btn(row,'Escolher pasta…','secondary',async()=>{try{const r=await bridgeRequest('/pick',{kind:'folder',title:'Escolha a pasta do jogo para '+p.name});if(r.path)apply(r.path)}catch(e){status.textContent=e.message}});
  // Sugestões da própria biblioteca de ROMs do mesmo sistema.
  const key=t=>String(t||'').normalize('NFD').replace(/[̀-ͯ]/g,'').toLowerCase().replace(/\(.*?\)|\[.*?\]/g,'').replace(/^the |, the/g,'').replace(/[^a-z0-9]/g,'');
  /* cópias achadas nas pastas que os seus emuladores já conhecem (Dolphin, PCSX2, DuckStation, RPCS3, Cemu, PPSSPP, Ryujinx, RetroArch) */
  bridgeRequest('/ports/find-copies',{id:p.id}).then(r=>{const items=(r.items||[]).slice(0,6);if(!items.length)return;
   const box=el('div','hx-list');box.append(el('p','hx-note','Encontrado nas pastas dos seus emuladores:'));
   for(const it of items){const b=el('button','hx-item','<span>'+esc(it.name)+'<small> · '+esc(it.why)+'</small></span><small>usar este</small>');b.type='button';b.title=it.path;b.onclick=()=>apply(it.path);box.append(b)}
   sug.before(box)}).catch(()=>{});
  const want=key(p.game),cands=customGames.filter(g=>g.system===p.system&&g.folderPath&&/^([a-zA-Z]:[\\/]|\\\\)/.test(String(g.folderPath))).sort((a,b)=>(key(b.title).includes(want)?1:0)-(key(a.title).includes(want)?1:0)).map(g=>g.folderPath);
  if(!cands.length)return;
  try{const r=await bridgeRequest('/ports/suggest',{id:p.id,paths:cands});if(!(r.items||[]).length)return;sug.append(el('p','hx-note','Da sua biblioteca:'));for(const it of r.items){const b=el('button','hx-item','<span>'+esc(it.name)+'</span><small>usar este</small>');b.type='button';b.onclick=()=>apply(it.path);sug.append(b)}}catch{}
 }
 // Capturas de tela: Ctrl+F12 (padrão) durante a partida salva em Imagens\ArcadeHub\<jogo>.
 async function showPortShots(p){
  const title=(gameById.get(portLibId(p.id))||{}).title||p.name;
  const wrap=el('div'),note=el('p','hx-note','Aperte Ctrl+F12 (ou o atalho escolhido em Galeria › Captura) durante a partida para salvar uma captura da janela do jogo.'),grid=el('div','hx-port-gallery hx-shots'),row=el('div','hx-row');
  btn(row,'Abrir pasta das capturas','secondary',()=>bridgeRequest('/screenshots/open',{title}).catch(e=>toast(e.message)));
  wrap.append(note,row,grid);setPortPanel('Capturas — '+p.name,wrap);
  try{const r=await bridgeRequest('/screenshots/list',{title});if(!(r.items||[]).length){grid.append(el('p','hx-note','Nenhuma captura ainda.'));return}
   for(const s of r.items){const im=el('img');im.loading='lazy';im.alt='Captura de '+s.date;im.title=s.date.replace('T',' ');im.src='http://127.0.0.1:47831/screenshots/img?title='+encodeURIComponent(title)+'&file='+encodeURIComponent(s.file);grid.append(im)}}
  catch(e){note.textContent=e.message}
 }
 /* Mods do GameBanana (API pública). Só arquivos liberados pelo antivírus do site; conteúdo adulto fica de fora. */
 const modState={};
 async function showPortMods(p,opts){
  const st=modState[p.id]||(modState[p.id]={sort:'popular',query:'',page:1});Object.assign(st,opts||{});
  const wrap=el('div','hx-mods'),status=el('p','hx-note','Carregando mods do GameBanana…');
  setPortPanel('Mods — '+p.name,wrap);wrap.append(status);
  let info;try{info=await bridgeRequest('/mods/info',{id:p.id})}catch(e){status.textContent=e.message;return}
  if(!info.supported){status.textContent=info.page?'Os mods deste port usam o Hedge Mod Manager; instale por ele. A página de mods fica no GameBanana.':'O mimic ainda não sabe instalar mods para este port.';if(info.page){const r=el('div','hx-row');btn(r,'Abrir no GameBanana','secondary',()=>bridgeRequest('/open-url',{url:info.page}).catch(e=>toast(e.message)));wrap.append(r)}return}
  const bar=el('div','hx-row');
  btn(bar,(st.sort==='popular'&&!st.query?'● ':'')+'Populares','secondary',()=>showPortMods(p,{sort:'popular',query:'',page:1}));
  btn(bar,(st.sort==='new'&&!st.query?'● ':'')+'Novos','secondary',()=>showPortMods(p,{sort:'new',query:'',page:1}));
  const q=el('input');q.placeholder='Buscar mods';q.value=st.query;q.maxLength=60;q.style.maxWidth='220px';
  q.addEventListener('keydown',e=>{if(e.key==='Enter'){e.preventDefault();showPortMods(p,{query:q.value,page:1})}});
  bar.append(q);btn(bar,'Buscar','secondary',()=>showPortMods(p,{query:q.value,page:1}));
  wrap.append(bar);
  try{
   const r=await bridgeRequest('/mods/list',{id:p.id,sort:st.sort,query:st.query,page:st.page});
   status.textContent=r.mods.length?'Clique num mod para ver os arquivos. Mods podem mudar o jogo; leia a página de cada um.':'Nenhum mod encontrado.';
   if((r.installed||[]).length){
    const inst=el('div','hx-list');inst.append(el('p','hx-note','<b>Instalados</b>'));
    for(const m of r.installed){const it=el('div','hx-item','<div><b>'+esc(m.name)+'</b><small>'+m.files+' arquivo(s) · '+esc((m.date||'').replace('T',' '))+'</small></div>');btn(it,'Remover','secondary',async()=>{try{await bridgeRequest('/mods/remove',{id:p.id,modId:m.modId});toast('Mod removido.');showPortMods(p)}catch(e){toast(e.message)}});inst.append(it)}
    wrap.insertBefore(inst,bar);
   }
   const grid=el('div','hx-grid hx-mod-grid');
   for(const m of r.mods){const b=el('button');b.type='button';if(m.image){const i=el('img');i.loading='lazy';i.alt='';i.src=m.image;i.onerror=()=>i.remove();b.append(i)}b.append(el('span','','<b>'+esc(m.name)+'</b><br>'+esc(m.author)+' · ❤ '+esc(m.likes)));b.onclick=()=>showModDetail(p,m.id);grid.append(b)}
   wrap.append(grid);
   const pg=el('div','hx-row');if(st.page>1)btn(pg,'◀ Anteriores','secondary',()=>showPortMods(p,{page:st.page-1}));if(r.mods.length>=20)btn(pg,'Mais ▶','secondary',()=>showPortMods(p,{page:st.page+1}));wrap.append(pg);
  }catch(e){status.textContent=e.message}
 }
 async function showModDetail(p,modId){
  const wrap=el('div','hx-mods'),status=el('p','hx-note','Carregando…');setPortPanel('Mod',wrap);wrap.append(status);
  const back=el('div','hx-row');btn(back,'◀ Voltar aos mods','secondary',()=>showPortMods(p));wrap.prepend(back);
  try{
   const d=await bridgeRequest('/mods/detail',{modId});
   portPanelEl().querySelector('h3').textContent='Mod — '+d.name;
   status.textContent='por '+d.author;
   if((d.images||[]).length){const g=el('div','hx-port-gallery');for(const src of d.images){const im=el('img');im.loading='lazy';im.alt='';im.src=src;g.append(im)}wrap.append(g)}
   if(d.text){const t=el('div','hx-md short');t.textContent=d.text;t.style.whiteSpace='pre-wrap';wrap.append(t);const more=el('div','hx-row');btn(more,'Ler tudo','secondary',e=>{t.classList.toggle('short')});wrap.append(more)}
   const files=el('div','hx-list');files.append(el('p','hx-note','<b>Arquivos</b>'));
   for(const f of d.files){const it=el('div','hx-item','<div><b>'+esc(f.name)+'</b><small>'+(f.version?esc(f.version)+' · ':'')+Math.max(1,Math.round(Number(f.size)/1048576))+' MB'+(f.description?' · '+esc(f.description):'')+(f.ok?'':' · '+esc(f.why))+'</small></div>');
    if(f.ok)btn(it,'Instalar','primary',async e=>{e.target.disabled=true;e.target.textContent='Instalando…';try{const r=await bridgeRequest('/mods/install',{id:p.id,modId,fileId:f.id});toast(r.files+' arquivo(s) do mod em '+r.folder);showPortMods(p)}catch(err){toast(err.message);e.target.disabled=false;e.target.textContent='Instalar'}});
    files.append(it)}
   wrap.append(files);
   if(d.page){const r=el('div','hx-row');btn(r,'Página no GameBanana','secondary',()=>bridgeRequest('/open-url',{url:d.page}).catch(e=>toast(e.message)));wrap.append(r)}
  }catch(e){status.textContent=e.message}
 }
 // Versões publicadas pelo desenvolvedor, inclusive betas (pré-lançamentos). Uma versão escolhida aqui fica fixa.
 async function showPortVersions(p){
  const list=el('div','hx-list'),note=el('p','hx-note','Carregando versões do GitHub…');
  setPortPanel('Versões e betas',note,list);
  try{
   const r=await bridgeRequest('/ports/releases',{id:p.id});
   note.textContent='Escolha uma versão para instalar. Betas são versões de teste do desenvolvedor. Uma versão escolhida aqui fica fixa: "Atualizar tudo" não troca; para voltar à normal, use "Atualizar".';
   for(const v of r.releases||[]){
    const it=el('div','hx-item','<div><b>'+esc(v.tag)+(v.beta?' · beta':'')+(p.tag===v.tag?' · instalada':'')+'</b><small>'+esc(v.name||'')+' · '+(v.date?new Date(v.date).toLocaleDateString('pt-BR'):'')+(v.windows?'':' · sem versão para Windows')+'</small></div>');
    if(v.windows&&p.tag!==v.tag)btn(it,'Instalar esta','secondary',async()=>{try{await bridgeRequest('/ports/install-tag',{id:p.id,tag:v.tag});await loadPorts(true);renderPortPage();watchJob()}catch(e){toast(e.message)}});
    list.append(it);
   }
  }catch(e){note.textContent=e.message}
 }
 /* Configurações do jogo: opções em lista (◀ ▶), controles deslizantes, grupos e avançadas. */
 const portAdv={};
 async function showPortSettings(p,keepFocus){
  let d;
  try{d=await bridgeRequest('/ports/settings',{id:p.id})}catch(e){return setPortPanel('Configurações',el('p','hx-note',esc(e.message)))}
  renderPortSettings(p,d,keepFocus);
 }
 // Atalhos: chips com as teclas de cada ação; clicar espera a nova tecla (ou botão do mouse). Esc cancela.
 const KEY_NAMES={' ':'Space',Enter:'Return',Escape:'Escape',Tab:'Tab',Backspace:'Backspace',Shift:'Shift',Control:'Ctrl',Alt:'Alt',ArrowUp:'Up',ArrowDown:'Down',ArrowLeft:'Left',ArrowRight:'Right'};
 function keyFromEvent(e){if(KEY_NAMES[e.key])return KEY_NAMES[e.key];if(/^F([1-9]|1[0-2])$/.test(e.key))return e.key;if(/^[a-z0-9]$/i.test(e.key))return e.key.toUpperCase();return null}
 function renderBindings(p,s,d){
  const box=el('div','hx-binds');
  for(const a of s.actions){
   const line=el('div','hx-bind'),chips=el('div','hx-row');
   line.append(el('span','hx-bind-label',esc(a.label)),chips);
   const save=async keys=>{try{const r=await bridgeRequest('/ports/settings-bind',{id:p.id,setting:s.id,action:a.key,keys});renderPortSettings(p,r)}catch(e){toast(e.message)}};
   const capture=(idx,chip)=>{
    chip.textContent='Aperte uma tecla…';chip.classList.add('hx-capturing');
    const done=k=>{removeEventListener('keydown',kd,true);removeEventListener('mousedown',md,true);removeEventListener('wheel',wh,true);if(k===null){renderPortSettings(p,d);return}const keys=[...a.keys];keys[idx]=k;save(keys.filter(Boolean))};
    const kd=e=>{e.preventDefault();e.stopImmediatePropagation();if(e.key==='Escape'&&a.keys[idx]!=='Escape'){done(null);return}const k=keyFromEvent(e);if(k)done(k)};
    const md=e=>{if(e.target===chip&&e.button===0)return;e.preventDefault();e.stopPropagation();done(['Mouse Left','Mouse Middle','Mouse Right','Mouse 4','Mouse 5'][e.button]||null)};
    const wh=e=>{e.preventDefault();done(e.deltaY<0?'Wheel Up':'Wheel Down')};
    setTimeout(()=>{addEventListener('keydown',kd,true);addEventListener('mousedown',md,true);addEventListener('wheel',wh,{capture:true,passive:false})},50);
   };
   a.keys.forEach((k,i)=>{const c=btn(chips,k,'secondary hx-keychip',()=>capture(i,c));c.title='Clique e aperte a nova tecla'});
   if(a.keys.length<s.max){const c=btn(chips,'＋','secondary hx-keychip',()=>capture(a.keys.length,c));c.title='Adicionar outra tecla'}
   if(a.keys.length)btn(chips,'Limpar','secondary hx-keychip',()=>save([]));
   box.append(line);
  }
  return box;
 }
 function renderPortSettings(p,d,keepFocus){
  const wrap=el('div','hx-set'),list=d.settings||[],showAdv=!!portAdv[p.id];
  const src={manifest:'Opções definidas pelo desenvolvedor (recomplauncher.json).',hub:'Opções preparadas pelo mimic para este port.',none:''}[d.source]||'';
  if(src)wrap.append(el('p','hx-note',esc(src)+' Elas são gravadas no arquivo de configuração do próprio port antes de abrir o jogo.'));
  if(d.note)wrap.append(el('p','hx-note hx-warnline',esc(d.note)));
  // Visual da tela (ReShade): vale para qualquer port, mesmo sem opções próprias.
  const LOOKS=[['none','Original'],['crt','CRT (TV de tubo)'],['sharp','Nítido'],['vivid','Vívido'],['film','Filme']];
  {
   wrap.append(el('h4','hx-set-group','Visual'));
   const row=el('div','hx-set-row');row.append(el('div','hx-set-label','<b>Visual da tela</b><small>Filtro aplicado com o ReShade só durante a partida. Tecla Home abre o menu do ReShade.</small>'));
   const ctl=el('div','hx-set-ctl'),cur=Math.max(0,LOOKS.findIndex(x=>x[0]===(p.look||'none')));
   const go=async dir=>{const next=LOOKS[(cur+dir+LOOKS.length)%LOOKS.length][0];if(next!=='none')toast('Preparando o ReShade (na primeira vez ele é baixado do site oficial)…');try{await bridgeRequest('/ports/look',{id:p.id,look:next});await loadPorts(true);const np=portById(p.id)||p;renderPortSettings(np,d,'look|'+(dir<0?'prev':'next'))}catch(e){toast(e.message)}};
   const prev=btn(ctl,'◀','secondary',()=>go(-1)),val=el('span','hx-set-val',esc(LOOKS[cur][1]));ctl.append(val);const next=btn(ctl,'▶','secondary',()=>go(1));
   prev.dataset.f='look|prev';next.dataset.f='look|next';ctl.insertBefore(val,next);
   row.append(ctl);wrap.append(row);
  }
  const send=async(body,focusKey)=>{try{const r=await bridgeRequest('/ports/settings-set',Object.assign({id:p.id},body));renderPortSettings(p,r,focusKey)}catch(e){toast(e.message)}};
  let group=null;
  for(const s of list){
   if(s.advanced&&!showAdv)continue;
   if(s.group&&s.group!==group){group=s.group;wrap.append(el('h4','hx-set-group',esc(group)))}
   const row=el('div','hx-set-row'+(s.enabled?'':' off'));
   row.append(el('div','hx-set-label','<b>'+esc(s.label)+'</b>'+(s.help?'<small>'+esc(s.help)+'</small>':'')+(!s.enabled?'<small>Indisponível com a opção atual.</small>':'')));
   if(s.type==='bindings'){row.classList.add('hx-bind-block');row.append(renderBindings(p,s,d));wrap.append(row);continue}
   const ctl=el('div','hx-set-ctl'),prev=el('button','secondary','◀'),next=el('button','secondary','▶');
   prev.type=next.type='button';prev.dataset.f=s.id+'|prev';next.dataset.f=s.id+'|next';prev.disabled=next.disabled=!s.enabled;
   prev.setAttribute('aria-label',s.label+': anterior');next.setAttribute('aria-label',s.label+': próximo');
   let shown='';
   if(s.type==='choices'){
    const n=s.choices.length,cur=s.current;shown=cur>=0?s.choices[cur]:(s.text||'Personalizado');
    prev.onclick=()=>send({setting:s.id,choice:cur<0?n-1:(cur-1+n)%n},s.id+'|prev');
    next.onclick=()=>send({setting:s.id,choice:cur<0?0:(cur+1)%n},s.id+'|next');
   }else{
    const fix=v=>Math.round(v/s.step)*s.step,val=Number(s.value);
    prev.onclick=()=>send({setting:s.id,value:String(Math.max(s.min,Number(fix(val-s.step).toFixed(6))))},s.id+'|prev');
    next.onclick=()=>send({setting:s.id,value:String(Math.min(s.max,Number(fix(val+s.step).toFixed(6))))},s.id+'|next');
    const pct=s.max>s.min?Math.round(100*(val-s.min)/(s.max-s.min)):0;
    shown='<span class="hx-bar"><i style="width:'+Math.max(0,Math.min(100,pct))+'%"></i></span>'+esc(s.text);
   }
   const val=el('span','hx-set-val',s.type==='choices'?esc(shown):shown);
   ctl.append(prev,val,next);row.append(ctl);wrap.append(row);
  }
  if(!list.length&&!d.note)wrap.append(el('p','hx-note','Este port não tem opções para mostrar aqui.'));
  const tools=el('div','hx-row');
  if(list.some(s=>s.advanced))btn(tools,showAdv?'Esconder opções avançadas':'Mostrar opções avançadas','secondary',()=>{portAdv[p.id]=!showAdv;renderPortSettings(p,d)});
  if(list.length){const rb=btn(tools,'Restaurar padrões','secondary',async()=>{if(rb.dataset.c!=='1'){rb.dataset.c='1';rb.textContent='Confirmar: voltar todas as opções ao padrão';return}try{const r=await bridgeRequest('/ports/settings-reset',{id:p.id});renderPortSettings(p,r);toast('Opções de '+p.name+' restauradas.')}catch(e){toast(e.message)}})}
  wrap.append(tools);
  // Argumentos extras (como as "opções de inicialização" do RecompLauncher).
  const argBox=el('div','hx-set-args'),input=el('input');input.value=d.extraArgs||'';input.maxLength=300;input.placeholder='Ex.: --skip-intro';input.id='hxPortExtraArgs';
  argBox.append(el('label','','Argumentos extras ao abrir'),input);
  const ab=el('div','hx-row');btn(ab,'Salvar argumentos','secondary',async()=>{try{const r=await bridgeRequest('/ports/settings-args',{id:p.id,args:input.value});d.extraArgs=r.extraArgs;toast('Argumentos salvos.')}catch(e){toast(e.message)}});argBox.append(ab);
  wrap.append(argBox);
  if((d.files||[]).length)wrap.append(el('p','hx-note','Arquivo: '+esc(d.files.join(' · '))));
  setPortPanel('Configurações — '+p.name,wrap);
  const f=keepFocus&&portPanelEl().querySelector('[data-f="'+keepFocus+'"]');if(f)f.focus();
 }

 async function showPortSaves(p){
  const status=el('p','hx-note','Procurando saves…'),row=el('div','hx-row'),list=el('div','hx-list');
  setPortPanel('Saves de '+p.name,status,row,list);
  const body={gameId:portLibId(p.id),system:p.system,path:''};
  try{
   const r=await bridgeRequest('/saves/info',body);
   status.textContent=(r.files||[]).length?(r.files.length+' arquivo(s) de save. Um backup é feito antes de cada atualização e antes de desinstalar.'):'Nenhum save encontrado ainda. Se o port salva em outro lugar, escolha a pasta.';
   btn(row,'Fazer backup agora','primary',async()=>{try{const x=await bridgeRequest('/saves/backup',body);toast('Backup criado: '+x.file);showPortSaves(p)}catch(e){status.textContent=e.message}});
   btn(row,'Escolher pasta de saves…','secondary',async()=>{try{const x=await bridgeRequest('/pick',{kind:'folder'});if(!x.path)return;await bridgeRequest('/saves/set-folder',{gameId:body.gameId,folder:x.path});showPortSaves(p)}catch(e){status.textContent=e.message}});
   btn(row,'Abrir pasta de backups','secondary',()=>bridgeRequest('/saves/open',{gameId:body.gameId}).catch(e=>toast(e.message)));
   for(const b of r.backups||[]){const it=el('div','hx-item','<div><b>'+esc(b.date.replace('T',' '))+'</b><small>'+esc(b.file)+'</small></div>');const rb=btn(it,'Restaurar','secondary',async()=>{if(rb.dataset.c!=='1'){rb.dataset.c='1';rb.textContent='Confirmar? (o save atual é guardado antes)';return}try{const x=await bridgeRequest('/saves/restore',Object.assign({backup:b.file},body));toast(x.restored+' arquivo(s) restaurado(s).');showPortSaves(p)}catch(e){status.textContent=e.message}});list.append(it)}
   if(window.CloudSaves)CloudSaves.decorate({status,row,list,body,info:r,refresh:()=>showPortSaves(p)});
  }catch(e){status.textContent=e.message}
 }

 /* ♥ do painel de cima (como na Steam) */
 const isFav=id=>favs().has(id);
 function toggleFav(id){const f=favs();const on=!f.has(id);on?f.add(id):f.delete(id);store(FAV,[...f]);toast(on?'Adicionado aos favoritos.':'Removido dos favoritos.');return on}
 /* Para a tela de busca: todos os ports agrupados por jogo (melhor versão primeiro), carregando o catálogo se faltar */
 async function portGroupsAll(){if(!pt.list)try{await loadPorts()}catch{}return groupPorts(pt.list||[]).sort((a,b)=>portRank(b[0])-portRank(a[0]))}
 window.HubExtras={iconBtn,ctaLine,filterBtn,openDrawer,stats:()=>hx.stats,isFav,toggleFav,portPrimary,openVersionMenu,searchPorts,portGroupsAll,portTile,portVersions,favs,fmtTime,renderHome,renderLibrary,libHero,heroChips,onGameActions,renderPorts,portHero,launchPort,openPort,resetPortView};
 /* A primeira tela é desenhada antes deste arquivo carregar (versão reserva: só uma fileira por sistema, sem capas).
    Agora que o Início/Biblioteca/Ports completos existem, redesenha a aba atual uma vez. */
 try{if(typeof tab!=='undefined'&&['home','games','ports'].includes(tab)&&!document.querySelector('.modal-backdrop.open'))renderMain(null,true)}catch(e){console.warn('Início',e)}
 if(document.readyState==='loading')addEventListener('DOMContentLoaded',wire);else wire();
})();
