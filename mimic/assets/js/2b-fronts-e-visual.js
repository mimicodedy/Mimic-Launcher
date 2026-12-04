/* mimic — Fronts de console (PS1/PS2/PS3), formato das capas, painel superior e camadas visuais. (antes parte do 2-hub.js; os arquivos 2a..2d rodam em sequência e dividem o mesmo escopo global) */
/* ---------- Ponte dos fronts de console (PS1, PS2, PS3) ----------
   Os fronts são da mesma origem (iframe srcdoc) e usam window.ConsoleHub.for('ps2') etc.:
   jogos reais do sistema, capas, tempo de jogo, favoritos, iniciar, adicionar jogos e memory card. */
const CONSOLE_FRONT={ps1:{close:()=>closePS1(),mode:()=>ps1Mode==='ps1',emu:'duckstation'},ps2:{close:()=>closePS2(),mode:()=>ps2Mode==='ps2',emu:'pcsx2'},ps3:{close:()=>closePS3(),mode:()=>ps3Mode==='ps3',emu:'rpcs3'}};
let consoleImportBusy=false;
/* formatos de jogo de cada console (o resto da pasta, como README.md e notas, fica de fora) */
/* Jogos já adicionados pelos fronts: se houver um port (.exe de jogo) na mesma pasta do disco, liga ao jogo */
setTimeout(async()=>{try{
 const todo=customGames.filter(g=>/^front_/.test(g.libraryId||'')&&!g.standaloneExe&&!g.portLinkChecked&&g.folderPath&&!/\.exe$/i.test(g.folderPath));if(!todo.length)return;
 const dirOf=p=>String(p).replace(/[\\/][^\\/]*$/,'');let changed=0;const cache=new Map();
 for(const g of todo){const d=dirOf(g.folderPath);let ex=cache.get(d.toLowerCase());
  if(!ex){try{ex=((await bridgeRequest('/emus/port-exes',{root:d})).exes||[]).filter(e=>String(e.dir).toLowerCase()===d.toLowerCase())}catch{ex=[]}cache.set(d.toLowerCase(),ex)}
  g.portLinkChecked=true;changed++;
  const best=ex.sort((a,b)=>b.size-a.size)[0];if(best)g.standaloneExe=best.path}
 if(changed){localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));rebuildGames()}
}catch(e){console.warn('Ligar ports:',e)}},2500);
const CONSOLE_EXTS={ps1:['cue','bin','chd','pbp','m3u','iso','img','ccd','mds','ecm','exe'],ps2:['iso','chd','cso','zso','gz','bin','img','mdf','nrg','elf'],ps3:['iso','pkg','bin','self','elf']};
/* limpa entradas que não são jogos (README, notas…) adicionadas pelos fronts antes deste filtro */
setTimeout(function(){try{const before=customGames.length;customGames=customGames.filter(g=>{if(!/^front_/.test(g.libraryId||'')||g.standaloneExe)return true;const e=(String(g.folderPath||'').match(/\.([a-z0-9]+)$/i)||[])[1]?.toLowerCase()||'';const ok=CONSOLE_EXTS[g.system];return !ok||!e||ok.includes(e)});if(customGames.length!==before){localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));rebuildGames();console.info('Entradas que não eram jogos removidas:',before-customGames.length)}}catch(e){console.warn(e)}},0);
/* Adiciona jogos de um sistema sem sair do front: escolhe a pasta, lê com o mesmo motor do mimic (nomes, CRC, .dat) */
async function importSystemFolder(sys,onStatus,fixedRoot){
 if(consoleImportBusy)throw new Error('Já estou adicionando jogos.');
 consoleImportBusy=true;const say=t=>{try{onStatus&&onStatus(t)}catch{}};
 try{
  /* fixedRoot: pasta já conhecida (ex.: mimic\jogos\PS2), sem abrir o seletor */
  const pick=fixedRoot?{path:fixedRoot}:await bridgeRequest('/pick',{kind:'folder',title:'Escolha a pasta dos jogos de '+(sysById(sys)?.name||sys)});
  const root=pick?.path;if(!root)return{added:0,cancelled:true};
  say('Lendo a pasta…');
  let folders=[];try{const ins=await bridgeRequest('/library/inspect',{path:root});folders=(ins.folders||[]).filter(f=>String(f.guess||'').toLowerCase()===sys).map(f=>({path:f.path,system:sys}))}catch{}
  if(!folders.length)folders=[{path:root,system:sys}];
  await bridgeRequest('/library/import-start',{root,datDir:'',folders,online:true});
  let res=null;
  for(;;){await new Promise(r=>setTimeout(r,600));const s=await bridgeRequest('/library/import-status',{});
   if(s.state==='running'){say((s.phase||'Reconhecendo jogos…')+(s.total>0?' ('+s.done+' de '+s.total+')':''));continue}
   if(s.state==='done'){res=s.result;break}
   if(s.state==='cancelled')throw new Error('Importação cancelada.');
   throw new Error(s.error||'A importação falhou.')}
  const ov=ovLoad(),base='http://127.0.0.1:47831/cover?system=',profile=emulatorProfiles[sys]||{},libraryId='front_'+sys+'_'+simpleHash(String(root).toLowerCase());
  const okExt=CONSOLE_EXTS[sys]||[],extOf=p=>(String(p).match(/\.([a-z0-9]+)$/i)||[])[1]?.toLowerCase()||'';
  const added=(res.games||[]).filter(g=>g.system===sys&&(!okExt.length||okExt.includes(extOf(g.path))||(sys==='ps3'&&!extOf(g.path)))).map(g=>{const path=String(g.path||''),name=path.split(/[\\/]/).pop(),o=ov[ovKey(path)]||{};if(o.title)g.title=o.title;if(o.coverName)g.coverName=o.coverName;if(o.title||o.coverName)g.matched=true;const coverName=g.coverName||g.title;
   return{um:!g.matched,matched:!!g.matched,id:'lib_'+sys+'_'+simpleHash(path.toLowerCase()),system:sys,title:g.title,genre:'Emulador',year:g.matched?'Nome verificado':'Biblioteca local',symbol:'🎮',colors:sysById(sys)?.colors||['#425c86','#17243e'],fileName:name,rawName:name,
    folderPath:path,absolutePath:true,format:g.format,folderScan:true,bridgeLaunch:!!profile.exePath,custom:true,libraryId,emulatorId:profile.emulatorId||'',gameRoot:root,folderRoot:root,coverName,
    /* capa também sem catálogo: arquivos no padrão Redump/No-Intro já têm o nome exato da capa (se não houver, fica o cartão sem capa) */
    coverUrl:coverName?base+encodeURIComponent(sys)+'&name='+encodeURIComponent(coverName):'',coverCacheKey:coverName?'libretro|'+sys+'|'+coverName.toLowerCase():''}});
  /* Ports: um .exe de jogo na mesma pasta do disco (ex.: Twinsanity Evolved ao lado do .iso) vira o executável próprio do jogo.
     Uma pasta que só tem o port (sem disco) também entra na biblioteca como jogo deste console. */
  let ports=0;
  try{
   /* o próprio emulador (e a pasta "emuladores" do mimic) nunca vira "jogo" */
   const low=p=>String(p||'').toLowerCase(),emuDir=low(profile.exePath).replace(/[\\/][^\\/]*$/,'');
   const ex=((await bridgeRequest('/emus/port-exes',{root})).exes||[]).filter(e=>{const d=low(e.dir);return !(emuDir&&(d===emuDir||d.startsWith(emuDir+'\\')))&&!/[\\/]emuladores([\\/]|$)/.test(d)});
   const byDir=new Map();for(const e of ex){const k=String(e.dir).toLowerCase();if(!byDir.has(k)||e.size>byDir.get(k).size)byDir.set(k,e)}
   const dirOf=p=>String(p).replace(/[\\/][^\\/]*$/,'').toLowerCase();
   const used=new Set();
   for(const g of added){const e=byDir.get(dirOf(g.folderPath));if(e){g.standaloneExe=e.path;used.add(String(e.dir).toLowerCase());ports++}}
   for(const [k,e] of byDir){if(used.has(k))continue;
    const title=niceTitle(String(e.name).replace(/[-_.]+/g,' ').replace(/\b(win(dows)?|x64|x86|64|release|portable)\b/gi,'').replace(/\s+/g,' ').trim().replace(/\b\w/g,c=>c.toUpperCase()));
    added.push({id:'port_'+sys+'_'+simpleHash(String(e.path).toLowerCase()),system:sys,title,genre:'Versão PC',year:'Port',symbol:'🧩',colors:sysById(sys)?.colors||['#425c86','#17243e'],fileName:String(e.path).split(/[\\/]/).pop(),rawName:title,
     folderPath:e.path,absolutePath:true,format:'exe',custom:true,libraryId,standaloneExe:e.path,gameRoot:root,folderRoot:root,coverName:title,coverUrl:'',coverCacheKey:'',um:true,matched:false});ports++}
  }catch(e){console.warn('Ports na pasta:',e)}
  const ids=new Set(added.map(g=>g.id));
  customGames=customGames.filter(g=>!ids.has(g.id)).concat(added);
  try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch{throw new Error('A biblioteca ficou grande demais para salvar.')}
  rebuildGames();
  if(added.length&&window.autoFixLibrary)setTimeout(()=>autoFixLibrary(),300);   /* nomes e capas corrigidos sozinhos */
  /* resultado claro para quem não sabe se deu certo: nomes dos jogos que entraram */
  if(added.length){const names=added.slice(0,3).map(g=>g.title).join(', ')+(added.length>3?' e mais '+(added.length-3):'');
   try{toast('✓ '+(added.length===1?'Jogo adicionado':added.length+' jogos adicionados')+': '+names)}catch{}}
  return{added:added.length,matched:added.filter(g=>g.matched).length,ports,names:added.map(g=>g.title)}
 }finally{consoleImportBusy=false}
}
/* Configura o emulador de um console a partir do .exe (mesmo formato de perfil que a tela de Emuladores grava) */
async function setupConsoleEmulator(sys,exe){
 const emulatorId=libGuessEmulator(exe),sname=sysById(sys)?.name||sys;
 if(!emulatorId)throw new Error('Não reconheci esse programa como um emulador. Escolha o executável do emulador (ex.: pcsx2-qt.exe, duckstation-qt.exe, retroarch.exe).');
 if(!libEmuSystems(emulatorId).includes(sys))throw new Error((emulators.find(e=>e.id===emulatorId)?.name||emulatorId)+' não roda jogos de '+sname+'. Escolha outro emulador.');
 const list=gamesBySystem.get(sys)||[],first=list.find(g=>g.folderPath);
 /* pasta dos jogos: nunca a pasta do emulador (o leigo acaba guardando os jogos lá dentro); sem jogos ainda = mimic\jogos\<CONSOLE> */
 const inEmu=p=>{const d=String(p||'').toLowerCase(),e=exe.replace(/[\\/][^\\/]*$/,'').toLowerCase();return !d||d===e||d.startsWith(e+'\\')||/[\\/]emuladores([\\/]|$)/.test(d)};
 let root=(first&&(first.gameRoot||first.folderRoot||String(first.folderPath).replace(/[\\/][^\\/]*$/,'')))||emulatorProfiles[sys]?.gameRoot||'';
 if(inEmu(root)&&!(first&&first.folderPath)){try{root=(await bridgeRequest('/emus/games-folder',{system:sys})).path}catch{root=root||exe.replace(/[\\/][^\\/]*$/,'')}}
 let args=defaultLaunchArgs(emulatorId,sys);
 if(emulatorId==='retroarch'){let cores=[];try{cores=(await bridgeRequest('/library/cores',{exe})).cores||[]}catch{}
  if(!(LIB_CORES[sys]||[]).some(c=>cores.includes(c)))throw new Error('O RetroArch não tem um núcleo de '+sname+' instalado ('+(LIB_CORES[sys]||[]).join(', ')+'). Baixe pelo Atualizador online do RetroArch.');
  args=libArgsFor('retroarch',sys,cores)}
 const extensions=CONSOLE_EXTS[sys]||ROM_FORMATS[emulatorId]?.[sys]||emulatorProfiles[sys]?.extensions||['zip'];
 await bridgeRequest('/configure',{system:sys,exe,root,args,extensions});
 emulatorProfiles[sys]={...(emulatorProfiles[sys]||{}),emulatorId,url:'',exePath:exe,gameRoot:root,launchArgs:args};
 for(const g of customGames)if(g.system===sys&&g.folderPath){g.bridgeLaunch=true;g.emulatorId=emulatorId}
 try{localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles));localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch{}
 rebuildGames();
 return emulators.find(e=>e.id===emulatorId)?.name||emulatorId}
async function ensureConsoleEmulator(sys,forcePick){
 const F=CONSOLE_FRONT[sys],name=({duckstation:'DuckStation',pcsx2:'PCSX2',rpcs3:'RPCS3'})[F.emu];
 try{
  if(!forcePick){const r=await bridgeRequest('/emus/find',{system:sys});if(r.found?.length){const n=await setupConsoleEmulator(sys,r.found[0]);return{ok:true,configured:n,message:n+' encontrado no PC e configurado.'}}}
  const p=await bridgeRequest('/pick',{kind:'app',title:'Escolha o executável do '+name});
  if(!p?.path)return{ok:false,message:forcePick?'Nenhum emulador escolhido.':'Não encontrei o '+name+' no PC. Instale o '+name+' ou escolha o executável dele pelo item Emulador.'};
  const n=await setupConsoleEmulator(sys,p.path);return{ok:true,configured:n,message:n+' configurado.'}
 }catch(e){return{ok:false,message:e.message}}}
/* Usado por "Opções do jogo" e pelos fronts: qual emulador abre o sistema e onde está o .exe */
window.HubEmu={
 info(sys){const p=emulatorProfiles[sys]||{};return{name:p.exePath?(emulators.find(e=>e.id===p.emulatorId)?.name||'Emulador'):'',path:p.exePath||'',canFind:!!CONSOLE_FRONT[sys]}},
 /* Escolhe o .exe. Se for um emulador do console, vale para o sistema todo. Se não for (ex.: uma versão para PC/port
    do jogo, como o Twinsanity Evolved), vira o executável próprio deste jogo, que passa a abrir direto por ele. */
 async choose(sys,gameId){const p=await bridgeRequest('/pick',{kind:'app',title:gameId?'Escolha o emulador ou o executável do port deste jogo':'Executável do emulador de '+(sysById(sys)?.name||sys)});if(!p?.path)return{ok:false,message:'Nenhum programa escolhido.'};
  const emu=libGuessEmulator(p.path);
  if(gameId&&(!emu||!libEmuSystems(emu).includes(sys)))return this.setGameExe(gameId,p.path);
  try{const n=await setupConsoleEmulator(sys,p.path);return{ok:true,message:n+' configurado para '+(sysById(sys)?.name||sys)+'.'}}catch(e){return{ok:false,message:e.message}}},
 async chooseGameExe(gameId){const p=await bridgeRequest('/pick',{kind:'app',title:'Executável próprio do jogo (versão PC / port)'});if(!p?.path)return{ok:false,message:'Nenhum programa escolhido.'};return this.setGameExe(gameId,p.path)},
 setGameExe(gameId,path){const g=customGames.find(x=>x.id===gameId);if(!g)return{ok:false,message:'Este jogo não pode receber um executável próprio.'};
  if(path)g.standaloneExe=path;else delete g.standaloneExe;
  try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch{}rebuildGames();
  const name=String(path||'').split(/[\\/]/).pop();
  return{ok:true,message:path?g.title+' agora abre direto por '+name+'.':'Executável próprio removido. '+g.title+' volta a abrir pelo emulador.'}},
 gameExe(gameId){return gameById.get(gameId)?.standaloneExe||''},
 find(sys){return ensureConsoleEmulator(sys,false)},
 /* emulador instalado pelo mimic: configura o sistema direto pelo caminho do .exe */
 async setupPath(sys,exe){try{const n=await setupConsoleEmulator(sys,exe);return{ok:true,message:n+' configurado.'}}catch(e){return{ok:false,message:e.message}}}
};
function consoleApi(sys){
 /* tema mostrando outro console (SNES, N64…): fechar/estado vêm do front que está aberto (10-temas.js) */
 const F=CONSOLE_FRONT[sys]||window.MimicThemes?.frontOf?.()||{close(){},mode(){return false},emu:''};
 const mc=(route,extra)=>bridgeRequest('/memcards/'+route,Object.assign({system:sys},extra||{}));
 return{
  system:sys,
  list(){const st=window.HubExtras?.stats?.()||{};
   return (gamesBySystem.get(sys)||[]).map(g=>{const s=st[g.id]||{},f=String(g.folderPath||g.fileName||'');
    const full=niceTitle(g.title),clean=full.replace(/\s*[\(\[][^)\]]*[\)\]]/g,'').trim()||full;
    return{id:g.id,title:clean,fullTitle:full,file:f.split(/[\\/]/).pop(),format:(f.match(/\.([a-z0-9]+)$/i)||[])[1]||'',fav:!!window.HubExtras?.isFav?.(g.id),seconds:s.seconds||0,last:Date.parse(s.lastPlayed||'')||0,
     discs:/\.m3u$/i.test(f)?2:1,matched:g.matched!==false&&!g.um,hasCover:true,ownExe:g.standaloneExe?String(g.standaloneExe).split(/[\\/]/).pop():''}})},
  async cover(id){let g=gameById.get(id);if(!g)return'';
   /* jogo sem nome reconhecido: pede a capa pelo nome do arquivo (o serviço procura o nome mais parecido no libretro e no SteamGridDB) */
   if(!(g.coverSerial||g.coverUrl)){const raw=g.format==='exe'||/\.exe$/i.test(g.folderPath||'')?String(g.title):String(g.fileName||g.folderPath||g.title).split(/[\\/]/).pop().replace(/\.[a-z0-9]{2,4}$/i,'');g={...g,coverUrl:'http://127.0.0.1:47831/cover?system='+encodeURIComponent(sys)+'&name='+encodeURIComponent(raw),coverCacheKey:'libretro|'+sys+'|'+raw.toLowerCase()}}
   const k=gameCoverCacheKey(g);if(coverObjectUrls.has(k))return coverObjectUrls.get(k);
   const t=document.createElement('div');t.innerHTML='<img class="cover-art">';try{await loadCoverArt(g,t)}catch{}return coverObjectUrls.get(k)||''},
  toggleFav(id){window.HubExtras?.toggleFav?.(id);return !!window.HubExtras?.isFav?.(id)},
  emulatorPath(){return emulatorProfiles[sys]?.exePath||''},
  emulatorName(){const p=emulatorProfiles[sys];return p?.exePath?(emulators.find(e=>e.id===p.emulatorId)?.name||'Emulador configurado'):''},
  /* Inicia como o mimic faz. Se o mimic precisar perguntar algo (núcleo, emulador), sai do front para a pergunta aparecer. */
  /* Inicia o jogo. Sem emulador configurado: procura no PC (ou pede o .exe), configura e já abre. Sempre devolve uma Promise. */
  async launch(id){const g=gameById.get(id);if(!g)return{ok:false,message:'Jogo não encontrado na biblioteca.'};
   /* sem emulador e sem port: procura o emulador no PC; se não achar, pergunta o .exe — emulador OU o port deste jogo */
   if(!emulatorProfiles[sys]?.exePath&&!g.standaloneExe&&!g.shortcutPath){
    let e={ok:false};try{const r=await bridgeRequest('/emus/find',{system:sys});if(r.found?.length){const n=await setupConsoleEmulator(sys,r.found[0]);e={ok:true,message:n+' encontrado no PC e configurado.'}}}catch{}
    if(!e.ok)e=await HubEmu.choose(sys,id);
    if(!e.ok)return{ok:false,message:e.message==='Nenhum programa escolhido.'?'Escolha o emulador ou o executável do port deste jogo para jogar.':e.message}}
   const fresh=gameById.get(id)||g;
   const opts=availableLaunchOptions(fresh).filter(o=>o.kind!=='frontend'&&o.kind!=='url');
   const opt=opts.find(o=>o.kind==='app')||opts.find(o=>o.kind==='emulator')||opts[0];   /* executável próprio (versão PC) vem antes do emulador */
   if(!opt)return{ok:false,message:'Não encontrei como abrir este jogo. Confira o arquivo em Opções do jogo no mimic.'};
   if(opt.kind==='emulator'){try{await bridgeRequest(launchRoute(fresh),{system:sys,path:fresh.folderPath,gameId:fresh.id,title:fresh.title})}catch(err){return{ok:false,message:'Não foi possível iniciar: '+err.message}}}
   else runLaunchOption(fresh,opt);
   setTimeout(()=>{if($('.modal-backdrop.open')&&F.mode())F.close()},350);
   return{ok:true,emulator:opt.kind==='app'?String(opt.path).split(/[\\/]/).pop():this.emulatorName()}},
  addGames(onStatus){return importSystemFolder(sys,onStatus)},
  /* Botão Emulador dos fronts: escolhe/troca o emulador sem sair do front */
  configure(){return ensureConsoleEmulator(sys,!!emulatorProfiles[sys]?.exePath)},   /* sem emulador: procura no PC e depois pede o .exe; com emulador: troca o .exe */
  close(){F.close()},
  memcards:{
   list:()=>mc('list'),backups:()=>mc('backups'),backup:card=>mc('backup',{card}),remove:(card,save)=>mc('delete',{card,save}),
   copy:(card,save,target)=>mc('copy',{card,save,target}),create:name=>mc('new',{name}),restore:file=>mc('restore',{file}),open:card=>mc('open',{card:card||''}),
   async chooseDir(){const p=await bridgeRequest('/pick',{kind:'folder',title:'Pasta dos memory cards'});return p?.path?mc('set-dir',{dir:p.path}):null}
  }
 }}
window.ConsoleHub={for:consoleApi};
window.PS1Hub=consoleApi('ps1');

// PS3 Nostalgia OS — native single-file frontend, intro preserved.
// Frontend PS3 (Nostalgia OS): assets/ps3-front.html, carregado apenas quando abre.
// PS3 Portal: uma linha do tempo central. Os durações nunca são reduzidas a 1ms.
const PS3_TIMING=Object.freeze({expand:1900, blackout:500, reveal:1500, exitDark:700, contract:1350});
let ps3Busy=false,ps3Mode='hub',ps3OriginRect=null,ps3OriginCard=null;
let ps3LoadPromise=null,ps3MenuResolve=null,ps3MenuPromise=null;
const ps3ById=id=>document.getElementById(id);
const ps3Wait=ms=>new Promise(resolve=>setTimeout(resolve,ms));
const ps3Paint=()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
function ps3RectFrom(el){
 const r=el?.isConnected?el.getBoundingClientRect():ps3OriginRect;
 return r ? {left:r.left,top:r.top,width:r.width,height:r.height} : {left:innerWidth*.42,top:innerHeight*.4,width:210,height:165};
}
function ps3At(rect){
 const card=ps3ById('ps3PortalCard');
 card.style.left=rect.left+'px';card.style.top=rect.top+'px';
 card.style.width=rect.width+'px';card.style.height=rect.height+'px';
}
const ps3Ease=t=>t<.5?4*t*t*t:1-Math.pow(-2*t+2,3)/2;
function ps3Timeline(duration,step){
 // requestAnimationFrame controla a geometria a partir de um relógio real.
 // Se a aba perder foco, a próxima atualização retoma a posição correta.
 return new Promise(resolve=>{
  let start=null;
  function frame(time){
   if(start===null)start=time;
   const progress=Math.max(0,Math.min(1,(time-start)/duration));
   step(progress,ps3Ease(progress));
   if(progress<1)requestAnimationFrame(frame);else resolve();
  }
  requestAnimationFrame(frame);
 });
}
function ps3Lerp(a,b,t){return a+(b-a)*t}
function ps3LerpRect(a,b,t){return{
 left:ps3Lerp(a.left,b.left,t),top:ps3Lerp(a.top,b.top,t),
 width:ps3Lerp(a.width,b.width,t),height:ps3Lerp(a.height,b.height,t)
}}
function ps3FullRect(){return{left:0,top:0,width:innerWidth,height:innerHeight}}
function ps3ShowPortal(){
 const p=ps3ById('ps3Portal'),card=ps3ById('ps3PortalCard');
 p.classList.add('active');p.setAttribute('aria-hidden','false');
 card.style.display='block';
 ps3ById('ps3Curtain').style.opacity='0';
 ps3ById('ps3PortalStatus').classList.remove('visible');
 card.querySelector('.portal-dark').style.opacity='0';
 card.querySelector('.portal-card-content').style.opacity='1';
 card.querySelector('.portal-edge').style.opacity='0';
 card.style.borderRadius='6px';
 card.style.borderColor='#799edc55';
}
function ps3HidePortal(){
 const p=ps3ById('ps3Portal');p.classList.remove('active');p.setAttribute('aria-hidden','true');
 ps3ById('ps3PortalStatus').classList.remove('visible');
 ps3ById('ps3PortalCard').style.display='none';
 ps3ById('ps3Curtain').style.opacity='0';
}
function ps3Post(type){try{ps3ById('ps3Frame').contentWindow.postMessage({type},'*')}catch(e){}}
// PS3 lifecycle: wait for the embedded application, not the iframe's preliminary load event.
let ps3ReadyResolve=null;
function ps3EnsureFrame(){
 if(ps3LoadPromise)return ps3LoadPromise;
 ps3LoadPromise=new Promise(resolve=>{
  ps3ReadyResolve=resolve;
  try{
   fetch('assets/ps3-front.html').then(r=>{if(!r.ok)throw new Error('HTTP '+r.status);return r.text()}).then(html=>{ps3ById('ps3Frame').srcdoc=html}).catch(err=>{console.error('Falha ao carregar Nostalgia OS:',err);if(ps3ReadyResolve===resolve){ps3ReadyResolve=null;resolve(false)}});


  }catch(err){console.error('Falha ao carregar Nostalgia OS:',err);resolve(false)}
  // Never allow a loading failure to become an endless opaque black screen.
  setTimeout(()=>{if(ps3ReadyResolve===resolve){ps3ReadyResolve=null;resolve(false)}},10000);
 });
 return ps3LoadPromise;
}
window.addEventListener('message',e=>{
 if(e.source!==ps3ById('ps3Frame').contentWindow)return;
 if(e.data?.type==='ARCADE_HUB_PS3_READY'){
  if(ps3ReadyResolve){const done=ps3ReadyResolve;ps3ReadyResolve=null;done(true)}
 }
 if(e.data?.type==='ARCADE_HUB_CLOSE_PS3')closePS3();
});
async function openPS3(originCard){
 if(ps3Busy||ps3Mode==='ps3'||ps2Busy||ps2Mode==='ps2')return;
 ps3Busy=true;
 const hub=document.querySelector('.app'),shell=ps3ById('ps3Shell'),p=ps3ById('ps3Portal');
 const card=ps3ById('ps3PortalCard'),curtain=ps3ById('ps3Curtain');
 ps3OriginCard=originCard?.isConnected?originCard:ps3OriginCard;
 ps3OriginRect=ps3RectFrom(ps3OriginCard);
 const from={...ps3OriginRect},to=ps3FullRect();
 ps3ShowPortal();ps3At(from);document.body.classList.add('ps3-portal-lock');
 if(ps3OriginCard)ps3OriginCard.style.visibility='hidden';
 const loading=ps3EnsureFrame();
 await ps3Paint();
 await ps3Timeline(PS3_TIMING.expand,(p,e)=>{
  ps3At(ps3LerpRect(from,to,e));
  card.style.borderRadius=ps3Lerp(6,0,e)+'px';
  card.querySelector('.portal-card-content').style.opacity=String(1-Math.min(1,p*1.9));
  card.querySelector('.portal-edge').style.opacity=String(Math.sin(Math.PI*p)*.9);
  card.querySelector('.portal-dark').style.opacity=String(Math.pow(p,1.9));
 });
 curtain.style.opacity='1';
 card.style.display='none';
 ps3ById('ps3PortalStatus').textContent='Ligando o Nostalgia OS';
 ps3ById('ps3PortalStatus').classList.add('visible');
 await ps3Paint();
 const loadOk=await loading;
 if(!loadOk){
  ps3ById('ps3PortalStatus').textContent='Falha ao carregar PS3';
  await ps3Wait(1400);
  ps3HidePortal();
  if(ps3OriginCard)ps3OriginCard.style.visibility='';
  document.body.classList.remove('ps3-portal-lock');
  ps3LoadPromise=null;
  ps3ById('ps3Frame').removeAttribute('srcdoc');
  ps3Busy=false;
  return;
 }
 await ps3Wait(PS3_TIMING.blackout);
 ps3ById('ps3PortalStatus').classList.remove('visible');
 hub.classList.add('ps3-away');shell.classList.add('open');shell.setAttribute('aria-hidden','false');
 ps3Mode='ps3';
 await ps3Paint();
 ps3Post('ARCADE_HUB_START_PS3');
 await ps3Timeline(PS3_TIMING.reveal,(progress,e)=>{
   curtain.style.opacity=String(1-e);
 });
 ps3HidePortal();ps3Busy=false;
 try{ps3ById('ps3Frame').contentWindow.focus()}catch(e){}
}
async function closePS3(){
 if(ps3Busy||ps3Mode!=='ps3')return;
 ps3Busy=true;
 const shell=ps3ById('ps3Shell'),hub=document.querySelector('.app'),curtain=ps3ById('ps3Curtain'),card=ps3ById('ps3PortalCard');
 ps3ShowPortal();card.style.display='none';
 await ps3Paint();
 await ps3Timeline(PS3_TIMING.exitDark,(p,e)=>{curtain.style.opacity=String(e)});
 curtain.style.opacity='1';
 ps3Post('ARCADE_HUB_SUSPEND_PS3');
 shell.classList.remove('open');shell.setAttribute('aria-hidden','true');hub.classList.remove('ps3-away');
 ps3ById('ps3Frame').removeAttribute('srcdoc');
 ps3LoadPromise=null;
 await ps3Paint();
 const from=ps3FullRect(),to=ps3RectFrom(ps3OriginCard);
 ps3At(from);card.style.display='block';card.style.borderRadius='0px';
 card.querySelector('.portal-dark').style.opacity='1';card.querySelector('.portal-card-content').style.opacity='0';
 curtain.style.opacity='0';
 await ps3Timeline(PS3_TIMING.contract,(p,e)=>{
   ps3At(ps3LerpRect(from,to,e));card.style.borderRadius=ps3Lerp(0,6,e)+'px';
   card.querySelector('.portal-dark').style.opacity=String(1-Math.pow(p,1.5));
   card.querySelector('.portal-card-content').style.opacity=String(Math.max(0,(p-.55)/.45));
 });
 if(ps3OriginCard?.isConnected)ps3OriginCard.style.visibility='';
 ps3HidePortal();document.body.classList.remove('ps3-portal-lock');
 ps3Mode='hub';ps3Busy=false;
}
window.addEventListener('keydown',e=>{
 if(e.key==='Escape'&&ps3Mode==='ps3'&&document.activeElement!==ps3ById('ps3Frame')){e.preventDefault();closePS3()}
});



const pads=()=>{try{return[...(navigator.getGamepads?.()||[])]}catch(e){return[]}};
const systemFrontends={ps2:{label:'Menu próprio do PS2'},ps3:{label:'Menu próprio do PS3 (XMB)'}};
const GROUPS=['PlayStation','Xbox','Nintendo','Sega','Arcade e Neo Geo','Clássicos e outros','Computadores'];
/* Sistemas na mesma ordem da aba Sistemas (fabricante → geração), usada também na Biblioteca e no Início */
function systemsInOrder(){const idx=new Map(systems.map((s,i)=>[s,i]));return systems.slice().sort((a,b)=>GROUPS.indexOf(groupOf(a))-GROUPS.indexOf(groupOf(b))||idx.get(a)-idx.get(b))}
const groupOf=s=>s.brand==='Sony'?GROUPS[0]:s.brand==='Microsoft'?GROUPS[1]:s.brand==='Nintendo'?GROUPS[2]:s.brand==='Sega'?GROUPS[3]:(s.category==='Arcade'||s.brand==='SNK')?GROUPS[4]:s.category==='Computadores'?GROUPS[6]:GROUPS[5];
let tab='home',inputMode='kb',padKind='xbox',lastEl=null,query='',modeSig='';
const $$=s=>[...document.querySelectorAll(s)],DIRS=['up','down','left','right'],KEYS=[...'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'];
const mk=(t,c,h)=>{const e=document.createElement(t);if(c)e.className=c;if(h!=null)e.innerHTML=h;return e};
const sysById=id=>systemByIdMap.get(id),gameCount=id=>gameCountsBySystem.get(id)||0;
const pulse=(e,c)=>{e.classList.remove(c);void e.offsetWidth;e.classList.add(c)};
const colorize=(e,c)=>{e.style.setProperty('--c1',c[0]);e.style.setProperty('--c2',c[1])};
const locked=()=>ps2Busy||ps3Busy||ps1Busy||ps2Mode!=='hub'||ps3Mode!=='hub'||ps1Mode!=='hub';
function escapeHtml(str){return String(str).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))}
const GL={xbox:{a:'A',b:'B',x:'X',y:'Y',lb:'LB',rb:'RB',lt:'LT',rt:'RT',st:'☰'},ps:{a:'✕',b:'○',x:'□',y:'△',lb:'L1',rb:'R1',lt:'L2',rt:'R2',st:'OPTIONS'}},KB={a:'Enter',b:'Esc',x:'X',y:'/',lb:'Q',rb:'E',lt:'PgUp',rt:'PgDn',st:'F1'};
const glyph=k=>`<i class="gl g-${k}">${inputMode==='pad'?GL[padKind][k]:KB[k]}</i>`;
function renderHints(){$('#hints').innerHTML=[['a','Abrir'],['b','Voltar'],['x','Opções do jogo'],['y','Buscar']].map(([k,l])=>`<span>${glyph(k)}${l}</span>`).join('')+`<span>${glyph('lb')}${glyph('rb')}Trocar de aba</span><span>${glyph('lt')}${glyph('rt')}Pular para a letra</span><span>${glyph('st')}Menu rápido</span>`}
/* Pular por letra na fileira (LT/RT ou PgUp/PgDn), como no ES-DE/Steam: vai ao 1º jogo da letra seguinte/anterior */
const letterOf=t=>{const c=String(t||'').normalize('NFD').replace(/[̀-ͯ]/g,'').replace(/^(the|a)\s+/i,'').trim().charAt(0).toUpperCase();return /[A-Z]/.test(c)?c:'#'};
function tileTitle(el){if(!el)return '';if(el.dataset.kind==='game')return gameById.get(el.dataset.id)?.title||'';return (el.getAttribute('aria-label')||el.textContent||'').split(' — ')[0]}
function showLetter(L){let b=$('#letterPop');if(!b){b=mk('div','letter-pop','');b.id='letterPop';document.body.append(b)}b.textContent=L;b.classList.add('on');clearTimeout(showLetter.t);showLetter.t=setTimeout(()=>b.classList.remove('on'),650)}
function letterTarget(titles,i,dir){
 const L=letterOf(titles[i]);let j=i;
 while(j+dir>=0&&j+dir<titles.length&&letterOf(titles[j+dir])===L)j+=dir;
 j+=dir;if(j<0||j>=titles.length)return -1;
 if(dir<0){const L2=letterOf(titles[j]);while(j-1>=0&&letterOf(titles[j-1])===L2)j--}
 return j}
function jumpLetter(dir){
 const cur=document.activeElement,row=cur?.closest?.('#shelves .row');if(!row)return;
 const st=row.__virtual;
 if(st){const i=Number(cur.dataset.virtualIndex);if(!Number.isFinite(i))return;const titles=st.list.slice(0,st.loadedCount).map(g=>g.title);const j=letterTarget(titles,i,dir);if(j<0)return;
  row.scrollLeft=Math.max(0,st.padL+j*st.step-row.clientWidth/2);renderVirtualGameWindow(row,true);
  requestAnimationFrame(()=>{const t=row.querySelector(`[data-virtual-index="${j}"]`);if(t){t.focus({preventScroll:true});alignShelf(t,'smooth')}showLetter(letterOf(titles[j]))});return}
 const tiles=[...row.querySelectorAll('[data-nav]')].filter(t=>t.dataset.kind==='game'||t.dataset.kind==='port'||t.dataset.kind==='retro'),i=tiles.indexOf(cur);if(i<0)return;
 const j=letterTarget(tiles.map(tileTitle),i,dir);if(j<0)return;
 tiles[j].focus({preventScroll:true});alignShelf(tiles[j],'smooth');showLetter(letterOf(tileTitle(tiles[j])))}
function setMode(m){const sig=m+(m==='pad'?padKind:'');if(sig===modeSig)return;modeSig=sig;inputMode=m;$('#app').classList.toggle('pad',m==='pad');renderHints();const g=$('.cta .gl');if(g)g.outerHTML=glyph('a')}
function padLed(){const c=pads().some(g=>g&&g.connected);$('#padState').innerHTML=`<i class="led${c?' on':''}"></i>${c?'Controle':'Teclado'}`}

function sysTile(s){
 const b=mk('button','tile sys',`<img src="${logoDataUri(s.logo)}" alt="" onerror="this.hidden=true"><span class="tn">${s.name}</span>${systemFrontends[s.id]?'<i class="live" title="Tem menu próprio deste console" aria-label="Tem menu próprio deste console"></i>':''}`);
 b.type='button';b.dataset.nav=1;b.dataset.kind='system';b.dataset.id=b.dataset.systemId=s.id;colorize(b,s.colors);b.setAttribute('aria-label',`${s.name} — ${s.desc}`);
 b.onclick=()=>openSystem(s,b);return b}
const coverObserver=window.IntersectionObserver?new IntersectionObserver(entries=>{for(const e of entries){if(!e.isIntersecting)continue;const t=e.target;coverObserver.unobserve(t);if(t.__coverGame){loadCoverArt(t.__coverGame,t);t.__coverGame=null}}},{rootMargin:'600px 900px'}):null;
function gameTile(g){
 /* no card, sem região/versão entre parênteses ("1941 - Counter Attack (900227 World)" → "1941 - Counter Attack"); o painel mostra o nome completo */
 const s=sysById(g.system),full=niceTitle(g.title),name=full.replace(/\s*[\(\[][^)\]]*[\)\]]/g,'').trim()||full,b=mk('button','tile game',`<img class="cover-art" alt="" decoding="async" hidden><span class="gt">${s?.short||'LOCAL'}</span><span class="gs">${g.symbol||'🎮'}</span><span class="gn">${escapeHtml(name)}</span>`);
 b.type='button';b.dataset.nav=1;b.dataset.kind='game';b.dataset.id=g.id;b.dataset.sys=g.system||'';b.style.setProperty('--ar',g.portId?.7:coverAR(g.system));   /* port: arte vertical (SteamGridDB/catálogo), não a caixa do console */colorize(b,g.colors||['#334b75','#141e35']);b.setAttribute('aria-label',`${full} — ${s?.name||'Local'}`);
 /* capa só quando o card chega perto da tela (grade com 1.800+ jogos: antes buscava todas de uma vez) */
 if(g.coverSerial||g.coverUrl){b.querySelector('.cover-art').hidden=false;if(coverObserver){b.__coverGame=g;coverObserver.observe(b)}else loadCoverArt(g,b)}
 if(pinnedKind==='game'&&pinnedPortId===g.id)b.classList.add('sel');
 b.onclick=()=>{
  if(b.closest('#search'))closeSearch();
  if(g.portId)HubExtras.openPort(g.portId);
  else HubRetro.openLibrary(g,b.querySelector('.cover-art')?.currentSrc);
 };return b}
function addTile(){
 const b=mk('button','tile game add','<span class="gs">＋</span><span class="gn">Adicionar jogos</span>');
 b.type='button';b.dataset.nav=1;b.dataset.kind='add';b.dataset.id='add';colorize(b,['#34343c','#19191e']);b.onclick=openPicker;return b}
function emuTile(e){
 const b=mk('button','tile emu',`${e.logo?`<img src="${logoDataUri(e.logo)}" alt="">`:`<span class="em">${e.mark}</span>`}<span class="tn">${e.name}</span>`);
 b.type='button';b.dataset.nav=1;b.dataset.kind='emu';b.dataset.id=e.id;colorize(b,['#3a4a73','#171b2c']);b.setAttribute('aria-label',`${e.name} — ${e.tag}`);
 b.onclick=()=>openEmulatorConfig(e.id);return b}
/* Alinha a fileira do card focado logo abaixo do painel (a fileira de cima não "espia" mais por baixo do botão) */
function alignShelf(el,behavior){
 if(el?.closest?.('.lib-grid')){el.scrollIntoView({block:'center',inline:'nearest',behavior:behavior==='instant'?'auto':(behavior||'smooth')});return}   /* grade: só centraliza o card */
 const box=document.getElementById('shelves'),sec=el&&el.closest&&el.closest('.shelf');
 if(!box||!sec||!box.contains(el)){el&&el.scrollIntoView({block:'nearest',inline:'center',behavior:behavior||'smooth'});return}
 const bb=box.getBoundingClientRect(),sb=sec.getBoundingClientRect(),row=el.closest('.row');
 box.scrollTo({top:Math.max(0,box.scrollTop+(sb.top-bb.top)-innerHeight*.012),behavior:behavior||'smooth'});
 if(row){const rb=row.getBoundingClientRect(),eb=el.getBoundingClientRect();row.scrollTo({left:Math.max(0,row.scrollLeft+(eb.left-rb.left)-(row.clientWidth-eb.width)/2),behavior:behavior||'smooth'})}}
/* Rolagem com o mouse: se a fileira focada saiu da tela, o foco vai para a fileira visível (o painel acompanha) */
(function(){let t=null;
 document.addEventListener('scroll',e=>{const box=e.target;if(!box||box.id!=='shelves')return;
  clearTimeout(t);t=setTimeout(()=>{
   const a=document.activeElement;if(!a||!box.contains(a))return;
   const bb=box.getBoundingClientRect(),cur=a.closest('.shelf');if(!cur)return;
   const cr=cur.getBoundingClientRect();if(cr.bottom>bb.top+6&&cr.top<bb.bottom-6)return;   /* ainda visível: não mexe */
   const top=[...box.querySelectorAll('.shelf')].find(x=>x.getBoundingClientRect().top>=bb.top-bb.height*.1);if(!top||top===cur)return;
   const from=[...cur.querySelectorAll('[data-nav]')].indexOf(a),cards=[...top.querySelectorAll('[data-nav]')];
   if(cards.length)cards[Math.max(0,Math.min(from,cards.length-1))].focus({preventScroll:true})},160)},true)})();
function shelf(label,meta,tiles){const sec=mk('section','shelf',`<h2>${label}<small>${meta}</small></h2>`),r=mk('div','row');tiles.forEach(t=>r.append(t));sec.append(r);return sec}

const GAME_SHELF_INITIAL_CAP=180,GAME_SHELF_BATCH=48,GAME_SHELF_SINGLE_INITIAL=64;
function moreGamesTile(systemId,offset,batchSize,row,allGames){
 const list=allGames||gamesBySystem.get(systemId)||[],s=sysById(systemId);
 const b=mk('button','tile game add more',`<span class="gt">${Math.max(0,list.length-offset)} restantes</span><span class="gs">＋</span><span class="gn">Carregar mais</span>`);
 b.type='button';b.dataset.nav=1;b.dataset.kind='more';b.dataset.id='more_'+systemId;b.dataset.systemId=systemId;b.dataset.offset=String(offset);
 colorize(b,s?.colors||['#34343c','#19191e']);b.setAttribute('aria-label',`Carregar mais jogos de ${s?.name||systemId}`);
 b.onclick=()=>appendMoreGames(systemId,row,Number(b.dataset.offset)||0,batchSize,b,list);
 return b;
}
function appendMoreGames(systemId,row,offset,batchSize,moreButton,allGames){
 const list=allGames||gamesBySystem.get(systemId)||[],end=Math.min(list.length,offset+batchSize);
 if(end<=offset)return;
 const fragment=document.createDocumentFragment();
 for(let i=offset;i<end;i++)fragment.appendChild(gameTile(list[i]));
 row.insertBefore(fragment,moreButton?.isConnected?moreButton:null);
 if(moreButton?.isConnected){
  moreButton.dataset.offset=String(end);
  const remaining=list.length-end;
  if(remaining<=0)moreButton.remove();
  else{const count=moreButton.querySelector('.gt'),label=moreButton.querySelector('.gn');if(count)count.textContent=remaining+' restantes';if(label)label.textContent='Carregar mais'}
 }
}
/* ===== Formato das capas por console =====
   Todos os cards têm a mesma altura; a largura segue o formato da caixa do console (--ar = largura/altura).
   Ordem: escolha do jogador (Configurações) → formato aprendido medindo as capas carregadas → padrão do console. */
const COVER_AR_DEFAULT={snes:1.38,n64:1.38,nes:.72,genesis:.7,megadrive:.7,mastersystem:.7,sg1000:.72,gamegear:.72,sega32x:.7,segacd:1,saturn:.9,dreamcast:1,
 atari2600:.72,atari5200:.72,atari7800:.72,jaguar:.72,lynx:.72,arcade:.72,mame:.72,neogeo:.7,neogeocd:1,neogeopocket:.86,neogeopocketcolor:.86,
 ps1:1,ps2:.7,ps3:.86,ps4:.86,ps5:.86,psp:.58,vita:.86,xbox:.7,x360:.7,xone:.7,gamecube:.7,wii:.7,wiiu:.7,switch:.62,
 gameboy:1,gbc:1,gba:1,nds:.9,'3ds':.86,virtualboy:.72,pcengine:1,pcenginecd:1,turbografx16:.72,pcfx:.86,'3do':.9,wonderswan:1,wonderswancolor:1,
 colecovision:.72,intellivision:.72,vectrex:.72,odyssey2:.72,c64:.72,amiga:.72,amigacd32:1,msx:.72,msx2:.72,dos:.8};
const COVER_SHAPES=[['auto','Automático'],['0.62','Estreito (Switch) 0,62'],['0.7','Caixa alta (DVD) 0,70'],['0.72','Caixa de cartucho 0,72'],['0.75','Retrato 3:4'],['0.86','Caixa média 0,86'],['1','Quadrado 1:1'],['1.33','Paisagem 4:3'],['1.38','Caixa larga (SNES/N64) 1,38'],['1.78','Panorâmico 16:9']];
const coverShapePrefs=(()=>{try{return JSON.parse(localStorage.getItem('arcade_cover_shapes')||'{}')||{}}catch{return {}}})();
const coverArLearned=(()=>{try{return JSON.parse(localStorage.getItem('arcade_cover_ar_auto')||'{}')||{}}catch{return {}}})();
const coverArSamples={};
function coverAR(systemId){
 const m=coverShapePrefs[systemId];if(m&&m!=='auto'&&Number(m)>0)return Number(m);
 return coverArLearned[systemId]||COVER_AR_DEFAULT[systemId]||.75}
/* Capa que falhou ao carregar: volta ao card com símbolo e nome, nunca o ícone de imagem quebrada */
document.addEventListener('error',e=>{const img=e.target;if(img?.tagName==='IMG'&&img.classList.contains('cover-art')){img.hidden=true;img.removeAttribute('src');const t=img.closest('.tile.game');if(t){t.classList.remove('has-cover');t.style.removeProperty('--cv')}}},true);
/* Grade da biblioteca: cada card guarda a própria capa como fundo desfocado, para preencher a célula 3:4 sem cortar a arte */
document.addEventListener('load',e=>{const img=e.target;if(img?.tagName==='IMG'&&img.classList.contains('cover-art')){const t=img.closest('.tile.game');if(t&&img.src)t.style.setProperty('--cv','url("'+img.src.replace(/"/g,'%22')+'")')}},true);
/* Aprende o formato medindo as capas que carregam (mediana de até 40); muda a fileira na hora se a diferença for grande */
document.addEventListener('load',e=>{
 const img=e.target;if(!img||img.tagName!=='IMG'||!img.classList.contains('cover-art'))return;
 const tile=img.closest('.tile.game[data-kind="game"]');if(!tile||!img.naturalWidth||!img.naturalHeight)return;
 const g=gameById.get(tile.dataset.id);if(!g||g.portId)return;   /* ports não entram na medida do console */const sys=g.system,r=img.naturalWidth/img.naturalHeight;if(r<.4||r>2.2)return;
 const a=coverArSamples[sys]||(coverArSamples[sys]=[]);if(a.length>=40)return;a.push(r);if(a.length<8||a.length%4)return;
 const med=a.slice().sort((x,y)=>x-y)[Math.floor(a.length/2)],val=Math.round(med*100)/100,old=coverArLearned[sys];
 if(old&&Math.abs(old-val)/old<.04)return;
 coverArLearned[sys]=val;try{localStorage.setItem('arcade_cover_ar_auto',JSON.stringify(coverArLearned))}catch{}
 if(!coverShapePrefs[sys]||coverShapePrefs[sys]==='auto')applyCoverAR(sys);
},true);
/* Configurações > Formato das capas: escolha por sistema (fica salva junto com a biblioteca) */
function wireCoverShapes(){
 const ss=$('#shapeSystem'),sv=$('#shapeValue'),info=$('#shapeInfo');if(!ss||!sv)return;
 sv.innerHTML=COVER_SHAPES.map(([v,l])=>`<option value="${v}">${l}</option>`).join('');
 const fill=()=>{const list=systemsInOrder().filter(s=>(gamesBySystem.get(s.id)||[]).length);const cur=ss.value;
  ss.innerHTML=list.map(s=>`<option value="${s.id}">${escapeHtml(s.name)} (${gamesBySystem.get(s.id).length})</option>`).join('');if(cur&&list.some(s=>s.id===cur))ss.value=cur;show()};
 const show=()=>{const id=ss.value;if(!id){info.textContent='Adicione jogos para ajustar o formato.';return}sv.value=coverShapePrefs[id]||'auto';
  const lr=coverArLearned[id],n=(coverArSamples[id]||[]).length;
  info.textContent='Em uso: '+coverAR(id).toFixed(2).replace('.',',')+' (largura ÷ altura)'+(coverShapePrefs[id]&&coverShapePrefs[id]!=='auto'?' · escolhido por você':lr?' · aprendido medindo as capas'+(n?' ('+n+' medidas nesta sessão)':''):' · padrão do console')};
 ss.onchange=show;
 sv.onchange=()=>{const id=ss.value;if(!id)return;if(sv.value==='auto')delete coverShapePrefs[id];else coverShapePrefs[id]=sv.value;
  try{localStorage.setItem('arcade_cover_shapes',JSON.stringify(coverShapePrefs))}catch{}applyCoverAR(id);show()};
 $('#bCfg').addEventListener('click',fill);
}
function applyCoverAR(sys){
 const ar=coverAR(sys);
 document.querySelectorAll(`#shelves .tile.game[data-sys="${CSS.escape(sys)}"]`).forEach(t=>{if(!t.closest('.row')?.__virtual&&!gameById.get(t.dataset.id)?.portId)t.style.setProperty('--ar',ar)});
 document.querySelectorAll('#shelves .row').forEach(r=>{if(r.__virtual?.arSys===sys)relayoutVirtualRow(r,ar)});
}
function appendGameShelf(box,system,allGames,initialLimit,includeAdd){
 /* Sem "Carregar mais" (como nos consoles): a fileira tem todos os jogos; acima de 24, só os cards perto da tela existem de verdade. */
 const initial=allGames.length,row=shelf(system.name,`${allGames.length} ${allGames.length===1?'jogo':'jogos'}`,[]),rowEl=row.querySelector('.row');
 box.append(row);   /* entra na tela ANTES de medir: medir fora da tela dava largura 0 e os cards se sobrepunham */
 if(allGames.length>24)setupVirtualGameRow(rowEl,system,allGames,initial,GAME_SHELF_BATCH,includeAdd);
 else{const fragment=document.createDocumentFragment();allGames.slice(0,initial).forEach(g=>fragment.append(gameTile(g)));rowEl.append(fragment);if(initial<allGames.length)rowEl.appendChild(moreGamesTile(system.id,initial,GAME_SHELF_BATCH,rowEl,allGames));if(includeAdd)rowEl.appendChild(addTile())}
}
function measureVirtualRow(row,state){
 const probe=document.createElement('button');probe.className='tile game';probe.style.cssText='visibility:hidden;position:absolute';probe.style.setProperty('--ar',state.ar);row.appendChild(probe);
 const r=probe.getBoundingClientRect();probe.remove();
 const h=r.height||Math.max(160,Math.min(280,innerWidth*.14));state.tileHeight=h;state.tileWidth=r.width||h*state.ar;state.step=state.tileWidth+state.gap;
 row.style.height=(state.padT+state.tileHeight+state.padB)+'px'}
function relayoutVirtualRow(row,ar){const st=row.__virtual;if(!st)return;st.ar=ar;measureVirtualRow(row,st);st.start=-1;renderVirtualGameWindow(row,true)}
function setupVirtualGameRow(row,system,list,initialCount,batchSize,includeAdd){
 const css=getComputedStyle(row),gap=parseFloat(css.columnGap||css.gap)||16,padL=parseFloat(css.paddingLeft)||0,padR=parseFloat(css.paddingRight)||0,padT=parseFloat(css.paddingTop)||0,padB=parseFloat(css.paddingBottom)||0;
 row.style.display='block';row.style.position='relative';row.style.overflowX='auto';row.style.overflowY='hidden';
 /* fileira de um console só usa o formato dele; fileira misturada (favoritos) usa o formato mais comum */
 const count={};for(const g of list.slice(0,200))count[g.system]=(count[g.system]||0)+1;const arSys=Object.keys(count).sort((a,b)=>count[b]-count[a])[0]||system.id;
 const state={system,list,arSys,ar:coverAR(arSys),loadedCount:Math.min(list.length,Math.max(1,initialCount)),batchSize,includeAdd,tileWidth:0,tileHeight:0,gap,step:0,padL,padR,padT,padB,start:-1,end:-1,loaded:-1,tail:-1,frame:0};row.__virtual=state;
 measureVirtualRow(row,state);
 function schedule(){if(state.frame)return;state.frame=requestAnimationFrame(()=>{state.frame=0;renderVirtualGameWindow(row)})}
 row.addEventListener('scroll',schedule,{passive:true});
 window.addEventListener('resize',()=>{if(!row.isConnected)return;const w=state.tileWidth;measureVirtualRow(row,state);if(Math.abs(w-state.tileWidth)>2){state.start=-1;schedule()}},{passive:true});
 renderVirtualGameWindow(row,true);
}
function virtualPosition(tile,state,index){tile.style.position='absolute';tile.style.left=(state.padL+index*state.step)+'px';tile.style.top=state.padT+'px';if(state.ar)tile.style.setProperty('--ar',state.ar);tile.dataset.virtualIndex=String(index);return tile}
function virtualMoreTile(state,row){const b=mk('button','tile game add more',`<span class="gt">${Math.max(0,state.list.length-state.loadedCount)} restantes</span><span class="gs">＋</span><span class="gn">Carregar mais</span>`);b.type='button';b.dataset.nav=1;b.dataset.kind='more';b.dataset.id='more_'+state.system.id;b.dataset.systemId=state.system.id;b.setAttribute('aria-label',`Carregar mais jogos de ${state.system.name}`);colorize(b,sysById(state.system.id)?.colors||['#34343c','#19191e']);virtualPosition(b,state,state.loadedCount);b.onclick=()=>{const first=state.loadedCount;state.loadedCount=Math.min(state.list.length,state.loadedCount+state.batchSize);state.start=-1;state.end=-1;renderVirtualGameWindow(row,true,first);};return b}
function renderVirtualGameWindow(row,force=false,focusIndex=null){
 const state=row.__virtual;if(!state)return;
 const total=state.loadedCount+(state.loadedCount<state.list.length||state.includeAdd?1:0),viewLeft=Math.max(0,row.scrollLeft-state.padL),viewRight=Math.max(0,row.scrollLeft+row.clientWidth-state.padL),overscan=8;
 const start=Math.max(0,Math.floor(viewLeft/state.step)-overscan),end=Math.min(state.loadedCount,Math.ceil(viewRight/state.step)+overscan);
 const tail=state.loadedCount<state.list.length?1:(state.includeAdd?2:0);
 if(!force&&start===state.start&&end===state.end&&state.loadedCount===state.loaded&&tail===state.tail)return;
 const active=row.contains(document.activeElement)?document.activeElement:null,activeIndex=active&&active.dataset?active.dataset.virtualIndex:null;
 const frag=document.createDocumentFragment();
 for(let i=start;i<end;i++)frag.append(virtualPosition(gameTile(state.list[i]),state,i));
 const moreVisible=state.loadedCount<state.list.length&&state.loadedCount>=start&&state.loadedCount<=end;
 if(moreVisible)frag.append(virtualMoreTile(state,row));
 if(state.loadedCount===state.list.length&&state.includeAdd&&state.loadedCount>=start&&state.loadedCount<=end)frag.append(virtualPosition(addTile(),state,state.loadedCount));
 const extent=document.createElement('span');extent.setAttribute('aria-hidden','true');extent.style.cssText=`position:absolute;left:${state.padL+Math.max(0,total-1)*state.step+state.tileWidth}px;top:0;width:1px;height:1px;pointer-events:none`;frag.append(extent);
 row.replaceChildren(frag);state.start=start;state.end=end;state.loaded=state.loadedCount;state.tail=tail;
 if(focusIndex!==null){requestAnimationFrame(()=>{const target=row.querySelector(`[data-virtual-index="${focusIndex}"]`);if(target){target.focus({preventScroll:true});alignShelf(target,'smooth')}})}
 else if(activeIndex!==null){const target=row.querySelector(`[data-virtual-index="${activeIndex}"]`);if(target)target.focus({preventScroll:true})}
}
function virtualNavigate(dir,current){
 const row=current?.closest('.row'),state=row?.__virtual;if(!state)return false;
 const idx=Number(current.dataset.virtualIndex);if(!Number.isFinite(idx))return false;let target=-1;
 if(dir==='right'){
  if(current.dataset.kind==='game'&&idx<state.loadedCount-1)target=idx+1;
  else if(current.dataset.kind==='game'&&idx===state.loadedCount-1&&(state.loadedCount<state.list.length||state.includeAdd))target=state.loadedCount;
  else if(current.dataset.kind==='more'&&state.loadedCount<state.list.length)return false;
  else return false;
 }else if(dir==='left'){
  if(idx>0)target=idx-1;else return false;
 }else return false;
 const left=state.padL+target*state.step,right=left+state.tileWidth,viewL=row.scrollLeft+state.padL,viewR=row.scrollLeft+row.clientWidth-state.padR;
 if(left<viewL)row.scrollLeft=Math.max(0,left-state.padL);
 else if(right>viewR)row.scrollLeft=Math.max(0,right-row.clientWidth+state.padR);
 renderVirtualGameWindow(row,true);
 requestAnimationFrame(()=>{const next=row.querySelector(`[data-virtual-index="${target}"]`);if(next){next.focus({preventScroll:true});alignShelf(next,'smooth')}});
 return true;
}
/* Primeiro item da lista da página (jogo, port, console…), sem os cards de "adicionar" e sem a barra de filtros. */
function firstListItem(box){
 box=box||$('#shelves');
 return box.querySelector('[data-nav]:not([data-kind="portadd"]):not([data-kind="libf"]):not([data-kind="retroadd"]):not([data-kind="add"])')||box.querySelector('[data-nav]')||($('#ctxBar')&&!$('#ctxBar').hidden&&$('#ctxBar').querySelector('[data-nav]'))||null;
}
function renderMain(keep, fromTop=false){
 const box=$('#shelves');box.innerHTML='';pulse(box,'fd');const ctx=$('#ctxBar');if(ctx&&tab!=='ports'&&tab!=='games'&&tab!=='retro'){ctx.hidden=true;ctx.replaceChildren()}
 if(window.MimicPages&&!MimicPages.has(tab))MimicPages.leave(box);   /* Perfil, Galeria e Mimic Cloud (4-mimic-nuvem.js) */
 if(window.MimicPages&&MimicPages.has(tab))MimicPages.render(tab,box);
 else if(tab==='systems'){GROUPS.forEach(g=>{const l=systems.filter(s=>groupOf(s)===g);if(l.length)box.append(shelf(g,`${l.length} sistemas`,l.map(sysTile)))});
  if(window.HubSetup){try{HubSetup.render(box)}catch(e){console.warn('Configurar consoles',e)}}}   /* cartões "o que falta" no topo */
 else if(tab==='home'&&window.HubExtras){try{HubExtras.renderHome(box)}catch(e){console.warn('Início',e)}}
 else if(tab==='games'&&window.HubExtras){try{HubExtras.renderLibrary(box)}catch(e){console.warn('Biblioteca',e)}}
 else if(tab==='games'||tab==='home'){
  if(selectedSystem!=='all'&&sysById(selectedSystem)){
   const s=sysById(selectedSystem),l=gamesBySystem.get(selectedSystem)||[];
   if(s)appendGameShelf(box,s,l,GAME_SHELF_SINGLE_INITIAL,true);
  }else{
   const populated=systems.filter(s=>(gamesBySystem.get(s.id)||[]).length>0);
   const perShelf=Math.min(32,Math.max(4,Math.floor(GAME_SHELF_INITIAL_CAP/Math.max(1,populated.length))));
   populated.forEach(s=>appendGameShelf(box,s,gamesBySystem.get(s.id)||[],perShelf,false));
  }
 }else if(tab==='ports'){if(window.HubExtras)HubExtras.renderPorts(box)}
 else if(tab==='retro'){if(window.HubRetro)HubRetro.render(box)}
 else[...new Set(emulators.map(e=>e.kind))].forEach(k=>{const l=emulators.filter(e=>e.kind===k);box.append(shelf(k,l.length+' opções',l.map(emuTile)));l.forEach(e=>{e.platforms.forEach(pid=>{const list=gamesByEmulatorSystem.get(e.id+'|'+pid)||[];if(list.length)appendGameShelf(box,{id:pid,name:e.name+' · '+(sysById(pid)?.name||pid)},list,32,false)})})});
 $$('.tab').forEach(t=>{const a=t.dataset.tab===tab;t.classList.toggle('on',a);t.setAttribute('aria-selected',a)});
 /* Ao abrir uma aba, o foco começa no primeiro jogo (não na barra de filtros), como nos consoles */
 const keepSel=keep&&`[data-kind="${keep.kind}"][data-id="${CSS.escape(String(keep.id))}"]`;
 /* Trocando de página (fromTop): o jogador começa no topo, no primeiro item da lista. */
 const topOpt=fromTop&&!keepSel&&firstListItem(box);
 const t=topOpt||(keepSel&&(box.querySelector(keepSel)||$('#ctxBar')?.querySelector(keepSel)))||box.querySelector('[data-nav]:not([data-kind="portadd"]):not([data-kind="libf"]):not([data-kind="retroadd"])')||box.querySelector('[data-nav]');
 if(t){t.focus({preventScroll:true});if(!fromTop)alignShelf(t,'instant');if(fromTop&&t.dataset?.kind)heroFor(t)}else heroFor(null);   /* o painel de cima mostra o item selecionado (não o da aba anterior) */
 if(fromTop)shelvesToTop()}

/* ===== Imagens do painel superior ===== */
const CONSOLE_WIKI={ps1:'PlayStation_(console)',ps2:'PlayStation_2',ps3:'PlayStation_3',ps4:'PlayStation_4',ps5:'PlayStation_5',psp:'PlayStation_Portable',vita:'PlayStation_Vita',xbox:'Xbox_(console)',x360:'Xbox_360',xone:'Xbox_One',xseries:'Xbox_Series_X_and_Series_S',nes:'Nintendo_Entertainment_System',snes:'Super_Nintendo_Entertainment_System',n64:'Nintendo_64',gamecube:'GameCube',wii:'Wii',wiiu:'Wii_U',switch:'Nintendo_Switch',gameboy:'Game_Boy',gbc:'Game_Boy_Color',gba:'Game_Boy_Advance',nds:'Nintendo_DS','3ds':'Nintendo_3DS',virtualboy:'Virtual_Boy',sg1000:'SG-1000',mastersystem:'Master_System',genesis:'Sega_Genesis',segacd:'Sega_CD',sega32x:'32X',saturn:'Sega_Saturn',dreamcast:'Dreamcast',gamegear:'Game_Gear',atari2600:'Atari_2600',atari5200:'Atari_5200',atari7800:'Atari_7800',jaguar:'Atari_Jaguar',lynx:'Atari_Lynx',arcade:'Arcade_cabinet',mame:'MAME',neogeo:'Neo_Geo_(system)',neogeocd:'Neo_Geo_CD',neogeopocket:'Neo_Geo_Pocket',neogeopocketcolor:'Neo_Geo_Pocket_Color','3do':'3DO_Interactive_Multiplayer',pcengine:'TurboGrafx-16',pcenginecd:'TurboGrafx-CD',turbografx16:'TurboGrafx-16',pcfx:'PC-FX',wonderswan:'WonderSwan',wonderswancolor:'WonderSwan_Color',colecovision:'ColecoVision',intellivision:'Intellivision',vectrex:'Vectrex',odyssey2:'Magnavox_Odyssey_2',c64:'Commodore_64',amiga:'Amiga',amigacd32:'Amiga_CD32',amstradcpc:'Amstrad_CPC',msx:'MSX',msx2:'MSX',zxspectrum:'ZX_Spectrum',x68000:'X68000',atarist:'Atari_ST',dos:'MS-DOS'};
const heroSleep=ms=>new Promise(r=>setTimeout(r,ms));
const heroArtUrls=new Map(),heroSnapCache=new Map(),heroConsoleCache=new Map(),heroThumbIdx=new Map();
let heroMediaToken=0;

async function heroJson(url){const r=await fetch(url,{headers:{Accept:'application/vnd.github+json'}});if(!r.ok)throw new Error('HTTP '+r.status);return r.json()}
const heroCaching=new Set(),heroSnapReady=new Map(),heroConsoleReady=new Map();
function heroCacheLater(url,key){
 if(heroCaching.has(key))return;heroCaching.add(key);
 fetch(url).then(r=>r.ok?r.blob():null).then(b=>{if(b&&b.type.startsWith('image/')&&b.size>=64){saveCoverBlob(key,b).catch(()=>{});if(!heroArtUrls.has(key))heroArtUrls.set(key,URL.createObjectURL(b))}}).catch(()=>{}).finally(()=>heroCaching.delete(key))}
async function heroBlobUrl(url,key,verified){
 if(heroArtUrls.has(key))return heroArtUrls.get(key);
 const cached=await readCoverBlob(key);
 if(cached instanceof Blob){const u=URL.createObjectURL(cached);heroArtUrls.set(key,u);return u}
 if(verified){heroCacheLater(url,key);return url}   /* a imagem existe: mostra direto da rede e salva em segundo plano */
 const r=await fetch(url);if(!r.ok)return null;const blob=await r.blob();
 if(!blob.type.startsWith('image/')||blob.size<64)return null;
 try{await saveCoverBlob(key,blob)}catch{}
 const u=URL.createObjectURL(blob);heroArtUrls.set(key,u);return u}

/* --- print / tela de título do jogo (libretro-thumbnails: Named_Snaps e Named_Titles) --- */
function thumbNormalize(raw){
 let s=String(raw||'').replace(/\.[a-z0-9]{2,4}$/i,'');
 s=s.replace(/^(.*?),\s*(the|a|an)(?=\s*(?:-|:|$|\())/i,'$2 $1');
 s=s.replace(/\s*[\(\[][^)\]]*[\)\]]/g,'');
 s=s.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/&/g,' and ').replace(/\bgta\b/g,'grand theft auto');
 return s.replace(/[^a-z0-9]+/g,' ').trim().replace(/^the /,'')}
function thumbRank(n){let r=/\((USA|World)\b/i.test(n)?0:/\(Europe/i.test(n)?1:/\(Japan/i.test(n)?3:2;if(/\((Beta|Proto|Demo|Sample|Unl|Pirate)/i.test(n))r+=5;if(/\(Disc [2-9]/i.test(n))r+=2;return r}
function thumbBuildIndex(names){
 const map=new Map(),list=[],byToken=new Map();
 for(const n of names){
  const k=thumbNormalize(n);if(!k)continue;
  const tokens=[...new Set(k.split(' '))],e={n,k,t:new Set(tokens)};
  if(!map.has(k))map.set(k,[]);map.get(k).push(e);list.push(e);
  for(const token of tokens){let bucket=byToken.get(token);if(!bucket){bucket=[];byToken.set(token,bucket)}bucket.push(e)}
 }
 return{map,list,byToken};
}
const thumbPickCache=new WeakMap();
function thumbPick(idx,title){
 const q=thumbNormalize(title);if(!q)return null;
 let cache=thumbPickCache.get(idx);if(!cache){cache=new Map();thumbPickCache.set(idx,cache)}
 if(cache.has(q))return cache.get(q);
 const ex=idx.map.get(q);if(ex){const hit=ex.slice().sort((a,b)=>thumbRank(a.n)-thumbRank(b.n))[0].n;cache.set(q,hit);return hit}
 const qt=new Set(q.split(' '));let best=null,bs=0;
 const candidates=new Set();
 for(const token of qt){const bucket=idx.byToken?.get(token);if(bucket)for(const entry of bucket)candidates.add(entry)}
 if(!candidates.size){cache.set(q,null);return null}
 for(const e of candidates){let i=0;for(const t of qt)if(e.t.has(t))i++;if(!i)continue;const jac=i/(qt.size+e.t.size-i);let sc=jac;if(qt.size>=2&&i===qt.size)sc=.7+.3*jac;else if(e.t.size>=2&&i===e.t.size)sc=.6+.2*jac;if(sc>bs||(sc===bs&&best&&thumbRank(e.n)<thumbRank(best.n))){bs=sc;best=e}}
 const result=best&&bs>=.6?best.n:null;cache.set(q,result);return result;
}
function thumbIndex(systemId,folder){const repo=COVER_TEST_REPOS[systemId];return repo?thumbIndexRepo(repo,folder):Promise.resolve(null)}
const heroRoots=new Map();
function thumbRoot(repo){if(!heroRoots.has(repo)){const p=heroJson(`https://api.github.com/repos/libretro-thumbnails/${repo}/git/trees/master`);heroRoots.set(repo,p);p.catch(()=>heroRoots.delete(repo))}return heroRoots.get(repo)}
function thumbIndexRepo(repo,folder){
 const k=repo+'|'+folder;if(heroThumbIdx.has(k))return heroThumbIdx.get(k);
 const p=(async()=>{
  const cacheKey='libretro-tree:'+k,cached=await readCoverBlob(cacheKey);
  if(cached?.names&&cached.savedAt>Date.now()-14*864e5)return thumbBuildIndex(cached.names);
  try{
   const root=await thumbRoot(repo),node=root.tree.find(x=>x.path===folder);
   if(!node)throw new Error('sem pasta');
   const list=await heroJson(`https://api.github.com/repos/libretro-thumbnails/${repo}/git/trees/${node.sha}`);
   const names=list.tree.filter(x=>x.type==='blob'&&/\.png$/i.test(x.path)).map(x=>x.path);
   try{await saveCoverBlob(cacheKey,{savedAt:Date.now(),names})}catch{}
   return thumbBuildIndex(names);
  }catch{
   if(cached?.names)return thumbBuildIndex(cached.names);
   setTimeout(()=>heroThumbIdx.delete(k),600000);return null}
 })();
 heroThumbIdx.set(k,p);return p}
const thumbUrl=(repo,folder,name)=>`https://raw.githubusercontent.com/libretro-thumbnails/${repo}/master/${folder}/${encodeURIComponent(name)}`;
const HERO_MAP_KEY='arcade_hero_map_v1';let heroMap={};try{heroMap=JSON.parse(localStorage.getItem(HERO_MAP_KEY)||'{}')}catch{}
let heroMapTimer=null;const heroMapSave=()=>{clearTimeout(heroMapTimer);heroMapTimer=setTimeout(()=>{try{localStorage.setItem(HERO_MAP_KEY,JSON.stringify(heroMap))}catch{}},800)};
function gameBackdropUrl(game,warm){
 if(heroSnapCache.has(game.id))return heroSnapCache.get(game.id);
 const p=(async()=>{
  const repo=COVER_TEST_REPOS[game.system],mk=game.system+'|'+thumbNormalize(game.title),e=heroMap[mk];
  if(e&&(e[0]||Date.now()-e[1]<2*864e5)){            /* já resolvido antes: pula a busca no índice */
   if(!e[0])return null;
   const o=await heroBlobUrl(e[0],'hero|'+e[0],!warm);if(o)return o}
  let sawIndex=false;
  for(const folder of['Named_Snaps','Named_Titles']){
   const cands=[];let verified=false;
   if(game.coverUrl&&/\/Named_Boxarts\//.test(game.coverUrl))cands.push(game.coverUrl.replace('/Named_Boxarts/','/'+folder+'/'));
   else if(repo){
    const idx=await thumbIndex(game.system,folder),name=idx?thumbPick(idx,game.title):null;
    if(idx)sawIndex=true;
    if(name){cands.push(thumbUrl(repo,folder,name));verified=true}
    else if(!idx){const t=String(game.title).replace(/[&*\/:`<>?\\|"]/g,'_');['USA','Europe','World'].forEach(r=>cands.push(thumbUrl(repo,folder,`${t} (${r}).png`)))}
   }
   for(const u of cands){try{const o=await heroBlobUrl(u,'hero|'+u,verified&&!warm);if(o){heroMap[mk]=[u,Date.now()];heroMapSave();return o}}catch{}}
  }
  if(sawIndex){heroMap[mk]=[0,Date.now()];heroMapSave()}
  return null})();
 heroSnapCache.set(game.id,p);p.then(v=>heroSnapReady.set(game.id,v));return p}

/* --- foto do console (Wikipedia) com recorte do fundo claro e enquadramento uniforme --- */
async function prepareConsoleArt(blob){
 const src=URL.createObjectURL(blob);
 try{
  const img=await new Promise((res,rej)=>{const i=new Image();i.onload=()=>res(i);i.onerror=rej;i.src=src});
  const nw=img.naturalWidth||900,nh=img.naturalHeight||600,sc=Math.min(1,800/Math.max(nw,nh)),w=Math.max(1,Math.round(nw*sc)),h=Math.max(1,Math.round(nh*sc));
  const cv=document.createElement('canvas');cv.width=w;cv.height=h;const cx=cv.getContext('2d',{willReadFrequently:true});cx.drawImage(img,0,0,w,h);
  const im=cx.getImageData(0,0,w,h),d=im.data,N=w*h,border=[];
  for(let x=0;x<w;x++){border.push(x,(h-1)*w+x)}for(let y=0;y<h;y++){border.push(y*w,y*w+w-1)}
  let tr=0,sr=0,sg=0,sb=0;for(const p of border){const o=p*4;if(d[o+3]<16)tr++;sr+=d[o];sg+=d[o+1];sb+=d[o+2]}
  const bl=border.length,bg=[sr/bl,sg/bl,sb/bl];let cut=false;
  if(tr/bl>.5)cut=true;
  else{
   let dev=0;for(const p of border){const o=p*4;dev+=Math.hypot(d[o]-bg[0],d[o+1]-bg[1],d[o+2]-bg[2])}dev/=bl;
   if(dev<26){
    const tol=46,vis=new Uint8Array(N),st=new Int32Array(N);let sp=0,cnt=0;
    const dist=o=>Math.hypot(d[o]-bg[0],d[o+1]-bg[1],d[o+2]-bg[2]);
    for(const p of border)if(!vis[p]&&dist(p*4)<=tol){vis[p]=1;st[sp++]=p}
    while(sp){const p=st[--sp],x=p%w,y=(p/w)|0;cnt++;
     if(x>0){const q=p-1;if(!vis[q]&&dist(q*4)<=tol){vis[q]=1;st[sp++]=q}}
     if(x<w-1){const q=p+1;if(!vis[q]&&dist(q*4)<=tol){vis[q]=1;st[sp++]=q}}
     if(y>0){const q=p-w;if(!vis[q]&&dist(q*4)<=tol){vis[q]=1;st[sp++]=q}}
     if(y<h-1){const q=p+w;if(!vis[q]&&dist(q*4)<=tol){vis[q]=1;st[sp++]=q}}}
    if(cnt/N>.08&&cnt/N<.97){
     for(let p=0;p<N;p++){const o=p*4;
      if(vis[p]){d[o+3]=0;continue}
      const x=p%w,y=(p/w)|0;
      if((x>0&&vis[p-1])||(x<w-1&&vis[p+1])||(y>0&&vis[p-w])||(y<h-1&&vis[p+w])){const a=Math.max(0,Math.min(1,(dist(o)-tol)/tol));d[o+3]=Math.round(d[o+3]*a)}}
     cx.putImageData(im,0,0);cut=true}
   }
  }
  if(!cut)return{blob,cut:false};
  const f=cut&&tr/bl>.5?cx.getImageData(0,0,w,h):cx.getImageData(0,0,w,h),fd=f.data;
  let x0=w,y0=h,x1=0,y1=0;for(let y=0;y<h;y++)for(let x=0;x<w;x++)if(fd[(y*w+x)*4+3]>24){if(x<x0)x0=x;if(x>x1)x1=x;if(y<y0)y0=y;if(y>y1)y1=y}
  if(x1<=x0||y1<=y0)return{blob,cut:false};
  const pad=Math.round(Math.max(x1-x0,y1-y0)*.02);x0=Math.max(0,x0-pad);y0=Math.max(0,y0-pad);x1=Math.min(w-1,x1+pad);y1=Math.min(h-1,y1+pad);
  const out=document.createElement('canvas');out.width=x1-x0+1;out.height=y1-y0+1;out.getContext('2d').drawImage(cv,x0,y0,out.width,out.height,0,0,out.width,out.height);
  const pb=await new Promise(r=>out.toBlob(r,'image/png'));
  return pb?{blob:pb,cut:true}:{blob,cut:false};
 }finally{URL.revokeObjectURL(src)}}
/* Fotos dos consoles (recortes padronizados, embutidas): têm prioridade sobre a Wikipedia */
/* Fotos dos consoles: arquivos em assets\consoles. */ const CONSOLE_IMGS={"3do":"3do.webp","3ds":"3ds.webp","amigacd32":"amigacd32.webp","atari2600":"atari2600.webp","atari5200":"atari5200.webp","atari7800":"atari7800.webp","c64":"c64.webp","dreamcast":"dreamcast.webp","gamecube":"gamecube.webp","gamegear":"gamegear.webp","gba":"gba.webp","intellivision":"intellivision.webp","jaguar":"jaguar.webp","lynx":"lynx.webp","mastersystem":"mastersystem.webp","n64":"n64.webp","nds":"nds.webp","neogeo":"neogeo.webp","neogeocd":"neogeocd.webp","nes":"nes.webp","odyssey2":"odyssey2.webp","pcengine":"pcengine.webp","pcenginecd":"pcenginecd.webp","pcfx":"pcfx.webp","ps1":"ps1.webp","ps2":"ps2.webp","ps3":"ps3.webp","ps4":"ps4.webp","saturn":"saturn.webp","sega32x":"sega32x.webp","segacd":"segacd.webp","sg1000":"sg1000.webp","snes":"snes.webp","turbografx16":"turbografx16.webp","vectrex":"vectrex.webp","virtualboy":"virtualboy.webp","vita":"vita.webp","wii":"wii.webp","wonderswancolor":"wonderswancolor.webp","x360":"x360.webp","xbox":"xbox.webp","xone":"xone.webp"};
for(const id in CONSOLE_IMGS){const v={url:'assets/consoles/'+CONSOLE_IMGS[id],cut:true};heroConsoleCache.set(id,Promise.resolve(v));heroConsoleReady.set(id,v)}
/* Carrega as fotos em segundo plano para o painel trocar na hora, como antes. */ (window.requestIdleCallback||(f=>setTimeout(f,1500)))(()=>{if(document.getElementById('app')?.classList.contains('no-hero'))return;for(const id in CONSOLE_IMGS){const i=new Image();i.decoding='async';i.src='assets/consoles/'+CONSOLE_IMGS[id]}});
function consoleArtUrl(id){
 if(heroConsoleCache.has(id))return heroConsoleCache.get(id);
 const p=(async()=>{
  const key='console-art:v1:'+id;let rec=await readCoverBlob(key);
  if(!rec?.blob){
   const title=CONSOLE_WIKI[id];if(!title)return null;rec=null;
   try{
    const r=await fetch('https://en.wikipedia.org/api/rest_v1/page/summary/'+encodeURIComponent(title));if(!r.ok)return null;
    const j=await r.json(),th=j.thumbnail?.source,og=j.originalimage?.source,cands=[];
    if(th&&/\/thumb\//.test(th))cands.push(th.replace(/\/\d+px-/,'/960px-'));
    if(th)cands.push(th);
    if(og&&!/\.(svg|tiff?)$/i.test(og))cands.push(og);
    for(const u of cands){try{const ir=await fetch(u);if(!ir.ok)continue;const b=await ir.blob();if(!b.type.startsWith('image/'))continue;rec=await prepareConsoleArt(b);try{await saveCoverBlob(key,rec)}catch{}break}catch{}}
   }catch{return null}
  }
  if(!rec?.blob)return null;
  return{url:URL.createObjectURL(rec.blob),cut:!!rec.cut}})();
 heroConsoleCache.set(id,p);
 p.then(v=>{heroConsoleReady.set(id,v);if(!v)setTimeout(()=>{heroConsoleCache.delete(id);heroConsoleReady.delete(id)},600000)});return p}

/* --- camadas visuais --- */
/* blur: capa do jogo desfocada como fundo (quando não há print nem arte grande) */
function heroSetSnap(url,blur){
 const a=$('#bgSnapA'),b=$('#bgSnapB'),app=$('#app');
 if(!url){a.classList.remove('on');b.classList.remove('on');app.classList.remove('has-snap');return}
 const cur=a.classList.contains('on')?a:b.classList.contains('on')?b:null;if(cur&&cur.src===url){cur.classList.toggle('blur',!!blur);return}
 const nxt=cur===a?b:a,show=()=>{nxt.classList.add('on');if(cur)cur.classList.remove('on');app.classList.add('has-snap')};
 nxt.classList.toggle('blur',!!blur);
 nxt.onload=show;nxt.src=url;if(nxt.complete&&nxt.naturalWidth)show()}
function heroSetArt(res){
 const art=$('#bgArt'),app=$('#app');
 if(!res){art.classList.remove('on');app.classList.remove('has-art');return}
 art.classList.toggle('photo',!res.cut);
 const show=()=>{art.classList.add('on');app.classList.add('has-art')};
 art.onload=show;art.src=res.url;if(art.complete&&art.naturalWidth)show()}
/* pré-carregamento em fila (2 por vez) para os cards vizinhos e as prateleiras visíveis */
const heroQ=[];let heroQActive=0;
function heroPump(){while(heroQActive<3&&heroQ.length){const fn=heroQ.shift();heroQActive++;Promise.resolve().then(fn).catch(()=>{}).finally(()=>{heroQActive--;setTimeout(heroPump,60)})}}
function heroEnqueue(fn,front){front?heroQ.unshift(fn):heroQ.push(fn);heroPump()}
/* Arte grande dos ports (fundo/hero do catálogo ou SteamGridDB), servida e guardada pelo mimic.exe */
const portHeroUrl=id=>'http://127.0.0.1:47831/cover/port?id='+encodeURIComponent(id)+'&kind=hero';
const heroProbes=new Map();
function heroProbe(url){
 if(heroProbes.has(url))return heroProbes.get(url);
 const p=new Promise(res=>{const i=new Image();i.decoding='async';i.onload=()=>res(i.naturalWidth?url:null);i.onerror=()=>res(null);i.src=url});
 heroProbes.set(url,p);return p}
const heroOff=()=>document.getElementById('app')?.classList.contains('no-hero');   /* tela principal sem painel: nada de pré-carregar arte grande */
function heroPrefetchEl(el,front){
 if(heroOff())return;
 const d=el?.dataset;if(!d||!d.kind)return;
 if(d.kind==='port'){if(!heroProbes.has(portHeroUrl(d.id)))heroEnqueue(()=>heroProbe(portHeroUrl(d.id)),front);return}
 if(d.kind==='retro'&&window.HubRetro){const u=HubRetro.hero(d).media?.url;if(u&&!heroProbes.has(u))heroEnqueue(()=>heroProbe(u),front);return}
 if(d.kind==='game'){const g=gameById.get(d.id);if(g?.portId&&!heroProbes.has(portHeroUrl(g.portId)))heroEnqueue(()=>heroProbe(portHeroUrl(g.portId)),front);if(g&&!heroSnapCache.has(g.id))heroEnqueue(()=>gameBackdropUrl(g,true),front)}
 else if(d.kind==='system'&&!heroConsoleCache.has(d.id))heroEnqueue(()=>consoleArtUrl(d.id),front)}
function heroPrefetchAround(){
 const el=lastEl;if(!el?.isConnected)return;const list=[];let n=el,p=el;
 for(let i=0;i<3;i++){n=n?.nextElementSibling;if(n)list.push(n)}
 for(let i=0;i<2;i++){p=p?.previousElementSibling;if(p)list.push(p)}
 list.reverse().forEach(x=>heroPrefetchEl(x,true))}   /* vizinhos furam a fila: o mais próximo sai primeiro */
function heroPrefetchAll(){heroQ.length=0;$$('#shelves [data-kind]').forEach((el,i)=>{if(i<16)heroPrefetchEl(el)})}
function heroWarmIndexes(){if(heroOff())return;[...gamesBySystem.keys()].slice(0,2).forEach(id=>heroEnqueue(()=>thumbIndex(id,'Named_Snaps')))}

async function heroMedia(m){
 const token=++heroMediaToken,live=()=>token===heroMediaToken;
 if(!m){heroSetArt(null);heroSetSnap(null);return}
 const done=()=>{clearTimeout(heroMedia.t);heroMedia.t=setTimeout(heroPrefetchAround,250)};
 if(m.kind==='system'){
  heroSetSnap(null);
  if(heroConsoleReady.has(m.id)){heroSetArt(heroConsoleReady.get(m.id));done();return}   /* já em memória: troca na hora */
  heroSetArt(null);await heroSleep(50);if(!live())return;
  const r=await consoleArtUrl(m.id);if(live()){heroSetArt(r);done()}return}
 /* Arte grande (ports): ocupa o fundo; sem arte, foto do console */
 if(m.kind==='art'){
  const u=await heroProbe(m.url);if(!live())return;
  if(u){heroSetArt(null);heroSetSnap(u);done();return}
  return heroMedia(m.system?{kind:'system',id:m.system}:null)}
 if(m.kind==='game'){
  const g=m.game;
  if(g.portId){const u=await heroProbe(portHeroUrl(g.portId));if(!live())return;if(u){heroSetArt(null);heroSetSnap(u);done();return}}
  /* ordem: print do jogo → capa desfocada → foto do console */
  const apply=async u=>{
   const cover=coverObjectUrls.get(gameCoverCacheKey(g));
   if(u){heroSetArt(null);heroSetSnap(u)}
   else if(cover){heroSetArt(null);heroSetSnap(cover,true)}
   else{heroSetSnap(null);const r=heroConsoleReady.has(g.system)?heroConsoleReady.get(g.system):await consoleArtUrl(g.system);if(live())heroSetArt(r)}
   done()};
  if(heroSnapReady.has(g.id)){await apply(heroSnapReady.get(g.id));return}
  heroSetArt(null);heroSetSnap(null);await heroSleep(50);if(!live())return;
  try{const u=await gameBackdropUrl(g);if(live())await apply(u)}catch{}return}
 heroSetArt(null);heroSetSnap(null)}
function heroLogoFallback(img){const h=document.createElement('h1');h.textContent=img.alt;const panel=img.closest('.hero');img.replaceWith(h);heroFitTitle(panel)}
function heroFitTitle(panel=$('#hero')){
 const h=panel?.querySelector('.h-title h1');if(!h)return;
 h.style.fontSize='';const base=parseFloat(getComputedStyle(h).fontSize);let s=base;
 while(h.scrollWidth>h.clientWidth+1&&s>base*.6){s*=.96;h.style.fontSize=s+'px'}}

/* Filtros e botões da barra (Catálogo/Instalados, Arquivados, Adicionar…) não ocupam o painel:
   ele continua mostrando o último jogo/port focado, sem o botão de ação (Enter age no filtro). */
/* Botões do painel no estilo da Steam: [ ⬇ INSTALAR | ▾ ]  ⚙  ♡
   ▾ = versões e mais · ⚙ = opções/configurações · ♡ = favorito (jogos e ports instalados) */
function steamCtaRow(d,cta,cls,ex){
 const nav='data-nav="1"',isRetro=d.kind==='retro',isPort=d.kind==='port',libId=isPort||isRetro?(ex?.libId||''):d.id,inLib=!!(libId&&gameById.has(libId));
 const fav=inLib&&window.HubExtras?HubExtras.isFav(libId):false,icon=cls==='play'?'▶':cls==='busy'?'■':isRetro?'＋':'⬇';
 const label=String(cta).replace(/^[▶⬇⟳■]\s*/,'');
 return `<div class="cta-row steam"><div class="split ${cls||''}"><button type="button" class="cta cta-main ${cls||''}" ${nav}><span class="i">${icon}</span><span>${escapeHtml(label)}</span></button>`
  +(isPort||isRetro?`<button type="button" class="cta cta-drop ${cls||''}" ${nav} title="${isRetro?'Mais opções':'Versões e mais opções'}" aria-label="${isRetro?'Mais opções':'Versões e mais opções'}">▾</button>`:'')+`</div>`
  +((isPort||isRetro)&&!inLib?'':`<span class="ico-group">`
  +`<button type="button" class="ico" data-act="opts" ${nav} title="Opções e configurações" aria-label="Opções e configurações">⚙</button>`
  +(inLib?`<button type="button" class="ico${fav?' on':''}" data-act="fav" ${nav} title="${fav?'Remover dos favoritos':'Favoritar'}" aria-label="${fav?'Remover dos favoritos':'Favoritar'}">${fav?'♥':'♡'}</button>`:'')
  +`</span>`)+`</div>`}
function wireSteamCta(h,d,el,ex,detail){
 const isPort=d.kind==='port',libId=isPort||d.kind==='retro'?(ex?.libId||''):d.id;
 h.querySelector('.cta-drop')?.addEventListener('click',e=>{if(detail?.menu){detail.menu(e.currentTarget);return}if(d.kind==='retro'&&window.HubRetro)HubRetro.menu(d.id,e.currentTarget);else if(window.HubExtras)HubExtras.openVersionMenu(d.id)});
 h.querySelectorAll('[data-act]').forEach(b=>b.addEventListener('click',()=>{
  const a=b.dataset.act;
  if(detail?.[a]){detail[a]();return}
  if(a==='opts'&&libId&&gameById.has(libId))openGameActions(libId);
  else if(a==='fav'&&window.HubExtras){
   HubExtras.toggleFav(libId);
   if(detail){
    const active=HubExtras.isFav(libId);
    b.classList.toggle('on',active);
    b.textContent=active?'♥':'♡';
    b.title=active?'Remover dos favoritos':'Favoritar';
    b.setAttribute('aria-label',b.title);
   }else heroFor(el,true);
  }
 }))}
let heroItem=null,pinnedPortId=null,pinnedKind='port';
const HERO_TOOL_KINDS=new Set(['portadd','libf','retroadd']),PIN_KINDS=new Set(['port','game','retro']);
/* Jogo/port selecionado (clique/Enter): o painel fica fixo nele enquanto o mouse ou o foco passam por outros cards. */
const pinnedPortEl=()=>pinnedPortId?document.querySelector('#shelves [data-kind="'+pinnedKind+'"][data-id="'+CSS.escape(pinnedPortId)+'"]'):null;
function selectPort(el,fromKeys){
 pinnedPortId=el.dataset.id;pinnedKind=el.dataset.kind;$$('#shelves .tile.sel').forEach(t=>t.classList.remove('sel'));el.classList.add('sel');
 heroFor(el,false,true);
 if(fromKeys)setTimeout(()=>$('#hero .cta-main')?.focus({preventScroll:true}),30);   /* teclado/controle: vai direto para Instalar/Jogar */
}
function heroFor(el,quiet,force,detail){   /* quiet: atualiza textos/botões sem animação nem trocar o fundo (progresso de instalação) */
 /* Sem painel na tela principal (.no-hero): só guarda qual item está em foco; o painel completo é montado só na página do jogo (detail). */
 if(!detail&&document.getElementById('app')?.classList.contains('no-hero')){const k=el?.dataset?.kind;if(el&&k)heroItem=el;return null}
 const h=detail?.node||$('#hero'),d=el?.dataset||{};
 const pin=detail?null:pinnedPortEl();
 if(pin&&!force&&el!==pin&&(PIN_KINDS.has(d.kind)||HERO_TOOL_KINDS.has(d.kind))){
  if(heroItem!==pin||quiet)heroFor(pin,quiet,true);
  h.classList.toggle('cta-off',HERO_TOOL_KINDS.has(d.kind));return}
 if(HERO_TOOL_KINDS.has(d.kind)){
  const shelves=$('#shelves'),t=heroItem?.isConnected&&shelves.contains(heroItem)?heroItem:shelves.querySelector('[data-kind="port"],[data-kind="game"],[data-kind="retro"]');
  if(t&&t!==el){heroFor(t,quiet);h.classList.add('cta-off');return}
 }else if(!detail&&el&&d.kind)heroItem=el;
 h.classList.remove('cta-off');h.classList.toggle('port-hero',d.kind==='port'||d.kind==='retro');
 const ae=document.activeElement,heroFocusSel=h.contains(ae)?(ae.dataset.act?'[data-act="'+ae.dataset.act+'"]':ae.classList.contains('cta-drop')?'.cta-drop':ae.classList.contains('cta2')?'.cta2':'.cta-main'):null;let ghost='',c=['#26262d','#151519'],cta='',cta2='',ctaCls='',ctaExtra=null,title='',meta='',desc='',sub='',chips='',media=null;
 const row=(cls,inner)=>`<p class="${cls}${inner?'':' ph'}">${inner||'&nbsp;'}</p>`;
 if(d.kind==='system'){const s=sysById(d.id),n=gameCount(s.id),fe=systemFrontends[s.id],ln=emulatorProfiles[s.id]||launchers[s.id];c=s.colors;ghost=s.short;
  title=`<img class="hl" src="${logoDataUri(s.logo)}" alt="${escapeHtml(s.name)}" onerror="heroLogoFallback(this)">`;
  meta=`<span>${escapeHtml(s.brand)} · ${escapeHtml(s.generation)}</span>`;desc=escapeHtml(s.desc);
  sub=n?(gamesBySystem.get(s.id)||[]).slice(0,3).map(x=>escapeHtml(x.title)).join(' · ')+(n>3?' · …':''):'';
  chips=`<b>${n?n+(n===1?' jogo seu':' jogos seus'):'Nenhum jogo seu ainda'}</b>${fe?`<b class="hot">${fe.label}</b>`:ln?'<b class="hot">✓ Emulador pronto</b>':'<b class="warn">Falta escolher o emulador · X</b>'}`;
  cta=fe?'Entrar no sistema':'Ver jogos';media={kind:'system',id:s.id}}
 else if(d.kind==='game'){const g=gameById.get(d.id);if(!g)return;const s=sysById(g.system);c=g.colors||s?.colors||c;ghost=s?.short||'';
  title=`<h1 class="sm">${escapeHtml(niceTitle(g.title))}</h1>`;
  /* ROM da sua pasta: o "gênero" guardado era o nome do emulador e o "ano" era "Biblioteca local" — mostra cada coisa no lugar certo */
  const rom=!g.portId&&(g.folderScan||g.bridgeLaunch)&&(g.year==='Biblioteca local'||/retroarch|emulador|pcsx|dolphin|duckstation|ppsspp|mame|biblioteca/i.test(g.genre||''));
  const emuName=rom?String(g.genre||'').replace(/^Biblioteca local$/,''):'',fmt=rom?String(g.format||String(g.fileName||'').split('.').pop()||'').toUpperCase():'';
  meta=`${s?`<img class="ml" src="${logoDataUri(s.logo)}" alt="" onerror="this.remove()">`:''}<span>${rom?escapeHtml(s?s.name:'Jogo local'):(s?'':'Local · ')+escapeHtml(g.genre||'Jogo')+(g.year?' · '+escapeHtml(g.year):'')}</span>`;
  desc=rom?(g.matched?'Nome oficial reconhecido':'Nome do arquivo')+(g.fileName?' · '+escapeHtml(g.fileName):''):s?`${escapeHtml(s.name)} · ${escapeHtml(s.brand)}`:'Jogo local';
  chips=`<b>${s?escapeHtml(s.short):'LOCAL'}</b>${rom&&emuName?'<b>🎮 '+escapeHtml(emuName)+'</b>':''}${rom&&fmt?'<b>'+escapeHtml(fmt)+'</b>':''}${!rom&&g.custom?'<b>Na sua biblioteca</b>':''}${window.HubExtras?HubExtras.heroChips(g):''}`;
  cta='▶  JOGAR';cta2='Opções';ctaCls='play';media={kind:'game',game:g}}
 else if(d.kind==='add'){const s=sysById(selectedSystem);c=s?.colors||c;ghost='+';title='<h1 class="sm">Adicionar jogos</h1>';
  desc=`Associe arquivos de jogo ao ${escapeHtml(s?.name||'sistema selecionado')}. Os arquivos não são enviados nem movidos.`;cta='Escolher arquivos'}
 else if(d.kind==='more'){const s=sysById(d.systemId);c=s?.colors||c;ghost=s?.short||'+';title='<h1 class="sm">Carregar mais jogos</h1>';meta=`<span>${escapeHtml(s?.name||'Biblioteca')}</span>`;desc='Os próximos jogos serão carregados somente quando você solicitar.';chips='<b>Carregamento sob demanda</b>';cta='Carregar mais';media=s?{kind:'system',id:s.id}:null}
 else if(d.kind==='emu'){const e=emulators.find(x=>x.id===d.id),n=Object.values(emulatorProfiles).filter(p=>p.emulatorId===e.id).length;ghost=e.mark;c=['#3a4a73','#171b2c'];
  title=`<h1 class="sm">${escapeHtml(e.name)}</h1>`;meta=`<span>${escapeHtml(e.tag)} · ${escapeHtml(e.kind)}</span>`;desc=escapeHtml(e.desc);
  chips=`<b>${n?`${n} vínculo(s)`:'Sem vínculo'}</b>`;cta='Configurar'}
 else if((d.kind==='libf'||d.kind==='homego')&&window.HubExtras){const x=HubExtras.libHero(d);c=x.colors||c;ghost=x.ghost||'';title=`<h1 class="sm">${escapeHtml(x.title)}</h1>`;meta=`<span>${escapeHtml(x.meta)}</span>`;desc=escapeHtml(x.desc);chips=x.chips||'';cta=x.cta;media=x.media||null}
 else if((d.kind==='port'||d.kind==='portadd')&&window.HubExtras){const x=HubExtras.portHero(d);c=x.colors||c;ghost=x.ghost||'';
  title=x.logo?`<img class="hl port-logo" src="${x.logo}" alt="${escapeHtml(x.title)}" onerror="heroLogoFallback(this)">`:`<h1 class="sm">${escapeHtml(x.title)}</h1>`;
  meta=x.metaHtml||`<span>${escapeHtml(x.meta||'')}</span>`;desc=x.descHtml||escapeHtml(x.desc||'');sub=x.sub?escapeHtml(x.sub):'';chips=x.chips;cta=x.cta;cta2=x.cta2||'';ctaCls=x.ctaCls||'';ctaExtra={installed:x.installed,libId:x.libId,nv:x.nv};media=x.media||null}
 else if((d.kind==='retro'||d.kind==='retroadd')&&window.HubRetro){const x=HubRetro.hero(d);c=x.colors||c;ghost=x.ghost||'';
  title=x.logo?`<img class="hl port-logo" src="${x.logo}" alt="${escapeHtml(x.title)}" onerror="heroLogoFallback(this)">`:`<h1 class="sm">${escapeHtml(x.title)}</h1>`;
  meta=x.metaHtml||`<span>${escapeHtml(x.meta||'')}</span>`;desc=x.descHtml||escapeHtml(x.desc||'');sub=x.sub?escapeHtml(x.sub):'';chips=x.chips||'';cta=x.cta;ctaCls=x.ctaCls||'';ctaExtra={libId:x.libId};media=x.media||null}
 else{title='<h1 class="sm"><img src="assets/brand/mimic-nome-branco.svg" alt="mimic" style="height:1em;width:auto;display:block"></h1>';desc='Use o direcional ou as setas para navegar.'}
 if(d.kind==='port'&&ctaExtra?.nv>1)chips+=`<b>⧉ ${ctaExtra.nv} versões</b>`;
 h.innerHTML=`<div class="h-title">${title}</div>${row('meta',meta)}${row('desc',desc)}${row('desc sub',sub)}<p class="chips${chips?'':' ph'}">${chips||'<b>&nbsp;</b>'}</p>`+(PIN_KINDS.has(d.kind)&&cta?steamCtaRow(d,cta,ctaCls,ctaExtra):cta&&cta2?`<div class="cta-row"><button type="button" class="cta cta-main ${ctaCls}" ${PIN_KINDS.has(d.kind)?'data-nav="1"':'tabindex="-1"'}>${glyph('a')}<span>${escapeHtml(cta)}</span></button><button type="button" class="cta cta2" ${PIN_KINDS.has(d.kind)?'data-nav="1"':'tabindex="-1"'}>${glyph('x')}<span>${escapeHtml(cta2)}</span></button></div>`
   :cta?`<div class="cta-row steam"><div class="split"><button type="button" class="cta cta-main install" tabindex="-1"><span>${cta}</span></button></div></div>`:'<div class="cta-slot" aria-hidden="true"></div>');
 const b2=h.querySelector('.cta2');if(b2)b2.onclick=()=>{if(d.kind==='port'&&window.HubExtras)HubExtras.openVersionMenu(d.id);else if(d.kind==='game')openGameActions(d.id)};wireSteamCta(h,d,el,ctaExtra,detail);
 h.querySelectorAll('.meta,.desc,h1').forEach(n=>{if(n.textContent.trim())n.title=n.textContent.trim()});
 if(heroFocusSel)h.querySelector(heroFocusSel)?.focus({preventScroll:true});   /* o foco no Instalar/Cancelar não se perde quando o painel se atualiza */
 if(detail){
  heroFitTitle(h);
  const main=h.querySelector('.cta-main');
  if(main){main.disabled=!!detail.disabled;main.onclick=detail.primary;}
  return main;
 }
 h.dataset.ghost=ghost;if(!quiet){pulse(h,'sw');colorize($('#app'),c)}heroFitTitle();if(!quiet)heroMedia(media);if(!quiet)hubAudioMood(media?.kind==='system'?sysById(media.id):media?.kind==='game'?sysById(media.game.system):media?.kind==='art'?sysById(media.system):null);
 const b=h.querySelector('.cta');if(b)b.onclick=()=>{
  if(d.kind==='system'){
   const s=sysById(d.id);if(!s)return;
   if(window.HubRetro&&HubRetro.openSystem(s.id))return;
   if(systemFrontends[s.id])openSystem(s,lastEl?.dataset.id===s.id?lastEl:null);
   else{closeSearch();selectedSystem=s.id;switchTab('games')}
  }else if(d.kind==='game'){const g=gameById.get(d.id);if(g)launchGame(g,pinnedPortEl()||lastEl)}
  else if(d.kind==='add')openPicker();
  else if(d.kind==='more')lastEl?.click();
  else if(d.kind==='emu')openEmulatorConfig(d.id);
  else if(d.kind==='port'&&window.HubExtras)HubExtras.portPrimary(d.id);
  else if((d.kind==='retro'||d.kind==='retroadd')&&window.HubRetro)HubRetro.heroClick(d);
  else if(d.kind==='portadd'||d.kind==='libf'||d.kind==='homego')lastEl?.click();
 }}

function openSystem(s,b){
 if(window.HubRetro&&HubRetro.openSystem(s.id))return;   /* console com catálogo: abre a aba Emulação só com os jogos dele */
 if(s.id==='ps1'&&!b?.closest?.('#search')&&b?.offsetParent){openPS1(b);return}
 if(s.id==='ps2'||s.id==='ps3'){
  if(b?.closest('#search')||!b?.offsetParent){closeSearch();if(tab!=='systems'){selectedSystem='all';switchTab('systems')}
   b=$(`#shelves [data-system-id="${s.id}"]`);b&&alignShelf(b,'instant')}
  (s.id==='ps3'?openPS3:openPS2)(b||document.body);return}
 closeSearch();selectedSystem=s.id;switchTab('games')}
function availableLaunchOptions(game){
 const options=[...(Array.isArray(game.launchOptions)?game.launchOptions:[])]; if(game.standaloneExe)options.push({id:'port',label:'Executável do port',kind:'app',path:game.standaloneExe});if(game.shortcutPath)options.push({id:'shortcut',label:'Atalho do Windows',kind:'shortcut',path:game.shortcutPath});
 const profile=emulatorProfiles[game.system];
 if(profile?.exePath&&game.folderPath&&!game.installOnly)options.push({id:'emulator',label:emulators.find(e=>e.id===profile.emulatorId)?.name||'Emulador configurado',kind:'emulator'});
 if(launchers[game.system])options.push({id:'runtime',label:'Programa próprio deste console',kind:'url',url:launchers[game.system]});
 if(game.system==='ps2')options.push({id:'tower-ps2',label:'Abrir pelo menu do PS2 (Torre Azul)',kind:'frontend'});
 if(game.system==='ps3'&&systemFrontends.ps3)options.push({id:'xmb-ps3',label:'Abrir pelo menu do PS3 (XMB)',kind:'frontend'});
 return options.filter((o,i,a)=>a.findIndex(x=>x.id===o.id)===i);
}
function chooseLaunchOption(game,options){
 $('#launchChoiceHelp').textContent=`${game.title}: selecione como deseja iniciar.`;const box=$('#launchChoiceOptions');box.innerHTML='';
 for(const option of options){const b=mk('button','secondary',escapeHtml(option.label));b.type='button';b.onclick=()=>{ $('#launchChoiceModal').classList.remove('open');runLaunchOption(game,option)};box.append(b)}
 $('#cancelLaunchChoice').onclick=()=>$('#launchChoiceModal').classList.remove('open');$('#launchChoiceModal').classList.add('open');box.querySelector('button')?.focus();
}
function runLaunchOption(game,option,el){
 if(option.kind==='rport'){window.HubExtras?HubExtras.launchPort(game,option.portId):toast('Central de Ports indisponível.');return}
 if(option.kind==='shortcut'){bridgeRequest('/launch-shortcut',{path:option.path,root:game.folderRoot||game.gameRoot,gameId:game.id,title:game.title}).then(()=>toast('Abrindo '+game.title+'.')).catch(err=>toast('Não foi possível abrir o atalho: '+err.message));return}if(option.kind==='app'){bridgeRequest('/launch-app',{path:option.path,gameId:game.id,title:game.title}).then(()=>toast(`Abrindo ${game.title}.`)).catch(err=>toast(`Não foi possível abrir o executável: ${err.message}`));return}
 if(option.kind==='url'){let url=option.url;if(!/^https?:\/\//i.test(url)&&!/^([.]\/|\.\.\/|\/)/.test(url))url='./'+url;window.open(url,'_blank','noopener');return}
 if(option.kind==='frontend'){(game.system==='ps3'?openPS3:openPS2)(el||lastEl||document.body);return}
 if(option.kind==='emulator'){return launchInConfiguredEmulator(game)}
}
/* Jogos escaneados guardam o caminho completo do arquivo: usam /launch-file (caminho relativo usa /launch) */
function launchRoute(game){return game.absolutePath||/^([a-zA-Z]:[\\/]|\\\\)/.test(String(game.folderPath||''))?'/launch-file':'/launch'}
function launchGame(game,el){
 if(game.pcStore&&window.Integracoes)return Integracoes.launchPc(game);   /* jogo de PC: abre pela própria loja */
 const options=availableLaunchOptions(game);if(options.length>1)return chooseLaunchOption(game,options);
 if(options.length===1&&(options[0].kind==='app'||options[0].kind==='rport'))return runLaunchOption(game,options[0],el);
 if(game.shortcutPath){runLaunchOption(game,{kind:'shortcut',path:game.shortcutPath},el);return}
 if(game.installOnly){return toast(`${game.format} precisa ser instalado ou importado pelo próprio emulador antes de iniciar.`)}
 if(options.length===1&&options[0].kind==='emulator')return runLaunchOption(game,options[0],el);
 if(game.bridgeLaunch&&game.absolutePath&&!emulatorProfiles[game.system]?.exePath){const compatible=emulators.find(e=>e.platforms.includes(game.system));if(compatible)openEmulatorConfig(compatible.id);return toast('Escolha o emulador deste sistema e informe o executável dele para iniciar o jogo.')}
 if(game.bridgeLaunch){return launchInConfiguredEmulator(game)}
 if(game.folderScan){return toast('Jogo catalogado. Para jogar, escolha o emulador e a pasta de jogos deste console em Configurações › Emuladores.')}
 if(game.system==='ps2'||game.system==='ps3'){(game.system==='ps3'?openPS3:openPS2)(el||document.body);return}
 const profile=emulatorProfiles[game.system],url=profile?.url||launchers[game.system],sn=sysById(game.system)?.name;
 if(url){let t=url;if(!/^https?:\/\//i.test(t)&&!/^(\.\/|\.\.\/|\/)/.test(t))t='./'+t;window.open(t,'_blank','noopener');
  const em=emulators.find(e=>e.id===profile?.emulatorId);
  toast(profile?`Abrindo ${em?.name||'runtime'} para ${sn}. O runtime precisa receber o jogo selecionado.`:`Abrindo o inicializador de ${sn}. O jogo precisa estar integrado ao runtime.`)}
 else toast(`${sn} ainda não tem inicializador. Configure um emulador ou runtime (botão ⚙).`)}