/* mimic — integrações: jogos de PC instalados (Steam/Epic/GOG), jogos do mimic na Steam,
   bandeja/iniciar com o Windows e aviso de conquista na tela. */
(function(){
 'use strict';
 const $=s=>document.querySelector(s);
 const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
 const el=(t,c,h)=>{const e=document.createElement(t);if(c)e.className=c;if(h!=null)e.innerHTML=h;return e};
 const call=(r,b)=>bridgeRequest(r,b||{});
 const say=m=>{try{toast(m)}catch(e){}};
 const STORE={steam:'Steam',epic:'Epic Games',gog:'GOG'};
 const AUTO_KEY='arcade_pc_autoimport';

 /* ---------- jogos de PC na biblioteca ---------- */
 function pcGameObject(g){
  return {id:g.gameId,system:'pc',title:g.title,genre:STORE[g.store]||'PC',year:'Instalado',symbol:'🖥️',colors:['#3d5a80','#141f33'],custom:true,
   pcStore:g.store,pcStoreId:g.storeId,pcFolder:g.folder,
   coverUrl:'http://127.0.0.1:47831/cover/pc?store='+encodeURIComponent(g.store)+'&id='+encodeURIComponent(g.storeId)+'&title='+encodeURIComponent(g.title),
   coverCacheKey:'pc|'+g.store+'|'+g.storeId};
 }
 const inLibrary=id=>customGames.some(x=>x.id===id);

 async function launchPc(game){
  try{await call('/pc/launch',{gameId:game.id,title:game.title,store:game.pcStore,storeId:game.pcStoreId});say('Abrindo '+game.title+' pela '+(STORE[game.pcStore]||'loja')+'.')}
  catch(e){say('Não foi possível abrir: '+e.message)}
 }

 // Jogos instalados depois entram sozinhos (se o jogador ligou a opção).
 async function autoImport(){
  let on=false;try{on=localStorage.getItem(AUTO_KEY)==='1'}catch(e){}
  if(!on)return;
  try{const r=await call('/pc/scan');const novos=(r.games||[]).filter(g=>!inLibrary(g.gameId));if(novos.length){saveAddedGames(novos.map(pcGameObject),'pc');say(novos.length+' jogo(s) de PC novo(s) na biblioteca.')}}catch(e){}
 }

 /* ---------- Steam: jogo do mimic como "não-Steam" ---------- */
 let steam=null;
 async function steamStatus(){try{steam=await call('/steam/status')}catch(e){steam=null}return steam}
 const onSteam=id=>!!(steam&&(steam.items||[]).includes(id));

 async function coverDataUrl(game){
  try{
   let blob=null;
   if(typeof readCoverBlob==='function'&&typeof gameCoverCacheKey==='function')blob=await readCoverBlob(gameCoverCacheKey(game));
   if(!blob&&game.coverUrl){const r=await fetch(game.coverUrl);if(r.ok)blob=await r.blob()}
   if(!blob){const img=document.querySelector('.tile.game[data-id="'+CSS.escape(game.id)+'"] .cover-art');if(img&&img.src){const r=await fetch(img.src);if(r.ok)blob=await r.blob()}}
   if(!blob||blob.size>12e6)return '';
   return await new Promise(ok=>{const fr=new FileReader();fr.onload=()=>ok(String(fr.result||''));fr.onerror=()=>ok('');fr.readAsDataURL(blob)});
  }catch(e){return ''}
 }
 async function toggleSteam(game){
  try{
   const r=onSteam(game.id)?await call('/steam/remove',{gameId:game.id}):await call('/steam/add',{gameId:game.id,title:game.title,image:await coverDataUrl(game)});
   steam=r;say(r.running?'Pronto. A Steam está aberta: atualizo os atalhos assim que você fechar a Steam.':(onSteam(game.id)?game.title+' está na Steam. Abra a Steam para ver.':game.title+' saiu da Steam.'));
  }catch(e){say(e.message)}
 }

 /* ---------- Configurações ---------- */
 function section(id,title,html){
  if(document.getElementById(id))return null;
  const anchor=$('#settingsModal .modal-actions');if(!anchor)return null;
  const s=el('div','library-scan hx-fields');s.id=id;s.innerHTML='<h3 style="margin:0 0 4px;font-size:15px">'+title+'</h3>'+html;
  anchor.before(s);return s;
 }
 const chk=(id,label)=>'<label class="cs-chk"><input type="checkbox" id="'+id+'"> '+label+'</label>';

 function buildPcSection(){
  const s=section('igPc','Biblioteca: jogos de PC instalados',
   '<p class="bridge-help">Procura os jogos instalados pela <b>Steam</b>, <b>Epic Games</b> e <b>GOG</b> neste PC. Eles abrem pela própria loja (conquistas, nuvem e overlay da loja continuam funcionando) e o mimic conta o tempo de jogo.</p>'+
   chk('igAuto','Adicionar sozinho os jogos que eu instalar depois')+
   '<div class="hx-row"><button class="primary" type="button" id="igScan">Procurar jogos instalados</button></div><div id="igList" class="ig-list"></div><p class="hx-note" id="igStatus" role="status"></p>');
  if(!s)return;
  const st=t=>$('#igStatus').textContent=t;
  try{$('#igAuto').checked=localStorage.getItem(AUTO_KEY)==='1'}catch(e){}
  $('#igAuto').onchange=e=>{try{localStorage.setItem(AUTO_KEY,e.target.checked?'1':'')}catch(_){}if(e.target.checked)autoImport()};
  $('#igScan').onclick=async()=>{
   st('Procurando…');const list=$('#igList');list.replaceChildren();
   let r;try{r=await call('/pc/scan')}catch(e){return st(e.message)}
   const games=r.games||[];if(!games.length)return st('Nenhum jogo da Steam, Epic ou GOG encontrado neste PC.');
   const novos=games.filter(g=>!inLibrary(g.gameId));
   st(games.length+' jogo(s) encontrado(s)'+(games.length-novos.length?' · '+(games.length-novos.length)+' já estão na biblioteca':'')+'.');
   for(const g of games){
    const has=inLibrary(g.gameId),row=el('label','ig-item'+(has?' on':''));
    row.innerHTML='<input type="checkbox" '+(has?'checked disabled':'checked')+' data-id="'+esc(g.gameId)+'"><span><b>'+esc(g.title)+'</b><small>'+esc(STORE[g.store]||g.store)+(has?' · já na biblioteca':'')+'</small></span>';
    list.append(row);
   }
   if(novos.length){
    const b=el('button','primary','Adicionar à biblioteca');b.type='button';
    b.onclick=()=>{const ids=new Set([...list.querySelectorAll('input:checked:not(:disabled)')].map(x=>x.dataset.id));const add=novos.filter(g=>ids.has(g.gameId)).map(pcGameObject);
     if(!add.length)return st('Nenhum jogo marcado.');saveAddedGames(add,'pc');st(add.length+' jogo(s) adicionado(s). Eles aparecem em Sistemas › PC (Windows).');b.remove();list.querySelectorAll('input:checked').forEach(x=>{x.disabled=true;x.closest('.ig-item').classList.add('on')})};
    const row=el('div','hx-row');row.append(b);list.after(row);
   }
  };
 }

 function buildSteamSection(){
  const s=section('igSteam','Biblioteca: jogos do mimic na Steam',
   '<p class="bridge-help">Em <b>Opções do jogo</b> (tecla X) use <b>Adicionar à Steam</b>: o jogo aparece na biblioteca da Steam como "jogo não-Steam", com a capa do mimic, e abre pelo mimic (funciona até no Steam Deck/Modo Big Picture). O mimic só mexe nos atalhos dele e guarda uma cópia do arquivo da Steam antes.</p>'+
   '<p class="hx-note" id="igSteamInfo">Consultando…</p><div class="hx-row"><button class="secondary" type="button" id="igSteamSync">Atualizar a Steam agora</button></div>');
  if(!s)return;
  const info=async()=>{const r=await steamStatus();const e=$('#igSteamInfo');if(!e)return;
   e.textContent=!r?'Não consegui consultar.':!r.steam?'A Steam não está instalada neste PC.':!r.account?'Abra a Steam e entre na sua conta uma vez para eu achar a biblioteca.':
    (r.items.length+' jogo(s) do mimic na Steam.')+(r.pending?' Aguardando a Steam fechar para atualizar.':'')+(r.message&&!r.pending?' '+r.message:'')};
  $('#igSteamSync').onclick=async()=>{try{steam=await call('/steam/sync');info();say(steam.pending?'Feche a Steam: atualizo assim que ela fechar.':'Steam atualizada.')}catch(e){say(e.message)}};
  info();
 }

 function buildWindowSection(){
  const s=section('igWin','Janela e Windows',
   chk('igConsole','Modo console: transição em tela cheia ao abrir um jogo e menu durante o jogo (atalho abaixo, ou botão Guia/PS do controle)')+chk('igPause','Pausar o jogo enquanto o menu do jogo está aberto (o som também pausa)')+chk('igTray','Ao fechar, deixar o mimic na bandeja do Windows (perto do relógio), cuidando dos saves e atualizações')+
   chk('igBoot','Iniciar junto com o Windows (abre direto na bandeja, sem atrapalhar)')+
   '<p class="hx-note">Com a bandeja desligada, o X fecha o mimic de vez. Com ela ligada, para fechar de vez: botão direito no ícone do mimic na bandeja › Sair.</p>'+
   '<label for="igHotkey" style="display:block;margin-top:14px">Atalho do menu do jogo (teclado)</label><select id="igHotkey"><option value="shift+esc">Shift + Esc (padrão)</option><option value="shift+tab">Shift + Tab (como na Steam)</option><option value="shift+f1">Shift + F1</option></select>'+
   '<p class="hx-note">No controle: botão Guia (Xbox) ou PS (PlayStation), ou Back + Start segurados por 1 s. Troque o atalho se ele conflitar com algum jogo.</p>'+
   '<label for="igGhTok" style="display:block;margin-top:14px">Token do GitHub (opcional)</label><input id="igGhTok" type="password" autocomplete="off" maxlength="200" placeholder="Sem token: até 60 consultas por hora">'+
   '<p class="hx-note">Sem token o GitHub limita a 60 consultas por hora, e a página dos jogos para de carregar se você navegar muito. Crie um token sem nenhuma permissão em github.com › Settings › Developer settings › Personal access tokens. Ele fica guardado protegido pelo Windows. Para apagar, digite um traço (-).</p>'+
   '<label for="igMotion" style="display:block;margin-top:14px">Animações e rolagem suave</label><select id="igMotion"><option value="on">Ligadas (recomendado)</option><option value="auto">Seguir o Windows ("Mostrar animações")</option><option value="off">Desligadas</option></select>'+
   '<label for="igText" style="display:block;margin-top:14px">Tamanho do texto e dos botões</label><select id="igText"><option value="1">Normal</option><option value="1.15">Grande</option><option value="1.3">Muito grande (para jogar longe da tela)</option></select>'+
   '<p class="hx-note">Rolagem com desaceleração, transições entre páginas e animações de instalação. Desligue se preferir menos movimento na tela.</p>');
  if(!s)return;
  const tx=$('#igText');tx.value=window.hubTextZoom?hubTextZoom.get():'1';tx.onchange=()=>{if(window.hubTextZoom)hubTextZoom.set(tx.value);say(tx.value==='1'?'Texto no tamanho normal.':'Texto maior.')};
  const mo=$('#igMotion');if(window.HubMotion)mo.value=HubMotion.get();mo.onchange=()=>{if(window.HubMotion)HubMotion.set(mo.value);say(mo.value==='off'?'Animações desligadas.':mo.value==='auto'?'Seguindo o Windows.':'Animações ligadas.')};
  call('/settings/get').then(x=>{$('#igTray').checked=!!x.closeToTray;$('#igConsole').checked=x.consoleMode!==false;$('#igPause').checked=x.pauseOnMenu!==false;$('#igBoot').checked=!!x.startWithWindows;$('#igHotkey').value=x.sessionHotkey||'shift+esc';$('#igGhTok').placeholder=x.githubTokenSet?'Token guardado (digite outro para trocar, ou - para apagar)':'Sem token: até 60 consultas por hora'}).catch(()=>{});
 $('#igHotkey').onchange=e=>call('/settings/set',{sessionHotkey:e.target.value}).then(()=>say('Atalho salvo. Vale a partir do próximo jogo aberto (ou em até 2 s no jogo atual).')).catch(err=>say(err.message));
 $('#igGhTok').onchange=e=>{const v=e.target.value.trim();if(!v)return;call('/settings/set',{githubToken:v}).then(()=>{e.target.value='';e.target.placeholder=v==='-'?'Sem token: até 60 consultas por hora':'Token guardado (digite outro para trocar, ou - para apagar)';say(v==='-'?'Token apagado.':'Token guardado.')}).catch(err=>say(err.message))};
  $('#igPause').onchange=e=>call('/settings/set',{pauseOnMenu:e.target.checked}).then(()=>say('Preferência salva.')).catch(err=>say(err.message));
 $('#igConsole').onchange=e=>call('/settings/set',{consoleMode:e.target.checked}).then(()=>{window.HubSession&&HubSession.setEnabled(e.target.checked);say('Preferência salva.')}).catch(err=>say(err.message));
 $('#igTray').onchange=e=>call('/settings/set',{closeToTray:e.target.checked}).then(()=>say('Preferência salva.')).catch(err=>say(err.message));
  $('#igBoot').onchange=e=>call('/system/autostart',{on:e.target.checked}).then(r=>{e.target.checked=!!r.on;say(r.on?'O mimic vai iniciar com o Windows.':'O mimic não inicia mais com o Windows.')}).catch(err=>say(err.message));
 }

 function buildRaSection(){
  const s=section('igRa','Recursos extras: aviso de conquista',
   chk('igRaToast','Mostrar um aviso no canto da tela quando eu desbloquear uma conquista do RetroAchievements durante o jogo')+
   '<p class="hx-note">Usa o usuário e a chave do RetroAchievements informados acima. Aparece por cima de jogos em janela ou em "tela cheia sem borda"; em tela cheia exclusiva o Windows não deixa nada por cima.</p>'+
   '<div class="hx-row"><button class="secondary" type="button" id="igRaTest">Mostrar um aviso de teste</button></div>');
  if(!s)return;
  call('/settings/get').then(x=>{$('#igRaToast').checked=!!x.raToasts}).catch(()=>{});
  $('#igRaToast').onchange=e=>call('/settings/set',{raToasts:e.target.checked}).catch(err=>say(err.message));
  $('#igRaTest').onclick=()=>call('/ra/toast-test').catch(e=>say(e.message));
 }

 /* Screenshots na conta do Internet Archive.
    O login é no navegador do computador (Google) ou com e-mail e senha; o mimic guarda só as duas chaves da API. */
 function buildUpdateSection(){
  const s=section('igUpd','Recursos extras: atualização do mimic',
   chk('igAutoUpd','Atualizar o mimic sozinho: baixa e confere a versão nova em segundo plano e instala quando você fechar o mimic')+
   '<p class="hx-note" id="igUpdInfo"></p>');
  if(!s)return;
  call('/settings/get').then(x=>{$('#igAutoUpd').checked=!!x.autoUpdateHub;$('#igUpdInfo').textContent='Versão instalada: '+x.version+(x.updateReady?' · versão '+x.updateReady+' pronta: entra quando você fechar o mimic.':'')+(!x.updateOfficial&&!x.updateUrl?' · Esta cópia ainda não tem endereço de atualização configurado.':'')}).catch(()=>{});
  $('#igAutoUpd').onchange=e=>call('/settings/set',{autoUpdateHub:e.target.checked}).then(()=>say('Preferência salva.')).catch(err=>say(err.message));
 }

 /* Radar: saúde das fontes do catálogo próprio */
 function buildRadarSection(){
  const s=section('igRadar','Recursos extras: Radar de ports (catálogo próprio)',
   '<p class="bridge-help">O mimic cruza vários catálogos públicos (Recompendium, Recompedia, PortedGames, AllRecomps, Awesome Decomp Games, Scenegaming, Gameport, decomps.net e o RecompLauncher) e monta a própria base de ports. Se um site sai do ar, o mimic continua com o último dado bom dele até ele voltar.</p>'+
   '<div id="igRadarList" class="ig-list"></div><div class="hx-row"><button class="secondary" type="button" id="igRadarGo">Atualizar agora</button></div><p class="hx-note" id="igRadarSt"></p>');
  if(!s)return;
  const when=iso=>{if(!iso)return 'nunca';const m=(Date.now()-Date.parse(iso))/6e4;return m<2?'agora':m<60?'há '+Math.round(m)+' min':m<1440?'há '+Math.round(m/60)+' h':'há '+Math.round(m/1440)+' dia(s)'};
  const ST={'ok':['🟢','no ar'],'cópia':['🟡','fora do ar: usando o último dado'],'arquivo':['🟠','fora do ar: usando a cópia do Internet Archive'],'fora do ar':['🔴','fora do ar, sem dados ainda'],'aguardando':['⚪','aguardando a primeira leitura']};
  const draw=async()=>{
   let r;try{r=await call('/radar/status')}catch(e){$('#igRadarSt').textContent=e.message;return}
   const l=$('#igRadarList');l.replaceChildren();
   for(const x of r.sources){const st=ST[x.state]||['⚪',x.state||''];const row=el('div','ig-item');
    row.innerHTML='<span>'+st[0]+'</span><span><b>'+esc(x.name)+'</b><small>'+esc(st[1])+(x.items?' · '+x.items+' itens':'')+' · última leitura boa '+esc(when(x.lastOk))+(x.error&&x.state!=='ok'?' · '+esc(x.error):'')+'</small></span>';l.append(row)}
   $('#igRadarSt').textContent=(r.running?'Atualizando… ':'')+r.entries+' projetos na base · montada '+when(r.lastMerge)+'.';
   if(r.running)setTimeout(draw,4000);
  };
  $('#igRadarGo').onclick=async()=>{try{await call('/radar/refresh',{force:true});say('Radar atualizando em segundo plano.');setTimeout(draw,1500)}catch(e){say(e.message)}};
  draw();
 }

 function build(){buildPcSection();buildSteamSection();buildWindowSection();buildRaSection();buildUpdateSection();buildRadarSection()}
 build();
 const sm=$('#settingsModal');
 if(sm)new MutationObserver(()=>{if(sm.classList.contains('open'))build()}).observe(sm,{attributes:true,attributeFilter:['class']});

 steamStatus();
 setTimeout(autoImport,8000);

 window.Integracoes={launchPc,toggleSteam,onSteam,steamStatus,pcGameObject};
})();
