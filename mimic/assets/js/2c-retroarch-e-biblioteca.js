/* mimic — RetroArch (núcleos), assistente de biblioteca, correção manual de nome e capa. (antes parte do 2-hub.js; os arquivos 2a..2d rodam em sequência e dividem o mesmo escopo global) */
/* ===== RetroArch: escolha de núcleo, preferência por jogo e diagnóstico ===== */
const CORE_PREF_KEY='arcade_core_per_game_v1';
function loadCorePrefs(){try{return JSON.parse(localStorage.getItem(CORE_PREF_KEY)||'{}')}catch{return {}}}
function coreGameKey(game){return String(game.system||'')+'|'+ovKey(game.folderPath||game.id||'')}
function launchInConfiguredEmulator(game){
 if(emulatorProfiles[game.system]?.emulatorId==='retroarch'&&game.folderPath)return chooseRetroCore(game,false);
 return bridgeRequest(launchRoute(game),{system:game.system,path:game.folderPath,gameId:game.id,title:game.title})
  .then(()=>toast(`Abrindo ${game.title} no emulador configurado.`))
  .catch(err=>toast(`Não foi possível iniciar o jogo: ${err.message}`));
}
let corePickGame=null, coreAvailable=[], corePickBusy=false;
function closeCorePicker(){if(corePickBusy)return;$('#coreChoiceModal').classList.remove('open');corePickGame=null}
$('#cancelCoreChoice').addEventListener('click',closeCorePicker);
$('#coreChoiceModal').addEventListener('click',e=>{if(e.target.id==='coreChoiceModal')closeCorePicker()});
async function chooseRetroCore(game,force){
 if(!game?.folderPath)return toast('Este jogo ainda não possui um arquivo local configurado.');
 corePickGame=game;
 const modal=$('#coreChoiceModal'),list=$('#coreChoiceOptions'),status=$('#coreChoiceStatus');
 $('#coreChoiceTitle').textContent='Núcleo RetroArch · '+game.title;
 $('#coreChoiceHelp').textContent='Mostrando os núcleos realmente instalados. Compatibilidade indicada é estimativa, não garantia.';
 $('#coreChoiceRemember').checked=false;$('#coreChoiceDiagnostic').checked=false;
 list.innerHTML='';status.textContent='Verificando núcleos instalados…';modal.classList.add('open');
 try{
  const ext=String(game.folderPath).split(/[.]/).pop().toLowerCase();
  const found=await bridgeRequest('/retroarch/cores',{system:game.system,extension:ext});
  if(corePickGame!==game)return;
  coreAvailable=Array.isArray(found.cores)?found.cores:[];
  const rec=force?'':await recommendedCoreFor(game);if(corePickGame!==game)return;
  if(!coreAvailable.length&&(force||!rec||!emulatorProfiles[game.system]?.exePath)){status.textContent='Nenhum núcleo .dll encontrado. Instale pelo RetroArch em Atualizador online > Baixar núcleo, depois tente novamente.';return}
  const prefs=loadCorePrefs(),saved=prefs[coreGameKey(game)];
  if(!force&&saved&&coreAvailable.some(c=>c.id===saved)){
   modal.classList.remove('open');await startRetroCore(game,saved,false,true);return;
  }
  /* Jogar: abre direto pelo núcleo recomendado (o mesmo da importação); se não estiver instalado, baixa e abre.
     A lista só aparece quando o jogador pede (Opções do jogo > Núcleo) ou se o recomendado não der certo. */
  if(!force){
   if(rec){
    if(coreAvailable.some(c=>c.id===rec)){modal.classList.remove('open');await startRetroCore(game,rec,false,true);return}
    const exe=emulatorProfiles[game.system]?.exePath;
    if(exe){status.textContent='Baixando o núcleo '+(CORE_NAMES[rec]||rec)+' (recomendado)…';
     try{await bridgeRequest('/emus/install-core',{exe,system:game.system,core:rec});if(corePickGame!==game)return;
      toast('Núcleo '+(CORE_NAMES[rec]||rec)+' instalado.');modal.classList.remove('open');await startRetroCore(game,rec,false,true);return}
     catch(e){status.textContent='Não consegui baixar o '+(CORE_NAMES[rec]||rec)+': '+e.message+' Escolha um núcleo instalado.'}}
   }
  }else $('#coreChoiceRemember').checked=true;   /* escolhido pelo jogador nas opções: passa a valer para este jogo */
  if(!status.textContent.startsWith('Não consegui'))status.textContent=`${coreAvailable.length} núcleo(s) instalado(s). Escolha um para esta partida.`;
  renderCoreList(game);
 }catch(err){status.textContent='Não foi possível consultar o RetroArch: '+err.message}
}
/* Núcleo recomendado para um jogo: o escolhido na importação da biblioteca (por sistema); sem isso, a escolha
   inteligente pelo sistema e pelo nome das pastas do jogo (ex.: "CPS2 ROMs" → FinalBurn Neo, "MAME 2003" → MAME 2003-Plus). */
async function recommendedCoreFor(game){
 if(!game||!(LIB_CORES[game.system]||[]).length)return'';
 const norm=s=>String(s||'').replaceAll('/','\\').toLowerCase(),p=norm(game.folderPath),under=f=>p.startsWith(norm(f.path).replace(/\\?$/,'\\'));
 const libs=libList();
 for(const l of libs){if(!(l.folders||[]).some(under))continue;
  if(l.cores&&l.cores[game.system])return l.cores[game.system];
  /* biblioteca importada antes da escolha de núcleo: lê as pastas (e o .dat) uma vez e guarda a escolha */
  try{const r=await bridgeRequest('/library/inspect',{path:l.root});const f=(r.folders||[]).filter(under).sort((a,b)=>norm(b.path).length-norm(a.path).length)[0];
   if(f){const c=libIdealCore({system:game.system,name:f.name,datName:f.datName||''}).core;
    if(c){l.cores=Object.assign({},l.cores||{});l.cores[game.system]=c;libStore(libs);return c}}}catch{}
 }
 const dirs=p.split('\\').slice(-4,-1).join(' ');
 return libIdealCore({system:game.system,name:dirs,datName:''}).core||'';
}
function renderCoreList(game){
 const list=$('#coreChoiceOptions'),recommended=LIB_CORES[game.system]||[];
 const items=coreAvailable.slice().sort((a,b)=>{
  const score=x=>(recommended.includes(x.id)?4:0)+(x.matchesExtension?2:0)+(x.hasInfo?1:0);
  return score(b)-score(a)||String(a.name).localeCompare(String(b.name));
 });
 list.innerHTML='';
 for(const core of items){
  const recommendedCore=recommended.includes(core.id);
  const isLikely=core.matchesExtension!==false;
  const label=core.name||core.id;
  const note=recommendedCore&&isLikely?'Sugerido para este sistema':isLikely?'Instalado · compatibilidade não confirmada':'Extensão não listada no núcleo';
  const btn=mk('button','secondary','<b>'+escapeHtml(label)+'</b> <small style="display:block;opacity:.75">'+escapeHtml(note)+'</small>');
  btn.type='button';btn.style.textAlign='left';btn.style.whiteSpace='normal';btn.dataset.core=core.id;
  btn.onclick=()=>startRetroCore(game,core.id,$('#coreChoiceDiagnostic').checked,false);
  list.appendChild(btn);
 }
 list.querySelector('button')?.focus();
}
function setCorePickerBusy(busy){corePickBusy=busy;$('#coreChoiceOptions').querySelectorAll('button').forEach(b=>b.disabled=busy);$('#cancelCoreChoice').disabled=busy}
async function startRetroCore(game,core,diagnostic,fromSaved){
 const status=$('#coreChoiceStatus');
 if(corePickBusy)return;
 setCorePickerBusy(true);status.textContent='Iniciando RetroArch com '+core+'…';
 const remember=!fromSaved&&$('#coreChoiceRemember').checked;
 try{
  const result=await bridgeRequest(launchRoute(game),{system:game.system,path:game.folderPath,core,diagnostic:!!diagnostic,gameId:game.id,title:game.title});
  $('#coreChoiceModal').classList.remove('open');
  toast('Iniciando '+game.title+' com '+core+'…');
  const id=result.launchId;
  if(!id){setCorePickerBusy(false);return}
  // O encerramento rápido é suspeito, mas não prova incompatibilidade do núcleo.
  let state=null;
  for(let i=0;i<9;i++){
   await new Promise(r=>setTimeout(r,900));
   try{state=await bridgeRequest('/retroarch/launch-status',{id})}catch{break}
   if(!state.running)break;
  }
  if(state&&!state.running&&state.rapidExit){
   const prefs=loadCorePrefs();delete prefs[coreGameKey(game)];localStorage.setItem(CORE_PREF_KEY,JSON.stringify(prefs));
   const msg=state.exitCode!==0?'O RetroArch encerrou com código '+state.exitCode+'.':'O RetroArch encerrou poucos segundos após abrir.';
   $('#coreChoiceTitle').textContent='Falha ou encerramento rápido · '+game.title;
   $('#coreChoiceHelp').textContent='Não é possível concluir que o núcleo é incompatível só pelo encerramento. Pode faltar BIOS, haver ROM danificada ou configuração incorreta.';
   status.textContent=msg+(state.hint?' '+state.hint:'')+' Você pode tentar outro núcleo.';
   $('#coreChoiceDiagnostic').checked=true;
   // Não salvamos automaticamente uma escolha que parece ter falhado.
   renderCoreList(game);$('#coreChoiceModal').classList.add('open');
  }else if(state?.running){
   if(remember){const prefs=loadCorePrefs();prefs[coreGameKey(game)]=core;localStorage.setItem(CORE_PREF_KEY,JSON.stringify(prefs))}
  }else if(state&&!state.running){
   // Encerramento após a janela de observação: nenhuma suposição sobre erro.
   if(remember){const prefs=loadCorePrefs();prefs[coreGameKey(game)]=core;localStorage.setItem(CORE_PREF_KEY,JSON.stringify(prefs))}
  }
 }catch(err){
  status.textContent='Não foi possível abrir com '+core+': '+err.message+' Escolha outro núcleo.';
  $('#coreChoiceModal').classList.add('open');renderCoreList(game);
 }finally{setCorePickerBusy(false)}
}
$('#gameCoreAction').addEventListener('click',()=>{
 const game=gameById.get(gameActionTargetId);$('#gameActionsModal').classList.remove('open');gameActionTargetId=null;
 if(game)chooseRetroCore(game,true);
});
function removeGame(id){
 const g=gameById.get(id);if(!g||!g.custom)return toast('Jogos de demonstração não podem ser removidos.');
 customGames=customGames.filter(x=>x.id!==id);delete gameLaunchOptions[id];localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));localStorage.setItem('arcade_game_launch_options',JSON.stringify(gameLaunchOptions));rebuildGames();renderMain();toast('Jogo removido da biblioteca. O arquivo continua no computador.')}
let gameActionTargetId=null;
function openGameActions(id){const game=gameById.get(id);if(!game?.custom)return;gameActionTargetId=id;$('#gameActionsTitle').textContent=game.title;$('#gameCoreAction').hidden=!(emulatorProfiles[game.system]?.emulatorId==='retroarch'&&game.folderPath);const lib=!!game.libraryId&&!game.portId;   /* port: o nome vem do catálogo, não se corrige aqui */$('#deleteGameAction').hidden=!!game.portId;   /* port sai pela 🗑 (desinstalar); daqui voltaria sozinho */$('#gameEditBox').hidden=!lib;$('#gameEditSave').hidden=!lib;$('#gameEditTitle').value=game.title||'';if(lib){$('#gameEditResults').innerHTML='';$('#gameEditStatus').textContent=''}if(window.HubExtras)HubExtras.onGameActions(game);$('#gameActionsModal').classList.add('open');$('#cancelGameActions').focus()}
$('#cancelGameActions').addEventListener('click',()=>{$('#gameActionsModal').classList.remove('open');gameActionTargetId=null});
$('#deleteGameAction').addEventListener('click',()=>{const id=gameActionTargetId;$('#gameActionsModal').classList.remove('open');gameActionTargetId=null;if(id)removeGame(id)});
$('#gameActionsModal').addEventListener('click',e=>{if(e.target.id==='gameActionsModal'){$('#gameActionsModal').classList.remove('open');gameActionTargetId=null}});
function emulatorSystemNames(emu){return(emu?.platforms||[]).map(id=>sysById(id)?.name).filter(Boolean)}
function systemsSummary(emu){const n=emulatorSystemNames(emu);if(!n.length)return'';return'Sistemas deste emulador: '+n.slice(0,6).join(' · ')+(n.length>6?' · e mais '+(n.length-6):'')+'.'}
function addEmulatorInfo(){
 const id=$('#addEmulatorSelect').value,emu=emulators.find(e=>e.id===id);if(!emu)return;
 const ready=emu.platforms.some(p=>emulatorProfiles[p]?.emulatorId===id&&emulatorProfiles[p].exePath);
 $('#addEmulatorSystems').textContent=systemsSummary(emu);
 const st=$('#addEmulatorState');st.textContent=ready?'✓ Programa do emulador configurado: os jogos abrem direto nele.':'Programa do emulador ainda não configurado. Você pode adicionar os jogos agora e configurar depois.';st.style.color=ready?'#9fffc6':'#ffd27a'}
function setAddMode(mode){
 const emulator=mode==='emulator';$('#addRomPanel').hidden=emulator;$('#addEmulatorPanel').hidden=!emulator;
 $$('#addModeTabs [data-add-mode]').forEach(button=>{const active=button.dataset.addMode===mode;button.classList.toggle('on',active);button.setAttribute('aria-selected',String(active))});
 $('#addStatus').textContent=emulator?'O mimic lê as subpastas e coloca cada jogo no sistema certo.':'Para jogos soltos: escolha o sistema e depois a pasta, os arquivos ou o executável.';
 if(emulator)addEmulatorInfo();
}
function saveAddedGames(added,platform){const ids=new Set(customGames.map(game=>game.id)),paths=new Set(customGames.map(game=>String(game.standaloneExe||'').replaceAll('/','\\').toLowerCase()).filter(Boolean)),unique=added.filter(game=>{const path=String(game.standaloneExe||'').replaceAll('/','\\').toLowerCase();if(ids.has(game.id)||(path&&paths.has(path)))return false;ids.add(game.id);if(path)paths.add(path);return true});if(!unique.length)return toast('Esse jogo ou executável já está na biblioteca.');customGames=[...customGames,...unique];try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch(err){customGames=customGames.filter(g=>!unique.some(a=>a.id===g.id));return toast('Não foi possível salvar todos os jogos neste navegador.')}rebuildGames();selectedSystem=platform;tab='games';$('#addModal').classList.remove('open');renderMain();toast(`${unique.length} jogo(s) adicionado(s) a ${sysById(platform)?.name||platform}.`)}
async function scanEmulatorFolderFromAdd(){
 const emulatorId=$('#addEmulatorSelect').value,emu=emulators.find(e=>e.id===emulatorId),status=$('#addStatus'),button=$('#addEmulatorFolderButton');
 const platforms=(emu?.platforms||[]).filter(id=>(ROM_FORMATS[emulatorId]?.[id]||[]).length);
 if(!platforms.length)return toast('Este emulador não tem formatos cadastrados.');
 button.disabled=true;status.textContent='Abrindo o seletor de pasta do Windows…';
 try{
  const picked=await bridgeRequest('/pick',{kind:'folder'});if(!picked.path){status.textContent='Seleção cancelada.';return}
  status.textContent='Examinando a pasta e distribuindo os jogos por sistema…';
  const extensions=[...new Set([...platforms.flatMap(id=>ROM_FORMATS[emulatorId][id]),'lnk'])];
  const result=await bridgeRequest('/scan-folder',{system:platforms[0],path:picked.path,extensions});
  const groups=classifyEmulatorFolder(result.games||[],picked.path,emulatorId,platforms),rootName=String(picked.path).split(/[\\/]/).pop().toLowerCase(),previousById=new Map(customGames.map(game=>[game.id,game]));
  for(const id of platforms){const profile=emulatorProfiles[id]?.emulatorId===emulatorId?emulatorProfiles[id]:{};emulatorProfiles[id]={...profile,emulatorId,gameRoot:picked.path};customGames=customGames.filter(g=>!(g.folderScan&&g.system===id&&(g.emulatorId===emulatorId||g.gameRoot===picked.path||g.folderRoot===picked.path||String(g.folderName||'').toLowerCase()===rootName||g.folderName===picked.path)));customGames.push(...mergeScannedMetadata(groups[id]||[],previousById))}
  rebuildGames();try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles))}catch(err){console.error(err);throw new Error('A biblioteca ultrapassou o espaço disponível neste navegador.')}
  $('#addModal').classList.remove('open');selectedSystem='all';tab='games';renderMain();renderDashboard();toast(groups._count+' jogo(s) distribuídos entre '+platforms.length+' sistemas de '+emu.name+'.');
 }catch(err){status.textContent=err.message;toast('Não foi possível escanear a pasta: '+err.message)}
 finally{button.disabled=false}
}
async function chooseLocalPath(kind){const platform=$('#addSystemSelect').value,system=sysById(platform),status=$('#addStatus'),buttons=[$('#addFolderButton'),$('#addFilesButton'),$('#addExecutableButton')];buttons.forEach(b=>b.disabled=true);status.textContent='Abrindo o seletor do Windows…';
 try{const picked=await bridgeRequest('/pick',{kind});if(!picked.path){status.textContent='Seleção cancelada.';return}
  if(kind==='app'){
    const base=picked.path.split(/[\\/]/).pop(),title=base.replace(/\.exe$/i,'').replace(/[._-]+/g,' ').trim(),key=value=>String(value).normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/[^a-z0-9]/g,''),pathKey=value=>String(value||'').replaceAll('/','\\').toLowerCase(),isTwinsanity=key(title)==='twinsanityevolved',displayTitle=isTwinsanity?'Crash Twinsanity':title,targetPlatform=isTwinsanity?'ps2':platform,canonical=key(displayTitle),path=pathKey(picked.path);
   const attached=gameByLaunchPath.get(path)||null;
   if(attached){$('#addModal').classList.remove('open');return toast(`Esse executável já está na biblioteca em “${attached.title}”.`)}
    const existing=(gamesBySystem.get(targetPlatform)||[]).find(g=>key(g.title)===canonical||key(g.title)===key(title)),option={id:'port_'+simpleHash(path),label:'Port nativo: '+base,kind:'app',path:picked.path};
    if(existing){const options=[...(existing.launchOptions||[]),...(gameLaunchOptions[existing.id]||[])],samePort=pathKey(existing.standaloneExe)===path||options.some(o=>pathKey(o.path)===path||key(String(o.path||'').split(/[\\/]/).pop().replace(/\.exe$/i,''))===key(title));if(samePort){$('#addModal').classList.remove('open');return toast(`O port “${title}” já está associado a ${existing.title}.`)}gameLaunchOptions[existing.id]=[...(gameLaunchOptions[existing.id]||[]),option];try{localStorage.setItem('arcade_game_launch_options',JSON.stringify(gameLaunchOptions))}catch{}rebuildGames();$('#addModal').classList.remove('open');selectedSystem=targetPlatform;renderMain();toast(`Port adicionado como opção para ${existing.title}.`);return}
    const game={id:'port_'+targetPlatform+'_'+simpleHash(path),system:targetPlatform,title:displayTitle,genre:'Port para Windows',year:'Executável local',symbol:'🖥️',colors:sysById(targetPlatform)?.colors||system?.colors||['#425c86','#17243e'],standaloneExe:picked.path,custom:true,...(isTwinsanity?{coverSerial:'SLUS-20909',coverCacheKey:'xlenore|ps2|SLUS-20909',coverUrl:'https://raw.githubusercontent.com/xlenore/ps2-covers/main/covers/default/SLUS-20909.jpg'}:{})};saveAddedGames([game],targetPlatform);return
  }
  const extensions=[...new Set(Object.values(ROM_FORMATS).flatMap(perSystem=>perSystem[platform]||[]))];const route=kind==='folder'?'/scan-folder':'/scan-file',result=await bridgeRequest(route,{system:platform,path:picked.path,extensions});const added=(result.games||[]).map(g=>({id:'local_'+platform+'_'+simpleHash(g.path.toLowerCase()),system:platform,title:g.title,genre:'Arquivo local',year:'Biblioteca local',symbol:'🎮',colors:system?.colors||['#425c86','#17243e'],fileName:g.path.split(/[\\/]/).pop(),folderPath:g.path,absolutePath:true,format:g.format,folderScan:true,bridgeLaunch:true,custom:true}));saveAddedGames(added,platform);
 }catch(err){const detail=/failed to fetch|networkerror|load failed/i.test(err.message)?'O mimic não respondeu. Feche e abra de novo pelo mimic.exe.':err.message;status.textContent=detail;toast(`Não foi possível abrir o seletor: ${detail}`)}finally{buttons.forEach(b=>b.disabled=false)}
}
$$('#addModeTabs [data-add-mode]').forEach(button=>button.addEventListener('click',()=>setAddMode(button.dataset.addMode)));
$('#addEmulatorFolderButton').addEventListener('click',scanEmulatorFolderFromAdd);
$('#addEmulatorConfigureButton').addEventListener('click',()=>{const id=$('#addEmulatorSelect').value;$('#addModal').classList.remove('open');openEmulatorConfig(id)});$('#addFolderButton').addEventListener('click',()=>chooseLocalPath('folder'));
$('#addFilesButton').addEventListener('click',()=>chooseLocalPath('file'));
$('#addExecutableButton').addEventListener('click',()=>chooseLocalPath('app'));
$('#cancelAdd').addEventListener('click',()=>$('#addModal').classList.remove('open'));
$('#addModal').addEventListener('click',e=>{if(e.target.id==='addModal')$('#addModal').classList.remove('open')});
function renderEmulators(){if(tab==='emus')renderMain({kind:'emu',id:lastEl?.dataset.id})}
function renderDashboard(){heroFor(lastEl?.isConnected&&lastEl.dataset.kind?lastEl:null)}
function refreshFormatGuide(){
 const emulatorId=$('#emulatorSelect').value,platform=selectedLibraryPlatform(),formats=ROM_FORMATS[emulatorId]?.[platform]||[];
 const notes=[];if(['cue','m3u'].some(x=>formats.includes(x)))notes.push('Mantenha os discos/arquivos relacionados na mesma pasta.');
 if(formats.includes('zip')||formats.includes('7z'))notes.push('O hub analisa o conteúdo de ZIP; com 7-Zip instalado, pode extrair um único jogo ao iniciar. Arquivos CUE/M3U multi-faixa precisam permanecer juntos.');
 if(formats.includes('pkg')||formats.includes('cia'))notes.push('Pacotes precisam ser instalados/importados no emulador.');
 if(platform==='ps2')notes.push('PS2 aceita ISO, CHD, CSO e ELF; CUE/BIN não é aceito pelo PCSX2.');
 if(platform==='ps3')notes.push('PS3: pastas de disco com PS3_GAME/USRDIR/EBOOT.BIN; PKG deve ser instalado e alguns pacotes dependem de RAP/EDAT.');
 if(platform==='psp')notes.push('CHD de PSP precisa ter sido criado no modo DVD compatível com PPSSPP.');
 if(platform==='gamecube'||platform==='wii')notes.push('Dolphin reconhece ISO/GCM, GCZ, CISO, WBFS, WIA e RVZ.');
 $('#emulatorFormatGuide').textContent=formats.length?`Formatos reconhecidos: ${formats.map(x=>'.'+x.toUpperCase()).join(', ')}. ${notes.join(' ')}`:'Nenhuma regra de formato cadastrada para esta combinação.';
}
function defaultLaunchArgs(emulatorId,platformId){
 const retroCores={nes:'nestopia_libretro.dll',snes:'snes9x_libretro.dll',n64:'mupen64plus_next_libretro.dll',gameboy:'gambatte_libretro.dll',gbc:'gambatte_libretro.dll',gba:'mgba_libretro.dll',nds:'melondsds_libretro.dll',genesis:'genesis_plus_gx_libretro.dll',mastersystem:'genesis_plus_gx_libretro.dll',gamegear:'genesis_plus_gx_libretro.dll',segacd:'genesis_plus_gx_libretro.dll',ps1:'swanstation_libretro.dll',arcade:'fbneo_libretro.dll',mame:'mame_libretro.dll',neogeo:'fbneo_libretro.dll',atari2600:'stella_libretro.dll',atari7800:'prosystem_libretro.dll',sega32x:'picodrive_libretro.dll',pcengine:'mednafen_pce_fast_libretro.dll',lynx:'handy_libretro.dll',virtualboy:'mednafen_vb_libretro.dll',neogeopocket:'mednafen_ngp_libretro.dll',neogeopocketcolor:'mednafen_ngp_libretro.dll',wonderswan:'mednafen_wswan_libretro.dll',wonderswancolor:'mednafen_wswan_libretro.dll'};
 if(emulatorId==='retroarch'&&retroCores[platformId])return '-L "{emulatorDir}\\cores\\'+retroCores[platformId]+'" {game}';
 return({rpcs3:'{game}',pcsx2:'-fullscreen -batch -- {game}',duckstation:'-batch -fullscreen -- {game}',ppsspp:'--fullscreen {game}',vita3k:'{game}',xenia:'{game}',xemu:'-dvd_path {game}',dolphin:'-b -e {game}',cemu:'-g {game} -f',melonds:'-f {game}',azahar:'{game}',retroarch:'{game}',mame:'{game}',flycast:'{game}',mgba:'{game}',snes9x:'{game}',genesisplus:'-L "{emulatorDir}\\cores\\genesis_plus_gx_libretro.dll" {game}'})[emulatorId]||'{game}'
}
/* A sessão muda a cada abertura do mimic.exe: a da execução anterior só gerava "401" e uma 2ª tentativa.
   Na primeira chamada desta página busca a sessão atual (uma vez só, compartilhada entre os pedidos). */
let bridgeSessionReq=null;
async function getBridgeToken(force=false){
 let token=localStorage.getItem('arcade_local_bridge_token')||$('#localBridgeToken')?.value.trim()||'';
 if(!bridgeSessionReq&&!force){bridgeSessionReq=getBridgeToken(true).catch(e=>{bridgeSessionReq=null;throw e})}
 if(!force)return bridgeSessionReq?await bridgeSessionReq.catch(()=>token):token;
 let response;try{response=await fetch('http://127.0.0.1:47831/session')}catch{throw new Error('O mimic não respondeu. Feche e abra de novo pelo mimic.exe.')}
 if(!response.ok)throw new Error('Não consegui falar com o mimic. Feche e abra de novo pelo mimic.exe.');
 const session=await response.json();token=String(session.token||'');if(!token)throw new Error('O mimic não respondeu direito. Feche e abra de novo.');
 localStorage.setItem('arcade_local_bridge_token',token);const input=$('#localBridgeToken');if(input)input.value=token;
 bridgeSessionReq=Promise.resolve(token);return token;
}
async function bridgeRequest(route,data){
 let token=await getBridgeToken();
 const send=()=>fetch('http://127.0.0.1:47831'+route,{method:'POST',headers:{'Content-Type':'application/json','X-Arcade-Token':token},body:JSON.stringify(data)});
 let response=await send();if(response.status===401){token=await getBridgeToken(true);response=await send()}
 const result=await response.json().catch(()=>({error:'Resposta inesperada do mimic. Tente de novo.'}));
 if(!response.ok)throw new Error(result.error||`O mimic respondeu com erro (${response.status}).`);
 return result;
}
const coverObjectUrls=new Map();
const coverRequests=new Map();
const COVER_TEST_REPOS={ps1:'Sony_-_PlayStation',ps2:'Sony_-_PlayStation_2',ps3:'Sony_-_PlayStation_3',ps4:'Sony_-_PlayStation_4',psp:'Sony_-_PlayStation_Portable',vita:'Sony_-_PlayStation_Vita',xbox:'Microsoft_-_Xbox',x360:'Microsoft_-_Xbox_360',nes:'Nintendo_-_Nintendo_Entertainment_System',snes:'Nintendo_-_Super_Nintendo_Entertainment_System',n64:'Nintendo_-_Nintendo_64',gamecube:'Nintendo_-_GameCube',wii:'Nintendo_-_Wii',wiiu:'Nintendo_-_Wii_U',gameboy:'Nintendo_-_Game_Boy',gbc:'Nintendo_-_Game_Boy_Color',gba:'Nintendo_-_Game_Boy_Advance',nds:'Nintendo_-_Nintendo_DS','3ds':'Nintendo_-_Nintendo_3DS',virtualboy:'Nintendo_-_Virtual_Boy',sg1000:'Sega_-_SG-1000',mastersystem:'Sega_-_Master_System_-_Mark_III',genesis:'Sega_-_Mega_Drive_-_Genesis',segacd:'Sega_-_Mega-CD_-_Sega_CD',sega32x:'Sega_-_32X',saturn:'Sega_-_Saturn',dreamcast:'Sega_-_Dreamcast',gamegear:'Sega_-_Game_Gear',atari2600:'Atari_-_2600',atari5200:'Atari_-_5200',atari7800:'Atari_-_7800',jaguar:'Atari_-_Jaguar',lynx:'Atari_-_Lynx',arcade:'FBNeo_-_Arcade_Games',mame:'MAME',neogeo:'SNK_-_Neo_Geo',neogeocd:'SNK_-_Neo_Geo_CD',neogeopocket:'SNK_-_Neo_Geo_Pocket',neogeopocketcolor:'SNK_-_Neo_Geo_Pocket_Color','3do':'The_3DO_Company_-_3DO',pcengine:'NEC_-_PC_Engine_-_TurboGrafx_16',pcenginecd:'NEC_-_PC_Engine_CD_-_TurboGrafx-CD',turbografx16:'NEC_-_PC_Engine_-_TurboGrafx_16',pcfx:'NEC_-_PC-FX',wonderswan:'Bandai_-_WonderSwan',wonderswancolor:'Bandai_-_WonderSwan_Color',colecovision:'Coleco_-_ColecoVision',intellivision:'Mattel_-_Intellivision',vectrex:'GCE_-_Vectrex',odyssey2:'Magnavox_-_Odyssey2',c64:'Commodore_-_64',amiga:'Commodore_-_Amiga',amigacd32:'Commodore_-_Amiga_CD32',amstradcpc:'Amstrad_-_CPC'};
let coverDbPromise;
function coverDatabase(){if(!coverDbPromise)coverDbPromise=new Promise((resolve,reject)=>{const request=indexedDB.open('arcadeHubCoverCache',1);request.onupgradeneeded=()=>request.result.createObjectStore('covers');request.onsuccess=()=>resolve(request.result);request.onerror=()=>reject(request.error)});return coverDbPromise}
async function readCoverBlob(key){try{const db=await coverDatabase();return await new Promise((resolve,reject)=>{const request=db.transaction('covers').objectStore('covers').get(key);request.onsuccess=()=>resolve(request.result||null);request.onerror=()=>reject(request.error)})}catch{return null}}
async function saveCoverBlob(key,blob){const db=await coverDatabase();return new Promise((resolve,reject)=>{const tx=db.transaction('covers','readwrite');tx.objectStore('covers').put(blob,key);tx.oncomplete=()=>resolve();tx.onerror=()=>reject(tx.error)})}
function gameCoverCacheKey(game){return game.coverCacheKey||`${game.system}|${game.coverSerial}`}
function showCover(game,blob){const cacheKey=gameCoverCacheKey(game);let url=coverObjectUrls.get(cacheKey);if(!url){url=URL.createObjectURL(blob);coverObjectUrls.set(cacheKey,url)}document.querySelectorAll('.tile.game[data-id]').forEach(tile=>{const item=gameById.get(tile.dataset.id);if(item?.id===game.id||(item?.system===game.system&&item?.coverSerial===game.coverSerial&&game.coverSerial)){const img=tile.querySelector('.cover-art');if(img){img.src=url;img.hidden=false;tile.classList.add('has-cover')}}})}
async function loadCoverArt(game,tile){
 const serial=game.coverSerial,cacheKey=gameCoverCacheKey(game);if(!serial&&!game.coverUrl)return;if(coverObjectUrls.has(cacheKey)){const img=tile.querySelector('.cover-art');img.src=coverObjectUrls.get(cacheKey);img.hidden=false;tile.classList.add('has-cover');return}
 if(coverRequests.has(cacheKey)){try{await coverRequests.get(cacheKey)}catch{}if(coverObjectUrls.has(cacheKey))return loadCoverArt(game,tile);return}
 const request=(async()=>{let blob=await readCoverBlob(cacheKey);if(!blob&&game.coverUrl){const response=await fetch(game.coverUrl);if(response.ok){blob=await response.blob();await saveCoverBlob(cacheKey,blob)}}if(!blob&&game.custom&&game.folderPath){let token=await getBridgeToken();const urlPath=`http://127.0.0.1:47831/covers/image?system=${encodeURIComponent(game.system)}&serial=${encodeURIComponent(serial)}`;let response=await fetch(urlPath,{headers:{'X-Arcade-Token':token}});if(response.status===401){token=await getBridgeToken(true);response=await fetch(urlPath,{headers:{'X-Arcade-Token':token}})}if(response.ok){blob=await response.blob();await saveCoverBlob(cacheKey,blob)}}if(blob)showCover(game,blob)})();coverRequests.set(cacheKey,request);try{await request}catch{}finally{coverRequests.delete(cacheKey)}
}
function applyCoverIndex(matches){
 const byPath=new Map((matches||[]).filter(x=>x.path).map(x=>[`${x.system}|${String(x.path).replaceAll('\\','/').toLowerCase()}`,x.serial])),byId=new Map((matches||[]).filter(x=>x.id).map(x=>[x.id,x.serial]));
 let changed=false;for(const game of customGames){if(game.system!=='ps2'||!game.folderPath)continue;const serial=byPath.get(`${game.system}|${game.folderPath.replaceAll('\\','/').toLowerCase()}`);if(serial&&game.coverSerial!==serial){game.coverSerial=serial;changed=true}}
 if(changed){localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));rebuildGames()}
 for(const game of games)if(game.coverSerial||game.coverUrl){const tile=document.querySelector(`.tile.game[data-id="${CSS.escape(game.id)}"]`);if(tile){const img=tile.querySelector('.cover-art');if(img)img.hidden=false;loadCoverArt(game,tile)}}
}
async function refreshCoverStatus(){
 try{let token=await getBridgeToken();let response=await fetch('http://127.0.0.1:47831/covers/status',{headers:{'X-Arcade-Token':token}});if(response.status===401){token=await getBridgeToken(true);response=await fetch('http://127.0.0.1:47831/covers/status',{headers:{'X-Arcade-Token':token}})}if(!response.ok)return;const state=await response.json();const label=state.state==='running'?`Baixando capas em segundo plano: ${state.completed}/${state.total} · ${state.downloaded} encontradas · ${state.missing} ausentes.`:state.state==='done'&&state.matched===0?state.message:state.state==='done'?`Concluído: ${state.downloaded} capas baixadas; ${state.missing} não identificadas ou ausentes na coleção.`:state.state==='failed'?`Falha ao baixar capas: ${state.message||'erro desconhecido'}`:null;const statusEl=$('#coverDownloadStatus');if(label&&statusEl)statusEl.textContent=label;if(state.matches?.length)applyCoverIndex(state.matches);if(state.state==='running'&&$('#settingsModal').classList.contains('open'))setTimeout(refreshCoverStatus,1200)}catch{}
}

/* ===== Assistente de biblioteca (emulador + pasta de ROMs) ===== */
const LIB_KEY='arcade_libraries';
let libState={emulatorId:'',exe:'',root:'',datDir:'',rows:[],busy:false};
const libList=()=>{try{return JSON.parse(localStorage.getItem(LIB_KEY)||'[]')}catch{return[]}};
const libStore=list=>{try{localStorage.setItem(LIB_KEY,JSON.stringify(list))}catch(e){console.warn(e)}};
const libEmuSystems=id=>Object.keys(ROM_FORMATS[id]||{}).filter(sid=>sysById(sid));
const libSetStatus=t=>{$('#libStatus').textContent=t};
function libTab(mode){
 $('#libEmuPanel').hidden=mode!=='emu';$('#libPortPanel').hidden=mode!=='port';$('#libImport').hidden=mode!=='emu';
 $$('#libTabs [data-lib-tab]').forEach(b=>{const on=b.dataset.libTab===mode;b.classList.toggle('on',on);b.setAttribute('aria-selected',String(on))});
}
function libUpdateImport(){
 const ready=!!libState.exe&&!!libState.root&&libState.rows.some(r=>r.include&&r.system);
 $('#libImport').disabled=!ready||libState.busy;
}
function libSavedExe(emulatorId){const hit=Object.values(emulatorProfiles).find(p=>p&&p.emulatorId===emulatorId&&p.exePath);return hit?hit.exePath:''}
function openPicker(){
 const opts=emulators.filter(e=>libEmuSystems(e.id).length);
 $('#libEmulator').innerHTML=opts.map(e=>`<option value="${e.id}">${escapeHtml(e.name)}</option>`).join('');
 const first=opts.some(e=>e.id==='retroarch')?'retroarch':(opts[0]?.id||'');
 libState={emulatorId:first,exe:libSavedExe(first),root:'',datDir:'',rows:[],busy:false};
 $('#libEmulator').value=first;$('#libExe').value=libState.exe;$('#libRoot').value='';$('#libDatDir').value='';
 $('#libFoldersBox').hidden=true;$('#libFolders').innerHTML='';
 const all=systems.map(s=>`<option value="${s.id}">${escapeHtml(s.name)}</option>`).join('');
 $('#libPortSystem').innerHTML=all;$('#addSystemSelect').innerHTML=all;
 libTab('emu');libRenderSaved();libSetStatus('Passo 1: escolha o emulador. Passo 2: escolha a pasta das ROMs.');libUpdateImport();
 $('#libModal').classList.add('open');
 libAutoFill(true);
}
/* Escolheu o emulador: acha o .exe dele no PC e a pasta dos jogos sozinho (o jogador só confere e importa) */
let libAutoToken=0,libInstallList=null;
async function libFindExe(emulatorId){
 const saved=libSavedExe(emulatorId);if(saved)return saved;
 try{if(!libInstallList)libInstallList=(await bridgeRequest('/emus/install-list',{})).emulators||[];
  const hit=libInstallList.find(e=>e.id===emulatorId&&e.installed&&e.exe);if(hit)return hit.exe}catch{}
 const sys={duckstation:'ps1',pcsx2:'ps2',rpcs3:'ps3'}[emulatorId];
 if(sys){try{const r=await bridgeRequest('/emus/find',{system:sys});if(r.found?.length)return r.found[0]}catch{}}
 return'';
}
async function libAutoFill(withRoot){
 const token=++libAutoToken,id=libState.emulatorId,name=emulators.find(e=>e.id===id)?.name||id;
 if(!id)return;
 if(!libState.exe){libSetStatus('Procurando o '+name+' no PC…');
  const exe=await libFindExe(id);if(token!==libAutoToken)return;
  if(exe&&!libState.exe){libState.exe=exe;$('#libExe').value=exe}
 }
 libUpdateImport();
 if(!withRoot||libState.root){libSetStatus(libState.exe?name+' encontrado. Escolha a pasta das ROMs.':'Não achei o '+name+' no PC. Clique em Procurar… e escolha o executável.');return}
 libSetStatus((libState.exe?name+' encontrado. ':'')+'Procurando a pasta dos seus jogos…');
 let roots=[];try{roots=(await bridgeRequest('/library/find-roots',{exe:libState.exe})).roots||[]}catch{}
 if(token!==libAutoToken||libState.root)return;
 if(!roots.length){libSetStatus((libState.exe?name+' encontrado. ':'Não achei o '+name+'; use Procurar…. ')+'Não achei a pasta dos jogos: clique em Escolher pasta….');return}
 const best=roots[0];libState.root=best.path;$('#libRoot').value=best.path;
 libSetStatus('Achei os jogos em '+best.path+(best.names?.length?' ('+best.names.join(', ')+')':'')+'. Lendo as subpastas…');
 try{const r=await bridgeRequest('/library/inspect',{path:best.path});if(token!==libAutoToken)return;libState.lastInspect=r;libBuildRows(r)}
 catch(err){libSetStatus(err.message)}
}
async function libPick(kind){
 try{const r=await bridgeRequest('/pick',{kind});return r.path||''}
 catch(err){libSetStatus(err.message);toast('Não foi possível abrir o seletor: '+err.message);return''}
}
function libGuessEmulator(exePath){
 const n=String(exePath).split(/[\\/]/).pop().toLowerCase();
 const map=[['retroarch','retroarch'],['pcsx2','pcsx2'],['duckstation','duckstation'],['rpcs3','rpcs3'],['ppsspp','ppsspp'],['dolphin','dolphin'],['cemu','cemu'],['melonds','melonds'],['mgba','mgba'],['snes9x','snes9x'],['flycast','flycast'],['mame','mame'],['xenia','xenia'],['xemu','xemu'],['azahar','azahar'],['vita3k','vita3k']];
 const hit=map.find(([k])=>n.includes(k));return hit&&libEmuSystems(hit[1]).length?hit[1]:''
}
$('#libEmulator').addEventListener('change',()=>{
 libState.emulatorId=$('#libEmulator').value;libState.exe=libSavedExe(libState.emulatorId);$('#libExe').value=libState.exe;
 if(libState.root&&libState.lastInspect)libBuildRows(libState.lastInspect);libUpdateImport();
 libAutoFill(!libState.root);   /* acha o .exe do emulador escolhido (e a pasta, se ainda não tiver) */
});
$('#libPickExe').addEventListener('click',async()=>{
 const p=await libPick('app');if(!p)return;libState.exe=p;$('#libExe').value=p;
 const g=libGuessEmulator(p);if(g&&g!==libState.emulatorId){libState.emulatorId=g;$('#libEmulator').value=g;if(libState.lastInspect)libBuildRows(libState.lastInspect)}
 libUpdateImport();
});
$('#libPickDat').addEventListener('click',async()=>{const p=await libPick('folder');if(!p)return;libState.datDir=p;$('#libDatDir').value=p});
$('#libPickRoot').addEventListener('click',async()=>{
 const p=await libPick('folder');if(!p)return;libState.root=p;$('#libRoot').value=p;libSetStatus('Lendo as subpastas…');
 try{const r=await bridgeRequest('/library/inspect',{path:p});libState.lastInspect=r;if(!libState.exe&&r.exeGuess){libState.exe=r.exeGuess;$('#libExe').value=r.exeGuess;const g=libGuessEmulator(r.exeGuess);if(g){libState.emulatorId=g;$('#libEmulator').value=g}}libBuildRows(r)}
 catch(err){libSetStatus(err.message);toast(err.message)}
});
function libBuildRows(r){
 const allowed=libEmuSystems(libState.emulatorId);
 libState.rows=(r.folders||[]).map(f=>({path:f.path,name:f.name,count:f.count,datCount:f.datCount,datName:f.datName||'',isRoot:f.isRoot,system:allowed.includes(f.guess)?f.guess:'',include:true,core:'',coreWhy:'',coreAuto:true}));
 const opts='<option value="">— escolher sistema —</option>'+allowed.map(id=>`<option value="${id}">${escapeHtml(sysById(id).name)}</option>`).join('');
 const ra=libState.emulatorId==='retroarch';
 $('#libFolders').innerHTML=libState.rows.map((row,i)=>`<div class="lib-folder${ra?' has-core':''}" data-i="${i}"><input type="checkbox" class="lib-inc" ${row.system?'checked':''} aria-label="Incluir ${escapeHtml(row.name)}"><div class="nm">${escapeHtml(row.name)}<span class="ct">${row.count} arquivo(s)${row.datCount?' · '+row.datCount+' .dat':''}</span>${ra?'<span class="lib-why"></span>':''}</div><select class="lib-sys">${opts}</select>${ra?'<select class="lib-core" aria-label="Núcleo do RetroArch"></select>':''}</div>`).join('');
 $$('#libFolders .lib-folder').forEach((el,i)=>{el.querySelector('.lib-sys').value=libState.rows[i].system;libState.rows[i].include=!!libState.rows[i].system});
 if(ra)libRefreshCores();
 $('#libFoldersBox').hidden=!libState.rows.length;
 const det=libState.rows.filter(x=>x.system).length;
 libSetStatus(libState.rows.length?`${libState.rows.length} pasta(s) com jogos; ${det} sistema(s) reconhecido(s) automaticamente. Ajuste o que estiver errado e clique em Importar.`:'Nenhuma ROM encontrada nessa pasta.');
 libUpdateImport();
}
$('#libFolders').addEventListener('change',e=>{
 const el=e.target.closest('.lib-folder');if(!el)return;const row=libState.rows[+el.dataset.i];
 if(e.target.classList.contains('lib-sys')){row.system=e.target.value;row.include=!!row.system;el.querySelector('.lib-inc').checked=row.include;row.coreAuto=true;libDrawCores()}
 if(e.target.classList.contains('lib-core')){   /* um núcleo por sistema: vale para todas as pastas do mesmo sistema */
  const c=e.target.value;libState.rows.forEach(x=>{if(x.system===row.system){x.core=c;x.coreAuto=false;x.coreWhy='Escolhido por você.'}});libDrawCores()}
 if(e.target.classList.contains('lib-inc')){row.include=e.target.checked;if(row.include&&!row.system)libSetStatus('Escolha o sistema desta pasta.')}
 libUpdateImport();
});
const LIB_CORES={nes:['nestopia','fceumm','mesen','quicknes'],snes:['snes9x','bsnes','mesen-s','snes9x2010'],n64:['mupen64plus_next','parallel_n64'],gameboy:['gambatte','sameboy','mgba'],gbc:['gambatte','sameboy','mgba'],gba:['mgba','vba_next','gpsp'],nds:['melondsds','melonds','desmume'],genesis:['genesis_plus_gx','picodrive','blastem'],mastersystem:['genesis_plus_gx','picodrive'],gamegear:['genesis_plus_gx','picodrive'],segacd:['genesis_plus_gx','picodrive'],sg1000:['genesis_plus_gx'],sega32x:['picodrive'],saturn:['mednafen_saturn','yabasanshiro','kronos'],dreamcast:['flycast'],atari2600:['stella','stella2014'],atari7800:['prosystem'],lynx:['handy','mednafen_lynx'],pcengine:['mednafen_pce_fast','mednafen_pce'],arcade:['fbneo','mame','mame2003_plus','mame2010'],mame:['mame','mame2003_plus','mame2010','mame2003','fbneo'],neogeo:['fbneo','geolith','mame'],ps1:['swanstation','pcsx_rearmed','mednafen_psx_hw','mednafen_psx'],virtualboy:['mednafen_vb'],neogeopocket:['mednafen_ngp'],neogeopocketcolor:['mednafen_ngp'],wonderswan:['mednafen_wswan'],wonderswancolor:['mednafen_wswan']};
LIB_CORES.arcade.push('mame2016');LIB_CORES.mame.push('mame2016');
function libArgsFor(emulatorId,sid,cores,chosen){
 if(emulatorId==='retroarch'&&chosen&&(!cores||!cores.length||cores.includes(chosen)))return '-L "{emulatorDir}\\cores\\'+chosen+'_libretro.dll" {game}';
 if(emulatorId==='retroarch'&&cores&&cores.length){const pick=(LIB_CORES[sid]||[]).find(c=>cores.includes(c));if(pick)return '-L "{emulatorDir}\\cores\\'+pick+'_libretro.dll" {game}'}
 return defaultLaunchArgs(emulatorId,sid)
}
/* ===== Núcleo ideal do RetroArch para cada pasta =====
   Arcade depende do romset: o cabeçalho do .dat e o nome da pasta dizem a versão (MAME 0.78 = MAME 2003-Plus,
   0.139 = MAME 2010, FBNeo…). Nos outros sistemas vale o núcleo mais preciso e estável da lista (o primeiro). */
const CORE_NAMES={fbneo:'FinalBurn Neo',mame:'MAME (atual)',mame2003_plus:'MAME 2003-Plus',mame2003:'MAME 2003',mame2010:'MAME 2010',mame2016:'MAME 2016',geolith:'Geolith',snes9x:'Snes9x',bsnes:'bsnes','mesen-s':'Mesen-S',snes9x2010:'Snes9x 2010',nestopia:'Nestopia',fceumm:'FCEUmm',mesen:'Mesen',quicknes:'QuickNES',mupen64plus_next:'Mupen64Plus-Next',parallel_n64:'ParaLLEl N64',gambatte:'Gambatte',sameboy:'SameBoy',mgba:'mGBA',vba_next:'VBA Next',gpsp:'gpSP',melondsds:'melonDS DS',melonds:'melonDS',desmume:'DeSmuME',genesis_plus_gx:'Genesis Plus GX',picodrive:'PicoDrive',blastem:'BlastEm',mednafen_saturn:'Beetle Saturn',yabasanshiro:'YabaSanshiro',kronos:'Kronos',flycast:'Flycast',stella:'Stella',stella2014:'Stella 2014',prosystem:'ProSystem',handy:'Handy',mednafen_lynx:'Beetle Lynx',mednafen_pce_fast:'Beetle PCE Fast',mednafen_pce:'Beetle PCE',swanstation:'SwanStation',pcsx_rearmed:'PCSX ReARMed',mednafen_psx_hw:'Beetle PSX HW',mednafen_psx:'Beetle PSX',mednafen_vb:'Beetle VB',mednafen_ngp:'Beetle NeoPop',mednafen_wswan:'Beetle Cygne'};
const CORE_WHY={snes:'Snes9x: o mais compatível e leve para SNES.',nes:'Nestopia: preciso e compatível.',n64:'Mupen64Plus-Next: o mais compatível para N64.',gameboy:'Gambatte: o mais preciso para Game Boy.',gbc:'Gambatte: o mais preciso para Game Boy Color.',gba:'mGBA: o mais preciso para GBA.',nds:'melonDS DS: o mais completo para DS.',genesis:'Genesis Plus GX: o mais preciso para Mega Drive.',mastersystem:'Genesis Plus GX: o mais preciso para Master System.',gamegear:'Genesis Plus GX: o mais preciso para Game Gear.',segacd:'Genesis Plus GX: roda Sega CD com precisão.',sega32x:'PicoDrive: o único que roda 32X.',saturn:'Beetle Saturn: o mais preciso (pede BIOS).',dreamcast:'Flycast: o melhor para Dreamcast.',atari2600:'Stella: o padrão do Atari 2600.',atari7800:'ProSystem: o padrão do Atari 7800.',lynx:'Handy: o padrão do Lynx.',pcengine:'Beetle PCE Fast: rápido e preciso.',ps1:'SwanStation: rápido, compatível e com melhorias de imagem.',neogeo:'FinalBurn Neo: o melhor para Neo Geo (precisa do neogeo.zip).'};
function libIdealCore(row){
 const sid=row.system,list=LIB_CORES[sid]||[];if(!list.length)return{core:'',why:''};
 if(sid==='arcade'||sid==='mame'||sid==='neogeo'){
  const hint=(row.name+' '+row.datName).toLowerCase(),dat=row.datName?' (.dat “'+row.datName.split(' · ')[0].replace(/\s*\([^)]*\)$/,'').slice(0,40)+'”)':'';
  const ver=(hint.match(/\b0\.(\d{2,3})\b/)||[])[1],v=ver?+ver:0;
  if(/fbneo|finalburn|\bfba\b|fb ?alpha|fb ?neo/.test(hint))return{core:'fbneo',why:'Romset do FinalBurn'+dat+'.'};
  if(/2003|\b0\.78\b/.test(hint)||(v&&v<=78))return{core:'mame2003_plus',why:'Romset MAME 0.78'+dat+': MAME 2003-Plus.'};
  if(/2010|\b0\.139\b/.test(hint)||(v&&v<=139))return{core:'mame2010',why:'Romset MAME 0.139'+dat+': MAME 2010.'};
  if(/2016|\b0\.174\b/.test(hint)||(v&&v<=174))return{core:'mame2016',why:'Romset MAME 0.174'+dat+': MAME 2016.'};
  if(v>174)return{core:'mame',why:'Romset MAME 0.'+v+': MAME atual.'};
  if(/cps|capcom|neo ?geo|neogeo|snk|cave|toaplan|konami/.test(hint)||sid==='neogeo')return{core:'fbneo',why:'FinalBurn Neo: o melhor para CPS1/2/3, Neo Geo e arcades clássicos.'};
  return{core:'mame2003_plus',why:'Sem .dat para saber a versão: MAME 2003-Plus abre o romset mais comum. Se algum jogo não abrir, troque o núcleo.'};
 }
 return{core:list[0],why:CORE_WHY[sid]||((CORE_NAMES[list[0]]||list[0])+': o mais recomendado para '+(sysById(sid)?.name||sid)+'.')};
}
let libCoresInstalled=null;
async function libRefreshCores(){
 libCoresInstalled=null;libDrawCores();
 try{libCoresInstalled=(await bridgeRequest('/library/cores',{exe:libState.exe})).cores||[]}catch{libCoresInstalled=[]}
 libDrawCores();
}
function libDrawCores(){
 if(libState.emulatorId!=='retroarch')return;
 const inst=libCoresInstalled||[];
 /* um núcleo por sistema: a pasta com mais jogos decide (CPS1/2/3 juntos em Arcade, por exemplo) */
 const bySys={};for(const r of libState.rows){if(!r.system)continue;if(!bySys[r.system]||r.count>bySys[r.system].count)bySys[r.system]=r}
 for(const r of libState.rows){
  if(!r.system){r.core='';continue}
  const lead=bySys[r.system];
  if(lead.coreAuto){const i=libIdealCore(lead);lead.core=i.core;lead.coreWhy=i.why}
  if(r!==lead){r.core=lead.core;r.coreWhy=lead.coreWhy;r.coreAuto=lead.coreAuto}
 }
 $$('#libFolders .lib-folder').forEach(el=>{const r=libState.rows[+el.dataset.i],sel=el.querySelector('.lib-core'),why=el.querySelector('.lib-why');if(!sel)return;
  const list=[...new Set([r.core,...(LIB_CORES[r.system]||[])].filter(Boolean))];
  sel.disabled=!list.length;
  sel.innerHTML=list.length?list.map(c=>`<option value="${escapeHtml(c)}">${c===r.core&&r.coreAuto?'★ ':''}${escapeHtml(CORE_NAMES[c]||c)}${libCoresInstalled?(inst.includes(c)?' · instalado':' · baixa ao importar'):''}</option>`).join(''):'<option value="">—</option>';
  sel.value=r.core||'';
  if(why)why.textContent=r.system&&r.core?'Núcleo: '+(CORE_NAMES[r.core]||r.core)+' — '+r.coreWhy:''});
}

/* ===== Correção manual de nome e capa ===== */
function ovLoad(){try{return JSON.parse(localStorage.getItem('arcade_game_overrides')||'{}')}catch{return {}}}
function ovSave(o){try{localStorage.setItem('arcade_game_overrides',JSON.stringify(o))}catch{}}
const ovKey=p=>String(p||'').replaceAll('/','\\').toLowerCase();
function applyGameEdit(game,patch){
 const g=customGames.find(x=>x.id===game.id);if(!g)return;
 const o=ovLoad(),k=ovKey(g.folderPath),cur=o[k]||{};
 if(patch.title){g.title=patch.title;cur.title=patch.title}
 if(patch.coverName){g.coverName=patch.coverName;g.coverUrl='http://127.0.0.1:47831/cover?system='+encodeURIComponent(g.system)+'&name='+encodeURIComponent(patch.coverName);g.coverCacheKey='libretro|'+g.system+'|'+patch.coverName.toLowerCase();cur.coverName=patch.coverName}
 if(patch.title||patch.coverName){g.um=false;g.year='Nome corrigido por você'}
 o[k]=cur;ovSave(o);
 try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch{}
 rebuildGames();if(tab==='games'||tab==='emus')renderMain();renderDashboard();libRenderReview();
}
$('#gameEditSave').addEventListener('click',()=>{
 const game=gameById.get(gameActionTargetId),t=$('#gameEditTitle').value.trim();
 if(!game)return;if(t.length<1)return $('#gameEditStatus').textContent='Digite um nome.';
 applyGameEdit(game,{title:t});$('#gameActionsTitle').textContent=t;$('#gameEditStatus').textContent='Nome salvo. Ele será mantido nas próximas atualizações da biblioteca.';
});
$('#gameEditSearch').addEventListener('click',async()=>{
 const game=gameById.get(gameActionTargetId);if(!game)return;
 const q=$('#gameEditTitle').value.trim(),st=$('#gameEditStatus'),box=$('#gameEditResults');
 if(q.length<2)return st.textContent='Digite pelo menos 2 letras do nome.';
 const lib=libList().find(l=>l.id===game.libraryId);
 st.textContent='Procurando nos catálogos .dat…';box.innerHTML='';
 try{
  const r=await bridgeRequest('/library/lookup',{system:game.system,query:q,root:lib?.root||''});
  if(!r.results.length){st.textContent='Nada encontrado. Tente menos palavras (ex.: só o nome principal).';return}
  st.textContent=r.results.length+' resultado(s). Clique no nome certo:';
  r.results.forEach(x=>{const b=document.createElement('button');b.type='button';b.textContent=x.title;b.addEventListener('click',()=>{$('#gameEditTitle').value=x.title;applyGameEdit(game,{title:x.title,coverName:x.coverName});$('#gameActionsTitle').textContent=x.title;st.textContent='Nome oficial aplicado e salvo.';box.innerHTML=''});box.appendChild(b)});
 }catch(err){st.textContent='Falha na busca: '+err.message}
});
$('#gameEditCover').addEventListener('click',async()=>{
 const game=gameById.get(gameActionTargetId);if(!game)return;const st=$('#gameEditStatus');
 try{
  const pick=await bridgeRequest('/pick',{kind:'image',title:'Escolha a imagem da capa'});
  if(!pick.path)return;
  const g=customGames.find(x=>x.id===game.id),name=g.coverName||($('#gameEditTitle').value.trim()||g.title);
  await bridgeRequest('/cover/custom',{system:g.system,name,path:pick.path});
  const url='http://127.0.0.1:47831/cover?system='+encodeURIComponent(g.system)+'&name='+encodeURIComponent(name)+'&t='+Date.now();
  const resp=await fetch(url);if(resp.ok){const blob=await resp.blob();await saveCoverBlob(g.coverCacheKey||('libretro|'+g.system+'|'+name.toLowerCase()),blob)}
  const o=ovLoad(),k=ovKey(g.folderPath);o[k]=Object.assign(o[k]||{},{coverName:name});ovSave(o);
  g.coverName=name;if(!g.coverUrl){g.coverUrl='http://127.0.0.1:47831/cover?system='+encodeURIComponent(g.system)+'&name='+encodeURIComponent(name);g.coverCacheKey='libretro|'+g.system+'|'+name.toLowerCase()}
  try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch{}
  rebuildGames();if(tab==='games'||tab==='emus')renderMain();
  st.textContent='Capa aplicada.';
 }catch(err){st.textContent='Não foi possível trocar a capa: '+err.message}
});
function libRenderReview(){
 const box=$('#libReview');if(!box)return;
 const list=customGames.filter(g=>g.libraryId&&g.um);
 if(!list.length){box.innerHTML='';return}
 box.innerHTML='<h3 style="margin:0;font-size:14px">Jogos sem nome oficial ('+list.length+')</h3>'+list.slice(0,60).map(g=>`<div class="it"><span title="${escapeHtml(g.folderPath)}">${escapeHtml(sysById(g.system)?.name||g.system)} — ${escapeHtml(g.title)}</span><button class="secondary" data-review="${escapeHtml(g.id)}" type="button">Corrigir…</button></div>`).join('')+(list.length>60?'<p>…e mais '+(list.length-60)+'. Corrija estes e atualize a lista.</p>':'');
}
$('#libReview').addEventListener('click',e=>{const b=e.target.closest('[data-review]');if(!b)return;rebuildGames();openGameActions(b.dataset.review)});
async function libRunImport(cfg){
 const emu=emulators.find(e=>e.id===cfg.emulatorId),libraryId='lib_'+simpleHash(String(cfg.root).toLowerCase()),previous=customGames;
 libState.busy=true;libUpdateImport();
 try{
  const bySys={},missing=[];cfg.folders.forEach(f=>{(bySys[f.system]=bySys[f.system]||[]).push(f)});
  let cores=[];if(cfg.emulatorId==='retroarch'){try{cores=(await bridgeRequest('/library/cores',{exe:cfg.exe})).cores||[]}catch{}}
  const chosen=cfg.cores||{};
  for(const [sid,list] of Object.entries(bySys)){
   libSetStatus('Configurando '+(sysById(sid)?.name||sid)+'…');
   /* núcleo escolhido que ainda não está no RetroArch: baixa do buildbot oficial (conferido pelo CRC) */
   if(cfg.emulatorId==='retroarch'&&chosen[sid]&&!cores.includes(chosen[sid])){
    libSetStatus('Baixando o núcleo '+(CORE_NAMES[chosen[sid]]||chosen[sid])+' para '+(sysById(sid)?.name||sid)+'…');
    try{await bridgeRequest('/emus/install-core',{exe:cfg.exe,system:sid,core:chosen[sid]});cores.push(chosen[sid])}
    catch(e){toast('Não consegui baixar o núcleo '+(CORE_NAMES[chosen[sid]]||chosen[sid])+': '+e.message)}}
   const args=libArgsFor(cfg.emulatorId,sid,cores,cores.includes(chosen[sid])?chosen[sid]:''),extensions=ROM_FORMATS[cfg.emulatorId]?.[sid]||['zip'];
   if(cfg.emulatorId==='retroarch'&&cores.length&&!(LIB_CORES[sid]||[]).some(c=>cores.includes(c)))missing.push(sysById(sid)?.name||sid);
   await bridgeRequest('/configure',{system:sid,exe:cfg.exe,root:list[0].path,args,extensions});
   emulatorProfiles[sid]={...(emulatorProfiles[sid]||{}),emulatorId:cfg.emulatorId,url:'',exePath:cfg.exe,gameRoot:list[0].path,launchArgs:args};
  }
  libSetStatus('Lendo todas as pastas e subpastas e comparando com os arquivos .dat… na primeira vez pode baixar catálogos online e levar alguns minutos.');
  const online=cfg.online!==false;
  libSetStatus('Iniciando a importação…');
  const pg=$('#libProgress'),cb=$('#libCancelImport');pg.hidden=false;pg.removeAttribute('value');cb.hidden=false;cb.disabled=false;
  let res=null;
  try{
   await bridgeRequest('/library/import-start',{root:cfg.root,datDir:cfg.datDir||'',folders:cfg.folders,online});
   for(;;){
    await new Promise(r=>setTimeout(r,700));
    const s=await bridgeRequest('/library/import-status',{});
    if(s.state==='running'){
     if(s.total>0){pg.max=s.total;pg.value=s.done}else pg.removeAttribute('value');
     libSetStatus((s.phase||'Trabalhando…')+(s.total>0?'  ('+s.done+' de '+s.total+' arquivos)':''));continue}
    if(s.state==='done'){res=s.result;break}
    if(s.state==='cancelled')throw new Error('Importação cancelada. A biblioteca anterior foi mantida.');
    throw new Error(s.error||'A importação falhou.');
   }
  }finally{pg.hidden=true;cb.hidden=true}
  const base='http://127.0.0.1:47831/cover?system=';
  const ov=ovLoad();
  const added=(res.games||[]).map(g=>{const sys=sysById(g.system),name=g.path.split(/[\\/]/).pop(),o=ov[ovKey(g.path)]||{};if(o.title)g.title=o.title;if(o.coverName)g.coverName=o.coverName;if(o.title||o.coverName)g.matched=true;const coverName=g.coverName||g.title;return{um:!g.matched,matched:!!g.matched,id:'lib_'+g.system+'_'+simpleHash(g.path.toLowerCase()),system:g.system,title:g.title,genre:emu?.name||'Emulador',year:g.matched?'Nome verificado':'Biblioteca local',symbol:'🎮',colors:sys?.colors||['#425c86','#17243e'],fileName:name,rawName:name,archiveTitle:g.archiveTitle||'',archiveMainEntry:g.archiveMainEntry||'',archiveEntryCount:g.archiveEntryCount||0,archiveDetectedSystem:g.detectedSystem||'',archiveInspected:!!g.archiveInspected,folderPath:g.path,absolutePath:true,format:g.format,folderScan:true,bridgeLaunch:true,custom:true,libraryId,emulatorId:cfg.emulatorId,coverName,coverUrl:g.matched?base+encodeURIComponent(g.system)+'&name='+encodeURIComponent(coverName):'',coverCacheKey:g.matched?'libretro|'+g.system+'|'+coverName.toLowerCase():''}});
  const norm=p=>String(p||'').replaceAll('/','\\').toLowerCase(),roots=cfg.folders.map(f=>norm(f.path).replace(/\\$/,'')+'\\');
  customGames=[...customGames.filter(g=>g.libraryId!==libraryId&&!(g.folderScan&&!g.libraryId&&g.folderPath&&roots.some(r=>norm(g.folderPath).startsWith(r)))),...added];
  try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles))}
  catch(err){customGames=previous;throw new Error('A biblioteca é grande demais para o armazenamento deste programa. Importe menos sistemas por vez.')}
  const libs=libList().filter(l=>l.id!==libraryId);libs.push({id:libraryId,emulatorId:cfg.emulatorId,exe:cfg.exe,root:cfg.root,datDir:cfg.datDir||'',online,folders:cfg.folders,cores:cfg.cores||{},count:added.length,updated:Date.now()});libStore(libs);
  rebuildGames();selectedSystem='all';tab='games';renderMain();renderDashboard();
  if(window.autoFixLibrary)setTimeout(()=>autoFixLibrary(),300);   /* nomes e capas corrigidos sozinhos */
  const matched=(res.report||[]).reduce((s,r)=>s+r.matched,0),bios=(res.report||[]).reduce((s,r)=>s+r.bios,0);
  const unmatched=(res.report||[]).flatMap(r=>r.unmatched||[]);
  let msg=`${added.length} jogo(s) adicionados em ${Object.keys(bySys).length} sistema(s). ${matched} com nome corrigido pelo .dat, ${added.length-matched} sem correspondência${bios?`; ${bios} BIOS/dispositivos ocultados`:''}.`;
  if(unmatched.length)msg+=` Sem nome oficial (exemplos): ${unmatched.slice(0,8).join(', ')}.`;
  if(missing.length)msg+=` Atenção: faltam cores do RetroArch para ${missing.join(', ')} (RetroArch > Carregar núcleo > Baixar um núcleo).`;
  libSetStatus(msg);toast(`${added.length} jogo(s) adicionados; ${matched} com nome corrigido.`);libRenderSaved();libRenderReview();
 }catch(err){libSetStatus(err.message);toast('Não foi possível importar: '+err.message)}
 finally{libState.busy=false;libUpdateImport()}
}
$('#libCancelImport').addEventListener('click',async()=>{$('#libCancelImport').disabled=true;libSetStatus('Cancelando…');try{await bridgeRequest('/library/import-cancel',{})}catch{}});
$('#libImport').addEventListener('click',()=>{
 const folders=libState.rows.filter(r=>r.include&&r.system).map(r=>({path:r.path,system:r.system}));
 if(!libState.exe)return libSetStatus('Escolha o executável do emulador (passo 1).');
 if(!folders.length)return libSetStatus('Escolha o sistema de pelo menos uma pasta.');
 const cores={};if(libState.emulatorId==='retroarch')for(const r of libState.rows)if(r.include&&r.system&&r.core)cores[r.system]=r.core;
 libRunImport({emulatorId:libState.emulatorId,exe:libState.exe,root:libState.root,datDir:libState.datDir,online:$('#libOnline').checked,folders,cores});
});
function libRenderSaved(){
 const libs=libList(),box=$('#libSaved');
 box.innerHTML=libs.length?'<h3 style="margin:0;font-size:14px">Bibliotecas já adicionadas</h3>'+libs.map((l,i)=>`<div class="it"><span title="${escapeHtml(l.root)}">${escapeHtml(emulators.find(e=>e.id===l.emulatorId)?.name||l.emulatorId)} — ${escapeHtml(l.root)} · ${l.count} jogos</span><button class="secondary" data-lib-act="rescan" data-i="${i}" type="button">Atualizar</button><button class="secondary" data-lib-act="remove" data-i="${i}" type="button">Remover</button></div>`).join(''):'';
}
$('#libSaved').addEventListener('click',e=>{
 const b=e.target.closest('[data-lib-act]');if(!b)return;const libs=libList(),l=libs[+b.dataset.i];if(!l)return;
 if(b.dataset.libAct==='rescan')return libRunImport(l);
 customGames=customGames.filter(g=>g.libraryId!==l.id);libs.splice(+b.dataset.i,1);libStore(libs);
 try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch{}
 rebuildGames();renderMain();renderDashboard();libRenderSaved();toast('Biblioteca removida. Os arquivos não foram apagados.');
});
$$('#libTabs [data-lib-tab]').forEach(b=>b.addEventListener('click',()=>{libTab(b.dataset.libTab);libSetStatus(b.dataset.libTab==='port'?'Escolha o sistema e depois o executável do port.':'')}));
$('#libPickPort').addEventListener('click',async()=>{
 $('#addSystemSelect').value=$('#libPortSystem').value;
 const snap=()=>customGames.length+'|'+JSON.stringify(gameLaunchOptions).length,before=snap();
 await chooseLocalPath('app');if(snap()!==before)$('#libModal').classList.remove('open');
});
$('#libClose').addEventListener('click',()=>$('#libModal').classList.remove('open'));
$('#libModal').addEventListener('click',e=>{if(e.target.id==='libModal')$('#libModal').classList.remove('open')});

function fillEmulatorPlatforms(){
 const emu=emulators.find(e=>e.id===$('#emulatorSelect').value);
 const sel=$('#emulatorPlatformSelect');
 sel.innerHTML=(emu?.platforms||[]).map(id=>{const s=systems.find(x=>x.id===id);return s?`<option value="${s.id}">${s.name}</option>`:''}).join('');
 const profile=emulatorProfiles[sel.value];
 $('#emulatorUrl').value=profile?.emulatorId===emu?.id&&profile.url&&profile.url!=='undefined'?profile.url:'';
 const same=profile?.emulatorId===emu?.id;
 $('#localEmulatorExe').value=same?profile.exePath||'':'';
 $('#localGamesFolder').value=same?profile.gameRoot||'':'';
 $('#localArgs').value=same?profile.launchArgs&&!profile.launchArgs.includes('caminho')?profile.launchArgs:defaultLaunchArgs(emu?.id,$('#emulatorPlatformSelect').value):defaultLaunchArgs(emu?.id,$('#emulatorPlatformSelect').value);
 refreshFormatGuide();$('#emulatorSystems').textContent=systemsSummary(emu);
}
function updateLibraryFolderStatus(platform){
 const profile=emulatorProfiles[platform],status=$('#libraryScanStatus');
 if(profile?.gameRoot){status.textContent='Pasta dos jogos: '+profile.gameRoot+'. O mimic separa os jogos por sistema.';$('#scanLibrary').textContent='Escanear pasta dos jogos';$('#rescanLibrary').hidden=false;return}
 $('#scanLibrary').textContent='Escolher pasta e escanear';$('#rescanLibrary').hidden=true;status.textContent='Escolha a pasta principal; o mimic separa os jogos por sistema sozinho. Os arquivos não são alterados.';
 readLibraryFolder(platform).then(h=>{if(h){status.textContent='Pasta vinculada: '+h.name+'.';$('#rescanLibrary').hidden=false}}).catch(()=>{});
}
function libraryDb(){return new Promise((resolve,reject)=>{const req=indexedDB.open('arcadeHubLibraryFolders',1);req.onupgradeneeded=()=>req.result.createObjectStore('folders');req.onsuccess=()=>resolve(req.result);req.onerror=()=>reject(req.error)})}
async function readLibraryFolder(platform){const db=await libraryDb();return new Promise((resolve,reject)=>{const req=db.transaction('folders').objectStore('folders').get(platform);req.onsuccess=()=>{db.close();resolve(req.result||null)};req.onerror=()=>{db.close();reject(req.error)}})}
function selectedLibraryPlatform(){return $('#emulatorPlatformSelect').value}
function normalizedSystemFolder(value){
 return String(value||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/[^a-z0-9]/g,'');
}
function cleanRomTitle(name,path){
 let title=String(name||'').replace(/\.[^.]+$/,'').replace(/(?:[\s._-]+(?:USA|EUR|Europe|JPN|Japan|KOR|Korea|ENG|World|Rev\d*|v\d+))$/i,'').replace(/[._]+/g,' ').replace(/\s+/g,' ').trim();
 if(/^(?:track|disc|disk|data|game|rom|eboot|bin|iso)(?:\s*\d*)?$/i.test(title)){const parent=String(path||'').replace(/\\/g,'/').split('/').slice(-2,-1)[0];if(parent)title=parent}
 return title.replace(/([a-z])([A-Z])/g,'$1 $2')||String(name||'Jogo');
}/* Reconhece o sistema pelo nome da subpasta ("CPS1 ROMs", "SEGA GENESIS Roms", "SNES ROMs"...): mesma regra do importador do programa */
const FOLDER_RULES=[["arcade","cps1","cps2","cps3","cps","fbneo","fba","finalburn","finalburnneo","arcade"],["mame","mame","mame2003","mame2010","mame2016"],["neogeocd","neogeocd"],["neogeopocketcolor","neogeopocketcolor","ngpc"],["neogeopocket","neogeopocket","ngp"],["neogeo","neogeo"],["snes","snes","sfc","superfamicom","supernintendo","supernes"],["nes","nes","famicom","fc","nintendoentertainmentsystem"],["n64","n64","nintendo64"],["gba","gba","gameboyadvance"],["gbc","gbc","gameboycolor"],["gameboy","gb","gameboy"],["nds","nds","nintendods"],["3ds","3ds","n3ds","nintendo3ds"],["virtualboy","virtualboy","vb"],["segacd","segacd","megacd","scd"],["sega32x","32x","sega32x"],["genesis","genesis","megadrive","md","segagenesis"],["mastersystem","mastersystem","sms","segamastersystem"],["gamegear","gamegear","gg"],["sg1000","sg1000","sg"],["saturn","saturn","segasaturn"],["dreamcast","dreamcast","dc"],["atari2600","2600","atari2600","a2600"],["atari5200","5200","atari5200"],["atari7800","7800","atari7800"],["jaguar","jaguar","atarijaguar"],["lynx","lynx","atarilynx"],["ps2","ps2","playstation2"],["psp","psp","playstationportable"],["ps1","ps1","psx","psone","playstation"],["pcenginecd","pcenginecd","tgcd","turbografxcd"],["pcengine","pcengine","pce","tg16","turbografx16","turbografx"],["wonderswancolor","wonderswancolor","wsc"],["wonderswan","wonderswan","ws"],["colecovision","colecovision","coleco"],["intellivision","intellivision"],["vectrex","vectrex"],["c64","c64","commodore64"],["amiga","amiga"],["amstradcpc","amstradcpc","cpc"],["3do","3do"]];
function guessSystemByFolder(folderName,platforms){
 const tokens=String(folderName||'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().split(/[^a-z0-9]+/).filter(Boolean),cand=new Set(tokens);
 for(let i=0;i+1<tokens.length;i++)cand.add(tokens[i]+tokens[i+1]);
 for(let i=0;i+2<tokens.length;i++)cand.add(tokens[i]+tokens[i+1]+tokens[i+2]);
 const whole=tokens.join('');
 for(const rule of FOLDER_RULES){for(let k=1;k<rule.length;k++){
  if(cand.has(rule[k])||(rule[k].length>=8&&whole.includes(rule[k]))){
   const id=rule[0];
   if(platforms.includes(id))return id;
   if(id==='mame'&&platforms.includes('arcade'))return 'arcade';   /* MAME e CPS caem em "Arcade" quando o emulador não tem MAME separado */
   return''}}}
 return''}
function classifyEmulatorFolder(files,rootPath,emulatorId,platforms){
 const extPlatforms=new Map(),aliases=new Map();
 const synonyms={ps1:['psx','playstation','playstation1'],ps2:['playstation2'],ps3:['playstation3'],psp:['playstationportable'],vita:['psvita','playstationvita'],nes:['nintendo','famicom','nintendoentertainmentsystem'],snes:['supernintendo','superfamicom'],n64:['nintendo64'],gameboy:['gb'],gbc:['gameboycolor'],gba:['gameboyadvance'],nds:['nintendods'],gamecube:['gc','ngc'],wiiu:['wiiu'],xbox:['originalxbox'],x360:['xbox360'],genesis:['megadrive','megadrive'],mastersystem:['sega8bit'],gamegear:['segaGameGear'],segacd:['megacd','segacd'],dreamcast:['dc'],arcade:['mame','arcaderoms'],neogeo:['neogeo']};
 for(const id of platforms){
  for(const ext of ROM_FORMATS[emulatorId]?.[id]||[]){if(!extPlatforms.has(ext))extPlatforms.set(ext,[]);extPlatforms.get(ext).push(id)}
  const s=sysById(id);for(const name of [id,s?.name,s?.short,...(synonyms[id]||[])])if(name)aliases.set(normalizedSystemFolder(name),id);
 }
 const groups=Object.fromEntries(platforms.map(id=>[id,[]])),items=Object.fromEntries(platforms.map(id=>[id,[]]));
 for(const f of files){
  const relative=String(f.path||'').replace(rootPath,'').replace(/^[\\/]+/,'').replace(/\\/g,'/'),parts=relative.split('/').slice(0,-1),isShortcut=String(f.format||'').toLowerCase()==='lnk';
  let explicit='';for(let i=parts.length-1;i>=0;i--){const match=aliases.get(normalizedSystemFolder(parts[i]))||guessSystemByFolder(parts[i],platforms);if(match){explicit=match;break}}
  const ext=String(isShortcut?(f.targetFormat||''):f.format||'').toLowerCase(),candidates=extPlatforms.get(ext)||[],detected=String(f.detectedSystem||'').toLowerCase();
  const detectedAllowed=detected&&platforms.includes(detected)&&(ROM_FORMATS[emulatorId]?.[detected]||[]).includes(ext);
  const id=isShortcut&&explicit?explicit:(explicit&&candidates.includes(explicit)?explicit:(detectedAllowed?detected:(candidates.length===1?candidates[0]:'')));
  if(isShortcut&&id){const title=String(f.title||relative.split('/').pop()).replace(/\.lnk$/i,'').replace(/[._]+/g,' ').trim(),key=(id+'|shortcut|'+relative).toLowerCase();groups[id].push({id:'folder_'+id+'_'+simpleHash(key),system:id,title,genre:'Atalho do Windows',year:'Biblioteca local',symbol:'🎮',colors:sysById(id)?.colors||['#425c86','#17243e'],fileName:relative.split('/').pop(),folderPath:relative,format:'Atalho',folderScan:true,shortcutPath:f.path,folderRoot:rootPath,gameRoot:rootPath,emulatorId,custom:true})}else if(id)items[id].push({...f,name:f.name||relative.split('/').pop(),path:relative});
 }
 for(const id of platforms){
  const result=indexLibraryItems(items[id],id,emulatorId,String(rootPath).split(/[\\/]/).pop(),ROM_FORMATS[emulatorId]?.[id]||[]);
  groups[id]=result.games.map(g=>({...g,title:cleanRomTitle(g.title,g.folderPath),emulatorId,gameRoot:rootPath,folderRoot:rootPath}));
 }
 groups._count=Object.values(groups).reduce((n,list)=>n+list.length,0);return groups;
}
async function scanLibraryFolder(){
 const emulatorId=$('#emulatorSelect').value,emu=emulators.find(e=>e.id===emulatorId),button=$('#scanLibrary');
 const platforms=(emu?.platforms||[]).filter(id=>(ROM_FORMATS[emulatorId]?.[id]||[]).length);
 if(!platforms.length)return toast('Este emulador ainda não tem formatos cadastrados.');
 button.disabled=true;$('#libraryScanStatus').textContent='Preparando leitura inteligente: nomes, arquivos compactados e catálogos DAT…';
 try{
  let rootPath=platforms.map(id=>emulatorProfiles[id]).find(p=>p?.emulatorId===emulatorId&&p.gameRoot)?.gameRoot||'';
  if(!rootPath)rootPath=(await bridgeRequest('/pick',{kind:'folder'})).path;
  if(!rootPath){$('#libraryScanStatus').textContent='Seleção cancelada.';return}
  const inspected=await bridgeRequest('/library/inspect',{path:rootPath});
  let folders=(inspected.folders||[]).map(f=>{let guess=String(f?.guess||'').toLowerCase();if(guess==='arcade'&&!platforms.includes('arcade')&&platforms.includes('mame'))guess='mame';return f&&f.path&&platforms.includes(guess)?{path:f.path,system:guess}:null}).filter(Boolean);
  if(!folders.length&&platforms.length===1)folders=[{path:rootPath,system:platforms[0]}];
  if(folders.length){
   $('#libraryScanStatus').textContent='Reconhecendo conteúdo dos arquivos e comparando nomes/CRC com catálogos DAT. A interface continuará disponível…';
   await bridgeRequest('/library/import-start',{root:rootPath,datDir:'',folders,online:true});
   let result=null;
   for(;;){await new Promise(r=>setTimeout(r,550));const s=await bridgeRequest('/library/import-status',{});
    if(s.state==='running'){$('#libraryScanStatus').textContent=(s.phase||'Processando…')+(s.total>0?' · '+s.done+' de '+s.total+' arquivos':'');continue}
    if(s.state==='done'){result=s.result;break}
    if(s.state==='cancelled')throw new Error('A leitura foi cancelada.');
    throw new Error(s.error||'A importação inteligente falhou.');
   }
   const rootName=String(rootPath).split(/[\\/]/).pop().toLowerCase(),libraryId='scan_'+simpleHash(String(rootPath).toLowerCase()),previousById=new Map(customGames.map(g=>[g.id,g])),ov=ovLoad(),base='http://127.0.0.1:47831/cover?system=';
   const added=(result.games||[]).map(g=>{const path=String(g.path||''),name=path.split(/[\\/]/).pop(),o=ov[ovKey(path)]||{};if(o.title)g.title=o.title;if(o.coverName)g.coverName=o.coverName;if(o.title||o.coverName)g.matched=true;const coverName=g.coverName||g.title,profile=emulatorProfiles[g.system]||{};return{um:!g.matched,matched:!!g.matched,id:'lib_'+g.system+'_'+simpleHash(path.toLowerCase()),system:g.system,title:g.title,genre:emu?.name||'Emulador',year:g.matched?'Nome verificado':'Biblioteca local',symbol:'🎮',colors:sysById(g.system)?.colors||['#425c86','#17243e'],fileName:name,rawName:name,archiveTitle:g.archiveTitle||'',archiveMainEntry:g.archiveMainEntry||'',archiveEntryCount:g.archiveEntryCount||0,archiveDetectedSystem:g.detectedSystem||'',archiveInspected:!!g.archiveInspected,folderPath:path,absolutePath:true,format:g.format,folderScan:true,bridgeLaunch:!!profile.exePath,custom:true,libraryId,emulatorId,gameRoot:rootPath,folderRoot:rootPath,coverName,coverUrl:g.matched?base+encodeURIComponent(g.system)+'&name='+encodeURIComponent(coverName):'',coverCacheKey:g.matched?'libretro|'+g.system+'|'+coverName.toLowerCase():''}});
   const merged=mergeScannedMetadata(added,previousById);
   for(const id of platforms){const profile=emulatorProfiles[id]?.emulatorId===emulatorId?emulatorProfiles[id]:{};emulatorProfiles[id]={...profile,emulatorId,gameRoot:rootPath}}
   const rootKey=String(rootPath).replace(/\\/g,'/').replace(/\/+$/,'').toLowerCase()+'/',sameRoot=g=>{const p=String(g.folderPath||'').replace(/\\/g,'/').toLowerCase();return p.startsWith(rootKey)||g.gameRoot===rootPath||g.folderRoot===rootPath||String(g.folderName||'').toLowerCase()===rootName};
   customGames=customGames.filter(g=>!(g.folderScan&&(g.libraryId===libraryId||g.emulatorId===emulatorId&&sameRoot(g))));
   customGames.push(...merged);rebuildGames();
   try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles))}catch(err){throw new Error('A biblioteca ultrapassou o espaço de armazenamento disponível.')}
   if(tab==='games'||tab==='emus')renderMain();renderDashboard();$('#rescanLibrary').hidden=false;
   if(window.autoFixLibrary)setTimeout(()=>autoFixLibrary(),300);
   const report=result.report||[],matched=report.reduce((n,r)=>n+(r.matched||0),0),total=report.reduce((n,r)=>n+(r.total||0),0);
   $('#libraryScanStatus').textContent=`${added.length} jogos catalogados · ${matched} nomes identificados por DAT/CRC · ${Math.max(0,total-matched)} aguardam reconhecimento. Arquivos originais preservados.`;
   toast(`${added.length} jogos organizados; ${matched} identificados por catálogo.`);smartSchedule(700);return;
  }
  // Fallback compatível com bibliotecas sem estrutura de pastas reconhecível.
  const extensions=[...new Set([...platforms.flatMap(id=>ROM_FORMATS[emulatorId][id]),'lnk'])];
  const result=await bridgeRequest('/scan-folder',{system:platforms[0],path:rootPath,extensions});
  const groups=classifyEmulatorFolder(result.games||[],rootPath,emulatorId,platforms),selectedRootName=String(rootPath).split(/[\\/]/).pop().toLowerCase(),previousById=new Map(customGames.map(game=>[game.id,game]));
  for(const id of platforms){const profile=emulatorProfiles[id]?.emulatorId===emulatorId?emulatorProfiles[id]:{};emulatorProfiles[id]={...profile,emulatorId,gameRoot:rootPath};customGames=customGames.filter(g=>!(g.folderScan&&g.system===id&&(g.emulatorId===emulatorId||g.gameRoot===rootPath||g.folderRoot===rootPath||String(g.folderName||'').toLowerCase()===selectedRootName||g.folderName===rootPath)));customGames.push(...mergeScannedMetadata(groups[id]||[],previousById))}
  rebuildGames();try{localStorage.setItem('arcade_custom_games',JSON.stringify(customGames))}catch(err){toast('A biblioteca ultrapassou o espaço disponível.')}if(tab==='games'||tab==='emus')renderMain();renderDashboard();localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles));
  $('#libraryScanStatus').textContent=groups._count+' jogos classificados em '+platforms.length+' plataformas. '+(result.truncated?'A varredura atingiu o limite de segurança; revise a pasta.':'');$('#rescanLibrary').hidden=false;toast(groups._count+' jogos distribuídos pelos sistemas de '+emu.name+'.');if(window.autoFixLibrary)setTimeout(()=>autoFixLibrary(),300);else smartSchedule(700);
 }catch(err){if(err.name!=='AbortError'){console.error(err);$('#libraryScanStatus').textContent=err.message;toast('Falha ao examinar a pasta: '+err.message)}}
 finally{button.disabled=false}
}
async function rescanLibraryFolder(){return scanLibraryFolder()}
function indexLibraryItems(items,platform,emulatorId,folderName,supported,companions=new Set()){
 const system=sysById(platform),ignoredDirs=new Set(),supportedSet=new Set(supported),special=[];let ignored=0;
 const normalized=items.map(x=>({...x,path:String(x.path||x.name).replace(/\\/g,'/'),ext:(x.name.split('.').pop()||'').toLowerCase()}));
 const lowerPaths=new Set(normalized.map(x=>x.path.toLowerCase()));
 for(const f of normalized){const p=f.path.toLowerCase();
  if(platform==='ps3'&&/^(.*?)(?:\/|^)ps3_game\/usrdir\/eboot\.bin$/.test(p)){const gamePath=f.path.replace(/(?:\/|^)PS3_GAME\/USRDIR\/EBOOT\.BIN$/i,'');special.push({title:gamePath.split('/').pop()||folderName||'Jogo PS3',path:gamePath,format:'PASTA PS3',installOnly:false});ignoredDirs.add(gamePath.toLowerCase())}
  if(platform==='wiiu'&&/^(.*?)(?:\/|^)code\/main\.rpx$/.test(p)){const gamePath=f.path.replace(/(?:\/|^)code\/main\.rpx$/i,'');special.push({title:gamePath.split('/').pop()||'Jogo Wii U',path:gamePath,format:'PASTA WII U',installOnly:false});ignoredDirs.add(gamePath.toLowerCase())}
 }
 const games=special.map(g=>({id:'folder_'+platform+'_'+simpleHash((platform+'|'+g.path).toLowerCase()),system:platform,title:g.title,genre:'Arquivo local',year:'Biblioteca local',symbol:'🎮',colors:system?.colors||['#425c86','#17243e'],fileName:g.title,folderPath:g.path,format:g.format,folderScan:true,folderName,installOnly:g.installOnly,custom:true})),seen=new Set(special.map(g=>g.path.toLowerCase()));
 const insideIgnoredFolder=path=>{let current=path;while(current){if(ignoredDirs.has(current))return true;const slash=current.lastIndexOf('/');if(slash<0)break;current=current.slice(0,slash)}return false};
 for(const f of normalized){
  const relLower=f.path.toLowerCase();if(insideIgnoredFolder(relLower))continue;
  if(companions.has(relLower))continue;
  if(!supportedSet.has(f.ext))continue;
  if(f.ext==='bin'&&lowerPaths.has(f.path.replace(/\.bin$/i,'.cue').toLowerCase()))continue;
  const isInstallOnly=(platform==='ps3'&&f.ext==='pkg')||(platform==='3ds'&&f.ext==='cia');
  const idKey=(platform+'|'+f.path).toLowerCase();if(seen.has(f.path.toLowerCase()))continue;seen.add(f.path.toLowerCase());
  const title=f.archiveTitle||f.name.replace(/\.[^.]+$/,'').replace(/[._-]+/g,' ').trim()||f.name;
  const conditionalArchive=['zip','7z','rar'].includes(f.ext)&&(emulatorId==='retroarch');
  games.push({id:'folder_'+platform+'_'+simpleHash(idKey),system:platform,title,genre:isInstallOnly?'Pacote para instalar':conditionalArchive?'Compactado · conteúdo analisado':'Arquivo local',year:f.archiveInspected?'Conteúdo do arquivo analisado':'Biblioteca local',symbol:'🎮',colors:system?.colors||['#425c86','#17243e'],fileName:f.name,folderPath:f.path,format:f.ext.toUpperCase(),archiveTitle:f.archiveTitle||'',archiveMainEntry:f.archiveMainEntry||'',archiveEntryCount:f.archiveEntryCount||0,archiveDetectedSystem:f.detectedSystem||'',archiveInspected:!!f.archiveInspected,folderScan:true,folderName,installOnly:isInstallOnly,custom:true});
 }
 ignored=Math.max(ignored,normalized.length-(games.length-special.length));
 return{games,ignored};
}
function simpleHash(value){let h=2166136261;for(let i=0;i<value.length;i++){h^=value.charCodeAt(i);h=Math.imul(h,16777619)}return(h>>>0).toString(36)}
function mergeScannedMetadata(incoming,previousById){
 const overrides=ovLoad();
 return incoming.map(game=>{
  const old=previousById.get(game.id);
  if(old){
   const oldRaw=String(old.rawName||old.fileName||old.title||'').replace(/\.[^.]+$/,'').toLowerCase();
   const newRaw=String(game.fileName||game.title||'').replace(/\.[^.]+$/,'').toLowerCase();
   if(oldRaw===newRaw){
    ['rawName','smartV','coverUrl','coverCacheKey','coverAuto','coverSerial','coverName'].forEach(key=>{if(old[key]!==undefined)game[key]=old[key]});
    if(old.um===false){game.title=old.title;game.um=false;game.year=old.year||'Nome corrigido por você'}
    else if(old.smartV===SMART_V&&old.title){game.title=old.title}
   }
  }
  const override=overrides[ovKey(game.folderPath)];
  if(override){
   if(override.title){game.title=override.title;game.um=false;game.year='Nome corrigido por você'}
   if(override.coverName){game.coverName=override.coverName;game.coverUrl='http://127.0.0.1:47831/cover?system='+encodeURIComponent(game.system)+'&name='+encodeURIComponent(override.coverName);game.coverCacheKey='libretro|'+game.system+'|'+override.coverName.toLowerCase()}
  }
  return game;
 });
}
$('#scanLibrary').addEventListener('click',scanLibraryFolder);
$('#rescanLibrary').addEventListener('click',rescanLibraryFolder);
async function openEmulatorConfig(emulatorId){
 $('#emulatorSelect').innerHTML=emulators.map(e=>`<option value="${e.id}">${e.name} — ${e.tag}</option>`).join('');
 $('#emulatorSelect').value=emulatorId;
 fillEmulatorPlatforms();
 $('#emulatorModal').classList.add('open');
 $('#localBridgeToken').value=localStorage.getItem('arcade_local_bridge_token')||'';
 updateLibraryFolderStatus($('#emulatorPlatformSelect').value);
}
$('#emulatorSelect').addEventListener('change',fillEmulatorPlatforms);
$('#emulatorPlatformSelect').addEventListener('change',()=>{
 const emu=emulators.find(e=>e.id===$('#emulatorSelect').value),profile=emulatorProfiles[$('#emulatorPlatformSelect').value],same=profile?.emulatorId===emu?.id;
 $('#emulatorUrl').value=same&&profile.url&&profile.url!=='undefined'?profile.url:'';$('#localEmulatorExe').value=same?profile.exePath||'':'';$('#localGamesFolder').value=same?profile.gameRoot||'':'';$('#localArgs').value=same?profile.launchArgs&&!profile.launchArgs.includes('caminho')?profile.launchArgs:defaultLaunchArgs(emu?.id,$('#emulatorPlatformSelect').value):defaultLaunchArgs(emu?.id,$('#emulatorPlatformSelect').value);
 refreshFormatGuide();
 updateLibraryFolderStatus($('#emulatorPlatformSelect').value);
});
$('#saveEmulator').addEventListener('click',async()=>{
 const emulatorId=$('#emulatorSelect').value;
 const platformId=$('#emulatorPlatformSelect').value;
 const url=$('#emulatorUrl').value.trim().replace(/^undefined$/,'');
   const exePath=$('#localEmulatorExe').value.trim(),gameRoot=$('#localGamesFolder').value.trim(),launchArgs=$('#localArgs').value.trim()||defaultLaunchArgs(emulatorId,platformId);
  if(exePath||gameRoot){
   if(!exePath||!gameRoot)return toast('Informe o executável do emulador e a pasta dos jogos.');
   const emu=emulators.find(e=>e.id===emulatorId),targets=(emu?.platforms||[]).filter(id=>(ROM_FORMATS[emulatorId]?.[id]||[]).length);
   if(!targets.length)return toast('Não há formatos cadastrados para este emulador.');
   localStorage.setItem('arcade_local_bridge_token',$('#localBridgeToken').value.trim());
   try{for(const id of targets){const extensions=ROM_FORMATS[emulatorId][id],args=id===platformId?launchArgs:defaultLaunchArgs(emulatorId,id);await bridgeRequest('/configure',{system:id,exe:exePath,root:gameRoot,args,extensions});emulatorProfiles[id]={...(emulatorProfiles[id]||{}),emulatorId,url,exePath,gameRoot,launchArgs:args}}}catch(err){localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles));return toast('Não consegui configurar todos os sistemas: '+err.message)}
   localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles));$('#emulatorModal').classList.remove('open');renderEmulators();renderDashboard();toast(emu.name+' configurado para '+targets.length+' plataformas compatíveis.');return
  }if(!url){let folder=null;try{folder=await readLibraryFolder(platformId)}catch{}if(!folder&&!customGames.some(g=>g.folderScan&&g.system===platformId))return toast('Escolha o emulador ou a pasta de jogos primeiro.');emulatorProfiles[platformId]={emulatorId,url:''};localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles));$('#emulatorModal').classList.remove('open');renderEmulators();renderDashboard();toast(`Pasta de jogos vinculada para ${systems.find(s=>s.id===platformId)?.name}.`);return}
 emulatorProfiles[platformId]={emulatorId,url};
 localStorage.setItem('arcade_emulator_profiles',JSON.stringify(emulatorProfiles));
 $('#emulatorModal').classList.remove('open');
 renderEmulators();
 renderDashboard();
 toast(`Integração salva para ${systems.find(s=>s.id===platformId)?.name}.`);
});
$('#localBridgeToken').addEventListener('input',e=>localStorage.setItem('arcade_local_bridge_token',e.target.value.trim()));
$('#cancelEmulator').addEventListener('click',()=>$('#emulatorModal').classList.remove('open'));
$('#emulatorModal').addEventListener('click',e=>{if(e.target.id==='emulatorModal')$('#emulatorModal').classList.remove('open')});
