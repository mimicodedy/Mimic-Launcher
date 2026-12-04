/* ===== Configuração guiada dos consoles (aba Sistemas) =====
   Um cartão por console com o que falta para jogar (emulador, BIOS, jogos) e um passo a passo que resolve cada item
   com o que o mimic já sabe fazer: achar o emulador instalado, instalar a versão portátil, escolher o .exe, conferir e
   colocar a BIOS, ler a pasta dos jogos. Nada é baixado sem o jogador clicar, e BIOS nunca é baixada. */
(function(){
 'use strict';
 const q=s=>document.querySelector(s);
 const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 const mkEl=(tag,cls,html)=>{const e=document.createElement(tag);if(cls)e.className=cls;if(html!=null)e.innerHTML=html;return e};
 const sleep=ms=>new Promise(r=>setTimeout(r,ms));
 let cache=null,cacheAt=0,loading=null;

 async function load(force){
  if(!force&&cache&&Date.now()-cacheAt<60000)return cache;
  if(loading)return loading;
  loading=(async()=>{
   const [a,b]=await Promise.all([bridgeRequest('/emus/install-list',{}).catch(()=>({emulators:[]})),bridgeRequest('/emus/bios',{}).catch(()=>({bios:[]}))]);
   cache={emus:a.emulators||[],sevenZip:!!a.sevenZip,bios:b.bios||[]};cacheAt=Date.now();return cache})();
  try{return await loading}finally{loading=null}
 }
 const gameCount=sys=>(gamesBySystem.get(sys)||[]).filter(g=>!g.portId).length;
 const profile=sys=>emulatorProfiles[sys]||{};
 const emuName=sys=>{const p=profile(sys);return p.exePath?((emulators.find(e=>e.id===p.emulatorId)||{}).name||String(p.exePath).split(/[\\/]/).pop()):''};
 const candidates=(sys,c)=>(c?c.emus:[]).filter(e=>(e.systems||[]).includes(sys));
 function status(sys,c){
  const n=gameCount(sys),emu=!!profile(sys).exePath;
  const bios=c?c.bios.filter(b=>b.system===sys):[],biosMiss=bios.filter(b=>!b.ok&&!b.optional);
  if(!emu)return{cls:'miss',text:'Falta o emulador',sub:n?n+(n===1?' jogo esperando':' jogos esperando'):'Nada configurado ainda'};
  if(biosMiss.length)return{cls:'warn',text:'Falta a BIOS',sub:emuName(sys)+' · '+biosMiss[0].label};
  if(!n)return{cls:'warn',text:'Sem jogos',sub:emuName(sys)+' · escolha a pasta dos jogos'};
  return{cls:'ok',text:'Pronto para jogar',sub:emuName(sys)+' · '+n+(n===1?' jogo':' jogos')};
 }
 /* consoles que aparecem: os que têm jogos ou emulador configurado (o resto entra pelo "Outro console") */
 function mine(){return systemsInOrder().filter(s=>gameCount(s.id)>0||profile(s.id).exePath)}

 /* ---------- cartões ---------- */
 function card(s,c){
  const st=status(s.id,c);
  const b=mkEl('button','gs-card '+st.cls,'<span class="gs-name">'+esc(s.name)+'</span><span class="gs-st"><i></i>'+esc(st.text)+'</span><span class="gs-sub">'+esc(st.sub)+'</span>');
  b.type='button';b.dataset.nav=1;b.dataset.kind='setup';b.dataset.id=s.id;b.setAttribute('aria-label',s.name+': '+st.text);
  b.onclick=()=>openWizard(s.id);return b;
 }
 function render(box){
  const wrap=mkEl('section','gs-wrap');wrap.id='gsWrap';
  wrap.innerHTML='<div class="gs-head"><h2>Configurar consoles</h2><p>O que falta para cada console abrir os jogos. Escolha um para resolver passo a passo.</p></div><div class="gs-grid"></div>';
  box.prepend(wrap);
  const draw=c=>{const g=wrap.querySelector('.gs-grid');if(!g.isConnected)return;
   const had=g.contains(document.activeElement)?document.activeElement.dataset.id:null;
   g.replaceChildren(...mine().map(s=>card(s,c)));
   const other=mkEl('button','gs-card','<span class="gs-name">＋ Outro console</span><span class="gs-st">Configurar um console novo</span><span class="gs-sub">Emulador, BIOS e pasta dos jogos</span>');
   other.type='button';other.dataset.nav=1;other.dataset.kind='setup';other.dataset.id='@other';other.onclick=()=>openWizard('');g.append(other);
   if(had){const t=g.querySelector('[data-id="'+CSS.escape(had)+'"]');if(t)t.focus({preventScroll:true})}};
  draw(cache);   /* na hora com o que já se sabe; a BIOS chega logo depois */
  load(false).then(draw).catch(()=>{});
 }

 /* ---------- passo a passo ---------- */
 let cur='',busy=false;
 function modal(){
  let m=q('#gsModal');if(m)return m;
  m=mkEl('div','modal-backdrop','<div class="modal gs-modal" role="dialog" aria-modal="true" aria-labelledby="gsTitle"><h2 id="gsTitle">Configurar console</h2><div class="gs-pick" hidden><label>Console <select id="gsSys"></select></label></div><div class="gs-steps"></div><p class="hx-note" id="gsSt" role="status"></p><div class="modal-actions"><button type="button" class="primary" id="gsPlay" hidden>Ver os jogos</button><button type="button" class="secondary" data-x>Fechar</button></div></div>');
  m.id='gsModal';document.body.append(m);
  m.addEventListener('click',e=>{if(e.target===m||e.target.closest('[data-x]'))m.classList.remove('open')});
  m.querySelector('#gsSys').addEventListener('change',e=>{cur=e.target.value;draw()});
  m.querySelector('#gsPlay').onclick=()=>{m.classList.remove('open');selectedSystem=cur;switchTab('games')};
  /* ao fechar: atualiza os cartões e volta o foco para o console que estava sendo configurado */
  new MutationObserver(()=>{if(m.classList.contains('open'))return;
   if(tab==='systems'){const id=cur;renderMain(id?{kind:'setup',id}:null)}}).observe(m,{attributes:true,attributeFilter:['class']});
  return m;
 }
 const say=t=>{const e=q('#gsSt');if(e)e.textContent=t||''};
 function btn(label,cls,fn){const b=mkEl('button',cls||'secondary');b.type='button';b.textContent=label;b.onclick=async()=>{if(busy)return;busy=true;b.disabled=true;try{await fn(b)}catch(e){say(e.message||String(e))}finally{busy=false;if(b.isConnected)b.disabled=false}};return b}
 /* ajuda da BIOS para quem nunca ouviu falar: o que é, por que o mimic não baixa e como tirar do próprio console */
 function biosHelp(name){
  const d=mkEl('details','gs-help');
  d.innerHTML='<summary>Como conseguir a BIOS?</summary><ol>'+
   '<li>A BIOS é o "programa de ligar" do '+esc(name)+'. Ela é da fabricante e tem direitos autorais, por isso o mimic não baixa e sites que oferecem para baixar são pirataria (e costumam trazer vírus).</li>'+
   '<li>O jeito certo é copiar do seu próprio console. Para PlayStation, o console precisa rodar programas caseiros (ex.: memory card com FreeMcBoot).</li>'+
   '<li>Rode no console um programa que copia a BIOS para um pendrive (para PS2, o mais usado é o <b>biosdrain</b>). Ele gera um arquivo .bin.</li>'+
   '<li>Ligue o pendrive no PC, clique em <b>Escolher arquivo…</b> aqui e escolha esse .bin.</li></ol>';
  return d;
 }
 function step(n,state,title,desc,buttons){
  const r=mkEl('div','gs-step '+state,'<span class="n">'+(state==='done'?'✓':n)+'</span><div><div class="tt">'+esc(title)+'</div><div class="ds">'+esc(desc)+'</div></div>');
  const box=mkEl('div','gs-btns');(buttons||[]).forEach(b=>box.append(b));r.append(box);return r;
 }
 async function useExe(sys,exe,isRetro){
  let r=await HubEmu.setupPath(sys,exe);
  if(!r.ok&&isRetro){say('Baixando o núcleo do RetroArch para '+(sysById(sys)?.name||sys)+'…');
   try{await bridgeRequest('/emus/install-core',{exe,system:sys})}catch(e){}
   r=await HubEmu.setupPath(sys,exe)}
  if(!r.ok)throw new Error(r.message);
  say(r.message);toast((sysById(sys)?.name||sys)+': '+r.message);
 }
 async function install(sys,e){
  await bridgeRequest('/emus/install',{id:e.id});
  for(;;){await sleep(900);let j;try{j=await bridgeRequest('/emus/install-status',{id:e.id})}catch(x){throw new Error('Não consegui acompanhar a instalação.')}
   say((j.percent?j.percent+'% · ':'')+(j.message||'Instalando…'));
   if(j.state==='running')continue;
   if(j.state!=='done')throw new Error(j.error||j.message||'A instalação falhou.');
   await useExe(sys,j.exe,e.id==='retroarch');return}
 }
 async function draw(){
  const m=modal(),box=m.querySelector('.gs-steps'),pick=m.querySelector('.gs-pick'),sel=m.querySelector('#gsSys');
  if(!cur){   /* "Outro console": escolhe primeiro */
   const c=await load(false).catch(()=>null),ok=new Set();(c?c.emus:[]).forEach(e=>(e.systems||[]).forEach(x=>ok.add(x)));
   const list=systemsInOrder().filter(s=>ok.has(s.id)||CONSOLE_FRONT[s.id]);
   sel.innerHTML='<option value="">— escolha o console —</option>'+list.map(s=>'<option value="'+esc(s.id)+'">'+esc(s.name)+'</option>').join('');
   pick.hidden=false;q('#gsTitle').textContent='Configurar um console';box.replaceChildren();q('#gsPlay').hidden=true;say('');
   setTimeout(()=>sel.focus(),30);return}
  const s=sysById(cur),name=s?s.name:cur;q('#gsTitle').textContent='Configurar '+name;
  if(!pick.hidden&&sel.value!==cur)sel.value=cur;
  const c=await load(true).catch(()=>({emus:[],bios:[]}));
  const p=profile(cur),cands=candidates(cur,c),n=gameCount(cur);
  const steps=[];
  /* 1. emulador */
  if(p.exePath){
   steps.push(step(1,'done','Emulador: '+emuName(cur),p.exePath,[btn('Trocar…','secondary',async()=>{const r=await HubEmu.choose(cur);say(r.message);if(r.ok)draw()})]));
  }else{
   const inst=cands.find(e=>e.installed&&e.exe),get=cands.find(e=>!e.installed&&!e.external);
   const bs=[];
   if(inst)bs.push(btn('Usar o '+inst.name,'primary',async()=>{await useExe(cur,inst.exe,inst.id==='retroarch');draw()}));
   else if(get)bs.push(btn('Instalar o '+get.name,'primary',async()=>{await install(cur,get);draw()}));
   bs.push(btn('Já tenho: escolher .exe…','secondary',async()=>{const r=await HubEmu.choose(cur);say(r.message);if(r.ok)draw()}));
   const desc=inst?'Encontrei o '+inst.name+' neste PC: '+inst.exe:get?'O mimic baixa o '+get.name+' do site oficial e já deixa pronto para jogar.':'Escolha o executável do emulador que você usa para '+name+'.';
   steps.push(step(1,'todo','Emulador',desc,bs));
  }
  /* 2. BIOS (o mimic só confere; nunca baixa) */
  const bios=c.bios.filter(b=>b.system===cur),miss=bios.filter(b=>!b.ok&&!b.optional);
  if(!p.exePath)steps.push(step(2,'','BIOS','Conferida depois que o emulador estiver configurado.',[]));
  else if(!bios.length)steps.push(step(2,'done','BIOS','Este console não pede BIOS no emulador escolhido.',[]));
  else if(!miss.length)steps.push(step(2,'done','BIOS',bios.filter(b=>b.ok).map(b=>b.model||b.files.join(', ')).join(' · ')||'Instalada',[]));
  else{const b=miss[0],bs=[];
   if(!b.firmware)bs.push(btn('Escolher arquivo…','primary',async()=>{const f=await bridgeRequest('/pick',{kind:'file',title:b.label});if(!f||!f.path)return;const res=await bridgeRequest('/emus/bios-place',{system:cur,path:f.path});toast('BIOS colocada: '+res.file);draw()}));
   bs.push(btn('Abrir pasta','secondary',()=>bridgeRequest('/emus/bios-open',{dir:b.dir})));
   const st2=step(2,'todo','BIOS: '+b.label,'É um arquivo do próprio console que o emulador precisa para ligar. Escolha o arquivo e o mimic confere e coloca no lugar certo.',bs);
   st2.querySelector('div').append(biosHelp(name));steps.push(st2)}
  /* 3. jogos */
  const add=(label,fixed,cls)=>btn(label,cls||(n?'secondary':'primary'),async()=>{say(fixed?'Procurando jogos…':'Escolha a pasta…');
   const root=fixed?(await bridgeRequest('/emus/games-folder',{system:cur})).path:'';const r=await importSystemFolder(cur,say,root);
   if(r&&r.cancelled){say('');return}
   if(tab==='games'||tab==='emus')renderMain();
   say((r&&r.added?'✓ '+(r.added===1?'Jogo adicionado: ':r.added+' jogos adicionados: ')+(r.names||[]).slice(0,3).join(', ')+(r.added>3?'…':''):'Nenhum jogo de '+name+' nessa pasta.'+((typeof CONSOLE_EXTS!=='undefined'&&CONSOLE_EXTS[cur])?' Formatos aceitos: '+CONSOLE_EXTS[cur].join(', ')+'.':'')));draw()});
  /* o jeito mais simples: abrir a pasta própria do console, colar os jogos e mandar procurar (sem escolher pasta) */
  const openGames=btn('Abrir pasta dos jogos','secondary',()=>bridgeRequest('/emus/games-folder',{system:cur,open:true}));
  steps.push(step(3,n?'done':'todo','Jogos',n?n+(n===1?' jogo na biblioteca.':' jogos na biblioteca.'):'Clique em "Abrir pasta dos jogos", copie os arquivos dos jogos de '+name+' para ela e depois clique em "Procurar jogos". Se os jogos já estão em outra pasta, use "Escolher outra pasta…".',
   n?[openGames,add('Procurar jogos novos',true,'secondary'),add('Adicionar outra pasta…')]:[openGames,add('Procurar jogos',true,'primary'),add('Escolher outra pasta…',false,'secondary')]));
  box.replaceChildren(...steps);
  const ready=!!p.exePath&&!miss.length&&n>0;
  q('#gsPlay').hidden=!ready;
  if(ready&&!q('#gsSt').textContent)say(name+' está pronto para jogar.');
  /* foco: no primeiro passo que falta (ou no "Ver os jogos") */
  if(m.contains(document.activeElement)&&document.activeElement.tagName==='BUTTON'&&document.activeElement.isConnected)return;
  const f=box.querySelector('.gs-step.todo button')||(ready?q('#gsPlay'):null)||m.querySelector('[data-x]');setTimeout(()=>f&&f.focus(),30);
 }
 function openWizard(sys){
  const m=modal();cur=sys||'';m.querySelector('.gs-pick').hidden=!!sys;say('');
  m.classList.add('open');draw();
 }
 window.HubSetup={render,open:openWizard,refresh:()=>load(true)};
})();
