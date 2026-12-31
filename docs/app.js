(function () {
  'use strict';
  var $ = function (s, r) { return (r || document).querySelector(s); };
  var $$ = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };

  /* ---------- English ---------- */
  var EN = {
    'nav.features': 'Features', 'nav.screens': 'Screens', 'nav.consoles': 'Consoles', 'nav.how': 'How it works', 'nav.faq': 'FAQ', 'nav.download': 'Download',
    'nav.new': 'What\'s new', 'hero.newpill': 'New',
    'hero.kicker': '40 new controllers and in-game buttons', 'hero.ano': 'Happy 2027! 40 new controllers to celebrate',
    'pad.eyebrow': 'New · 40 controllers', 'pad.title': 'Your controller, <em>drawn on screen</em>.',
    'pad.lead': 'From 8BitDo to fight sticks: every model has its own drawing, which lights up the button you press. Xbox, PlayStation and Switch are there too.',
    'pad.g1': 'Other brands', 'pad.g2': 'Fight pads', 'pad.g3': 'Arcade sticks', 'pad.g4': 'Leverless',
    'pad.note': 'If your controller is not on any list, mimic sets up the buttons from its brand. One came out swapped? “Acertar os botões” fixes it with two presses. Wheels and special devices need to be taught once.',
    'pad.t1t': 'Plug in and play', 'pad.t1': 'Even a controller that is on no list arrives with its buttons set up.', 'pad.t2t': 'Players 1, 2, 3 and 4', 'pad.t2': 'Swap places and say which controller each one is.', 'pad.t3t': 'Test it right away', 'pad.t3': 'See what you press and what the game receives.',
    'pad.f1t': 'Game buttons', 'pad.f1': 'In RetroArch, each game shows what every button does and comes with a suggestion ready for your controller.',
    'pad.f2t': 'Your way', 'pad.f2': 'Change the buttons for all games, per console or per game. Players 1 and 2 have their own buttons.',
    'pad.f3t': 'Disconnected? The game waits', 'pad.f3': 'In emulators, if the controller disconnects, the mimic menu opens and holds the game until you are back.',
    'pad.f4t': 'Calibrated sticks', 'pad.f4': 'Character walking on its own? Calibrate the sticks and set the dead zone in a few steps.',
    'tem.eyebrow': 'More themes in the Store', 'tem.title': 'Change all of mimic.',
    'tem.lead': 'Menus, sounds, intro and trophy notices: each theme changes everything. You get them with the tokens you earn by playing, no real money.',
    'tem.central': 'The home screen of the 2020 console: the game\'s art fills the screen and the control center opens on top of everything.',
    'tem.home': 'The menu of the 2017 hybrid console, in white or black, with big covers side by side and a lock screen.',
    'tem.lamt': 'Lâminas (Blades)', 'tem.lam': 'The mid-2000s dashboard: five colorful blades that slide, with the full intro and its own sounds.',
    'tem.all': 'See every theme, with pictures',
    'q10.q': 'My antivirus flagged mimic. What now?', 'q10.a': 'Windows Defender started flagging, by mistake, a small piece of version 2026.12.26.5. It was replaced in 2026.12.30.3, which came out clean in Defender. Always download from the official GitHub page and install it on top: your games, saves and tokens stay. If the installer shows an error the first time, open it again.',
    'hero.title': 'A game console<br>with <em>every console</em> inside.',
    'hero.lead': 'PC games, emulator classics and fan-made PC ports — together in one library that looks like a console and is ready for your controller.',
    'hero.cta': 'Download for Windows', 'hero.github': 'View on GitHub', 'hero.meta': 'free for Windows 10 and 11 · no account, no ads',
    'hero.fc1n': '3,800+', 'hero.fc2n': '143k+', 'hero.fc1': 'PC ports', 'hero.fc2': 'PC games in the catalog', 'hero.fc3': 'trophies while you play',
    'm7.t': 'Download extensions', 'm7.p': 'Download sources come as signed extensions that update themselves while idle.',
    'm8.t': 'Free this week', 'm8.p': 'The home screen tells you when Epic gives games away and shows what comes next.',
    'm9.t': 'Rolls back on its own', 'm9.p': 'If a new version fails to open, mimic goes back to the previous one by itself.',
    'xmb.eyebrow': 'Store · Legendary theme',
    'xmb.title': 'The menu that defined a generation, <em>now with all your games</em>.',
    'xmb.lead': 'Turn on XMB and mimic becomes a living-room console: categories across, games down and the game\'s art filling the screen. All on the controller, no mouse.',
    'xmb.w1': 'XMB — menu', 'xmb.w2': 'XMB — selected game',
    'xmb.f1t': 'Animated light ribbon', 'xmb.f1': 'Its own intro and a background that changes color with the month — or the color you pick.',
    'xmb.f2t': 'Art fills the screen', 'xmb.f2': 'Pick a game and its image takes over the background. Every console shows its own logo.',
    'xmb.f3t': 'Its own sounds and music', 'xmb.f3': 'Every move has a sound, just like a real console.',
    'xmb.f4t': 'Built for the couch', 'xmb.f4': 'Xbox, PlayStation or generic controller. It opens every time mimic starts.',
    'tro.eyebrow': 'Play, earn, collect', 'tro.title': 'Every session is worth something now.',
    'tro.lead': 'Trophies pop up right away, on top of the game. Playtime and trophies turn into tokens, and tokens turn into themes in the mimic Store.',
    't1.tag': 'Trophies', 't1.title': 'Trophies for PC games and classics',
    't1.text': 'Steam and RetroAchievements achievements in one collection, with bronze, silver, gold, rare and platinum. The notice shows up inside the game without pulling you out.',
    't1.l1': 'English trophies get translated', 't1.l2': 'RetroAchievements: just sign in with your username', 't1.l3': 'Progress for every game and the latest unlocks',
    't2.tag': 'Tokens', 't2.title': 'Play and earn tokens', 't2.e1': 'tokens per hour played', 't2.e2': 'the first time you play each game', 't2.e3': 'per trophy, up to platinum',
    't2.text': 'Playing about an hour a day and earning a few trophies, a theme takes just a few weeks. Each session counts for at most 6 hours — a game left open by accident doesn\'t count.',
    't3.tag': 'Store', 't3.title': 'Trade tokens for themes',
    't3.text': 'In the Store you see pictures of a theme before you buy it. What you buy is yours forever — no real money, only tokens earned by playing.',
    't4.tag': 'Cloud account', 't4.title': 'Sign in with Google and take everything to another PC',
    't4.text': 'Tokens, themes, trophies and library live in a mimic folder on your Google Drive and show up on all your PCs. No new password — and it works without an account too: use it as a guest and sign in whenever you like.',
    't4.l1': 'mimic only touches its own folder on your Drive', 't4.l2': 'What you earned as a guest comes along', 't4.l3': 'Everything keeps working offline',
    'ig.eyebrow': 'Without leaving the game', 'ig.title': 'mimic stays with you during the match.',
    'ig1.t': 'mimic menu on top of the game', 'ig1.p': 'Press Guide (Xbox), PS or F9 and the menu opens over the game, even in fullscreen.',
    'ig2.t': 'Shots of your best moments', 'ig2.p': 'One shortcut saves the screen to the mimic Gallery, no other program needed.',
    'ig3.t': 'Trophies in real time', 'ig3.p': 'Earned a trophy? The notice appears in the corner, drawn inside the game.',
    'ig4.t': 'The controller belongs to the game', 'ig4.p': 'While you play, mimic never steals buttons. Hold Select + Start to quit the game and go back to mimic; you can change this shortcut in Settings.',
    'scr.t11': 'XMB', 'scr.t12': 'Trophies', 'scr.t13': 'Store',
    'q8.q': 'What are tokens? Do I have to pay?', 'q8.a': 'No. Tokens are earned only by playing: per hour, per new game and per trophy. You trade them for themes in the mimic Store. There is no real-money purchase.',
    'q9.q': 'Do I need a Google account?', 'q9.a': 'No. You can use everything as a guest. Signing in with Google only keeps tokens, themes, trophies and library in the cloud so you see them on another PC. mimic only accesses its own folder on your Drive.',
    'stats.pc': 'PC games in the catalog', 'stats.ports': 'ports & recomps cataloged', 'stats.consoles': 'consoles and systems', 'stats.emus': 'emulators recognized',
    'feat.eyebrow': 'All in one place', 'feat.title': 'Stop opening ten programs to play one game.',
    'feat.lead': 'mimic finds what you already have, builds a library with cover art and opens every game in the right program. You just pick and play.',
    'f1.tag': 'PC ports', 'f1.title': 'Classics rebuilt to run natively on PC',
    'f1.text': 'Zelda 64 Recompiled, Sonic Unleashed, Perfect Dark, Star Fox 64… mimic has a catalog with thousands of ports and recomps, shows what each one needs and sets it up step by step. When a new version ships, you update in one click.',
    'f1.l1': '"How to set up" guide with the next action', 'f1.l2': 'Release notes and update history', 'f1.l3': 'Port mods and tools under "Manage"',
    'f2.tag': 'Emulation', 'f2.title': 'The right emulator for every console',
    'f2.text': 'DuckStation, PCSX2, RPCS3, Dolphin, Cemu, PPSSPP, melonDS, xemu… mimic recommends, installs and configures them. Your ROMs show up with covers, sorted by console.',
    'f3.tag': 'PC games', 'f3.title': 'Steam, Epic, GOG and the rest, together',
    'f3.text': 'It finds installed games across every store and accepts any .exe too. A catalog with 143k+ games fills in covers, details and screenshots. Games from your Epic account come in on their own.',
    'f4.tag': 'Search', 'f4.title': 'One search that looks everywhere',
    'f4.text': 'Type "mario" and see PC games, ports, emulation ROMs, systems and emulators at once — with category filters.',
    'f5.tag': 'Couch-ready', 'f5.title': 'Fully navigable with a controller',
    'f5.text': 'Xbox, PlayStation, Switch, 8BitDo, arcade stick or generic: just plug it in. Sliding tabs, covers that ripple in and a focus ring that follows your choice. Keyboard works too.',
    'f6.tag': 'mimic guide', 'f6.title': 'It talks to you and walks you through',
    'f6.text': '"Scan my whole PC", "My games are in a folder", "I want to play a console"… Pick a path and mimic does the rest: finds emulators in any folder, PC games, ports and ROM folders. It only looks — it never moves anything.',
    'm1.t': 'Protected saves', 'm1.p': 'Automatic backup after every session, with versions to roll back to.',
    'm2.t': 'Updates itself', 'm2.p': 'New versions come straight from GitHub, verified by SHA-256.',
    'm3.t': 'Turbo downloads', 'm3.p': 'Multiple connections at once, with destination folder and free space checked first.',
    'm4.t': 'My stats', 'm4.p': 'Playtime, most played games and stats about your library.',
    'm5.t': 'Portuguese, English and Spanish', 'm5.p': 'Made in Brazil, with error messages that tell you what to do.',
    'm6.t': 'Portable version', 'm6.p': 'Rather not install? Extract the .zip to a USB drive and open mimic.exe.',
    'nav.big': 'Catalog',
    'big.eyebrow': 'Heavyweight catalog', 'big.title': 'The big games are in the catalog too',
    'big.lead': 'From PS2 to PS5, every console has its own catalog with details, cover, logo and artwork. Open a game to see the year, developer, genre, regions and the versions for each console.',
    'big.gta': 'Its page is already in the PS5 catalog, next to GTA V. And the whole series shows up on its console: III, Vice City and San Andreas on PS2, IV and V on PS3.',
    'big.tlou': 'The original on PS3, Remastered, Left Behind and Part II on PS4, Part I and Part II Remastered on PS5 — each version on its console, with its own page.',
    'big.gow': 'From the Greek trilogy on PS2 and PS3 to the 2018 God of War and Ragnarök: the whole saga cataloged, with cover, logo and artwork for each game.',
    'big.note': 'The catalog shows each game\'s details and artwork. mimic does not sell or distribute games: use your own copies.',
    'scr.eyebrow': 'Inside', 'scr.title': 'See the real mimic', 'scr.lead': 'Real app screenshots, with a sample library.', 'scr.t0': 'Library',
    'scr.t1': 'Home', 'scr.t2': 'Ports', 'scr.t3': 'Port page', 'scr.t4': 'Emulation', 'scr.t5': 'Systems', 'scr.t6': 'PC games', 'scr.t7': 'Game page', 'scr.t8': 'Search', 'scr.t9': 'Settings', 'scr.t10': 'Welcome',
    'con.eyebrow': 'From your childhood to today', 'con.title': 'From Atari to PS3, every console in its place',
    'con.lead': 'Pick a console and mimic shows what is missing: emulator, BIOS and games. It solves it step by step.',
    'how.eyebrow': 'Start in one minute', 'how.title': 'Three steps and you are playing',
    'how.s1t': 'Download and open', 'how.s1p': '~16 MB installer. No account, no sign-up — you can use it as a guest.',
    'how.s2t': 'Let mimic look around', 'how.s2p': 'It finds PC games, emulators, ports and ROM folders already on your computer.',
    'how.s3t': 'Grab the controller', 'how.s3p': 'Browse the covers, pick and play. mimic opens each game in the right program.',
    'dl.title': 'Download mimic', 'dl.lead': 'Free. For Windows 10 and 11 (64-bit). The download is public and needs no GitHub login.',
    'dl.exe': 'Download installer', 'dl.zip': 'Portable version (.zip)', 'dl.version': 'Version', 'dl.all': 'all versions',
    'dl.note': 'The first time, Windows may show <b>"Windows protected your PC"</b>. Click <b>More info → Run anyway</b>. mimic does not use a paid certificate; every version has its SHA-256 published on GitHub.',
    'faq.title': 'Frequently asked questions',
    'q1.q': 'Is mimic free?', 'q1.a': 'Yes. Downloading and using mimic is free, with no ads and no account required.',
    'q2.q': 'Does mimic come with games?', 'q2.a': 'No. mimic organizes and launches the games you already have: PC games from your stores, your copies of console games and ports that ask for your original game files. Only use copies you have the right to use.',
    'q3.q': 'Do I have to set up emulators by hand?', 'q3.a': 'No. Pick the console and mimic recommends the emulator, installs it from the official source and shows what is missing (like the BIOS). If you already have emulators, it finds them.',
    'q4.q': 'Is it safe?', 'q4.a': 'mimic is distributed only through GitHub, and every version has its SHA-256 published. The auto-updater checks it before installing. The PC scan only reads folders — it never moves or deletes anything.',
    'q5.q': 'Where are my saves?', 'q5.a': 'On your PC, as always. mimic backs them up after every session and keeps previous versions, so you can roll back if something goes wrong.',
    'q6.q': 'What are the requirements?', 'q6.a': 'Windows 10 or 11, 64-bit, with Microsoft Edge WebView2 (already part of Windows). Each game has its own game or emulator requirements.',
    'q7.q': 'Does it work with PS4/PS5 controllers?', 'q7.a': 'Yes. Xbox, PlayStation, Switch, other brands, arcade sticks and generic controllers work, with a drawing for each model, a live button test and on-screen symbols that match your controller.',
    'foot.releases': 'Releases', 'foot.issues': 'Report a problem', 'foot.made': 'made in Brazil',
    'foot.legal': 'mimic is not affiliated with Nintendo, Sony, Microsoft, Sega, Valve, Epic Games, GOG or any publisher. All trademarks and cover art belong to their owners. mimic does not distribute games, ROMs or BIOS files.'
  };

  var CAPS = {
    pt: {
      'biblioteca': 'Biblioteca: jogos de PC, ports e clássicos juntos, com capa e filtros.',
      'inicio': 'Início: seus jogos, destaques e o que há de novo.',
      'ports': 'Ports: lançamentos, novidades no radar e os mais confirmados.',
      'port-detalhe': 'Página do port: instale, veja o que precisa e siga o passo a passo.',
      'emulacao': 'Emulação: todos os seus jogos separados por console.',
      'sistemas': 'Sistemas: escolha um console e o mimic configura emulador, BIOS e jogos.',
      'jogos-pc': 'Jogos de PC: ache os instalados em todas as lojas ou anexe um .exe.',
      'pc-detalhe': 'Ficha do jogo: imagens, fontes conferidas e o próximo passo.',
      'busca': 'Busca: PC, ports, emulação, sistemas e emuladores de uma vez.',
      'configuracoes': 'Configurações: emuladores, controle, aparência, saves e muito mais.',
      'boas-vindas': 'Boas-vindas: o mimic explica tudo na primeira vez.',
      'xmb-menu': 'XMB: o tema lendário da Loja, com a fita de luz e todos os seus jogos.',
      'trofeus': 'Troféus: sua coleção de conquistas da Steam e do RetroAchievements.',
      'loja': 'Loja: troque as fichas que você ganha jogando por temas.'
    },
    en: {
      'biblioteca': 'Library: PC games, ports and classics together, with covers and filters.',
      'inicio': 'Home: your games, highlights and what is new.',
      'ports': 'Ports: new releases, on the radar and most confirmed.',
      'port-detalhe': 'Port page: install, see what it needs and follow the steps.',
      'emulacao': 'Emulation: all your games sorted by console.',
      'sistemas': 'Systems: pick a console and mimic sets up emulator, BIOS and games.',
      'jogos-pc': 'PC games: find installed games across stores or attach an .exe.',
      'pc-detalhe': 'Game page: screenshots, verified sources and the next step.',
      'busca': 'Search: PC, ports, emulation, systems and emulators at once.',
      'configuracoes': 'Settings: emulators, controller, looks, saves and more.',
      'boas-vindas': 'Welcome: mimic explains everything the first time.',
      'xmb-menu': 'XMB: the legendary Store theme, with the light ribbon and all your games.',
      'trofeus': 'Trophies: your collection of Steam and RetroAchievements achievements.',
      'loja': 'Store: trade the tokens you earn by playing for themes.'
    }
  };

  /* ---------- language ---------- */
  var PT = {};
  $$('[data-i18n]').forEach(function (el) { PT[el.getAttribute('data-i18n')] = el.textContent; });
  $$('[data-i18n-html]').forEach(function (el) { PT[el.getAttribute('data-i18n-html')] = el.innerHTML; });
  PT['hero.ano'] = 'Feliz 2027! Simbora jogar: 40 controles novos';
  var ANO_NOVO = Date.now() < new Date(2027, 0, 7).getTime();   // a saudação sai sozinha em 7 de janeiro
  var lang = 'pt';
  try { lang = localStorage.getItem('mimic_site_lang') || ((navigator.language || 'pt').toLowerCase().indexOf('pt') === 0 ? 'pt' : 'en'); } catch (e) {}

  var V = '?v=20261230b';
  /* fotos que têm versão com o mimic em inglês (img/telas/en/); as outras aparecem em português nos dois idiomas */
  var EN_SHOTS = ['biblioteca', 'boas-vindas', 'busca', 'configuracoes', 'consoles', 'controle', 'destaques', 'emulacao', 'guia', 'inicio',
    'jogo-gow', 'jogo-gta6', 'jogo-tlou', 'jogos-pc', 'pc-detalhe', 'port-detalhe', 'ports', 'sistemas'];
  function shotPath(f) { return (lang === 'en' && EN_SHOTS.indexOf(f.replace(/\.jpg$/, '')) >= 0 ? 'img/telas/en/' : 'img/telas/') + f + V; }
  function applyLang(l) {
    lang = l;
    var dict = l === 'en' ? EN : PT;
    $$('[data-i18n]').forEach(function (el) { var k = el.getAttribute('data-i18n'); if (dict[k] != null) el.textContent = dict[k]; });
    $$('[data-i18n-html]').forEach(function (el) { var k = el.getAttribute('data-i18n-html'); if (dict[k] != null) el.innerHTML = dict[k]; });
    if (ANO_NOVO) $('#kicker').textContent = dict['hero.ano'];
    document.documentElement.lang = l === 'en' ? 'en' : 'pt-BR';
    $('#lang').textContent = l === 'en' ? 'PT' : 'EN';
    var on = $('#shotTabs .on'); if (on) $('#shotCap').textContent = CAPS[l][on.getAttribute('data-shot')];
    $$('img').forEach(function (im) { var s = im.getAttribute('src') || ''; var m = s.match(/^img\/telas\/(?:en\/)?([\w-]+\.jpg)(?:\?v=\w+)?$/); if (m) im.setAttribute('src', shotPath(m[1])); });
    if (releaseDate) setDate();
    try { localStorage.setItem('mimic_site_lang', l); } catch (e) {}
  }
  $('#lang').addEventListener('click', function () { applyLang(lang === 'en' ? 'pt' : 'en'); });

  /* ---------- cover wall ---------- */
  var covers = ['ports-zelda64recomp', 'retro-1', 'pc-1245620', 'ports-unleashedrecomp', 'retro-0', 'ports-starfox64recomp', 'pc-1174180', 'retro-2',
    'ports-perfectdark', 'retro-3', 'ports-super-mario-64-recomp', 'pc-292030', 'retro-5', 'ports-spaghettikart', 'retro-6', 'ports-zeldawwhdrecomp',
    'pc-1593500', 'retro-7', 'ports-jetsetradiofuture-unleashed', 'retro-8', 'ports-cv64recomp', 'pc-271590', 'retro-9', 'ports-doom64-ex-plus-enhanced', 'retro-10'];
  var wall = $('#wall');
  var html = covers.map(function (c) { return '<img src="img/capas/' + c + '.jpg' + V + '" alt="" loading="lazy">'; }).join('');
  wall.innerHTML = html + html;

  /* ---------- controllers ---------- */
  var PADS = [['ult2','8BitDo Ultimate 2','comum'],
    ['ult2c','8BitDo Ultimate 2C','comum'],
    ['bdpro','8BitDo Pro 2 e Pro 3','comum'],
    ['g7','GameSir G7 Pro','comum'],
    ['cyclone','GameSir Cyclone 2','comum'],
    ['nova','GameSir Nova Lite','comum'],
    ['vader','Flydigi Vader 5 Pro','comum'],
    ['apex','Flydigi Apex 5','comum'],
    ['direwolf','Flydigi Direwolf','comum'],
    ['elite','Xbox Elite','comum'],
    ['edge','DualSense Edge','comum'],
    ['octa','Hori Fighting Commander Octa','mao'],
    ['m30','8BitDo M30','mao'],
    ['bfg','Victrix Pro BFG','mao'],
    ['neogeo','8BitDo NEOGEO','mao'],
    ['saturn','Sega Saturn USB','mao'],
    ['horialpha','Hori Fighting Stick Alpha','arcade'],
    ['obsidian','Qanba Obsidian','arcade'],
    ['victrixfs','Victrix Pro FS','arcade'],
    ['bitdo','8BitDo Arcade Stick','arcade'],
    ['f500','Mayflash F500','arcade'],
    ['flexstrike','PlayStation FlexStrike','arcade'],
    ['pxn','PXN 0082','arcade'],
    ['drone2','Qanba Drone 2','arcade'],
    ['f300','Mayflash F300','arcade'],
    ['dragon','Qanba Dragon','arcade'],
    ['hayabusa','Hori Real Arcade Pro Hayabusa','arcade'],
    ['panthera','Razer Panthera Evo','arcade'],
    ['te2','Mad Catz TE2','arcade'],
    ['horimini','Hori Fighting Stick Mini','arcade'],
    ['daija','Nacon Daija','arcade'],
    ['crystal','Qanba Crystal','arcade'],
    ['hitboxog','Hit Box','hitbox'],
    ['kitsune','Razer Kitsune','hitbox'],
    ['haute42','Haute42 T16','hitbox'],
    ['victrixko','Victrix Pro KO','hitbox'],
    ['snackmicro','Snack Box Micro','hitbox'],
    ['sapphire','Qanba Sapphire','hitbox'],
    ['mixbox','Mixbox','hitbox'],
    ['bdac','8BitDo Arcade Controller','hitbox']];
  var padGrid = $('#padGrid');
  function showPads(g) {
    padGrid.innerHTML = PADS.filter(function (p) { return p[2] === g; }).map(function (p) {
      return '<figure class="pad"><img src="img/controles/' + p[0] + '.png' + V + '" alt="" width="480" height="340" loading="lazy"><figcaption>' + p[1] + '</figcaption></figure>';
    }).join('');
    $$('#padTabs button').forEach(function (b) { var on = b.getAttribute('data-pad') === g; b.classList.toggle('on', on); b.setAttribute('aria-pressed', on); });
  }
  $$('#padTabs button').forEach(function (b) { b.addEventListener('click', function () { showPads(b.getAttribute('data-pad')); }); });
  showPads('comum');

  /* ---------- consoles ---------- */
  var CONS = [['atari2600', 'Atari 2600'], ['nes', 'NES'], ['snes', 'Super Nintendo'], ['n64', 'Nintendo 64'], ['gamecube', 'GameCube'], ['wii', 'Wii'], ['gba', 'Game Boy Advance'], ['nds', 'Nintendo DS'],
    ['ps1', 'PlayStation'], ['ps2', 'PlayStation 2'], ['ps3', 'PlayStation 3'], ['mastersystem', 'Master System'], ['saturn', 'Saturn'], ['dreamcast', 'Dreamcast'], ['xbox', 'Xbox'], ['x360', 'Xbox 360']];
  $('#consoleGrid').innerHTML = CONS.map(function (c, i) {
    return '<div class="console reveal" style="transition-delay:' + (i % 8) * 50 + 'ms"><img src="img/consoles/' + c[0] + '.webp" alt="' + c[1] + '" loading="lazy"><span>' + c[1] + '</span></div>';
  }).join('');
  var EMUS = ['RetroArch', 'DuckStation', 'PCSX2', 'RPCS3', 'PPSSPP', 'Dolphin', 'Cemu', 'melonDS', 'Azahar', 'xemu', 'Xenia', 'Flycast', 'mGBA', 'Vita3K', 'Snes9x', 'MAME', 'shadPS4', 'Project64', 'Redream', 'Mesen', 'bsnes', 'ares', 'FinalBurn Neo', 'DeSmuME'];
  $('#emuChips').innerHTML = EMUS.map(function (e) { return '<span>' + e + '</span>'; }).join('');

  /* ---------- screenshot viewer ---------- */
  var img = $('#shotImg');
  function show(btn) {
    $$('#shotTabs button').forEach(function (b) { b.classList.toggle('on', b === btn); b.setAttribute('aria-selected', b === btn); });
    var k = btn.getAttribute('data-shot');
    img.classList.add('fade');
    var pre = new Image();
    pre.onload = function () { img.src = pre.src; img.alt = btn.textContent; img.classList.remove('fade'); };
    pre.src = shotPath(k + '.jpg');
    $('#shotTitle').textContent = 'mimic — ' + btn.textContent;
    $('#shotCap').textContent = CAPS[lang][k];
  }
  $$('#shotTabs button').forEach(function (b) { b.addEventListener('click', function () { show(b); stopAuto(); }); });
  var auto = setInterval(function () {
    var bs = $$('#shotTabs button'), i = bs.indexOf($('#shotTabs .on'));
    if (isVisible($('#telas'))) show(bs[(i + 1) % bs.length]);
  }, 5000);
  function stopAuto() { clearInterval(auto); }
  function isVisible(el) { var r = el.getBoundingClientRect(); return r.top < innerHeight && r.bottom > 0; }

  /* ---------- reveal + counters ---------- */
  function fmt(n) { return n.toLocaleString(lang === 'en' ? 'en-US' : 'pt-BR'); }
  function count(el) {
    var to = +el.getAttribute('data-count'), suf = el.getAttribute('data-suffix') || '', t0 = null;
    function step(t) { if (!t0) t0 = t; var p = Math.min(1, (t - t0) / 1600), e = 1 - Math.pow(1 - p, 3); el.textContent = fmt(Math.round(to * e)) + suf; if (p < 1) requestAnimationFrame(step); }
    requestAnimationFrame(step);
  }
  if ('IntersectionObserver' in window) {
    var io = new IntersectionObserver(function (es) {
      es.forEach(function (e) {
        if (!e.isIntersecting) return;
        e.target.classList.add('in');
        var c = e.target.querySelector('[data-count]'); if (c) count(c);
        io.unobserve(e.target);
      });
    }, { threshold: .12 });
    $$('.reveal').forEach(function (el) { io.observe(el); });
  } else { $$('.reveal').forEach(function (el) { el.classList.add('in'); }); }

  var nav = $('.nav');
  addEventListener('scroll', function () { nav.classList.toggle('solid', scrollY > 30); }, { passive: true });

  /* ---------- latest release from GitHub ---------- */
  /* Os botões já apontam para releases/latest/download/mimic-Setup.msi (e mimic-portatil.zip): o GitHub sempre
     manda para a versão mais recente, mesmo sem JavaScript. Aqui só se mostra o número, o tamanho e a data. */
  var releaseDate = null;
  function setDate() {
    var d = new Date(releaseDate);
    $$('[data-date]').forEach(function (el) {
      el.textContent = d.toLocaleDateString(lang === 'en' ? 'en-US' : 'pt-BR', { day: 'numeric', month: 'long', year: 'numeric' });
    });
  }
  fetch('https://api.github.com/repos/mimicodedy/Mimic-Releases/releases/latest', { headers: { Accept: 'application/vnd.github+json' } })
    .then(function (r) { if (!r.ok) throw new Error(r.status); return r.json(); })
    .then(function (rel) {
      var exe = null;
      (rel.assets || []).forEach(function (a) { if (/setup.*\.msi$/i.test(a.name)) exe = a; });
      if (exe) $$('[data-size]').forEach(function (el) { el.textContent = Math.round(exe.size / 1048576) + ' MB'; });
      if (rel.tag_name) $$('[data-ver]').forEach(function (el) { el.textContent = rel.tag_name; });
      if (rel.published_at) { releaseDate = rel.published_at; setDate(); }
    })
    .catch(function () { /* links already point to the releases page */ });

  applyLang(lang);
})();
