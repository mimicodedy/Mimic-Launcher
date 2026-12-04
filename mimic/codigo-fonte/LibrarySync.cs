// mimic — biblioteca, perfil, estatísticas e dispositivos na conta do jogador.
// Biblioteca: Library/library.json — mapa "último a escrever vence" POR ITEM (não por arquivo), com lápides para remoções.
//   Assim dois PCs que favoritam jogos diferentes offline somam as mudanças em vez de um apagar o outro.
// Caminhos absolutos nunca sobem: cada PC guarda onde o jogo está; a nuvem guarda só o que é portátil.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class LibrarySync
	{
		public const string DocPath = "Library/library.json";
		private static readonly string[] Sections = new string[] { "favorites", "collections", "games", "settings" };
		private static readonly string[] PortableGameFields = new string[] { "id", "title", "system", "format", "pcStore", "storeId", "emulatorId", "coverName", "genre", "year" };
		public static readonly string[] PortableSettings = new string[] { "uiLang", "sessionHotkey", "consoleMode", "pauseOnMenu", "raToasts", "shot.hotkey", "shot.format", "shot.quality" };

		// ---------------------------------------------------------------- mapa LWW por item

		// entrada: { v: valor, t: "ISO", d: true se removido, dev: dispositivo }
		public static Dictionary<string, object> Merge(Dictionary<string, object> a, Dictionary<string, object> b)
		{
			Dictionary<string, object> r = new Dictionary<string, object>();
			foreach (string k in a.Keys.Union(b.Keys))
			{
				Dictionary<string, object> x = a.ContainsKey(k) ? Util.Dict(a[k]) : null;
				Dictionary<string, object> y = b.ContainsKey(k) ? Util.Dict(b[k]) : null;
				if (x == null) { r[k] = y; continue; }
				if (y == null) { r[k] = x; continue; }
				int c = string.CompareOrdinal(Util.S(x, "t"), Util.S(y, "t"));
				if (c == 0) c = string.CompareOrdinal(Util.S(x, "dev"), Util.S(y, "dev"));   // desempate determinístico
				r[k] = c >= 0 ? x : y;
			}
			return r;
		}

		private static Dictionary<string, object> Entry(object v, bool deleted)
		{
			return J.O("v", v, "t", DateTime.UtcNow.ToString("o"), "d", deleted, "dev", Device.Id);
		}

		// Compara o estado atual com o último que este PC viu e gera entradas só para o que mudou.
		public static Dictionary<string, object> Diff(Dictionary<string, object> now, Dictionary<string, object> before)
		{
			Dictionary<string, object> ch = new Dictionary<string, object>();
			foreach (KeyValuePair<string, object> kv in now)
			{
				object old;
				if (!before.TryGetValue(kv.Key, out old) || J.Str(old) != J.Str(kv.Value)) ch[kv.Key] = Entry(kv.Value, false);
			}
			foreach (string k in before.Keys) if (!now.ContainsKey(k)) ch[k] = Entry(null, true);
			return ch;
		}

		public static Dictionary<string, object> Live(Dictionary<string, object> section)
		{
			Dictionary<string, object> r = new Dictionary<string, object>();
			foreach (KeyValuePair<string, object> kv in section)
			{
				Dictionary<string, object> e = Util.Dict(kv.Value);
				if (!Util.B(e, "d")) r[kv.Key] = e.ContainsKey("v") ? e["v"] : null;
			}
			return r;
		}

		// ---------------------------------------------------------------- formatos da interface <-> mapas

		public static Dictionary<string, object> FavoritesMap(object favorites)
		{
			Dictionary<string, object> m = new Dictionary<string, object>();
			foreach (object o in Util.List(favorites)) { string id = (o ?? "").ToString(); if (Util.ValidId(id)) m[id] = true; }
			return m;
		}

		public static Dictionary<string, object> CollectionsMap(object collections)
		{
			Dictionary<string, object> m = new Dictionary<string, object>();
			foreach (KeyValuePair<string, object> kv in Util.Dict(collections))
			{
				if (kv.Key.Length == 0 || kv.Key.Length > 80) continue;
				m[kv.Key] = Util.List(kv.Value).Select(x => (x ?? "").ToString()).Where(Util.ValidId).Distinct().OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
			}
			return m;
		}

		// Só campos portáteis; a chave é a mesma usada pelos saves (sistema + nome do arquivo), não o caminho.
		public static Dictionary<string, object> GamesMap(object games)
		{
			Dictionary<string, object> m = new Dictionary<string, object>();
			foreach (object o in Util.List(games))
			{
				Dictionary<string, object> g = Util.Dict(o);
				string id = Util.S(g, "id");
				if (!Util.ValidId(id)) continue;
				string file = Util.S(g, "fileName").Length > 0 ? Util.S(g, "fileName") : Path.GetFileName(Util.S(g, "folderPath"));
				string key = SaveSync.CloudKey(id, file);
				Dictionary<string, object> p = new Dictionary<string, object>();
				foreach (string f in PortableGameFields) if (g.ContainsKey(f) && g[f] != null && !(g[f] is Dictionary<string, object>)) p[f] = Util.S(g, f).Length > 200 ? Util.S(g, f).Substring(0, 200) : Util.S(g, f);
				if (Regex.IsMatch(file ?? "", "^[^\\\\/:]{1,200}$")) p["fileName"] = file;   // só o nome, nunca a pasta
				m[key] = p;
			}
			return m;
		}

		public static Dictionary<string, object> SettingsMap()
		{
			Dictionary<string, object> m = new Dictionary<string, object>();
			foreach (string k in PortableSettings) { string v = HubSettings.Get(k); if (v.Length > 0 && v.Length < 100) m[k] = v; }
			return m;
		}

		// ---------------------------------------------------------------- sincronização (chamada pela interface)

		// body: { favorites:[], collections:{}, games:[] } — o estado atual da interface.
		// Retorna o resultado mesclado para a interface aplicar, e os jogos da conta que não estão neste PC.
		public static Dictionary<string, object> Sync(AccountContext ctx, Dictionary<string, object> body)
		{
			Dictionary<string, object> prefs = ctx.Prefs();
			Dictionary<string, object> now = new Dictionary<string, object>();
			now["favorites"] = FavoritesMap(body.ContainsKey("favorites") ? body["favorites"] : null);
			now["collections"] = CollectionsMap(body.ContainsKey("collections") ? body["collections"] : null);
			now["games"] = GamesMap(body.ContainsKey("games") ? body["games"] : null);
			now["settings"] = SettingsMap();
			Dictionary<string, object> last = Util.Dict((ctx.Db.Get("library_state", "last_seen") ?? new Dictionary<string, object>()).ContainsKey("v") ? ctx.Db.Get("library_state", "last_seen")["v"] : null);
			bool first = ctx.Db.Get("library_state", "last_seen") == null;
			Dictionary<string, object> enabled = J.O("favorites", Util.B(prefs, "syncFavorites"), "collections", Util.B(prefs, "syncCollections"), "games", Util.B(prefs, "syncLibrary"), "settings", Util.B(prefs, "syncSettings"));
			Dictionary<string, object> local = new Dictionary<string, object>();
			foreach (string s in Sections)
			{
				if (!Util.B(enabled, s)) continue;
				Dictionary<string, object> before = Util.Dict(last.ContainsKey(s) ? last[s] : null);
				// primeira vez neste PC: nada é "removido" (o que a nuvem tem e este PC não tem só é somado)
				Dictionary<string, object> d = Diff(Util.Dict(now[s]), first ? Util.Dict(now[s]) : before);
				if (first) foreach (KeyValuePair<string, object> kv in Util.Dict(now[s])) d[kv.Key] = J.O("v", kv.Value, "t", "1970-01-01T00:00:00.0000000Z", "d", false, "dev", Device.Id);
				local[s] = d;
			}
			Dictionary<string, object> merged = null;
			for (int round = 0; round < 3; round++)
			{
				CloudFile meta = ctx.Cloud.GetFileMetadata(DocPath);
				Dictionary<string, object> remote = meta == null ? new Dictionary<string, object>() : J.Parse(ctx.Cloud.DownloadFile(DocPath, 16 * 1024 * 1024));
				Dictionary<string, object> rs = Util.Dict(remote.ContainsKey("sections") ? remote["sections"] : null);
				Dictionary<string, object> outS = new Dictionary<string, object>();
				bool changed = meta == null;
				foreach (string s in Sections)
				{
					Dictionary<string, object> r = Util.Dict(rs.ContainsKey(s) ? rs[s] : null);
					Dictionary<string, object> l = Util.Dict(local.ContainsKey(s) ? local[s] : null);
					Dictionary<string, object> m = Merge(r, l);
					if (J.Str(m) != J.Str(r)) changed = true;
					outS[s] = m;
				}
				merged = outS;
				if (!changed) break;
				Dictionary<string, object> doc = J.O("schema_version", 1, "updated_at", J.Now(), "device_id", Device.Id, "sections", outS);
				try
				{
					if (meta == null) ctx.Cloud.UploadFile(DocPath, J.Bytes(doc), "application/json");
					else if (ctx.Cloud.SupportsConditionalWrite) ctx.Cloud.UpdateFile(DocPath, J.Bytes(doc), "application/json", meta.ETag);
					else
					{
						CloudFile again = ctx.Cloud.GetFileMetadata(DocPath);
						if (again == null || again.ETag != meta.ETag) throw new CloudException(CloudErrorKind.Conflict, "biblioteca mudou", 412);
						ctx.Cloud.UpdateFile(DocPath, J.Bytes(doc), "application/json", again.ETag);
					}
					break;
				}
				catch (CloudException ex)
				{
					if (ex.Kind != CloudErrorKind.Conflict || round == 2) throw;
				}
			}
			Dictionary<string, object> result = new Dictionary<string, object>();
			Dictionary<string, object> seen = new Dictionary<string, object>();
			foreach (string s in Sections)
			{
				Dictionary<string, object> liveS = Live(Util.Dict(merged[s]));
				seen[s] = Util.B(enabled, s) ? liveS : Util.Dict(now[s]);
				result[s] = liveS;
			}
			ctx.Db.Put("library_state", "last_seen", J.O("v", seen, "at", J.Now()));
			if (Util.B(enabled, "settings")) foreach (KeyValuePair<string, object> kv in Util.Dict(result["settings"])) if (PortableSettings.Contains(kv.Key) && HubSettings.Get(kv.Key) != (kv.Value ?? "").ToString()) ApplySetting(kv.Key, (kv.Value ?? "").ToString());
			HashSet<string> here = new HashSet<string>(Util.Dict(now["games"]).Keys);
			List<object> notHere = Util.Dict(result["games"]).Where(kv => !here.Contains(kv.Key)).Select(kv => (object)Util.Dict(kv.Value)).ToList();
			ctx.Db.SetMeta("library_synced_at", J.Now());
			MimicCloud.QueueFor(ctx).History("library", "", "ok", "biblioteca sincronizada");
			return J.O("favorites", Util.Dict(result["favorites"]).Keys.ToList(), "collections", result["collections"], "notInstalled", notHere,
				"applied", J.O("favorites", Util.B(enabled, "favorites"), "collections", Util.B(enabled, "collections")), "at", J.Now());
		}

		private static void ApplySetting(string k, string v)
		{
			try { HubSettings.Apply(J.O(k, k == "consoleMode" || k == "pauseOnMenu" || k == "raToasts" ? (object)(v != "off") : v)); }
			catch (Exception ex) { CloudLog.Warn("Configuração sincronizada " + k + ": " + ex.Message); }
		}

		// ---------------------------------------------------------------- tempo de jogo (um arquivo por PC, somados)

		public static void PushPlaytime(AccountContext ctx)
		{
			Dictionary<string, object> stats = Util.Dict(Util.Dict(Playtime.Snapshot())["stats"]);
			Dictionary<string, object> games = new Dictionary<string, object>();
			foreach (KeyValuePair<string, object> kv in stats)
			{
				Dictionary<string, object> s = Util.Dict(kv.Value);
				string key;
				try { key = SaveSync.KeyFor(kv.Key); } catch { continue; }
				games[key] = J.O("seconds", J.L(s, "seconds"), "sessions", J.I(s, "sessions", 0), "lastPlayed", Util.S(s, "lastPlayed"), "title", Util.S(s, "title"));
			}
			ctx.Cloud.UpdateFile("Statistics/playtime/" + Device.Id + ".json", J.Bytes(J.O("schema_version", 1, "device_id", Device.Id, "device_name", Device.Name, "updated_at", J.Now(), "games", games)), "application/json", null);
		}

		public static Dictionary<string, object> Totals(AccountContext ctx, bool includeCloud)
		{
			Dictionary<string, Dictionary<string, object>> per = new Dictionary<string, Dictionary<string, object>>();
			Action<Dictionary<string, object>> add = delegate (Dictionary<string, object> games)
			{
				foreach (KeyValuePair<string, object> kv in games)
				{
					Dictionary<string, object> s = Util.Dict(kv.Value);
					Dictionary<string, object> cur;
					if (!per.TryGetValue(kv.Key, out cur)) { cur = J.O("seconds", 0L, "sessions", 0, "lastPlayed", "", "title", ""); per[kv.Key] = cur; }
					cur["seconds"] = J.L(cur, "seconds") + J.L(s, "seconds");
					cur["sessions"] = J.I(cur, "sessions", 0) + J.I(s, "sessions", 0);
					if (string.CompareOrdinal(Util.S(s, "lastPlayed"), Util.S(cur, "lastPlayed")) > 0) cur["lastPlayed"] = Util.S(s, "lastPlayed");
					if (Util.S(cur, "title").Length == 0) cur["title"] = Util.S(s, "title");
				}
			};
			bool cloudOk = false;
			if (includeCloud && ctx != null && !ctx.IsGuest)
			{
				try
				{
					foreach (CloudFile f in ctx.Cloud.ListFiles("Statistics/playtime"))
					{
						Dictionary<string, object> d = J.Parse(ctx.Cloud.DownloadFile(f.Path, 8 * 1024 * 1024));
						if (Util.S(d, "device_id") == Device.Id) continue;   // este PC entra pelo valor local (mais novo)
						add(Util.Dict(d.ContainsKey("games") ? d["games"] : null));
					}
					cloudOk = true;
				}
				catch (CloudException) { }
			}
			Dictionary<string, object> local = new Dictionary<string, object>();
			foreach (KeyValuePair<string, object> kv in Util.Dict(Util.Dict(Playtime.Snapshot())["stats"]))
			{
				string key;
				try { key = SaveSync.KeyFor(kv.Key); } catch { continue; }
				local[key] = kv.Value;
			}
			add(local);
			long total = per.Values.Sum(v => J.L(v, "seconds"));
			List<object> recent = per.Select(kv => { Dictionary<string, object> v = new Dictionary<string, object>(kv.Value); v["key"] = kv.Key; return v; })
				.Where(v => Util.S(v, "lastPlayed").Length > 0).OrderByDescending(v => Util.S(v, "lastPlayed")).Take(12).Cast<object>().ToList();
			return J.O("seconds", total, "games", per.Count(v => J.L(v.Value, "seconds") > 0), "recent", recent, "cloud", cloudOk);
		}

		// Nível e XP derivados só de dados reais (tempo de jogo). Não servem para competição: ficam no ambiente do próprio jogador.
		public static Dictionary<string, object> Level(long seconds)
		{
			long xp = seconds / 60;                              // 1 XP por minuto jogado
			int level = 1 + (int)Math.Floor(Math.Sqrt(xp / 100.0));
			long cur = (long)(100 * Math.Pow(level - 1, 2)), next = (long)(100 * Math.Pow(level, 2));
			return J.O("xp", xp, "level", level, "levelFloor", cur, "levelNext", next);
		}
	}

	public static class MimicProfile
	{
		public const string ProfilePath = "Account/profile.json";

		public static Dictionary<string, object> Local(AccountContext ctx)
		{
			return ctx.Db.Get("profile", "self");
		}

		// Procura o perfil na nuvem (login em PC novo recupera tudo).
		public static Dictionary<string, object> FetchRemote(AccountContext ctx)
		{
			byte[] data;
			try { data = ctx.Cloud.DownloadFile(ProfilePath, 1024 * 1024); }
			catch (CloudException ex) { if (ex.Kind == CloudErrorKind.NotFound) return null; throw; }
			Dictionary<string, object> p = J.Parse(data);
			if (J.I(p, "schema_version", 0) < 1) return null;
			ctx.Db.Put("profile", "self", p);
			string avatar = Util.S(p, "avatar_id");
			if (Regex.IsMatch(avatar, "^[A-Za-z0-9_\\-]{6,40}$"))
			{
				try
				{
					string f = AvatarFile(ctx, avatar);
					if (!File.Exists(f)) { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, ctx.Cloud.DownloadFile("Avatars/" + avatar + ".png", 2 * 1024 * 1024)); }
				}
				catch (Exception ex) { CloudLog.Warn("Avatar: " + ex.Message); }
			}
			return p;
		}

		public static string AvatarFile(AccountContext ctx, string id)
		{
			return Path.Combine(ctx.Dir, "avatars", id + ".png");
		}

		public static string Sanitize(string s, int max)
		{
			string t = Regex.Replace(s ?? "", "[\\u0000-\\u001F\\u007F<>]", "").Trim();
			return t.Length > max ? t.Substring(0, max) : t;
		}

		// Salva o perfil local e, se houver conta, na nuvem. Nunca contém tokens nem senha.
		public static Dictionary<string, object> Save(AccountContext ctx, Dictionary<string, object> body)
		{
			Dictionary<string, object> cur = Local(ctx) ?? J.O("schema_version", 1, "profile_id", Guid.NewGuid().ToString("N"), "created_at", J.Now(), "avatar_id", null);
			string name = Sanitize(Util.S(body, "username"), 32);
			if (name.Length < 2) throw new ApiException("Escolha um nickname com pelo menos 2 caracteres.", 400);
			cur["schema_version"] = 1;
			cur["username"] = name;
			cur["bio"] = Sanitize(Util.S(body, "bio"), 200);
			string banner = Util.S(body, "banner");
			cur["banner"] = Regex.IsMatch(banner, "^(ember|night|steel|dawn|forest|ocean)$") ? banner : "ember";
			cur["provider"] = ctx.Provider;
			Dictionary<string, object> acc = ctx.Db.Get("account", "self");
			if (acc != null) cur["provider_subject_hash"] = Util.S(acc, "subject_hash");
			cur["updated_at"] = J.Now();
			string img = Util.S(body, "avatar");
			if (img.StartsWith("data:image/"))
			{
				string id = CloudHash.Random(12);
				byte[] png = AvatarPng(img);
				string f = AvatarFile(ctx, id);
				Directory.CreateDirectory(Path.GetDirectoryName(f));
				File.WriteAllBytes(f, png);
				cur["avatar_id"] = id;
			}
			else if (Util.B(body, "removeAvatar")) cur["avatar_id"] = null;
			ctx.Db.Put("profile", "self", cur);
			// envio pela fila: funciona offline e tenta de novo sozinho
			if (!ctx.IsGuest) MimicCloud.QueueFor(ctx).Enqueue("profile.push", "profile", new Dictionary<string, object>());
			return cur;
		}

		public static void Push(AccountContext ctx, Dictionary<string, object> p)
		{
			Dictionary<string, object> cur = Local(ctx);
			if (cur == null) return;
			string avatar = Util.S(cur, "avatar_id");
			if (avatar.Length > 0 && File.Exists(AvatarFile(ctx, avatar)) && ctx.Cloud.GetFileMetadata("Avatars/" + avatar + ".png") == null)
			{
				ctx.Cloud.UploadFile("Avatars/" + avatar + ".png", File.ReadAllBytes(AvatarFile(ctx, avatar)), "image/png");
			}
			ctx.Cloud.UpdateFile(ProfilePath, J.Bytes(cur), "application/json", null);
		}

		// Recodifica a imagem (256x256 PNG): tira metadados e recusa o que não for imagem de verdade.
		public static byte[] AvatarPng(string dataUrl)
		{
			int c = dataUrl.IndexOf(',');
			byte[] raw;
			try { raw = Convert.FromBase64String(dataUrl.Substring(c + 1)); } catch { throw new ApiException("Imagem inválida.", 400); }
			if (raw.Length > 6 * 1024 * 1024) throw new ApiException("Imagem grande demais (máx. 6 MB).", 400);
			try
			{
				using (MemoryStream ms = new MemoryStream(raw))
				using (Image src = Image.FromStream(ms, false, true))
				using (Bitmap b = new Bitmap(256, 256))
				{
					using (Graphics g = Graphics.FromImage(b))
					{
						g.InterpolationMode = InterpolationMode.HighQualityBicubic;
						int s = Math.Min(src.Width, src.Height);
						g.DrawImage(src, new Rectangle(0, 0, 256, 256), new Rectangle((src.Width - s) / 2, (src.Height - s) / 2, s, s), GraphicsUnit.Pixel);
					}
					using (MemoryStream o = new MemoryStream()) { b.Save(o, ImageFormat.Png); return o.ToArray(); }
				}
			}
			catch (ApiException) { throw; }
			catch { throw new ApiException("Não consegui ler essa imagem.", 400); }
		}
	}

	public static class MimicDevices
	{
		public static void Announce(AccountContext ctx)
		{
			string path = "Devices/" + Device.Id + ".json";
			Dictionary<string, object> d = J.O("schema_version", 1, "device_id", Device.Id, "name", Device.Name, "app_version", HubInfo.Version, "last_seen", J.Now(),
				"first_seen", ctx.Db.Meta("device_first_seen").Length > 0 ? ctx.Db.Meta("device_first_seen") : J.Now());
			if (ctx.Db.Meta("device_first_seen").Length == 0) ctx.Db.SetMeta("device_first_seen", Util.S(d, "first_seen"));
			ctx.Cloud.UpdateFile(path, J.Bytes(d), "application/json", null);
			ctx.Db.SetMeta("device_announced", J.Now());
		}

		public static List<object> List(AccountContext ctx)
		{
			List<object> l = new List<object>();
			foreach (CloudFile f in ctx.Cloud.ListFiles("Devices"))
			{
				try
				{
					Dictionary<string, object> d = J.Parse(ctx.Cloud.DownloadFile(f.Path, 64 * 1024));
					d["this"] = Util.S(d, "device_id") == Device.Id;
					l.Add(d);
				}
				catch (CloudException) { }
			}
			ctx.Db.Put("devices", "list", J.O("items", l, "at", J.Now()));
			return l;
		}
	}
}
