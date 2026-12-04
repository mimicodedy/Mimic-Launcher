// mimic — contas locais, banco local por conta e dispositivo.
// Cada conta (Google, Microsoft ou convidado) tem a própria pasta em <dados>\accounts\<chave>: banco, fila, cache e credencial.
// Trocar de conta troca a pasta inteira — nada de uma conta vai para a nuvem de outra.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	// Banco local: tabelas em JSON com gravação atômica, versão de esquema e migrações numeradas.
	// O projeto não usa SQLite (exigiria DLL nativa extra); este formato segue o que o mimic já usa e guarda só metadados.
	public class LocalDb
	{
		public const int SchemaVersion = 2;

		public static readonly string[] Tables = new string[]
		{
			"account", "profile", "preferences", "cloud_files", "save_state", "sync_queue", "sync_history",
			"sync_conflicts", "screenshot_sync", "library_state", "devices", "notifications", "meta"
		};

		private readonly string dir;
		private readonly object gate = new object();
		private readonly Dictionary<string, Dictionary<string, object>> cache = new Dictionary<string, Dictionary<string, object>>();

		public LocalDb(string dir)
		{
			this.dir = dir;
			Directory.CreateDirectory(dir);
			Migrate();
		}

		public string Dir { get { return dir; } }

		private string FileOf(string table)
		{
			if (!Tables.Contains(table)) throw new ArgumentException("tabela desconhecida: " + table);
			return Path.Combine(dir, table + ".json");
		}

		private Dictionary<string, object> Load(string table)
		{
			Dictionary<string, object> t;
			if (cache.TryGetValue(table, out t)) return t;
			string f = FileOf(table);
			t = new Dictionary<string, object>();
			if (File.Exists(f))
			{
				try { t = Util.Dict(Store.Json().DeserializeObject(File.ReadAllText(f, Encoding.UTF8))); }
				catch (Exception ex)
				{
					// arquivo danificado: guarda uma cópia para análise e recomeça a tabela (os dados reais estão nos saves/backups)
					try { File.Copy(f, f + ".danificado-" + DateTime.Now.ToString("yyyyMMddHHmmss"), true); } catch { }
					CloudLog.Warn("Tabela " + table + " danificada: " + ex.Message);
				}
			}
			cache[table] = t;
			return t;
		}

		private void Flush(string table)
		{
			Util.AtomicWrite(FileOf(table), Store.Json().Serialize(cache[table]));
		}

		public Dictionary<string, object> Get(string table, string key)
		{
			lock (gate)
			{
				object v;
				return Load(table).TryGetValue(key, out v) ? new Dictionary<string, object>(Util.Dict(v)) : null;
			}
		}

		public void Put(string table, string key, Dictionary<string, object> row)
		{
			lock (gate)
			{
				Load(table)[key] = row;
				Flush(table);
			}
		}

		// Mescla campos (cria a linha se faltar).
		public Dictionary<string, object> Patch(string table, string key, Dictionary<string, object> fields)
		{
			lock (gate)
			{
				Dictionary<string, object> t = Load(table);
				object v;
				Dictionary<string, object> row = t.TryGetValue(key, out v) ? new Dictionary<string, object>(Util.Dict(v)) : new Dictionary<string, object>();
				foreach (KeyValuePair<string, object> kv in fields) row[kv.Key] = kv.Value;
				t[key] = row;
				Flush(table);
				return new Dictionary<string, object>(row);
			}
		}

		public bool Delete(string table, string key)
		{
			lock (gate)
			{
				if (!Load(table).Remove(key)) return false;
				Flush(table);
				return true;
			}
		}

		public List<KeyValuePair<string, Dictionary<string, object>>> All(string table)
		{
			lock (gate)
			{
				return Load(table).Select(kv => new KeyValuePair<string, Dictionary<string, object>>(kv.Key, new Dictionary<string, object>(Util.Dict(kv.Value)))).ToList();
			}
		}

		public int Count(string table)
		{
			lock (gate) return Load(table).Count;
		}

		public void Replace(string table, Dictionary<string, object> rows)
		{
			lock (gate)
			{
				cache[table] = rows;
				Flush(table);
			}
		}

		public string Meta(string key)
		{
			Dictionary<string, object> r = Get("meta", key);
			return r == null ? "" : Util.S(r, "v");
		}

		public void SetMeta(string key, string value)
		{
			Put("meta", key, J.O("v", value));
		}

		private void Migrate()
		{
			int v = 0;
			int.TryParse(Meta("schema_version"), out v);
			if (v >= SchemaVersion) return;
			if (v < 1)
			{
				// 1: tabelas iniciais (nascem vazias)
			}
			if (v < 2)
			{
				// 2: fila ganhou "dedupe" e "attempts"; linhas antigas recebem padrões
				foreach (KeyValuePair<string, Dictionary<string, object>> kv in All("sync_queue"))
				{
					Dictionary<string, object> r = kv.Value;
					if (!r.ContainsKey("attempts")) r["attempts"] = 0;
					if (!r.ContainsKey("dedupe")) r["dedupe"] = Util.S(r, "kind") + "|" + Util.S(r, "target");
					Put("sync_queue", kv.Key, r);
				}
			}
			SetMeta("schema_version", SchemaVersion.ToString());
			SetMeta("migrated_at", J.Now());
		}
	}

	// Identificador deste dispositivo (aleatório, por instalação). Não usa nome do PC nem hardware.
	public static class Device
	{
		private static string id;
		public static string FileOverride;

		public static string Id
		{
			get
			{
				if (id != null) return id;
				string f = FileOverride ?? Path.Combine(Store.Dir, "device.json");
				Dictionary<string, object> d = Util.ReadJsonObject(f);
				string v = Util.S(d, "id");
				if (!Regex.IsMatch(v, "^[0-9a-f]{32}$"))
				{
					v = Guid.NewGuid().ToString("N");
					Util.AtomicWrite(f, J.Str(J.O("id", v, "created", J.Now())));
				}
				id = v;
				return v;
			}
		}

		public static void ResetForTests(string newId) { id = newId; }

		public static string Name
		{
			get { return Environment.MachineName; }
		}
	}

	// Uma conta aberta neste PC.
	public class AccountContext
	{
		public string Key = "guest";
		public string Provider = "guest";     // guest | google | onedrive | local
		public string Dir = "";
		public LocalDb Db;
		public ICloudProvider Cloud;           // null para convidado
		public ProviderSession Session;        // null para convidado/local

		public bool IsGuest { get { return Cloud == null; } }

		public Dictionary<string, object> Prefs()
		{
			Dictionary<string, object> p = Db.Get("preferences", "cloud") ?? new Dictionary<string, object>();
			Dictionary<string, object> d = DefaultPrefs();
			foreach (KeyValuePair<string, object> kv in p) d[kv.Key] = kv.Value;
			return d;
		}

		public static Dictionary<string, object> DefaultPrefs()
		{
			return J.O(
				"autoSaves", true, "syncBeforeLaunch", true, "syncAfterExit", true,
				"autoScreenshots", false, "syncLibrary", true, "syncPlaytime", true, "syncFavorites", true,
				"syncCollections", true, "syncSettings", false, "retention", 3, "conflictMode", "ask", "paused", false);
		}

		public bool Pref(string k)
		{
			return Util.B(Prefs(), k);
		}

		public int Retention
		{
			get { int r = J.I(Prefs(), "retention", 3); return Math.Max(1, Math.Min(20, r)); }
		}
	}

	// Conta ativa e troca de contas.
	public static class MimicAccounts
	{
		private static readonly object gate = new object();
		private static AccountContext active;
		public static string RootOverride;   // testes

		public static string Root { get { return RootOverride ?? Path.Combine(Store.Dir, "accounts"); } }

		public static event Action<AccountContext> Switched;

		public static AccountContext Active
		{
			get
			{
				lock (gate)
				{
					if (active == null) active = Restore();
					return active;
				}
			}
		}

		// "none" = ainda não escolheu (mostra a tela de entrada); "guest"; "account".
		public static string Mode
		{
			get
			{
				Dictionary<string, object> a = Util.ReadJsonObject(Path.Combine(Root, "active.json"));
				string m = Util.S(a, "mode");
				return m == "guest" || m == "account" ? m : "none";
			}
		}

		private static AccountContext Restore()
		{
			Dictionary<string, object> a = Util.ReadJsonObject(Path.Combine(Root, "active.json"));
			string key = Util.S(a, "key");
			if (Util.S(a, "mode") == "account" && Regex.IsMatch(key, "^[gm]-[0-9a-f]{24}$") && Directory.Exists(Path.Combine(Root, key)))
			{
				try { return Open(key); }
				catch (Exception ex) { CloudLog.Warn("Não consegui abrir a conta salva: " + ex.Message); }
			}
			return Guest();
		}

		public static AccountContext Guest()
		{
			AccountContext c = new AccountContext();
			c.Key = "guest";
			c.Provider = "guest";
			c.Dir = Path.Combine(Root, "guest");
			c.Db = new LocalDb(Path.Combine(c.Dir, "db"));
			return c;
		}

		public static AccountContext Open(string key)
		{
			string dir = Path.Combine(Root, key);
			LocalDb db = new LocalDb(Path.Combine(dir, "db"));
			Dictionary<string, object> acc = db.Get("account", "self");
			string provider = Util.S(acc, "provider");
			if (provider != "google" && provider != "onedrive") throw new InvalidOperationException("conta sem provedor");
			AccountContext c = new AccountContext();
			c.Key = key;
			c.Provider = provider;
			c.Dir = dir;
			c.Db = db;
			c.Session = new ProviderSession(Path.Combine(dir, "credentials.bin"), OAuthClient.Load(provider));
			c.Session.OnAuthLost = delegate { MimicNotify.Add("auth", "Entre de novo na sua conta", "O acesso do mimic à nuvem expirou ou foi removido. Seus dados continuam neste PC.", "critical", "login"); };
			c.Cloud = provider == "google" ? (ICloudProvider)new GoogleDriveProvider(c.Session) : new OneDriveProvider(c.Session);
			return c;
		}

		// Para testes e cópias locais: conta "local" sobre uma pasta.
		public static AccountContext OpenLocal(string key, string accountDir, string storageDir)
		{
			AccountContext c = new AccountContext();
			c.Key = key;
			c.Provider = "local";
			c.Dir = accountDir;
			c.Db = new LocalDb(Path.Combine(accountDir, "db"));
			c.Cloud = new LocalStorageProvider(storageDir);
			return c;
		}

		private static void SetActive(AccountContext c, string mode)
		{
			Util.AtomicWrite(Path.Combine(Root, "active.json"), J.Str(J.O("mode", mode, "key", c.Key, "at", J.Now())));
			lock (gate) active = c;
			Action<AccountContext> h = Switched;
			if (h != null) { try { h(c); } catch (Exception ex) { CloudLog.Warn("Troca de conta: " + ex.Message); } }
		}

		public static AccountContext ContinueAsGuest()
		{
			AccountContext g = Guest();
			SetActive(g, "guest");
			return g;
		}

		// Chamado pelo IdentityFlow quando o provedor confirma a identidade.
		public static void OnLogin(LoginResult r)
		{
			string key = r.AccountKey;
			string dir = Path.Combine(Root, key);
			Directory.CreateDirectory(dir);
			LocalDb db = new LocalDb(Path.Combine(dir, "db"));
			Dictionary<string, object> prev = db.Get("account", "self");
			db.Put("account", "self", J.O(
				"provider", r.Provider, "issuer", r.Issuer,
				"subject_hash", CloudHash.Sha256(Encoding.UTF8.GetBytes(r.Issuer + "|" + r.Subject)),
				"name", r.Name, "email", r.Email,
				"created_at", prev == null ? J.Now() : Util.S(prev, "created_at"),
				"last_login", J.Now()));
			ProviderSession s = new ProviderSession(Path.Combine(dir, "credentials.bin"), OAuthClient.Load(r.Provider));
			s.SaveTokens(r.Tokens, r.Scope);
			AccountContext c = Open(key);
			SetActive(c, "account");
		}

		// Desconectar: apaga a credencial deste PC; os dados locais e os da nuvem continuam.
		public static void SignOut(bool revoke)
		{
			AccountContext c = Active;
			if (c.Session != null)
			{
				if (revoke) c.Session.Revoke();
				c.Session.Forget();
			}
			ContinueAsGuest();
		}

		public static List<Dictionary<string, object>> Known()
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			if (!Directory.Exists(Root)) return list;
			foreach (string d in Directory.GetDirectories(Root))
			{
				string key = Path.GetFileName(d);
				if (!Regex.IsMatch(key, "^[gm]-[0-9a-f]{24}$")) continue;
				Dictionary<string, object> acc = Util.ReadJsonObject(Path.Combine(d, "db", "account.json"));
				Dictionary<string, object> self = Util.Dict(acc.ContainsKey("self") ? acc["self"] : null);
				list.Add(J.O("key", key, "provider", Util.S(self, "provider"), "name", Util.S(self, "name"), "email", Util.S(self, "email"),
					"signedIn", File.Exists(Path.Combine(d, "credentials.bin"))));
			}
			return list;
		}

		public static void SwitchTo(string key)
		{
			if (!Regex.IsMatch(key ?? "", "^[gm]-[0-9a-f]{24}$")) throw new ApiException("Conta inválida.", 400);
			AccountContext c = Open(key);
			if (c.Session == null || !c.Session.HasCredentials) throw new ApiException("Entre de novo nesta conta.", 401);
			SetActive(c, "account");
		}

		public static void UseForTests(AccountContext c)
		{
			lock (gate) active = c;
		}
	}

	// Central de notificações persistentes (só as importantes ficam guardadas; as de rotina viram aviso discreto).
	public static class MimicNotify
	{
		private static readonly object gate = new object();
		public static string FileOverride;
		private static string File_ { get { return FileOverride ?? Path.Combine(Store.Dir, "notifications.json"); } }

		// kind: info | success | warning | critical. action: rota de interface para resolver (login, conflicts, storage…)
		public static void Add(string group, string title, string text, string kind, string action)
		{
			lock (gate)
			{
				Dictionary<string, object> all = Util.ReadJsonObject(File_);
				Dictionary<string, object> cur = Util.Dict(all.ContainsKey(group) ? all[group] : null);
				int count = J.I(cur, "count", 0) + 1;
				bool persist = kind == "critical" || kind == "warning";
				if (persist)
				{
					all[group] = J.O("group", group, "title", title, "text", text, "kind", kind, "action", action ?? "", "count", count, "at", J.Now());
					// mantém no máximo 40 grupos
					if (all.Count > 40)
					{
						foreach (string k in all.OrderBy(kv => Util.S(Util.Dict(kv.Value), "at")).Take(all.Count - 40).Select(kv => kv.Key).ToList()) all.Remove(k);
					}
					try { Util.AtomicWrite(File_, J.Str(all)); } catch { }
				}
			}
			try { Notices.AddQuiet(title, text, "mimic:" + kind); } catch { }
		}

		public static List<object> List()
		{
			lock (gate)
			{
				return Util.ReadJsonObject(File_).Values.OrderByDescending(v => Util.S(Util.Dict(v), "at")).ToList();
			}
		}

		public static void Dismiss(string group)
		{
			lock (gate)
			{
				Dictionary<string, object> all = Util.ReadJsonObject(File_);
				if (group == "*") all.Clear(); else all.Remove(group ?? "");
				Util.AtomicWrite(File_, J.Str(all));
			}
		}
	}
}
