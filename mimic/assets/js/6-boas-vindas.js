/* mimic — introdução na primeira abertura: o que o mimic faz, como trazer as coisas do jogador e o idioma.
   Pode ser vista de novo em Configurações › Sobre. */
(function(){
 'use strict';
 const KEY='mimic_intro_completed';
 let finishIntro;
 const ready=new Promise(resolve=>{finishIntro=resolve});
 const T=k=>window.HubLang?HubLang.t(k):k;
 const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 const LAST=4;   /* idioma · o que faz · trazer jogos · conta e nuvem · controles */
 let step=0,box=null,scan=null;
 const libGames=()=>{try{return customGames||[]}catch(e){return []}};

 function detect(){
  if(!scan)scan=scanGames();
  return scan;
 }

 async function scanGames(){
  const found={roms:0,emus:[],pc:0,ports:0};
  try{found.roms=libGames().filter(g=>!g.pcStore&&!String(g.id).startsWith('rport_')).length}catch(e){}
  try{const r=await bridgeRequest('/emus/install-list',{});found.emus=(r.emulators||[]).filter(e=>e.installed).map(e=>e.name)}catch(e){}
  try{const r=await bridgeRequest('/pc/scan',{});found.pc=(r.games||[]).filter(g=>!libGames().some(x=>x.id===g.gameId)).length;found.pcList=r.games||[]}catch(e){}
  try{const r=await bridgeRequest('/ports/catalog',{});const l=r.items||r.ports||r;found.ports=(Array.isArray(l)?l:[]).filter(p=>p.installed).length}catch(e){}
  return found;
 }

 function close(done){
  if(!box)return;
  box.remove();box=null;document.removeEventListener('keydown',onKey,true);
  if(done!==false){try{localStorage.setItem(KEY,'1')}catch(e){}finishIntro()}
 }
 function onKey(e){
  if(!box)return;
  if(e.key==='Escape'){e.preventDefault();e.stopPropagation();if(step>0)go(step-1)}
  else if(e.key==='ArrowRight'&&!/select|input/i.test(document.activeElement.tagName)){e.preventDefault();e.stopPropagation();if(step<LAST)go(step+1)}
  else if(e.key==='ArrowLeft'&&!/select|input/i.test(document.activeElement.tagName)){e.preventDefault();e.stopPropagation();if(step>0)go(step-1)}
 }

 function card(icon,title,desc){return '<div class="ob-card"><span class="ob-ic">'+icon+'</span><b>'+esc(title)+'</b><small>'+esc(desc)+'</small></div>'}

 async function go(n){
  step=n;if(!box)return;
  const body=box.querySelector('.ob-body'),dots=box.querySelector('.ob-dots');
  dots.innerHTML=[0,1,2,3,4].map(i=>'<i class="'+(i===n?'on':'')+'"></i>').join('');
  let html='';
  if(n===0){
   const ch=window.HubLang?HubLang.choice():'auto';
   html='<div class="ob-hero"><span class="ob-logo"><img class="ob-face" src="assets/brand/mimic-rosto.svg" alt=""><img class="ob-name" src="assets/brand/mimic-nome-branco.svg" alt="mimic"></span><h1>'+esc(T('ob.welcome'))+'</h1><p>'+esc(T('ob.welcomeSub'))+'</p></div>'+
    '<label class="ob-lang">'+esc(T('ob.lang'))+' <select id="obLang">'+(window.HubLang?HubLang.langs:[]).map(([c,l])=>'<option value="'+c+'"'+(c===ch?' selected':'')+'>'+esc(l)+'</option>').join('')+'</select></label>'+
    (window.HubLang&&HubLang.current()!=='pt-BR'?'<p class="ob-note">'+esc(T('ob.partial'))+'</p>':'');
  }else if(n===1){
   html='<h2>'+esc(T('ob.whatTitle'))+'</h2><div class="ob-grid">'+card('🎮',T('ob.what1'),T('ob.what1d'))+card('🧩',T('ob.what2'),T('ob.what2d'))+card('🖥',T('ob.what3'),T('ob.what3d'))+card('💾',T('ob.what4'),T('ob.what4d'))+'</div>';
  }else if(n===2){
   html='<h2>'+esc(T('ob.bringTitle'))+'</h2><p class="ob-sub">'+esc(T('ob.bringSub'))+'</p><div class="ob-actions">'+
    '<button type="button" data-a="roms"><span>📁</span>'+esc(T('ob.bring1'))+'<small data-f="roms"></small></button>'+
    '<button type="button" data-a="pc"><span>🖥</span>'+esc(T('ob.bring2'))+'<small data-f="pc"></small></button>'+
    '<button type="button" data-a="emus"><span>🕹</span>'+esc(T('ob.bring3'))+'<small data-f="emus"></small></button>'+
    '<button type="button" data-a="ports"><span>🧩</span>'+esc(T('ob.bring4'))+'<small data-f="ports"></small></button></div>';
  }else if(n===3){
   const g=S=>S&&S.mode==='account'?'<p class="ob-sub">✓ '+esc(S.account&&S.account.email||'')+'</p>':'';
   html='<h2>'+esc(T('ob.cloudTitle'))+'</h2><p class="ob-sub">'+esc(T('ob.cloudSub'))+'</p><div class="ob-grid">'+card('👤',T('ob.c1'),T('ob.c1d'))+card('🖼',T('ob.c2'),T('ob.c2d'))+card('☁',T('ob.c3'),T('ob.c3d'))+card('🔒',T('ob.c4'),T('ob.c4d'))+'</div>';
  }else{
   html='<h2>'+esc(T('ob.ctrlTitle'))+'</h2><ul class="ob-keys">'+['ob.ctrl1','ob.ctrl2','ob.ctrl3','ob.ctrl4','ob.ctrl5'].map(k=>{const p=T(k).split(' — ');return '<li><kbd>'+esc(p[0])+'</kbd> '+esc(p[1]||'')+'</li>'}).join('')+'</ul><p class="ob-sub">🎮 '+esc(T('ob.ctrl6'))+'</p>';
  }
  body.innerHTML=html;
  const back=box.querySelector('[data-nav="back"]'),next=box.querySelector('[data-nav="next"]');
  back.textContent=T('ob.back');back.hidden=n===0;next.textContent=n===LAST?T('ob.start'):T('ob.next');box.querySelector('[data-nav="skip"]').textContent=T('ob.skip');
  const sel=box.querySelector('#obLang');
  if(sel)sel.onchange=()=>{HubLang.set(sel.value);go(0)};
  if(n===2){
   box.querySelectorAll('[data-a]').forEach(b=>b.onclick=()=>act(b.dataset.a,b));
  }
  (box.querySelector('select,[data-a]')||next).focus();
  if(n===2){
   const d=await detect();if(!box||step!==2)return;
   const f=(k,v)=>{const e=box.querySelector('[data-f="'+k+'"]');if(e)e.textContent=v};
   f('roms',d.roms?T('ob.found')+' '+d.roms:'');f('pc',d.pc?T('ob.found')+' '+d.pc:'');f('emus',d.emus.length?T('ob.found')+' '+d.emus.join(', '):'');f('ports',d.ports?T('ob.found')+' '+d.ports:'');
  }
 }

 async function act(a,b){
  if(a==='pc'){
   b.disabled=true;
   const d=await detect();const novos=(d.pcList||[]).filter(g=>!libGames().some(x=>x.id===g.gameId));
   b.disabled=false;
   const small=b.querySelector('small');
   if(!novos.length){small.textContent=T('ob.none');return}
   try{saveAddedGames(novos.map(g=>Integracoes.pcGameObject(g)),'pc');small.textContent='✓ '+novos.length;d.pc=0}catch(e){small.textContent=e.message}
   return;
  }
  close();
  if(a==='roms')document.getElementById('bAdd')?.click();
  else if(a==='emus'){openSettings();setTimeout(()=>showSettingsCat('emus',true),80)}
  else if(a==='ports')document.querySelector('[data-tab="ports"]')?.click();
 }

 function open(){
  if(box)return;
  box=document.createElement('div');box.className='ob-backdrop';box.setAttribute('role','dialog');box.setAttribute('aria-modal','true');
  box.innerHTML='<div class="ob"><div class="ob-body"></div><footer><div class="ob-dots"></div><div class="ob-btns"><button type="button" class="ob-link" data-nav="skip"></button><button type="button" class="secondary" data-nav="back"></button><button type="button" class="primary" data-nav="next"></button></div></footer></div>';
  document.body.append(box);
  box.querySelector('[data-nav="skip"]').onclick=()=>close();
  box.querySelector('[data-nav="back"]').onclick=()=>go(Math.max(0,step-1));
  box.querySelector('[data-nav="next"]').onclick=()=>step<LAST?go(step+1):close();
  document.addEventListener('keydown',onKey,true);
  go(0);
 }

 // botão em Configurações › Sobre
 function aboutButton(){
  const about=document.querySelector('.sp-about');if(!about||about.querySelector('#obAgain'))return;
  const b=document.createElement('button');b.type='button';b.className='secondary';b.id='obAgain';b.textContent=T('ob.again');b.style.marginTop='12px';
  b.onclick=()=>{document.querySelector('#settingsModal .modal-actions button')?.click();scan=null;setTimeout(open,150)};
  about.append(b);
 }
 const sm=document.getElementById('settingsModal');
 if(sm)new MutationObserver(()=>{if(sm.classList.contains('open'))setTimeout(aboutButton,50)}).observe(sm,{attributes:true,attributeFilter:['class']});
 document.addEventListener('hub-lang',()=>{const b=document.getElementById('obAgain');if(b)b.textContent=T('ob.again')});

 let first=true;try{first=localStorage.getItem(KEY)!=='1'}catch(e){}
 window.HubIntro={open,ready};
 if(first)document.addEventListener('DOMContentLoaded',open,{once:true});
 else finishIntro();
})();
