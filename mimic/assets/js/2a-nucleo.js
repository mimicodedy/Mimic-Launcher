/* mimic — Núcleo: dados, sistemas, biblioteca, navegação, ponte com o programa. (antes parte do 2-hub.js; os arquivos 2a..2d rodam em sequência e dividem o mesmo escopo global) */
/* Logos dos sistemas: arquivos em assets\logos (servidos pelo mimic.exe). */ const EMBEDDED_LOGOS=new Set(["3do.png","amstrad_cpc.png","arcade.png","atari_2600.png","atari_5200.png","atari_7800.png","atari_jaguar.png","atari_lynx.png","atari_st.png","bandai_wonderswan.png","bandai_wonderswan_color.png","coleco_vision.png","commodore_64.png","commodore_amiga.png","commodore_amiga_cd32.png","dosbox.png","magnavox_odyssey2.png","mame.png","mattel_intellivision.png","msx.png","msx2.png","nec_pcengine.png","nec_pcengine_cdrom.png","nec_pcfx.png","nec_turbografx16.png","nintendo_3ds.png","nintendo_64.png","nintendo_ds.png","nintendo_gameboy.png","nintendo_gameboy_advance.png","nintendo_gameboy_color.png","nintendo_gamecube.png","nintendo_nes.png","nintendo_snes.png","nintendo_switch.png","nintendo_virtualboy.png","nintendo_wii.png","nintendo_wiiu.png","playstation_ps2_compact.png","playstation_ps3_compact.png","playstation_ps4_compact.png","playstation_ps5_compact.png","playstation_ps_compact.png","playstation_psp.png","playstation_vita.png","sega_32x.png","sega_cd.png","sega_dreamcast.png","sega_gamegear.png","sega_genesis.png","sega_master_system.png","sega_saturn.png","sega_sg1000.png","sharp_x68000.png","sinclair_zxspectrum.png","snk_neogeo.png","snk_neogeo_cd.png","snk_neogeo_pocket.png","snk_neogeo_pocket_color.png","vectrex.png","xbox_360.png","xbox_one.png","xbox_original.png","xbox_series.png"]);
function logoDataUri(name){return EMBEDDED_LOGOS.has(name)?'assets/logos/'+encodeURIComponent(name):'';}
const systems = [
 {
  "id": "ps1",
  "name": "PlayStation",
  "short": "PS1",
  "generation": "5ª geração",
  "desc": "Os primeiros clássicos em 3D",
  "symbol": "◉",
  "colors": [
   "#263d75",
   "#111b39"
  ],
  "logo": "playstation_ps_compact.png",
  "category": "Consoles",
  "brand": "Sony",
  "featured": true
 },
 {
  "id": "ps2",
  "name": "PlayStation 2",
  "short": "PS2",
  "generation": "6ª geração",
  "desc": "A era dos clássicos",
  "symbol": "◈",
  "colors": [
   "#254a83",
   "#111b39"
  ],
  "logo": "playstation_ps2_compact.png",
  "category": "Consoles",
  "brand": "Sony",
  "featured": true
 },
 {
  "id": "ps3",
  "name": "PlayStation 3",
  "short": "PS3",
  "generation": "7ª geração",
  "desc": "Entre no universo XMB",
  "symbol": "◉",
  "colors": [
   "#4b347e",
   "#17152f"
  ],
  "logo": "playstation_ps3_compact.png",
  "category": "Consoles",
  "brand": "Sony",
  "featured": true
 },
 {
  "id": "ps4",
  "name": "PlayStation 4",
  "short": "PS4",
  "generation": "8ª geração",
  "desc": "A geração dos grandes mundos",
  "symbol": "◉",
  "colors": [
   "#263d75",
   "#111b39"
  ],
  "logo": "playstation_ps4_compact.png",
  "category": "Consoles",
  "brand": "Sony",
  "featured": true
 },
 {
  "id": "ps5",
  "name": "PlayStation 5",
  "short": "PS5",
  "generation": "9ª geração",
  "desc": "A nova geração PlayStation",
  "symbol": "◉",
  "colors": [
   "#263d75",
   "#111b39"
  ],
  "logo": "playstation_ps5_compact.png",
  "category": "Consoles",
  "brand": "Sony",
  "featured": true
 },
 {
  "id": "psp",
  "name": "PlayStation Portable",
  "short": "PSP",
  "generation": "Portátil",
  "desc": "PlayStation na palma da mão",
  "symbol": "◉",
  "colors": [
   "#315b70",
   "#122b3a"
  ],
  "logo": "playstation_psp.png",
  "category": "Portáteis",
  "brand": "Sony",
  "featured": true
 },
 {
  "id": "vita",
  "name": "PlayStation Vita",
  "short": "VITA",
  "generation": "Portátil",
  "desc": "Portabilidade de nova geração",
  "symbol": "◉",
  "colors": [
   "#315b70",
   "#122b3a"
  ],
  "logo": "playstation_vita.png",
  "category": "Portáteis",
  "brand": "Sony",
  "featured": false
 },
 {
  "id": "xbox",
  "name": "Xbox",
  "short": "XBOX",
  "generation": "6ª geração",
  "desc": "O início de uma potência",
  "symbol": "◉",
  "colors": [
   "#286b4a",
   "#102b24"
  ],
  "logo": "xbox_original.png",
  "category": "Consoles",
  "brand": "Microsoft",
  "featured": true
 },
 {
  "id": "x360",
  "name": "Xbox 360",
  "short": "360",
  "generation": "7ª geração",
  "desc": "Uma geração inesquecível",
  "symbol": "◉",
  "colors": [
   "#35734c",
   "#122d22"
  ],
  "logo": "xbox_360.png",
  "category": "Consoles",
  "brand": "Microsoft",
  "featured": true
 },
 {
  "id": "xone",
  "name": "Xbox One",
  "short": "ONE",
  "generation": "8ª geração",
  "desc": "Entretenimento em uma geração",
  "symbol": "◉",
  "colors": [
   "#286b4a",
   "#102b24"
  ],
  "logo": "xbox_one.png",
  "category": "Consoles",
  "brand": "Microsoft",
  "featured": true
 },
 {
  "id": "xseries",
  "name": "Xbox Series X|S",
  "short": "SERIES",
  "generation": "9ª geração",
  "desc": "A nova geração Xbox",
  "symbol": "◉",
  "colors": [
   "#286b4a",
   "#102b24"
  ],
  "logo": "xbox_series.png",
  "category": "Consoles",
  "brand": "Microsoft",
  "featured": true
 },
 {
  "id": "nes",
  "name": "Nintendo Entertainment System",
  "short": "NES",
  "generation": "8 bits",
  "desc": "Onde muitas lendas começaram",
  "symbol": "◉",
  "colors": [
   "#785d4d",
   "#30252a"
  ],
  "logo": "nintendo_nes.png",
  "category": "Consoles",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "snes",
  "name": "Super Nintendo",
  "short": "SNES",
  "generation": "16 bits",
  "desc": "Diversão em estilo retrô",
  "symbol": "◉",
  "colors": [
   "#66528d",
   "#28213f"
  ],
  "logo": "nintendo_snes.png",
  "category": "Consoles",
  "brand": "Nintendo",
  "featured": true
 },
 {
  "id": "n64",
  "name": "Nintendo 64",
  "short": "N64",
  "generation": "5ª geração",
  "desc": "O salto para o 3D",
  "symbol": "◉",
  "colors": [
   "#536b9a",
   "#202a48"
  ],
  "logo": "nintendo_64.png",
  "category": "Consoles",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "gamecube",
  "name": "Nintendo GameCube",
  "short": "GAMECUBE",
  "generation": "6ª geração",
  "desc": "Uma geração cúbica de clássicos",
  "symbol": "◉",
  "colors": [
   "#5b4d8c",
   "#241e40"
  ],
  "logo": "nintendo_gamecube.png",
  "category": "Consoles",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "wii",
  "name": "Nintendo Wii",
  "short": "WII",
  "generation": "7ª geração",
  "desc": "Jogue de um jeito diferente",
  "symbol": "◉",
  "colors": [
   "#526d83",
   "#1c2c3b"
  ],
  "logo": "nintendo_wii.png",
  "category": "Consoles",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "wiiu",
  "name": "Nintendo Wii U",
  "short": "WII U",
  "generation": "8ª geração",
  "desc": "Uma nova forma de jogar",
  "symbol": "◉",
  "colors": [
   "#2876a3",
   "#142c49"
  ],
  "logo": "nintendo_wiiu.png",
  "category": "Consoles",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "switch",
  "name": "Nintendo Switch",
  "short": "SWITCH",
  "generation": "Híbrido",
  "desc": "Jogue em qualquer lugar",
  "symbol": "◉",
  "colors": [
   "#a13d51",
   "#431b35"
  ],
  "logo": "nintendo_switch.png",
  "category": "Consoles",
  "brand": "Nintendo",
  "featured": true
 },
 {
  "id": "gameboy",
  "name": "Game Boy",
  "short": "GB",
  "generation": "Portátil",
  "desc": "O portátil que mudou tudo",
  "symbol": "◉",
  "colors": [
   "#667a58",
   "#263b32"
  ],
  "logo": "nintendo_gameboy.png",
  "category": "Portáteis",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "gbc",
  "name": "Game Boy Color",
  "short": "GBC",
  "generation": "Portátil",
  "desc": "Clássicos em cores",
  "symbol": "◉",
  "colors": [
   "#667a58",
   "#263b32"
  ],
  "logo": "nintendo_gameboy_color.png",
  "category": "Portáteis",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "gba",
  "name": "Game Boy Advance",
  "short": "GBA",
  "generation": "Portátil",
  "desc": "16 bits no bolso",
  "symbol": "◉",
  "colors": [
   "#667a58",
   "#263b32"
  ],
  "logo": "nintendo_gameboy_advance.png",
  "category": "Portáteis",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "nds",
  "name": "Nintendo DS",
  "short": "DS",
  "generation": "Portátil",
  "desc": "Duas telas, novas possibilidades",
  "symbol": "◉",
  "colors": [
   "#526d83",
   "#1c2c3b"
  ],
  "logo": "nintendo_ds.png",
  "category": "Portáteis",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "3ds",
  "name": "Nintendo 3DS",
  "short": "3DS",
  "generation": "Portátil",
  "desc": "Uma nova dimensão portátil",
  "symbol": "◉",
  "colors": [
   "#526d83",
   "#1c2c3b"
  ],
  "logo": "nintendo_3ds.png",
  "category": "Portáteis",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "virtualboy",
  "name": "Virtual Boy",
  "short": "VIRTUAL BOY",
  "generation": "Portátil",
  "desc": "Uma experiência em realidade virtual",
  "symbol": "◉",
  "colors": [
   "#852f3a",
   "#35151e"
  ],
  "logo": "nintendo_virtualboy.png",
  "category": "Portáteis",
  "brand": "Nintendo",
  "featured": false
 },
 {
  "id": "sg1000",
  "name": "Sega SG-1000",
  "short": "SG-1000",
  "generation": "8 bits",
  "desc": "As origens dos consoles Sega",
  "symbol": "◉",
  "colors": [
   "#4b6693",
   "#1a2944"
  ],
  "logo": "sega_sg1000.png",
  "category": "Consoles",
  "brand": "Sega",
  "featured": false
 },
 {
  "id": "mastersystem",
  "name": "Sega Master System",
  "short": "MASTER SYSTEM",
  "generation": "8 bits",
  "desc": "A era 8-bit da Sega",
  "symbol": "◉",
  "colors": [
   "#4b6693",
   "#1a2944"
  ],
  "logo": "sega_master_system.png",
  "category": "Consoles",
  "brand": "Sega",
  "featured": false
 },
 {
  "id": "genesis",
  "name": "Sega Genesis / Mega Drive",
  "short": "GENESIS",
  "generation": "16 bits",
  "desc": "Atitude em 16 bits",
  "symbol": "◉",
  "colors": [
   "#4b6693",
   "#1a2944"
  ],
  "logo": "sega_genesis.png",
  "category": "Consoles",
  "brand": "Sega",
  "featured": false
 },
 {
  "id": "segacd",
  "name": "Sega CD",
  "short": "SEGA CD",
  "generation": "Expansão 16 bits",
  "desc": "Uma nova dimensão para o Mega Drive",
  "symbol": "◉",
  "colors": [
   "#4b6693",
   "#1a2944"
  ],
  "logo": "sega_cd.png",
  "category": "Consoles",
  "brand": "Sega",
  "featured": false
 },
 {
  "id": "sega32x",
  "name": "Sega 32X",
  "short": "32X",
  "generation": "Expansão 16 bits",
  "desc": "Mais potência para a geração",
  "symbol": "◉",
  "colors": [
   "#4b6693",
   "#1a2944"
  ],
  "logo": "sega_32x.png",
  "category": "Consoles",
  "brand": "Sega",
  "featured": false
 },
 {
  "id": "saturn",
  "name": "Sega Saturn",
  "short": "SATURN",
  "generation": "5ª geração",
  "desc": "A potência dos arcades em casa",
  "symbol": "◉",
  "colors": [
   "#4b6693",
   "#1a2944"
  ],
  "logo": "sega_saturn.png",
  "category": "Consoles",
  "brand": "Sega",
  "featured": false
 },
 {
  "id": "dreamcast",
  "name": "Sega Dreamcast",
  "short": "DREAMCAST",
  "generation": "6ª geração",
  "desc": "O futuro chegou primeiro",
  "symbol": "◉",
  "colors": [
   "#4b6693",
   "#1a2944"
  ],
  "logo": "sega_dreamcast.png",
  "category": "Consoles",
  "brand": "Sega",
  "featured": false
 },
 {
  "id": "gamegear",
  "name": "Sega Game Gear",
  "short": "GAME GEAR",
  "generation": "Portátil",
  "desc": "Arcade colorido na palma da mão",
  "symbol": "◉",
  "colors": [
   "#4b6693",
   "#1a2944"
  ],
  "logo": "sega_gamegear.png",
  "category": "Portáteis",
  "brand": "Sega",
  "featured": false
 },
 {
  "id": "atari2600",
  "name": "Atari 2600",
  "short": "2600",
  "generation": "2ª geração",
  "desc": "O começo de uma era doméstica",
  "symbol": "◉",
  "colors": [
   "#8a6748",
   "#35251f"
  ],
  "logo": "atari_2600.png",
  "category": "Consoles",
  "brand": "Atari",
  "featured": false
 },
 {
  "id": "atari5200",
  "name": "Atari 5200",
  "short": "5200",
  "generation": "2ª geração",
  "desc": "A evolução dos arcades em casa",
  "symbol": "◉",
  "colors": [
   "#8a6748",
   "#35251f"
  ],
  "logo": "atari_5200.png",
  "category": "Consoles",
  "brand": "Atari",
  "featured": false
 },
 {
  "id": "atari7800",
  "name": "Atari 7800",
  "short": "7800",
  "generation": "3ª geração",
  "desc": "Clássicos Atari em 8 bits",
  "symbol": "◉",
  "colors": [
   "#8a6748",
   "#35251f"
  ],
  "logo": "atari_7800.png",
  "category": "Consoles",
  "brand": "Atari",
  "featured": false
 },
 {
  "id": "jaguar",
  "name": "Atari Jaguar",
  "short": "JAGUAR",
  "generation": "5ª geração",
  "desc": "A aposta Atari nos 64 bits",
  "symbol": "◉",
  "colors": [
   "#8a6748",
   "#35251f"
  ],
  "logo": "atari_jaguar.png",
  "category": "Consoles",
  "brand": "Atari",
  "featured": false
 },
 {
  "id": "lynx",
  "name": "Atari Lynx",
  "short": "LYNX",
  "generation": "Portátil",
  "desc": "Portabilidade Atari em cores",
  "symbol": "◉",
  "colors": [
   "#8a6748",
   "#35251f"
  ],
  "logo": "atari_lynx.png",
  "category": "Portáteis",
  "brand": "Atari",
  "featured": false
 },
 {
  "id": "arcade",
  "name": "Arcade Classics",
  "short": "ARCADE",
  "generation": "Arcade",
  "desc": "A experiência clássica dos fliperamas",
  "symbol": "◉",
  "colors": [
   "#8b5a36",
   "#342018"
  ],
  "logo": "arcade.png",
  "category": "Arcade",
  "brand": "Arcade",
  "featured": false
 },
 {
  "id": "mame",
  "name": "MAME",
  "short": "MAME",
  "generation": "Arcade",
  "desc": "Uma biblioteca de máquinas arcade",
  "symbol": "◉",
  "colors": [
   "#8b5a36",
   "#342018"
  ],
  "logo": "mame.png",
  "category": "Arcade",
  "brand": "MAME",
  "featured": false
 },
 {
  "id": "neogeo",
  "name": "Neo Geo AES / MVS",
  "short": "NEO GEO",
  "generation": "Arcade",
  "desc": "A força dos jogos de luta",
  "symbol": "◉",
  "colors": [
   "#7a4c38",
   "#321e25"
  ],
  "logo": "snk_neogeo.png",
  "category": "Arcade",
  "brand": "SNK",
  "featured": false
 },
 {
  "id": "neogeocd",
  "name": "Neo Geo CD",
  "short": "NEO GEO CD",
  "generation": "Arcade",
  "desc": "Clássicos SNK em CD",
  "symbol": "◉",
  "colors": [
   "#7a4c38",
   "#321e25"
  ],
  "logo": "snk_neogeo_cd.png",
  "category": "Arcade",
  "brand": "SNK",
  "featured": false
 },
 {
  "id": "neogeopocket",
  "name": "Neo Geo Pocket",
  "short": "NGP",
  "generation": "Portátil",
  "desc": "SNK em formato portátil",
  "symbol": "◉",
  "colors": [
   "#7a4c38",
   "#321e25"
  ],
  "logo": "snk_neogeo_pocket.png",
  "category": "Portáteis",
  "brand": "SNK",
  "featured": false
 },
 {
  "id": "neogeopocketcolor",
  "name": "Neo Geo Pocket Color",
  "short": "NGPC",
  "generation": "Portátil",
  "desc": "Portátil SNK em cores",
  "symbol": "◉",
  "colors": [
   "#7a4c38",
   "#321e25"
  ],
  "logo": "snk_neogeo_pocket_color.png",
  "category": "Portáteis",
  "brand": "SNK",
  "featured": false
 },
 {
  "id": "3do",
  "name": "3DO Interactive Multiplayer",
  "short": "3DO",
  "generation": "5ª geração",
  "desc": "Multimídia e jogos em CD",
  "symbol": "◉",
  "colors": [
   "#56627d",
   "#202a3d"
  ],
  "logo": "3do.png",
  "category": "Consoles",
  "brand": "3DO",
  "featured": false
 },
 {
  "id": "pcengine",
  "name": "NEC PC Engine",
  "short": "PC ENGINE",
  "generation": "16 bits",
  "desc": "A potência compacta da NEC",
  "symbol": "◉",
  "colors": [
   "#526d83",
   "#1c2c3b"
  ],
  "logo": "nec_pcengine.png",
  "category": "Consoles",
  "brand": "NEC",
  "featured": false
 },
 {
  "id": "pcenginecd",
  "name": "NEC PC Engine CD",
  "short": "PCE CD",
  "generation": "Expansão CD",
  "desc": "A biblioteca CD da PC Engine",
  "symbol": "◉",
  "colors": [
   "#526d83",
   "#1c2c3b"
  ],
  "logo": "nec_pcengine_cdrom.png",
  "category": "Consoles",
  "brand": "NEC",
  "featured": false
 },
 {
  "id": "turbografx16",
  "name": "TurboGrafx-16",
  "short": "TG-16",
  "generation": "16 bits",
  "desc": "A versão ocidental da PC Engine",
  "symbol": "◉",
  "colors": [
   "#526d83",
   "#1c2c3b"
  ],
  "logo": "nec_turbografx16.png",
  "category": "Consoles",
  "brand": "NEC",
  "featured": false
 },
 {
  "id": "pcfx",
  "name": "NEC PC-FX",
  "short": "PC-FX",
  "generation": "5ª geração",
  "desc": "Uma plataforma japonesa em CD",
  "symbol": "◉",
  "colors": [
   "#526d83",
   "#1c2c3b"
  ],
  "logo": "nec_pcfx.png",
  "category": "Consoles",
  "brand": "NEC",
  "featured": false
 },
 {
  "id": "wonderswan",
  "name": "Bandai WonderSwan",
  "short": "WONDERSWAN",
  "generation": "Portátil",
  "desc": "Um portátil diferente",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "bandai_wonderswan.png",
  "category": "Portáteis",
  "brand": "Bandai",
  "featured": false
 },
 {
  "id": "wonderswancolor",
  "name": "WonderSwan Color",
  "short": "WS COLOR",
  "generation": "Portátil",
  "desc": "A evolução colorida do WonderSwan",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "bandai_wonderswan_color.png",
  "category": "Portáteis",
  "brand": "Bandai",
  "featured": false
 },
 {
  "id": "colecovision",
  "name": "ColecoVision",
  "short": "COLECO",
  "generation": "2ª geração",
  "desc": "Arcade em casa nos anos 80",
  "symbol": "◉",
  "colors": [
   "#657b8a",
   "#263541"
  ],
  "logo": "coleco_vision.png",
  "category": "Consoles",
  "brand": "Coleco",
  "featured": false
 },
 {
  "id": "intellivision",
  "name": "Intellivision",
  "short": "INTELLIVISION",
  "generation": "2ª geração",
  "desc": "Uma alternativa clássica de 16 bits",
  "symbol": "◉",
  "colors": [
   "#657b8a",
   "#263541"
  ],
  "logo": "mattel_intellivision.png",
  "category": "Consoles",
  "brand": "Mattel",
  "featured": false
 },
 {
  "id": "vectrex",
  "name": "Vectrex",
  "short": "VECTREX",
  "generation": "2ª geração",
  "desc": "Gráficos vetoriais em casa",
  "symbol": "◉",
  "colors": [
   "#657b8a",
   "#263541"
  ],
  "logo": "vectrex.png",
  "category": "Consoles",
  "brand": "GCE",
  "featured": false
 },
 {
  "id": "odyssey2",
  "name": "Magnavox Odyssey²",
  "short": "ODYSSEY²",
  "generation": "2ª geração",
  "desc": "Uma das primeiras gerações domésticas",
  "symbol": "◉",
  "colors": [
   "#657b8a",
   "#263541"
  ],
  "logo": "magnavox_odyssey2.png",
  "category": "Consoles",
  "brand": "Magnavox",
  "featured": false
 },
 {
  "id": "c64",
  "name": "Commodore 64",
  "short": "C64",
  "generation": "Computador 8 bits",
  "desc": "Um ícone da computação doméstica",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "commodore_64.png",
  "category": "Computadores",
  "brand": "Commodore",
  "featured": false
 },
 {
  "id": "amiga",
  "name": "Commodore Amiga",
  "short": "AMIGA",
  "generation": "Computador 16/32 bits",
  "desc": "Uma lenda dos jogos de computador",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "commodore_amiga.png",
  "category": "Computadores",
  "brand": "Commodore",
  "featured": false
 },
 {
  "id": "amigacd32",
  "name": "Amiga CD32",
  "short": "CD32",
  "generation": "Console em CD",
  "desc": "A família Amiga em formato console",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "commodore_amiga_cd32.png",
  "category": "Consoles",
  "brand": "Commodore",
  "featured": false
 },
 {
  "id": "amstradcpc",
  "name": "Amstrad CPC",
  "short": "CPC",
  "generation": "Computador 8 bits",
  "desc": "Computação e jogos domésticos",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "amstrad_cpc.png",
  "category": "Computadores",
  "brand": "Amstrad",
  "featured": false
 },
 {
  "id": "msx",
  "name": "MSX",
  "short": "MSX",
  "generation": "Computador 8 bits",
  "desc": "Um padrão de computadores para jogos",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "msx.png",
  "category": "Computadores",
  "brand": "MSX",
  "featured": false
 },
 {
  "id": "msx2",
  "name": "MSX2",
  "short": "MSX2",
  "generation": "Computador 8 bits",
  "desc": "A evolução do padrão MSX",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "msx2.png",
  "category": "Computadores",
  "brand": "MSX",
  "featured": false
 },
 {
  "id": "zxspectrum",
  "name": "Sinclair ZX Spectrum",
  "short": "ZX SPECTRUM",
  "generation": "Computador 8 bits",
  "desc": "Um clássico britânico",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "sinclair_zxspectrum.png",
  "category": "Computadores",
  "brand": "Sinclair",
  "featured": false
 },
 {
  "id": "x68000",
  "name": "Sharp X68000",
  "short": "X68000",
  "generation": "Computador 16 bits",
  "desc": "Uma máquina cultuada no Japão",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "sharp_x68000.png",
  "category": "Computadores",
  "brand": "Sharp",
  "featured": false
 },
 {
  "id": "atarist",
  "name": "Atari ST",
  "short": "ATARI ST",
  "generation": "Computador 16 bits",
  "desc": "Computação e jogos da Atari",
  "symbol": "◉",
  "colors": [
   "#8a6748",
   "#35251f"
  ],
  "logo": "atari_st.png",
  "category": "Computadores",
  "brand": "Atari",
  "featured": false
 },
 {
  "id": "dos",
  "name": "DOS / PC",
  "short": "DOS",
  "generation": "Computador",
  "desc": "Jogos clássicos de PC",
  "symbol": "◉",
  "colors": [
   "#536b83",
   "#1e2c3a"
  ],
  "logo": "dosbox.png",
  "category": "Computadores",
  "brand": "PC",
  "featured": false
 },
 {
  "id": "pc",
  "name": "PC (Windows)",
  "short": "PC",
  "generation": "Jogos instalados",
  "desc": "Seus jogos da Steam, Epic, GOG e outros",
  "symbol": "◉",
  "colors": [
   "#3d5a80",
   "#141f33"
  ],
  "logo": "",
  "category": "Computadores",
  "brand": "PC",
  "featured": true
 }
];

const emulators = [
 {
  "id": "rpcs3",
  "name": "RPCS3",
  "tag": "PLAYSTATION 3",
  "desc": "Emulador de PlayStation 3 para desktop.",
  "platforms": [
   "ps3"
  ],
  "mark": "RPCS3",
  "kind": "Desktop"
 },
 {
  "id": "pcsx2",
  "name": "PCSX2",
  "tag": "PLAYSTATION 2",
  "desc": "Emulação de PlayStation 2 para desktop.",
  "platforms": [
   "ps2"
  ],
  "mark": "PCSX2",
  "kind": "Desktop"
 },
 {
  "id": "duckstation",
  "name": "DuckStation",
  "tag": "PLAYSTATION",
  "desc": "Emulação de PlayStation original.",
  "platforms": [
   "ps1"
  ],
  "mark": "DUCKSTATION",
  "kind": "Desktop"
 },
 {
  "id": "ppsspp",
  "name": "PPSSPP",
  "tag": "PSP",
  "desc": "Emulador de PSP para várias plataformas.",
  "platforms": [
   "psp"
  ],
  "mark": "PPSSPP",
  "kind": "Desktop / Mobile"
 },
 {
  "id": "vita3k",
  "name": "Vita3K",
  "tag": "PLAYSTATION VITA",
  "desc": "Emulador experimental de PlayStation Vita.",
  "platforms": [
   "vita"
  ],
  "mark": "VITA3K",
  "kind": "Desktop"
 },
 {
  "id": "xenia",
  "name": "Xenia",
  "tag": "XBOX 360",
  "desc": "Emulador de Xbox 360 para desktop.",
  "platforms": [
   "x360"
  ],
  "mark": "XENIA",
  "kind": "Desktop"
 },
 {
  "id": "xemu",
  "name": "xemu",
  "tag": "XBOX ORIGINAL",
  "desc": "Emulador de Xbox original.",
  "platforms": [
   "xbox"
  ],
  "mark": "XEMU",
  "kind": "Desktop"
 },
 {
  "id": "dolphin",
  "name": "Dolphin",
  "tag": "GAMECUBE · WII",
  "desc": "Emulação de Nintendo GameCube e Wii.",
  "platforms": [
   "gamecube",
   "wii"
  ],
  "mark": "DOLPHIN",
  "kind": "Desktop"
 },
 {
  "id": "cemu",
  "name": "Cemu",
  "tag": "WII U",
  "desc": "Emulador de Nintendo Wii U.",
  "platforms": [
   "wiiu"
  ],
  "mark": "CEMU",
  "kind": "Desktop"
 },
 {
  "id": "melonds",
  "name": "melonDS",
  "tag": "NINTENDO DS",
  "desc": "Emulação de Nintendo DS.",
  "platforms": [
   "nds"
  ],
  "mark": "melonDS",
  "kind": "Desktop"
 },
 {
  "id": "azahar",
  "name": "Azahar",
  "tag": "NINTENDO 3DS",
  "desc": "Emulador de Nintendo 3DS.",
  "platforms": [
   "3ds"
  ],
  "mark": "AZAHAR",
  "kind": "Desktop"
 },
 {
  "id": "retroarch",
  "name": "RetroArch",
  "tag": "MULTI-SISTEMA",
  "desc": "Frontend para núcleos de emulação. Requer os cores correspondentes.",
  "platforms": [
   "nes",
   "snes",
   "n64",
   "gameboy",
   "gbc",
   "gba",
   "nds",
   "genesis",
   "mastersystem",
   "gamegear",
   "ps1",
   "arcade",
   "neogeo",
   "atari2600",
   "atari7800"
  ],
  "mark": "RETROARCH",
  "kind": "Multi-sistema"
 },
 {
  "id": "mame",
  "name": "MAME",
  "tag": "ARCADE",
  "desc": "Preserva e executa sistemas de arcade compatíveis.",
  "platforms": [
   "arcade",
   "mame"
  ],
  "mark": "MAME",
  "logo": "mame.png",
  "kind": "Desktop"
 },
 {
  "id": "flycast",
  "name": "Flycast",
  "tag": "DREAMCAST · NAOMI",
  "desc": "Emulação de Dreamcast e plataformas arcade relacionadas.",
  "platforms": [
   "dreamcast"
  ],
  "mark": "FLYCAST",
  "kind": "Desktop"
 },
 {
  "id": "mgba",
  "name": "mGBA",
  "tag": "GAME BOY · GBA",
  "desc": "Emulação de Game Boy, Game Boy Color e Game Boy Advance.",
  "platforms": [
   "gameboy",
   "gbc",
   "gba"
  ],
  "mark": "mGBA",
  "kind": "Desktop"
 },
 {
  "id": "snes9x",
  "name": "Snes9x",
  "tag": "SUPER NINTENDO",
  "desc": "Emulador de Super Nintendo.",
  "platforms": [
   "snes"
  ],
  "mark": "SNES9X",
  "kind": "Desktop"
 },
 {
  "id": "genesisplus",
  "name": "Genesis Plus GX",
  "tag": "SEGA CLÁSSICA",
  "desc": "Núcleo para plataformas clássicas da Sega.",
  "platforms": [
   "sg1000",
   "mastersystem",
   "genesis",
   "segacd",
   "gamegear"
  ],
  "mark": "GENESIS PLUS GX",
  "kind": "Core / Multi-sistema"
 },
 {
  "id": "dosbox",
  "name": "DOSBox",
  "tag": "DOS · PC",
  "desc": "Ambiente para jogos clássicos de DOS.",
  "platforms": [
   "dos"
  ],
  "mark": "DOSBOX",
  "logo": "dosbox.png",
  "kind": "Desktop"
 }
];
const ROM_FORMATS={
 rpcs3:{ps3:['pkg']},pcsx2:{ps2:['iso','chd','cso','elf']},duckstation:{ps1:['cue','chd','iso','pbp','m3u','bin']},
 ppsspp:{psp:['iso','cso','chd','pbp']},vita3k:{vita:['vpk']},xenia:{x360:['xex','iso']},xemu:{xbox:['iso','xiso','xbe']},
 dolphin:{gamecube:['iso','gcm','gcz','ciso','wbfs','wia','rvz'],wii:['iso','gcm','gcz','ciso','wbfs','wia','rvz','nfs']},
 cemu:{wiiu:['wud','wux']},melonds:{nds:['nds']},azahar:{'3ds':['3ds','cci','cxi','cia']},
 retroarch:{nes:['nes','unf','unif','zip'],snes:['sfc','smc','fig','swc','zip'],n64:['z64','n64','v64','zip'],gameboy:['gb','zip'],gbc:['gbc','zip'],gba:['gba','agb','zip'],nds:['nds','zip'],genesis:['md','gen','smd','bin','zip'],mastersystem:['sms','zip'],gamegear:['gg','zip'],sg1000:['sg','zip'],segacd:['cue','chd','iso','m3u'],ps1:['cue','chd','iso','pbp','m3u'],arcade:['zip','7z'],mame:['zip','7z'],neogeo:['zip'],atari2600:['a26','bin','zip'],atari7800:['a78','bin','zip'],sega32x:['32x','zip'],pcengine:['pce','zip'],lynx:['lnx','zip'],virtualboy:['vb','zip'],neogeopocket:['ngp','zip'],neogeopocketcolor:['ngc','zip'],wonderswan:['ws','zip'],wonderswancolor:['wsc','zip']},
 mame:{arcade:['zip','7z'],mame:['zip','7z']},flycast:{dreamcast:['chd','gdi','cdi','cue','m3u','zip']},
 mgba:{gameboy:['gb'],gbc:['gbc'],gba:['gba','agb']},snes9x:{snes:['sfc','smc','fig','swc']},
 genesisplus:{sg1000:['sg'],mastersystem:['sms'],genesis:['md','gen','smd','bin'],segacd:['cue','chd','iso','m3u'],gamegear:['gg']},
 dosbox:{dos:['zip','conf','exe','bat']}
};
let customGames = JSON.parse(localStorage.getItem('arcade_custom_games') || '[]');
let gameLaunchOptions=JSON.parse(localStorage.getItem('arcade_game_launch_options')||'{}');
let launchers = JSON.parse(localStorage.getItem('arcade_launchers') || '{}');
let emulatorProfiles = JSON.parse(localStorage.getItem('arcade_emulator_profiles') || '{}');
let showAllSystems = true;
let selectedSystem = 'all';
const systemByIdMap = new Map(systems.map(system=>[system.id,system]));
let gameById = new Map();
let gameByLaunchPath = new Map();
let gamesBySystem = new Map();
let gameCountsBySystem = new Map();
let gamesByEmulatorSystem = new Map();
let gameSearchIndex = [];
let games = [...customGames];
/* "7th Saga, The" → "The 7th Saga" (nomes de arquivo No-Intro põem o artigo no fim) */
function niceTitle(t){return String(t||'').replace(/^(.+?),\s*(The|A|An|Les|Le|La|Die|Der|Das|O|Os)\b(\s*[-:(\[].*)?$/i,(m,a,b,c)=>b+' '+a+(c||''))}
/* Ordem alfabética ignorando o artigo do começo e acentos ("The 7th Saga" fica no 7) */
function titleSortKey(t){return niceTitle(t).normalize('NFD').replace(/[̀-ͯ]/g,'').replace(/^(the|a|an|o|os)\s+/i,'').toLowerCase()}
const titleCollator=new Intl.Collator('pt-BR',{numeric:true,sensitivity:'base'}),titleSortCache=new Map();
function rebuildGameIndexes(){
 gameById=new Map();gameByLaunchPath=new Map();gamesBySystem=new Map();gameCountsBySystem=new Map();gamesByEmulatorSystem=new Map();gameSearchIndex=[];
 for(const game of games){
  if(!game||!game.id)continue;
  gameById.set(game.id,game);
  gameSearchIndex.push({game,text:String([game.title,game.fileName,game.archiveTitle,game.system,game.genre].filter(Boolean).join(' ')).normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase()});
  let list=gamesBySystem.get(game.system);if(!list){list=[];gamesBySystem.set(game.system,list)}
  list.push(game);gameCountsBySystem.set(game.system,list.length);
  const launchPaths=[game.standaloneExe,...(game.launchOptions||[]).map(option=>option.path)].filter(Boolean);
  for(const launchPath of launchPaths){const key=String(launchPath).replaceAll('/','\\').toLowerCase();if(key&&!gameByLaunchPath.has(key))gameByLaunchPath.set(key,game)}
  if(game.emulatorId){const key=game.emulatorId+'|'+game.system;let emuList=gamesByEmulatorSystem.get(key);if(!emuList){emuList=[];gamesByEmulatorSystem.set(key,emuList)}emuList.push(game)}
 }
 /* Cada console em ordem alfabética (antes ficava na ordem em que os arquivos foram lidos) */
 const sk=t=>{let v=titleSortCache.get(t);if(v===undefined){v=titleSortKey(t);titleSortCache.set(t,v)}return v};
 const byTitle=(a,b)=>titleCollator.compare(sk(a.title),sk(b.title));
 for(const l of gamesBySystem.values())l.sort(byTitle);
 for(const l of gamesByEmulatorSystem.values())l.sort(byTitle);
}
function rebuildGames(){games=[...customGames];games.forEach(game=>{if(gameLaunchOptions[game.id])game.launchOptions=[...(game.launchOptions||[]),...gameLaunchOptions[game.id]]});rebuildGameIndexes()}
rebuildGames();
function removeDuplicatePorts(){const seen=new Set(Object.values(gameLaunchOptions).flatMap(options=>Array.isArray(options)?options.map(option=>String(option.path||'').replaceAll('/','\\').toLowerCase()):[]).filter(Boolean)),ids=new Set(),before=customGames.length;customGames=customGames.filter(game=>{if(ids.has(game.id))return false;ids.add(game.id);const path=String(game.standaloneExe||'').replaceAll('/','\\').toLowerCase();if(!path)return true;if(seen.has(path))return false;seen.add(path);return true});if(customGames.length!==before){localStorage.setItem('arcade_custom_games',JSON.stringify(customGames));rebuildGames()}}
removeDuplicatePorts();

const $ = s => document.querySelector(s);

/* Notificação: fica o tempo de ler (mais texto = mais tempo), pausa com o mouse em cima, é lida pelo leitor de tela
   e entra no histórico (menu rápido F1 › Notificações). */
const hubToastLog=[];
function toast(message){
 const msg=String(message==null?'':message);if(!msg)return;
 hubToastLog.unshift({msg,at:new Date()});if(hubToastLog.length>30)hubToastLog.length=30;
 /* Aviso em cartão no canto de cima (estilo console): ícone, título curto e a mensagem; até 3 empilhados */
 let st=$('#mToasts');
 if(!st){st=document.createElement('div');st.id='mToasts';st.className='m-toasts';st.setAttribute('role','status');st.setAttribute('aria-live','polite');document.body.append(st)}
 const prev=st.firstElementChild;if(prev&&prev.dataset.msg===msg&&!prev.classList.contains('out')){clearTimeout(prev._t);prev._t=setTimeout(()=>dropToast(prev),toastMs(msg));return}
 const low=msg.toLowerCase(),kind=/(erro|falh|não foi|não consegui|nao foi|inválid|bloquead|sem conexão|offline)/.test(low)?'bad':/(nuvem|cloud|sincroniz|drive)/.test(low)?'cloud':/(captura|screenshot|foto)/.test(low)?'shot':/(conquist|troféu|trofeu|achievement)/.test(low)?'trophy':/(pronto|instalad|salv|adicionad|configurad|conclu|feito|✓)/.test(low)?'ok':'info';
 const icon={bad:'!',cloud:'☁',shot:'▣',trophy:'🏆',ok:'✓',info:''}[kind];
 const title={bad:'Atenção',cloud:'Mimic Cloud',shot:'Captura',trophy:'Conquista',ok:'Pronto',info:'mimic'}[kind];
 const n=document.createElement('div');n.className='m-toast '+kind;n.dataset.msg=msg;
 n.innerHTML='<span class="mt-ic">'+(icon||'<img src="assets/brand/mimic-rosto.svg" alt="">')+'</span><span class="mt-tx"><b>'+title+'</b><span></span></span>';
 n.querySelector('.mt-tx span').textContent=msg;
 n.addEventListener('mouseenter',()=>clearTimeout(n._t));n.addEventListener('mouseleave',()=>{n._t=setTimeout(()=>dropToast(n),1500)});
 n.addEventListener('click',()=>dropToast(n));
 st.prepend(n);void n.offsetWidth;n.classList.add('show');   /* força o estado inicial e anima a entrada (sem depender de quadro de animação) */
 [...st.children].slice(3).forEach(dropToast);
 n._t=setTimeout(()=>dropToast(n),toastMs(msg))}
function toastMs(msg){return Math.min(12000,Math.max(4000,1800+msg.length*55))}
function dropToast(n){if(!n||n.classList.contains('out'))return;clearTimeout(n._t);n.classList.add('out');n.classList.remove('show');setTimeout(()=>n.remove(),420)}

// Frontend PS2 fornecido pelo usuário (Torre Azul), incorporado para funcionar
// dentro deste único HTML, sem depender de um segundo arquivo.
// Frontend PS2 (Torre Azul): assets/ps2-front.html, carregado apenas quando abre.

// PS2 Portal: uma linha do tempo central. Os durações nunca são reduzidas a 1ms.
const PS2_TIMING=Object.freeze({expand:1900, blackout:850, reveal:1900, exitDark:800, contract:1500});
let ps2Busy=false,ps2Mode='hub',ps2OriginRect=null,ps2OriginCard=null;
let ps2LoadPromise=null,ps2MenuResolve=null,ps2MenuPromise=null;
const ps2ById=id=>document.getElementById(id);
const ps2Wait=ms=>new Promise(resolve=>setTimeout(resolve,ms));
const ps2Paint=()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
function ps2RectFrom(el){
 const r=el?.isConnected?el.getBoundingClientRect():ps2OriginRect;
 return r ? {left:r.left,top:r.top,width:r.width,height:r.height} : {left:innerWidth*.42,top:innerHeight*.4,width:210,height:165};
}
function ps2At(rect){
 const card=ps2ById('ps2PortalCard');
 card.style.left=rect.left+'px';card.style.top=rect.top+'px';
 card.style.width=rect.width+'px';card.style.height=rect.height+'px';
}
const ps2Ease=t=>t<.5?4*t*t*t:1-Math.pow(-2*t+2,3)/2;
function ps2Timeline(duration,step){
 // requestAnimationFrame controla a geometria a partir de um relógio real.
 // Se a aba perder foco, a próxima atualização retoma a posição correta.
 return new Promise(resolve=>{
  let start=null;
  function frame(time){
   if(start===null)start=time;
   const progress=Math.max(0,Math.min(1,(time-start)/duration));
   step(progress,ps2Ease(progress));
   if(progress<1)requestAnimationFrame(frame);else resolve();
  }
  requestAnimationFrame(frame);
 });
}
function ps2Lerp(a,b,t){return a+(b-a)*t}
function ps2LerpRect(a,b,t){return{
 left:ps2Lerp(a.left,b.left,t),top:ps2Lerp(a.top,b.top,t),
 width:ps2Lerp(a.width,b.width,t),height:ps2Lerp(a.height,b.height,t)
}}
function ps2FullRect(){return{left:0,top:0,width:innerWidth,height:innerHeight}}
function ps2ShowPortal(){
 const p=ps2ById('ps2Portal'),card=ps2ById('ps2PortalCard');
 p.classList.add('active');p.setAttribute('aria-hidden','false');
 card.style.display='block';
 ps2ById('ps2Curtain').style.opacity='0';
 ps2ById('ps2PortalStatus').classList.remove('visible');
 card.querySelector('.portal-dark').style.opacity='0';
 card.querySelector('.portal-card-content').style.opacity='1';
 card.querySelector('.portal-edge').style.opacity='0';
 card.style.borderRadius='6px';
 card.style.borderColor='#799edc55';
}
function ps2HidePortal(){
 const p=ps2ById('ps2Portal');p.classList.remove('active');p.setAttribute('aria-hidden','true');
 ps2ById('ps2PortalStatus').classList.remove('visible');
 ps2ById('ps2PortalCard').style.display='none';
 ps2ById('ps2Curtain').style.opacity='0';
}
function ps2Post(type){try{ps2ById('ps2Frame').contentWindow.postMessage({type},'*')}catch(e){}}
// PS2 standalone frontend lifecycle. READY is acknowledged by the child.
let ps2ReadyResolve=null;
function ps2EnsureFrame(){
 if(ps2LoadPromise)return ps2LoadPromise;
 ps2LoadPromise=new Promise(resolve=>{
  const iframe=ps2ById('ps2Frame');
  let settled=false;
  function done(result){if(settled)return;settled=true;ps2ReadyResolve=null;resolve(result)}
  ps2ReadyResolve=done;
  const onload=()=>{ps2Post('ARCADE_HUB_PING_PS2')};
  iframe.addEventListener('load',onload,{once:true});
  try{
   fetch('assets/ps2-front.html').then(r=>{if(!r.ok)throw new Error('HTTP '+r.status);return r.text()}).then(html=>{iframe.srcdoc=html}).catch(err=>{console.error('Erro ao carregar Torre Azul:',err);done(false)});

  }catch(err){console.error('Erro ao carregar Torre Azul:',err);done(false)}
  // Browser file:// implementations vary: verify both the frame and its handshake.
  setTimeout(()=>{if(!settled)ps2Post('ARCADE_HUB_PING_PS2')},800);
  setTimeout(()=>{if(!settled)ps2Post('ARCADE_HUB_PING_PS2')},1800);
  setTimeout(()=>{if(!settled)done(false)},6000);
 });
 return ps2LoadPromise;
}
window.addEventListener('message',e=>{
 if(e.source!==ps2ById('ps2Frame').contentWindow)return;
 if(e.data?.type==='ARCADE_HUB_PS2_READY' && ps2ReadyResolve)ps2ReadyResolve(true);
 if(e.data?.type==='ARCADE_HUB_CLOSE_PS2')closePS2();
});
async function openPS2(originCard){
 if(ps2Busy||ps2Mode==='ps2'||ps3Busy||ps3Mode==='ps3')return;
 ps2Busy=true;
 const hub=document.querySelector('.app'),shell=ps2ById('ps2Shell'),p=ps2ById('ps2Portal');
 const card=ps2ById('ps2PortalCard'),curtain=ps2ById('ps2Curtain');
 ps2OriginCard=originCard?.isConnected?originCard:ps2OriginCard;
 ps2OriginRect=ps2RectFrom(ps2OriginCard);
 const from={...ps2OriginRect},to=ps2FullRect();
 ps2ShowPortal();ps2At(from);document.body.classList.add('ps2-portal-lock');
 if(ps2OriginCard)ps2OriginCard.style.visibility='hidden';
 // O front carrega apenas por baixo da animação, nunca assume a tela neste ponto.
 const loading=ps2EnsureFrame();
 await ps2Paint();
 await ps2Timeline(PS2_TIMING.expand,(p,e)=>{
  ps2At(ps2LerpRect(from,to,e));
  card.style.borderRadius=ps2Lerp(6,0,e)+'px';
  card.querySelector('.portal-card-content').style.opacity=String(1-Math.min(1,p*1.9));
  card.querySelector('.portal-edge').style.opacity=String(Math.sin(Math.PI*p)*.9);
  card.querySelector('.portal-dark').style.opacity=String(Math.pow(p,1.9));
 });
 // O quadro final deve estar PRETO antes de qualquer troca de tela.
 curtain.style.opacity='1';
 card.style.display='none';
 await ps2Paint();
 const loadOk=await loading;
 if(!loadOk){ps2ById('ps2PortalStatus').textContent='Falha ao carregar PS2';ps2ById('ps2PortalStatus').classList.add('visible');await ps2Wait(1400);ps2HidePortal();if(ps2OriginCard)ps2OriginCard.style.visibility='';document.body.classList.remove('ps2-portal-lock');ps2ById('ps2Frame').removeAttribute('srcdoc');ps2LoadPromise=null;ps2Busy=false;return}
 ps2ById('ps2PortalStatus').textContent='Iniciando Torre Azul';
 ps2ById('ps2PortalStatus').classList.add('visible');
 await ps2Wait(PS2_TIMING.blackout);
 ps2ById('ps2PortalStatus').classList.remove('visible');
 hub.classList.add('ps2-away');shell.classList.add('open');shell.setAttribute('aria-hidden','false');
 ps2Mode='ps2';
 await ps2Paint();
 ps2Post('ARCADE_HUB_START_PS2');
 await ps2Timeline(PS2_TIMING.reveal,(progress,e)=>{
   curtain.style.opacity=String(1-e);
 });
 ps2HidePortal();ps2Busy=false;
 try{ps2ById('ps2Frame').contentWindow.focus()}catch(e){}
}
async function closePS2(){
 if(ps2Busy||ps2Mode!=='ps2')return;
 ps2Busy=true;
 const shell=ps2ById('ps2Shell'),hub=document.querySelector('.app'),curtain=ps2ById('ps2Curtain'),card=ps2ById('ps2PortalCard');
 ps2ShowPortal();card.style.display='none';
 await ps2Paint();
 await ps2Timeline(PS2_TIMING.exitDark,(p,e)=>{curtain.style.opacity=String(e)});
 curtain.style.opacity='1';
 ps2Post('ARCADE_HUB_SUSPEND_PS2');
 shell.classList.remove('open');shell.setAttribute('aria-hidden','true');hub.classList.remove('ps2-away');
 ps2ById('ps2Frame').removeAttribute('srcdoc');
 ps2LoadPromise=null;
 await ps2Paint();
 const from=ps2FullRect(),to=ps2RectFrom(ps2OriginCard);
 ps2At(from);card.style.display='block';card.style.borderRadius='0px';
 card.querySelector('.portal-dark').style.opacity='1';card.querySelector('.portal-card-content').style.opacity='0';
 curtain.style.opacity='0';
 await ps2Timeline(PS2_TIMING.contract,(p,e)=>{
   ps2At(ps2LerpRect(from,to,e));card.style.borderRadius=ps2Lerp(0,6,e)+'px';
   card.querySelector('.portal-dark').style.opacity=String(1-Math.pow(p,1.5));
   card.querySelector('.portal-card-content').style.opacity=String(Math.max(0,(p-.55)/.45));
 });
 if(ps2OriginCard?.isConnected)ps2OriginCard.style.visibility='';
 ps2HidePortal();document.body.classList.remove('ps2-portal-lock');
 ps2Mode='hub';ps2Busy=false;
}
window.addEventListener('keydown',e=>{
 if(e.key==='Escape'&&ps2Mode==='ps2'&&document.activeElement!==ps2ById('ps2Frame')){e.preventDefault();closePS2()}
 if(e.key==='Escape'&&ps1Mode==='ps1'&&document.activeElement!==ps2ById('ps1Frame')){e.preventDefault();e.stopImmediatePropagation();closePS1()}
});


// Frontend PS1 (Estante 32 Bits): assets/ps1-front.html, carregado só quando abre.
// Diferente dos outros, usa a biblioteca de verdade: os jogos de PS1 do mimic, capas, tempo de jogo, favoritos
// e o mesmo jeito de iniciar (emulador configurado). O iframe é da mesma origem e fala pela window.PS1Hub.
let ps1Busy=false,ps1Mode='hub',ps1OriginCard=null,ps1OriginRect=null,ps1LoadPromise=null,ps1ReadyResolve=null;
const PS1_TIMING=Object.freeze({expand:1500,blackout:450,reveal:1100,exitDark:600,contract:1150});
function ps1Post(type){try{ps2ById('ps1Frame').contentWindow.postMessage({type},'*')}catch(e){}}
function ps1EnsureFrame(){
 if(ps1LoadPromise)return ps1LoadPromise;
 ps1LoadPromise=new Promise(resolve=>{
  const iframe=ps2ById('ps1Frame');let settled=false;
  const done=r=>{if(settled)return;settled=true;ps1ReadyResolve=null;resolve(r)};ps1ReadyResolve=done;
  iframe.addEventListener('load',()=>ps1Post('ARCADE_HUB_PING_PS1'),{once:true});
  fetch('assets/ps1-front.html',{cache:'no-store'}).then(r=>{if(!r.ok)throw new Error('HTTP '+r.status);return r.text()}).then(html=>{iframe.srcdoc=html}).catch(err=>{console.error('Erro ao carregar o front de PS1:',err);done(false)});
  setTimeout(()=>{if(!settled)ps1Post('ARCADE_HUB_PING_PS1')},900);
  setTimeout(()=>{if(!settled)done(false)},6000);
 });
 return ps1LoadPromise}
window.addEventListener('message',e=>{
 if(e.source!==ps2ById('ps1Frame')?.contentWindow)return;
 if(e.data?.type==='ARCADE_HUB_PS1_READY'&&ps1ReadyResolve)ps1ReadyResolve(true);
 if(e.data?.type==='ARCADE_HUB_CLOSE_PS1')closePS1();
});
/* O cartão que expande é o mesmo do PS2, com o texto e as cores do PS1 enquanto dura a animação */
function ps1PortalLook(on){
 const card=ps2ById('ps2PortalCard');if(!card)return;
 const n=card.querySelector('.portal-name'),s=card.querySelector('.portal-sub'),g=card.querySelector('.portal-gen');
 if(on){card.dataset.saved=JSON.stringify([n.textContent,s.textContent,g.textContent]);n.textContent='Estante 32 Bits';s.textContent='PlayStation · Sua biblioteca';g.textContent='5ª GERAÇÃO';card.classList.add('ps1-look')}
 else{try{const[a,b,c]=JSON.parse(card.dataset.saved||'[]');if(a){n.textContent=a;s.textContent=b;g.textContent=c}}catch{}card.classList.remove('ps1-look')}}
async function openPS1(originCard){
 if(ps1Busy||ps1Mode==='ps1'||ps2Busy||ps2Mode==='ps2'||ps3Busy||ps3Mode==='ps3')return;
 ps1Busy=true;
 const hub=document.querySelector('.app'),shell=ps2ById('ps1Shell'),card=ps2ById('ps2PortalCard'),curtain=ps2ById('ps2Curtain');
 ps1OriginCard=originCard?.isConnected?originCard:ps1OriginCard;ps1OriginRect=ps2RectFrom(ps1OriginCard);
 const from={...ps1OriginRect},to=ps2FullRect();
 ps1PortalLook(true);ps2ShowPortal();ps2At(from);document.body.classList.add('ps2-portal-lock');
 if(ps1OriginCard)ps1OriginCard.style.visibility='hidden';
 const loading=ps1EnsureFrame();
 await ps2Paint();
 await ps2Timeline(PS1_TIMING.expand,(p,e)=>{ps2At(ps2LerpRect(from,to,e));card.style.borderRadius=ps2Lerp(6,0,e)+'px';
  card.querySelector('.portal-card-content').style.opacity=String(1-Math.min(1,p*1.9));card.querySelector('.portal-edge').style.opacity=String(Math.sin(Math.PI*p)*.9);card.querySelector('.portal-dark').style.opacity=String(Math.pow(p,1.9))});
 curtain.style.opacity='1';card.style.display='none';await ps2Paint();
 const ok=await loading;
 if(!ok){ps2ById('ps2PortalStatus').textContent='Falha ao carregar o PS1';ps2ById('ps2PortalStatus').classList.add('visible');await ps2Wait(1300);ps2HidePortal();ps1PortalLook(false);if(ps1OriginCard)ps1OriginCard.style.visibility='';document.body.classList.remove('ps2-portal-lock');ps2ById('ps1Frame').removeAttribute('srcdoc');ps1LoadPromise=null;ps1Busy=false;return}
 await ps2Wait(PS1_TIMING.blackout);
 hub.classList.add('ps2-away');shell.classList.add('open');shell.setAttribute('aria-hidden','false');ps1Mode='ps1';
 await ps2Paint();ps1Post('ARCADE_HUB_START_PS1');
 await ps2Timeline(PS1_TIMING.reveal,(p,e)=>{curtain.style.opacity=String(1-e)});
 ps2HidePortal();ps1PortalLook(false);ps1Busy=false;
 try{ps2ById('ps1Frame').contentWindow.focus()}catch(e){}
}
async function closePS1(){
 if(ps1Busy||ps1Mode!=='ps1')return;
 ps1Busy=true;
 const shell=ps2ById('ps1Shell'),hub=document.querySelector('.app'),curtain=ps2ById('ps2Curtain'),card=ps2ById('ps2PortalCard');
 ps1PortalLook(true);ps2ShowPortal();card.style.display='none';await ps2Paint();
 await ps2Timeline(PS1_TIMING.exitDark,(p,e)=>{curtain.style.opacity=String(e)});curtain.style.opacity='1';
 ps1Post('ARCADE_HUB_SUSPEND_PS1');
 shell.classList.remove('open');shell.setAttribute('aria-hidden','true');hub.classList.remove('ps2-away');
 ps2ById('ps1Frame').removeAttribute('srcdoc');ps1LoadPromise=null;
 await ps2Paint();
 const from=ps2FullRect(),to=ps2RectFrom(ps1OriginCard);
 ps2At(from);card.style.display='block';card.style.borderRadius='0px';card.querySelector('.portal-dark').style.opacity='1';card.querySelector('.portal-card-content').style.opacity='0';curtain.style.opacity='0';
 await ps2Timeline(PS1_TIMING.contract,(p,e)=>{ps2At(ps2LerpRect(from,to,e));card.style.borderRadius=ps2Lerp(0,6,e)+'px';card.querySelector('.portal-dark').style.opacity=String(1-Math.pow(p,1.5));card.querySelector('.portal-card-content').style.opacity=String(Math.max(0,(p-.55)/.45))});
 if(ps1OriginCard?.isConnected){ps1OriginCard.style.visibility='';ps1OriginCard.focus({preventScroll:true})}
 ps2HidePortal();ps1PortalLook(false);document.body.classList.remove('ps2-portal-lock');ps1Mode='hub';ps1Busy=false;
 if(tab==='systems'||tab==='games'){const a=document.activeElement?.dataset||{};renderMain(a.kind?{kind:a.kind,id:a.id}:null)}   /* favoritos/tempo podem ter mudado lá dentro */
}