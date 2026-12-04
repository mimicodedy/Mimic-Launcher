/* mimic — Mimic Cloud na interface.
   Entrada (Google ou convidado), Perfil, Galeria, Nuvem, conflitos de save, saves por jogo e biblioteca.
   Tudo passa pela ponte local; esta página nunca recebe tokens nem senhas — só estados e metadados. */
(function(){
 'use strict';
 const $=s=>document.querySelector(s),$$=s=>[...document.querySelectorAll(s)];
 const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 const el=(t,c,h)=>{const e=document.createElement(t);if(c)e.className=c;if(h!=null)e.innerHTML=h;return e};
 const call=(r,b)=>bridgeRequest(r,b||{});
 const say=m=>{try{toast(m)}catch(e){console.log(m)}};
 const PROV={google:'Google Drive',onedrive:'OneDrive',guest:'Convidado'};
 const ACC={google:'Google',onedrive:'Microsoft'};
 const S={session:null,notInstalled:[],libAt:0,checked:new Map(),g:{items:[],games:[],sel:new Set(),selecting:false,f:{game:'',q:'',sort:'new',favorites:false,source:''},settings:null}};
 let readyResolve;const ready=new Promise(r=>readyResolve=r);
 const when=iso=>{const d=new Date(iso);if(!iso||isNaN(d))return'—';const s=(Date.now()-d)/1000;
  if(s<0)return d.toLocaleString('pt-BR');if(s<90)return'agora mesmo';if(s<3600)return'há '+Math.round(s/60)+' min';if(s<86400)return'há '+Math.round(s/3600)+' h';if(s<86400*7)return'há '+Math.round(s/86400)+' dia(s)';
  return d.toLocaleDateString('pt-BR')+' '+d.toLocaleTimeString('pt-BR',{hour:'2-digit',minute:'2-digit'})};
 const size=n=>{n=+n||0;if(n>=1073741824)return(n/1073741824).toFixed(n>=10737418240?0:1).replace('.',',')+' GB';if(n>=1048576)return(n/1048576).toFixed(1).replace('.',',')+' MB';return Math.max(1,Math.round(n/1024))+' KB'};
 const hours=sec=>{const h=(+sec||0)/3600;return h>=10?Math.round(h)+'h':h>=1?h.toFixed(1).replace('.',',')+'h':Math.round((+sec||0)/60)+' min'};
 const ICON={
  google:'<svg viewBox="0 0 24 24" aria-hidden="true"><path fill="#4285F4" d="M23.5 12.3c0-.8-.1-1.6-.2-2.3H12v4.5h6.5a5.6 5.6 0 0 1-2.4 3.6v3h3.9c2.3-2.1 3.5-5.2 3.5-8.8z"/><path fill="#34A853" d="M12 24c3.2 0 6-1.1 8-2.9l-3.9-3a7.2 7.2 0 0 1-10.8-3.8h-4v3.1A12 12 0 0 0 12 24z"/><path fill="#FBBC05" d="M5.3 14.3a7.2 7.2 0 0 1 0-4.6V6.6h-4a12 12 0 0 0 0 10.8z"/><path fill="#EA4335" d="M12 4.8c1.8 0 3.3.6 4.6 1.8l3.4-3.4A12 12 0 0 0 1.3 6.6l4 3.1A7.2 7.2 0 0 1 12 4.8z"/></svg>',
  microsoft:'<svg viewBox="0 0 24 24" aria-hidden="true"><path fill="#F25022" d="M1 1h10.5v10.5H1z"/><path fill="#7FBA00" d="M12.5 1H23v10.5H12.5z"/><path fill="#00A4EF" d="M1 12.5h10.5V23H1z"/><path fill="#FFB900" d="M12.5 12.5H23V23H12.5z"/></svg>',
  gdrive:'<svg viewBox="0 0 24 24" aria-hidden="true"><path fill="#4285F4" d="M7.7 3h8.6l5.4 9.4h-8.6z"/><path fill="#0F9D58" d="M2.3 15.6 6.6 8l4.3 7.6-4.3 7.4z"/><path fill="#F4B400" d="M8.7 21l4.3-7.6h8.6L17.3 21z"/></svg>',
  onedrive:'<svg viewBox="0 0 24 24" aria-hidden="true"><path fill="#0364B8" d="M9.8 8.3a6 6 0 0 1 10.3 3A4.3 4.3 0 0 1 19 19.8H6.3A4.7 4.7 0 0 1 5.4 10.5a6 6 0 0 1 4.4-2.2z"/></svg>',
  lock:'<svg viewBox="0 0 24 24"><rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/></svg>',
  folder:'<svg viewBox="0 0 24 24"><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/></svg>',
  pc:'<svg viewBox="0 0 24 24"><rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/></svg>',
  cloud:'<svg viewBox="0 0 24 24"><path d="M7 18.5h10a4.2 4.2 0 0 0 .6-8.4A6 6 0 0 0 6.1 9.2 4.7 4.7 0 0 0 7 18.5z"/></svg>',
  user:'<svg viewBox="0 0 24 24"><circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/></svg>',
  image:'<svg viewBox="0 0 24 24"><rect x="3" y="4" width="18" height="16" rx="2"/><circle cx="9" cy="10" r="2"/><path d="M21 17l-5-5-9 8"/></svg>',
  download:'<svg viewBox="0 0 24 24"><path d="M12 4v11M7 10l5 5 5-5M5 20h14"/></svg>',
  /* carrinho de compras (a sacola parecia uma lixeira) */
  store:'<svg viewBox="0 0 24 24"><circle cx="8.5" cy="20" r="1.4"/><circle cx="17.5" cy="20" r="1.4"/><path d="M2.5 3.5h2.3l2.5 11.6a1.8 1.8 0 0 0 1.8 1.4h8.6a1.8 1.8 0 0 0 1.8-1.4l1.6-7.6H6"/></svg>'
 };
 const BANNERS=['ember','night','steel','dawn','forest','ocean'];
 const STATE={guest:['off','Convidado'],up_to_date:['ok','Em dia'],syncing:['busy','Sincronizando'],pending:['busy','Pendente'],conflict:['bad','Conflito'],auth_required:['warn','Entre de novo'],storage_full:['bad','Armazenamento cheio'],rate_limited:['warn','Limite atingido'],offline:['warn','Offline'],sync_failed:['bad','Falha'],paused:['off','Pausada']};
 const chip=st=>{const s=STATE[st]||['off',st||'—'];return'<span class="mc-chip '+s[0]+'"><i></i>'+esc(s[1])+'</span>'};

 /* ---------- janelas simples ---------- */
 function dialog(title,html,buttons,opts){
  return new Promise(res=>{
   const bg=el('div','cs-modal'),box=el('div','cs-box');bg.setAttribute('role','dialog');bg.setAttribute('aria-modal','true');
   box.append(el('h2','',esc(title)),el('div','cs-text',html));
   const row=el('div','hx-row cs-actions');
   const done=v=>{bg.remove();document.removeEventListener('keydown',key,true);res(v)};
   const key=e=>{e.stopPropagation();if(e.key==='Escape'){e.preventDefault();done(null)}
    else if(e.key==='ArrowRight'||e.key==='ArrowLeft'){const bs=[...row.querySelectorAll('button')],i=bs.indexOf(document.activeElement);if(i>=0){e.preventDefault();bs[(i+(e.key==='ArrowRight'?1:-1)+bs.length)%bs.length].focus()}}};
   for(const b of buttons){const x=el('button',b.primary?'primary':b.danger?'secondary danger':'secondary',esc(b.label));x.type='button';
    x.onclick=()=>{if(b.check&&!b.check(box))return;done(b.value!==undefined&&typeof b.value==='function'?b.value(box):b.value)};row.append(x)}
   box.append(row);bg.append(box);document.body.append(bg);document.addEventListener('keydown',key,true);
   setTimeout(()=>(box.querySelector(opts&&opts.focus||'input,button.primary,button')||box).focus(),30);
  });
 }

 /* ---------- sessão ---------- */
 async function loadSession(){try{S.session=await call('/mimic/session')}catch(e){S.session=null}paintNav();return S.session}
 const isAccount=()=>S.session&&S.session.mode==='account';
 const avatarHtml=(p,cls)=>{const id=p&&p.avatar_id;const letter=esc(((p&&p.username)||'?').trim().charAt(0).toUpperCase()||'?');
  return'<span class="mc-avatar '+(cls||'')+'">'+(id?'<img alt="" src="/mimic/avatar?id='+encodeURIComponent(id)+'">':letter)+'</span>'};

 /* ---------- entrada ---------- */
 let loginBox=null,pollT=0;
 function closeLogin(){if(!loginBox)return;loginBox.remove();loginBox=null;clearTimeout(pollT);document.removeEventListener('keydown',loginKey,true);
  readyResolve();document.dispatchEvent(new CustomEvent('mimic-login-done'));afterLogin()}
 function loginKey(e){if(!loginBox)return;e.stopPropagation();
  if(e.key==='Escape'&&loginBox.dataset.closable==='1'){e.preventDefault();closeLogin()}
  else if(e.key==='ArrowDown'||e.key==='ArrowUp'){const bs=[...loginBox.querySelectorAll('button:not([disabled]),input,select')],i=bs.indexOf(document.activeElement);e.preventDefault();bs[(i+(e.key==='ArrowDown'?1:-1)+bs.length)%bs.length]?.focus()}}
 function openLogin(closable,startWith){
  if(loginBox)return;
  const cfg=(S.session&&S.session.configured)||{};
  loginBox=el('div','mc-login');loginBox.setAttribute('role','dialog');loginBox.setAttribute('aria-modal','true');loginBox.setAttribute('aria-label','Entrar no mimic');loginBox.dataset.closable=closable?'1':'';
  loginBox.innerHTML='<div class="mc-lbox">'+(closable?'<button type="button" class="secondary mc-x" data-a="close">Fechar</button>':'')+
   '<div class="mc-logo"><img class="face" src="assets/brand/mimic-rosto.svg" alt=""><img class="name" src="assets/brand/mimic-nome-branco.svg" alt="mimic"></div>'+
   '<h1>Bem-vindo ao mimic</h1><p class="tag">Your games. Your data. Your control.</p><div class="mc-body"></div></div>';
  document.body.append(loginBox);document.addEventListener('keydown',loginKey,true);
  if(closable)loginBox.querySelector('[data-a="close"]').onclick=closeLogin;
  choose(cfg);
  if(startWith)start(startWith);
 }
 function choose(cfg){
  const b=loginBox.querySelector('.mc-body');
  b.innerHTML='<div class="mc-btns">'+
   '<button type="button" class="mc-prov" data-p="google">'+ICON.google+'Continuar com Google</button>'+
   '<button type="button" class="mc-prov mc-guest" data-p="guest">Continuar como convidado</button></div>'+
   '<div class="mc-priv"><span>'+ICON.lock+'Sem senha no mimic: você entra no site oficial</span><span>'+ICON.folder+'Acesso só à pasta do mimic na sua conta</span><span>'+ICON.pc+'Tudo continua funcionando neste PC, mesmo offline</span></div>'+
   '<button type="button" class="mc-link" data-a="privacy">Política de privacidade</button><p class="mc-state" role="status" aria-live="polite"></p>';
  b.querySelectorAll('[data-p]').forEach(x=>x.onclick=()=>x.dataset.p==='guest'?guest():start(x.dataset.p));
  b.querySelector('[data-a="privacy"]').onclick=showPrivacy;
  setTimeout(()=>b.querySelector('.mc-prov')?.focus(),40);
 }
 const lstate=(html,err)=>{const s=loginBox&&loginBox.querySelector('.mc-state');if(s){s.innerHTML=html;s.classList.toggle('err',!!err)}};
 async function guest(){try{await call('/mimic/guest');await loadSession();closeLogin()}catch(e){lstate(esc(e.message),true)}}
 async function start(p,extra){
  clearTimeout(pollT);
  let r;try{r=await call('/mimic/auth/start',{provider:p,extra:extra||''})}catch(e){return lstate('Não consegui iniciar o login: '+esc(e.message),true)}
  if(r.state==='unconfigured')return lstate('O login com '+ACC[p]+' ainda não foi ativado nesta versão do mimic (o registro oficial do app ainda não foi feito pelo desenvolvedor). Você pode continuar como convidado — nada se perde.',true);
  lstate('<span class="mc-spin"></span>Abrimos o navegador. Entre na sua conta '+ACC[p]+' e autorize o mimic. <button type="button" class="mc-link" data-a="cancel">Cancelar</button>');
  loginBox.querySelector('[data-a="cancel"]').onclick=()=>{clearTimeout(pollT);call('/mimic/auth/cancel').catch(()=>{});lstate('Login cancelado. Nada foi alterado.')};
  const tick=async()=>{
   let x;try{x=await call('/mimic/auth/poll')}catch(e){pollT=setTimeout(tick,2000);return}
   if(x.state==='pending'||x.state==='exchanging'){if(x.state==='exchanging')lstate('<span class="mc-spin"></span>Confirmando sua conta…');pollT=setTimeout(tick,1000);return}
   if(x.state==='cancelled')return;
   if(x.state==='ok'){await loadSession();
    if(x.storage===false){lstate('Você entrou, mas a permissão de acesso ao '+(p==='google'?'Google Drive':'OneDrive')+' ficou <b>desmarcada</b> na tela do '+ACC[p]+'. Sem ela o mimic não consegue guardar nada na sua conta. <button type="button" class="mc-link" data-a="again">Conectar de novo e marcar a caixa</button>',true);
     loginBox.querySelector('[data-a="again"]').onclick=()=>start(p);return}
    return extra?null:found()}
   lstate(x.state==='denied'?'Você não autorizou. Nada foi alterado na sua conta.':x.state==='expired'?'O login demorou demais e expirou. Tente de novo.':'Não foi possível entrar: '+esc(x.error||x.state),true);
  };
  pollT=setTimeout(tick,1000);
 }
 async function found(){
  lstate('<span class="mc-spin"></span>Procurando seu perfil na sua conta…');
  let r;try{r=await call('/mimic/profile/fetch')}catch(e){r={exists:false,error:e.message}}
  if(r.exists&&r.profile){lstate('Conta encontrada. Bem-vindo de volta, <b>'+esc(r.profile.username)+'</b>!');setTimeout(closeLogin,1100);return}
  if(r.offline){lstate('Entrou, mas a nuvem não respondeu agora. Você pode criar o perfil depois em Perfil.',true);setTimeout(()=>{if(loginBox)profileStep(true)},1400);return}
  profileStep(true);
 }
 function profileStep(first){
  const b=loginBox.querySelector('.mc-body');
  b.innerHTML='<p class="tag" style="margin-top:-12px">Crie seu perfil. Ele fica na sua própria conta e volta sozinho em qualquer PC.</p>';
  b.append(profileForm(null,async data=>{await call('/mimic/profile/save',data);await loadSession();say('Perfil criado.');closeLogin()},first?'Pular por agora':null,()=>closeLogin()));
 }
 function profileForm(p,onSave,skipLabel,onSkip){
  p=p||{};let avatar='';let banner=p.banner||'ember';
  const f=el('form','mc-pform');
  f.innerHTML='<div class="av">'+avatarHtml(p,'pv')+'<div class="mc-row"><button type="button" class="secondary" data-a="pick">Escolher avatar…</button>'+(p.avatar_id?'<button type="button" class="secondary" data-a="rm">Remover</button>':'')+'<input type="file" accept="image/png,image/jpeg,image/webp,image/gif" hidden></div></div>'+
   '<label for="mcNick">Nickname</label><input type="text" id="mcNick" maxlength="32" autocomplete="off" required value="'+esc(p.username||'')+'" placeholder="Ex.: ShadowPlayer">'+
   '<label for="mcBio">Bio (opcional)</label><input type="text" id="mcBio" maxlength="200" autocomplete="off" value="'+esc(p.bio||'')+'">'+
   '<label>Faixa do perfil</label><div class="mc-swatches">'+BANNERS.map(x=>'<button type="button" class="b-'+x+(x===banner?' on':'')+'" data-b="'+x+'" aria-label="'+x+'"></button>').join('')+'</div>'+
   '<p class="mc-note">Nicknames não são únicos: não existe um cadastro central do mimic. Nada aqui contém senha ou chave de acesso.</p>'+
   '<p class="mc-state" role="status"></p><div class="mc-row"><button type="submit" class="primary">Salvar perfil</button>'+(skipLabel?'<button type="button" class="secondary" data-a="skip">'+esc(skipLabel)+'</button>':'')+'</div>';
  const file=f.querySelector('input[type=file]'),st=f.querySelector('.mc-state'),pv=f.querySelector('.pv');
  f.querySelector('[data-a="pick"]').onclick=()=>file.click();
  const rm=f.querySelector('[data-a="rm"]');let remove=false;if(rm)rm.onclick=()=>{remove=true;avatar='';pv.innerHTML=esc((f.querySelector('#mcNick').value||'?').charAt(0).toUpperCase())};
  file.onchange=()=>{const x=file.files[0];if(!x)return;if(x.size>6*1048576){st.textContent='Imagem grande demais (máx. 6 MB).';return}
   const r=new FileReader();r.onload=()=>{avatar=String(r.result);remove=false;pv.innerHTML='<img alt="" src="'+avatar+'">'};r.readAsDataURL(x)};
  f.querySelectorAll('[data-b]').forEach(x=>x.onclick=()=>{banner=x.dataset.b;f.querySelectorAll('[data-b]').forEach(y=>y.classList.toggle('on',y===x))});
  const sk=f.querySelector('[data-a="skip"]');if(sk)sk.onclick=onSkip;
  f.onsubmit=async e=>{e.preventDefault();const nick=f.querySelector('#mcNick').value.trim();if(nick.length<2){st.textContent='Escolha um nickname com pelo menos 2 caracteres.';return}
   st.innerHTML='<span class="mc-spin"></span>Salvando…';
   try{await onSave({username:nick,bio:f.querySelector('#mcBio').value,banner,avatar,removeAvatar:remove})}catch(err){st.textContent=err.message}};
  setTimeout(()=>f.querySelector('#mcNick')?.focus(),40);
  return f;
 }
 function showPrivacy(){
  const bg=el('div','cs-modal'),box=el('div','cs-box');box.style.width='min(860px,calc(100vw - 32px))';
  box.innerHTML='<h2>Política de privacidade</h2><iframe src="assets/privacidade.html" title="Política de privacidade" style="width:100%;height:62vh;border:0;border-radius:6px;background:#fff"></iframe><div class="hx-row cs-actions"><button class="primary" type="button">Fechar</button></div>';
  bg.append(box);document.body.append(bg);const close=()=>{bg.remove();document.removeEventListener('keydown',k,true)};const k=e=>{e.stopPropagation();if(e.key==='Escape')close()};
  document.addEventListener('keydown',k,true);box.querySelector('button').onclick=close;box.querySelector('button').focus();
 }
 function afterLogin(){syncLibrary(true).catch(()=>{});try{if(MimicPages.has(tab))renderMain()}catch(e){}}

 /* ---------- barra lateral: Perfil, Galeria, Nuvem ---------- */
 /* Mimic Cloud fica em Configurações; Downloads fica na barra e mostra quando há download em andamento */
 const NAV=[['profile','Perfil',ICON.user],['gallery','Galeria',ICON.image],['downloads','Downloads',ICON.download],['loja','Loja',ICON.store]];
 /* indicador na barra: seta "quicando" e número de downloads ativos (jogos + screenshots) */
 let dlTimer=0;
 async function dlActivity(){
  clearTimeout(dlTimer);
  let n=0;try{n=ARCHIVE_WATCH.size}catch{}   /* declarado mais abaixo no arquivo */
  try{n+=(await bridgeRequest('/emucat/downloads/list',{})).filter(d=>d.state==='starting'||d.state==='downloading').length}catch{}
  const b=$('#sideNav [data-tab="downloads"]');
  if(b){b.classList.toggle('dl-active',n>0);let c=b.querySelector('.dl-count');
   if(n>0){if(!c){c=el('span','dl-count');b.append(c)}c.textContent=n;b.dataset.tip='Downloads · '+n+(n===1?' baixando':' baixando')}
   else{c?.remove();b.dataset.tip='Downloads'}}
  if(n>0)dlTimer=setTimeout(dlActivity,1500);
 }
 /* chamado quando um download começa: "pinga" o botão da barra e passa a acompanhar */
 window.MimicDownloads={started(){const b=$('#sideNav [data-tab="downloads"]');if(b){b.classList.remove('dl-ping');void b.offsetWidth;b.classList.add('dl-ping')}setTimeout(dlActivity,300)},refresh:dlActivity};
 function addNav(){
  const tabs=$('#sideNav .tabs');if(!tabs||tabs.querySelector('[data-tab="loja"]'))return;
  for(const [id,name,svg] of NAV){
   const b=el('button','tab sbtn',svg);b.type='button';b.setAttribute('role','tab');b.dataset.nav='1';b.dataset.tab=id;b.setAttribute('aria-label',name);b.dataset.tip=name;
   if(id==='loja'){
    b.disabled=true;
    b.removeAttribute('data-nav');
    b.setAttribute('aria-label','Loja temporariamente indisponível');
    b.dataset.tip='Loja temporariamente indisponível';
   }else b.onclick=()=>goTab(id);
   tabs.append(b);
  }
  paintNav();dlActivity();
 }
 function paintNav(){
  const s=S.session;const pb=$('#sideNav [data-tab="profile"]');
  if(pb){const p=s&&s.profile;pb.innerHTML=p&&p.avatar_id?'<img class="mc-av" alt="" src="/mimic/avatar?id='+encodeURIComponent(p.avatar_id)+'">':ICON.user}
  const cb=$('#sideNav [data-tab="cloud"]');
  if(cb){cb.querySelector('.mc-dot')?.remove();const st=s&&s.status&&s.status.state;if(st&&['conflict','auth_required','storage_full','sync_failed'].includes(st)){cb.append(el('span','mc-dot'));cb.dataset.tip='Mimic Cloud · '+(STATE[st]||[0,st])[1]}else cb.dataset.tip='Mimic Cloud'}
 }
 const PAGES={profile:renderProfile,gallery:renderGallery,downloads:renderDownloads,cloud:renderCloud};

 /* ---------- LOJA: pontos ganhos jogando e temas (o saldo e as compras são decididos no programa, não aqui) ---------- */
 const THEME_OPEN={ps1:()=>window.openPS1?.(null),ps2:()=>window.openPS2?.(null),ps3:()=>window.openPS3?.(null)};
 const THEME_LOOK={mimic:['#d9001b','#16161c'],ps1:['#6b6f7d','#1b1c22'],ps2:['#1d4ed8','#07112e'],ps3:['#9ca3af','#0b0b10']};
 /* Loja no estilo vitrine de jogo de luta: moeda "Fichas", abas inclinadas, destaque grande, cartões com raridade,
    painel de detalhes e chuva de fichas na compra. O saldo e as compras são decididos no programa (Wallet.cs). */
 const COIN='<svg class="lj-coin" viewBox="0 0 32 32" aria-hidden="true"><defs><radialGradient id="ljg" cx="35%" cy="30%" r="75%"><stop offset="0" stop-color="#fff4b0"/><stop offset=".45" stop-color="#f5c518"/><stop offset="1" stop-color="#b8860b"/></radialGradient></defs><circle cx="16" cy="16" r="15" fill="url(#ljg)" stroke="#7a5a05" stroke-width="1.5"/><circle cx="16" cy="16" r="10.5" fill="none" stroke="#8a6608" stroke-width="1.4" stroke-dasharray="2 2"/><path d="M13 10h7v2.6h-4.2v2.2H19v2.5h-3.2V22H13z" fill="#5c4204"/></svg>';
 const RARITY=p=>p>=1000?['lendario','LENDÁRIO']:p>=600?['epico','ÉPICO']:p>=300?['raro','RARO']:['comum','COMUM'];
 const fmt=n=>Number(n||0).toLocaleString('pt-BR');
 let ljTab='destaques',ljSel=null;
 async function renderLoja(page){
  page.innerHTML='<p class="mc-note"><span class="mc-spin"></span>Abrindo a Loja…</p>';
  let s;try{s=await call('/loja/estado')}catch(e){page.innerHTML='<p class="mc-note">'+esc(e.message)+'</p>';return}
  paintLoja(page,s);
 }
 function coinRain(from){
  const r=(from||document.body).getBoundingClientRect(),n=18;
  for(let i=0;i<n;i++){const c=el('span','lj-fly',COIN);c.style.left=(r.left+r.width/2)+'px';c.style.top=(r.top+r.height/2)+'px';
   c.style.setProperty('--dx',(Math.random()*360-180)+'px');c.style.setProperty('--dy',(-120-Math.random()*220)+'px');c.style.animationDelay=(i*18)+'ms';
   document.body.append(c);setTimeout(()=>c.remove(),1300)}
  try{HubAudio.play('done')}catch{}}
 function paintLoja(page,s){
  const themes=s.themes||[],byId=Object.fromEntries(themes.map(t=>[t.id,t]));
  const balance=s.dev?'∞':fmt(s.balance);
  page.innerHTML='<div class="lj">'+
   '<header class="lj-top"><h2 class="lj-title"><span>LOJA</span><i></i></h2>'+
    '<div class="lj-purse">'+(s.dev?'<span class="lj-dev" title="Versão de desenvolvedor: fichas infinitas. A versão dos jogadores não tem isso.">DEV</span>':'')+
    '<div class="lj-money" title="'+(s.dev?fmt(s.balance):'')+'">'+COIN+'<b>'+balance+'</b><small>FICHAS</small></div></div></header>'+
   (s.tampered?'<p class="lj-warn">⚠ O arquivo de fichas foi alterado fora do mimic. Só valeu a parte que estava íntegra.</p>':'')+
   '<nav class="lj-tabs" role="tablist"></nav><div class="lj-stage"></div></div>';
  const tabs=page.querySelector('.lj-tabs'),stage=page.querySelector('.lj-stage');
  for(const [id,label] of [['destaques','DESTAQUES'],['temas','TEMAS'],['meus','MEUS ITENS'],['ganhar','COMO GANHAR']]){
   const b=el('button','lj-tab'+(id===ljTab?' on':''),'<span>'+label+'</span>');b.type='button';b.dataset.nav='1';b.setAttribute('role','tab');
   b.onclick=()=>{ljTab=id;ljSel=null;paintLoja(page,s)};tabs.append(b)}
  const price=t=>t.price?'<span class="lj-tagp">'+COIN+'<b>'+fmt(t.price)+'</b></span>':'<span class="lj-tagp free">GRÁTIS</span>';
  const art=(t,big)=>{const [c1,c2]=THEME_LOOK[t.id]||['#444','#111'];return '<div class="lj-art'+(big?' big':'')+'" style="--c1:'+c1+';--c2:'+c2+'"><span class="lj-art-tx">'+esc(t.console?t.console.toUpperCase():'mimic')+'</span><span class="lj-art-name">'+esc(t.name)+'</span>'+
   (t.active?'<span class="lj-stamp on">EM USO</span>':t.owned?'<span class="lj-stamp">ADQUIRIDO</span>':'')+'</div>'};
  const card=t=>{const [rk,rl]=RARITY(t.price);const c=el('button','lj-item r-'+rk+(ljSel===t.id?' sel':''),art(t)+'<div class="lj-item-b"><span class="lj-rar">'+rl+'</span><b>'+esc(t.name)+'</b>'+price(t)+'</div>');
   c.type='button';c.dataset.nav='1';c.onclick=()=>{ljSel=t.id;paintLoja(page,s)};return c};
  /* painel de detalhes (direita) */
  const detail=t=>{const [rk,rl]=RARITY(t.price),need=Math.max(0,t.price-s.balance);
   const d=el('aside','lj-detail r-'+rk,art(t,true)+'<div class="lj-detail-b"><span class="lj-rar">'+rl+' · TEMA</span><h3>'+esc(t.name)+'</h3><p>'+esc(t.description)+'</p>'+
    '<div class="lj-buy">'+price(t)+'<div class="lj-act"></div></div></div>');
   const act=d.querySelector('.lj-act');
   const btn=(label,cls,fn)=>{const b=el('button',cls,esc(label));b.type='button';b.dataset.nav='1';b.onclick=async()=>{b.disabled=true;try{await fn(b)}catch(e){say(e.message)}finally{if(b.isConnected)b.disabled=false}};act.append(b);return b};
   if(t.active){act.append(el('span','lj-inuse','✓ EM USO'));if(THEME_OPEN[t.id])btn('Abrir agora','secondary',async()=>THEME_OPEN[t.id]())}
   else if(t.owned)btn('USAR ESTE TEMA','primary lj-cta',async()=>{const n=await call('/loja/usar',{id:t.id});say('Tema "'+t.name+'" ativado. Ele abre sempre que o mimic iniciar.');paintLoja(page,n);if(THEME_OPEN[t.id])setTimeout(()=>THEME_OPEN[t.id](),400)});
   else{const b=btn(need&&!s.dev?'FALTAM '+fmt(need):'COMPRAR','primary lj-cta',async b=>{
     const ok=await dialog('Comprar "'+t.name+'"?','<p>Custa <b>'+fmt(t.price)+' fichas</b>.'+(s.dev?' (Versão de desenvolvedor: suas fichas não acabam.)':' Você fica com <b>'+fmt(s.balance-t.price)+'</b>.')+'</p><p class="hx-note">O tema é seu para sempre.</p>',[{label:'Comprar',value:true,primary:true},{label:'Cancelar',value:false}]);
     if(!ok)return;const n=await call('/loja/comprar',{id:t.id});coinRain(b);say('✓ Tema "'+t.name+'" adquirido!');ljTab='meus';ljSel=t.id;setTimeout(()=>paintLoja(page,n),650)});
    if(need&&!s.dev)b.disabled=true}
   return d};
  const pick=list=>{if(!ljSel||!list.some(t=>t.id===ljSel))ljSel=(list.find(t=>!t.owned)||list[0]||{}).id;return byId[ljSel]};
  if(ljTab==='destaques'){
   const feat=[...themes].filter(t=>!t.owned).sort((a,b)=>b.price-a.price)[0]||themes[themes.length-1];
   const others=themes.filter(t=>t!==feat&&t.price).slice(0,3);
   const hero=el('button','lj-hero r-'+RARITY(feat.price)[0],art(feat,true)+'<div class="lj-hero-b"><span class="lj-ribbon">EM DESTAQUE</span><h3>'+esc(feat.name)+'</h3><p>'+esc(feat.description)+'</p>'+price(feat)+'</div>');
   hero.type='button';hero.dataset.nav='1';hero.onclick=()=>{ljTab='temas';ljSel=feat.id;paintLoja(page,s)};
   const side=el('div','lj-side');others.forEach(t=>side.append(card(t)));
   const wrap=el('div','lj-feat');wrap.append(hero,side);stage.append(wrap);
  }else if(ljTab==='temas'||ljTab==='meus'){
   const list=ljTab==='meus'?themes.filter(t=>t.owned):themes;
   const t=pick(list),grid=el('div','lj-grid2');list.forEach(x=>grid.append(card(x)));
   const two=el('div','lj-two');two.append(grid);if(t)two.append(detail(t));stage.append(two);
   if(ljTab==='meus'&&list.length<=1)grid.append(el('p','mc-note','Você só tem o tema padrão. Jogue para ganhar fichas e compre temas na aba TEMAS.'));
  }else{
   const r=s.rules||{},kind={inicio:'Fichas do tempo que você já tinha jogado',jogo:'Tempo de jogo',primeira:'Primeira vez jogando',compra:'Compra na Loja'};
   stage.innerHTML='<div class="lj-earn"><div class="lj-rule">'+COIN+'<b>'+r.perHour+'</b><span>fichas por hora jogada pelo mimic</span></div>'+
    '<div class="lj-rule"><b>+'+r.firstPlay+'</b><span>na primeira vez que você joga cada jogo</span></div>'+
    '<div class="lj-rule"><b>'+r.maxSessionHours+' h</b><span>é o máximo que uma sessão conta (jogo esquecido aberto não vale)</span></div></div>'+
    '<h3 class="lj-sec">EXTRATO</h3><div class="lj-hist"></div>';
   const h=stage.querySelector('.lj-hist');
   if(!(s.history||[]).length)h.append(el('p','mc-note','Ainda sem movimentos. Jogue um jogo pelo mimic para ganhar as primeiras fichas.'));
   for(const x of s.history||[])h.append(el('div','lj-row','<span>'+esc(kind[x.kind]||x.kind)+(x.ref?' · '+esc(x.ref):'')+'</span><small>'+esc(when(x.at))+'</small><b class="'+(x.amount<0?'neg':'pos')+'">'+(x.amount>0?'+':'')+fmt(x.amount)+'</b>'));
  }
 }
 /* tema ativo: abre o front do tema quando o mimic termina de iniciar */
 ready.then(()=>setTimeout(async()=>{try{const s=await call('/loja/estado');if(THEME_OPEN[s.active])THEME_OPEN[s.active]()}catch{}},1500));
 window.MimicPages={has:t=>Object.prototype.hasOwnProperty.call(PAGES,t),render(t,box){
  box.classList.add('mc-mode');$('#app')?.classList.add('mc-open');
  const page=el('section','mc-page mc-'+t);box.append(page);PAGES[t](page).catch?.(e=>{page.innerHTML='<p class="mc-note">Não consegui abrir esta tela: '+esc(e.message)+'</p>'})},
  leave(box){box.classList.remove('mc-mode');$('#app')?.classList.remove('mc-open')}};

 /* ---------- PERFIL ---------- */
 async function renderProfile(page){
  page.innerHTML='<p class="mc-note"><span class="mc-spin"></span>Carregando perfil…</p>';
  let d;try{d=await call('/mimic/profile/get',{cloud:false})}catch(e){page.innerHTML='<p class="mc-note">'+esc(e.message)+'</p>';return}
  paintProfile(page,d);
  if(isAccount())call('/mimic/profile/get',{cloud:true}).then(x=>{if(page.isConnected&&x.stats&&x.stats.cloud)paintProfile(page,x)}).catch(()=>{});
 }
 function paintProfile(page,d){
  const p=d.profile,acc=d.account,st=d.stats||{},lv=d.level||{},guestMode=!acc;
  const pct=lv.levelNext>lv.levelFloor?Math.max(0,Math.min(100,(lv.xp-lv.levelFloor)/(lv.levelNext-lv.levelFloor)*100)):0;
  page.innerHTML='<div class="mc-hero b-'+esc((p&&p.banner)||'ember')+'">'+avatarHtml(p)+
   '<div class="who"><small>Perfil do jogador</small><h1>'+esc(p?p.username:(guestMode?'Convidado':'Sem perfil ainda'))+'</h1>'+(p&&p.bio?'<p class="bio">'+esc(p.bio)+'</p>':'')+
   '<div class="mc-xp">Nível '+(lv.level||1)+' · '+Number(lv.xp||0).toLocaleString('pt-BR')+' XP <span class="bar" aria-hidden="true"><b style="width:'+pct.toFixed(1)+'%"></b></span></div></div>'+
   '<div class="acts">'+(guestMode?'<span class="mc-chip off"><i></i>Convidado · só neste PC</span>':'<span class="mc-chip ok"><i></i>'+esc(PROV[acc.provider]||acc.provider)+'</span>'+chip(d.status&&d.status.state))+
   '<div class="mc-row"><button type="button" class="primary" data-nav="1" data-a="edit">'+(p?'Editar perfil':'Criar perfil')+'</button>'+(guestMode?'<button type="button" class="secondary" data-nav="1" data-a="login">Entrar para guardar na nuvem</button>':'')+'</div></div></div>'+
   '<div class="mc-stats"><div class="mc-stat"><b>'+(st.games||0)+'</b><span>jogos com tempo registrado</span></div><div class="mc-stat"><b>'+hours(st.seconds)+'</b><span>de jogo'+(st.cloud?' (todos os seus PCs)':' (neste PC)')+'</span></div>'+
   '<div class="mc-stat"><b>'+(d.syncedGames||0)+'</b><span>jogos com save na nuvem</span></div><div class="mc-stat"><b>'+((d.screenshots||[]).length>=8?'8+':(d.screenshots||[]).length)+'</b><span>screenshots recentes</span></div></div>'+
   '<p class="mc-note">Nível e XP: 1 XP por minuto jogado, calculado com o seu tempo de jogo real. Ficam só na sua conta — não existe ranking.</p>'+
   '<div class="mc-cols"><div><h2 class="mc-h">Jogados recentemente</h2><div class="mc-list" data-r="recent"></div></div><div><h2 class="mc-h">Screenshots recentes <small>Galeria</small></h2><div class="mc-grid" data-r="shots"></div></div></div>'+
   '<div data-r="ni"></div>';
  const rec=page.querySelector('[data-r="recent"]');
  if(!(st.recent||[]).length)rec.innerHTML='<p class="mc-note">Nenhum jogo aberto pelo mimic ainda.</p>';
  for(const g of st.recent||[])rec.append(el('div','mc-li','<div class="t"><b>'+esc(g.title||g.key)+'</b><small>'+esc(when(g.lastPlayed))+' · '+hours(g.seconds)+' no total</small></div>'));
  const sh=page.querySelector('[data-r="shots"]');
  if(!(d.screenshots||[]).length)sh.outerHTML='<p class="mc-note">Nenhum screenshot ainda. Durante um jogo, aperte o atalho de captura (Ctrl+F12 por padrão).</p>';
  else for(const s of d.screenshots){const b=el('button','mc-shot','<img loading="lazy" alt="" src="/mimic/img?kind=thumb&id='+encodeURIComponent(s.id)+'"><figcaption><b>'+esc(s.title)+'</b>'+esc(when(s.at))+'</figcaption>');b.type='button';b.dataset.nav='1';b.onclick=()=>{S.g.f.game='';goTab('gallery');setTimeout(()=>openViewer(s.id),300)};sh.append(b)}
  const ni=page.querySelector('[data-r="ni"]');
  if(S.notInstalled.length){ni.innerHTML='<h2 class="mc-h">Na sua conta, ainda não neste PC <small>'+S.notInstalled.length+'</small></h2><div class="mc-list"></div><p class="mc-note">A biblioteca foi restaurada da sua conta. Para jogar, adicione o jogo neste PC (o mimic reconhece e traz o save da nuvem na primeira vez que abrir).</p>';
   const l=ni.querySelector('.mc-list');for(const g of S.notInstalled.slice(0,60))l.append(el('div','mc-li','<div class="t"><b>'+esc(g.title||g.fileName||g.id)+'</b><small>'+esc((g.system||'').toUpperCase())+(g.fileName?' · '+esc(g.fileName):'')+'</small></div>'))}
  page.querySelector('[data-a="edit"]').onclick=()=>editProfile(p);
  const lg=page.querySelector('[data-a="login"]');if(lg)lg.onclick=()=>openLogin(true);
  page.querySelector('[data-nav]')?.focus({preventScroll:true});
 }
 function editProfile(p){
  const bg=el('div','cs-modal'),box=el('div','cs-box');bg.append(box);box.append(el('h2','',p?'Editar perfil':'Criar perfil'));
  const close=()=>{bg.remove();document.removeEventListener('keydown',k,true)};const k=e=>{e.stopPropagation();if(e.key==='Escape')close()};
  box.append(profileForm(p,async data=>{await call('/mimic/profile/save',data);close();await loadSession();say('Perfil salvo.'+(isAccount()?' Ele sobe para a sua conta em seguida.':''));renderMain()},'Cancelar',close));
  document.body.append(bg);document.addEventListener('keydown',k,true);
 }

 /* ---------- GALERIA ---------- */
 async function renderGallery(page){
  const f=S.g.f;
  page.innerHTML='<div class="mc-tools"><select data-k="game" aria-label="Jogo"><option value="">Todos os jogos</option></select><input type="search" data-k="q" placeholder="Buscar por jogo ou data" value="'+esc(f.q)+'" aria-label="Buscar">'+
   '<select data-k="sort" aria-label="Ordem"><option value="new">Mais recentes</option><option value="old">Mais antigos</option></select>'+
   '<select data-k="source" aria-label="Onde"><option value="">Neste PC e na nuvem</option><option value="local">Neste PC</option><option value="cloud">Só na nuvem</option></select>'+
   '<button type="button" class="secondary'+(f.favorites?' on':'')+'" data-nav="1" data-a="fav">★ Favoritos</button><button type="button" class="secondary" data-nav="1" data-a="sel">Selecionar</button>'+
   '<button type="button" class="secondary" data-nav="1" data-a="refresh">Atualizar</button><button type="button" class="secondary" data-nav="1" data-a="cfg">Captura…</button></div>'+
   '<p class="mc-note" data-r="info"></p><div class="mc-grid" data-r="grid"></div><div data-r="bar"></div>';
  page.querySelector('[data-k="sort"]').value=f.sort;page.querySelector('[data-k="source"]').value=f.source;
  let qt=0;
  page.querySelectorAll('[data-k]').forEach(x=>x.addEventListener(x.tagName==='INPUT'?'input':'change',()=>{f[x.dataset.k]=x.value;clearTimeout(qt);qt=setTimeout(()=>loadGallery(page,false),x.tagName==='INPUT'?250:0)}));
  page.querySelector('[data-a="fav"]').onclick=e=>{f.favorites=!f.favorites;e.currentTarget.classList.toggle('on',f.favorites);loadGallery(page,false)};
  page.querySelector('[data-a="sel"]').onclick=()=>{S.g.selecting=!S.g.selecting;S.g.sel.clear();paintGrid(page)};
  page.querySelector('[data-a="refresh"]').onclick=()=>loadGallery(page,true);
  page.querySelector('[data-a="cfg"]').onclick=captureSettings;
  await loadGallery(page,false);
  if(isAccount()&&!S.g.refreshed){S.g.refreshed=true;loadGallery(page,true)}
 }
 /* ---------- DOWNLOADS ---------- */
 /* Screenshots do Internet Archive: links diretos baixados aqui dentro, com barra de progresso (sem abrir o navegador).
    Ao terminar, cada imagem também entra na Galeria. */
 const ARCHIVE_WATCH=new Set();
 /* Aba Downloads: cartões no estilo de loja (capa, console, tamanho, velocidade e tempo restante),
    separados em "Baixando agora" e "Concluídos"; atualiza sozinha enquanto a página está aberta. */
 async function gameDownloads(box){
  const size=n=>n>=1073741824?(n/1073741824).toFixed(2).replace('.',',')+' GB':n>=1048576?(n/1048576).toFixed(1).replace('.',',')+' MB':Math.max(1,Math.round(n/1024))+' KB';
  const eta=s=>s<60?Math.max(1,Math.round(s))+' s':s<3600?Math.round(s/60)+' min':(s/3600).toFixed(1).replace('.',',')+' h';
  const ago=iso=>{const t=Date.parse(iso);if(!t)return'';const s=(Date.now()-t)/1000;return s<60?'agora mesmo':s<3600?'há '+Math.round(s/60)+' min':s<86400?'há '+Math.round(s/3600)+' h':new Date(t).toLocaleDateString('pt-BR')};
  const sysName=id=>{try{const s=typeof sysById==='function'&&sysById(id);return s?(s.short||s.name):String(id||'').toUpperCase()}catch{return String(id||'').toUpperCase()}};
  const stem=f=>String(f||'').replace(/\.[a-z0-9]{1,5}$/i,'');
  const cards=new Map(),speed=new Map();
  box.innerHTML='<div class="dlp-summary" hidden></div><section class="dlp-group" data-g="active"><h3>Baixando agora <span class="dlp-n"></span></h3><div class="dlp-list"></div></section>'+
   '<section class="dlp-group" data-g="done"><h3>Concluídos <span class="dlp-n"></span><button type="button" class="secondary dlp-clear" data-nav="1">Limpar concluídos</button></h3><div class="dlp-list"></div></section>'+
   '<div class="mc-empty dlp-empty" hidden><b>Nenhum download por aqui.</b>Na página de um jogo, clique em Baixar: o download aparece nesta tela com a barra de progresso.</div>';
  const groups={active:box.querySelector('[data-g="active"]'),done:box.querySelector('[data-g="done"]')};
  let last=[];
  box.querySelector('.dlp-clear').onclick=async()=>{for(const d of last)if(d.state!=='starting'&&d.state!=='downloading')try{await bridgeRequest('/emucat/downloads/dismiss',{url:d.url,portId:d.portId})}catch{}tick(true)};
  function card(d,key){
   const c=el('article','dlp-card','<div class="dlp-cover"><span></span><img alt="" loading="lazy"></div><div class="dlp-main"><div class="dlp-top"><b class="dlp-title"></b><span class="dlp-chip dlp-sys"></span><span class="dlp-state"></span></div><small class="dlp-file"></small><progress max="100" value="0"></progress><div class="dlp-meta"></div></div><div class="dlp-actions"></div>');
   c.querySelector('.dlp-cover span').textContent=sysName(d.system)||'⬇';
   const img=c.querySelector('img');img.onload=()=>c.querySelector('.dlp-cover').classList.add('has');img.onerror=()=>img.remove();
   if(d.system&&(d.filename||d.title))img.src='/cover?system='+encodeURIComponent(d.system)+'&name='+encodeURIComponent(stem(d.filename)||d.title);
   cards.set(key,c);return c}
  function actions(c,d){
   const a=c.querySelector('.dlp-actions'),state=d.state;if(a.dataset.state===state)return;a.dataset.state=state;a.replaceChildren();
   const btn=(label,cls,fn)=>{const b=el('button',cls,label);b.type='button';b.dataset.nav='1';b.onclick=async()=>{b.disabled=true;try{await fn(b)}catch(x){say(x.message)}finally{if(b.isConnected)b.disabled=false}};a.append(b);return b};
   const dismiss=()=>bridgeRequest('/emucat/downloads/dismiss',{url:d.url,portId:d.portId}).then(()=>tick(true));
   if(state==='starting'||state==='downloading')btn('Cancelar','secondary danger',async b=>{b.textContent='Cancelando…';await bridgeRequest('/emucat/downloads/cancel',{url:d.url,portId:d.portId});tick(true)});
   else{
    if(state==='done')btn('Mostrar na pasta','primary',()=>bridgeRequest('/emucat/downloads/reveal',{url:d.url,portId:d.portId}));
    btn('Remover da lista','secondary dlp-x',dismiss).title='Só tira desta lista: o arquivo baixado continua na pasta.'}}
  async function tick(force){
   if(!box.isConnected)return false;
   let list=[];try{list=await bridgeRequest('/emucat/downloads/list',{})}catch{}
   if(!box.isConnected)return false;last=list;
   const now=performance.now(),seen=new Set();let activeN=0,doneN=0,totalSpeed=0,remaining=0;
   for(const d of list){
    const key=(d.portId||'')+'|'+d.url;seen.add(key);
    const busy=d.state==='starting'||d.state==='downloading';busy?activeN++:doneN++;
    const c=cards.get(key)||card(d,key),list2=groups[busy?'active':'done'].querySelector('.dlp-list');
    if(c.parentElement!==list2)list2.append(c);
    c.className='dlp-card '+d.state;
    c.querySelector('.dlp-title').textContent=d.title||stem(d.filename)||'Jogo';
    c.querySelector('.dlp-sys').textContent=sysName(d.system);c.querySelector('.dlp-sys').hidden=!d.system;
    c.querySelector('.dlp-file').textContent=d.filename||'Preparando…';
    const bar=c.querySelector('progress'),meta=c.querySelector('.dlp-meta'),st=c.querySelector('.dlp-state');
    /* velocidade: média dos últimos segundos, a partir de quantos bytes chegaram */
    let bps=0;const prev=speed.get(key);
    if(d.state==='downloading'){if(prev&&now>prev.t){const inst=(d.bytes-prev.b)*1000/(now-prev.t);bps=prev.bps?prev.bps*.6+inst*.4:inst}speed.set(key,{t:now,b:d.bytes,bps});totalSpeed+=bps}
    if(d.state==='done'){bar.value=100;st.textContent='✓ Concluído';meta.textContent=[d.total>0?size(d.total):'',d.finished?ago(d.finished):''].filter(Boolean).join(' · ')}
    else if(d.state==='cancelled'){bar.value=0;st.textContent='Cancelado';meta.textContent=d.finished?ago(d.finished):''}
    else if(d.state==='error'){bar.value=0;st.textContent='Falhou';meta.textContent=d.error||'Falha no download.'}
    else if(d.state==='downloading'&&d.total>0){const pct=d.bytes/d.total*100;bar.value=Math.min(100,pct);st.textContent=Math.floor(pct)+'%';
     const left=d.total-d.bytes;remaining+=left;
     meta.textContent=size(d.bytes)+' de '+size(d.total)+(bps>0?' · '+size(bps)+'/s · faltam '+eta(left/bps):'')}
    else{bar.removeAttribute('value');st.textContent='Conectando…';meta.textContent=d.bytes?size(d.bytes):''}
    actions(c,d);
   }
   for(const [k,c] of cards)if(!seen.has(k)){c.remove();cards.delete(k);speed.delete(k)}
   groups.active.hidden=!activeN;groups.done.hidden=!doneN;
   groups.active.querySelector('.dlp-n').textContent=activeN;groups.done.querySelector('.dlp-n').textContent=doneN;
   box.querySelector('.dlp-empty').hidden=!!list.length;
   const sum=box.querySelector('.dlp-summary');sum.hidden=!activeN;
   if(activeN)sum.innerHTML='<span class="dlp-pulse"></span><b>'+activeN+(activeN===1?' download em andamento':' downloads em andamento')+'</b>'+(totalSpeed>0?'<span>'+size(totalSpeed)+'/s</span>':'')+(totalSpeed>0&&remaining>0?'<span>faltam '+eta(remaining/totalSpeed)+'</span>':'');
   return activeN>0}
  for(;;){const active=await tick();if(active===false&&!box.isConnected)return;await new Promise(res=>setTimeout(res,active?700:3000))}
 }
 async function renderDownloads(page){
  const embedded=!!page.closest('#settingsModal');   /* dentro de Configurações: o título já vem da categoria */
  /* só os downloads de jogos (a seção de screenshots do Internet Archive foi retirada a pedido) */
  page.innerHTML=(embedded?'':'<header class="dlp-head"><div><h2 class="mc-h">Downloads</h2><p class="mc-note">Baixados pelo próprio mimic, sem abrir o navegador. Os jogos ficam na pasta do mimic.</p></div></header>')+'<section class="dlp" data-r="games"></section>';
  gameDownloads(page.querySelector('[data-r="games"]'));
 }
 async function loadGallery(page,refresh){
  const info=page.querySelector('[data-r="info"]');
  if(refresh)info.innerHTML='<span class="mc-spin"></span>Procurando screenshots dos seus outros PCs…';
  let r;try{r=await call(refresh?'/mimic/gallery/refresh':'/mimic/gallery/list',S.g.f)}catch(e){info.textContent=(refresh?'Não consegui consultar a nuvem agora: ':'')+e.message;if(refresh)return;r={items:[],games:[]}}
  S.g.items=r.items||[];S.g.games=r.games||[];S.g.settings=r.settings||S.g.settings;
  const sel=page.querySelector('[data-k="game"]');sel.innerHTML='<option value="">Todos os jogos</option>'+S.g.games.map(g=>'<option value="'+esc(g.key)+'">'+esc(g.title||g.key)+' ('+g.count+')</option>').join('');sel.value=S.g.f.game;
  const s=S.g.settings||{};
  info.textContent='Atalho durante o jogo: '+String(s.hotkey||'ctrl+f12').toUpperCase()+' · '+(s.format==='jpg'?'JPEG '+s.quality+'%':'PNG (sem perda)')+(r.guest?' · Convidado: as imagens ficam só neste PC.':r.autoUpload?' · envio automático para a nuvem ligado.':' · envio automático desligado (ligue em Mimic Cloud).')+(s.hotkeyFailed?' · ⚠ o atalho está ocupado por outro programa.':'');
  paintGrid(page);
 }
 function paintGrid(page){
  const grid=page.querySelector('[data-r="grid"]');grid.classList.toggle('selecting',S.g.selecting);grid.innerHTML='';
  if(!S.g.items.length){grid.outerHTML='<div class="mc-grid" data-r="grid"><div class="mc-empty" style="grid-column:1/-1"><b>Nenhum screenshot aqui.</b>Durante um jogo aberto pelo mimic, aperte '+esc(String((S.g.settings||{}).hotkey||'ctrl+f12').toUpperCase())+'. As capturas aparecem nesta página e, se você quiser, vão para a sua conta.</div></div>';paintBar(page);return}
  for(const it of S.g.items){
   const b=el('button','mc-shot'+(S.g.sel.has(it.id)?' picked':''),'<img loading="lazy" alt="" src="/mimic/img?kind=thumb&id='+encodeURIComponent(it.id)+'"><span class="sel"></span><span class="badges">'+(it.favorite?'<span title="Favorito">★</span>':'')+(it.local?'<span title="Neste PC">'+ICON.pc+'</span>':'')+(it.remote?'<span title="Na nuvem">'+ICON.cloud+'</span>':it.sync==='pending'?'<span title="Enviando">↑</span>':'')+'</span><figcaption><b>'+esc(it.game_title||'Jogo')+'</b>'+esc(when(it.captured_at))+(it.other_device?' · '+esc(it.device_name||'outro PC'):'')+'</figcaption>');
   b.type='button';b.dataset.nav='1';b.dataset.id=it.id;b.setAttribute('aria-label',(it.game_title||'Screenshot')+', '+when(it.captured_at));
   b.onclick=()=>{if(S.g.selecting){S.g.sel.has(it.id)?S.g.sel.delete(it.id):S.g.sel.add(it.id);b.classList.toggle('picked');paintBar(page)}else openViewer(it.id)};
   grid.append(b);
  }
  paintBar(page);
 }
 function paintBar(page){
  const bar=page.querySelector('[data-r="bar"]');if(!bar)return;
  if(!S.g.selecting){bar.innerHTML='';return}
  const n=S.g.sel.size,ids=[...S.g.sel],google=S.session&&S.session.provider==='google'&&isAccount();
  bar.innerHTML='<div class="mc-selbar"><b>'+n+' selecionada(s)</b><button type="button" class="secondary" data-a="all">Todas</button>'+(isAccount()?'<button type="button" class="secondary" data-a="up">Enviar para a nuvem</button>':'')+
   '<button type="button" class="secondary" data-a="exp">Exportar para pasta…</button>'+(google?'<button type="button" class="secondary" data-a="drive">Exportar para o Google Drive</button>':'')+
   '<button type="button" class="secondary danger" data-a="del">Apagar…</button><button type="button" class="secondary" data-a="done">Concluir</button></div>';
  const q=a=>bar.querySelector('[data-a="'+a+'"]');
  q('all').onclick=()=>{S.g.items.forEach(i=>S.g.sel.add(i.id));paintGrid(page)};
  q('done').onclick=()=>{S.g.selecting=false;S.g.sel.clear();paintGrid(page)};
  if(q('up'))q('up').onclick=()=>n&&call('/mimic/gallery/upload',{ids}).then(r=>{say(r.queued+' screenshot(s) na fila de envio.');loadGallery(page,false)}).catch(e=>say(e.message));
  q('exp').onclick=()=>n&&exportTo(ids);
  if(q('drive'))q('drive').onclick=()=>n&&exportDrive(ids);
  q('del').onclick=()=>n&&deleteShots(ids).then(ok=>{if(ok){S.g.sel.clear();loadGallery(page,false)}});
 }
 async function exportTo(ids){
  try{const p=await call('/pick',{kind:'folder'});if(!p.path)return;const r=await call('/mimic/gallery/export',{ids,folder:p.path});say(r.exported+' imagem(ns) exportada(s) para '+p.path+'.')}catch(e){say(e.message)}
 }
 async function exportDrive(ids){
  try{
   let r=await call('/mimic/gallery/export-drive',{ids});
   if(r.needScope){
    const ok=await dialog('Exportar para o seu Google Drive','<p>Para criar arquivos <b>visíveis</b> no seu Drive (pasta “mimic Screenshots”), o mimic precisa de uma permissão extra do Google: <b>ver e criar só os arquivos que o próprio mimic criar</b>. Ele continua sem acesso aos seus outros arquivos.</p><p class="hx-note">Isto é opcional. As imagens já ficam na área privada do mimic na sua conta.</p>',[{label:'Autorizar no navegador',value:true,primary:true},{label:'Cancelar',value:false}]);
    if(!ok)return;
    await call('/mimic/auth/start',{provider:'google',extra:'drive.file'});say('Autorize no navegador; a exportação continua sozinha.');
    for(let i=0;i<240;i++){await new Promise(r=>setTimeout(r,1000));const x=await call('/mimic/auth/poll');if(x.state==='ok')break;if(x.state!=='pending'&&x.state!=='exchanging'){say('Permissão não concedida. Nada foi exportado.');return}}
    r=await call('/mimic/gallery/export-drive',{ids});
   }
   if(r.exported!=null)say(r.exported+' imagem(ns) enviadas para “mimic Screenshots” no seu Google Drive.');
  }catch(e){say(e.message)}
 }
 async function deleteShots(ids){
  const items=S.g.items.filter(i=>ids.includes(i.id)),anyLocal=items.some(i=>i.local&&!i.other_device),anyRemote=items.some(i=>i.remote);
  const v=await dialog('Apagar '+ids.length+' screenshot(s)?','<label class="cs-chk"><input type="checkbox" data-w="local"'+(anyLocal?' checked':' disabled')+'> Deste PC (vai para a Lixeira do Windows)</label>'+
   (isAccount()?'<label class="cs-chk"><input type="checkbox" data-w="cloud"'+(anyRemote?'':' disabled')+'> Da sua conta na nuvem (definitivo; some dos outros PCs)</label>':'')+'<p class="hx-note">Nada é apagado sem esta confirmação.</p>',
   [{label:'Apagar',danger:true,value:b=>({local:!!b.querySelector('[data-w="local"]')?.checked,cloud:!!b.querySelector('[data-w="cloud"]')?.checked})},{label:'Cancelar',value:null,primary:true}],{focus:'button.primary'});
  if(!v||(!v.local&&!v.cloud))return false;
  try{await call('/mimic/gallery/delete',{ids,local:v.local,cloud:v.cloud});say('Screenshot(s) apagado(s).');return true}catch(e){say(e.message);return false}
 }
 function openViewer(id){
  let i=Math.max(0,S.g.items.findIndex(x=>x.id===id));if(!S.g.items.length)return;
  const ov=el('div','mc-ov');ov.setAttribute('role','dialog');ov.setAttribute('aria-modal','true');
  ov.innerHTML='<div class="mc-view"><img alt=""></div><button type="button" class="mc-nav l" aria-label="Anterior">‹</button><button type="button" class="mc-nav r" aria-label="Próximo">›</button><div class="mc-vbar"><div class="info"></div><div class="mc-row"></div></div>';
  document.body.append(ov);
  const close=()=>{ov.remove();document.removeEventListener('keydown',k,true);const t=$('#shelves .mc-shot[data-id="'+CSS.escape(S.g.items[i]?.id||'')+'"]');t?.focus()};
  const k=e=>{e.stopPropagation();if(e.key==='Escape'){e.preventDefault();close()}else if(e.key==='ArrowLeft'){e.preventDefault();go(-1)}else if(e.key==='ArrowRight'){e.preventDefault();go(1)}};
  const go=d=>{i=(i+d+S.g.items.length)%S.g.items.length;paint()};
  ov.querySelector('.l').onclick=()=>go(-1);ov.querySelector('.r').onclick=()=>go(1);
  function paint(){
   const it=S.g.items[i];const img=ov.querySelector('img');img.src='/mimic/img?kind=thumb&id='+encodeURIComponent(it.id);
   const full=new Image();full.onload=()=>{if(S.g.items[i]===it)img.src=full.src};full.onerror=()=>{if(S.g.items[i]===it)ov.querySelector('.info').append(el('small','',' · imagem completa indisponível agora'))};full.src='/mimic/img?kind=full&id='+encodeURIComponent(it.id);
   ov.querySelector('.info').innerHTML='<b>'+esc(it.game_title||'Screenshot')+'</b>'+esc(new Date(it.captured_at).toLocaleString('pt-BR'))+' · '+(it.width?it.width+'×'+it.height+' · ':'')+String(it.format||'').toUpperCase()+' · '+size(it.size)+(it.other_device?' · de '+esc(it.device_name||'outro PC'):'')+' · '+(it.local?'neste PC':'')+(it.local&&it.remote?' e ':'')+(it.remote?'na nuvem':'');
   const row=ov.querySelector('.mc-vbar .mc-row');row.innerHTML='';
   const btn=(l,f,c)=>{const b=el('button',c||'secondary',l);b.type='button';b.onclick=f;row.append(b);return b};
   btn((it.favorite?'★':'☆')+' Favorito',async()=>{try{await call('/mimic/gallery/fav',{id:it.id,on:!it.favorite});it.favorite=!it.favorite;paint()}catch(e){say(e.message)}},'secondary mc-fav'+(it.favorite?' on':''));
   if(it.local&&!it.other_device){btn('Abrir',()=>call('/mimic/gallery/open',{id:it.id}).catch(e=>say(e.message)));btn('Mostrar na pasta',()=>call('/mimic/gallery/reveal',{id:it.id}).catch(e=>say(e.message)))}
   btn('Copiar',()=>call('/mimic/gallery/copy',{id:it.id}).then(()=>say('Imagem copiada. Cole em qualquer programa (Ctrl+V).')).catch(e=>say(e.message)));
   btn('Exportar…',()=>exportTo([it.id]));
   if(isAccount()&&it.local&&!it.remote)btn('Enviar para a nuvem',()=>call('/mimic/gallery/upload',{ids:[it.id]}).then(()=>say('Na fila de envio.')).catch(e=>say(e.message)));
   btn('Apagar…',async()=>{if(await deleteShots([it.id])){S.g.items.splice(i,1);if(!S.g.items.length){close();renderMain();return}i=Math.min(i,S.g.items.length-1);paint()}},'secondary danger');
   btn('Fechar',close,'primary');
  }
  document.addEventListener('keydown',k,true);paint();ov.querySelector('.mc-vbar .primary')?.focus();
 }
 async function captureSettings(){
  const s=S.g.settings||{};
  const v=await dialog('Captura de tela','<label for="mcHk">Atalho durante o jogo</label><select id="mcHk">'+(s.hotkeys||['ctrl+f12']).map(h=>'<option value="'+h+'"'+(h===s.hotkey?' selected':'')+'>'+h.toUpperCase()+'</option>').join('')+'</select>'+
   '<label for="mcFmt" style="display:block;margin-top:10px">Formato</label><select id="mcFmt"><option value="png"'+(s.format!=='jpg'?' selected':'')+'>PNG (qualidade original, arquivo maior)</option><option value="jpg"'+(s.format==='jpg'?' selected':'')+'>JPEG (arquivo menor)</option></select>'+
   '<label for="mcQ" style="display:block;margin-top:10px">Qualidade do JPEG: <b id="mcQv">'+(s.quality||92)+'</b></label><input type="range" id="mcQ" min="50" max="100" value="'+(s.quality||92)+'" style="width:100%">'+
   '<label for="mcMode" style="display:block;margin-top:10px">O que capturar</label><select id="mcMode"><option value="window"'+(s.mode!=='monitor'?' selected':'')+'>Só a janela do jogo (recomendado)</option><option value="monitor"'+(s.mode==='monitor'?' selected':'')+'>O monitor inteiro onde o jogo está</option></select>'+
   '<p class="hx-note">O mimic não injeta nada no jogo. Se a janela em primeiro plano não for o jogo, a captura é recusada. Alguns jogos com proteção podem sair pretos. As capturas ficam em '+esc(s.folder||'Imagens\\ArcadeHub')+'.</p>',
   [{label:'Salvar',primary:true,value:b=>({hotkey:b.querySelector('#mcHk').value,format:b.querySelector('#mcFmt').value,quality:+b.querySelector('#mcQ').value,mode:b.querySelector('#mcMode').value})},{label:'Cancelar',value:null}]);
  if(!v)return;try{const r=await call('/mimic/gallery/settings',v);S.g.settings=r.settings;say('Configurações de captura salvas.');renderMain()}catch(e){say(e.message)}
 }
 document.addEventListener('input',e=>{if(e.target&&e.target.id==='mcQ'){const o=document.getElementById('mcQv');if(o)o.textContent=e.target.value}});

 /* ---------- MIMIC CLOUD ---------- */
 const PREFS=[['autoSaves','Cloud saves automáticos','Envia o save depois de jogar e confere antes de abrir'],['syncBeforeLaunch','Conferir antes de abrir o jogo','Traz o save mais novo de outro PC'],['syncAfterExit','Enviar ao fechar o jogo','Prioriza o fim da partida, sem pesar no jogo'],
  ['autoScreenshots','Envio automático de screenshots','Novas capturas vão para a sua conta'],['syncLibrary','Sincronizar biblioteca','Jogos adicionados (sem caminhos do PC)'],['syncFavorites','Sincronizar favoritos',''],['syncCollections','Sincronizar coleções',''],
  ['syncPlaytime','Sincronizar tempo de jogo','Soma o tempo de todos os seus PCs'],['syncSettings','Sincronizar configurações','Idioma, atalhos e captura']];
 async function renderCloud(page){
  page.innerHTML='<p class="mc-note"><span class="mc-spin"></span>Carregando…</p>';
  let d;try{d=await call('/mimic/cloud/status')}catch(e){page.innerHTML='<p class="mc-note">'+esc(e.message)+'</p>';return}
  const s=d.session||{},acc=s.account,st=d.status||{},q=d.quota;
  let h='';
  if(!acc){
   h+='<div class="mc-card"><div class="mc-acc"><div class="pic guest">'+ICON.pc+'</div><div class="t"><b>Você está como convidado</b><small>Tudo funciona neste PC. Entre para levar saves, screenshots, perfil e biblioteca para qualquer PC — usando o seu próprio Google Drive, sem servidor do mimic.</small></div></div>'+
    '<div class="mc-row" style="margin-top:14px"><button type="button" class="primary" data-nav="1" data-a="cg">'+'Conectar Google Drive</button></div></div>';
  }else{
   const used=q&&q.available?q.used/q.total*100:0;
   h+='<div class="mc-card"><div class="mc-acc"><div class="pic">'+(acc.provider==='google'?ICON.gdrive:ICON.onedrive)+'</div><div class="t"><b>'+esc(PROV[acc.provider])+' · Conectado</b><small>'+esc(acc.name||'')+(acc.email?' · '+esc(acc.email):'')+'</small></div>'+chip(st.state)+'</div>'+
    '<p class="mc-note">'+esc(st.text||'')+' Última sincronização: '+esc(st.lastSync?when(st.lastSync):'ainda não')+'.</p>'+
    (st.state==='auth_required'?'<div class="mc-row" style="margin:8px 0"><button type="button" class="primary" data-nav="1" data-a="relogin">Conectar de novo</button></div>':'')+
    '<div class="mc-quota">'+(q&&q.available?'<div class="mc-row" style="justify-content:space-between"><b>Armazenamento da sua conta</b><span>'+size(q.used)+' de '+size(q.total)+'</span></div><div class="bar"><b style="width:'+used.toFixed(1)+'%"></b></div>':'<p class="mc-note">'+(acc.provider==='onedrive'?'O OneDrive não informa a cota com a permissão mínima que o mimic usa (só a pasta do app).':'Espaço da conta indisponível agora.')+'</p>')+'</div>'+
    '<div class="mc-kpis"><div><b>'+(d.games||0)+'</b><span>jogos com save na nuvem</span></div><div><b>'+(d.screenshots||0)+'</b><span>screenshots na nuvem</span></div><div><b>'+(st.pending||0)+'</b><span>operações pendentes</span></div><div><b>'+(d.devices?d.devices.length:'—')+'</b><span>dispositivos</span></div></div>'+
    '<div class="mc-row" style="margin-top:16px"><button type="button" class="primary" data-nav="1" data-a="sync">Sincronizar agora</button><button type="button" class="secondary" data-nav="1" data-a="pause">'+(d.prefs&&d.prefs.paused?'Retomar sincronização':'Pausar sincronização')+'</button>'+
    '<button type="button" class="secondary" data-nav="1" data-a="storage">Gerenciar armazenamento</button><button type="button" class="secondary" data-nav="1" data-a="hist">Histórico</button><button type="button" class="secondary" data-nav="1" data-a="dev">Dispositivos</button><button type="button" class="secondary" data-nav="1" data-a="exp">Exportar dados</button></div></div>';
  }
  h+='<div data-r="conf"></div><div data-r="notes"></div>';
  if(acc){
   h+='<h2 class="mc-h">Preferências</h2><div class="mc-card"><div class="mc-prefs">'+PREFS.map(([k,l,sub])=>'<label class="mc-tog"><span>'+esc(l)+(sub?'<small>'+esc(sub)+'</small>':'')+'</span><input type="checkbox" data-p="'+k+'"'+(d.prefs&&d.prefs[k]?' checked':'')+'></label>').join('')+'</div>'+
    '<div class="mc-row" style="margin-top:12px"><label>Versões anteriores guardadas por jogo <select data-p="retention">'+[1,2,3,4,5,7,10,15,20].map(n=>'<option value="'+n+'"'+(+d.prefs.retention===n?' selected':'')+'>'+n+'</option>').join('')+'</select></label>'+
    '<label>Em conflito de save <select data-p="conflictMode"><option value="ask"'+(d.prefs.conflictMode!=='keep_both'?' selected':'')+'>Sempre perguntar</option><option value="keep_both"'+(d.prefs.conflictMode==='keep_both'?' selected':'')+'>Manter os dois automaticamente</option></select></label></div>'+
    '<p class="mc-note">A versão atual de cada save nunca é apagada pela limpeza automática, e backups de conflito ficam protegidos.</p></div>';
  }
  h+='<div data-r="legacy"></div>';
  h+='<h2 class="mc-h">Conta e privacidade</h2><div class="mc-card'+(acc?' mc-danger':'')+'"><div class="mc-row">'+(acc?'<button type="button" class="secondary" data-nav="1" data-a="switch">Trocar de conta</button><button type="button" class="secondary" data-nav="1" data-a="out">Desconectar</button>'+(acc.provider==='google'?'<button type="button" class="secondary" data-nav="1" data-a="revoke">Desconectar e revogar acesso</button>':'')+
   '<button type="button" class="secondary" data-nav="1" data-a="perm">Ver acessos na minha conta</button><button type="button" class="secondary danger" data-nav="1" data-a="wipe">Excluir dados do mimic na nuvem…</button>':'')+
   '<button type="button" class="secondary" data-nav="1" data-a="privacy">Política de privacidade</button></div>'+
   '<p class="mc-note">Desconectar apaga só o acesso guardado neste PC: seus dados continuam na nuvem e neste PC. Excluir os dados da nuvem é outra ação, com confirmação.</p></div>';
  page.innerHTML=h;
  const on=(a,f)=>{const b=page.querySelector('[data-a="'+a+'"]');if(b)b.onclick=f};
  on('cg',()=>openLogin(true,'google'));
  on('relogin',()=>openLogin(true,acc&&acc.provider));
  on('sync',async()=>{try{await call('/mimic/cloud/sync-now');say('Sincronizando…');await syncLibrary(true);setTimeout(()=>tab==='cloud'&&renderMain(),2500)}catch(e){say(e.message)}});
  on('pause',async()=>{try{await call('/mimic/cloud/pause',{paused:!(d.prefs&&d.prefs.paused)});renderMain()}catch(e){say(e.message)}});
  on('storage',storageDialog);on('hist',historyDialog);on('dev',devicesDialog);
  on('exp',async()=>{say('Preparando a exportação…');try{const r=await call('/mimic/cloud/export');await dialog('Dados exportados','<p>Arquivo criado em:</p><p class="mc-files">'+esc(r.path)+'</p><p class="hx-note">Contém perfil, preferências, estado de sincronização e os backups de save deste PC. Sem senhas nem tokens.</p>',[{label:'OK',primary:true,value:1}])}catch(e){say(e.message)}});
  on('switch',switchAccount);
  on('out',()=>signOut(false));on('revoke',()=>signOut(true));
  on('perm',()=>call('/open-url',{url:acc&&acc.provider==='google'?'https://myaccount.google.com/permissions':'https://account.live.com/consent/Manage'}).catch(e=>say(e.message)));
  on('wipe',wipeCloud);on('privacy',showPrivacy);
  page.querySelectorAll('[data-p]').forEach(x=>x.onchange=async()=>{const v=x.type==='checkbox'?x.checked:x.dataset.p==='retention'?+x.value:x.value;try{await call('/mimic/cloud/prefs',{[x.dataset.p]:v});say('Preferência salva.')}catch(e){say(e.message);x.checked=!x.checked}});
  paintConflicts(page.querySelector('[data-r="conf"]'));
  paintNotes(page.querySelector('[data-r="notes"]'),d.notifications||[]);
  paintLegacy(page.querySelector('[data-r="legacy"]'),d.legacy,!!acc);
  page.querySelector('[data-nav]')?.focus({preventScroll:true});
  loadSession();
 }
 async function paintConflicts(box){
  let r;try{r=await call('/mimic/conflicts')}catch(e){return}
  const items=r.items||[];if(!items.length){box.innerHTML='';return}
  box.innerHTML='<h2 class="mc-h">Conflitos de save <small>'+items.length+'</small></h2>';
  for(const c of items){
   const card=el('div','mc-card');card.style.marginBottom='10px';
   card.innerHTML='<b>'+esc(c.title||c.gameId)+'</b><p class="mc-note">Este PC e a nuvem mudaram desde a última sincronização. Nenhum dos dois foi apagado.</p>'+conflictSides(c)+
    '<div class="mc-row"><button type="button" class="secondary" data-c="keep_local">Manter o deste PC</button><button type="button" class="secondary" data-c="keep_cloud">Usar o da nuvem</button><button type="button" class="primary" data-c="keep_both">Manter os dois</button><button type="button" class="secondary" data-c="history">Restaurar backup anterior…</button></div>';
   card.querySelectorAll('[data-c]').forEach(b=>b.onclick=async()=>{
    if(b.dataset.c==='history')return saveHistoryDialog({gameId:c.gameId,title:c.title});
    b.disabled=true;try{await call('/mimic/saves/resolve',{gameId:c.gameId,choice:b.dataset.c,title:c.title});say('Conflito resolvido. Os dois saves continuam guardados no histórico.');renderMain()}catch(e){say(e.message);b.disabled=false}});
   box.append(card);
  }
 }
 function conflictSides(c){
  return'<div class="mc-conf"><div><b>Este PC</b>Alterado: '+esc(when(c.local_at))+'<br>'+(c.local_size?'Tamanho: '+size(c.local_size)+'<br>':'')+(c.local_playtime?'Tempo de jogo: '+hours(c.local_playtime)+'<br>':'')+'Integridade: conferida (SHA-256)</div>'+
   '<div><b>Nuvem · '+esc(c.remote_device||'outro PC')+'</b>Alterado: '+esc(when(c.remote_at))+'<br>'+(c.remote_size?'Tamanho: '+size(c.remote_size)+'<br>':'')+(c.remote_playtime?'Tempo de jogo: '+hours(c.remote_playtime)+'<br>':'')+'Versão: '+esc(String(c.remote_version||'').slice(0,16))+'</div></div>'}
 function paintNotes(box,items){
  const imp=items.filter(n=>n.kind==='critical'||n.kind==='warning');if(!imp.length){box.innerHTML='';return}
  box.innerHTML='<h2 class="mc-h">Avisos</h2><div class="mc-list"></div>';const l=box.querySelector('.mc-list');
  for(const n of imp){const it=el('div','mc-li','<div class="t"><b>'+esc(n.title)+(n.count>1?' ('+n.count+'×)':'')+'</b><small>'+esc(n.text)+' · '+esc(when(n.at))+'</small></div>');
   if(n.action==='login'){const b=el('button','primary','Entrar de novo');b.type='button';b.onclick=()=>openLogin(true,S.session&&S.session.provider);it.append(b)}
   if(n.action==='storage'){const b=el('button','secondary','Gerenciar');b.type='button';b.onclick=storageDialog;it.append(b)}
   const x=el('button','secondary','Dispensar');x.type='button';x.onclick=async()=>{await call('/mimic/notifications/dismiss',{group:n.group}).catch(()=>{});it.remove()};it.append(x);l.append(it)}
 }
 function paintLegacy(box,lg,acc){
  if(!lg||!(lg.oldConnection||lg.folderCopies>0||lg.oldState)){box.innerHTML='';return}
  box.innerHTML='<h2 class="mc-h">Saves da versão anterior</h2><div class="mc-card"><p class="mc-note">A versão anterior do mimic guardava a nuvem de outro jeito (inclusive pela pasta do Google Drive para PC). '+(lg.folderCopies?'Encontrei '+lg.folderCopies+' cópia(s) nessas pastas. ':'')+'A importação copia tudo para a nova estrutura. <b>Nada é apagado</b> nos lugares antigos.</p>'+
   '<div class="mc-row">'+(acc?'<button type="button" class="primary" data-a="imp">Importar para a nova nuvem</button>':'<span class="mc-note">Entre com uma conta para importar.</span>')+'<button type="button" class="secondary" data-a="addf">Adicionar pasta antiga…</button></div></div>';
  const imp=box.querySelector('[data-a="imp"]');if(imp)imp.onclick=async()=>{try{const r=await call('/mimic/legacy/import-all');say('Importação na fila para '+r.games+' jogo(s). Ela roda em segundo plano.')}catch(e){say(e.message)}};
  box.querySelector('[data-a="addf"]').onclick=async()=>{try{const p=await call('/pick',{kind:'folder'});if(!p.path)return;await call('/mimic/legacy/add-folder',{folder:p.path});say('Pasta adicionada.');renderMain()}catch(e){say(e.message)}};
 }
 async function storageDialog(){
  let r;try{r=await call('/mimic/cloud/storage')}catch(e){return say(e.message)}
  const q=r.quota;
  await dialog('Armazenamento',(q&&q.available?'<p>Sua conta: <b>'+size(q.used)+'</b> usados de <b>'+size(q.total)+'</b> ('+size(q.free)+' livres). O espaço é da sua conta, compartilhado com seus outros arquivos.</p>':'<p class="hx-note">O provedor não informou a cota com a permissão usada.</p>')+
   '<p>Saves do mimic: ~'+size(r.savesBytes)+' · Screenshots: '+r.screenshots+' (~'+size(r.screenshotBytes)+')</p>'+
   '<div class="mc-hist">'+(r.saves||[]).map(s=>'<div><b>'+esc(s.title||s.gameId||s.key)+'</b> · '+s.versions+' versão(ões) · ~'+size(s.approxBytes)+' · '+esc(when(s.lastSync))+'</div>').join('')+'</div>'+
   '<p class="hx-note">Para liberar espaço: diminua “Versões anteriores guardadas por jogo” (as excedentes saem no próximo envio de cada jogo) ou apague screenshots na Galeria. O mimic não apaga nada fora da política que você escolheu.</p>',[{label:'Fechar',primary:true,value:1}]);
 }
 async function historyDialog(){
  let r;try{r=await call('/mimic/cloud/history')}catch(e){return say(e.message)}
  const K={'save.upload':'Save enviado','save.restore':'Save restaurado','save.conflict':'Conflito detectado','save.resolve':'Conflito resolvido','save.legacy':'Importação','library':'Biblioteca','cloud.delete':'Dados excluídos','shot.upload':'Screenshot','stats.playtime':'Tempo de jogo','device.announce':'Dispositivo','profile.push':'Perfil'};
  await dialog('Histórico de sincronização',(r.queue&&r.queue.length?'<b>Na fila</b><div class="mc-hist">'+r.queue.map(o=>'<div>'+esc(K[o.kind]||o.kind)+(o.game?' · '+esc(o.game):'')+' · '+(o.state==='failed'?'falhou':'aguardando')+(o.attempts?' · '+o.attempts+' tentativa(s)':'')+(o.error?' · '+esc(o.error):'')+(o.next&&o.state!=='failed'?' · próxima '+esc(when(o.next)):'')+'</div>').join('')+'</div>':'<p class="hx-note">Nada pendente.</p>')+
   '<b style="display:block;margin-top:12px">Recentes</b><div class="mc-hist">'+((r.items||[]).map(h=>'<div>'+esc(when(h.at))+' · '+esc(K[h.kind]||h.kind)+(h.target?' · '+esc(h.target):'')+' · '+esc(h.result)+(h.text?' · '+esc(h.text):'')+'</div>').join('')||'<div>Nada ainda.</div>')+'</div>',[{label:'Fechar',primary:true,value:1}]);
 }
 async function devicesDialog(){
  let r;try{r=await call('/mimic/cloud/devices')}catch(e){return say(e.message)}
  await dialog('Dispositivos','<p class="hx-note">PCs onde você entrou no mimic com esta conta (registrados pelo próprio app; não é uma lista do provedor).</p><div class="mc-hist">'+((r.items||[]).map(d=>'<div><b>'+esc(d.name||'PC')+'</b>'+(d.this?' (este PC)':'')+' · visto '+esc(when(d.last_seen))+' · mimic '+esc(d.app_version||'')+'</div>').join('')||'<div>Nenhum ainda.</div>')+'</div>',[{label:'Fechar',primary:true,value:1}]);
 }
 async function switchAccount(){
  const known=(S.session&&S.session.accounts)||[],cur=S.session&&S.session.account&&S.session.account.key;
  const others=known.filter(a=>a.key!==cur&&a.signedIn);
  const v=await dialog('Trocar de conta','<p>Cada conta tem saves, galeria, fila e histórico separados neste PC. Nada de uma conta vai para a outra.</p>'+(others.length?'<div class="mc-hist">'+others.map(a=>'<div><label class="cs-chk"><input type="radio" name="mcAcc" value="'+esc(a.key)+'"> '+esc(ACC[a.provider]||a.provider)+' · '+esc(a.name||a.email)+'</label></div>').join('')+'</div>':''),
   [...(others.length?[{label:'Usar a conta escolhida',primary:true,value:b=>(b.querySelector('input[name=mcAcc]:checked')||{}).value||null}]:[]),{label:'Entrar com outra conta',value:'new'},{label:'Cancelar',value:null}]);
  if(!v)return;if(v==='new')return openLogin(true);
  try{await call('/mimic/switch',{key:v});await loadSession();say('Conta trocada.');afterLogin()}catch(e){say(e.message)}
 }
 async function signOut(revoke){
  const ok=await dialog(revoke?'Desconectar e revogar?':'Desconectar esta conta?','<p>O acesso guardado neste PC é apagado'+(revoke?' e o Google é avisado para cancelar a autorização do mimic':'')+'. <b>Seus saves e screenshots continuam</b> na sua conta e neste PC. O mimic segue funcionando como convidado.</p>',[{label:'Desconectar',danger:true,value:true},{label:'Cancelar',primary:true,value:false}],{focus:'button.primary'});
  if(!ok)return;try{await call('/mimic/signout',{revoke});await loadSession();say('Conta desconectada.');renderMain()}catch(e){say(e.message)}
 }
 async function wipeCloud(){
  const v=await dialog('Excluir dados do mimic na nuvem','<p>Isto apaga <b>definitivamente</b> a área do mimic na sua conta: saves, versões, screenshots enviados, perfil e biblioteca guardados lá. Seus arquivos neste PC (saves, backups e capturas) <b>não</b> são apagados.</p><p>Digite <b>EXCLUIR</b> para confirmar:</p><input type="text" id="mcWipe" autocomplete="off">',
   [{label:'Excluir da nuvem',danger:true,check:b=>b.querySelector('#mcWipe').value.trim()==='EXCLUIR',value:'EXCLUIR'},{label:'Cancelar',primary:true,value:null}]);
  if(!v)return;try{const r=await call('/mimic/cloud/delete-all',{confirm:v});say(r.deleted+' arquivo(s) do mimic excluídos da nuvem.');renderMain()}catch(e){say(e.message)}
 }

 /* ---------- antes de jogar ---------- */
 function bodyFor(route,data){
  if(!data||!data.gameId)return null;
  if(route==='/ports/launch')return data.id?{gameId:'rport_'+data.id,system:'',path:''}:null;
  if(String(data.gameId).startsWith('rport_'))return{gameId:data.gameId,system:'',path:''};
  return{gameId:data.gameId,system:data.system||'',path:data.path||''};
 }
 const withTimeout=(p,ms)=>Promise.race([p,new Promise((_,rej)=>setTimeout(()=>rej(new Error('tempo')),ms))]);
 async function beforePlay(body,title){
  if(!isAccount()||!body)return true;
  const last=S.checked.get(body.gameId);if(last&&Date.now()-last<90000)return true;
  body=Object.assign({title:title||''},body);
  let r;try{r=await withTimeout(call('/mimic/saves/check',body),12000)}catch(e){say('A nuvem não respondeu a tempo: abrindo com o save deste PC.');return true}
  S.checked.set(body.gameId,Date.now());
  if(r.note)say(r.note);
  if(r.action==='play')return true;
  const c=r.cloud||{};
  if(r.action==='download'){
   say('Trazendo o save mais novo da nuvem ('+(c.thisPc?'deste PC':c.device||'outro PC')+', '+when(c.made)+')…');
   try{await call('/mimic/saves/restore-cloud',body);say('Save da nuvem aplicado. O save anterior deste PC ficou guardado.');return true}
   catch(e){const v=await dialog('Não consegui trazer o save da nuvem','<p>'+esc(e.message)+'</p><p>Você pode jogar com o save que já está neste PC. Nada foi apagado.</p>',[{label:'Jogar com o save deste PC',value:'play',primary:true},{label:'Cancelar',value:null}]);return v==='play'}
  }
  const cf=r.conflict||{};
  if(r.autoKeepBoth){
   say('Conflito de save: mantendo os dois (o da nuvem fica guardado como backup)…');
   try{await call('/mimic/saves/resolve',Object.assign({choice:'keep_both'},body));return true}catch(e){say(e.message);return true}
  }
  const v=await dialog(title?'Qual save usar em '+title+'?':'Qual save usar?','<p>Este jogo foi salvo <b>neste PC</b> e também <b>na nuvem</b> desde a última sincronização. Nenhum dos dois foi apagado.</p>'+conflictSides(cf),
   [{label:'Manter os dois',value:'keep_both',primary:true},{label:'Manter o deste PC',value:'keep_local'},{label:'Usar o da nuvem',value:'keep_cloud'},{label:'Restaurar backup anterior…',value:'history'},{label:'Decidir depois',value:'later'},{label:'Cancelar',value:null}]);
  if(!v)return false;
  if(v==='later')return true;
  if(v==='history'){saveHistoryDialog(Object.assign({},body,{title}));return false}
  try{await call('/mimic/saves/resolve',Object.assign({choice:v},body));say(v==='keep_cloud'?'Save da nuvem aplicado; o deste PC ficou guardado.':v==='keep_local'?'Mantido o save deste PC; a versão da nuvem fica protegida no histórico.':'Os dois saves foram preservados.');return true}
  catch(e){say('Não foi possível resolver: '+e.message);return false}
 }
 const LAUNCH=new Set(['/launch','/launch-file','/launch-app','/launch-shortcut','/ports/launch']);
 const original=window.bridgeRequest;
 if(typeof original==='function'){
  window.bridgeRequest=async function(route,data){
   if(LAUNCH.has(route)&&isAccount()){const b=bodyFor(route,data);if(b&&!(await beforePlay(b,data&&data.title)))throw new Error('abertura cancelada.')}
   return original(route,data);
  };
 }

 /* ---------- saves por jogo (painel Saves) ---------- */
 const GSTATE={synced:['ok','Em dia'],pending:['busy','Envio pendente'],conflict:['bad','Conflito'],local_only:['warn','Só neste PC (maior que 95 MB)'],remote_missing:['warn','A cópia da nuvem sumiu — sobe de novo depois de jogar'],no_cloud:['off','Ainda sem save na nuvem']};
 function decorate(o){
  const {status,row,list,body,info,refresh}=o;
  const LABEL={partida:'depois de jogar',manual:'feito por você',auto:'ao abrir o jogo',envio:'enviado à nuvem','antes-de-restaurar':'antes de restaurar','antes-de-atualizar':'antes de atualizar','antes-de-desinstalar':'antes de desinstalar',nuvem:'veio da nuvem',conflito:'protegido (conflito)',importado:'importado da versão antiga'};
  list.querySelectorAll('.hx-item small').forEach((s,i)=>{const b=(info.backups||[])[i];if(!b)return;const l=LABEL[b.label]||b.label||'';s.textContent=(l?l+' · ':'')+(b.device?b.device+' · ':'')+size(b.size)+(b.broken?' · arquivo danificado':'')});
  if(info.undo&&(info.backups||[]).some(b=>b.file===info.undo)){
   const u=el('button','secondary','Desfazer última restauração');u.type='button';
   u.onclick=async()=>{if(u.dataset.c!=='1'){u.dataset.c='1';u.textContent='Confirmar: voltar o save de antes';return}
    try{await call('/saves/restore',Object.assign({backup:info.undo},body));say('Save de antes da restauração de volta.');refresh()}catch(e){status.textContent=e.message}};
   row.append(u);
  }
  const box=el('div','mc-gsave');list.before(box);
  if(!isAccount()){box.innerHTML='<div class="hd"><b>Nuvem</b><span class="mc-chip off"><i></i>Convidado</span></div><p class="mc-note">Entre com Google para guardar estes saves na sua conta e continuar em outro PC.</p>';
   const b=el('button','secondary','Abrir Mimic Cloud');b.type='button';b.onclick=()=>{closeGameModal();goTab('cloud')};box.append(b);return}
  if(!(info.files||[]).length){box.innerHTML='<div class="hd"><b>Nuvem · '+esc(PROV[info.cloud]||'')+'</b><span class="mc-chip warn"><i></i>Local dos saves desconhecido</span></div><p class="mc-note">Escolha a pasta de saves deste jogo para ligar o cloud save.</p>';return}
  box.innerHTML='<div class="hd"><b>Nuvem · '+esc(PROV[info.cloud]||'')+'</b><span data-s class="mc-chip busy"><i></i>Consultando…</span></div><div class="meta" data-m></div><div class="mc-row" data-r></div><div class="hx-list" data-l style="margin-top:8px"></div>';
  call('/mimic/saves/history',Object.assign({title:''},body)).then(h=>{
   const st=h.state||{},cl=h.cloud,on=h.enabled!==false;
   const g=!on?['off','Cloud save desligado']:h.conflict?GSTATE.conflict:GSTATE[st.status]||(cl?['ok','Cloud save disponível']:GSTATE.no_cloud);
   box.querySelector('[data-s]').outerHTML='<span class="mc-chip '+g[0]+'"><i></i>'+esc(g[1])+'</span>';
   box.querySelector('[data-m]').innerHTML='<span>Última sincronização: '+esc(when(st.last_sync_at))+'</span><span>Versões na nuvem: '+(cl?cl.versions.length:0)+'</span>'+(st.size?'<span>Tamanho: '+size(st.size)+'</span>':'')+(h.cloudError?'<span>⚠ '+esc(h.cloudError)+'</span>':'');
   const r=box.querySelector('[data-r]');
   const b=(l,f,c)=>{const x=el('button',c||'secondary',l);x.type='button';x.onclick=f;r.append(x);return x};
   if(h.conflict)b('Resolver conflito',async()=>{const v=await dialog('Conflito de save',conflictSides(h.conflict),[{label:'Manter os dois',value:'keep_both',primary:true},{label:'Manter o deste PC',value:'keep_local'},{label:'Usar o da nuvem',value:'keep_cloud'},{label:'Cancelar',value:null}]);
    if(!v)return;try{await call('/mimic/saves/resolve',Object.assign({choice:v},body));say('Conflito resolvido.');refresh()}catch(e){status.textContent=e.message}},'primary');
   if(on)b('Enviar agora',async e=>{const x=e.currentTarget;x.disabled=true;x.textContent='Enviando…';try{const u=await call('/mimic/saves/push',body);say(u.result==='already'?'A nuvem já tem este save.':u.result==='conflict'?'Conflito: este PC e a nuvem mudaram. Resolva acima.':u.result==='skipped'?'Não enviado: '+u.reason:'Save enviado para a nuvem.');refresh()}catch(err){say(err.message);x.disabled=false;x.textContent='Enviar agora'}});
   b(on?'Desligar cloud save deste jogo':'Ligar cloud save deste jogo',async()=>{try{await call('/mimic/saves/toggle',Object.assign({enabled:!on},body));refresh()}catch(e){status.textContent=e.message}});
   const l=box.querySelector('[data-l]');
   for(const v of (cl&&cl.versions)||[]){
    const cur=v.id===cl.current;
    const it=el('div','hx-item','<div><b>☁ '+esc(when(v.created_at))+(cur?' · atual':'')+(v.protected?' · protegida':'')+'</b><small>'+esc(v.device_name||'PC')+' · '+size(v.size_bytes)+(v.playtime_seconds?' · '+hours(v.playtime_seconds)+' de jogo':'')+'</small></div>');
    const rb=el('button','secondary','Restaurar');rb.type='button';
    rb.onclick=async()=>{const names=(info.files||[]).map(f=>f.name);
     const ok=await dialog('Restaurar este save da nuvem?','<p>Versão de '+esc(new Date(v.created_at).toLocaleString('pt-BR'))+' ('+esc(v.device_name||'PC')+').</p><p>Serão substituídos neste PC:</p><div class="mc-files">'+(names.map(esc).join('<br>')||'(nenhum arquivo atual)')+'</div><p class="hx-note">O save atual é guardado como backup antes. Feche o jogo antes de restaurar.</p>',[{label:'Restaurar',primary:true,value:true},{label:'Cancelar',value:false}]);
     if(!ok)return;rb.disabled=true;try{const x=await call('/mimic/saves/restore-cloud',Object.assign({version:v.id},body));say(x.restored+' arquivo(s) restaurado(s) da nuvem.');refresh()}catch(e){status.textContent=e.message;rb.disabled=false}};
    const db=el('button','secondary','Baixar como backup');db.type='button';db.onclick=async()=>{try{await call('/mimic/saves/download',Object.assign({version:v.id},body));say('Cópia baixada para os backups deste jogo.');refresh()}catch(e){say(e.message)}};
    it.append(rb,db);l.append(it);
   }
  }).catch(e=>{const s=box.querySelector('[data-s]');if(s)s.outerHTML='<span class="mc-chip warn"><i></i>Sem acesso à nuvem agora</span>';box.querySelector('[data-m]').textContent=e.message});
 }
 function closeGameModal(){$$('.modal-backdrop.open').forEach(m=>m.classList.remove('open'))}
 // Antes de restaurar um backup local: mostra o que será substituído.
 async function confirmRestore(body,file,title){
  let p;try{p=await call('/mimic/saves/preview',Object.assign({backup:file},body))}catch(e){p={files:[],problem:e.message}}
  if(p.running){await dialog('Feche o jogo primeiro','<p>O jogo está aberto e usando estes arquivos. Feche-o antes de restaurar.</p>',[{label:'OK',primary:true,value:1}]);return false}
  return !!(await dialog('Restaurar este backup?','<p>Arquivos que serão substituídos'+(title?' em <b>'+esc(title)+'</b>':'')+':</p><div class="mc-files">'+((p.files||[]).map(f=>esc(f.file)).join('<br>')||'—')+'</div>'+(p.problem?'<p class="hx-note">⚠ '+esc(p.problem)+'</p>':'')+((p.skipped||[]).length?'<p class="hx-note">Não têm lugar neste PC e serão pulados: '+esc(p.skipped.join(', '))+'</p>':'')+'<p class="hx-note">O save atual é guardado como backup antes (dá para desfazer).</p>',[{label:'Restaurar',primary:true,value:true},{label:'Cancelar',value:false}]));
 }
 async function saveHistoryDialog(body){
  let h;try{h=await call('/mimic/saves/history',body)}catch(e){return say(e.message)}
  const vs=(h.cloud&&h.cloud.versions)||[];
  const v=await dialog('Versões de '+(body.title||'este jogo'),vs.length?'<div class="mc-hist">'+vs.map(x=>'<div><label class="cs-chk"><input type="radio" name="mcV" value="'+esc(x.id)+'"> '+esc(new Date(x.created_at).toLocaleString('pt-BR'))+' · '+esc(x.device_name||'PC')+' · '+size(x.size_bytes)+(x.id===h.cloud.current?' · atual':'')+'</label></div>').join('')+'</div><p class="hx-note">O save atual deste PC é guardado antes de restaurar.</p>':'<p>Nenhuma versão na nuvem.</p>',
   vs.length?[{label:'Restaurar a escolhida',primary:true,value:b=>(b.querySelector('input[name=mcV]:checked')||{}).value||null},{label:'Cancelar',value:null}]:[{label:'Fechar',primary:true,value:null}]);
  if(!v)return;try{const r=await call('/mimic/saves/restore-cloud',Object.assign({version:v},body));say(r.restored+' arquivo(s) restaurado(s).');if(tab==='cloud')renderMain()}catch(e){say(e.message)}
 }

 /* ---------- biblioteca ---------- */
 const sameSet=(a,b)=>{const x=[...new Set(a||[])].sort(),y=[...new Set(b||[])].sort();return x.length===y.length&&x.every((v,i)=>v===y[i])};
 const readLS=(k,d)=>{try{const v=JSON.parse(localStorage.getItem(k)||'null');return v==null?d:v}catch(e){return d}};
 async function syncLibrary(force){
  if(!isAccount())return;
  if(!force&&Date.now()-S.libAt<15*60000)return;
  S.libAt=Date.now();
  const fav=readLS('arcade_favorites',[]),col=readLS('arcade_collections',{});
  let games=[];try{games=(customGames||[]).map(g=>({id:g.id,title:g.title,system:g.system,format:g.format,pcStore:g.pcStore,storeId:g.storeId,emulatorId:g.emulatorId,coverName:g.coverName,fileName:g.fileName||String(g.folderPath||'').split(/[\\/]/).pop()}))}catch(e){}
  let r;try{r=await call('/mimic/library/sync',{favorites:Array.isArray(fav)?fav:[],collections:col&&typeof col==='object'?col:{},games})}catch(e){return}
  if(r.guest)return;
  S.notInstalled=r.notInstalled||[];
  let changed=false;
  if(r.applied&&r.applied.favorites&&!sameSet(r.favorites,fav)){localStorage.setItem('arcade_favorites',JSON.stringify(r.favorites||[]));changed=true}
  if(r.applied&&r.applied.collections&&JSON.stringify(r.collections||{})!==JSON.stringify(col)){
   const norm=o=>JSON.stringify(Object.keys(o||{}).sort().map(k=>[k,[...(o[k]||[])].sort()]));
   if(norm(r.collections)!==norm(col)){localStorage.setItem('arcade_collections',JSON.stringify(r.collections||{}));changed=true}}
  if(changed){try{if((tab==='games'||tab==='home')&&!$('.modal-backdrop.open'))renderMain()}catch(e){}say('Biblioteca sincronizada com a sua conta.')}
 }
 setInterval(()=>syncLibrary(false).catch(()=>{}),5*60000);

 /* ---------- Configurações > Saves na nuvem (atalho para a página) ---------- */
 function buildSettings(){
  if($('#mcSettings'))return;const anchor=$('#settingsModal .modal-actions');if(!anchor)return;
  const s=el('div','library-scan');s.id='mcSettings';
  s.innerHTML='<h3 style="margin:0 0 4px;font-size:15px">Saves na nuvem</h3><p class="mc-note" data-s>…</p><div class="hx-row"><button class="secondary" type="button" data-a="cloud">Abrir Mimic Cloud</button><button class="secondary" type="button" data-a="gallery">Galeria e captura de tela</button></div>';
  anchor.before(s);
  s.querySelector('[data-a="cloud"]').onclick=()=>{$('#settingsModal').classList.remove('open');goTab('cloud')};
  s.querySelector('[data-a="gallery"]').onclick=()=>{$('#settingsModal').classList.remove('open');goTab('gallery')};
 }
 function paintSettings(){const p=$('#mcSettings [data-s]');if(!p)return;const s=S.session;
  p.textContent=!s?'':s.mode==='account'?'Conectado ao '+(PROV[s.provider]||s.provider)+(s.account&&s.account.email?' ('+s.account.email+')':'')+'. '+((s.status&&s.status.text)||''):'Você está como convidado: saves e screenshots ficam só neste PC.'}
 buildSettings();
 const sm=$('#settingsModal');if(sm)new MutationObserver(()=>{if(sm.classList.contains('open')){buildSettings();loadSession().then(paintSettings)}}).observe(sm,{attributes:true,attributeFilter:['class']});

 /* ---------- início ---------- */
 addNav();
 loadSession().then(async s=>{
  paintSettings();
  if(s&&s.mode==='none'){
   await window.HubIntro?.ready;
   openLogin(false);
  }
  else{readyResolve();if(s&&s.mode==='account')setTimeout(()=>syncLibrary(true).catch(()=>{}),4000)}
 }).catch(()=>readyResolve());
 setInterval(()=>{if(!document.hidden)loadSession()},60000);

 window.MimicLogin={ready,open:openLogin};
 window.CloudSaves={decorate,beforePlay,dialog,confirmRestore,refresh:loadSession,openSettings:()=>goTab('cloud')};
})();
