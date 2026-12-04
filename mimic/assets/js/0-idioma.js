/* mimic — idioma. "auto" segue o idioma do Windows; o jogador também pode escolher.
   Traduz a introdução, o menu lateral, as abas e as categorias das configurações. */
(function(){
 'use strict';
 const KEY='arcade_lang';
 const LANGS=[['auto','Automático (idioma do Windows)'],['pt-BR','Português (Brasil)'],['en','English'],['es','Español']];
 const D={
  'pt-BR':{
   'side.home':'Início','side.games':'Biblioteca','side.systems':'Sistemas','side.ports':'Ports','side.retro':'Emulação','side.search':'Buscar','side.add':'Adicionar jogos','side.sound':'Áudio: Música e efeitos','side.settings':'Configurações',
   'desc.home':'Continue de onde parou','desc.games':'Os seus jogos','desc.systems':'Escolha um console','desc.ports':'Jogos refeitos para PC','desc.retro':'Conheça os jogos de cada console','desc.search':'Procure jogos e consoles','desc.add':'Coloque os seus jogos no mimic','desc.sound':'Música do menu e efeitos','desc.settings':'Emuladores, nuvem, texto e mais',
   'cat.downloads':'Fonte de downloads','cat.dl':'Downloads','cat.lib':'Biblioteca e capas','cat.emus':'Emuladores','cat.audio':'Áudio','cat.cloud':'Saves e screenshots','cat.extras':'Conquistas e atualizações','cat.adv':'Avançado','cat.about':'Sobre',
   'ob.welcome':'Bem-vindo ao mimic','ob.welcomeSub':'Todos os seus jogos — de emulador, ports para PC e jogos de PC — em um lugar só, para jogar com o controle.','ob.lang':'Idioma',
   'ob.whatTitle':'O que o mimic faz',
   'ob.what1':'Jogos de emulador','ob.what1d':'Organiza suas ROMs com capas e abre cada jogo no emulador certo (RetroArch, PCSX2, Dolphin…).',
   'ob.what2':'Ports para PC','ob.what2d':'Instala e atualiza versões nativas para PC de jogos clássicos, conferindo cada download.',
   'ob.what3':'Jogos de PC','ob.what3d':'Traz seus jogos da Steam, Epic e GOG para a mesma biblioteca.',
   'ob.what4':'Saves protegidos','ob.what4d':'Faz backup depois de cada partida e pode guardar no seu próprio Google Drive.',
   'ob.cloudTitle':'Sua conta, seus dados','ob.cloudSub':'Entrando com Google, o mimic guarda tudo no seu próprio Google Drive — sem servidor do mimic. Como convidado, tudo fica só neste PC.','ob.c1':'Perfil','ob.c1d':'Nickname, avatar, nível e XP pelo seu tempo de jogo real.','ob.c2':'Galeria','ob.c2d':'Ctrl+F12 durante o jogo tira um screenshot da janela do jogo.','ob.c3':'Mimic Cloud','ob.c3d':'Saves vão para a nuvem ao fechar o jogo e voltam em qualquer PC.','ob.c4':'Privacidade','ob.c4d':'Sem senha no mimic e acesso só à pasta oculta do app no seu Drive.',
   'ob.bringTitle':'Traga suas coisas','ob.bringSub':'Tudo opcional — dá para fazer depois pelo botão ＋ ou nas Configurações.',
   'ob.bring1':'Adicionar pasta de jogos (ROMs)','ob.bring2':'Importar jogos da Steam, Epic e GOG','ob.bring3':'Instalar ou encontrar emuladores','ob.bring4':'Ver o catálogo de ports',
   'ob.found':'Encontrado neste PC:','ob.none':'Nada encontrado ainda.',
   'ob.ctrlTitle':'Como usar','ob.ctrl1':'Enter — abrir / jogar','ob.ctrl2':'Esc — voltar','ob.ctrl3':'X — opções do jogo','ob.ctrl4':'Q / E — trocar de aba','ob.ctrl5':'F1 — menu rápido','ob.ctrl6':'Controle (Xbox/PlayStation) funciona em toda a interface.',
   'ob.next':'Continuar','ob.back':'Voltar','ob.skip':'Pular','ob.start':'Começar a jogar','ob.again':'Ver a introdução de novo','ob.partial':'Por enquanto, só a introdução, os menus e as categorias estão traduzidos; o restante segue em português.'
  },
  'en':{
   'side.home':'Home','side.games':'Library','side.systems':'Systems','side.ports':'Ports','side.retro':'Emulation','side.search':'Search','side.add':'Add games','side.sound':'Audio: music and effects','side.settings':'Settings',
   'desc.home':'Pick up where you left off','desc.games':'Your games','desc.systems':'Pick a console','desc.ports':'Games remade for PC','desc.retro':'Discover games for each console','desc.search':'Find games and consoles','desc.add':'Put your games in mimic','desc.sound':'Menu music and effects','desc.settings':'Emulators, cloud, text and more',
   'cat.downloads':'Download source','cat.dl':'Downloads','cat.lib':'Library and covers','cat.emus':'Emulators','cat.audio':'Audio','cat.cloud':'Saves and screenshots','cat.extras':'Achievements and updates','cat.adv':'Advanced','cat.about':'About',
   'ob.welcome':'Welcome to mimic','ob.welcomeSub':'All your games — emulated, PC ports and PC games — in one place, made for playing with a controller.','ob.lang':'Language',
   'ob.whatTitle':'What mimic does',
   'ob.what1':'Emulated games','ob.what1d':'Organizes your ROMs with box art and opens each game in the right emulator (RetroArch, PCSX2, Dolphin…).',
   'ob.what2':'PC ports','ob.what2d':'Installs and updates native PC versions of classic games, verifying every download.',
   'ob.what3':'PC games','ob.what3d':'Brings your Steam, Epic and GOG games into the same library.',
   'ob.what4':'Safe saves','ob.what4d':'Backs up after every session and can keep them in your own Google Drive.',
   'ob.cloudTitle':'Your account, your data','ob.cloudSub':'Sign in with Google and mimic keeps everything in your own Google Drive — no mimic server. As a guest, everything stays on this PC.','ob.c1':'Profile','ob.c1d':'Nickname, avatar, level and XP from your real playtime.','ob.c2':'Gallery','ob.c2d':'Ctrl+F12 during a game captures the game window.','ob.c3':'Mimic Cloud','ob.c3d':'Saves go to the cloud when you quit and come back on any PC.','ob.c4':'Privacy','ob.c4d':'No password in mimic, and access only to the app\'s hidden folder in your Drive.',
   'ob.bringTitle':'Bring your stuff','ob.bringSub':'All optional — you can do it later with the ＋ button or in Settings.',
   'ob.bring1':'Add a games folder (ROMs)','ob.bring2':'Import Steam, Epic and GOG games','ob.bring3':'Install or find emulators','ob.bring4':'Browse the ports catalog',
   'ob.found':'Found on this PC:','ob.none':'Nothing found yet.',
   'ob.ctrlTitle':'How to use it','ob.ctrl1':'Enter — open / play','ob.ctrl2':'Esc — back','ob.ctrl3':'X — game options','ob.ctrl4':'Q / E — switch tabs','ob.ctrl5':'F1 — quick menu','ob.ctrl6':'Controllers (Xbox/PlayStation) work across the whole interface.',
   'ob.next':'Continue','ob.back':'Back','ob.skip':'Skip','ob.start':'Start playing','ob.again':'Show the introduction again','ob.partial':'For now only the introduction, menus and categories are translated; the rest is still in Portuguese.'
  },
  'es':{
   'side.home':'Inicio','side.games':'Biblioteca','side.systems':'Sistemas','side.ports':'Ports','side.retro':'Emulación','side.search':'Buscar','side.add':'Añadir juegos','side.sound':'Audio: música y efectos','side.settings':'Configuración',
   'desc.home':'Sigue donde lo dejaste','desc.games':'Tus juegos','desc.systems':'Elige una consola','desc.ports':'Juegos rehechos para PC','desc.retro':'Conoce los juegos de cada consola','desc.search':'Busca juegos y consolas','desc.add':'Pon tus juegos en mimic','desc.sound':'Música del menú y efectos','desc.settings':'Emuladores, nube, texto y más',
   'cat.downloads':'Fuente de descargas','cat.dl':'Descargas','cat.lib':'Biblioteca y carátulas','cat.emus':'Emuladores','cat.audio':'Audio','cat.cloud':'Partidas y capturas','cat.extras':'Logros y actualizaciones','cat.adv':'Avanzado','cat.about':'Acerca de',
   'ob.welcome':'Bienvenido a mimic','ob.welcomeSub':'Todos tus juegos — de emulador, ports para PC y juegos de PC — en un solo lugar, para jugar con mando.','ob.lang':'Idioma',
   'ob.whatTitle':'Qué hace mimic',
   'ob.what1':'Juegos de emulador','ob.what1d':'Organiza tus ROMs con carátulas y abre cada juego en el emulador correcto (RetroArch, PCSX2, Dolphin…).',
   'ob.what2':'Ports para PC','ob.what2d':'Instala y actualiza versiones nativas para PC de juegos clásicos, verificando cada descarga.',
   'ob.what3':'Juegos de PC','ob.what3d':'Trae tus juegos de Steam, Epic y GOG a la misma biblioteca.',
   'ob.what4':'Partidas protegidas','ob.what4d':'Hace copia después de cada sesión y puede guardarlas en tu propio Google Drive.',
   'ob.cloudTitle':'Tu cuenta, tus datos','ob.cloudSub':'Al entrar con Google, mimic guarda todo en tu propio Google Drive — sin servidor de mimic. Como invitado, todo queda en este PC.','ob.c1':'Perfil','ob.c1d':'Apodo, avatar, nivel y XP según tu tiempo de juego real.','ob.c2':'Galería','ob.c2d':'Ctrl+F12 durante el juego captura la ventana del juego.','ob.c3':'Mimic Cloud','ob.c3d':'Las partidas suben a la nube al cerrar el juego y vuelven en cualquier PC.','ob.c4':'Privacidad','ob.c4d':'Sin contraseña en mimic y acceso solo a la carpeta oculta de la app en tu Drive.',
   'ob.bringTitle':'Trae tus cosas','ob.bringSub':'Todo opcional: puedes hacerlo después con el botón ＋ o en Configuración.',
   'ob.bring1':'Añadir carpeta de juegos (ROMs)','ob.bring2':'Importar juegos de Steam, Epic y GOG','ob.bring3':'Instalar o encontrar emuladores','ob.bring4':'Ver el catálogo de ports',
   'ob.found':'Encontrado en este PC:','ob.none':'Nada encontrado todavía.',
   'ob.ctrlTitle':'Cómo usarlo','ob.ctrl1':'Enter — abrir / jugar','ob.ctrl2':'Esc — volver','ob.ctrl3':'X — opciones del juego','ob.ctrl4':'Q / E — cambiar de pestaña','ob.ctrl5':'F1 — menú rápido','ob.ctrl6':'El mando (Xbox/PlayStation) funciona en toda la interfaz.',
   'ob.next':'Continuar','ob.back':'Volver','ob.skip':'Omitir','ob.start':'Empezar a jugar','ob.again':'Ver la introducción otra vez','ob.partial':'Por ahora solo la introducción, los menús y las categorías están traducidos; el resto sigue en portugués.'
  }
 };
 const read=()=>{try{return localStorage.getItem(KEY)||'auto'}catch(e){return 'auto'}};
 function system(){const l=String((navigator.languages&&navigator.languages[0])||navigator.language||'pt-BR').toLowerCase();return l.startsWith('pt')?'pt-BR':l.startsWith('es')?'es':l.startsWith('en')?'en':'en'}
 const current=()=>{const c=read();return c==='auto'||!D[c]?system():c};
 const t=k=>(D[current()]||D['pt-BR'])[k]||D['pt-BR'][k]||k;

 function apply(){
  document.documentElement.lang=current();
  /* só escreve quando muda (senão o observador das configurações entraria em ciclo) */
  const txt=(el,v)=>{if(el&&el.textContent!==v)el.textContent=v};
  const set=(el,v,d)=>{if(!el)return;if(el.getAttribute('aria-label')!==v)el.setAttribute('aria-label',v);if(el.dataset.tip!==v)el.dataset.tip=v;if(d&&el.dataset.desc!==d)el.dataset.desc=d;if(el.hasAttribute('title'))el.removeAttribute('title')};   /* o nome aparece no painel da barra (sem a dica do Windows por cima) */
  for(const tab of ['home','games','systems','ports','retro'])document.querySelectorAll('[data-tab="'+tab+'"]').forEach(b=>{set(b,t('side.'+tab),t('desc.'+tab));const s=b.querySelector('span:not(.badge)');if(s&&!s.children.length&&s.textContent.trim())txt(s,t('side.'+tab))});
  set(document.getElementById('bSearch'),t('side.search'),t('desc.search'));set(document.getElementById('bAdd'),t('side.add'),t('desc.add'));{const s=document.getElementById('bSnd');if(s&&s.dataset.desc!==t('desc.sound'))s.dataset.desc=t('desc.sound')}   /* o nome do Áudio mostra o modo atual (escrito pelo próprio botão) */set(document.getElementById('bCfg'),t('side.settings'),t('desc.settings'));
  document.querySelectorAll('.sp-tab[data-cat]').forEach(b=>txt(b.querySelector('span'),t('cat.'+b.dataset.cat)));
  document.querySelectorAll('.sp-panel[data-cat]>header>h3').forEach(h=>txt(h,t('cat.'+h.closest('.sp-panel').dataset.cat)));
 }
 function syncNative(){try{if(typeof bridgeRequest==='function')bridgeRequest('/settings/set',{uiLang:current()}).catch(()=>{})}catch(e){}}
 function setLang(code){try{localStorage.setItem(KEY,code)}catch(e){}apply();syncNative();document.dispatchEvent(new CustomEvent('hub-lang',{detail:current()}))}

 // outras partes do mimic acrescentam os próprios textos: HubLang.add({'pt-BR':{...},en:{...},es:{...}})
 function add(more){for(const l in more){D[l]=D[l]||{};Object.assign(D[l],more[l])}}
 window.HubLang={t,apply,set:setLang,choice:read,current,system,langs:LANGS,add};
 document.addEventListener('DOMContentLoaded',()=>{apply();setTimeout(syncNative,3000);const sm=document.getElementById('settingsModal');if(sm)new MutationObserver(()=>setTimeout(apply,0)).observe(sm,{attributes:true,attributeFilter:['class'],subtree:true,childList:true})});
})();
