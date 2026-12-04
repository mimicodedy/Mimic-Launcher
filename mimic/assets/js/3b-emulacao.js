/* mimic — Emulação: vitrine de jogos por console com opções de uma fonte de download externa.
   Mesma estrutura da aba Ports (painel de cima, prateleiras por console, página do jogo), com outros jogos e outra ordem.
   Dados: libretro-database (CC BY-SA 4.0). Imagens: libretro-thumbnails. Cada console é baixado só quando aparece na tela. */
(()=>{
 const B='http://127.0.0.1:47831',X=window.HubExtras||{};
 const esc=s=>escapeHtml(s==null?'':s),el=(t,c,h)=>mk(t,c,h),enc=encodeURIComponent;
 const rc={systems:null,lists:new Map(),full:new Map(),byKey:new Map(),loading:new Map()};
 let view=(()=>{try{return localStorage.getItem('arcade_retro_view')||'all'}catch{return 'all'}})();
 let sort=(()=>{try{return localStorage.getItem('arcade_retro_sort')||'top'}catch{return 'top'}})();
 /* textos em português, inglês ou espanhol (segue o idioma escolhido no mimic) */
 const L=(pt,en,es)=>{const c=window.HubLang?HubLang.current():'pt-BR';return c==='en'?en:c==='es'?es:pt};
 const NF=n=>Number(n).toLocaleString(L('pt-BR','en-US','es-ES'));
 const J=n=>NF(n)+' '+(n===1?L('jogo','game','juego'):L('jogos','games','juegos'));
 const sorts=()=>[['top',L('Mais conhecidos','Best known','Más conocidos'),'★'],['az',L('Título (A–Z)','Title (A–Z)','Título (A–Z)'),'A'],['old',L('Mais antigos primeiro','Oldest first','Más antiguos primero'),'⏮'],['new',L('Mais novos primeiro','Newest first','Más nuevos primero'),'⏭']];
 const sortName=()=>sorts().find(x=>x[0]===sort)[1];
 const BIOS=new Set(['ps1','ps2','ps3','saturn','segacd','pcenginecd','neogeo','3do','cdi','naomi','atari5200','lynx']);
 const img=(sys,n,kind)=>B+'/cover/emu?sys='+enc(sys)+'&n='+enc(n)+'&kind='+(kind||'box');
 const sysOf=id=>(rc.systems||[]).find(s=>s.id===id);
 const hubSys=s=>s&&s.hub?sysById(s.hub):null;
 const keyOf=(sys,g)=>sys+'|'+g.id;
 const remember=(sys,list)=>{for(const g of list||[])rc.byKey.set(keyOf(sys,g),Object.assign({sys},g))};
 const save=(k,v)=>{try{localStorage.setItem(k,v)}catch{}};
 const live=()=>tab==='retro'&&!$('.modal-backdrop.open');

 /* ---------- dados ---------- */
 async function loadSystems(){
  if(rc.systems)return rc.systems;
  try{const r=await bridgeRequest('/emucat/systems',{});rc.systems=r.systems||[]}catch(e){toast(L('Emulação: ','Emulation: ','Emulación: ')+e.message);return []}
  return rc.systems}
 /* Pede a lista de um console; enquanto o mimic baixa, pergunta de novo a cada 1,5 s. */
 function fetchList(id,limit,srt){
  const k=id+'|'+limit+'|'+srt;if(rc.loading.has(k))return rc.loading.get(k);
  const p=(async()=>{
   for(let i=0;i<120;i++){
    const r=await bridgeRequest('/emucat/list',{id,limit,sort:srt});
    if(r.state==='ready'){remember(id,r.games);const s=sysOf(id);if(s)s.count=r.total;return r}
    if(r.state==='error')return r;
    await new Promise(res=>setTimeout(res,1500));
   }
   return{state:'error',error:L('Demorou demais. Tente de novo.','Took too long. Try again.','Tardó demasiado. Inténtalo de nuevo.')}})();
  rc.loading.set(k,p);p.finally(()=>rc.loading.delete(k));return p}

 /* Jogo que já está na biblioteca do jogador (mesmo console, mesmo nome): vira JOGAR. */
 const normT=t=>String(niceTitle(t)||'').toLowerCase().replace(/\s*[\(\[].*?[\)\]]/g,'').normalize('NFD').replace(/[̀-ͯ]/g,'').replace(/[^a-z0-9]+/g,'');
 const libMemo=new Map();
 function libGame(g){
  const s=hubSys(sysOf(g.sys));if(!s)return null;const list=gamesBySystem.get(s.id)||[];
  let m=libMemo.get(s.id);if(!m||m.list!==list||m.n!==list.length){m={list,n:list.length,map:new Map()};for(const x of list)m.map.set(normT(x.title),x);libMemo.set(s.id,m)}
  return m.map.get(normT(g.t))||null}

 /* ---------- cards ---------- */
 function retroTile(g){
  const s=sysOf(g.sys),hs=hubSys(s),b=el('button','tile game','<img class="cover-art" alt=""><span class="gt">'+esc((hs?.short||s?.name||'')+(g.y?' · '+g.y:''))+'</span><span class="gs">🕹</span><span class="gn">'+esc(g.t)+'</span>');
  b.type='button';b.dataset.nav=1;b.dataset.kind='retro';b.dataset.id=keyOf(g.sys,g);colorize(b,hs?.colors||['#34343c','#19191e']);
  b.setAttribute('aria-label',g.t+(g.y?' ('+g.y+')':''));
  if(libGame(g)){const s=el('span','rt-own','<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5"/></svg>');s.title=L('Na sua biblioteca','In your library','En tu biblioteca');b.append(s);b.setAttribute('aria-label',b.getAttribute('aria-label')+' — '+s.title)}
  const im=b.querySelector('img');im.loading='lazy';im.decoding='async';
  im.onload=()=>{const tall=im.naturalHeight>=im.naturalWidth*1.2;im.classList.toggle('port-fill',tall);b.classList.toggle('port-box',!tall);b.classList.add('has-cover')};
  im.onerror=()=>im.remove();im.src=img(g.sys,g.c,'box');
  if(pinnedPortId===b.dataset.id)b.classList.add('sel');
  b.onclick=()=>{if(b.closest('#search'))closeSearch();openGame(b.dataset.id)};return b}
 function toolTile(id,icon,label,colors,fn){const b=el('button','tile game add','<span class="gs">'+icon+'</span><span class="gn">'+esc(label)+'</span>');b.type='button';b.dataset.nav=1;b.dataset.kind='retroadd';b.dataset.id=id;colorize(b,colors||['#2f4a6e','#121c2b']);b.onclick=fn;return b}
 const sysTitle=(s)=>{const hs=hubSys(s);return hs&&hs.logo&&logoDataUri(hs.logo)?'<img class="sys-ttl" src="'+logoDataUri(hs.logo)+'" alt="'+esc(s.name)+'" title="'+esc(s.name)+'" onerror="this.replaceWith(document.createTextNode(this.alt))">':esc(s.name)};

 /* ---------- barra da aba (mesma dos Ports) ---------- */
 function setView(v){view=v;save('arcade_retro_view',v);renderMain(null,true)}
 function renderBar(){
  const ib=X.iconBtn,ctaLine=X.ctaLine;if(!ib||!ctaLine)return;
  const one=view!=='all'&&sysOf(view);
  const a=ib(!one?'sel':'','▦',L('Todos os consoles','All consoles','Todas las consolas'),'rv-all',()=>{if(one)setView('all')},(rc.systems||[]).length);a.classList.add('lb-main');a.setAttribute('aria-pressed',String(!one));
  const c=ib(one?'sel':'','🎮',one?one.name:L('Escolher console','Pick a console','Elegir consola'),'rv-sys',openSysDrawer,one&&one.count!=null?NF(one.count):null);c.classList.add('lb-main');c.setAttribute('aria-pressed',String(!!one));
  const f=X.filterBtn?X.filterBtn('retroadd',sort!=='top'?sortName():'',()=>openSortDrawer(f)):null;
  /* Buscar: abre a busca já na Emulação, no console que está aberto aqui */
  const q=window.HubSearch?ib('','🔍',L('Buscar','Search','Buscar'),'rv-search',()=>HubSearch.openIn('retro',{sys:one?one.id:'all'})):null;if(q)q.classList.add('lb-main');
  ctaLine([a,c,q,f].filter(Boolean))}
 function openSysDrawer(){
  if(!X.openDrawer)return;
  X.openDrawer(L('Escolher console','Pick a console','Elegir consola'),()=>[{title:L('Consoles','Consoles','Consolas'),items:[{id:'all',label:L('Todos os consoles','All consoles','Todas las consolas'),icon:'▦',on:view==='all',pick:()=>setView('all')}].concat((rc.systems||[]).map(s=>({id:s.id,label:s.name,icon:'🎮',count:s.count!=null?NF(s.count):null,on:view===s.id,pick:()=>setView(s.id)})))}],document.activeElement)}
 function openSortDrawer(from){
  if(!X.openDrawer)return;
  X.openDrawer(L('Ordem dos jogos','Game order','Orden de los juegos'),()=>[{title:L('Ordenar','Sort','Ordenar'),items:sorts().map(([id,label,icon])=>({id,label,icon,on:sort===id,pick:()=>{sort=id;save('arcade_retro_sort',id);renderMain({kind:'retroadd',id:'filters'})}}))}],from)}

 /* ---------- aba ---------- */
 let token=0;
 const idle=fn=>window.requestIdleCallback?requestIdleCallback(fn,{timeout:120}):setTimeout(fn,16);
 function renderRetro(box){
  if(!rc.systems){box.append(shelf(L('Emulação','Emulation','Emulación'),L('carregando…','loading…','cargando…'),[]));loadSystems().then(()=>{if(live())renderMain()});return}
  renderBar();
  const my=++token,alive=()=>my===token&&box.isConnected;
  if(view!=='all'&&sysOf(view))return renderSystem(box,sysOf(view),alive);
  const head=el('div','port-section','<h2>🕹 '+L('Jogos por console','Games by console','Juegos por consola')+'</h2><span>'+rc.systems.length+L(' consoles',' systems',' consolas')+'</span>');
  const SHOW=30;
  const fill=(s,sec)=>{
   if(sec.dataset.state)return;sec.dataset.state='loading';
   const row=sec.querySelector('.row'),meta=sec.querySelector('h2 small');
   fetchList(s.id,SHOW,sort).then(r=>{
    if(!alive())return;
    if(r.state!=='ready'){meta.textContent=r.error||L('não foi possível carregar','could not load','no se pudo cargar');sec.dataset.state='';return}
    meta.textContent=J(r.total)+' · '+sortName().toLowerCase();
    const fr=document.createDocumentFragment();(r.games||[]).forEach(g=>fr.append(retroTile(Object.assign({sys:s.id},g))));
    if(r.total>SHOW)fr.append(toolTile('rv-'+s.id,'→',L('Ver todos os ','See all ','Ver los ')+NF(r.total),hubSys(s)?.colors,()=>setView(s.id)));
    row.classList.remove('port-row-pending');row.append(fr);sec.dataset.state='ready';
    const f=document.activeElement;if(!f||f===document.body||!box.contains(f)){const t=box.querySelector('[data-kind="retro"]');if(t&&!$('#hero').contains(f)&&my===token&&box.querySelectorAll('[data-kind="retro"]').length<=SHOW+1){t.focus({preventScroll:true});heroFor(t)}}
   }).catch(e=>{meta.textContent=e.message;sec.dataset.state=''})};
  const io=new IntersectionObserver(es=>{for(const e of es)if(e.isIntersecting){io.unobserve(e.target);const s=sysOf(e.target.dataset.sys);if(s&&alive())fill(s,e.target)}},{rootMargin:'900px 0px'});
  rc.systems.forEach((s,i)=>{
   const sec=shelf(sysTitle(s),s.count!=null?J(s.count):L('carregando…','loading…','cargando…'),[]);sec.dataset.sys=s.id;
   sec.querySelector('.row').classList.add('port-row-pending');
   if(i===0)sec.prepend(head);
   box.append(sec);
   if(i<2)fill(s,sec);else io.observe(sec)});
 }
 /* Um console inteiro: prateleiras de 60 (mais conhecidos), por letra (A–Z) ou por ano. Entra aos poucos, sem travar. */
 function renderSystem(box,s,alive){
  const sec0=shelf(sysTitle(s),L('carregando a lista…','loading the list…','cargando la lista…'),[toolTile('rv-back','←',L('Todos os consoles','All consoles','Todas las consolas'),['#34343c','#19191e'],()=>setView('all'))]);box.append(sec0);
  fetchList(s.id,0,sort).then(r=>{
   if(!alive())return;
   const meta=sec0.querySelector('h2 small');
   if(r.state!=='ready'){meta.textContent=r.error||L('não foi possível carregar','could not load','no se pudo cargar');return}
   meta.textContent=J(r.total)+' · '+sortName().toLowerCase()+L(' · Esc volta',' · Esc goes back',' · Esc vuelve');
   const games=(r.games||[]).map(g=>Object.assign({sys:s.id},g)),groups=[];
   if(sort==='az'){const m=new Map();for(const g of games){let L=(g.t[0]||'#').toUpperCase().normalize('NFD').replace(/[̀-ͯ]/g,'');if(!/[A-Z]/.test(L))L='#';if(!m.has(L))m.set(L,[]);m.get(L).push(g)}for(const [L,l] of m)groups.push([L,l])}
   else if(sort==='old'||sort==='new'){const m=new Map();for(const g of games){const k=g.y||L('Sem ano','No year','Sin año');if(!m.has(k))m.set(k,[]);m.get(k).push(g)}for(const [k,l] of m)groups.push([k,l])}
   else for(let i=0;i<games.length;i+=60)groups.push([i===0?'★ '+L('Mais conhecidos','Best known','Más conocidos'):NF(i+1)+'–'+NF(Math.min(games.length,i+60)),games.slice(i,i+60)]);
   const jobs=[];
   groups.forEach(([title,l],i)=>{const sec=shelf(esc(title),J(l.length),[]),row=sec.querySelector('.row');
    const first=i<2?14:0;l.slice(0,first).forEach(g=>row.append(retroTile(g)));if(l.length>first){row.classList.add('port-row-pending');jobs.push({row,l,pos:first})}box.append(sec)});
   const first=box.querySelector('[data-kind="retro"]');if(first&&!$('#hero').contains(document.activeElement)){first.focus({preventScroll:true});heroFor(first)}
   const pump=()=>{if(!alive())return;const t0=performance.now();
    while(jobs.length&&performance.now()-t0<10){const j=jobs[0],end=Math.min(j.l.length,j.pos+20),fr=document.createDocumentFragment();for(;j.pos<end;j.pos++)fr.append(retroTile(j.l[j.pos]));j.row.append(fr);if(j.pos>=j.l.length){j.row.classList.remove('port-row-pending');jobs.shift()}}
    if(jobs.length)idle(pump)};
   if(jobs.length)idle(pump);
  }).catch(e=>{sec0.querySelector('h2 small').textContent=e.message});
 }

 /* ---------- painel de cima ---------- */
 function hero(d){
  if(d.kind==='retroadd'){
   if(d.id==='rv-sys'||String(d.id).startsWith('rv-')&&sysOf(String(d.id).slice(3))){const s=sysOf(String(d.id).slice(3))||(view!=='all'?sysOf(view):null);
    return{title:s?s.name:'Escolher console',meta:'Emulação',desc:s?'Mostra todos os jogos deste console numa tela só, organizados.':'Escolha um console para ver todos os jogos dele.',chips:s&&s.count!=null?'<b>'+s.count.toLocaleString('pt-BR')+' jogos</b>':'',cta:s?'Ver todos':'Escolher',ghost:'🎮',colors:hubSys(s)?.colors}}
   if(d.id==='rv-all'||d.id==='rv-back')return{title:'Todos os consoles',meta:'Emulação',desc:'Os jogos de cada console, dos mais conhecidos aos mais raros.',chips:'<b>'+(rc.systems||[]).length+' consoles</b>',cta:'Abrir',ghost:'▦'};
   return{title:'Ordem dos jogos',meta:'Emulação',desc:'Mais conhecidos, A–Z, mais antigos ou mais novos.',chips:'<b>'+esc(SORTS.find(x=>x[0]===sort)[1])+'</b>',cta:'Escolher',ghost:'⇅'}}
  const g=rc.byKey.get(d.id)||{},s=sysOf(g.sys),hs=hubSys(s),lib=g.t?libGame(g):null;
  return{title:g.t||'Jogo',
   logo:g.c?img(g.sys,g.c,'logo'):'',
   metaHtml:'<span class="hx-tags">'+(s?'<b class="solid">'+esc(hs?.short||s.name)+'</b>':'')+(g.y?'<b>'+esc(g.y)+'</b>':'')+(g.g?'<b>'+esc(g.g)+'</b>':'')+(lib?'<b class="hot">✓ '+L('Na sua biblioteca','In your library','En tu biblioteca')+'</b>':'')+'</span>',
   descHtml:(g.d?L('De ','By ','De ')+'<b>'+esc(g.d)+'</b>':'')+(g.p&&g.p!==g.d?(g.d?' · ':'')+L('Publicado por ','Published by ','Publicado por ')+'<b>'+esc(g.p)+'</b>':''),
   sub:'',ghost:hs?.short||'',colors:hs?.colors,
   chips:(g.u?'<b>👥 '+esc(g.u)+(g.u==='1'?L(' jogador',' player',' jugador'):L(' jogadores',' players',' jugadores'))+'</b>':'')+(g.r?'<b title="'+esc(g.r)+'">🌎 '+(g.r.split(',').length>3?g.r.split(',').length+L(' regiões',' regions',' regiones'):esc(g.r))+'</b>':''),
   cta:lib?'▶ '+L('JOGAR','PLAY','JUGAR'):L('ADICIONAR','ADD','AÑADIR'),ctaCls:lib?'play':'install',libId:lib?lib.id:'',
   media:g.c?{kind:'art',url:img(g.sys,g.c,'snap'),system:hs?.id}:hs?{kind:'system',id:hs.id}:null}}
 /* Botão principal igual ao INSTALAR dos Ports: JOGAR se já tem; senão ADICIONAR (a sua cópia vai para a Biblioteca) */
 function addCopy(g){const hs=hubSys(sysOf(g.sys));if(hs)selectedSystem=hs.id;openPicker();toast(L('Escolha o arquivo do seu ','Pick the file of your ','Elige el archivo de tu ')+g.t)}
 const videos=g=>bridgeRequest('/open-url',{url:'https://www.youtube.com/results?search_query='+enc(g.t+' '+(hubSys(sysOf(g.sys))?.name||sysOf(g.sys)?.name||'')+' gameplay')}).catch(e=>toast(e.message));
 function primary(key){const g=rc.byKey.get(key);if(!g)return;const lib=libGame(g);if(lib)launchGame(lib,pinnedPortEl()||lastEl);else addCopy(g)}
 /* ▾ ao lado do botão: as outras opções do jogo */
 function menu(key,from){const g=rc.byKey.get(key);if(!g||!X.openDrawer)return;const lib=libGame(g);
  X.openDrawer(g.t,()=>[{title:L('Opções','Options','Opciones'),items:[
   lib?{id:'play',label:L('Jogar','Play','Jugar'),icon:'▶',pick:()=>launchGame(lib)}:{id:'add',label:L('Adicionar minha cópia','Add my copy','Añadir mi copia'),icon:'＋',pick:()=>setTimeout(()=>addCopy(g),0)},
   ...(configuredDownloadSource()?[{id:'downloads',label:L('Opções de download','Download options','Opciones de descarga'),icon:'↓',pick:()=>setTimeout(()=>openGame(key,true),0)}]:[]),
   {id:'vid',label:L('Ver vídeos do jogo','Watch game videos','Ver vídeos del juego'),icon:'▶',pick:()=>videos(g)},
   {id:'sys',label:L('Todos os jogos de ','All games for ','Todos los juegos de ')+(sysOf(g.sys)?.name||''),icon:'🎮',pick:()=>setView(g.sys)}]}],from)}
 function heroClick(d){if(d.kind==='retroadd'){lastEl?.click();return}primary(d.id)}

 function registerDownloadedGame(g,file){
  const system=hubSys(sysOf(g.sys));
  if(!system)return null;
  const path=file.path.toLowerCase();
  const existing=customGames.find(entry=>entry.system===system.id&&entry.folderPath?.toLowerCase()===path);
  if(existing)return existing;
  const game={id:'local_'+system.id+'_'+simpleHash(path),system:system.id,title:g.t,genre:g.g||'Arquivo local',
   year:g.y||'Biblioteca local',symbol:'🎮',colors:system.colors||['#425c86','#17243e'],fileName:file.filename,
   folderPath:file.path,absolutePath:true,format:(file.filename.match(/\.([^.]+)$/)?.[1]||'').toLowerCase(),folderScan:true,bridgeLaunch:true,custom:true};
  const updated=[...customGames,game];
  localStorage.setItem('arcade_custom_games',JSON.stringify(updated));
  customGames=updated;
  rebuildGames();
  if(tab==='games')renderMain();
  return game;
 }

 let refreshDownloadedGame=null;
 /* Janela "Baixar" antes de começar (como a do Steam): capa, nome, tamanho, opções e para onde vai, com o espaço livre do disco */
 function confirmDownload(option,g,portId){
  return new Promise(resolve=>{
   const pref=(k,d)=>{try{const v=localStorage.getItem(k);return v===null?d:v==='1'}catch{return d}};
   const info=[option.description,option.edition].filter(Boolean).join(' · ');
   const size=(info.match(/(\d+(?:[.,]\d+)?\s?(?:GiB|MiB|KiB|GB|MB|KB))/i)||[])[1]||'';
   const fmt=((info.match(/\b(ISO|CHD|CSO|ZSO|RVZ|WBFS|ZIP|7Z|RAR|PKG|NSP|XCI|BIN)\b/i)||[])[1]||'').toUpperCase();
   const name=g?.t||option.title||'';
   const d=el('dialog','mimic-install-dialog');
   d.innerHTML='<form method="dialog"><header><h3></h3><button type="button" class="mid-x" aria-label="'+L('Fechar','Close','Cerrar')+'">×</button></header>'+
    '<div class="mid-game"><div class="mid-cover"><img alt=""><span></span></div><div class="mid-name"><b></b><small></small></div><strong class="mid-size"></strong></div>'+
    '<div class="mid-opts"><label><input type="checkbox" data-k="mimic_dl_open"> <span></span></label>'+(portId?'':'<label><input type="checkbox" data-k="mimic_dl_lib"> <span></span></label>')+'</div>'+
    '<h4></h4><div class="mid-dest"><span class="mid-drive">💾</span><div><b class="mid-folder">…</b><small class="mid-free"></small></div><button type="button" class="secondary mid-open"></button></div>'+
    '<footer><button type="submit" class="primary mid-go"></button><button type="button" class="secondary mid-cancel"></button></footer></form>';
   const q=s=>d.querySelector(s);
   q('h3').textContent=L('Baixar','Download','Descargar');
   q('.mid-name b').textContent=name;q('.mid-name small').textContent=[option.edition,option.source||option.provider].filter(Boolean).join(' · ');
   q('.mid-size').textContent=size;q('.mid-cover span').textContent=fmt||'⬇';
   const img=q('.mid-cover img');img.onload=()=>q('.mid-cover').classList.add('has');img.onerror=()=>img.remove();
   if(g?.sys&&name)img.src='/cover?system='+encodeURIComponent(g.sys)+'&name='+encodeURIComponent(g.c||name);
   const o=q('[data-k="mimic_dl_open"]');o.checked=pref('mimic_dl_open',true);o.nextElementSibling.textContent=L('Mostrar a página Downloads ao começar','Show the Downloads page when it starts','Mostrar la página Descargas al empezar');
   const lb=q('[data-k="mimic_dl_lib"]');if(lb){lb.checked=pref('mimic_dl_lib',true);lb.nextElementSibling.textContent=L('Adicionar à biblioteca ao terminar','Add to the library when done','Añadir a la biblioteca al terminar')}
   q('h4').textContent=L('LOCAL DE INSTALAÇÃO:','INSTALL LOCATION:','UBICACIÓN DE INSTALACIÓN:');
   q('.mid-open').textContent=L('Alterar local…','Change location…','Cambiar ubicación…');
   q('.mid-go').textContent=L('Baixar','Download','Descargar');q('.mid-cancel').textContent=L('Cancelar','Cancel','Cancelar');
   const gb=n=>n>=1073741824?(n/1073741824).toFixed(2).replace('.',',')+' GB':(n/1048576).toFixed(0)+' MB';
   /* local de instalação: a pasta padrão do console (dentro do mimic) ou outra que o jogador escolher */
   let chosen='';
   const showDest=folder=>bridgeRequest('/emucat/downloads/destination',{system:g?.sys||'',edition:option.edition||'',portId:portId||'',folder}).then(r=>{
    q('.mid-folder').textContent=r.display||r.folder;q('.mid-folder').title=r.folder;
    q('.mid-free').textContent=(r.drive?r.drive+' · ':'')+(r.free>=0?gb(r.free)+' '+L('livres','free','libres'):'')+(folder?' · '+L('escolhido por você','chosen by you','elegido por ti'):'');
   }).catch(e=>{q('.mid-folder').textContent=e.message;chosen=''});
   showDest('');
   q('.mid-open').onclick=async e=>{const b=e.currentTarget;if(b.disabled)return;b.disabled=true;
    try{const p=await bridgeRequest('/pick',{kind:'folder',title:L('Local de instalação','Install location','Ubicación de instalación'),start:q('.mid-folder').title||''});
     if(p?.path){chosen=p.path;await showDest(chosen)}}
    catch(x){toast(x.message)}
    finally{b.disabled=false;if(d.open)q('.mid-go').focus()}};   /* cancelar o seletor só fecha ele: a janela Baixar continua usável */
   let done=false;
   const finish=v=>{if(done)return;done=true;if(v){for(const c of d.querySelectorAll('[data-k]'))try{localStorage.setItem(c.dataset.k,c.checked?'1':'0')}catch{}}
    d.close();d.remove();resolve(v?{openPage:o.checked,addLib:lb?lb.checked:false,folder:chosen}:null)};
   q('form').onsubmit=e=>{e.preventDefault();finish(true)};
   q('.mid-x').onclick=q('.mid-cancel').onclick=()=>finish(false);
   d.addEventListener('cancel',e=>{e.preventDefault();finish(false)});
   d.onkeydown=e=>{if(e.key==='Escape')e.stopPropagation()};
   document.body.append(d);d.showModal();setTimeout(()=>q('.mid-go').focus(),30);
  });
 }
 async function downloadGameFile(option,action,feedback,g,portId){
  if(action.disabled)return;
  const choice=await confirmDownload(option,g,portId);if(!choice)return;
  action.disabled=true;
  const bar=el('progress','');bar.max=100;
  bar.setAttribute('aria-label',L('Progresso do download','Download progress','Progreso de descarga'));
  const message=el('p','hx-note');message.setAttribute('role','status');
  feedback.replaceChildren(bar,message);
  const mib=n=>(n/1048576).toFixed(1)+' MB';
  const label=action.textContent;
  try{
   const data={url:option.url,system:g.sys,title:g.t,edition:option.edition,portId};
   if(choice.folder)data.folder=choice.folder;   /* "Alterar local…" na janela Baixar */
   /* efeito no botão: fica vermelho, brilho passando e a seta "caindo" enquanto o download começa */
   action.classList.add('dl-launch');action.innerHTML='<span class="dl-arrow" aria-hidden="true">↓</span> '+L('Iniciando…','Starting…','Iniciando…');
   let progress=await bridgeRequest('/emucat/downloads/start',data);
   await new Promise(r=>setTimeout(r,700));   /* deixa o jogador ver o efeito antes de trocar de tela */
   action.classList.remove('dl-launch');action.textContent=label;
   /* como nos screenshots: o jogador acompanha o download na página Downloads da barra lateral (este laço continua aqui e registra o jogo no fim) */
   toast(L('Baixando ','Downloading ','Descargando ')+(g.t||progress.filename||'')+'…');
   if(choice.openPage){   /* sem a página Downloads, a caixa fica aberta e o progresso aparece no próprio cartão */
    document.querySelector('dialog.mimic-download-picker[open]')?.close();
    for(const id of ['#hxRetroModal','#hxPortModal'])document.querySelector(id)?.classList.remove('open');
   }
   window.MimicDownloads?.started();
   if(choice.openPage&&window.MimicPages?.has('downloads')&&typeof goTab==='function')goTab('downloads');
   for(;;){
    if(progress.state==='done'){
     toast('✓ '+(g.t||progress.filename||'')+L(' baixado.',' downloaded.',' descargado.'));
     bar.value=100;
     message.textContent=L('Salvo em ','Saved in ','Guardado en ')+progress.folder+': '+progress.filename;
     const reveal=el('button','secondary');
     reveal.type='button';
     reveal.textContent=L('Mostrar na pasta','Show in folder','Mostrar en carpeta');
     reveal.onclick=()=>bridgeRequest('/emucat/downloads/reveal',data).catch(error=>toast(error.message));
     feedback.append(reveal);
     const file={...progress,path:progress.folder.replace(/[\\/]$/,'')+'\\'+progress.filename};
     if(!portId&&choice.addLib)try{
      const installed=registerDownloadedGame(g,file);
      refreshDownloadedGame?.(g,file,installed);
     }catch(error){toast(error.message)}
     break;
    }
    if(progress.state==='cancelled'){bar.hidden=true;message.textContent=L('Download cancelado.','Download cancelled.','Descarga cancelada.');toast(L('Download cancelado: ','Download cancelled: ','Descarga cancelada: ')+(g.t||''));break}
    if(progress.state==='error'){toast(L('Falha ao baixar ','Download failed: ','Error al descargar ')+(g.t||'')+': '+(progress.error||''));throw Error(progress.error||L('Falha no download.','Download failed.','Error de descarga.'))}
    if(progress.state==='downloading'){
     if(progress.total>0)bar.value=Math.min(100,progress.bytes/progress.total*100);
     message.textContent=mib(progress.bytes)+(progress.total>0?' / '+mib(progress.total):'');
    }else message.textContent=L('Preparando o download…','Preparing download…','Preparando la descarga…');
    await new Promise(resolve=>setTimeout(resolve,750));
    progress=await bridgeRequest('/emucat/downloads/status',data);
   }
  }catch(error){bar.hidden=true;message.textContent=error.message;action.classList.remove('dl-launch');action.textContent=label}
  finally{action.disabled=false;window.MimicDownloads?.refresh()}
 }

 function showDownloads(g,token){
  const pane=$('#hxRetroDownloads');
  renderDownloads(pane,()=>g,()=>token===pageToken&&$('#hxRetroModal').classList.contains('open'));
 }

 const downloadLookups=new Map();
 window.addEventListener('arcade-download-source-change',()=>downloadLookups.clear());
 function lookupDownloadOptions(source,g,refresh=false){
  const key=JSON.stringify([source,g.sys,g.t]);
  const now=Date.now(),previous=downloadLookups.get(key);
  if(!refresh&&previous&&(previous.expires===null||previous.expires>now))return previous.request;
  for(const [id,entry] of downloadLookups)if(entry.expires!==null&&entry.expires<=now)downloadLookups.delete(id);
  const entry={expires:null,request:null};
  entry.request=bridgeRequest('/emucat/downloads',{source,sys:g.sys,title:g.t,refresh}).then(
   result=>{entry.expires=Date.now()+60000;return result},
   error=>{if(downloadLookups.get(key)===entry)downloadLookups.delete(key);throw error}
  );
  downloadLookups.set(key,entry);
  return entry.request;
 }

 function prefetchDownloads(g){
  const source=configuredDownloadSource();
  if(source&&g?.sys&&g.t)lookupDownloadOptions(source,g).catch(()=>{});
 }

 async function portDownloadGame(p){
  if(!p?.game||!p.system)return null;
  const systems=await loadSystems();
  const system=systems.find(s=>s.hub===p.system)||systems.find(s=>s.id===p.system);
  return system?{t:p.game,sys:system.id}:null;
 }

 function prefetchPortDownloads(p){
  if(configuredDownloadSource())portDownloadGame(p).then(prefetchDownloads).catch(()=>{});
 }

 function showPortDownloads(p,pane,isOpen){
  renderDownloads(pane,()=>portDownloadGame(p),isOpen,p);
 }

 function downloadCategory(option){
  const normalize=value=>String(value||'').normalize('NFD').replace(/\p{M}/gu,'').toLowerCase();
  const title=normalize(option.title);
  const fields=[option.description,option.edition].map(normalize).map(value=>title&&value.startsWith(title)?value.slice(title.length).trim():value.trim());
  const has=pattern=>fields.some(value=>pattern.test(value));
  const update=has(/\b(?:updates?|atualizac(?:ao|oes)|actualizaci(?:on|ones)|patch(?:es)?|tu\s*\d+)\b/);
  const dlc=has(/\b(?:dlcs?|add[- ]ons?|expans(?:ao|oes|ion|ions|iones))\b/);
  const base=has(/^(?:base(?:\s+game)?|game(?:\s+base)?|jogo(?:\s+base)?|juego(?:\s+base)?)(?=\s*[:·+–—-]|\s*\(|\s+(?:v\d|\d+\.\d)|$)/);
  if(base&&(update||dlc)||update&&dlc)return 'bundle';
  if(update)return 'update';
  if(dlc)return 'dlc';
  if(has(/\b(?:demo|trial|prototype|prototipo|beta|sample|bonus\s+disc|disco\s+bonus|soundtrack|ost|manual)\b/))return 'extra';
  if(has(/\b(?:rev(?:ision)?\.?\s*\d|v(?:er(?:sion|sao)?)?\.?\s*\d+(?:\.\d+)+|deluxe|collector.s|limited edition|special edition|goty|game of the year|disc\s*\d|disco\s*\d)\b/))return 'edition';
  if(base||!fields[0]||/^[([]/.test(fields[0]))return 'base';
  return 'other';
 }

 function renderDownloads(pane,getGame,isOpen,port,refresh=false){
  const source=configuredDownloadSource();if(!source)return;
  const existing=pane.querySelector('dialog');
  if(!refresh&&existing&&pane.dataset.downloadLoaded){
   if(!existing.open)existing.showModal();
   return;
  }
  const dialog=existing||el('dialog','mimic-download-picker');
  const previousQuery=dialog.querySelector('input')?.value||'';
  const previousSource=dialog.querySelector('select')?.value||'';
  pane.dataset.downloadLoaded='true';
  pane.hidden=false;
  if(!existing)pane.replaceChildren(dialog);
  dialog.setAttribute('aria-labelledby',pane.id+'-title');
  dialog.onkeydown=e=>{if(e.key==='Escape')e.stopPropagation()};
  dialog.onclick=e=>{if(e.target===dialog){const a=dialog.getBoundingClientRect();if(e.clientX<a.left||e.clientX>a.right||e.clientY<a.top||e.clientY>a.bottom)dialog.close()}};
  const header=el('header','download-picker-head');
  const heading=el('h3','',L('Opções de download','Download options','Opciones de descarga'));
  heading.id=pane.id+'-title';
  const subtitle=el('p','');
  subtitle.textContent=port?port.game:'';
  const close=el('button','secondary download-picker-close','×');
  close.type='button';
  close.setAttribute('aria-label',L('Fechar','Close','Cerrar'));
  close.onclick=()=>dialog.close();
  header.append(heading,subtitle,close);

  const controls=el('div','download-picker-filters');
  const search=el('input','');
  search.type='search';
  search.value=previousQuery;
  search.placeholder=L('Buscar edição ou arquivo','Search editions or files','Buscar edición o archivo');
  search.setAttribute('aria-label',search.placeholder);
  const sources=el('select','');
  sources.setAttribute('aria-label',L('Filtrar por fonte','Filter by source','Filtrar por fuente'));
  const refreshButton=el('button','secondary',L('Atualizar links','Refresh links','Actualizar enlaces'));
  refreshButton.type='button';
  refreshButton.disabled=true;
  refreshButton.onclick=()=>renderDownloads(pane,getGame,isOpen,port,true);
  controls.append(search,sources,refreshButton);
  const body=el('div','download-picker-body');
  const status=el('p','hx-note');status.setAttribute('role','status');
  const count=el('p','download-picker-count');count.setAttribute('aria-live','polite');
  const list=el('div','download-picker-list');
  body.append(controls,status,count,list);
  dialog.replaceChildren(header,body);
  if(port?.needs){
   const requirement=el('p','hx-note download-picker-requirement');
   requirement.textContent=port.needs;
   body.prepend(requirement);
  }
  if(port){
   const folder=el('button','secondary',L('Abrir pasta do port','Open port download folder','Abrir carpeta del port'));
   folder.type='button';
   folder.onclick=()=>bridgeRequest('/emucat/downloads/port-folder',{portId:port.id}).catch(error=>toast(error.message));
   body.insertBefore(folder,controls);
  }
  if(!dialog.open)dialog.showModal();
  const current=()=>isOpen()&&dialog.firstChild===header&&dialog.isConnected&&configuredDownloadSource()===source;
  async function load(){
   status.textContent=L('Carregando links…','Loading links…','Cargando enlaces…');
   try{
    const g=await getGame();
    if(!current())return;
    if(g&&!port)subtitle.textContent=g.t;
    if(!g){status.textContent=L('A fonte não cobre este console.','The source does not cover this system.','La fuente no cubre esta consola.');delete pane.dataset.downloadLoaded;return}
    const result=await lookupDownloadOptions(source,g,refresh);
    if(!current())return;
    if(!result.supported){status.textContent=L('A fonte não cobre este console.','The source does not cover this system.','La fuente no cubre esta consola.');return}
    const groups=new Map();
    for(const option of result.options||[]){
     if(!option || !option.url)continue;
     const key=JSON.stringify([option.title,option.source,option.edition]);
     if(!groups.has(key))groups.set(key,new Map());
     const packages=groups.get(key);
     const description=option.description||'';
     if(!packages.has(description))packages.set(description,new Map());
     const providers=packages.get(description);
     if(!providers.has(option.url))providers.set(option.url,option);
    }
    if(!groups.size){status.textContent=L('Nenhuma opção encontrada para este título e console.','No options found for this title and system.','No se encontraron opciones para este título y consola.');return}
    if((result.options||[]).some(option=>{
     try{
      const url=new URL(option.url);
      return url.protocol==='https:'&&(url.hostname==='archive.org'||url.hostname.endsWith('.archive.org'));
     }catch{return false}
    })){
     const account=el('section','retro-archive-account');
     account.innerHTML='<div class="retro-archive-head"><span class="retro-archive-icon" aria-hidden="true">🏛︎</span><div><strong></strong><p></p></div><button type="button" class="retro-archive-email retro-archive-verify"></button></div>'+
      '<button type="button" class="retro-archive-google"><svg viewBox="0 0 48 48" width="20" height="20" aria-hidden="true"><path fill="#EA4335" d="M24 9.5c3.5 0 6.6 1.2 9.1 3.6l6.8-6.8C35.8 2.4 30.3 0 24 0 14.6 0 6.6 5.4 2.6 13.2l7.9 6.2C12.4 13.6 17.7 9.5 24 9.5z"/><path fill="#4285F4" d="M46.1 24.5c0-1.6-.1-3.1-.4-4.5H24v9h12.4c-.5 2.9-2.2 5.3-4.6 6.9l7.4 5.8c4.3-4 6.9-9.9 6.9-17.2z"/><path fill="#FBBC05" d="M10.5 28.6c-.5-1.4-.8-3-.8-4.6s.3-3.2.8-4.6l-7.9-6.2C.9 16.6 0 20.2 0 24s.9 7.4 2.6 10.8l7.9-6.2z"/><path fill="#34A853" d="M24 48c6.5 0 11.9-2.1 15.9-5.8l-7.9-5.8c-2.1 1.4-4.8 2.3-8.5 2.3-6.3 0-11.6-6-13.5-10.1l-7.9 6.2C6.6 42.6 14.6 48 24 48z"/></svg><span></span></button>'+
      '<div class="retro-archive-divider"></div><button type="button" class="retro-archive-email"></button><p class="retro-archive-status" role="status" hidden></p>';
     account.querySelector('strong').textContent=L('Conecte sua conta do Internet Archive','Connect your Internet Archive account','Conecta tu cuenta de Internet Archive');
     account.querySelector('.retro-archive-head p').textContent=L('Use sua conta para baixar arquivos restritos. A sessão fica no navegador padrão.','Use your account to download restricted files. Your default browser keeps the session.','Usa tu cuenta para descargar archivos restringidos. La sesión se guarda en el navegador predeterminado.');
     account.querySelector('.retro-archive-google span').textContent=L('Continuar com o Google','Continue with Google','Continuar con Google');
     account.querySelector('.retro-archive-divider').textContent=L('OU','OR','O');
     const email=account.querySelector('.retro-archive-account > .retro-archive-email');
     email.textContent=L('Entrar com e-mail e senha','Sign in with email and password','Entrar con correo y contraseña');
     const verify=account.querySelector('.retro-archive-verify');
     verify.textContent=L('Verificar sessão','Verify session','Verificar sesión');
     const google=account.querySelector('.retro-archive-google');
     const feedback=account.querySelector('[role="status"]');
     const drawLogin=async state=>{
      if(!current())return;
      account.classList.toggle('archive-confirmed',!!state.confirmed);
      if(state.confirmed){
       account.querySelector('strong').textContent=L('Conta do Internet Archive conectada','Internet Archive account connected','Cuenta de Internet Archive conectada');
       account.querySelector('.retro-archive-head p').textContent=L('A sessão confirmada fica salva no navegador padrão.','Your confirmed session stays in the default browser.','La sesión confirmada queda guardada en el navegador predeterminado.');
       account.querySelector('.retro-archive-icon').textContent='✓';
      }
      google.disabled=email.disabled=verify.disabled=state.waiting;
      feedback.hidden=!state.waiting&&!state.error;
      feedback.textContent=state.waiting?L('Aguardando o login na janelinha…','Waiting for sign-in…','Esperando el inicio de sesión…'):(state.error||'');
      if(state.waiting){
       try{
        await new Promise(resolve=>setTimeout(resolve,900));
        if(current())await drawLogin(await bridgeRequest('/emucat/downloads/archive-login/status',{}));
       }catch(error){if(current()){google.disabled=email.disabled=verify.disabled=false;feedback.textContent=error.message}}
      }
     };
     const openLogin=async()=>{
      google.disabled=email.disabled=verify.disabled=true;
      try{
       await drawLogin(await bridgeRequest('/emucat/downloads/archive-login',{}));
      }catch(error){google.disabled=email.disabled=verify.disabled=false;toast(error.message)}
     };
     google.onclick=openLogin;
     email.onclick=openLogin;
     verify.onclick=openLogin;
     controls.before(account);   /* barra compacta no topo da caixa, acima da busca */
     bridgeRequest('/emucat/downloads/archive-login/status',{}).then(drawLogin).catch(()=>{});
    }
    const titles=[...groups.values()].map(packages=>packages.values().next().value.values().next().value.title);
    const onlyNonUs=port&&g.sys==='n64'&&/\bamericana\b/i.test(port.needs||'')&&titles.every(title=>/\s[ej]$/i.test(title||''));
    status.textContent=onlyNonUs
     ?L('A fonte tem edições europeias ou japonesas. Este port exige a edição americana.',
        'The source has European or Japanese editions. This port requires the US edition.',
        'La fuente tiene ediciones europeas o japonesas. Este port requiere la edición estadounidense.')
     :result.truncated?L('Mostrando as primeiras 250 opções.','Showing the first 250 options.','Mostrando las primeras 250 opciones.'):'';
    if(result.refreshFailed)status.textContent+=' '+L('A fonte está indisponível. Exibindo os links salvos.','The source is unavailable. Showing saved links.','La fuente no está disponible. Mostrando enlaces guardados.');
    const rows=[];
    const sections=new Map();
    const names=new Set();
    const normalize=value=>value.normalize('NFD').replace(/\p{M}/gu,'').toLowerCase();
    for(const packages of groups.values()){
     for(const [description, providers] of packages){
      const first=providers.values().next().value;
      const sourceName=first.source||first.provider||'';
      if(sourceName)names.add(sourceName);
      /* cartão: selo do formato, região/idiomas em destaque, tamanho e fonte em chips, botão sempre visível */
      const item=el('details','download-picker-edition');item.open=true;
      const label=el('summary','download-picker-option');label.onclick=e=>e.preventDefault();
      const info=[description,first.edition].filter(Boolean).join(' · ');
      const fmt=(info.match(/\b(ISO|CHD|CSO|ZSO|RVZ|WBFS|GCZ|ZIP|7Z|RAR|PKG|NSP|XCI|BIN|CUE|ELF|APK)\b/i)||[])[1];
      const size=(info.match(/(\d+(?:[.,]\d+)?\s?(?:GiB|MiB|KiB|GB|MB|KB))/i)||[])[1];
      const locked=/requer login|login required|requiere/i.test(info);
      const region=(String(first.edition||'').match(/\(([^)]+)\)/g)||[]).map(x=>x.slice(1,-1).replace(/,(?=\S)/g,', '));
      const rest=String(description||'').split('·').map(x=>x.trim()).filter(x=>x&&!/^(download|requer login.*|iso|chd|zip|7z|rar)$/i.test(x)&&!(size&&x.includes(size))&&!(fmt&&x.toUpperCase()===fmt.toUpperCase()));
      const badge=el('span','download-picker-badge');badge.textContent=fmt?fmt.toUpperCase():'⬇';
      const text=el('div','download-picker-text');
      const caption=el('strong','');
      caption.textContent=region[0]||rest[0]||first.title||g.t;
      const meta=el('span','download-picker-meta');
      const chip=(t,cls)=>{const c=el('span','download-picker-chip'+(cls?' '+cls:''));c.textContent=t;meta.append(c)};
      if(region[1])chip(region.slice(1).join(' · '));
      if(size)chip(size);
      if(sourceName)chip(sourceName);
      for(const r of (region[0]?rest:rest.slice(1)))chip(r);
      if(locked)chip('🔒 '+L('Pede conta do Internet Archive','Needs an Internet Archive account','Requiere cuenta de Internet Archive'),'warn');
      text.append(caption,meta);
      const downloadActions=el('div','download-picker-actions');
      label.append(badge,text,downloadActions);
      item.append(label);
      /* muitas opções no mesmo cartão: os botões descem para uma linha própria, em vez de espremer o nome */
      if(providers.size>2)item.classList.add('many');
      for(const option of providers.values()){
       const action=el('button',option.kind==='file'?'primary':'secondary');
       action.type='button';
       /* "Baixar" só quando o mimic baixa sozinho (vai para Downloads); o resto abre no navegador e diz isso */
       /* vários servidores no mesmo cartão: botão curto com o nome do servidor ("Mediafire ↗"); o texto completo fica na dica */
       const browserLabel=L('Abrir no navegador','Open in browser','Abrir en el navegador');
       action.textContent=option.kind==='file'?L('Baixar','Download','Descargar')+(providers.size>1&&option.provider?' · '+option.provider:'')
        :(providers.size>1&&option.provider?option.provider+' ↗':browserLabel);
       action.title=(option.kind==='file'?'':browserLabel+' · ')+(option.provider||sourceName||'');
       if(option.kind==='file'){
        const feedback=el('div','gp-prog retro-transfer');
        action.onclick=()=>downloadGameFile(option,action,feedback,g,port?.id);
        item.append(feedback);
       }else action.onclick=()=>bridgeRequest('/emucat/downloads/open',{url:option.url}).catch(error=>toast(error.message));
       downloadActions.append(action);
      }
      rows.push({item,sourceName,category:downloadCategory(first),text:normalize([first.title,first.edition,description,sourceName,...[...providers.values()].map(p=>p.provider)].filter(Boolean).join(' '))});
     }
    }
    sources.append(new Option(L('Todas as fontes','All sources','Todas las fuentes'),''));
    for(const name of [...names].sort((a,b)=>a.localeCompare(b)))sources.append(new Option(name,name));
    sources.value=names.has(previousSource)?previousSource:'';
    const apply=()=>{
     const query=normalize(search.value.trim()).split(/\s+/);
     let visible=0;
     const visibleByCategory=new Map();
     for(const row of rows){
      const match=(!sources.value||sources.value===row.sourceName)&&query.every(word=>row.text.includes(word));
      row.item.hidden=!match;
      if(match){visible++;visibleByCategory.set(row.category,(visibleByCategory.get(row.category)||0)+1)}
     }
     for(const [category,section] of sections){
      const total=visibleByCategory.get(category)||0;
      section.node.hidden=!total;
      section.count.textContent=total;
     }
     count.textContent=visible?visible+' '+(visible===1?L('opção','option','opción'):L('opções','options','opciones')):L('Nenhuma opção corresponde aos filtros.','No options match your filters.','Ninguna opción coincide con los filtros.');
    };
    search.oninput=sources.onchange=apply;
    const categories=[
     ['base',L('Jogo base','Base game','Juego base')],
     ['update',L('Atualizações','Updates','Actualizaciones')],
     ['edition',L('Versões e edições','Versions and editions','Versiones y ediciones')],
     ['dlc',L('DLCs e expansões','DLC and expansions','DLC y expansiones')],
     ['bundle',L('Pacotes combinados','Combined packages','Paquetes combinados')],
     ['extra',L('Extras e demos','Extras and demos','Extras y demos')],
     ['other',L('Outros arquivos','Other files','Otros archivos')]
    ];
    for(const [id,title] of categories){
     const entries=rows.filter(row=>row.category===id);
     if(!entries.length)continue;
     const node=el('section','download-picker-category');
     const heading=el('h4','');
     heading.textContent=title;
     const amount=el('span','download-picker-category-count');
     heading.append(amount);
     const items=el('div','download-picker-list');
     items.append(...entries.map(row=>row.item));
     node.append(heading,items);
     sections.set(id,{node,count:amount});
    }
    list.replaceChildren(...[...sections.values()].map(section=>section.node));
    apply();
   }catch(error){
    if(!current())return;
    delete pane.dataset.downloadLoaded;
    status.textContent=error.message;
   }finally{
    refreshButton.disabled=false;
   }
  }
  load();
 }

 /* ---------- página do jogo: mesmo desenho da página dos Ports ---------- */
 function buildModal(){
  if($('#hxRetroModal'))return;
  const m=el('div','modal-backdrop gp-backdrop');m.id='hxRetroModal';
  m.innerHTML='<div class="modal hx-port gp" role="dialog" aria-modal="true" aria-labelledby="hxRetroName">'+
   '<button class="gp-back" type="button" id="hxRetroClose"><svg class="hi" viewBox="0 0 24 24" aria-hidden="true"><path d="M14.5 5.5 8 12l6.5 6.5"/></svg>'+L('Voltar','Back','Volver')+'</button>'+
   '<header class="gp-hero"><img id="hxRetroHeroImg" alt=""><div class="gp-shade"></div><div class="hero gp-shared-hero" id="hxRetroSharedHero"></div></header>'+
   '<h2 id="hxRetroName" class="hx-sr-only"></h2>'+
   '<div class="gp-body"><div class="gp-main"><div class="hx-row gp-retro-tools" id="hxRetroActions"></div><p class="hx-note" id="hxRetroStatus"></p><div id="hxRetroDownloads" class="download-picker-host" hidden></div><div id="hxRetroMedia"></div><div id="hxRetroVersions"></div><div id="hxRetroMore"></div><p class="hx-note gp-credit" id="hxRetroCredit">'+L('Dados','Data','Datos')+': libretro-database (CC BY-SA 4.0) · '+L('Imagens','Images','Imágenes')+': libretro-thumbnails. </p></div>'+
   '<aside class="gp-side"><section class="gp-card"><h3>'+L('Como jogar','How to play','Cómo jugar')+'</h3><ul class="gp-check" id="hxRetroCheck"></ul></section><section class="gp-card"><h3>'+L('Ficha','Details','Ficha')+'</h3><dl class="gp-facts" id="hxRetroFacts"></dl></section></aside></div></div>';
  document.body.append(m);
  $('#hxRetroClose').onclick=closeGame;m.addEventListener('click',e=>{if(e.target===m)closeGame()});
  document.addEventListener('click',e=>{if(!m.classList.contains('open')||e.target.closest('#hxRetroModal,.modal-backdrop'))return;m.classList.remove('open')},true);
 }
 window.addEventListener('arcade-download-source-change',()=>{
  const action=$('#hxRetroDownloadAction'),pane=$('#hxRetroDownloads');
  if(action)action.hidden=!configuredDownloadSource();
  if(pane){pane.hidden=true;pane.replaceChildren()}
 });
 function closeGame(){pageToken++;$('#hxRetroModal')?.classList.remove('open');if(tab==='retro'){renderMain(null,true);return}backToTop()}   /* volta ao topo da página, na primeira opção */
 const setImg=(i,src,ok,bad)=>{i.hidden=true;i.onload=()=>{i.hidden=false;ok&&ok()};i.onerror=()=>{i.hidden=true;bad&&bad()};i.removeAttribute('src');if(src)i.src=src};
 let pageToken=0;
 function openLibrary(game,cover){
  const title=niceTitle(game.title)||game.title;
  return openGame(null,false,{game,cover,entry:{sys:game.system,id:game.id,t:title,c:title,y:game.year,g:game.genre}});
 }
 async function openGame(key,openDownloads,local){
  buildModal();const my=++pageToken;
  refreshDownloadedGame=null;
  let g=local?.entry||rc.byKey.get(key);if(!g)return;
  prefetchDownloads(g);
  const s=sysOf(g.sys),hs=hubSys(s)||(local?sysById(g.sys):null),m=$('#hxRetroModal');
  /* limpa tudo antes (nada do jogo anterior fica na tela) */
  ['hxRetroMedia','hxRetroVersions','hxRetroMore','hxRetroCheck','hxRetroFacts','hxRetroActions','hxRetroSharedHero'].forEach(id=>$('#'+id).replaceChildren());
  const downloadPane=$('#hxRetroDownloads');downloadPane.hidden=true;downloadPane.replaceChildren();
  $('#hxRetroName').textContent=g.t;$('#hxRetroStatus').textContent='';
  const hero=$('#hxRetroHeroImg'),heroBox=hero.parentElement;
  setImg(hero,img(g.sys,g.c,'snap'),()=>heroBox.classList.remove('noart'),()=>{heroBox.classList.add('noart');setImg(hero,img(g.sys,g.c,'title'),()=>heroBox.classList.remove('noart'))});
  colorize(m.querySelector('.gp-hero'),hs?.colors||['#3a2a55','#15121d']);
  $('#hxRetroCredit').textContent=(s&&s.src==='wiki'?L('Dados: Wikipédia, lista de jogos do console (CC BY-SA 4.0) · Imagens: SteamGridDB.','Data: Wikipedia, console game list (CC BY-SA 4.0) · Images: SteamGridDB.','Datos: Wikipedia, lista de juegos de la consola (CC BY-SA 4.0) · Imágenes: SteamGridDB.'):L('Dados: libretro-database (CC BY-SA 4.0) · Imagens: libretro-thumbnails.','Data: libretro-database (CC BY-SA 4.0) · Images: libretro-thumbnails.','Datos: libretro-database (CC BY-SA 4.0) · Imágenes: libretro-thumbnails.'));
  m.classList.add('open');m.querySelector('.modal').scrollTop=0;pageTop(m);
  if(!local)try{const full=await bridgeRequest('/emucat/game',{sys:g.sys,id:g.id});if(my!==pageToken)return;g=Object.assign({sys:g.sys},full);rc.byKey.set(key,g)}catch{}
  if(my!==pageToken)return;
  const lib=local?.game||libGame(g);
  /* ações: jogar (se já tem), adicionar a sua cópia, vídeos */
  const act=$('#hxRetroActions'),b=(t,c,f)=>{const x=el('button',c,esc(t));x.type='button';x.onclick=f;act.append(x);return x};
  const launch=()=>{closeGame();if(lib)launchGame(lib);else addCopy(g)};
  const primaryAction=heroFor({dataset:local?{kind:'game',id:lib.id}:{kind:'retro',id:key}},false,true,{
   node:$('#hxRetroSharedHero'),primary:launch,
   opts:()=>{closeGame();openGameActions(lib.id)},
   menu:local?null:trigger=>menu(key,trigger)
  });
  if(local)b(L('Opções','Options','Opciones'),'secondary',()=>{closeGame();openGameActions(lib.id)});
  b('▶ '+L('Ver vídeos do jogo','Watch game videos','Ver vídeos del juego'),'secondary',()=>videos(g));
  const downloadAction=b('↓ '+L('Ver downloads','View downloads','Ver descargas'),'secondary gp-download-trigger',()=>showDownloads(g,my));
  $('#hxRetroSharedHero .cta-row').append(downloadAction);
  downloadAction.id='hxRetroDownloadAction';downloadAction.hidden=!configuredDownloadSource()||Boolean(local&&!g.sys);
  if(openDownloads&&!downloadAction.hidden)showDownloads(g,my);
  $('#hxRetroStatus').textContent=lib?L('Este jogo já está na sua biblioteca.','This game is already in your library.','Este juego ya está en tu biblioteca.'):L('Adicione o arquivo do jogo à biblioteca.','Add the game file to your library.','Añade el archivo del juego a tu biblioteca.');
  /* imagens: caixa, tela de título e jogo rodando (as que existirem) */
  const media=$('#hxRetroMedia'),shots=[['snap',L('Jogando','Gameplay','Jugando')],['title',L('Tela de título','Title screen','Pantalla de título')],['box',L('Caixa','Box','Caja')]];
  const stage=el('div','gp-stage'),big=el('img');big.alt='';stage.append(big);const thumbs=el('div','gp-thumbs'),ok=[];
  const show=i=>{big.src=ok[i].src;thumbs.querySelectorAll('.gp-th').forEach((t,j)=>t.classList.toggle('cur',j===i))};
  shots.forEach(([k,label])=>{const t=el('button','gp-th');t.type='button';t.title=label;t.hidden=true;const ti=el('img');ti.alt=label;t.append(ti);
   ti.onload=()=>{if(my!==pageToken)return;t.hidden=false;ok.push(ti);const i=[...thumbs.children].filter(x=>!x.hidden).indexOf(t);t.onclick=()=>{big.src=ti.src;thumbs.querySelectorAll('.gp-th').forEach(x=>x.classList.toggle('cur',x===t))};if(!big.src)show(0);media.hidden=false};
   ti.onerror=()=>t.remove();ti.src=(k==='box'&&local?.cover)||img(g.sys,g.c,k);thumbs.append(t)});
  media.hidden=true;media.append(stage,thumbs);
  /* versões conhecidas (regiões, revisões) */
  if((g.alt||[]).length>1){const sec=el('section','gp-sec');sec.append(el('h3','',L('Versões catalogadas','Known versions','Versiones catalogadas')));const ul=el('ul','gp-vlist');for(const n of g.alt)ul.append(el('li','',esc(n)));if(g.v>g.alt.length)ul.append(el('li','hx-note',L('e mais ','and ','y ')+(g.v-g.alt.length)+L('',' more',' más')));sec.append(ul);$('#hxRetroVersions').append(sec)}
  /* como jogar */
  const ck=$('#hxRetroCheck'),li=(cls,t,sm)=>ck.append(el('li',cls,'<span class="gp-ck"></span><div><b>'+esc(t)+'</b>'+(sm?'<small>'+esc(sm)+'</small>':'')+'</div>'));
  const emus=hs?(typeof emulators!=='undefined'?emulators:[]).filter(e=>(e.platforms||[]).includes(hs.id)).map(e=>e.name):[];
  li(lib?'ok':'todo',lib?L('Você tem o jogo','You own the game','Tienes el juego'):L('Tenha a sua cópia do jogo','Have your own copy','Ten tu propia copia'),lib?L('Está na sua biblioteca.','It is in your library.','Está en tu biblioteca.'):L('Adicione o arquivo do seu jogo.','Add your game file.','Añade el archivo de tu juego.'));
  const ownership=ck.lastElementChild;
  li(emus.length?'ok':'na',emus.length?L('Emuladores que o mimic abre','Emulators mimic opens','Emuladores que abre mimic'):L('Emulador','Emulator','Emulador'),emus.length?emus.slice(0,4).join(', '):L('Escolha um emulador para este console em Configurações › Emuladores.','Pick an emulator for this console in Settings › Emulators.','Elige un emulador para esta consola en Configuración › Emuladores.'));
  if(hs&&BIOS.has(hs.id)||s&&BIOS.has(s.id))li('todo',L('Pede o BIOS do console','Needs the console BIOS','Necesita la BIOS de la consola'),L('Tirado do seu próprio aparelho. O mimic não fornece BIOS.','Dumped from your own console. mimic does not provide BIOS files.','Extraída de tu propia consola. mimic no proporciona BIOS.'));
  const installedQuery={system:g.sys,title:g.t};
  let folderAction;
  refreshDownloadedGame=(downloaded,file,entry)=>{
   if(my!==pageToken||!m.classList.contains('open')||downloaded.sys!==g.sys||downloaded.id!==g.id)return;
   if(entry){
    primaryAction.querySelector('.i').textContent='▶';
    primaryAction.lastElementChild.textContent=L('JOGAR','PLAY','JUGAR');
    for(const control of primaryAction.parentElement.children){control.classList.remove('install');control.classList.add('play')}
    primaryAction.parentElement.classList.replace('install','play');
    primaryAction.onclick=()=>{closeGame();launchGame(entry)};
    if(ownership.className!=='ok'){
     ownership.className='ok';
     ownership.querySelector('b').textContent=L('Você tem o jogo','You own the game','Tienes el juego');
     ownership.querySelector('small').textContent=L('Está na sua biblioteca.','It is in your library.','Está en tu biblioteca.');
    }
   }
   $('#hxRetroStatus').textContent=L('Baixado: ','Downloaded: ','Descargado: ')+file.filename;
   if(!folderAction)folderAction=b(L('Mostrar na pasta','Show in folder','Mostrar en carpeta'),'secondary',
    ()=>bridgeRequest('/emucat/downloads/reveal-installed',installedQuery).catch(error=>toast(error.message)));
  };
  bridgeRequest('/emucat/downloads/installed',installedQuery).then(file=>{
   if(file.found&&my===pageToken)refreshDownloadedGame(g,file,local?.game||registerDownloadedGame(g,file));
  }).catch(()=>{});
  /* ficha */
  const facts=$('#hxRetroFacts'),f=(k,v)=>{if(v){const d=el('div');d.append(el('dt','',esc(k)),el('dd','',esc(v)));facts.append(d)}};
  f(L('Console','Console','Consola'),s?.name||hs?.name);f(L('Ano','Year','Año'),g.y);f(L('Desenvolvedora','Developer','Desarrolladora'),g.d);f(L('Editora','Publisher','Editora'),g.p&&g.p!==g.d?g.p:'');f(L('Gênero','Genre','Género'),g.g);f(L('Jogadores','Players','Jugadores'),g.u);f(L('Franquia','Franchise','Franquicia'),g.f);f(L('Classificação (ESRB)','Rating (ESRB)','Clasificación (ESRB)'),g.e);f(L('Regiões','Regions','Regiones'),g.r);
  if(local)return;
  /* mais deste console: mesma franquia, empresa ou gênero */
  try{
   const r=await fetchList(g.sys,0,'top');if(my!==pageToken||r.state!=='ready')return;
   const all=r.games.map(x=>Object.assign({sys:g.sys},x)).filter(x=>x.id!==g.id);
   const pick=(fn)=>all.filter(fn).slice(0,14);
   const sets=[[g.f?L('Mais de ','More ','Más de ')+g.f:'',g.f?pick(x=>x.f===g.f):[]],[g.d?L('Mais de ','More from ','Más de ')+g.d:'',g.d?pick(x=>x.d===g.d):[]],[g.g?L('Mais de ','More ','Más de ')+g.g.toLowerCase()+L(' no ',' on ',' en ')+(hs?.short||s?.name||''):'',g.g?pick(x=>x.g===g.g):[]]];
   const [title,list]=sets.find(x=>x[0]&&x[1].length>=3)||[L('Mais conhecidos do ','Best known on ','Más conocidos de ')+(hs?.short||s?.name||''),all.slice(0,14)];
   const sec=el('section','gp-sec'),h=el('div','gp-more-h');h.append(el('h3','',esc(title)));sec.append(h);const row=el('div','gp-more');
   for(const o of list){rc.byKey.set(keyOf(o.sys,o),o);const c=el('button','gp-mc');c.type='button';
    c.innerHTML='<span class="gp-mc-art"><img loading="lazy" alt="" src="'+img(o.sys,o.c,'box')+'" onerror="this.remove()"></span><b>'+esc(o.t)+'</b><small>'+esc([o.y,o.g].filter(Boolean).join(' · '))+'</small>';
    c.onclick=()=>openGame(keyOf(o.sys,o));row.append(c)}
   sec.append(row);$('#hxRetroMore').append(sec);
  }catch{}
 }

 /* ---------- busca (só nos consoles que já estão no PC) ---------- */
 let searchSeq=0;
 async function search(q,box){
  const my=++searchSeq;if(!q||q.length<2)return;
  try{const r=await bridgeRequest('/emucat/search',{q});if(my!==searchSeq||!box.isConnected)return;
   const tiles=(r.hits||[]).map(h=>{rc.byKey.set(keyOf(h.sys,h),h);return retroTile(h)});
   if(tiles.length){box.querySelector('.none')?.remove();box.append(el('p','none',L('Do catálogo de emulação (só para conhecer):','From the emulation catalog (just to browse):','Del catálogo de emulación (solo para conocer):')));tiles.forEach(t=>box.append(t))}}catch{}
 }

 /* Aba Sistemas → clicar num console abre a Emulação só com os jogos dele; Esc volta para Sistemas, no mesmo console. */
 let cameFrom=null;
 function openSystem(hubId){
  const alias={turbografx16:'pcengine'};   /* mesmo console com outro nome: mesma lista */
  const s=(rc.systems||[]).find(x=>x.hub===(alias[hubId]||hubId)&&x.id!=='famicom');if(!s)return false;
  cameFrom=tab==='systems'||!$('#search').hidden?hubId:null;closeSearch();
  view=s.id;save('arcade_retro_view',s.id);goTab('retro');return true}
 /* saiu da aba Emulação: na volta, mostra todos os consoles (não fica no console escolhido antes) */
 function resetView(){cameFrom=null;if(view==='all')return;view='all';save('arcade_retro_view','all')}
 function back(){
  if(tab!=='retro'||view==='all')return false;
  if(cameFrom){const id=cameFrom;cameFrom=null;view='all';save('arcade_retro_view','all');selectedSystem='all';tab='systems';renderMain(null,true);return true}
  setView('all');return true}
 loadSystems();
 /* trocou o idioma: a página do jogo é refeita e a aba se redesenha */
 document.addEventListener('hub-lang',()=>{$('#hxRetroModal')?.remove();if(tab==='retro'&&!$('.modal-backdrop.open'))renderMain()});
 /* Para a tela de busca: lista crua (sem desenhar nada) */
 async function searchHits(q){if(!q||q.length<2)return [];try{const r=await bridgeRequest('/emucat/search',{q});return (r.hits||[]).map(h=>{rc.byKey.set(keyOf(h.sys,h),h);return h})}catch{return []}}
 async function fullList(id){const r=await fetchList(id,0,'top');return r.state==='ready'?(r.games||[]).map(g=>rc.byKey.get(keyOf(id,g))||Object.assign({sys:id},g)):(()=>{throw Error(r.error||L('Lista indisponível.','List unavailable.','Lista no disponible.'))})()}
 window.HubRetro={render:renderRetro,hero,heroClick,primary,menu,open:openGame,openLibrary,back,resetView,search,openSystem,showPortDownloads,prefetchPortDownloads,
  systems:loadSystems,searchHits,fullList,tile:retroTile,owned:libGame,sysName:id=>{const s=sysOf(id);return hubSys(s)?.name||s?.name||id}};
})();
