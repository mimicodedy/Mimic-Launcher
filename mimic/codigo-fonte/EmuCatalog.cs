// Catálogo de emulação: vitrine dos jogos de cada console (só apresentação — o mimic não baixa jogos).
// Fonte dos dados: libretro-database (CC BY-SA 4.0) — nome, ano, desenvolvedora, editora, gênero, jogadores, regiões.
// Fonte das imagens: libretro-thumbnails (caixa, tela de título, foto do jogo).
// Cada console é baixado só quando o jogador chega nele, e fica guardado em disco (renova a cada 30 dias).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public static class EmuCatalog
	{
		public class Sys
		{
			public string id;
			public string name;
			public string rdb;     // arquivo do libretro-database
			public string thumbs;  // repositório do libretro-thumbnails
			public string hub;     // sistema do mimic (logo e cores)
			public bool japanOnly; // Famicom: só os jogos lançados apenas no Japão
			public string[] wiki;  // consoles recentes: listas da Wikipédia (páginas /wiki/, permitidas no robots.txt)
		}

		static Sys W(string id, string name, string hub, params string[] pages)
		{
			Sys s = new Sys();
			s.id = id; s.name = name; s.rdb = ""; s.thumbs = ""; s.hub = hub; s.wiki = pages;
			return s;
		}

		static Sys S(string id, string name, string rdb, string hub)
		{
			Sys s = new Sys();
			s.id = id; s.name = name; s.rdb = rdb; s.thumbs = rdb; s.hub = hub;
			return s;
		}

		// A ordem aqui é a ordem das prateleiras: os consoles mais jogados primeiro, computadores no fim.
		public static readonly List<Sys> Systems = Build();

		static List<Sys> Build()
		{
			List<Sys> l = new List<Sys>();
			l.Add(S("snes", "Super Nintendo", "Nintendo - Super Nintendo Entertainment System", "snes"));
			l.Add(S("ps1", "PlayStation", "Sony - PlayStation", "ps1"));
			l.Add(S("n64", "Nintendo 64", "Nintendo - Nintendo 64", "n64"));
			l.Add(S("genesis", "Mega Drive / Genesis", "Sega - Mega Drive - Genesis", "genesis"));
			l.Add(S("gba", "Game Boy Advance", "Nintendo - Game Boy Advance", "gba"));
			l.Add(S("nes", "NES", "Nintendo - Nintendo Entertainment System", "nes"));
			l.Add(S("ps2", "PlayStation 2", "Sony - PlayStation 2", "ps2"));
			l.Add(S("nds", "Nintendo DS", "Nintendo - Nintendo DS", "nds"));
			l.Add(S("gameboy", "Game Boy", "Nintendo - Game Boy", "gameboy"));
			l.Add(S("gbc", "Game Boy Color", "Nintendo - Game Boy Color", "gbc"));
			l.Add(S("psp", "PSP", "Sony - PlayStation Portable", "psp"));
			l.Add(S("gamecube", "GameCube", "Nintendo - GameCube", "gamecube"));
			l.Add(S("wii", "Wii", "Nintendo - Wii", "wii"));
			l.Add(S("switch", "Nintendo Switch", "Nintendo - Nintendo Switch", "switch"));
			l.Add(S("3ds", "Nintendo 3DS", "Nintendo - Nintendo 3DS", "3ds"));
			l.Add(S("wiiu", "Wii U", "Nintendo - Wii U", "wiiu"));
			l.Add(S("vita", "PS Vita", "Sony - PlayStation Vita", "vita"));
			l.Add(S("xbox", "Xbox", "Microsoft - Xbox", "xbox"));
			l.Add(S("x360", "Xbox 360", "Microsoft - Xbox 360", "x360"));
			l.Add(W("ps4", "PlayStation 4", "ps4", "List_of_PlayStation_4_games_(A–L)", "List_of_PlayStation_4_games_(M–Z)"));
			l.Add(W("ps5", "PlayStation 5", "ps5", "List_of_PlayStation_5_games"));
			l.Add(W("xone", "Xbox One", "xone", "List_of_Xbox_One_games_(A–L)", "List_of_Xbox_One_games_(M–Z)"));
			l.Add(W("xseries", "Xbox Series X|S", "xseries", "List_of_Xbox_Series_X_and_Series_S_games"));
			l.Add(S("arcade", "Arcade (FinalBurn Neo · inclui CPS1, CPS2 e CPS3)", "FBNeo - Arcade Games", "arcade"));
			l.Add(S("neogeo", "Neo Geo", "SNK - Neo Geo", "neogeo"));
			l.Add(S("mame", "MAME", "MAME", "mame"));
			l.Add(S("dreamcast", "Dreamcast", "Sega - Dreamcast", "dreamcast"));
			l.Add(S("saturn", "Sega Saturn", "Sega - Saturn", "saturn"));
			l.Add(S("mastersystem", "Master System", "Sega - Master System - Mark III", "mastersystem"));
			l.Add(S("gamegear", "Game Gear", "Sega - Game Gear", "gamegear"));
			l.Add(S("sega32x", "Sega 32X", "Sega - 32X", "sega32x"));
			l.Add(S("naomi", "Sega NAOMI", "Sega - Naomi", ""));
			l.Add(S("pcengine", "PC Engine / TurboGrafx-16", "NEC - PC Engine - TurboGrafx 16", "pcengine"));
			l.Add(S("pcenginecd", "PC Engine CD / TurboGrafx-CD", "NEC - PC Engine CD - TurboGrafx-CD", "pcenginecd"));
			l.Add(S("pcfx", "PC-FX", "NEC - PC-FX", "pcfx"));
			l.Add(S("segacd", "Sega CD / Mega-CD", "Sega - Mega-CD - Sega CD", "segacd"));
			l.Add(S("sg1000", "Sega SG-1000", "Sega - SG-1000", "sg1000"));
			l.Add(S("neogeocd", "Neo Geo CD", "SNK - Neo Geo CD", "neogeocd"));
			Sys fc = S("famicom", "Famicom (só no Japão)", "Nintendo - Nintendo Entertainment System", "nes"); fc.japanOnly = true; l.Add(fc);
			l.Add(S("virtualboy", "Virtual Boy", "Nintendo - Virtual Boy", "virtualboy"));
			l.Add(S("ngp", "Neo Geo Pocket", "SNK - Neo Geo Pocket", "neogeopocket"));
			l.Add(S("ngpc", "Neo Geo Pocket Color", "SNK - Neo Geo Pocket Color", "neogeopocketcolor"));
			l.Add(S("wonderswan", "WonderSwan", "Bandai - WonderSwan", "wonderswan"));
			l.Add(S("wonderswancolor", "WonderSwan Color", "Bandai - WonderSwan Color", "wonderswancolor"));
			l.Add(S("atari2600", "Atari 2600", "Atari - 2600", "atari2600"));
			l.Add(S("atari5200", "Atari 5200", "Atari - 5200", "atari5200"));
			l.Add(S("atari7800", "Atari 7800", "Atari - 7800", "atari7800"));
			l.Add(S("jaguar", "Atari Jaguar", "Atari - Jaguar", "jaguar"));
			l.Add(S("lynx", "Atari Lynx", "Atari - Lynx", "lynx"));
			l.Add(S("3do", "3DO", "The 3DO Company - 3DO", "3do"));
			l.Add(S("colecovision", "ColecoVision", "Coleco - ColecoVision", "colecovision"));
			l.Add(S("intellivision", "Intellivision", "Mattel - Intellivision", "intellivision"));
			l.Add(S("vectrex", "Vectrex", "GCE - Vectrex", "vectrex"));
			l.Add(S("odyssey2", "Magnavox Odyssey²", "Magnavox - Odyssey2", "odyssey2"));
			l.Add(S("amigacd32", "Amiga CD32", "Commodore - CD32", "amigacd32"));
			l.Add(S("cdi", "Philips CD-i", "Philips - CD-i", ""));
			l.Add(S("ps3", "PlayStation 3", "Sony - PlayStation 3", "ps3"));
			l.Add(S("c64", "Commodore 64", "Commodore - 64", "c64"));
			l.Add(S("zxspectrum", "ZX Spectrum", "Sinclair - ZX Spectrum", "zxspectrum"));
			l.Add(S("atarist", "Atari ST", "Atari - ST", "atarist"));
			l.Add(S("x68000", "Sharp X68000", "Sharp - X68000", "x68000"));
			l.Add(S("amiga", "Commodore Amiga", "Commodore - Amiga", "amiga"));
			l.Add(S("amstradcpc", "Amstrad CPC", "Amstrad - CPC", "amstradcpc"));
			l.Add(S("msx", "MSX", "Microsoft - MSX", "msx"));
			l.Add(S("msx2", "MSX2", "Microsoft - MSX2", "msx2"));
			l.Add(S("dos", "DOS", "DOS", "dos"));
			return l;
		}

		public static Sys Get(string id)
		{
			foreach (Sys s in Systems) if (s.id == id) return s;
			return null;
		}

		class Entry
		{
			public string id, title, cover, year, dev, pub, genre, users, franchise, esrb, regions;
			public int versions, score;
			public List<string> alt = new List<string>();
		}

		class State
		{
			public string state = "idle"; // idle | loading | ready | error
			public string error = "";
			public string at = "";
			public List<Entry> games;
		}

		static readonly Dictionary<string, State> states = new Dictionary<string, State>();
		static readonly object gate = new object();
		static readonly SemaphoreSlim downloads = new SemaphoreSlim(2);

		static string CacheDir { get { return Path.Combine(Store.Dir, "emucat"); } }
		static string CacheFile(Sys s) { return Path.Combine(CacheDir, s.id + ".json"); }

		static State StateOf(Sys s)
		{
			lock (gate)
			{
				State st;
				if (!states.TryGetValue(s.id, out st)) { st = new State(); states[s.id] = st; }
				return st;
			}
		}

		// Garante a lista do console: lê do disco ou começa a baixar em segundo plano. Nunca trava a tela.
		static State Ensure(Sys s)
		{
			State st = StateOf(s);
			lock (gate)
			{
				if (st.state == "loading" || st.state == "ready") return st;
				if (st.state == "error" && st.at.Length > 0 && (DateTime.UtcNow - DateTime.Parse(st.at).ToUniversalTime()).TotalMinutes < 2) return st;
				st.state = "loading"; st.error = "";
			}
			string file = CacheFile(s);
			if (File.Exists(file))
			{
				try
				{
					List<Entry> cached = FromJson(File.ReadAllText(file, Encoding.UTF8));
					if (cached.Count > 0)
					{
						lock (gate) { st.games = cached; st.state = "ready"; st.at = File.GetLastWriteTimeUtc(file).ToString("o"); }
						if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).TotalDays > 30) StartDownload(s, st, true);
						return st;
					}
				}
				catch (Exception ex) { Store.Warn("Catálogo de emulação " + s.id + ": cache ilegível (" + ex.Message + ")"); }
			}
			StartDownload(s, st, false);
			return st;
		}

		static void StartDownload(Sys s, State st, bool background)
		{
			Thread t = new Thread(() =>
			{
				downloads.Wait();
				try
				{
					List<Entry> games;
					if (s.wiki != null) games = WikiGames(s);
					else
					{
						string url = "https://raw.githubusercontent.com/libretro/libretro-database/master/rdb/" + Uri.EscapeDataString(s.rdb) + ".rdb";
						byte[] data = Util.Http(url, 120000, 64 * 1024 * 1024, null);
						games = Group(ReadRdb(data), s.japanOnly);
					}
					if (games.Count == 0) throw new InvalidDataException("lista vazia");
					Directory.CreateDirectory(CacheDir);
					Util.AtomicWrite(CacheFile(s), ToJson(games));
					lock (gate) { st.games = games; st.state = "ready"; st.at = DateTime.UtcNow.ToString("o"); }
				}
				catch (Exception ex)
				{
					Store.Warn("Catálogo de emulação " + s.id + ": " + ex.Message);
					lock (gate)
					{
						if (!background || st.games == null)
						{
							st.state = "error";
							st.error = Util.NetFailed ? "Sem conexão com o GitHub. Tenta de novo sozinho." : "Não foi possível ler a lista deste console.";
							st.at = DateTime.UtcNow.ToString("o");
						}
					}
				}
				finally { downloads.Release(); }
			});
			t.IsBackground = true;
			t.Start();
		}

		// ===== Leitura do .rdb (cabeçalho "RARCHDB\0" + registros em MessagePack, terminando com nil) =====
		static List<Dictionary<string, object>> ReadRdb(byte[] b)
		{
			if (b.Length < 16 || Encoding.ASCII.GetString(b, 0, 7) != "RARCHDB") throw new InvalidDataException("arquivo inesperado");
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			int p = 16;
			while (p < b.Length)
			{
				if (b[p] == 0xc0) break;
				object o = Mp(b, ref p);
				Dictionary<string, object> d = o as Dictionary<string, object>;
				if (d != null) list.Add(d);
			}
			return list;
		}

		static int U16(byte[] b, int p) { return (b[p] << 8) | b[p + 1]; }
		static long U32(byte[] b, int p) { return ((long)b[p] << 24) | ((long)b[p + 1] << 16) | ((long)b[p + 2] << 8) | b[p + 3]; }

		static object Mp(byte[] b, ref int p)
		{
			byte c = b[p++];
			if (c <= 0x7f) return (long)c;
			if (c >= 0xe0) return (long)(sbyte)c;
			if ((c & 0xe0) == 0xa0) return Str(b, ref p, c & 0x1f);
			if ((c & 0xf0) == 0x80) return Map(b, ref p, c & 0x0f);
			if ((c & 0xf0) == 0x90) return Arr(b, ref p, c & 0x0f);
			int n;
			switch (c)
			{
				case 0xc0: return null;
				case 0xc2: return false;
				case 0xc3: return true;
				case 0xc4: n = b[p]; p += 1 + n; return null;            // bin8 (crc, md5, sha1): não precisamos
				case 0xc5: n = U16(b, p); p += 2 + n; return null;
				case 0xc6: n = (int)U32(b, p); p += 4 + n; return null;
				case 0xca: p += 4; return 0L;
				case 0xcb: p += 8; return 0L;
				case 0xcc: return (long)b[p++];
				case 0xcd: { long v = U16(b, p); p += 2; return v; }
				case 0xce: { long v = U32(b, p); p += 4; return v; }
				case 0xcf: { long v = (U32(b, p) << 32) | U32(b, p + 4); p += 8; return v; }
				case 0xd0: return (long)(sbyte)b[p++];
				case 0xd1: { long v = (short)U16(b, p); p += 2; return v; }
				case 0xd2: { long v = (int)U32(b, p); p += 4; return v; }
				case 0xd3: { long v = (U32(b, p) << 32) | U32(b, p + 4); p += 8; return v; }
				case 0xd9: n = b[p++]; return Str(b, ref p, n);
				case 0xda: n = U16(b, p); p += 2; return Str(b, ref p, n);
				case 0xdb: n = (int)U32(b, p); p += 4; return Str(b, ref p, n);
				case 0xdc: n = U16(b, p); p += 2; return Arr(b, ref p, n);
				case 0xdd: n = (int)U32(b, p); p += 4; return Arr(b, ref p, n);
				case 0xde: n = U16(b, p); p += 2; return Map(b, ref p, n);
				case 0xdf: n = (int)U32(b, p); p += 4; return Map(b, ref p, n);
				case 0xd4: p += 2; return null;
				case 0xd5: p += 3; return null;
				case 0xd6: p += 5; return null;
				case 0xd7: p += 9; return null;
				case 0xd8: p += 17; return null;
				case 0xc7: n = b[p]; p += 2 + n; return null;
				case 0xc8: n = U16(b, p); p += 3 + n; return null;
				case 0xc9: n = (int)U32(b, p); p += 5 + n; return null;
			}
			throw new InvalidDataException("byte desconhecido " + c);
		}

		static string Str(byte[] b, ref int p, int n) { string s = Encoding.UTF8.GetString(b, p, n); p += n; return s; }
		static List<object> Arr(byte[] b, ref int p, int n) { List<object> l = new List<object>(n); for (int i = 0; i < n; i++) l.Add(Mp(b, ref p)); return l; }
		static Dictionary<string, object> Map(byte[] b, ref int p, int n)
		{
			Dictionary<string, object> d = new Dictionary<string, object>(n);
			for (int i = 0; i < n; i++)
			{
				object k = Mp(b, ref p), v = Mp(b, ref p);
				string ks = k as string;
				if (ks != null) d[ks] = v;
			}
			return d;
		}

		// ===== Um card por jogo: junta as versões (regiões, revisões) e calcula a ordem =====
		static readonly Regex junk = new Regex(@"\((Beta|Proto|Prototype|Demo|Sample|Kiosk|Program|Test|Debug|Promo|Preview|Trial)[^)]*\)|\[BIOS\]|\bBIOS\b|\(Pirate\)|\bFirm(ware)? Update\b|\bTest (Rom|Cart|Program)\b",RegexOptions.IgnoreCase);
		static readonly Regex paren = new Regex(@"\s*[\(\[][^\)\]]*[\)\]]");
		static readonly string[] regionNames = { "World", "USA", "Europe", "Japan", "Brazil", "Korea", "China", "Asia", "Australia", "Germany", "France", "Spain", "Italy", "Netherlands", "Sweden", "UK", "Canada", "Russia", "Taiwan", "Hong Kong", "Scandinavia" };

		static string Sv(Dictionary<string, object> d, string k)
		{
			object v;
			if (d == null || !d.TryGetValue(k, out v) || v == null) return "";
			return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture).Trim();
		}

		public static string NiceTitle(string baseName)
		{
			string t = baseName.Trim();
			// "Legend of Zelda, The - A Link to the Past" → "The Legend of Zelda - A Link to the Past"
			Match m = Regex.Match(t, @"^(.+?), (The|A|An|Die|Der|Das|Le|La|Les|El|Los|Il)(\s+-\s+.*|:.*)?$");
			if (m.Success) t = m.Groups[2].Value + " " + m.Groups[1].Value + m.Groups[3].Value;
			return t;
		}

		static List<string> RegionsOf(string name, string field)
		{
			List<string> r = new List<string>();
			string src = field;
			foreach (Match m in Regex.Matches(name, @"\(([^)]*)\)")) src += "," + m.Groups[1].Value;
			foreach (string part in src.Split(','))
			{
				string x = part.Trim();
				// arcade escreve "World 910522", "US, Japan"…: vale a 1ª palavra
				if (x.StartsWith("US ", StringComparison.Ordinal) || x == "US") x = "USA" + x.Substring(2);
				foreach (string rn in regionNames)
					if ((x.Equals(rn, StringComparison.OrdinalIgnoreCase) || x.StartsWith(rn + " ", StringComparison.OrdinalIgnoreCase)) && !r.Contains(rn)) r.Add(rn);
			}
			return r;
		}

		// Nome sem região/versão: tira "(USA)", "[!]", e sobras soltas como "Rev PRG0" ou "v1.2 r3537".
		static readonly Regex tailVer = new Regex(@"\s+(Rev\s+[A-Z0-9]{1,5}|Rev[0-9]{1,3}|v\d+(\.\d+)+[a-z]?(\s+r\d+)?)$");   // sem ignorar maiúsculas: "Montezuma's Revenge" fica como está
		public static string BaseName(string name)
		{
			string b = paren.Replace(name ?? "", "").Trim();
			string prev;
			do { prev = b; b = tailVer.Replace(b, "").Trim(); } while (b != prev && b.Length > 0);
			return b.Length > 0 ? b : paren.Replace(name ?? "", "").Trim();
		}

		static int RegionPref(List<string> r)
		{
			if (r.Contains("USA") || r.Contains("World")) return 5;
			if (r.Contains("Europe")) return 4;
			if (r.Contains("Brazil")) return 3;
			if (r.Contains("Japan")) return 2;
			return 1;
		}

		static string Slug(string s)
		{
			StringBuilder sb = new StringBuilder();
			foreach (char c in s.ToLowerInvariant())
			{
				if (char.IsLetterOrDigit(c)) sb.Append(c);
				else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
				if (sb.Length >= 70) break;
			}
			return sb.ToString().Trim('-');
		}

		static List<Entry> Group(List<Dictionary<string, object>> rows, bool japanOnly)
		{
			Dictionary<string, List<Dictionary<string, object>>> groups = new Dictionary<string, List<Dictionary<string, object>>>();
			List<string> order = new List<string>();
			foreach (Dictionary<string, object> r in rows)
			{
				string name = Sv(r, "name");
				if (name.Length == 0 || junk.IsMatch(name)) continue;
				string baseName = BaseName(name);
				if (baseName.Length == 0) continue;
				// "Act Raiser" e "ActRaiser", "Pac-Man" e "Pac Man": mesmo jogo
				string key = Regex.Replace(Norm(NiceTitle(baseName)), @"[^a-z0-9]+", "");
				if (key.Length == 0) key = baseName.ToLowerInvariant();
				List<Dictionary<string, object>> g;
				if (!groups.TryGetValue(key, out g)) { g = new List<Dictionary<string, object>>(); groups[key] = g; order.Add(key); }
				g.Add(r);
			}
			List<Entry> list = new List<Entry>();
			HashSet<string> ids = new HashSet<string>();
			foreach (string key in order)
			{
				List<Dictionary<string, object>> g = groups[key];
				List<string> regions = new List<string>();
				HashSet<string> names = new HashSet<string>();
				Dictionary<string, object> best = null;
				int bestPref = -1;
				foreach (Dictionary<string, object> r in g)
				{
					string name = Sv(r, "name");
					names.Add(name);
					List<string> rr = RegionsOf(name, Sv(r, "region"));
					foreach (string x in rr) if (!regions.Contains(x)) regions.Add(x);
					int pref = RegionPref(rr) * 10 - (Regex.IsMatch(name, @"\((Rev|v\d)", RegexOptions.IgnoreCase) ? 1 : 0) - (name.Length > 120 ? 1 : 0);
					if (pref > bestPref || (pref == bestPref && name.Length < Sv(best, "name").Length)) { best = r; bestPref = pref; }
				}
				if (japanOnly && !(regions.Count == 1 && regions[0] == "Japan")) continue;
				Entry e = new Entry();
				string baseName = BaseName(Sv(best, "name"));
				e.title = NiceTitle(baseName);
				e.cover = Sv(best, "name");
				// os dados podem estar em qualquer uma das versões: usa o primeiro que tiver
				foreach (Dictionary<string, object> r in new[] { best }.Concat(g))
				{
					if (e.year == null || e.year.Length == 0) e.year = Sv(r, "releaseyear");
					if (e.dev == null || e.dev.Length == 0) e.dev = Sv(r, "developer");
					if (e.pub == null || e.pub.Length == 0) e.pub = Sv(r, "publisher");
					if (e.genre == null || e.genre.Length == 0) e.genre = Sv(r, "genre");
					if (e.users == null || e.users.Length == 0) e.users = Sv(r, "users");
					if (e.franchise == null || e.franchise.Length == 0) e.franchise = Sv(r, "franchise");
					if (e.esrb == null || e.esrb.Length == 0) e.esrb = Sv(r, "esrb_rating");
				}
				if (e.year == "0") e.year = "";
				if (e.users == "0") e.users = "";
				e.regions = string.Join(", ", regions.ToArray());
				e.versions = names.Count;
				e.alt = names.OrderBy(x => x).Take(12).ToList();
				// Ordem "mais conhecidos primeiro": jogo lançado em várias regiões e com várias revisões costuma ser popular;
				// jogos com ficha completa (ano, empresa, gênero) sobem um pouco.
				e.score = regions.Count * 3 + Math.Min(names.Count, 15) + (e.year.Length > 0 ? 1 : 0) + (e.dev.Length > 0 ? 1 : 0) + (e.genre.Length > 0 ? 1 : 0) + (e.pub.Length > 0 ? 1 : 0);
				// nome só em chinês/japonês/coreano (comum na lista de DOS): fica depois dos nomes que o jogador consegue ler
				if (Regex.IsMatch(e.title, @"[぀-ヿ㐀-鿿가-힯]")) e.score -= 20;
				string id = Slug(baseName);
				if (id.Length == 0) id = "j";
				string uid = id; int n = 2;
				while (!ids.Add(uid)) uid = id + "-" + n++;
				e.id = uid;
				list.Add(e);
			}
			return list.OrderByDescending(x => x.score).ThenBy(x => x.title, StringComparer.OrdinalIgnoreCase).ToList();
		}

		// ===== Listas da Wikipédia (PS4, PS5, Xbox One, Series): tabela "softwarelist" =====
		// Colunas: Título · Gênero · Desenvolvedora · Editora · datas de lançamento (JP / NA / PAL…). Células mescladas (rowspan) valem para as linhas de baixo.
		static readonly Regex rxRow = new Regex(@"<tr\b[^>]*>(.*?)</tr>", RegexOptions.Singleline);
		static readonly Regex rxCell = new Regex(@"<(td|th)\b([^>]*)>(.*?)</\1>", RegexOptions.Singleline);
		static readonly Regex rxJunk = new Regex(@"<style\b.*?</style>|<sup\b.*?</sup>|<link\b[^>]*>", RegexOptions.Singleline | RegexOptions.IgnoreCase);

		// Editoras grandes: sem número de vendas na lista, é o melhor sinal de "jogo conhecido" nos consoles recentes
		static readonly Regex bigPub = new Regex(@"Sony Interactive|Sony Computer|PlayStation Studios|Microsoft|Xbox Game Studios|Nintendo|Electronic Arts|\bEA\b|Activision|Ubisoft|Square Enix|Bandai Namco|Capcom|Sega|Konami|Warner Bros|Bethesda|2K|Rockstar|Take-Two|CD Projekt|Epic Games|Blizzard|Koei Tecmo|Devolver|Focus|Deep Silver|THQ Nordic|Plaion|Embracer|Annapurna|Remedy|FromSoftware|Insomniac|Naughty Dog|Guerrilla|Santa Monica|Bungie|Riot|Valve", RegexOptions.IgnoreCase);

		static string CellText(string html)
		{
			string t = Regex.Replace(html, @"<li\b[^>]*>", ", ");
			t = Regex.Replace(t, @"<br\s*/?>", ", ");
			t = Regex.Replace(t, @"<[^>]+>", "");
			t = System.Net.WebUtility.HtmlDecode(t);
			t = Regex.Replace(t, @"\s+", " ").Trim().Trim(',').Trim();
			t = Regex.Replace(t, @"(,\s*)+", ", ");
			return t.Trim(',', ' ');
		}

		static int Attr(string attrs, string name)
		{
			Match m = Regex.Match(attrs, name + @"\s*=\s*""?(\d+)");
			int n;
			return m.Success && int.TryParse(m.Groups[1].Value, out n) ? Math.Max(1, Math.Min(n, 400)) : 1;
		}

		static List<Entry> WikiGames(Sys s)
		{
			Dictionary<string, string> h = new Dictionary<string, string>();
			h.Add("User-Agent", "ArcadeHub/" + HubInfo.Version + " (catalogo de jogos; leitura das paginas /wiki/)");
			List<Entry> list = new List<Entry>();
			HashSet<string> seen = new HashSet<string>();
			foreach (string page in s.wiki)
			{
				string html = Util.HttpText("https://en.wikipedia.org/wiki/" + Uri.EscapeDataString(page).Replace("%28", "(").Replace("%29", ")"), 120000, h);
				int start = html.IndexOf("id=\"softwarelist\"", StringComparison.Ordinal);
				if (start < 0) continue;
				int end = html.IndexOf("</table>", start, StringComparison.Ordinal);
				string table = rxJunk.Replace(html.Substring(start, (end > start ? end : html.Length) - start), "");
				Dictionary<int, KeyValuePair<string, int>> carry = new Dictionary<int, KeyValuePair<string, int>>();
				foreach (Match row in rxRow.Matches(table))
				{
					List<string> cells = new List<string>();
					bool hasArticle = false;   // jogo com artigo próprio na Wikipédia = jogo conhecido
					int col = 0;
					MatchCollection mc = rxCell.Matches(row.Groups[1].Value);
					bool header = mc.Count > 0;
					foreach (Match c in mc) if (c.Groups[1].Value == "td" || c.Groups[2].Value.Contains("scope=\"row\"")) { header = false; break; }
					if (header) continue;
					int ci = 0;
					while (ci < mc.Count || carry.ContainsKey(col))
					{
						KeyValuePair<string, int> cr;
						if (carry.TryGetValue(col, out cr))
						{
							cells.Add(cr.Key);
							if (cr.Value <= 1) carry.Remove(col); else carry[col] = new KeyValuePair<string, int>(cr.Key, cr.Value - 1);
							col++;
							continue;
						}
						Match c = mc[ci++];
						string txt = CellText(c.Groups[3].Value);
						if (col == 0) hasArticle = c.Groups[3].Value.Contains("href=") && !c.Groups[3].Value.Contains("class=\"new\"") && !c.Groups[3].Value.Contains("redlink");
						int rs = Attr(c.Groups[2].Value, "rowspan"), cs = Attr(c.Groups[2].Value, "colspan");
						for (int k = 0; k < cs; k++)
						{
							cells.Add(txt);
							if (rs > 1) carry[col] = new KeyValuePair<string, int>(txt, rs - 1);
							col++;
						}
					}
					if (cells.Count < 5) continue;
					string title = Regex.Replace(cells[0], @"\s*\((?:PS4|PS5|Xbox One|Xbox Series X\|S)[^)]*\)$", "").Trim();
					if (title.Length < 2) continue;
					string key = Regex.Replace(Norm(title), "[^a-z0-9]+", "");
					if (key.Length == 0 || !seen.Add(key)) continue;
					Entry e = new Entry();
					e.title = title; e.cover = title;
					e.genre = cells[1]; e.dev = cells[2]; e.pub = cells[3];
					int year = 0; List<string> regions = new List<string>();
					string[] rn = { "Japan", "USA", "Europe" };
					for (int k = 4; k < cells.Count && k < 7; k++)
					{
						Match y = Regex.Match(cells[k], @"\b(19[89]\d|20[0-4]\d)\b");
						if (!y.Success) continue;
						int v = int.Parse(y.Groups[1].Value);
						if (year == 0 || v < year) year = v;
						regions.Add(rn[k - 4]);
					}
					e.year = year > 0 ? year.ToString() : "";
					e.users = ""; e.franchise = ""; e.esrb = "";
					e.regions = string.Join(", ", regions.ToArray());
					e.versions = 1;
					// sem dado de popularidade: lançado nas 3 regiões, com editora conhecida e mais recente sobe
					e.score = (hasArticle ? 10 : 0) + (bigPub.IsMatch(e.pub) ? 8 : 0) + regions.Count * 3 + (e.pub.Length > 0 ? 1 : 0) + (e.dev.Length > 0 ? 1 : 0) + (e.dev != e.pub && e.pub.Length > 0 ? 1 : 0);
					string id = Slug(title);
					if (id.Length == 0) id = "j";
					e.id = id;
					list.Add(e);
				}
			}
			HashSet<string> ids = new HashSet<string>();
			foreach (Entry e in list) { string b = e.id; int n = 2; while (!ids.Add(e.id)) e.id = b + "-" + n++; }
			return list.OrderByDescending(x => x.score).ThenBy(x => x.title, StringComparer.OrdinalIgnoreCase).ToList();
		}

		// ===== Cache em disco =====
		static Dictionary<string, object> Pack(Entry e, bool full)
		{
			Dictionary<string, object> d = new Dictionary<string, object>();
			d["id"] = e.id; d["t"] = e.title; d["c"] = e.cover;
			if (e.year.Length > 0) d["y"] = e.year;
			if (e.dev.Length > 0) d["d"] = e.dev;
			if (e.pub.Length > 0) d["p"] = e.pub;
			if (e.genre.Length > 0) d["g"] = e.genre;
			if (e.users.Length > 0) d["u"] = e.users;
			if (e.regions.Length > 0) d["r"] = e.regions;
			if (e.versions > 1) d["v"] = e.versions;
			d["s"] = e.score;
			if (full)
			{
				if (e.franchise.Length > 0) d["f"] = e.franchise;
				if (e.esrb.Length > 0) d["e"] = e.esrb;
				d["alt"] = e.alt;
			}
			return d;
		}

		static string ToJson(List<Entry> games)
		{
			Dictionary<string, object> root = new Dictionary<string, object>();
			root["v"] = 5;
			root["games"] = games.Select(e => (object)Pack(e, true)).ToList();
			return Store.Json().Serialize(root);
		}

		static List<Entry> FromJson(string json)
		{
			List<Entry> l = new List<Entry>();
			Dictionary<string, object> root = Util.Dict(Util.ParseJson(json));
			if (Util.S(root, "v") != "5") return l; // formato antigo: baixa de novo
			foreach (object o in Util.List(root.ContainsKey("games") ? root["games"] : null))
			{
				Dictionary<string, object> d = Util.Dict(o);
				Entry e = new Entry();
				e.id = Util.S(d, "id"); e.title = Util.S(d, "t"); e.cover = Util.S(d, "c");
				e.year = Util.S(d, "y"); e.dev = Util.S(d, "d"); e.pub = Util.S(d, "p"); e.genre = Util.S(d, "g");
				e.users = Util.S(d, "u"); e.regions = Util.S(d, "r"); e.franchise = Util.S(d, "f"); e.esrb = Util.S(d, "e");
				int v; int.TryParse(Util.S(d, "v"), out v); e.versions = Math.Max(1, v);
				int s; int.TryParse(Util.S(d, "s"), out s); e.score = s;
				foreach (object a in Util.List(d.ContainsKey("alt") ? d["alt"] : null)) e.alt.Add(Convert.ToString(a));
				if (e.id.Length > 0) l.Add(e);
			}
			return l;
		}

		// ===== Rotas =====
		public static object SystemsInfo()
		{
			List<object> l = new List<object>();
			foreach (Sys s in Systems)
			{
				State st = StateOf(s);
				Dictionary<string, object> d = new Dictionary<string, object>();
				d["id"] = s.id; d["name"] = s.name; d["hub"] = s.hub; d["src"] = s.wiki != null ? "wiki" : "libretro";
				string state; int count = -1;
				lock (gate) { state = st.state; if (st.games != null) count = st.games.Count; }
				if (state == "idle" && File.Exists(CacheFile(s))) state = "cached";
				d["state"] = state;
				if (count >= 0) d["count"] = count;
				l.Add(d);
			}
			return l;
		}

		// Ordens: top (mais conhecidos), az, old (mais antigos), new (mais novos). Sem ano vai para o fim.
		static IEnumerable<Entry> Sorted(List<Entry> games, string sort)
		{
			Func<Entry, int> yr = e => { int y; return int.TryParse(e.year, out y) ? y : 0; };
			switch (sort)
			{
				case "az": return games.OrderBy(e => e.title, StringComparer.OrdinalIgnoreCase);
				case "old": return games.OrderBy(e => yr(e) == 0 ? 9999 : yr(e)).ThenByDescending(e => e.score);
				case "new": return games.OrderByDescending(e => yr(e)).ThenByDescending(e => e.score);
				default: return games;
			}
		}

		public static Dictionary<string, object> List(string id, int offset, int limit)
		{
			return List(id, offset, limit, "top");
		}

		public static Dictionary<string, object> List(string id, int offset, int limit, string sort)
		{
			Sys s = Get(id);
			if (s == null) throw new ApiException("Console desconhecido.", 404);
			State st = Ensure(s);
			Dictionary<string, object> r = new Dictionary<string, object>();
			lock (gate)
			{
				r["state"] = st.state;
				if (st.state == "error") r["error"] = st.error;
				if (st.games == null) return r;
				r["state"] = "ready";
				r["total"] = st.games.Count;
				r["games"] = Sorted(st.games, sort).Skip(Math.Max(0, offset)).Take(limit <= 0 ? int.MaxValue : limit).Select(e => (object)Pack(e, false)).ToList();
			}
			return r;
		}

		public static Dictionary<string, object> Game(string sysId, string id)
		{
			Sys s = Get(sysId);
			if (s == null) throw new ApiException("Console desconhecido.", 404);
			State st = Ensure(s);
			lock (gate)
			{
				if (st.games != null)
					foreach (Entry e in st.games) if (e.id == id) return Pack(e, true);
			}
			throw new ApiException("Jogo não encontrado no catálogo.", 404);
		}

		// Busca nos consoles que já estão no PC (não baixa nada por causa de uma busca).
		public static List<object> Search(string q, int max)
		{
			List<object> hits = new List<object>();
			string nq = Norm(q);
			if (nq.Length < 2) return hits;
			foreach (Sys s in Systems)
			{
				string file = CacheFile(s);
				State st = StateOf(s);
				bool have;
				lock (gate) { have = st.games != null; }
				if (!have && File.Exists(file)) Ensure(s);
				lock (gate)
				{
					if (st.games == null) continue;
					foreach (Entry e in st.games)
					{
						if (!Norm(e.title).Contains(nq)) continue;
						Dictionary<string, object> d = Pack(e, false);
						d["sys"] = s.id;
						hits.Add(d);
						if (hits.Count >= max * 4) break;
					}
				}
			}
			// os mais conhecidos primeiro (lançados em várias regiões); o nome começar com a busca só desempata
			return hits.Cast<Dictionary<string, object>>()
				.OrderByDescending(d => Convert.ToInt32(d["s"]))
				.ThenByDescending(d => Norm(Convert.ToString(d["t"])).StartsWith(nq) ? 1 : 0)
				.Take(max).Cast<object>().ToList();
		}

		static string Norm(string s)
		{
			string d = (s ?? "").Normalize(NormalizationForm.FormD);
			StringBuilder sb = new StringBuilder();
			foreach (char c in d) if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
			return sb.ToString();
		}

		// ===== Imagens (libretro-thumbnails), guardadas em disco =====
		static readonly Dictionary<string, string> folders = new Dictionary<string, string> { { "box", "Named_Boxarts" }, { "snap", "Named_Snaps" }, { "title", "Named_Titles" }, { "logo", "Named_Logos" } };

		public static byte[] Image(string sysId, string name, string kind, out bool missing)
		{
			missing = false;
			Sys s = Get(sysId);
			string folder;
			if (s == null || string.IsNullOrEmpty(name) || name.Length > 300 || !folders.TryGetValue(kind ?? "", out folder)) { missing = true; return null; }
			string dir = Path.Combine(Store.Dir, "covers", "_emu", s.thumbs.Length > 0 ? s.thumbs.Replace(" ", "_") : "wiki_" + s.id);
			Directory.CreateDirectory(dir);
			string file = Path.Combine(dir, Util.SafeFileName(name, 120) + "." + kind + ".png");
			string miss = file + ".miss";
			if (File.Exists(file)) return CoverService.ReadCompact(file, kind == "snap" || kind == "title" ? 1280 : 700, 400000);
			if (File.Exists(miss) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(miss)).TotalDays < 7) { missing = true; return null; }
			string url = "https://raw.githubusercontent.com/libretro-thumbnails/" + Uri.EscapeDataString(s.thumbs.Replace(' ', '_')) + "/master/" + folder + "/" + Uri.EscapeDataString(RomRules.CoverName(name)) + ".png";
			Util.NetFailed = false;
			byte[] data = s.thumbs.Length > 0 ? CoverService.FetchLibretro(url) : null;   // consoles da Wikipédia: o libretro não tem imagens
			// consoles recentes (Switch, Vita, Wii U, 360) quase não têm imagens no libretro: tenta o SteamGridDB, se o jogador tiver a chave
			if (data == null && kind != "title" && CoverService.SgdbConfigured())
			{
				string t = NiceTitle(BaseName(name));
				try { data = kind == "box" ? CoverService.SteamGridDbGrid(t) : CoverService.SteamGridDbArt(t, kind == "logo" ? "logo" : "hero"); }
				catch (Exception ex) { Store.Warn("Emulação (SteamGridDB): " + ex.Message); }
			}
			if (data != null)
			{
				File.WriteAllBytes(file, data);
				return CoverService.Compact(file, data, kind == "snap" || kind == "title" ? 1280 : 700);
			}
			if (!Util.NetFailed) { try { File.WriteAllText(miss, ""); } catch { } }
			missing = true;
			return null;
		}
	}
}
