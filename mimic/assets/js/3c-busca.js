/* mimic — Buscar.
   Antes: uma fileira única misturando sistemas, jogos, ports e catálogo, sem dizer de onde vinha cada coisa.
   Agora: o jogador escolhe ONDE procurar (abas), refina com filtros (console, loja, gênero, ordem…) e vê tudo em grade.
   Sem texto digitado, cada aba já mostra a lista inteira daquele lugar (ex.: Catálogo → SNES → todos os jogos do SNES).
   Controle: LB/RB (ou Tab / PgUp / PgDn) troca de aba; B/Esc fecha a lista de opções e depois a busca. */
(()=>{
 const S=document.getElementById('search');if(!S)return;
 const esc=s=>escapeHtml(s==null?'':String(s));
 const N=s=>String(s||'').normalize('NFD').replace(/[̀-ͯ]/g,'').toLowerCase();
 const NF=n=>Number(n||0).toLocaleString('pt-BR');
 const J=n=>NF(n)+(n===1?' jogo':' jogos');
 const idle=window.requestIdleCallback?f=>requestIdleCallback(f,{timeout:120}):f=>setTimeout(f,16);
 const X=()=>window.HubExtras||{},R=()=>window.HubRetro||null;
 const STORE={steam:'Steam',epic:'Epic Games',gog:'GOG'};

 const SCOPES=[
  {id:'all',label:'Tudo',icon:'✦',desc:'Procura em todos os lugares ao mesmo tempo.'},
  {id:'lib',label:'Biblioteca',icon:'▦',desc:'Jogos que você já tem: ROMs dos emuladores e ports instalados.'},
  {id:'pc',label:'Jogos de PC',icon:'🖥',desc:'Jogos instalados da Steam, Epic e GOG.'},
  {id:'ports',label:'Ports',icon:'🧩',desc:'Jogos refeitos para PC, do catálogo da Central de Ports.'},
  {id:'retro',label:'Emulação',icon:'🕹',desc:'Os jogos da aba Emulação: tudo o que saiu em cada console.'},
  {id:'sys',label:'Sistemas',icon:'◫',desc:'Consoles e computadores que o mimic reconhece.'},
  {id:'emus',label:'Emuladores',icon:'🛠',desc:'Programas que abrem os jogos de cada console.'}];
 const SORTS={
  lib:[['rel','Mais relevantes'],['az','Título (A–Z)'],['za','Título (Z–A)'],['recent','Jogados recentemente'],['time','Mais tempo jogado'],['system','Por sistema']],
  pc:[['rel','Mais relevantes'],['az','Título (A–Z)'],['recent','Jogados recentemente'],['time','Mais tempo jogado']],
  ports:[['rel','Mais populares'],['az','Título (A–Z)'],['dl','Mais baixados']],
  retro:[['top','Mais conhecidos'],['az','Título (A–Z)'],['old','Mais antigos primeiro'],['new','Mais novos primeiro']]};
 const PAGE=240;

 /* ---------- estado (lembrado entre aberturas) ---------- */
 const DEF={scope:'all',osk:null,
  lib:{sys:'all',kind:'all',sort:'rel',fav:false},
  pc:{store:'all',sort:'rel',fav:false},
  ports:{sys:'all',inst:'all',sort:'rel'},
  retro:{sys:'all',genre:'all',sort:'top',own:false},
  sys:{only:'all',brand:'all'}};
 const clone=o=>JSON.parse(JSON.stringify(o));
 let st=(()=>{const o=clone(DEF);try{const v=JSON.parse(localStorage.getItem('arcade_search_v2')||'null');
  if(v&&typeof v==='object')for(const k of Object.keys(DEF)){if(v[k]==null)continue;if(DEF[k]&&typeof DEF[k]==='object')Object.assign(o[k],v[k]);else o[k]=v[k]}}catch{}
  if(!SCOPES.some(s=>s.id===o.scope))o.scope='all';return o})();
 const save=()=>{try{localStorage.setItem('arcade_search_v2',JSON.stringify(st))}catch{}};

 /* ---------- dados ---------- */
 const textMemo=new WeakMap();
 const gameText=g=>{let t=textMemo.get(g);if(t===undefined){t=N([niceTitle(g.title),g.fileName,g.archiveTitle].filter(Boolean).join(' '));textMemo.set(g,t)}return t};
 const portText=v=>{const p=v[0];return N(p.name+' '+(p.game||'')+' '+(p.originName||''))};
 const tokens=q=>N(q).split(/\s+/).filter(Boolean);
 const hit=(t,toks)=>toks.every(k=>t.includes(k));
 function score(title,toks){const q=toks.join(' ');if(title.startsWith(q))return 0;if(title.split(/[^a-z0-9]+/).some(w=>w.startsWith(toks[0])))return 1;return 2}
 const libAll=()=>games.filter(g=>g&&g.id&&!g.pcStore);
 const pcAll=()=>games.filter(g=>g&&g.id&&g.pcStore);
 const favSet=()=>{try{return X().favs?X().favs():new Set()}catch{return new Set()}};
 const stats=()=>{try{return (X().stats&&X().stats())||{}}catch{return {}}};
 const sysName=id=>sysById(id)?.name||(id==='pc'?'PC':id||'Local');
 let sysOrd=null;const sysOrder=()=>sysOrd||(sysOrd=new Map(systemsInOrder().map((s,i)=>[s.id,i])));

 /* ordena jogos da biblioteca/PC */
 function rankGames(list,toks,sort){
  const s=stats(),rows=[];
  for(const g of list){const t=gameText(g);if(toks.length&&!hit(t,toks))continue;rows.push({g,k:titleSortKey(g.title),s:toks.length?score(N(niceTitle(g.title)),toks):0})}
  const az=(a,b)=>titleCollator.compare(a.k,b.k);
  if(sort==='za')rows.sort((a,b)=>az(b,a));
  else if(sort==='recent')rows.sort((a,b)=>(Date.parse(s[b.g.id]?.lastPlayed)||0)-(Date.parse(s[a.g.id]?.lastPlayed)||0)||az(a,b));
  else if(sort==='time')rows.sort((a,b)=>(s[b.g.id]?.seconds||0)-(s[a.g.id]?.seconds||0)||az(a,b));
  else if(sort==='system'){const o=sysOrder();rows.sort((a,b)=>(o.get(a.g.system)??999)-(o.get(b.g.system)??999)||az(a,b))}
  else if(sort==='rel'&&toks.length)rows.sort((a,b)=>a.s-b.s||az(a,b));
  else rows.sort(az);
  return rows.map(r=>r.g)}
 function libList(toks,f){
  f=f||st.lib;let a=libAll();
  if(f.sys!=='all')a=a.filter(g=>g.system===f.sys);
  if(f.kind==='rom')a=a.filter(g=>!g.portId);else if(f.kind==='port')a=a.filter(g=>g.portId);
  if(f.fav){const fv=favSet();a=a.filter(g=>fv.has(g.id))}
  return rankGames(a,toks,f.sort)}
 function pcList(toks,f){
  f=f||st.pc;let a=pcAll();
  if(f.store!=='all')a=a.filter(g=>g.pcStore===f.store);
  if(f.fav){const fv=favSet();a=a.filter(g=>fv.has(g.id))}
  return rankGames(a,toks,f.sort)}

 /* ports: o catálogo vem do mimic.exe uma vez */
 let portGroups=null,portsP=null;
 function loadPorts(){if(portsP)return portsP;if(!X().portGroupsAll)return Promise.resolve([]);
  portsP=X().portGroupsAll().then(g=>{portGroups=g||[];if(!S.hidden&&(st.scope==='ports'||st.scope==='all'))render();return portGroups}).catch(()=>{portGroups=[];return []});return portsP}
 function portList(toks,f){
  f=f||st.ports;if(!portGroups)return null;
  let rows=portGroups.map((v,i)=>({v,i}));
  if(f.sys!=='all')rows=rows.filter(r=>r.v[0].system===f.sys);
  if(f.inst==='yes')rows=rows.filter(r=>r.v.some(p=>p.installed));else if(f.inst==='no')rows=rows.filter(r=>!r.v.some(p=>p.installed));
  if(toks.length)rows=rows.filter(r=>hit(portText(r.v),toks)).map(r=>(r.s=score(N(r.v[0].name),toks),r));
  if(f.sort==='az')rows.sort((a,b)=>titleCollator.compare(N(a.v[0].name),N(b.v[0].name)));
  else if(f.sort==='dl')rows.sort((a,b)=>(Number(b.v[0].downloads)||0)-(Number(a.v[0].downloads)||0));
  else if(toks.length)rows.sort((a,b)=>a.s-b.s||a.i-b.i);
  return rows.map(r=>r.v)}

 /* catálogo de consoles: lista completa de um console (baixada pelo mimic na 1ª vez) */
 let retroSys=null;const retroLists=new Map();
 const rName=id=>{const s=(retroSys||[]).find(x=>x.id===id);return (s&&(sysById(s.hub)?.name||s.name))||id};
 /* lista vazia = o mimic ainda não respondeu: não guarda, tenta de novo na próxima vez */
 let retroSysBusy=false,retroSysFail=false;
 function loadRetroSys(){if((retroSys&&retroSys.length)||retroSysBusy||!R())return;retroSysBusy=true;
  R().systems().then(l=>{l=l||[];retroSys=l.length?l:null;retroSysFail=!l.length}).catch(()=>{retroSys=null;retroSysFail=true})
   .finally(()=>{retroSysBusy=false;if(!S.hidden&&st.scope==='retro')render()})}
 function retroList(id){
  let e=retroLists.get(id);if(e)return e;
  e={state:'loading',list:null,error:''};retroLists.set(id,e);
  /* erro fica guardado (antes era apagado e a tela pedia de novo sem parar); o botão "Tentar de novo" limpa */
  R().fullList(id).then(l=>{e.state='ready';e.list=l||[]}).catch(err=>{e.state='error';e.error=err.message})
   .finally(()=>{if(!S.hidden&&st.scope==='retro'&&st.retro.sys===id)render()});
  return e}
 const yearOf=g=>{const m=String(g.y||'').match(/\d{4}/);return m?+m[0]:0};
 function sortRetro(list,toks,f){
  let a=list;
  if(f.genre!=='all')a=a.filter(g=>String(g.g||'').split(/\s*[,/]\s*/).includes(f.genre));
  if(f.own&&R())a=a.filter(g=>R().owned(g));
  if(toks.length)a=a.filter(g=>hit(N(g.t),toks));
  a=a.slice();
  if(f.sort==='az')a.sort((x,y)=>titleCollator.compare(N(x.t),N(y.t)));
  else if(f.sort==='old')a.sort((x,y)=>(yearOf(x)||9999)-(yearOf(y)||9999));
  else if(f.sort==='new')a.sort((x,y)=>yearOf(y)-yearOf(x));
  else if(toks.length)a.sort((x,y)=>score(N(x.t),toks)-score(N(y.t),toks)||(y.s||0)-(x.s||0));
  else a.sort((x,y)=>(y.s||0)-(x.s||0));
  return a}
 function genresOf(list){const m=new Map();for(const g of list||[])for(const x of String(g.g||'').split(/\s*[,/]\s*/))if(x)m.set(x,(m.get(x)||0)+1);return [...m.entries()].sort((a,b)=>b[1]-a[1]).slice(0,40)}

 function sysList(toks,f){
  f=f||st.sys;let a=systemsInOrder();
  if(f.only==='with')a=a.filter(s=>(gamesBySystem.get(s.id)||[]).length);
  if(f.brand!=='all')a=a.filter(s=>s.brand===f.brand);
  if(toks.length)a=a.filter(s=>hit(N([s.name,s.short,s.brand].join(' ')),toks));
  return a}
 function emuList(toks){return emulators.filter(e=>!toks.length||hit(N([e.name,e.tag,e.desc].join(' ')),toks))}

 /* ---------- cards ---------- */
 function gTile(g){const t=gameTile(g),s=stats()[g.id];if(s?.seconds>=60&&X().fmtTime)t.append(mk('span','gpt','⏱ '+esc(X().fmtTime(s.seconds))));return t}
 function pTile(v){const p=v[0],t=X().portTile(p,X().portVersions?X().portVersions(p).length:v.length);t.onclick=()=>{closeSearch();X().openPort?.(p.id)};return t}
 function rTile(g){return R().tile(g)}
 function eTile(e){const t=emuTile(e),o=t.onclick;t.onclick=ev=>{closeSearch();o&&o(ev)};return t}
 function consoleTile(s){
  const hs=sysById(s.hub),logo=hs&&hs.logo?logoDataUri(hs.logo):'';
  const b=mk('button','tile sys sx-pick',(logo?'<img src="'+logo+'" alt="" onerror="this.hidden=true">':'')+'<span class="tn">'+esc(hs?.name||s.name)+'</span>'+(s.count?'<span class="sx-cnt">'+J(s.count)+'</span>':''));
  b.type='button';b.dataset.nav=1;colorize(b,hs?.colors||['#34343c','#19191e']);b.setAttribute('aria-label',(hs?.name||s.name)+(s.count?' — '+J(s.count):''));
  b.onclick=()=>{st.retro.sys=s.id;st.retro.genre='all';save();render();focusFirstResult()};return b}

 /* ---------- montagem da tela ---------- */
 let E=null;
 function build(){
  if(E)return;
  const osk=document.getElementById('osk');
  S.innerHTML='';S.classList.add('sx');
  const head=mk('div','sx-head');
  const inp=mk('div','s-in ph sx-in','<span class="sx-glass" aria-hidden="true">⌕</span><span id="sText"></span>');inp.id='sIn';
  const btn=(cls,html,title,fn)=>{const b=mk('button',cls,html);b.type='button';b.dataset.nav=1;if(title){b.title=title;b.setAttribute('aria-label',title)}b.onclick=fn;return b};
  const clear=btn('sx-hb','✕ Limpar texto','Apagar o que foi digitado',()=>{query='';render()});
  const kb=btn('sx-hb','⌨ Teclado','Mostrar ou esconder o teclado na tela',()=>{st.osk=!oskOn();save();applyOsk()});
  const close=btn('sx-hb','Fechar','Fechar a busca',()=>closeSearch());
  head.append(inp,clear,kb,close);
  const scopes=mk('div','sx-scopes');scopes.setAttribute('role','tablist');scopes.setAttribute('aria-label','Onde procurar');
  const bar=mk('div','sx-bar');
  const body=mk('div','sx-body'),res=mk('div','sx-res');res.id='sRes';res.setAttribute('aria-live','polite');
  if(osk)body.append(osk);body.append(res);
  const pop=mk('div','sx-pop');pop.hidden=true;pop.setAttribute('role','listbox');
  const foot=mk('div','sx-foot','<span>Digite para buscar</span><span><b>LB</b> <b>RB</b> / <b>Tab</b> troca onde procurar</span><span><b>Enter</b> abre</span><span><b>Esc</b> volta</span>');
  S.append(head,scopes,bar,body,foot,pop);
  for(const s of SCOPES){const b=mk('button','sx-tab','<span class="i">'+s.icon+'</span><span class="t">'+esc(s.label)+'</span><span class="n"></span>');b.type='button';b.dataset.nav=1;b.dataset.scope=s.id;b.setAttribute('role','tab');b.title=s.desc;b.onclick=()=>setScope(s.id);scopes.append(b)}
  E={inp,clear,kb,scopes,bar,body,res,pop,osk,parts:[head,scopes,bar,body,foot]};
 }
 const oskOn=()=>st.osk==null?inputMode==='pad':!!st.osk;
 function applyOsk(){if(!E)return;const on=oskOn();if(E.osk)E.osk.hidden=!on;E.kb.classList.toggle('on',on);E.kb.setAttribute('aria-pressed',String(on))}

 /* ---------- lista de opções (console, ordem, loja…) ---------- */
 let popFrom=null;
 function openPop(from,title,opts,pick){
  const p=E.pop;p.innerHTML='';p.append(mk('h4','',esc(title)));
  let sel=null;
  for(const o of opts){const b=mk('button','sx-opt'+(o.on?' on':''),'<b>'+esc(o.label)+'</b>'+(o.count!=null?'<span>'+NF(o.count)+'</span>':''));b.type='button';b.dataset.nav=1;b.setAttribute('role','option');b.setAttribute('aria-selected',String(!!o.on));
   b.onclick=()=>{closePop(true);pick(o.id)};p.append(b);if(o.on)sel=b}
  p.hidden=false;popFrom=from;
  for(const x of E.parts)x.inert=true;
  const r=from.getBoundingClientRect(),w=Math.min(innerWidth*.9,Math.max(260,opts.length>12?760:320));
  p.style.width=w+'px';p.style.left=Math.max(12,Math.min(r.left,innerWidth-w-12))+'px';
  const below=r.bottom+8,h=Math.min(innerHeight*.62,p.scrollHeight||400);
  p.style.top=(below+h>innerHeight-12?Math.max(12,r.top-8-h):below)+'px';
  (sel||p.querySelector('.sx-opt'))?.focus();sel?.scrollIntoView({block:'nearest'})}
 function closePop(keep){if(!E||E.pop.hidden)return false;E.pop.hidden=true;for(const x of E.parts)x.inert=false;const f=popFrom;popFrom=null;if(!keep&&f?.isConnected)f.focus();return true}

 /* ---------- barra de filtros ---------- */
 function chip(fid,label,value,on,fn){const b=mk('button','sx-chip'+(on?' on':''),'<span class="k">'+esc(label)+'</span>'+(value!=null?'<b>'+esc(value)+'</b><span class="a">▾</span>':''));b.type='button';b.dataset.nav=1;b.dataset.fid=fid;b.onclick=()=>fn(b);if(value==null)b.setAttribute('aria-pressed',String(!!on));return b}
 const label=(list,id)=>(list.find(x=>x[0]===id)||list[0])[1];
 function setF(scope,k,v){st[scope][k]=v;save();render()}
 function sortChip(scope){const L=SORTS[scope];return chip(scope+'-sort','Ordenar:',label(L,st[scope].sort),false,b=>openPop(b,'Ordenar por',L.map(([id,l])=>({id,label:l,on:st[scope].sort===id})),v=>setF(scope,'sort',v)))}
 function renderBar(){
  const bar=E.bar,fid=document.activeElement?.dataset?.fid;bar.innerHTML='';
  const sc=SCOPES.find(s=>s.id===st.scope);bar.append(mk('span','sx-desc',esc(sc.desc)));
  const add=(...c)=>bar.append(...c);let dirty=false;
  if(st.scope==='lib'){const f=st.lib;dirty=f.sys!=='all'||f.kind!=='all'||f.fav||f.sort!=='rel';
   const opts=[{id:'all',label:'Todos os consoles',count:libAll().length,on:f.sys==='all'}];
   for(const s of systemsInOrder()){const n=(gamesBySystem.get(s.id)||[]).filter(g=>!g.pcStore).length;if(n)opts.push({id:s.id,label:s.name,count:n,on:f.sys===s.id})}
   add(chip('lib-sys','Console:',f.sys==='all'?'Todos':sysName(f.sys),f.sys!=='all',b=>openPop(b,'Console',opts,v=>setF('lib','sys',v))),
    chip('lib-kind','Tipo:',{all:'Tudo',rom:'Jogos de emulador',port:'Ports instalados'}[f.kind],f.kind!=='all',b=>openPop(b,'Tipo de jogo',[['all','Tudo'],['rom','Jogos de emulador'],['port','Ports instalados']].map(([id,l])=>({id,label:l,on:f.kind===id})),v=>setF('lib','kind',v))),
    sortChip('lib'),chip('lib-fav','★ Só favoritos',null,f.fav,()=>setF('lib','fav',!f.fav)))}
  else if(st.scope==='pc'){const f=st.pc,all=pcAll();dirty=f.store!=='all'||f.fav||f.sort!=='rel';
   const opts=[{id:'all',label:'Todas as lojas',count:all.length,on:f.store==='all'},...Object.keys(STORE).map(k=>({id:k,label:STORE[k],count:all.filter(g=>g.pcStore===k).length,on:f.store===k}))];
   add(chip('pc-store','Loja:',f.store==='all'?'Todas':STORE[f.store],f.store!=='all',b=>openPop(b,'Loja',opts,v=>setF('pc','store',v))),sortChip('pc'),chip('pc-fav','★ Só favoritos',null,f.fav,()=>setF('pc','fav',!f.fav)))}
  else if(st.scope==='ports'){const f=st.ports;dirty=f.sys!=='all'||f.inst!=='all'||f.sort!=='rel';
   const cnt=new Map();for(const v of portGroups||[])cnt.set(v[0].system,(cnt.get(v[0].system)||0)+1);
   const opts=[{id:'all',label:'Todos os consoles',count:(portGroups||[]).length,on:f.sys==='all'},...[...cnt.entries()].sort((a,b)=>(sysOrder().get(a[0])??999)-(sysOrder().get(b[0])??999)).map(([id,n])=>({id,label:sysName(id),count:n,on:f.sys===id}))];
   add(chip('ports-sys','Console original:',f.sys==='all'?'Todos':sysName(f.sys),f.sys!=='all',b=>openPop(b,'Console original',opts,v=>setF('ports','sys',v))),
    chip('ports-inst','Situação:',{all:'Todos',yes:'Instalados',no:'Não instalados'}[f.inst],f.inst!=='all',b=>openPop(b,'Situação',[['all','Todos'],['yes','Instalados'],['no','Não instalados']].map(([id,l])=>({id,label:l,on:f.inst===id})),v=>setF('ports','inst',v))),sortChip('ports'))}
  else if(st.scope==='retro'){const f=st.retro;dirty=f.sys!=='all'||f.genre!=='all'||f.own||f.sort!=='top';
   const ls=retroSys||[],cur=ls.find(s=>s.id===f.sys);
   const opts=[{id:'all',label:'Todos os consoles',on:f.sys==='all'},...ls.map(s=>({id:s.id,label:rName(s.id),count:s.count,on:f.sys===s.id}))];
   add(chip('retro-sys','Console:',cur?rName(cur.id):'Todos',!!cur,b=>openPop(b,'Console',opts,v=>{st.retro.genre='all';setF('retro','sys',v)})));
   const e=cur&&retroLists.get(cur.id);
   if(e&&e.state==='ready'){const gs=genresOf(e.list);if(gs.length)add(chip('retro-genre','Gênero:',f.genre==='all'?'Todos':f.genre,f.genre!=='all',b=>openPop(b,'Gênero',[{id:'all',label:'Todos os gêneros',count:e.list.length,on:f.genre==='all'},...gs.map(([g,n])=>({id:g,label:g,count:n,on:f.genre===g}))],v=>setF('retro','genre',v))))}
   add(sortChip('retro'),chip('retro-own','✓ Só os que eu tenho',null,f.own,()=>setF('retro','own',!f.own)))}
  else if(st.scope==='sys'){const f=st.sys;dirty=f.only!=='all'||f.brand!=='all';
   const brands=[...new Set(systems.map(s=>s.brand).filter(Boolean))].sort();
   add(chip('sys-only','Mostrar:',f.only==='with'?'Só com jogos':'Todos',f.only!=='all',b=>openPop(b,'Mostrar',[{id:'all',label:'Todos os sistemas',on:f.only==='all'},{id:'with',label:'Só os que têm jogos',on:f.only==='with'}],v=>setF('sys','only',v))),
    chip('sys-brand','Fabricante:',f.brand==='all'?'Todos':f.brand,f.brand!=='all',b=>openPop(b,'Fabricante',[{id:'all',label:'Todos',on:f.brand==='all'},...brands.map(x=>({id:x,label:x,count:systems.filter(s=>s.brand===x).length,on:f.brand===x}))],v=>setF('sys','brand',v))))}
  if(dirty)add(chip('reset','↺ Limpar filtros',null,false,()=>{st[st.scope]=clone(DEF[st.scope]);save();render()}));
  if(fid){const b=bar.querySelector('[data-fid="'+fid+'"]');b?.focus({preventScroll:true})}
 }

 /* ---------- resultados ---------- */
 let tok=0;
 function grid(items,make){
  const wrap=mk('div','sx-gridwrap'),g=mk('div','lib-grid sx-grid'),more=mk('button','secondary sx-more');
  more.type='button';more.dataset.nav=1;more.hidden=true;wrap.append(g,more);
  const my=tok;let pos=0,limit=Math.min(items.length,PAGE);
  const upd=()=>{const left=items.length-pos;more.hidden=pos<limit||left<=0;more.textContent='Mostrar mais ('+NF(left)+' restantes)'};
  const step=()=>{if(my!==tok||(pos&&!g.isConnected))return;const stop=Math.min(limit,pos+60),fr=document.createDocumentFragment();for(;pos<stop;pos++)fr.append(make(items[pos]));g.append(fr);if(pos<limit)idle(step);else upd()};
  more.onclick=()=>{const first=pos;limit=Math.min(items.length,limit+PAGE);more.hidden=true;step();setTimeout(()=>{const t=g.children[first];if(t){t.focus({preventScroll:true});t.scrollIntoView({block:'nearest',behavior:'smooth'})}},80)};
  step();return wrap}
 function row(items,make){const r=mk('div','sx-row');for(const x of items)r.append(make(x));return r}
 function secHead(title,count,more){const h=mk('div','sx-sec-h','<h3>'+esc(title)+(count!=null?' <span>'+NF(count)+'</span>':'')+'</h3>');
  if(more){const b=mk('button','sx-chip sx-seeall','Ver todos ›');b.type='button';b.dataset.nav=1;b.onclick=()=>setScope(more);h.append(b)}return h}
 const note=(t,cls)=>{const p=mk('p','none sx-note'+(cls?' '+cls:''));p.textContent=t;return p};
 function retryBtn(fn){const b=mk('button','secondary sx-more','↻ Tentar de novo');b.type='button';b.dataset.nav=1;b.onclick=fn;return b}
 function summary(n,what){return mk('p','sx-sum',n?'<b>'+NF(n)+'</b> '+what:'')}

 function renderAll(box,toks,q){
  if(!toks.length){
   box.append(secHead('Onde você quer procurar?'));
   const c=mk('div','sx-cards'),n=counts('');
   for(const s of SCOPES.slice(1)){const b=mk('button','sx-card','<span class="i">'+s.icon+'</span><b>'+esc(s.label)+'</b><span class="n">'+(n[s.id]!=null?NF(n[s.id]):'')+'</span><small>'+esc(s.desc)+'</small>');b.type='button';b.dataset.nav=1;b.onclick=()=>setScope(s.id);c.append(b)}
   box.append(c);
   const recent=rankGames(games.filter(g=>g&&g.id&&stats()[g.id]?.lastPlayed),[],'recent').slice(0,16);
   if(recent.length){const s=mk('section','sx-sec');s.append(secHead('Jogados recentemente'),row(recent,gTile));box.append(s)}
   return}
  let any=false;
  const sec=(title,list,make,max,scope)=>{if(!list||!list.length)return;any=true;const s=mk('section','sx-sec');s.append(secHead(title,list.length,list.length>max?scope:null),row(list.slice(0,max),make));box.append(s)};
  sec('Biblioteca',libList(toks,{...DEF.lib}),gTile,18,'lib');
  sec('Jogos de PC',pcList(toks,{...DEF.pc}),gTile,18,'pc');
  sec('Ports',portList(toks,{...DEF.ports}),pTile,18,'ports');
  sec('Sistemas',sysList(toks,{...DEF.sys}),sysTile,12,'sys');
  sec('Emuladores',emuList(toks),eTile,10,'emus');
  const wait=note(any?'':'Procurando na Emulação…','sx-wait');box.append(wait);
  const my=tok;
  if(R()&&q.length>=2)R().searchHits(q).then(h=>{if(my!==tok||!box.isConnected)return;wait.remove();
   if(h.length){const s=mk('section','sx-sec');s.append(secHead('Emulação',h.length,'retro'),row(h.slice(0,18),rTile));box.append(s)}
   else if(!box.querySelector('.sx-sec'))box.append(note('Nada encontrado para “'+q+'”. Tente outro nome ou outra aba.'))});
  else{wait.remove();if(!any)box.append(note('Nada encontrado para “'+q+'”. Tente outro nome.'))}
 }
 function renderLib(box,toks){
  const l=libList(toks);
  if(!libAll().length){box.append(note('Sua biblioteca ainda está vazia. Use “Adicionar jogos” ou veja a aba Emulação.'));return}
  box.append(summary(l.length,(l.length===1?'jogo':'jogos')+(st.lib.sys!=='all'?' de '+sysName(st.lib.sys):'')));
  if(!l.length)return box.append(note('Nenhum jogo com esses filtros.'));
  box.append(grid(l,gTile))}
 function renderPc(box,toks){
  if(!pcAll().length){box.append(note('Nenhum jogo de PC importado. Em Adicionar jogos, importe da Steam, Epic ou GOG.'));return}
  const l=pcList(toks);box.append(summary(l.length,l.length===1?'jogo':'jogos'));
  if(!l.length)return box.append(note('Nenhum jogo com esses filtros.'));
  box.append(grid(l,gTile))}
 function renderPorts(box,toks){
  const l=portList(toks);
  if(!l){box.append(note('Carregando o catálogo de ports…'));loadPorts();return}
  box.append(summary(l.length,l.length===1?'port':'ports'));
  if(!l.length)return box.append(note('Nenhum port com esses filtros.'));
  box.append(grid(l,pTile))}
 function renderRetro(box,toks,q){
  if(!R()){box.append(note('A Emulação não está disponível.'));return}
  if(!retroSys){
   if(!retroSysFail)loadRetroSys();   /* falhou: só tenta de novo pelo botão (senão vira um laço sem fim) */
   if(retroSysFail&&!retroSysBusy){box.append(note('Não foi possível carregar os consoles do catálogo. Confira se o mimic foi aberto pelo mimic.exe.'),retryBtn(()=>{retroSysFail=false;loadRetroSys();render()}))}
   else box.append(note('Carregando a lista de consoles…','sx-wait'));
   return}
  const f=st.retro,cur=retroSys.find(s=>s.id===f.sys);
  if(!cur){
   if(toks.length&&q.length>=2){
    const w=note('Procurando…');box.append(w);const my=tok;
    R().searchHits(q).then(h=>{if(my!==tok||!box.isConnected)return;w.remove();
     const l=sortRetro(h,[],{...f,genre:'all'});
     box.append(summary(l.length,'jogos (os mais conhecidos de todos os consoles). Escolha um console para ver a lista completa.'));
     if(l.length)box.append(grid(l,rTile));else box.append(note('Nada encontrado. Escolha um console abaixo para procurar na lista inteira dele.'))
     box.append(secHead('Escolha um console'),grid(retroSys,consoleTile))});
    return}
   box.append(secHead('Escolha um console para ver todos os jogos dele'),grid(retroSys,consoleTile));return}
  const e=retroList(cur.id);
  if(e.state==='loading'){box.append(note('Carregando os jogos de '+(rName(cur.id))+'… Na primeira vez o mimic baixa a lista; depois fica no PC.','sx-wait'));return}
  if(e.state==='error'){box.append(note('Não foi possível carregar os jogos de '+rName(cur.id)+': '+e.error),retryBtn(()=>{retroLists.delete(cur.id);render()}));return}
  const l=sortRetro(e.list,toks,f);
  box.append(summary(l.length,(l.length===1?'jogo':'jogos')+' de '+rName(cur.id)+(l.length!==e.list.length?' (de '+NF(e.list.length)+')':'')));
  if(!l.length)return box.append(note('Nenhum jogo com esses filtros.'));
  box.append(grid(l,rTile))}
 function renderSys(box,toks){const l=sysList(toks);box.append(summary(l.length,l.length===1?'sistema':'sistemas'));if(!l.length)return box.append(note('Nenhum sistema com esse nome.'));const g=mk('div','sx-tiles');l.forEach(s=>g.append(sysTile(s)));box.append(g)}
 function renderEmus(box,toks){const l=emuList(toks);box.append(summary(l.length,l.length===1?'emulador':'emuladores'));if(!l.length)return box.append(note('Nenhum emulador com esse nome.'));const g=mk('div','sx-tiles');l.forEach(e=>g.append(eTile(e)));box.append(g)}

 /* contagem em cada aba: o que bate com o texto, sem os filtros */
 function counts(q){
  const toks=tokens(q),c={};
  c.lib=libList(toks,{...DEF.lib}).length;c.pc=pcList(toks,{...DEF.pc}).length;
  const p=portList(toks,{...DEF.ports});c.ports=p?p.length:null;
  c.sys=sysList(toks,{...DEF.sys}).length;c.emus=emuList(toks).length;c.retro=null;c.all=null;
  return c}

 function render(){
  build();closePop(true);
  const q=query.trim(),toks=tokens(q);
  document.getElementById('sText').textContent=query||'Digite o nome de um jogo, console ou emulador';
  E.inp.classList.toggle('ph',!query);E.clear.hidden=!query;
  const c=counts(q);
  for(const b of E.scopes.children){const on=b.dataset.scope===st.scope;b.classList.toggle('on',on);b.setAttribute('aria-selected',String(on));const n=c[b.dataset.scope];b.querySelector('.n').textContent=n==null?'':NF(n);b.classList.toggle('zero',!!q&&n===0)}
  renderBar();
  const ae=document.activeElement,wasIn=E.res.contains(ae);
  tok++;const box=E.res;box.innerHTML='';box.scrollTop=0;
  ({all:renderAll,lib:renderLib,pc:renderPc,ports:renderPorts,retro:renderRetro,sys:renderSys,emus:renderEmus})[st.scope](box,toks,q);
  if(wasIn&&!ae.isConnected)activeTab()?.focus({preventScroll:true});
 }
 const activeTab=()=>E&&E.scopes.querySelector('.sx-tab.on');
 function focusFirstResult(){setTimeout(()=>{const t=E.res.querySelector('[data-nav]');t?.focus({preventScroll:true})},40)}
 function setScope(id){if(!SCOPES.some(s=>s.id===id))return;closePop(true);st.scope=id;save();render();const t=activeTab();t?.focus({preventScroll:true});t?.scrollIntoView({block:'nearest',inline:'nearest'});if(id==='ports')loadPorts();if(id==='retro')loadRetroSys()}
 function step(d){const i=SCOPES.findIndex(s=>s.id===st.scope);setScope(SCOPES[(i+d+SCOPES.length)%SCOPES.length].id)}

 function open(){
  build();applyOsk();sysOrd=null;loadPorts();loadRetroSys();render();
  setTimeout(()=>{((oskOn()&&E.osk?.querySelector('.key'))||activeTab())?.focus({preventScroll:true})},20)}
 function closed(){closePop(true);tok++}
 /* Esc/B: primeiro fecha a lista de opções aberta */
 function dismiss(){return closePop(false)}

 /* abre a busca numa aba e com filtros já escolhidos (ex.: botão Buscar da aba Emulação) */
 function openIn(scope,filters){
  if(!SCOPES.some(s=>s.id===scope))scope='all';
  st.scope=scope;if(filters&&st[scope])Object.assign(st[scope],filters);
  if(scope==='retro'&&filters&&filters.sys)st.retro.genre='all';
  save();if(!S.hidden){render();return}openSearch()}
 window.HubSearch={open,closed,render,step,dismiss,setScope,openIn};
})();
