/* mimic — Página de configurações, áudio, biblioteca inteligente e limpeza. (antes parte do 2-hub.js; os arquivos 2a..2d rodam em sequência e dividem o mesmo escopo global) */
/* ===== Página de Configurações: menu de categorias à esquerda e o conteúdo da categoria à direita =====
   As seções continuam as mesmas (cada uma com seus botões e campos); aqui elas só são organizadas por categoria.
   Roda sempre que a página abre, então seções criadas depois (Recursos extras, Emuladores e núcleos) também entram. */
const DOWNLOAD_SOURCE_KEY='arcade_download_source_configured';
function configuredDownloadSource(){
 try{return localStorage.getItem(DOWNLOAD_SOURCE_KEY)||''}catch{return ''}
}
function addDownloadSourceSettings(modal){
 let section=modal.querySelector('#downloadSourceSettings');
 if(!section){
  section=document.createElement('section');section.id='downloadSourceSettings';section.className='library-scan';
  section.innerHTML='<h3>Fonte de downloads</h3>'+
   '<p>O mimic importa o catálogo inteiro para consultar os links mesmo com a API desligada.</p>'+
   '<label for="downloadSourceUrl">URL da API</label>'+
   '<div class="hx-row"><input id="downloadSourceUrl" type="url"><button type="button" class="secondary" id="saveDownloadSource">Salvar fonte</button><button type="button" class="secondary" id="removeDownloadSource">Remover fonte</button></div>'+
   '<p id="downloadSourceStatus" class="hx-note" role="status"></p>';
  modal.append(section);
  const input=section.querySelector('input'),status=section.querySelector('[role="status"]');
  const persist=(value)=>{
   try{
    if(value)localStorage.setItem(DOWNLOAD_SOURCE_KEY,value);
    else localStorage.removeItem(DOWNLOAD_SOURCE_KEY);
    window.dispatchEvent(new Event('arcade-download-source-change'));
    status.textContent=value?'Catálogo salvo neste PC.':'Fonte e catálogo removidos.';
   }catch{status.textContent='Não foi possível salvar a configuração.'}
  };
  const save=section.querySelector('#saveDownloadSource'),remove=section.querySelector('#removeDownloadSource');
  save.onclick=async()=>{
   let url;
   try{
    url=new URL(input.value.trim());
    const loopback=['127.0.0.1','localhost','[::1]'].includes(url.hostname);
    if((url.protocol!=='https:'&&!(url.protocol==='http:'&&loopback))||url.username||url.password||url.search||url.hash)throw Error();
   }catch{status.textContent='Use uma URL HTTPS ou HTTP local, sem usuário, senha, parâmetros ou fragmento.';return}
   save.disabled=remove.disabled=true;
   status.textContent='Importando o catálogo completo…';
   try{
    const result=await bridgeRequest('/emucat/downloads/source/save',{source:url.href});
    input.value=url.href;
    persist(url.href);
    status.textContent+=' '+result.titles.toLocaleString()+' entradas no índice.';
   }catch(error){status.textContent=error.message}
   finally{save.disabled=remove.disabled=false}
  };
  remove.onclick=async()=>{
   save.disabled=remove.disabled=true;
   try{
    await bridgeRequest('/emucat/downloads/source/remove',{});
    input.value='';
    persist('');
   }catch(error){status.textContent=error.message}
   finally{save.disabled=remove.disabled=false}
  };
 }
 section.querySelector('input').value=configuredDownloadSource();
}

const SP_ICON={
 downloads:'<path d="M12 3v12m-5-5 5 5 5-5M4 16v4h16v-4"/>',
 geral:'<path d="M4 6h16M4 12h16M4 18h10"/>',
 lib:'<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>',
 emus:'<path d="M6 8h12a4 4 0 0 1 4 4v1a4 4 0 0 1-7 2.6l-.6-.6H9.6l-.6.6A4 4 0 0 1 2 13v-1a4 4 0 0 1 4-4z"/><path d="M7 11v3M5.5 12.5h3"/>',
 audio:'<path d="M4 9h4l5-4v14l-5-4H4z"/><path d="M15.5 8.5a5 5 0 0 1 0 7"/><path d="M18.5 5.5a9 9 0 0 1 0 13"/>',
 cloud:'<path d="M7 18h10a4 4 0 0 0 .6-7.95A6 6 0 0 0 6.1 9.1 4.5 4.5 0 0 0 7 18z"/>',
 extras:'<path d="M12 3l2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1L3.2 9.5l6.1-.9z"/>',
 adv:'<path d="M4 7h10M18 7h2M4 17h4M12 17h8"/><circle cx="16" cy="7" r="2"/><circle cx="10" cy="17" r="2"/>',
 dl:'<path d="M12 4v11M7 10l5 5 5-5M5 20h14"/>',
 about:'<circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5v.5"/>'
};
/* ordem e textos pensados para quem não é técnico; "advanced" só aparece com "Mostrar opções avançadas" */
const SP_CATS=[
 {id:'emus',name:'Emuladores',desc:'Instale o programa que roda os jogos de cada console, coloque a BIOS quando o console pedir e escolha onde ficam os jogos.',match:/^(emuladores|instalar emuladores|bios|converter)/i},
 {id:'lib',name:'Biblioteca e capas',desc:'Nomes e capas dos seus jogos.',match:/^(biblioteca|formato das capas)/i},
 {id:'audio',name:'Áudio',desc:'Música do menu, efeitos e volume.',match:/^áudio/i},
 {id:'cloud',name:'Saves na nuvem',desc:'Guarde seus saves e screenshots no seu Google Drive para não perder nada e continuar em outro PC.',match:/^saves na nuvem/i}, {id:'extras',name:'Conquistas e atualizações',desc:'Conquistas (RetroAchievements), cópia de segurança dos saves, atualização do mimic e ajuda quando algo dá errado.',match:/^recursos extras/i},
 {id:'about',name:'Sobre',desc:'Versão, onde o mimic guarda os dados e atalhos.',match:null},
 {id:'downloads',name:'Fonte de downloads',desc:'Para quem já tem uma fonte própria de opções de download. Se você não sabe o que é, não precisa mexer aqui.',match:/^fonte de downloads/i,advanced:true},
 {id:'adv',name:'Avançado',desc:'Para quem usa outro programa para abrir os jogos. Se você não sabe o que é, não precisa mexer aqui.',match:/^avançado/i,advanced:true}];
const spPref=(k,d)=>{try{const v=localStorage.getItem(k);return v===null?d:v==='1'}catch{return d}};
const spSetPref=(k,on)=>{try{localStorage.setItem(k,on?'1':'0')}catch{}};
/* nomes ao lado dos ícones da barra lateral: opcional (padrão = só ícones, o nome aparece ao passar o mouse) */
function applySideLabels(){document.body.classList.toggle('side-labels',spPref('mimic_side_labels',false))}
applySideLabels();
function applyAdvancedSettings(nav){
 const show=spPref('mimic_settings_adv',false);
 for(const c of SP_CATS)if(c.advanced){
  const keep=c.id==='downloads'&&typeof configuredDownloadSource==='function'&&!!configuredDownloadSource();   /* já configurou: não some */
  const b=nav.querySelector('.sp-tab[data-cat="'+c.id+'"]');if(b)b.hidden=!show&&!keep;
  if(!show&&!keep&&spCurrent===c.id)spCurrent='emus'}
}
let spCurrent='emus';
function organizeSettings(){
 const modal=$('#settingsModal .modal');if(!modal)return;
 modal.classList.add('settings-page');
 let nav=modal.querySelector('.sp-nav'),body=modal.querySelector('.sp-body');
 if(!nav){
  nav=document.createElement('nav');nav.className='sp-nav';nav.setAttribute('aria-label','Categorias das configurações');
  body=document.createElement('div');body.className='sp-body';
  for(const c of SP_CATS){
   const b=document.createElement('button');b.type='button';b.className='sp-tab';b.dataset.cat=c.id;
   b.innerHTML='<svg viewBox="0 0 24 24">'+SP_ICON[c.id]+'</svg><span>'+c.name+'</span>';b.onclick=()=>showSettingsCat(c.id,true);nav.append(b);
   const p=document.createElement('section');p.className='sp-panel';p.dataset.cat=c.id;p.hidden=true;p.innerHTML='<header><h3>'+c.name+'</h3><p>'+c.desc+'</p></header>';body.append(p)}
  /* opções de exibição no pé da lista de categorias */
  const opts=document.createElement('div');opts.className='sp-opts';
  opts.innerHTML='<label><input type="checkbox" data-pref="mimic_side_labels"> Nomes na barra lateral</label><label><input type="checkbox" data-pref="mimic_settings_adv"> Mostrar opções avançadas</label>';
  opts.querySelector('[data-pref="mimic_side_labels"]').checked=spPref('mimic_side_labels',false);
  opts.querySelector('[data-pref="mimic_settings_adv"]').checked=spPref('mimic_settings_adv',false);
  opts.addEventListener('change',e=>{const k=e.target.dataset.pref;if(!k)return;spSetPref(k,e.target.checked);
   if(k==='mimic_side_labels')applySideLabels();else{applyAdvancedSettings(nav);showSettingsCat(spCurrent,false)}});
  nav.append(opts);
  const h2=modal.querySelector('h2');h2.after(nav,body);
 }
 applyAdvancedSettings(nav);
 addDownloadSourceSettings(modal);
 /* seções que ainda estão soltas no modal vão para a categoria certa */
 [...modal.children,...body.querySelectorAll('.sp-panel>*:not(header):not(.sp-about)')].forEach(el=>{
  if(el===nav||el===body||el.tagName==='H2'||el.classList.contains('modal-actions'))return;
  const title=(el.querySelector('h3')?.textContent||el.querySelector('summary')?.textContent||'').trim();
  const cat=(SP_CATS.find(c=>c.match&&c.match.test(title))||SP_CATS.find(c=>c.id==='adv')).id;
  const target=body.querySelector('.sp-panel[data-cat="'+cat+'"]');
  if(el.parentElement!==target)target.append(el);
  if(el.matches('details#launcherAdvanced'))el.open=true;
 });
 /* Sobre: versão, pasta de dados e atalhos */
 const about=body.querySelector('.sp-panel[data-cat="about"]');
 if(!about.querySelector('.sp-about')){
  const v=window.HubExtras?.version||'';
  const d=document.createElement('div');d.className='library-scan sp-about';
  d.innerHTML='<h3>mimic</h3><p id="spVersion">Versão '+(v||'—')+'</p><p id="spData">Os dados do mimic (biblioteca, capas, saves de backup, configurações) ficam em <code>%AppData%\\ArcadeHub</code>.</p>'+
   '<h3 style="margin-top:14px">Atalhos</h3><ul class="sp-keys"><li><kbd>Enter</kbd> abrir / jogar</li><li><kbd>Esc</kbd> voltar</li><li><kbd>X</kbd> opções do jogo</li><li><kbd>/</kbd> buscar</li><li><kbd>Q</kbd><kbd>E</kbd> trocar de aba</li><li><kbd>PgUp</kbd><kbd>PgDn</kbd> pular por letra</li><li><kbd>F1</kbd> menu rápido</li><li><kbd>F11</kbd> tela cheia / janela</li><li><kbd>M</kbd> áudio</li></ul>';
  about.append(d);
  bridgeRequest('/settings/get',{}).then(s=>{const e=document.getElementById('spVersion');if(e&&s?.version)e.textContent='Versão '+s.version+(s.portable?' · versão portátil':' · instalada');const dd=document.getElementById('spData');if(dd&&s?.dataDir){dd.textContent='Os dados do mimic (biblioteca, capas, saves de backup, configurações) ficam em '+s.dataDir+(s.portable?' (junto do programa: dá para levar num pendrive).':'.')}}).catch(()=>{});
 }
 showSettingsCat(spCurrent,false);
}
function showSettingsCat(id,focus){
 spCurrent=id;const modal=$('#settingsModal .modal');
 modal.querySelectorAll('.sp-tab').forEach(b=>{const on=b.dataset.cat===id;b.classList.toggle('on',on);b.setAttribute('aria-current',on?'page':'false')});
 modal.querySelectorAll('.sp-panel').forEach(p=>p.hidden=p.dataset.cat!==id);
 const body=modal.querySelector('.sp-body');if(body)body.scrollTop=0;
 if(focus)modal.querySelector('.sp-tab.on')?.focus();
}
function openSettings(category){
 if(typeof category==='string'&&SP_CATS.some(c=>c.id===category&&!c.advanced))spCurrent=category;
 setTimeout(organizeSettings,0);setTimeout(organizeSettings,600);
 const sel=$('#systemSelect');sel.innerHTML=systems.map(s=>`<option value="${s.id}">${s.name}</option>`).join('');
 sel.value=selectedSystem==='all'?'ps3':selectedSystem;$('#launchUrl').value=launchers[sel.value]||'';$('#launcherAdvanced').open=!!launchers[sel.value];$('#settingsModal').classList.add('open');refreshCoverStatus();
}
$('#systemSelect').addEventListener('change',e=>$('#launchUrl').value=launchers[e.target.value]||'');
$('#saveSettings').addEventListener('click',()=>{const id=$('#systemSelect').value,url=$('#launchUrl').value.trim();if(url)launchers[id]=url;else delete launchers[id];localStorage.setItem('arcade_launchers',JSON.stringify(launchers));$('#settingsModal').classList.remove('open');renderDashboard();toast('Configuração do inicializador salva neste navegador.')});
$('#cancelSettings').addEventListener('click',()=>$('#settingsModal').classList.remove('open'));
$('#settingsModal').addEventListener('click',e=>{if(e.target.id==='settingsModal')$('#settingsModal').classList.remove('open')});


/* Páginas de jogo (Ports, Emulação): abrem no topo, com o foco na primeira opção de cima — não no card que ficou atrás. */
function pageTop(root){
 if(!root)return;
 root.querySelectorAll('.gp,.modal').forEach(e=>{e.scrollTop=0});
 if(root.contains(document.activeElement)&&document.activeElement!==root)return;   /* o jogador já está navegando na página */
 const f=[...root.querySelectorAll('button,[data-nav],a[href],select,input')].find(e=>!e.disabled&&e.offsetParent!==null&&!e.closest('[hidden]'));
 if(f)f.focus({preventScroll:true});
 root.querySelectorAll('.gp,.modal').forEach(e=>{e.scrollTop=0});
}
/* Voltar (Esc, botão Voltar, botão voltar do mouse, B do controle): sempre o topo da aba, no primeiro item da lista. */
function backToTop(){
 const t=firstListItem();
 if(t){t.focus({preventScroll:true});if(t.dataset?.kind)heroFor(t)}   /* painel de cima acompanha o primeiro item */
 shelvesToTop();
 $('#shelves').querySelectorAll('.row').forEach(r=>{r.scrollLeft=0});
}
function shelvesToTop(){try{window.HubMotion?.stop?.()}catch(e){}const shelves=$('#shelves');if(shelves)shelves.scrollTo({top:0,behavior:'instant'})}   /* para o embalo da roda do mouse antes de subir */
function switchTab(t){
 if(t!==tab){
  pinnedPortId=null;
  /* saindo de uma aba, os filtros dela voltam ao padrão: ao voltar, a aba começa limpa */
  try{if(tab==='retro')window.HubRetro?.resetView?.();if(tab==='ports')window.HubExtras?.resetPortView?.()}catch(e){}
 }
 tab=t;renderMain(null,true)}
/* Menu rápido (como o botão do PS/Xbox): atalhos por cima de qualquer tela. F1/Home no teclado, Start/Menu no controle. */
function toggleQuickMenu(){
 const m=$('#quickMenu');if(!m)return;
 if(m.classList.contains('open')){m.classList.remove('open');restoreFocus();return}
 if($('.modal-backdrop.open'))return;
 closeSearch();m.classList.add('open');setTimeout(()=>m.querySelector('[data-qm]')?.focus(),30)}
function wireQuickMenu(){
 $$('#quickMenu [data-qm]').forEach(b=>b.addEventListener('click',()=>{
  const a=b.dataset.qm;$('#quickMenu').classList.remove('open');
  if(['home','games','systems','ports','retro','emus','profile','gallery','downloads','cloud'].includes(a))goTab(a);
  else if(a==='search')openSearch();
  else if(a==='add')openPicker();
  else if(a==='sound'){$('#bSnd').click();restoreFocus()}
  else if(a==='settings')openSettings();
  else if(a==='notes')openToastLog();
  else restoreFocus()}))}
/* Notificações que já passaram (para reler com calma) */
function openToastLog(){
 let m=$('#toastLog');
 if(!m){m=mk('div','modal-backdrop','<div class="modal" role="dialog" aria-modal="true" aria-labelledby="toastLogT"><h2 id="toastLogT">Notificações</h2><ul class="toast-log"></ul><div class="modal-actions"><button type="button" class="primary" data-x>Fechar</button></div></div>');m.id='toastLog';document.body.append(m);
  m.addEventListener('click',e=>{if(e.target===m||e.target.closest('[data-x]')){m.classList.remove('open');restoreFocus()}})}
 const ul=m.querySelector('.toast-log');ul.replaceChildren();
 if(!hubToastLog.length)ul.append(mk('li','none','Nenhuma notificação desde que o mimic abriu.'));
 for(const n of hubToastLog){const li=mk('li','');const tm=mk('time','',n.at.toLocaleTimeString('pt-BR',{hour:'2-digit',minute:'2-digit'}));const p=mk('span','');p.textContent=n.msg;li.append(tm,p);ul.append(li)}
 m.classList.add('open');setTimeout(()=>m.querySelector('[data-x]').focus(),30)}
function goTab(t){selectedSystem='all';switchTab(t)}
function stepTab(d){if(!$('#search').hidden){if(window.HubSearch&&!$('.modal-backdrop.open'))HubSearch.step(d);return}if($('.modal-backdrop.open'))return;const o=['home','games','systems','ports','retro'].concat(window.MimicPages?['profile','gallery','downloads','loja']:[]);goTab(o[(o.indexOf(tab)+d+o.length)%o.length])}
function restoreFocus(fromTop=false){const t=!fromTop&&lastEl?.isConnected?lastEl:$('#shelves [data-nav]');t?.focus({preventScroll:true})}
function openSearch(){const s=$('#search');if(!s.hidden)return;s.hidden=false;query='';if(window.HubSearch)return HubSearch.open();renderSearch();s.querySelector('.key')?.focus()}
function closeSearch(){const s=$('#search');if(s.hidden)return;s.hidden=true;if(window.HubSearch)HubSearch.closed();restoreFocus()}
function renderSearch(){
 if(window.HubSearch)return HubSearch.render();   /* busca nova (3c-busca.js): abas, filtros e grade */
 $('#sText').textContent=query||'Digite para buscar sistemas, jogos e ports';$('#sIn').classList.toggle('ph',!query);
 const q=query.toLowerCase().trim(),r=$('#sRes');r.innerHTML='';if(!q)return;
 const normalizedQ=q.normalize('NFD').replace(/[\u0300-\u036f]/g,''),ss=systems.filter(s=>[s.name,s.short,s.brand].join(' ').toLowerCase().includes(q)).map(sysTile),matches=gameSearchIndex.filter(x=>x.text.includes(normalizedQ)).map(x=>x.game),gg=matches.slice(0,80).map(gameTile);
 /* Ports do catálogo que ainda não estão instalados (os instalados já aparecem como jogos) */
 let pp=[];try{pp=window.HubExtras?HubExtras.searchPorts(normalizedQ):[]}catch(e){}
 [...ss,...gg,...pp].forEach(t=>r.append(t));
 if(window.HubRetro)clearTimeout(renderSearch.rt),renderSearch.rt=setTimeout(()=>HubRetro.search(normalizedQ,r),250);   /* catálogo de emulação: só o que já está no PC */
 if(matches.length>80){const note=mk('p','none',`Mostrando 80 de ${matches.length} jogos. Refine a busca para localizar um título específico.`);r.append(note)}
 if(!ss.length&&!gg.length&&!pp.length)r.innerHTML='<p class="none">Nada encontrado. Tente outro nome.</p>'}
function buildOsk(){
 const o=$('#osk');KEYS.forEach(c=>{const b=mk('button','key',c);b.type='button';b.dataset.nav=1;b.onclick=()=>{query+=c;renderSearch()};o.append(b)});
 [['␣ Espaço',()=>{query+=' '}],['⌫ Apagar',()=>{query=query.slice(0,-1)}],['Fechar',closeSearch]].forEach(([l,f])=>{const b=mk('button','key w',l);b.type='button';b.dataset.nav=1;b.onclick=()=>{f();renderSearch()};o.append(b)})}
function back(){
 const downloads=$('.mimic-download-picker[open]');if(downloads){downloads.close();return}
 const vm=document.querySelector('.modal-backdrop.open .hx-vmenu:not([hidden])');if(vm){vm.hidden=true;vm.parentElement.querySelector('.arrow')?.focus();return}   /* menu de versões aberto: fecha só ele */
 const m=$('.modal-backdrop.open');if(m){
  const close=m.querySelector('#hxPortClose,#hxRetroClose');
  if(close)close.click();else m.classList.remove('open');
  return
 }
 if($('#hero').contains(document.activeElement)){backToTop();return}   /* Esc nos botões do painel: volta ao topo, na primeira opção */
 if(!$('#search').hidden){if(window.HubSearch&&HubSearch.dismiss())return;return closeSearch()}
 /* Biblioteca filtrada: filtro especial (Favoritos, Ports) volta para "Todos"; um sistema volta para a aba Sistemas. */
 if(tab==='games'&&String(selectedSystem).startsWith('@')){selectedSystem='all';return renderMain(null,true)}
 if(tab==='games'&&selectedSystem!=='all'){selectedSystem='all';tab='systems';return renderMain(null,true)}
 if(window.HubRetro&&HubRetro.back())return;   /* um console aberto na Emulação: volta para todos os consoles */
 if(tab!=='home')goTab('home')}
function options(){
 const d=document.activeElement?.dataset||{};
 if(d.kind==='game')openGameActions(d.id);
 else if(d.kind==='system'){openSettings();$('#systemSelect').value=d.id;$('#launchUrl').value=launchers[d.id]||'';$('#launcherAdvanced').open=true}
 else if(d.kind==='emu')openEmulatorConfig(d.id)
 else if(d.kind==='port'&&window.HubExtras)HubExtras.openVersionMenu(d.id)
 else if(d.kind==='retro'&&window.HubRetro)HubRetro.open(d.id)
 else if($('#hero').contains(document.activeElement)&&pinnedPortId){if(pinnedKind==='game')openGameActions(pinnedPortId);else if(window.HubExtras)HubExtras.openVersionMenu(pinnedPortId)}}

function navEls(){
 const m=$('.modal-backdrop.open'),sr=$('#search'),root=m||(!sr.hidden?sr:document);
 return[...root.querySelectorAll(m?'input,select,button':'[data-nav]')].filter(e=>!e.closest('[hidden]')&&!e.closest('[inert]')&&e.getClientRects().length&&!e.disabled)}
function rumble(){const g=pads().find(x=>x&&x.connected);g?.vibrationActuator?.playEffect('dual-rumble',{duration:18,weakMagnitude:.22,strongMagnitude:0})?.catch(()=>{})}
function nav(dir){
 window.hubUserNav=true;   /* o jogador já navegou (teclado ou controle) */
 const cur=document.activeElement;if((dir==='left'||dir==='right')&&virtualNavigate(dir,cur))return;
 const els=navEls();if(!els.length)return;
 if(!els.includes(cur)){els[0].focus();return}
 const cr=cur.getBoundingClientRect(),cx=cr.left+cr.width/2,cy=cr.top+cr.height/2;let best=null,bs=1e9;
 for(const e of els){if(e===cur)continue;const r=e.getBoundingClientRect(),dx=r.left+r.width/2-cx,dy=r.top+r.height/2-cy;
  if((dir==='left'&&dx>-8)||(dir==='right'&&dx<8)||(dir==='up'&&dy>-8)||(dir==='down'&&dy<8))continue;
  const h=dir==='left'||dir==='right',sc=Math.abs(h?dx:dy)+Math.abs(h?dy:dx)*3;if(sc<bs){bs=sc;best=e}}
 if(best){best.focus({preventScroll:true});(best.closest('#shelves')?alignShelf(best,'smooth'):best.scrollIntoView({block:'nearest',inline:'center',behavior:'smooth'}));rumble()}}

addEventListener('keydown',e=>{
 if(locked()||e.altKey||e.ctrlKey||e.metaKey)return;
 setMode('kb');
 const k=e.key,ae=document.activeElement;
 if(k==='Escape'){e.preventDefault();back();return}
 if(k==='F1'||k==='Home'){e.preventDefault();toggleQuickMenu();return}
 if(!$('#search').hidden){
  if(k==='Backspace'){e.preventDefault();query=query.slice(0,-1);renderSearch();return}
  if((k==='PageDown'||k==='PageUp'||k==='Tab')&&window.HubSearch){e.preventDefault();HubSearch.step(k==='PageUp'||(k==='Tab'&&e.shiftKey)?-1:1);return}
  if(k.length===1&&/[\p{L}\p{N} ]/u.test(k)){e.preventDefault();query+=k;renderSearch();return}
 }
 if(ae&&(ae.tagName==='INPUT'||ae.tagName==='SELECT'))return;
 const dir={ArrowLeft:'left',ArrowRight:'right',ArrowUp:'up',ArrowDown:'down'}[k];
 if(dir){e.preventDefault();nav(dir);return}
 if(k==='Enter'||k===' '){e.preventDefault();if(ae&&ae!==document.body)ae.click();return}
 if($('.modal-backdrop.open'))return;
 if(k==='PageDown'||k==='PageUp'){e.preventDefault();jumpLetter(k==='PageDown'?1:-1);return}
 if(k==='/'){e.preventDefault();openSearch()}
 else if(k==='q'||k==='Q')stepTab(-1);
 else if(k==='e'||k==='E')stepTab(1);
 else if(k==='x'||k==='X'||k==='Delete')options()});

 const padT={};let wasLocked=false,padAHold=null;
function padFire(k,gp){
 padKind=/054c|playstation|dualshock|dualsense|wireless controller/i.test(gp.id)?'ps':'xbox';setMode('pad');
 if(DIRS.includes(k))return nav(k);
 if(k==='a'){const e=document.activeElement;if(e&&e!==document.body)e.click();else nav('down')}
 else if(k==='b')back();else if(k==='x')options();else if(k==='y')openSearch();
 else if(k==='lb')stepTab(-1);else if(k==='rb')stepTab(1);else if(k==='st')toggleQuickMenu();
 else if((k==='lt'||k==='rt')&&!$('.modal-backdrop.open'))jumpLetter(k==='rt'?1:-1)}
function loop(t){
 const gp=pads().find(g=>g&&g.connected),lk=locked();
 if(wasLocked&&!lk)restoreFocus();wasLocked=lk;
 if(gp){
  const b=i=>!!gp.buttons[i]?.pressed,x=gp.axes[0]||0,y=gp.axes[1]||0,
   st={up:b(12)||y<-.55,down:b(13)||y>.55,left:b(14)||x<-.55,right:b(15)||x>.55,a:b(0),b:b(1),x:b(2),y:b(3),lb:b(4),rb:b(5),lt:b(6),rt:b(7),st:b(9)};
   if(st.a&&!padAHold)padAHold={started:t,target:document.activeElement,handled:false};
   if(st.a&&padAHold&&!padAHold.handled&&t-padAHold.started>=650){const target=padAHold.target,game=target?.dataset?.kind==='game'?gameById.get(target.dataset.id):null;if(game?.custom){openGameActions(game.id);padAHold.handled=true}}
   if(!st.a&&padAHold){if(!padAHold.handled&&!lk)padFire('a',gp);padAHold=null}
  for(const k in st){
    if(k==='a')continue;
   if(!st[k]){delete padT[k];continue}
   const first=!(k in padT);
   if(lk){padT[k]=1e15;continue}
   if(first||(DIRS.includes(k)&&t>=padT[k])){padT[k]=t+(first?380:95);padFire(k,gp)}
   }}else if(padAHold)padAHold=null;
 requestAnimationFrame(loop)}
 addEventListener('gamepadconnected',e=>{padKind=/054c|playstation|dualshock|dualsense/i.test(e.gamepad.id)?'ps':'xbox';padLed();toast('Controle conectado. Use A para abrir e segure A em um jogo para ver opções.')});
addEventListener('gamepaddisconnected',padLed);

function initHub(){
 $$('.tab').forEach(t=>t.onclick=()=>goTab(t.dataset.tab));
 $('#bSearch').onclick=openSearch;$('#bAdd').onclick=openPicker;$('#bCfg').onclick=()=>openSettings();$('#openEmus').onclick=()=>{$('#settingsModal').classList.remove('open');goTab('emus')};wireQuickMenu();wireCoverShapes();
  const shelves=$('#shelves');let gameHoldTimer=null,gameHoldId='',gameHoldX=0,gameHoldY=0,suppressGameClickId='';
  const cancelGameHold=()=>{if(gameHoldTimer)clearTimeout(gameHoldTimer);gameHoldTimer=null;gameHoldId=''};
  shelves.addEventListener('pointerdown',e=>{if(e.pointerType==='mouse'&&e.button!==0)return;const tile=e.target.closest('.tile.game[data-kind="game"]'),game=tile&&gameById.get(tile.dataset.id);if(!game?.custom)return;cancelGameHold();gameHoldId=game.id;gameHoldX=e.clientX;gameHoldY=e.clientY;gameHoldTimer=setTimeout(()=>{gameHoldTimer=null;suppressGameClickId=game.id;openGameActions(game.id);setTimeout(()=>{if(suppressGameClickId===game.id)suppressGameClickId=''},1500)},650)});
  shelves.addEventListener('pointermove',e=>{if(gameHoldTimer&&Math.hypot(e.clientX-gameHoldX,e.clientY-gameHoldY)>12)cancelGameHold();if(e.pointerType!=='mouse')return;setMode('mouse')});
 shelves.addEventListener('pointerover',e=>{
  if(e.pointerType!=='mouse'||$('.modal-backdrop.open'))return;
  const tile=e.target.closest('.tile[data-kind]');
  if(!tile||!PIN_KINDS.has(tile.dataset.kind)||tile.contains(e.relatedTarget)||heroItem===tile)return;
  heroFor(tile,false,true);
 });
  ['pointerup','pointercancel','pointerleave'].forEach(type=>shelves.addEventListener(type,cancelGameHold));
  shelves.addEventListener('contextmenu',e=>{if(e.target.closest('.tile.game[data-kind="game"]'))e.preventDefault()});
  shelves.addEventListener('click',e=>{const tile=e.target.closest('.tile.game[data-kind="game"]');if(tile&&tile.dataset.id===suppressGameClickId){e.preventDefault();e.stopImmediatePropagation();suppressGameClickId=''}},true);
 document.addEventListener('focusin',e=>{const t=e.target;if(t.hasAttribute&&t.hasAttribute('data-nav')&&!t.closest('#search'))lastEl=t;if(t.dataset?.kind)heroFor(t)});
 $$('.modal-backdrop').forEach(m=>new MutationObserver(()=>{if(m.classList.contains('open'))m.querySelector('input,select')?.focus();else restoreFocus()}).observe(m,{attributes:true,attributeFilter:['class']}));
 const tick=()=>{$('#clock').textContent=new Date().toLocaleTimeString('pt-BR',{hour:'2-digit',minute:'2-digit'})};tick();setInterval(tick,15000);
 selectedSystem='all';buildOsk();setMode('kb');padLed();renderMain();refreshCoverStatus();requestAnimationFrame(loop)}
/* ===== Áudio do mimic: efeitos de interface + música ambiente generativa (tudo sintetizado, sem arquivos) ===== */
const HubAudio=(()=>{
 const KEY='arcade_audio_v1',AC=window.AudioContext||window.webkitAudioContext;
 const cfg={mode:'all',music:.55,sfx:.7,pack:'classic'};try{Object.assign(cfg,JSON.parse(localStorage.getItem(KEY)||'{}'))}catch{}
 let ctx=null,master,musicBus,sfxBus,musicRev,sfxRev,playing=false,timer=null,bellT=null,moodT=null,moodWant='sony',mood='sony',chordN=0,lastChord=0,live=[],quietUntil=0,winFocus=true,lastMove=0,analyser=null;
 const mtof=m=>440*Math.pow(2,(m-69)/12),rnd=(a,b)=>a+Math.random()*(b-a);
 /* Um "clima" por família de console: acordes longos + sinos esparsos na escala do clima */
 const MOODS={
  sony:{type:'triangle',cut:900,vol:.034,chords:[[50,53,57,60,64],[46,53,57,60,62],[53,57,60,64,67],[43,50,58,62,65]],bells:[74,77,79,81,84],gap:[2.8,6]},
  xbox:{type:'triangle',cut:1000,vol:.034,chords:[[52,55,59,62,66],[48,55,59,64,67],[43,55,59,62,69],[50,57,62,64,69]],bells:[76,79,81,83,86],gap:[2.5,5.5]},
  nintendo:{type:'sine',cut:1400,vol:.04,chords:[[48,55,59,62,64],[45,52,57,60,67],[41,53,57,60,64],[43,50,55,59,64]],bells:[72,74,76,79,81,84],gap:[2,4.5]},
  retro:{type:'sawtooth',cut:650,vol:.017,chords:[[45,52,57,60,64],[41,48,53,57,60],[48,52,55,59,64],[43,50,55,59,62]],bells:[69,72,76,81,84],gap:[1.6,3.6]}
 };
 function makeRev(buf,dest){const c=ctx.createConvolver();c.buffer=buf;const o=ctx.createGain();o.gain.value=.8;c.connect(o);o.connect(dest);return c}
 function build(){
  if(ctx||!AC)return !!ctx;
  ctx=new AC();master=ctx.createGain();master.gain.value=.9;master.connect(ctx.destination);
  musicBus=ctx.createGain();musicBus.gain.value=0;musicBus.connect(master);
  sfxBus=ctx.createGain();sfxBus.gain.value=cfg.sfx;sfxBus.connect(master);
  const len=Math.floor(ctx.sampleRate*2.8),buf=ctx.createBuffer(2,len,ctx.sampleRate);
  for(let c=0;c<2;c++){const d=buf.getChannelData(c);for(let i=0;i<len;i++)d[i]=(Math.random()*2-1)*Math.pow(1-i/len,2.6)}
  musicRev=makeRev(buf,musicBus);sfxRev=makeRev(buf,sfxBus);return true}
 const ok=()=>!!ctx&&ctx.state==='running';
 const sfxOn=()=>ok()&&cfg.mode!=='off'&&cfg.sfx>0;

 /* --- música --- */
 function voice(note,t0,dur,vol,m){
  const f=mtof(note),filt=ctx.createBiquadFilter(),g=ctx.createGain(),send=ctx.createGain();
  filt.type='lowpass';filt.frequency.value=m.cut;filt.Q.value=.4;send.gain.value=.35;
  g.gain.setValueAtTime(0,t0);g.gain.linearRampToValueAtTime(vol,t0+2.4);g.gain.setTargetAtTime(0,t0+dur,1.1);
  filt.connect(g);g.connect(musicBus);g.connect(send);send.connect(musicRev);
  for(const det of[-7,7]){const o=ctx.createOscillator();o.type=m.type;o.frequency.value=f;o.detune.value=det+rnd(-2,2);o.connect(filt);o.start(t0);o.stop(t0+dur+6)}
  live.push({g,end:t0+dur+6})}
 function scheduleChord(){
  if(!playing||!ok())return;
  const m=MOODS[mood],ch=m.chords[chordN++%m.chords.length],t=ctx.currentTime+.05,dur=9;
  live=live.filter(v=>v.end>ctx.currentTime);
  ch.forEach((n,i)=>voice(n,t+i*.07,dur,m.vol,m));
  lastChord=performance.now();timer=setTimeout(scheduleChord,(dur-2.2)*1000)}
 function bell(){
  if(!playing||!ok())return;
  const m=MOODS[mood],f=mtof(m.bells[Math.random()*m.bells.length|0]),t=ctx.currentTime+.02,o=ctx.createOscillator(),g=ctx.createGain(),pan=ctx.createStereoPanner?ctx.createStereoPanner():null,send=ctx.createGain();
  o.type='sine';o.frequency.value=f;g.gain.setValueAtTime(.0001,t);g.gain.linearRampToValueAtTime(.05,t+.012);g.gain.exponentialRampToValueAtTime(.0001,t+3.2);send.gain.value=.9;
  o.connect(g);if(pan){pan.pan.value=rnd(-.6,.6);g.connect(pan);pan.connect(musicBus);pan.connect(send)}else{g.connect(musicBus);g.connect(send)}send.connect(musicRev);
  o.start(t);o.stop(t+3.4);bellT=setTimeout(bell,rnd(m.gap[0],m.gap[1])*1000)}
 /* --- pacote mimic: valsa de cabaré em ré menor ---
    baixo pizzicato no tempo 1, acordeão (duas vozes desafinadas, "musette", com tremolo) nos tempos 2 e 3,
    e uma caixinha de música improvisando a melodia em cima dos acordes. Tudo sintetizado, como o clássico. */
 const MIM={bpm:76,
  /* [baixo, acorde]: Dm | A7 | Dm7 | Gm | B♭ | A7 | Dm | A7 */
  prog:[[38,[50,53,57]],[45,[49,52,55,57]],[38,[50,53,57,60]],[43,[50,55,58]],[46,[50,53,58]],[45,[49,52,55,57]],[38,[50,53,57]],[45,[49,52,55,57]]],
  mel:[62,64,65,67,69,70,73,74,76,77,79,81]};   /* ré menor harmônica, duas oitavas acima */
 let mBar=0,mTimer=null,mNext=0,mLast=null;
 function mPluck(note,t,vol){
  const f=mtof(note),o=ctx.createOscillator(),o2=ctx.createOscillator(),fl=ctx.createBiquadFilter(),g=ctx.createGain();
  o.type='triangle';o.frequency.value=f;o2.type='sine';o2.frequency.value=f*2;
  fl.type='lowpass';fl.frequency.setValueAtTime(1600,t);fl.frequency.exponentialRampToValueAtTime(260,t+.45);
  g.gain.setValueAtTime(.0001,t);g.gain.linearRampToValueAtTime(vol,t+.008);g.gain.exponentialRampToValueAtTime(.0001,t+.95);
  o.connect(fl);o2.connect(fl);fl.connect(g);g.connect(musicBus);
  [o,o2].forEach(x=>{x.start(t);x.stop(t+1)});live.push({g,end:t+1})}
 function mSqueeze(notes,t,dur,vol){
  const fl=ctx.createBiquadFilter(),g=ctx.createGain(),send=ctx.createGain(),lfo=ctx.createOscillator(),lg=ctx.createGain();
  fl.type='lowpass';fl.frequency.value=1500;fl.Q.value=.7;send.gain.value=.25;
  g.gain.setValueAtTime(.0001,t);g.gain.linearRampToValueAtTime(vol,t+.06);g.gain.setValueAtTime(vol,t+dur*.6);g.gain.exponentialRampToValueAtTime(.0001,t+dur);
  lfo.frequency.value=5.5;lg.gain.value=vol*.22;lfo.connect(lg);lg.connect(g.gain);
  fl.connect(g);g.connect(musicBus);g.connect(send);send.connect(musicRev);
  for(const n of notes)for(const det of[-9,9]){const o=ctx.createOscillator();o.type='sawtooth';o.frequency.value=mtof(n);o.detune.value=det;o.connect(fl);o.start(t);o.stop(t+dur+.05)}
  lfo.start(t);lfo.stop(t+dur+.05);live.push({g,end:t+dur+.1})}
 /* caixinha de música: fundamental + parciais metálicos, ataque seco e cauda longa */
 function mBox(note,t,vol,bus,rev){
  bus=bus||musicBus;rev=rev||musicRev;const f=mtof(note),send=ctx.createGain();send.gain.value=.55;send.connect(rev);
  [[1,1,1.9],[2,.22,.7],[4.02,.14,.35]].forEach(([k,a,d])=>{const o=ctx.createOscillator(),g=ctx.createGain();o.type='sine';o.frequency.value=f*k;
   g.gain.setValueAtTime(.0001,t);g.gain.linearRampToValueAtTime(vol*a,t+.003);g.gain.exponentialRampToValueAtTime(.0001,t+d);
   o.connect(g);g.connect(bus);g.connect(send);o.start(t);o.stop(t+d+.05)})}
 function mWaltz(){
  if(!playing||!ok()||cfg.pack!=='mimic')return;
  const beat=60/MIM.bpm,now=ctx.currentTime;if(mNext<now+.05)mNext=now+.12;
  const t=mNext,[root,ch]=MIM.prog[mBar%MIM.prog.length];live=live.filter(v=>v.end>now);
  mPluck(mBar%2?root+7:root,t,.12);                         /* tempo 1: baixo (fundamental e quinta, alternando) */
  mSqueeze(ch,t+beat,beat*.55,.016);mSqueeze(ch,t+beat*2,beat*.55,.014);   /* tempos 2 e 3: acordeão */
  /* melodia: frases curtas que andam por graus vizinhos; no tempo 1 cai numa nota do acorde */
  const pcs=ch.map(n=>n%12),rh=mBar%8===7?[0]:[[0],[0,2],[0,1,2],[0,1.5,2],[1,2],[]][Math.random()*6|0];
  for(const b of rh){
   let i=mLast==null?4:Math.max(0,Math.min(MIM.mel.length-1,mLast+(Math.random()*5|0)-2));
   if(b===0&&!pcs.includes(MIM.mel[i]%12)){const j=MIM.mel.findIndex((n,k)=>Math.abs(k-i)<=2&&pcs.includes(n%12));if(j>=0)i=j}
   mLast=i;mBox(MIM.mel[i],t+b*beat,mBar%8===7?.075:.055)}
  mBar++;mNext=t+beat*3;mTimer=setTimeout(mWaltz,Math.max(50,(mNext-ctx.currentTime-.3)*1000))}

 function start(){
  if(playing||!ok())return;playing=true;const t=ctx.currentTime;
  musicBus.gain.cancelScheduledValues(t);musicBus.gain.setTargetAtTime(cfg.music*.6,t,1.6);
  if(cfg.pack==='mimic'){mNext=0;mLast=null;mWaltz();return}
  scheduleChord();bellT=setTimeout(bell,1800)}
 function stop(){
  if(!playing)return;playing=false;clearTimeout(timer);clearTimeout(bellT);clearTimeout(mTimer);
  if(ctx){const t=ctx.currentTime;musicBus.gain.cancelScheduledValues(t);musicBus.gain.setTargetAtTime(0,t,.45)}}
 function sync(){
  const want=ok()&&cfg.mode==='all'&&cfg.music>0&&!document.hidden&&winFocus&&!locked();
  want?start():stop();
  if(ok()&&playing)musicBus.gain.setTargetAtTime(cfg.music*.6,ctx.currentTime,.2)}
 function setMood(name){
  if(!MOODS[name])return;moodWant=name;clearTimeout(moodT);
  moodT=setTimeout(()=>{
   if(moodWant===mood)return;mood=moodWant;chordN=0;
   if(cfg.pack==='mimic')return;   /* a valsa do mimic é uma só para todos os consoles */
   if(playing&&ok()&&performance.now()-lastChord>3500){      /* troca de clima na hora: solta os acordes antigos e começa o novo */
    const t=ctx.currentTime;live.forEach(v=>{v.g.gain.cancelScheduledValues(t);v.g.gain.setValueAtTime(v.g.gain.value,t);v.g.gain.setTargetAtTime(0,t,.7)});live=[];
    clearTimeout(timer);scheduleChord()}
  },700)}

 /* --- efeitos --- */
 function tone(f,d,o={}){
  if(!sfxOn())return;const{type='sine',vol:v=.15,slide=0,at=0,send=.2,attack=.004}=o,t=ctx.currentTime+at,osc=ctx.createOscillator(),g=ctx.createGain();
  osc.type=type;osc.frequency.setValueAtTime(f,t);if(slide)osc.frequency.exponentialRampToValueAtTime(f*slide,t+d);
  g.gain.setValueAtTime(.0001,t);g.gain.linearRampToValueAtTime(v,t+attack);g.gain.exponentialRampToValueAtTime(.0001,t+d);
  osc.connect(g);g.connect(sfxBus);if(send){const s=ctx.createGain();s.gain.value=send;g.connect(s);s.connect(sfxRev)}
  osc.start(t);osc.stop(t+d+.05)}
 function swoosh(d,f0,f1,v,at=0){
  if(!sfxOn())return;const t=ctx.currentTime+at,n=Math.floor(ctx.sampleRate*d),buf=ctx.createBuffer(1,n,ctx.sampleRate),a=buf.getChannelData(0);
  for(let i=0;i<n;i++)a[i]=Math.random()*2-1;
  const s=ctx.createBufferSource(),fl=ctx.createBiquadFilter(),g=ctx.createGain();s.buffer=buf;fl.type='bandpass';fl.Q.value=1.2;
  fl.frequency.setValueAtTime(f0,t);fl.frequency.exponentialRampToValueAtTime(f1,t+d);
  g.gain.setValueAtTime(.0001,t);g.gain.linearRampToValueAtTime(v,t+d*.3);g.gain.exponentialRampToValueAtTime(.0001,t+d);
  s.connect(fl);fl.connect(g);g.connect(sfxBus);s.start(t)}
 const SFX={
  move:dir=>tone(dir==='left'||dir==='up'?740:830,.07,{type:'triangle',vol:.09,send:.12}),
  select:()=>{tone(587,.14,{vol:.14});tone(880,.22,{at:.06,vol:.12,send:.3})},
  back:()=>{tone(698,.12,{vol:.12,slide:.82});tone(494,.2,{at:.07,vol:.11,send:.3})},
  tab:()=>{swoosh(.16,500,1800,.05);tone(660,.1,{vol:.08,at:.03})},
  open:()=>{[523,659,784].forEach((f,i)=>tone(f,.32,{at:i*.05,vol:.08,send:.35}))},
  key:()=>tone(1250,.03,{type:'square',vol:.035,send:0}),
  launch:()=>{swoosh(.7,300,3500,.08);tone(220,.7,{type:'sawtooth',vol:.05,slide:5});[784,988,1319].forEach((f,i)=>tone(f,.6,{at:.35+i*.07,vol:.09,send:.45}))},
  boot:()=>[392,523,659,784].forEach((f,i)=>tone(f,1.4,{at:i*.11,vol:.09,send:.6,attack:.03})),
  /* avisos (cartões no canto): aviso comum, sucesso, atenção e "download concluído" */
  notify:()=>{tone(988,.16,{vol:.07,send:.3});tone(1319,.28,{at:.09,vol:.06,send:.4})},
  success:()=>[659,784,1047].forEach((f,i)=>tone(f,.34,{at:i*.07,vol:.08,send:.4})),
  alert:()=>{tone(466,.18,{type:'triangle',vol:.11,send:.2});tone(349,.32,{type:'triangle',vol:.1,at:.14,send:.3})},
  done:()=>{swoosh(.35,600,2800,.04);[523,659,784,1047].forEach((f,i)=>tone(f,.5,{at:.08+i*.08,vol:.085,send:.5}));tone(1568,.9,{at:.42,vol:.07,send:.6,attack:.01})}};
 /* efeitos do pacote mimic: estalos de dedo, caixinha de música, cortina e rufar de tambor */
 function snap(d,f,v,at=0,q=5){
  if(!sfxOn())return;const t=ctx.currentTime+at,n=Math.max(16,Math.floor(ctx.sampleRate*d)),buf=ctx.createBuffer(1,n,ctx.sampleRate),a=buf.getChannelData(0);
  for(let i=0;i<n;i++)a[i]=(Math.random()*2-1)*Math.pow(1-i/n,3);
  const s=ctx.createBufferSource(),fl=ctx.createBiquadFilter(),g=ctx.createGain();s.buffer=buf;fl.type='bandpass';fl.frequency.value=f;fl.Q.value=q;g.gain.value=v;
  s.connect(fl);fl.connect(g);g.connect(sfxBus);s.start(t)}
 const box=(note,vol,at=0)=>{if(sfxOn())mBox(note,ctx.currentTime+at,vol,sfxBus,sfxRev)};
 const SFX_M={
  move:dir=>{snap(.03,dir==='left'||dir==='up'?2500:3100,.29,0,2.2);tone(dir==='left'||dir==='up'?1180:1320,.04,{type:'sine',vol:.03,send:.05})},   /* estalo de dedo */
  select:()=>{box(74,.12);box(81,.1,.07)},                                   /* caixinha: ré → lá */
  back:()=>{tone(392,.16,{type:'triangle',vol:.1,slide:.94,send:.15});tone(293.7,.26,{type:'triangle',vol:.09,at:.08,send:.25})},   /* pizzicato descendo */
  tab:()=>{swoosh(.24,1400,320,.06);snap(.025,2200,.35,.05)},               /* cortina passando */
  open:()=>[62,65,69,74].forEach((n,i)=>box(n,.08,i*.045)),                 /* arpejo de ré menor, como uma harpa */
  key:()=>snap(.022,3800,.08,0,2),                                          /* máquina de escrever */
  launch:()=>{                                                              /* rufar de tambor, cortina sobe, "tcharam" */
   for(let i=0;i<14;i++)snap(.04,1700+i*40,.11+i*.012,i*.038,1.4);
   swoosh(.6,250,2600,.06,.05);
   [62,69,74,77].forEach((n,i)=>box(n,.1,.6+i*.03));tone(73.4,.9,{type:'triangle',vol:.14,at:.6,send:.2})},
  boot:()=>[[74,0],[81,.15],[77,.3],[73,.52],[74,.7]].forEach(([n,at],i)=>box(n,i===4?.13:.1,at)),   /* o tema do mimic */
  notify:()=>{box(81,.08);box(86,.07,.08)},                                  /* plim da caixinha */
  success:()=>[74,78,81].forEach((n,i)=>box(n,.09,i*.06)),                   /* ré maior subindo */
  alert:()=>{tone(311,.2,{type:'triangle',vol:.1,send:.2});tone(233,.34,{type:'triangle',vol:.1,at:.15,send:.3})},   /* pizzicato grave */
  done:()=>{for(let i=0;i<6;i++)snap(.035,1900+i*60,.1+i*.015,i*.04,1.4);[74,78,81,86].forEach((n,i)=>box(n,.11,.28+i*.07))}};   /* rufar curto + "tcharam" */
 /* som de cada aviso, pelo tipo da mensagem (mesmas regras de cor/ícone do cartão) */
 let lastNote=0;
 function notifySound(msg){
  if(cfg.notify===false)return;
  const s=String(msg||''),low=s.toLowerCase(),now=performance.now();
  if(!s||/^(áudio|pacote de som)/i.test(s)||now-lastNote<250)return;   /* o atalho M já toca o próprio som */
  lastNote=now;
  const name=/(erro|falh|não foi|não consegui|nao foi|inválid|bloquead|sem conexão|offline|cancelad)/.test(low)?'alert'
   :/✓/.test(s)&&/(baixad|downloaded|descargad)/.test(low)?'done'
   :/(pronto|instalad|salv|adicionad|configurad|conclu|feito|✓)/.test(low)?'success':'notify';
  play(name)}
 function play(name,arg){
  if(!sfxOn())return;
  if(name==='move'){const n=performance.now();if(n<quietUntil||n-lastMove<65)return;lastMove=n}
  try{(cfg.pack==='mimic'?SFX_M:SFX)[name]?.(arg)}catch{}}
 /* troca de pacote: solta a música atual e começa a do pacote novo */
 function setPack(p){
  if(p!=='mimic')p='classic';if(cfg.pack===p)return;cfg.pack=p;save();
  if(ctx){const t=ctx.currentTime;live.forEach(v=>{try{v.g.gain.cancelScheduledValues(t);v.g.gain.setTargetAtTime(0,t,.25)}catch{}});live=[]}
  stop();setTimeout(sync,700)}

 function unlock(){
  if(!AC)return;build();
  if(ctx.state!=='running')ctx.resume().then(()=>{if(ctx.state==='running'){if(!unlock.did){unlock.did=true;if(cfg.mode!=='off')(cfg.pack==='mimic'?SFX_M:SFX).boot()}sync()}}).catch(()=>{});
  else sync()}
 function save(){try{localStorage.setItem(KEY,JSON.stringify(cfg))}catch{}}
 function apply(){if(sfxBus)sfxBus.gain.value=cfg.sfx;sync()}
 const MODES=['all','sfx','off'],LABEL={all:'Música e efeitos',sfx:'Só efeitos',off:'Mudo'},ICON={all:'🔊',sfx:'🔉',off:'🔇'};
 addEventListener('blur',()=>{winFocus=false;sync()});addEventListener('focus',()=>{winFocus=true;sync()});
 document.addEventListener('visibilitychange',sync);setInterval(sync,500);
 const PACKS={classic:'Clássico',mimic:'mimic · Cabaré'};
 return{cfg,MODES,LABEL,ICON,PACKS,unlock,play,notifySound,setMood,setPack,sync,save,apply,
  setNotify(on){cfg.notify=!!on;save()},
  quiet:ms=>{quietUntil=performance.now()+ms},
  cycle(){cfg.mode=MODES[(MODES.indexOf(cfg.mode)+1)%3];save();apply();return cfg.mode},
  setMode(m){cfg.mode=m;save();apply()},setMusic(v){cfg.music=v;save();apply()},setSfx(v){cfg.sfx=v;save();apply()},
  level(){if(!ctx)return -1;if(!analyser){analyser=ctx.createAnalyser();analyser.fftSize=2048;master.connect(analyser)}const d=new Float32Array(2048);analyser.getFloatTimeDomainData(d);let s=0,p=0;for(const x of d){s+=x*x;p=Math.max(p,Math.abs(x))}return{rms:Math.sqrt(s/d.length),peak:p}},
  get state(){return{ctx:ctx&&ctx.state,playing,mood}}}
})();
function hubAudioMood(s){const b=s?.brand;HubAudio.setMood(b==='Sony'?'sony':b==='Microsoft'?'xbox':b==='Nintendo'?'nintendo':s?'retro':'sony')}
function hubAudioUi(){
 const c=HubAudio.cfg,b=$('#bSnd');if(b){const wave={all:'<path d="M15.5 8.5a5 5 0 0 1 0 7"/><path d="M18.5 5.5a9 9 0 0 1 0 13"/>',sfx:'<path d="M15.5 8.5a5 5 0 0 1 0 7"/>',off:'<path d="M16 9l5 6M21 9l-5 6"/>'}[c.mode]||'';
  b.innerHTML='<svg viewBox="0 0 24 24"><path d="M4 9h4l5-4v14l-5-4H4z"/>'+wave+'</svg>';b.dataset.tip='Áudio: '+HubAudio.LABEL[c.mode]+' (M)';b.removeAttribute('title');b.setAttribute('aria-label','Áudio: '+HubAudio.LABEL[c.mode])}
 const m=$('#audMode'),a=$('#audMusic'),e=$('#audSfx'),pk=$('#audPack');if(m)m.value=c.mode;if(pk)pk.value=c.pack||'classic';if(a)a.value=Math.round(c.music*100);if(e)e.value=Math.round(c.sfx*100)}
function hubAudioCycle(){
 const m=HubAudio.cycle();hubAudioUi();toast('Áudio: '+HubAudio.LABEL[m]);HubAudio.play('select')}
(function hubAudioWire(){
 const wrap=(name,fn)=>{const o=window[name];if(typeof o!=='function')return;window[name]=function(){return fn(o,this,arguments)}};
 ['keydown','pointerdown','touchstart'].forEach(t=>addEventListener(t,()=>HubAudio.unlock(),{capture:true}));
 wrap('padFire',(o,t,a)=>{HubAudio.unlock();return o.apply(t,a)});
 wrap('renderMain',(o,t,a)=>{HubAudio.quiet(400);const r=o.apply(t,a);clearTimeout(hubAudioWire.pf);hubAudioWire.pf=setTimeout(heroPrefetchAll,500);return r});
 wrap('back',(o,t,a)=>{const had=$('.modal-backdrop.open')||!$('#search').hidden||tab!=='systems';if(had)HubAudio.play('back');return o.apply(t,a)});
 wrap('stepTab',(o,t,a)=>{if($('#search').hidden&&!$('.modal-backdrop.open'))HubAudio.play('tab');return o.apply(t,a)});
 wrap('openSearch',(o,t,a)=>{if($('#search').hidden){HubAudio.quiet(300);HubAudio.play('open')}return o.apply(t,a)});
 wrap('launchGame',(o,t,a)=>{HubAudio.play('launch');return o.apply(t,a)});
 wrap('toast',(o,t,a)=>{HubAudio.notifySound(a[0]);return o.apply(t,a)});   /* cada aviso no canto toca um som */
 if($('#audNotify')){$('#audNotify').checked=HubAudio.cfg.notify!==false;$('#audNotify').onchange=e=>{HubAudio.setNotify(e.target.checked);if(e.target.checked)HubAudio.play('done')}}
 wrap('openSettings',(o,t,a)=>{const r=o.apply(t,a);hubAudioUi();return r});
 document.addEventListener('focusin',e=>{const t=e.target;if(t.hasAttribute&&t.hasAttribute('data-nav'))HubAudio.play('move')},true);
 document.addEventListener('click',e=>{
  const t=e.target.closest&&e.target.closest('.key,.tab,.choice,.tile,.ibtn,.cta,.primary,.secondary');if(!t||t.id==='bSnd')return;
  HubAudio.play(t.classList.contains('key')?'key':t.classList.contains('tab')?'tab':'select')},true);
 $$('.modal-backdrop').forEach(m=>new MutationObserver(()=>{HubAudio.quiet(350);if(m.classList.contains('open'))HubAudio.play('open')}).observe(m,{attributes:true,attributeFilter:['class']}));
 addEventListener('keydown',e=>{
  if((e.key!=='m'&&e.key!=='M')||e.ctrlKey||e.altKey||e.metaKey||locked())return;
  const ae=document.activeElement;if((ae&&(ae.tagName==='INPUT'||ae.tagName==='SELECT'))||!$('#search').hidden)return;hubAudioCycle()});
 $('#bSnd').onclick=hubAudioCycle;
 $('#audMode').onchange=e=>{HubAudio.setMode(e.target.value);hubAudioUi()};
 /* pacote de som: troca na hora e toca a abertura do pacote escolhido como amostra */
 if($('#audPack'))$('#audPack').onchange=e=>{HubAudio.unlock();HubAudio.setPack(e.target.value);hubAudioUi();setTimeout(()=>HubAudio.play('boot'),120);toast('Pacote de som: '+HubAudio.PACKS[HubAudio.cfg.pack])};
 $('#audMusic').oninput=e=>HubAudio.setMusic(e.target.value/100);
 $('#audSfx').oninput=e=>HubAudio.setSfx(e.target.value/100);
 $('#audSfx').onchange=()=>HubAudio.play('select');
 hubAudioUi();setTimeout(()=>{heroWarmIndexes();heroPrefetchAll()},900)})();

async function pickInto(kind,inputId,btn){
 btn.disabled=true;
 try{const r=await bridgeRequest('/pick',{kind});if(r.path)$('#'+inputId).value=r.path}
 catch(err){const detail=/failed to fetch|networkerror|load failed/i.test(err.message)?'O mimic não respondeu. Feche e abra de novo pelo mimic.exe.':err.message;toast('Não foi possível abrir o seletor: '+detail)}
 finally{btn.disabled=false}}
$('#browseEmulatorExe').addEventListener('click',()=>pickInto('app','localEmulatorExe',$('#browseEmulatorExe')));
$('#browseGamesFolder').addEventListener('click',()=>pickInto('folder','localGamesFolder',$('#browseGamesFolder')));
$('#addEmulatorSelect').addEventListener('change',addEmulatorInfo);
/* ===== Biblioteca inteligente: reconhece o nome real do jogo e procura a capa (não altera arquivos no disco) ===== */
const SMART_V=2;
const SMART_ARCADE=new Set(['arcade','mame','neogeo']);
const SMART_ROM_EXT=/\.(zip|7z|rar|iso|bin|cue|img|mdf|nrg|chd|cso|pbp|ecm|m3u|gdi|cdi|rvz|gcz|wbfs|wia|ciso|nes|fds|unf|sfc|smc|fig|swc|gb|gbc|gba|nds|3ds|cia|cci|n64|z64|v64|ndd|gen|md|smd|sms|gg|sg|32x|pce|sgx|a26|a52|a78|j64|jag|lnk|exe|pkg|elf|rom|col|int|vec|ws|wsc|ngp|ngc|lnx|vb|adf|d64|t64|tap|prg|dsk)$/i;
/* Nomes de arquivo curtos do MAME/FBNeo -> título real (funciona sem internet; o que faltar vem das listas do libretro-database) */
const SMART_ARCADE_TXT=`neogeo|Neo Geo BIOS
nam1975|NAM-1975
bstars|Baseball Stars Professional
bstars2|Baseball Stars 2
cyberlip|Cyber-Lip
lbowling|League Bowling
superspy|The Super Spy
mutnat|Mutation Nation
socbrawl|Soccer Brawl
ncombat|Ninja Combat
ncommand|Ninja Commando
sengoku|Sengoku / Sengoku Denshou
sengoku2|Sengoku 2 / Sengoku Denshou 2
sengoku3|Sengoku 3 / Sengoku Denshou 2001
countb|3 Count Bout / Fire Suplex
alpham2|Alpha Mission II / ASO II - Last Guardian
aodk|Aggressors of Dark Kombat / Tsuukai GANGAN Koushinkyoku
aof|Art of Fighting / Ryuuko no Ken
aof2|Art of Fighting 2 / Ryuuko no Ken 2
aof3|Art of Fighting 3 - The Path of the Warrior / Art of Fighting - Ryuuko no Ken Gaiden
bjourney|Blue's Journey / Raguy
burningf|Burning Fight
crsword|Crossed Swords
crsword2|Crossed Swords 2
doubledr|Double Dragon
eightman|Eight Man
fatfury1|Fatal Fury - King of Fighters / Garou Densetsu - Shukumei no Tatakai
fatfury2|Fatal Fury 2 / Garou Densetsu 2 - Arata-naru Tatakai
fatfury3|Fatal Fury 3 - Road to the Final Victory / Garou Densetsu 3 - Haruka-naru Tatakai
fatfursp|Fatal Fury Special / Garou Densetsu Special
flipshot|Battle Flip Shot
galaxyfg|Galaxy Fight - Universal Warriors
garou|Garou - Mark of the Wolves
gpilots|Ghost Pilots
goalx3|Goal! Goal! Goal!
gururin|Gururin
ironclad|Ironclad / Choutetsu Brikin'ger
irrmaze|The Irritating Maze / Ultra Denryu Iraira Bou
janshin|Janshin Densetsu - Quest of Jongmaster
joyjoy|Joy Joy Kid / Puzzled
kabukikl|Kabuki Klash - Far East of Eden / Tengai Makyou Shinden - Far East of Eden
karnovr|Karnov's Revenge / Fighter's History Dynamite
kizuna|Kizuna Encounter - Super Tag Battle / Fu'un Super Tag Battle
kof94|The King of Fighters '94
kof95|The King of Fighters '95
kof96|The King of Fighters '96 - The Slugfest / King of Fighters '96 - Dream Match Never Ends
kof97|The King of Fighters '97
kof98|The King of Fighters '98 - The Slugfest / King of Fighters '98 - Dream Match Never Ends
kof99|The King of Fighters '99 - Millennium Battle
kof2000|The King of Fighters 2000
kof2001|The King of Fighters 2001
kof2002|The King of Fighters 2002 - Challenge to Ultimate Battle
kof2003|The King of Fighters 2003
kotm|King of the Monsters
kotm2|King of the Monsters 2 - The Next Thing
lastblad|The Last Blade / Bakumatsu Roman - Gekka no Kenshi
lastbld2|The Last Blade 2 / Bakumatsu Roman - Dai Ni Maku Gekka no Kenshi
legendos|Legend of Success Joe / Ashita no Joe Densetsu
lresort|Last Resort
maglord|Magician Lord
magdrop2|Magical Drop II
magdrop3|Magical Drop III
mahretsu|Mahjong Kyo Retsuden
marukodq|Chibi Marukochan Deluxe Quiz
matrim|Matrimelee / Shin Gouketsuji Ichizoku Toukon
miexchng|Money Idol Exchanger
mosyougi|Syougi No Tatsujin - Master of Syougi
mslug|Metal Slug - Super Vehicle-001
mslug2|Metal Slug 2 - Super Vehicle-001/II
mslug3|Metal Slug 3
mslug4|Metal Slug 4
mslug5|Metal Slug 5
mslugx|Metal Slug X - Super Vehicle-001
neobombe|Neo Bomberman
neocup98|Neo-Geo Cup '98 - The Road to the Victory
neodrift|Neo Drift Out - New Technology
neomrdo|Neo Mr. Do!
ninjamas|Ninja Master's - Haoh-ninpo-cho
nitd|Nightmare in the Dark
overtop|Over Top
panicbom|Panic Bomber
pbobbl2n|Puzzle Bobble 2 / Bust-A-Move Again
pbobblen|Puzzle Bobble / Bust-A-Move
pgoal|Pleasure Goal / Futsal - 5 on 5 Mini Soccer
pnyaa|Pochi and Nyaa
popbounc|Pop 'n Bounce / Gapporin
preisle2|Prehistoric Isle 2
pspikes2|Power Spikes II
puzzldpr|Puzzle De Pon! R!
puzzledp|Puzzle De Pon!
quizdais|Quiz Daisousa Sen - The Last Count Down
quizdai2|Quiz Meitantei Neo & Geo - Quiz Daisousa Sen part 2
quizkof|Quiz King of Fighters
ragnagrd|Ragnagard / Shin-Oh-Ken
rbff1|Real Bout Fatal Fury / Real Bout Garou Densetsu
rbff2|Real Bout Fatal Fury 2 - The Newcomers / Real Bout Garou Densetsu 2 - The Newcomers
rbffspec|Real Bout Fatal Fury Special / Real Bout Garou Densetsu Special
ridhero|Riding Hero
roboarmy|Robo Army
rotd|Rage of the Dragons
s1945p|Strikers 1945 Plus
samsho|Samurai Shodown / Samurai Spirits
samsho2|Samurai Shodown II / Shin Samurai Spirits - Haohmaru Jigokuhen
samsho3|Samurai Shodown III - Blades of Blood / Samurai Spirits - Zankurou Musouken
samsho4|Samurai Shodown IV - Amakusa's Revenge / Samurai Spirits - Amakusa Kourin
samsho5|Samurai Shodown V / Samurai Spirits Zero
samsh5sp|Samurai Shodown V Special / Samurai Spirits Zero Special
savagere|Savage Reign / Fu'un Mokushiroku - Kakutou Sousei
sdodgeb|Super Dodge Ball / Kunio no Nekketsu Toukyuu Densetsu
shocktro|Shock Troopers
shocktr2|Shock Troopers - 2nd Squad
spinmast|Spin Master / Miracle Adventure
ssideki|Super Sidekicks / Tokuten Ou
ssideki2|Super Sidekicks 2 - The World Championship / Tokuten Ou 2 - Real Fight Football
ssideki3|Super Sidekicks 3 - The Next Glory / Tokuten Ou 3 - Eikou e no Chousen
ssideki4|The Ultimate 11 - The SNK Football Championship / Tokuten Ou - Honoo no Libero
stakwin|Stakes Winner / Stakes Winner - GI Kinzen Seiha e no Michi
stakwin2|Stakes Winner 2
strhoop|Street Hoop / Street Slam / Dunk Dream
svc|SNK vs. Capcom - SVC Chaos
tophuntr|Top Hunter - Roddy & Cathy
tpgolf|Top Player's Golf
trally|Thrash Rally
turfmast|Neo Turf Masters / Big Tournament Golf
twinspri|Twinkle Star Sprites
tws96|Tecmo World Soccer '96
viewpoint|Viewpoint
wh1|World Heroes
wh2|World Heroes 2
wh2j|World Heroes 2 Jet
whp|World Heroes Perfect
wjammers|Windjammers / Flying Power Disc
zedblade|Zed Blade / Operation Ragnarok
zupapa|Zupapa!
2020bb|2020 Super Baseball
bangbead|Bang Bead
fbfrenzy|Football Frenzy
pacman|Pac-Man
mspacman|Ms. Pac-Man
galaga|Galaga
dkong|Donkey Kong
dkongjr|Donkey Kong Junior
digdug|Dig Dug
frogger|Frogger
invaders|Space Invaders
1942|1942
1943|1943 - The Battle of Midway
sf2|Street Fighter II - The World Warrior
sf2ce|Street Fighter II' - Champion Edition
sf2hf|Street Fighter II' Turbo - Hyper Fighting
ssf2|Super Street Fighter II - The New Challengers
ssf2t|Super Street Fighter II Turbo
sfa|Street Fighter Alpha - Warriors' Dreams
sfa2|Street Fighter Alpha 2
sfa3|Street Fighter Alpha 3
xmcota|X-Men - Children of the Atom
mvsc|Marvel vs. Capcom - Clash of Super Heroes
dino|Cadillacs and Dinosaurs
punisher|The Punisher
avsp|Alien vs. Predator
ddtod|Dungeons & Dragons - Tower of Doom
kod|The King of Dragons
captcomm|Captain Commando
tmnt|Teenage Mutant Ninja Turtles
simpsons|The Simpsons
mk|Mortal Kombat
mk2|Mortal Kombat II
nbajam|NBA Jam
rampage|Rampage
bublbobl|Bubble Bobble
rtype|R-Type
gradius|Gradius
gng|Ghosts'n Goblins
ffight|Final Fight
strider|Strider`;
const SMART_ARCADE_NAMES=Object.fromEntries(SMART_ARCADE_TXT.split('\n').map(l=>{const i=l.indexOf('|');return[l.slice(0,i).toLowerCase(),l.slice(i+1)]}));
/* repositórios de capas para sistemas de arcade (o Libretro nomeia de formas diferentes) */
const SMART_REPO_PREF={neogeo:['SNK_-_Neo_Geo','SNK_-_Neo_Geo_MVS','FBNeo_-_Arcade_Games','MAME'],arcade:['FBNeo_-_Arcade_Games','MAME'],mame:['MAME','FBNeo_-_Arcade_Games']};
const SMART_REPO_HINT={neogeo:/neo.?geo(?!.*(cd|pocket))|fbneo|mame/i,arcade:/fbneo|mame|arcade/i,mame:/mame|fbneo|arcade/i};

/* --- limpeza de nomes de arquivo comuns --- */
function smartCase(s){const small=new Set(['of','the','and','a','an','in','to','vs','for','on','at','de','do','da']);return s.split(' ').map((w,i)=>!w?w:(i>0&&small.has(w)?w:w[0].toUpperCase()+w.slice(1))).join(' ')}
function smartCleanTitle(raw){
 let s=String(raw||'').trim();if(!s)return'';
 for(let i=0;i<2&&SMART_ROM_EXT.test(s);i++)s=s.replace(SMART_ROM_EXT,'');
 s=s.replace(/\[[^\]]*\]/g,' ').replace(/\(([^)]*)\)/g,(m,inner)=>/disc|disk|cd\s*\d/i.test(inner)?m:' ');
 s=/\s/.test(s.trim())?s.replace(/_/g,' '):s.replace(/[._]+/g,' ');
 if(!/\s/.test(s.trim())){const t=s.replace(/([a-z])([A-Z])/g,'$1 $2').replace(/([A-Z])([A-Z][a-z])/g,'$1 $2');if(t!==s)s=t[0].toUpperCase()+t.slice(1)}
 s=s.replace(/\s+/g,' ').replace(/[\s-]+$/,'').replace(/^[\s-]+/,'').trim();
 if(s&&/\s/.test(s)&&s===s.toLowerCase())s=smartCase(s);
 return s||String(raw||'').trim()}
function smartRawOf(g){
 if(g.archiveTitle)return g.archiveTitle;
 if(g.rawName)return g.rawName;
 const f=String(g.fileName||'').replace(/\\/g,'/').split('/').pop(),stem=f.replace(SMART_ROM_EXT,'');
 if(stem&&!/^(?:track|disc|disk|data|game|rom|eboot|bin|iso)(?:\s*\d*)?$/i.test(stem))return stem;
 return g.title||stem||''}

/* --- listas oficiais (libretro-database) para nomes curtos que o dicionário não conhece --- */
const SMART_DAT_FILES=['FBNeo - Arcade Games.dat','MAME 2003-Plus.dat'];
let smartDatP=null;
function smartParseDat(text,map){
 const re=/^game\s*\(\s*\r?\n([\s\S]*?)^\)/gm;let m;
 while((m=re.exec(text))){
  const b=m[1],n=/^\s*name\s+"?([^"\r\n]+?)"?\s*$/m.exec(b),d=/^\s*description\s+"([^"]*)"/m.exec(b);
  if(!n||!d||d[1]===n[1])continue;
  const k=n[1].toLowerCase();if(!map.has(k))map.set(k,d[1]);
  const z=/rom\s*\(\s*name\s+"?([^"\s]+?)\.(?:zip|7z)"?\s/i.exec(b);if(z&&!map.has(z[1].toLowerCase()))map.set(z[1].toLowerCase(),d[1])}}
function smartArcadeDat(){
 if(smartDatP)return smartDatP;
 smartDatP=(async()=>{
  const key='arcade-dat:v1',cached=await readCoverBlob(key);
  if(cached?.entries&&cached.savedAt>Date.now()-30*864e5)return new Map(cached.entries);
  const map=new Map();
  for(const f of SMART_DAT_FILES){try{const r=await fetch('https://raw.githubusercontent.com/libretro/libretro-database/master/dat/'+encodeURIComponent(f));if(r.ok)smartParseDat(await r.text(),map)}catch{}}
  if(map.size){try{await saveCoverBlob(key,{savedAt:Date.now(),entries:[...map]})}catch{}return map}
  if(cached?.entries)return new Map(cached.entries);
  setTimeout(()=>{smartDatP=null},600000);return null})();
 return smartDatP}

/* --- quais repositórios de capas existem de verdade --- */
let smartReposP=null;
function smartRepoNames(){
 if(smartReposP)return smartReposP;
 smartReposP=(async()=>{
  const key='libretro-repos:v1',cached=await readCoverBlob(key);
  if(cached?.names&&cached.savedAt>Date.now()-30*864e5)return new Set(cached.names);
  try{
   const names=[];for(let page=1;page<=4;page++){const list=await heroJson(`https://api.github.com/orgs/libretro-thumbnails/repos?per_page=100&page=${page}`);names.push(...list.map(x=>x.name));if(list.length<100)break}
   if(names.length){try{await saveCoverBlob(key,{savedAt:Date.now(),names})}catch{}return new Set(names)}
  }catch{}
  if(cached?.names)return new Set(cached.names);
  setTimeout(()=>{smartReposP=null},600000);return null})();
 return smartReposP}
async function smartReposFor(sys){
 const main=COVER_TEST_REPOS[sys],pref=SMART_REPO_PREF[sys];
 if(!pref)return main?[main]:[];
 const existing=await smartRepoNames();if(!existing)return pref;
 const hint=SMART_REPO_HINT[sys],found=[...pref.filter(r=>existing.has(r)),...[...existing].filter(r=>hint.test(r)&&!pref.includes(r))];
 return found.length?found:pref}

/* --- reconhecimento --- */
async function smartResolve(g){
 const raw=smartRawOf(g);g.rawName=raw;let title=null,match=null;
 if(g.matched&&g.title){title=g.title;match=g.title}
 else if(g.archiveTitle){title=smartCleanTitle(g.archiveTitle)||g.archiveTitle;match=title}
 if(SMART_ARCADE.has(g.system)){
  const key=raw.replace(SMART_ROM_EXT,'').toLowerCase();let full=SMART_ARCADE_NAMES[key];
  if(!full&&/^[a-z0-9_]{2,16}$/.test(key)){const dat=await smartArcadeDat();full=dat?.get(key)}
  if(full){match=full;title=full.split(' / ')[0]}}
 if(!title)title=smartCleanTitle(raw)||g.title;
 return{title,match:match||title}}
async function smartCover(g,matchTitle){
 const nativeCover=String(g.coverUrl||'').startsWith('http://127.0.0.1:47831/cover?');if(g.coverSerial||(g.coverUrl&&!g.coverAuto&&!nativeCover))return false;
 const repos=await smartReposFor(g.system);if(!repos.length)return false;
 let queried=false;
 for(const repo of repos){
  const idx=await thumbIndexRepo(repo,'Named_Boxarts');if(!idx)continue;queried=true;
  const name=thumbPick(idx,matchTitle)||(matchTitle!==g.title?thumbPick(idx,g.title):null);
  if(name){g.coverUrl=thumbUrl(repo,'Named_Boxarts',name);g.coverCacheKey='lr|'+repo+'|'+name;g.coverAuto=true;return true}}
 return queried?false:null}   /* null = não deu para consultar agora; tenta de novo depois */

let smartRunning=false,smartTimer=null;
function smartSchedule(delay){
 clearTimeout(smartTimer);
 smartTimer=setTimeout(()=>{if(smartRunning){smartSchedule(1200);return}smartPass(false)},Math.max(300,delay||900));
}
function smartYield(){return new Promise(resolve=>setTimeout(resolve,0))}
function smartRefreshUi(){
 document.querySelectorAll('.tile.game[data-id]').forEach(tile=>{
  const g=gameById.get(tile.dataset.id);if(!g||g.id==='add')return;
  const gn=tile.querySelector('.gn');if(gn&&gn.textContent!==g.title)gn.textContent=g.title;
  if(g.coverUrl||g.coverSerial){const img=tile.querySelector('.cover-art');if(img){img.hidden=false;loadCoverArt(g,tile)}}});
 if(lastEl?.isConnected&&lastEl.dataset?.kind==='game')heroFor(lastEl)}
async function smartPass(force){
 if(smartRunning){if(!force)smartSchedule(1200);return null}
 smartRunning=true;let renamed=0,covers=0,pending=0,processed=0;
 const status=$('#smartStatus');
 try{
  const todo=customGames.filter(g=>g&&g.custom&&!g.standaloneExe&&(force||g.smartV!==SMART_V));
  if(!todo.length){if(status)status.textContent='Biblioteca já está atualizada.';return{renamed,covers,pending,total:0}}
  if(status)status.textContent=`Preparando reconhecimento de ${todo.length} jogo(s)…`;
  let cursor=0;
  async function recognitionWorker(){
   while(cursor<todo.length){
    const g=todo[cursor++];
    try{
     if(force){delete g.smartV;if(g.coverAuto){delete g.coverUrl;delete g.coverCacheKey;delete g.coverAuto}}
     const r=await smartResolve(g);
     if(r.title&&r.title!==g.title){g.title=r.title;renamed++}
     const c=await smartCover(g,r.match);
     if(c)covers++;
     if(c===null)pending++;else g.smartV=SMART_V;
    }catch(error){pending++;console.warn('Reconhecimento adiado para',g.title,error)}
    processed++;
    if(processed%8===0||processed===todo.length){
     if(status)status.textContent=`Reconhecimento em segundo plano: ${processed}/${todo.length} · ${renamed} nome(s) ajustado(s) · ${covers} capa(s) encontrada(s).`;
     await smartYield();
    }
   }
  }
  await Promise.all(Array.from({length:Math.min(3,todo.length)},()=>recognitionWorker()));
  try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch(error){console.warn('Não foi possível salvar os resultados do reconhecimento.',error)}
  if(renamed||covers){smartRefreshUi();toast(`Biblioteca: ${renamed} nome(s) reconhecido(s) · ${covers} capa(s) encontrada(s).`)}
  if(status)status.textContent=`Análise concluída: ${processed} jogo(s) verificado(s), ${renamed} nome(s) ajustado(s), ${covers} capa(s) encontrada(s).${pending?' '+pending+' item(ns) serão tentados novamente quando houver conexão.':''}`;
  if(pending)setTimeout(()=>smartSchedule(100),600000);
  return{renamed,covers,pending,total:todo.length}
 }finally{smartRunning=false}}
/* Reconhecimento pelo CONTEÚDO da ROM (CRC dentro do ZIP; .smd desembaralhado no programa) para os jogos que
   o nome não resolveu — ex.: coleções antigas com nomes de 8 letras (ADDAM~74.ZIP → "Addams Family, The").
   Cada jogo é verificado uma vez (crcTried); force=true verifica de novo. */
let identifyRunning=false;
function romPathOf(g){const p=String(g.folderPath||'');if(!p)return '';if(g.absolutePath||/^[a-z]:\\/i.test(p))return p;const root=g.gameRoot||g.folderRoot||'';return root?root.replace(/[\\/]+$/,'')+'\\'+p.replace(/\//g,'\\'):''}
async function identifyUnmatched(status,force){
 if(identifyRunning||!BRIDGE_OK())return 0;identifyRunning=true;let fixed=0,checked=0;
 try{
  const groups=new Map();
  for(const g of customGames){if(!g||!g.custom||g.matched||g.portId||g.standaloneExe||(!force&&g.crcTried===SMART_V))continue;const p=romPathOf(g);if(!p)continue;if(!groups.has(g.system))groups.set(g.system,[]);groups.get(g.system).push([g,p])}
  const total=[...groups.values()].reduce((n,l)=>n+l.length,0);if(!total)return 0;
  for(const [sys,list] of groups){
   for(let i=0;i<list.length;i+=120){
    const part=list.slice(i,i+120);if(status)status.textContent=`Lendo o conteúdo das ROMs: ${checked}/${total} · ${fixed} reconhecido(s)…`;
    let r;try{r=await bridgeRequest('/library/identify',{system:sys,paths:part.map(x=>x[1])})}catch(e){console.warn('Identificar',sys,e);continue}
    const byPath=new Map(part.map(x=>[x[1],x[0]]));
    for(const [g] of part)g.crcTried=SMART_V;
    for(const hit of r.results||[]){const g=byPath.get(hit.path);if(!g||!hit.title)continue;
     g.title=hit.title;g.matched=true;g.um=false;g.coverName=hit.coverName;
     g.coverUrl='http://127.0.0.1:47831/cover?system='+encodeURIComponent(g.system)+'&name='+encodeURIComponent(hit.coverName);g.coverCacheKey='libretro|'+g.system+'|'+hit.coverName.toLowerCase();delete g.coverAuto;g.smartV=SMART_V;fixed++}
    checked+=part.length;await smartYield();
   }
  }
  try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch(e){console.warn(e)}
  if(fixed){rebuildGames();if((tab==='games'||tab==='home')&&!$('.modal-backdrop.open')){const a=document.activeElement?.dataset||{};renderMain(a.kind?{kind:a.kind,id:a.id}:null)}toast(`Conteúdo das ROMs: ${fixed} jogo(s) reconhecido(s) pelo CRC.`)}
  if(status)status.textContent=`Conteúdo das ROMs: ${checked} verificado(s), ${fixed} reconhecido(s).`;
  return fixed;
 }finally{identifyRunning=false}}
const BRIDGE_OK=()=>location.port==='47831';
/* Janela do app em tela cheia: botões próprios (minimizar, modo janela, fechar) e F11. Só dentro do app (WebView2). */
(function(){
 if(!(window.chrome&&window.chrome.webview))return;
 const box=document.getElementById('winctl');if(!box)return;box.hidden=false;document.body.classList.add('in-app');
 const mark=full=>{const b=box.querySelector('[data-win="toggle"]');if(!b)return;b.title=full?'Modo janela (F11)':'Tela cheia (F11)';b.setAttribute('aria-label',b.title);
  b.innerHTML=full?'<svg viewBox="0 0 12 12"><rect x="3.5" y="1.5" width="7" height="7" rx="1"/><path d="M1.5 4v6.5H8"/></svg>':'<svg viewBox="0 0 12 12"><rect x="2" y="2" width="8" height="8" rx="1"/></svg>';document.body.classList.toggle('win-full',!!full)};
 const cmd=async a=>{try{const r=await bridgeRequest('/window/'+a,{});if(r&&'full' in r)mark(r.full)}catch(e){}};
 box.addEventListener('click',e=>{const b=e.target.closest('[data-win]');if(b)cmd(b.dataset.win)});
 addEventListener('keydown',e=>{if(e.key==='F11'){e.preventDefault();cmd('toggle')}},true);
 const sync=()=>bridgeRequest('/window/state',{}).then(r=>mark(r.full)).catch(()=>{});
 setTimeout(sync,1500);
 /* "Maximizar" do Windows também entra na tela cheia: ao mudar de tamanho, confere o modo */
 let rt=0;addEventListener('resize',()=>{clearTimeout(rt);rt=setTimeout(sync,350)});
})();
/* Reparo: a importação antiga usava listas de arcade (MAME/FBNeo) achadas nas pastas e dava nomes de arcade a
   jogos de console ("Aladdin (bootleg of Mega Drive version)" para um Aladdin de SNES). Esses voltam ao nome do
   arquivo e passam de novo pelo reconhecimento pelo conteúdo. */
const ARCADE_NAME=/\bbootleg\b|\(set \d|\bset \d+\)|System 1[68]|\((MPU|JPM|Barcrest|Bellfruit)|Point of Purchase|\(FD1094|\(\d{6} (World|Japan|USA)\)/i;
function nameFromFile(f){return niceTitle(String(f||'').replace(/\.[a-z0-9]{2,4}$/i,'').replace(/\s*[\(\[][^)\]]*[\)\]]/g,'').replace(/_/g,' ').trim())}
function repairArcadeNames(){
 let n=0;
 for(const g of customGames){
  if(!g||g.portId||!g.fileName||/^(arcade|mame|neogeo|neogeocd)$/.test(g.system||''))continue;
  if(!ARCADE_NAME.test(g.title||''))continue;
  const t=nameFromFile(g.fileName);if(!t||t.length<2)continue;
  g.title=t;g.matched=false;g.um=true;delete g.crcTried;delete g.coverAuto;g.coverName=RomRulesCoverName(t);n++}
 if(n){try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch{}rebuildGames();console.info('Nomes de arcade corrigidos em jogos de console:',n)}
 return n}
const RomRulesCoverName=t=>String(t).replace(/[&*\/:`<>?\\|"]/g,'_');
(function smartWire(){
 const o=window.rebuildGames;if(typeof o==='function')window.rebuildGames=function(){const r=o.apply(this,arguments);smartSchedule(900);return r};
 $('#smartRescan').onclick=async()=>{
  const b=$('#smartRescan'),st=$('#smartStatus');b.disabled=true;st.textContent='Reconhecendo nomes e procurando capas…';
  try{await identifyUnmatched(st,true);const r=await smartPass(true);st.textContent=r?`${r.total} jogo(s) analisado(s): ${r.renamed} renomeado(s), ${r.covers} capa(s) nova(s).${r.pending?' '+r.pending+' ficaram para depois (sem acesso às listas de capas agora).':''}`:'Já existe uma análise em andamento.'}
  catch(err){st.textContent='Não foi possível concluir: '+err.message}
  finally{b.disabled=false}};
 setTimeout(()=>smartSchedule(1800),0);
 setTimeout(()=>{repairArcadeNames();identifyUnmatched(null,false)},5000)})();
/* Depois de importar: corrige nomes (pelo conteúdo das ROMs e pelas listas) e procura as capas sozinho, avisando no começo e no fim */
let autoFixBusy=false;
async function autoFixLibrary(){
 if(autoFixBusy)return;autoFixBusy=true;
 try{
  clearTimeout(smartTimer);   /* esta correção faz a passada; não deixa a automática rodar junto e "roubar" a contagem */
  for(let i=0;i<120&&smartRunning;i++)await new Promise(r=>setTimeout(r,500));   /* espera a passada que já começou */
  const todo=customGames.filter(g=>g&&g.custom&&!g.standaloneExe&&(g.smartV!==SMART_V||(!g.matched&&g.crcTried!==SMART_V))).length;
  if(!todo)return;
  toast('Corrigindo nomes e capas de '+todo+' jogo(s) em segundo plano…');
  const st=$('#smartStatus');
  const fixed=await identifyUnmatched(st,false);
  clearTimeout(smartTimer);for(let i=0;i<240&&smartRunning;i++)await new Promise(r=>setTimeout(r,500));
  const r=await smartPass(false);
  rebuildGames();if((tab==='games'||tab==='home')&&!$('.modal-backdrop.open')){const a=document.activeElement?.dataset||{};renderMain(a.kind?{kind:a.kind,id:a.id}:null)}else smartRefreshUi();
  const renamed=(r?.renamed||0)+(fixed||0),covers=r?.covers||0;
  toast('Biblioteca pronta: '+renamed+' nome(s) corrigido(s) · '+covers+' capa(s) encontrada(s).'+(r?.pending?' '+r.pending+' ficam para quando houver conexão.':''));
 }catch(e){console.warn('Correção automática',e)}
 finally{autoFixBusy=false}}
window.autoFixLibrary=autoFixLibrary;   /* em segundo plano: jogos novos ainda não verificados pelo conteúdo */

/* ===== Limpeza da biblioteca ===== */
(function(){
 const before=customGames.length;customGames=customGames.filter(g=>!g.coverTest);   /* remove jogos de teste que já tinham sido criados */
 if(customGames.length!==before){try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch{}rebuildGames()}
})();
function scannedGamesOf(emuId){return customGames.filter(g=>g.folderScan&&(g.emulatorId===emuId||(!g.emulatorId&&emulatorProfiles[g.system]?.emulatorId===emuId)))}
let wipeTimer=null;
function refreshWipe(){
 const b=$('#wipeScanned');if(!b)return;clearTimeout(wipeTimer);
 const n=scannedGamesOf($('#emulatorSelect').value).length;
 b.hidden=!n;b.classList.remove('armed');delete b.dataset.armed;
 b.textContent=n>1?`Apagar os ${n} jogos escaneados deste emulador`:n?'Apagar o jogo escaneado deste emulador':'Apagar jogos escaneados'}
$('#wipeScanned').addEventListener('click',()=>{
 const b=$('#wipeScanned'),id=$('#emulatorSelect').value,list=scannedGamesOf(id),n=list.length;if(!n)return refreshWipe();
 if(!b.dataset.armed){b.dataset.armed='1';b.classList.add('armed');b.textContent=`Tem certeza? Clique de novo para apagar ${n}`;clearTimeout(wipeTimer);wipeTimer=setTimeout(refreshWipe,5000);return}
 const ids=new Set(list.map(g=>g.id));
 customGames=customGames.filter(g=>!ids.has(g.id));
 for(const gid of ids)delete gameLaunchOptions[gid];
 try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));localStorage.setItem('arcade_game_launch_options',JSON.stringify(gameLaunchOptions))}catch{}
 rebuildGames();selectedSystem='all';renderMain();renderDashboard();refreshWipe();
 $('#libraryScanStatus').textContent=`${n} jogo(s) apagado(s) da biblioteca. Os arquivos no disco não foram alterados; escaneie de novo quando quiser.`;
 toast(`${n} jogo(s) escaneado(s) apagado(s).`)});
/* Configurações › Biblioteca: retirar jogos escaneados (todos ou de um sistema). Só tira da lista; o disco não é tocado. */
(function(){
 const sel=$('#scanRemoveSystem'),btn=$('#scanRemoveBtn'),st=$('#scanRemoveStatus');if(!sel||!btn)return;
 const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 let armTimer=null;
 const scanned=sys=>customGames.filter(g=>g.folderScan&&(!sys||g.system===sys));
 const disarm=()=>{clearTimeout(armTimer);delete btn.dataset.armed;btn.classList.remove('armed');const n=scanned(sel.value).length;btn.textContent=n?`Retirar ${n} jogo${n>1?'s':''} da biblioteca`:'Retirar da biblioteca';btn.disabled=!n};
 function fill(){
  const keep=sel.value,by=new Map();
  for(const g of customGames)if(g.folderScan)by.set(g.system,(by.get(g.system)||0)+1);
  const total=[...by.values()].reduce((a,b)=>a+b,0);
  sel.innerHTML=`<option value="">Todos os sistemas (${total})</option>`+[...by.entries()].sort((a,b)=>(sysById(a[0])?.name||a[0]).localeCompare(sysById(b[0])?.name||b[0])).map(([id,n])=>`<option value="${id}">${esc(sysById(id)?.name||id)} (${n})</option>`).join('');
  sel.value=[...sel.options].some(o=>o.value===keep)?keep:'';
  if(!total&&!st.textContent)st.textContent='Nenhum jogo escaneado na biblioteca.';
  disarm();
 }
 sel.addEventListener('change',()=>{st.textContent='';disarm()});
 btn.addEventListener('click',()=>{
  const sys=sel.value,list=scanned(sys),n=list.length;if(!n)return fill();
  if(!btn.dataset.armed){btn.dataset.armed='1';btn.classList.add('armed');btn.textContent=`Tem certeza? Clique de novo para retirar ${n} jogo${n>1?'s':''}`;clearTimeout(armTimer);armTimer=setTimeout(disarm,6000);return}
  const ids=new Set(list.map(g=>g.id));
  customGames=customGames.filter(g=>!ids.has(g.id));
  for(const gid of ids)delete gameLaunchOptions[gid];
  try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));localStorage.setItem('arcade_game_launch_options',JSON.stringify(gameLaunchOptions))}catch{}
  rebuildGames();selectedSystem='all';renderMain(null,true);renderDashboard();
  const where=sys?(sysById(sys)?.name||sys):'todos os sistemas';
  st.textContent=`${n} jogo${n>1?'s':''} de ${where} retirado${n>1?'s':''} da biblioteca. Os arquivos no disco não foram alterados.`;
  toast(`${n} jogo(s) escaneado(s) retirado(s) da biblioteca.`);fill()});
 const sm=$('#settingsModal');if(sm)new MutationObserver(()=>{if(sm.classList.contains('open')){st.textContent='';fill()}}).observe(sm,{attributes:true,attributeFilter:['class']});
 fill();
})();
$('#emulatorSelect').addEventListener('change',refreshWipe);
new MutationObserver(refreshWipe).observe($('#libraryScanStatus'),{childList:true,characterData:true,subtree:true});
new MutationObserver(()=>{if($('#emulatorModal').classList.contains('open'))refreshWipe()}).observe($('#emulatorModal'),{attributes:true,attributeFilter:['class']});

initHub();
