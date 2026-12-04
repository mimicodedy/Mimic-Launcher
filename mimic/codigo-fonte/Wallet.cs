// mimic — Pontos e Loja de temas, com trava contra edição.
//
// Como a trava funciona:
//  • Os pontos NÃO ficam na tela (JavaScript): só este código ganha e gasta. A tela apenas lê o saldo e pede compras.
//  • Cada ganho/gasto é uma linha de um livro-caixa (wallet.json). Cada linha leva o HMAC-SHA256 da linha + o da anterior
//    (corrente): mudar um número, apagar, reordenar ou inserir uma linha quebra a corrente.
//  • A chave do HMAC é aleatória e fica protegida pelo Windows (DPAPI, conta atual): não serve em outro PC nem em outra conta.
//  • Os preços dos temas e as regras de pontos estão aqui no código compilado, não em arquivo editável.
//  • Se a corrente quebrar, vale só a parte íntegra do começo; o resto é descartado e a tela avisa.
// É uma trava local: dificulta muito a trapaça casual, mas um programa rodando na mesma conta sempre pode, em tese, usar a chave.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ArcadeHub
{
	public static class Wallet
	{
		// ---------------------------------------------------------------- regras (no código, não editáveis)
		public const int PointsPerHour = 10;           // 1 ficha a cada 6 minutos de jogo

		// Versão de desenvolvedor: saldo "infinito" para testar a Loja. Ligada SÓ na compilação (Compilar.ps1 define DEV);
		// o pacote dos jogadores (Empacotar.ps1 / Compilar.ps1 -Release) é compilado sem DEV, e não há arquivo nem opção que ligue isso.
#if DEV
		public const bool Dev = true;
#else
		public const bool Dev = false;
#endif
		public const long DevBalance = 999999999999999L;
		public const int FirstPlayBonus = 25;          // primeira vez que joga um jogo
		private const double MinSessionSeconds = 60;   // sessões muito curtas não contam
		private const double MaxSessionSeconds = 6 * 3600;   // uma sessão conta no máximo 6 h (evita jogo esquecido aberto)

		public sealed class Theme
		{
			public string Id, Name, Description, Console;
			public int Price;
		}

		public static readonly Theme[] Themes = new Theme[]
		{
			new Theme { Id = "mimic", Name = "mimic", Console = "", Price = 0, Description = "O visual padrão do mimic. Já vem com você." },
			new Theme { Id = "ps1", Name = "Estante 32 Bits", Console = "ps1", Price = 300, Description = "Inspirado no menu do primeiro PlayStation: memory cards, CD e a estante de jogos." },
			new Theme { Id = "ps2", Name = "Torre Azul", Console = "ps2", Price = 600, Description = "As torres azuis e o brilho do menu do PlayStation 2." },
			new Theme { Id = "ps3", Name = "Nostalgia OS", Console = "ps3", Price = 1000, Description = "A barra horizontal e as ondas do PlayStation 3." }
		};

		private static readonly object gate = new object();
		private static string FilePath { get { return Path.Combine(Store.Dir, "wallet.json"); } }
		private static string KeyPath { get { return Path.Combine(Store.Dir, "wallet.key"); } }
		private static byte[] key;
		private static List<Dictionary<string, object>> entries;
		private static bool tampered;

		// ---------------------------------------------------------------- chave e assinatura
		private static byte[] Key()
		{
			if (key != null) return key;
			try
			{
				if (File.Exists(KeyPath)) key = ProtectedData.Unprotect(File.ReadAllBytes(KeyPath), Entropy, DataProtectionScope.CurrentUser);
			}
			catch (Exception ex) { Store.Warn("Carteira: chave ilegível (" + ex.Message + "); começando uma nova."); key = null; }
			if (key == null)
			{
				key = new byte[32];
				using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
				Directory.CreateDirectory(Store.Dir);
				File.WriteAllBytes(KeyPath, ProtectedData.Protect(key, Entropy, DataProtectionScope.CurrentUser));
				// chave nova = livro novo: um livro antigo assinado com outra chave não vale mais
				if (File.Exists(FilePath)) { try { File.Move(FilePath, FilePath + ".invalido-" + DateTime.Now.ToString("yyyyMMddHHmmss")); } catch { } }
			}
			return key;
		}

		private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("mimic-carteira-v1");

		private static string Canon(Dictionary<string, object> e)
		{
			return string.Join("|", new string[] { Util.S(e, "n"), Util.S(e, "at"), Util.S(e, "kind"), Util.S(e, "amount"), Util.S(e, "game"), Util.S(e, "ref"), Util.S(e, "prev") });
		}

		private static string Mac(Dictionary<string, object> e)
		{
			using (HMACSHA256 h = new HMACSHA256(Key()))
				return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(Canon(e)))).Replace("-", "").ToLowerInvariant();
		}

		// ---------------------------------------------------------------- livro-caixa
		private static List<Dictionary<string, object>> Entries()
		{
			if (entries != null) return entries;
			Key();
			List<Dictionary<string, object>> valid = new List<Dictionary<string, object>>();
			bool fresh = !File.Exists(FilePath);
			if (!fresh)
			{
				try
				{
					List<object> raw = Util.List(Util.ReadJsonObject(FilePath).ContainsKey("entries") ? Util.ReadJsonObject(FilePath)["entries"] : null);
					string prev = "";
					foreach (object o in raw)
					{
						Dictionary<string, object> e = Util.Dict(o);
						if (Util.S(e, "n") != valid.Count.ToString(CultureInfo.InvariantCulture) || Util.S(e, "prev") != prev || Util.S(e, "mac") != Mac(e)) { tampered = true; break; }
						valid.Add(e);
						prev = Util.S(e, "mac");
					}
					if (tampered) Store.Warn("Carteira: o livro de pontos foi alterado fora do mimic. Valem só as " + valid.Count + " primeiras linhas íntegras.");
				}
				catch (Exception ex) { Store.Log(ex); tampered = true; }
			}
			entries = valid;
			if (tampered) Save();
			if (fresh) GrantInitial();
			return entries;
		}

		private static void Save()
		{
			Directory.CreateDirectory(Store.Dir);
			Util.AtomicWrite(FilePath, Store.Json().Serialize(new Dictionary<string, object> { { "versao", 1 }, { "entries", entries } }));
		}

		private static void Append(string kind, long amount, string game, string reference)
		{
			List<Dictionary<string, object>> list = Entries();
			Dictionary<string, object> e = new Dictionary<string, object>();
			e["n"] = list.Count.ToString(CultureInfo.InvariantCulture);
			e["at"] = DateTime.UtcNow.ToString("o");
			e["kind"] = kind;
			e["amount"] = amount.ToString(CultureInfo.InvariantCulture);
			e["game"] = game ?? "";
			e["ref"] = reference ?? "";
			e["prev"] = list.Count == 0 ? "" : Util.S(list[list.Count - 1], "mac");
			e["mac"] = Mac(e);
			list.Add(e);
			Save();
		}

		private static long Amount(Dictionary<string, object> e)
		{
			long v; long.TryParse(Util.S(e, "amount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out v); return v;
		}

		private static int PointsFor(double seconds)
		{
			if (seconds < MinSessionSeconds) return 0;
			return (int)Math.Floor(Math.Min(seconds, MaxSessionSeconds) / 3600.0 * PointsPerHour);
		}

		// Marca (no registro do Windows, protegida por DPAPI) de que o crédito inicial já foi dado neste PC/conta:
		// apagar wallet.json + wallet.key não dá o crédito de novo.
		private const string RegKey = "Software\\mimic";
		// um nome por pasta de dados: cópias portáteis (testes) não gastam o crédito da instalação principal
		private static string MarkName { get { using (SHA256 s = SHA256.Create()) return "carteira-" + BitConverter.ToString(s.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(Store.Dir).ToLowerInvariant()))).Replace("-", "").Substring(0, 16); } }
		private static bool InitialAlreadyGiven()
		{
			try
			{
				using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegKey))
				{
					byte[] v = k == null ? null : k.GetValue(MarkName) as byte[];
					return v != null && Encoding.UTF8.GetString(ProtectedData.Unprotect(v, Entropy, DataProtectionScope.CurrentUser)) == "inicio-dado";
				}
			}
			catch { return false; }
		}
		private static void MarkInitialGiven()
		{
			try
			{
				using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RegKey))
					k.SetValue(MarkName, ProtectedData.Protect(Encoding.UTF8.GetBytes("inicio-dado"), Entropy, DataProtectionScope.CurrentUser), Microsoft.Win32.RegistryValueKind.Binary);
			}
			catch (Exception ex) { Store.Log(ex); }
		}

		// Quem já jogava antes da Loja existir ganha os pontos do tempo que já tinha (uma vez por PC/conta).
		private static void GrantInitial()
		{
			if (InitialAlreadyGiven()) { Append("inicio", 0, "", "crédito inicial já usado neste PC"); return; }
			MarkInitialGiven();
			try
			{
				int pts = 0, games = 0;
				foreach (KeyValuePair<string, object> kv in Util.Dict(Util.Dict(Playtime.Snapshot())["stats"]))
				{
					double secs; double.TryParse(Util.S(Util.Dict(kv.Value), "seconds"), NumberStyles.Float, CultureInfo.InvariantCulture, out secs);
					int sessions; int.TryParse(Util.S(Util.Dict(kv.Value), "sessions"), out sessions);
					// cada sessão antiga conta no máximo 6 h, como as novas (o limite é por sessão, não no total)
					double capped = Math.Min(secs, Math.Max(1, sessions) * MaxSessionSeconds);
					if (secs >= MinSessionSeconds) pts += (int)Math.Floor(capped / 3600.0 * PointsPerHour);
					if (secs >= MinSessionSeconds) games++;
				}
				pts += games * FirstPlayBonus;
				Append("inicio", pts, "", games + " jogo(s) já jogados");
			}
			catch (Exception ex) { Store.Log(ex); }
		}

		// ---------------------------------------------------------------- ganhar pontos (chamado ao fim de cada sessão de jogo)
		public static void OnSession(string gameId, string title, double seconds)
		{
			try
			{
				lock (gate)
				{
					List<Dictionary<string, object>> list = Entries();
					int pts = PointsFor(seconds);
					if (pts > 0) Append("jogo", pts, gameId, (title ?? "") + " · " + Math.Round(seconds / 60) + " min");
					if (seconds >= MinSessionSeconds && !list.Any(e => Util.S(e, "kind") == "primeira" && Util.S(e, "game") == gameId))
						Append("primeira", FirstPlayBonus, gameId, title ?? "");
				}
			}
			catch (Exception ex) { Store.Log(ex); }
		}

		// ---------------------------------------------------------------- loja
		private static long Balance() { return Dev ? DevBalance : Entries().Sum(e => Amount(e)); }

		private static bool Owns(string themeId)
		{
			Theme t = Themes.FirstOrDefault(x => x.Id == themeId);
			if (t == null) return false;
			return t.Price == 0 || Entries().Any(e => Util.S(e, "kind") == "compra" && Util.S(e, "ref") == themeId);
		}

		public static string ActiveTheme()
		{
			lock (gate)
			{
				string a = HubSettings.Get("temaAtivo");
				return Owns(a) ? a : "mimic";   // tema não comprado nunca fica ativo, mesmo editando settings.json
			}
		}

		public static object State()
		{
			lock (gate)
			{
				List<Dictionary<string, object>> list = Entries();
				string active = ActiveTheme();
				return new Dictionary<string, object>
				{
					{ "balance", Balance() },
					{ "earned", list.Where(e => Amount(e) > 0).Sum(e => Amount(e)) },
					{ "spent", -list.Where(e => Amount(e) < 0).Sum(e => Amount(e)) },
					{ "tampered", tampered }, { "dev", Dev }, { "currency", "Fichas" },
					{ "rules", new Dictionary<string, object> { { "perHour", PointsPerHour }, { "firstPlay", FirstPlayBonus }, { "maxSessionHours", (int)(MaxSessionSeconds / 3600) } } },
					{ "active", active },
					{ "themes", Themes.Select(t => (object)new Dictionary<string, object> { { "id", t.Id }, { "name", t.Name }, { "description", t.Description }, { "console", t.Console }, { "price", t.Price }, { "owned", Owns(t.Id) }, { "active", t.Id == active } }).ToList() },
					{ "history", list.AsEnumerable().Reverse().Take(25).Select(e => (object)new Dictionary<string, object> { { "at", Util.S(e, "at") }, { "kind", Util.S(e, "kind") }, { "amount", Amount(e) }, { "ref", Util.S(e, "ref") } }).ToList() }
				};
			}
		}

		public static object Buy(string themeId)
		{
			lock (gate)
			{
				Theme t = Themes.FirstOrDefault(x => x.Id == themeId);
				if (t == null) throw new ApiException("Tema desconhecido.", 404);
				if (Owns(themeId)) throw new ApiException("Você já tem este tema.", 400);
				long bal = Balance();
				if (bal < t.Price) throw new ApiException("Faltam " + (t.Price - bal) + " fichas para este tema. Jogue mais um pouco!", 400);
				Append("compra", Dev ? 0 : -t.Price, "", t.Id);   // na versão de desenvolvedor a compra não deixa "dívida" no livro
				Store.Info("Loja: tema " + t.Name + " comprado por " + t.Price + " fichas" + (Dev ? " (versão de desenvolvedor)" : "") + ".");
			}
			return State();
		}

		public static object Use(string themeId)
		{
			lock (gate)
			{
				if (!Owns(themeId)) throw new ApiException("Compre o tema na Loja antes de usar.", 400);
				HubSettings.Set("temaAtivo", themeId);
			}
			return State();
		}
	}
}
