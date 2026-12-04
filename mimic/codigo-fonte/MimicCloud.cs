// mimic — Mimic Cloud: liga identidade, provedores, fila, saves, galeria e biblioteca, e expõe as rotas da interface.
// A interface nunca recebe tokens: só estados, nomes e metadados.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public static class MimicCloud
	{
		private static readonly Dictionary<string, SyncQueue> queues = new Dictionary<string, SyncQueue>();
		private static bool started;
		private static CloudStorageInfo quotaCache;
		private static DateTime quotaAt = DateTime.MinValue;
		private static string quotaKey = "";

		public static SyncQueue QueueFor(AccountContext ctx)
		{
			lock (queues)
			{
				SyncQueue q;
				if (!queues.TryGetValue(ctx.Dir, out q))
				{
					q = new SyncQueue(ctx);
					queues[ctx.Dir] = q;
					if (started && !ctx.IsGuest && MimicAccounts.Active.Dir == ctx.Dir) q.Start();
				}
				return q;
			}
		}

		public static void RegisterHandlers()
		{
			SaveSync.Register();
			Gallery.Register();
			SyncQueue.Register("profile.push", MimicProfile.Push);
			SyncQueue.Register("device.announce", delegate (AccountContext c, Dictionary<string, object> p) { MimicDevices.Announce(c); });
			SyncQueue.Register("stats.playtime", delegate (AccountContext c, Dictionary<string, object> p) { if (c.Pref("syncPlaytime")) LibrarySync.PushPlaytime(c); });
		}

		// Chamado uma vez na abertura do programa (não depende de rede).
		public static void Init()
		{
			RegisterHandlers();
			IdentityFlow.Completed = MimicAccounts.OnLogin;
			MimicAccounts.Switched += OnSwitched;
			started = true;
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					if (Util.ReadJsonObject(Path.Combine(Store.Dir, "gallery", "scanned.json")).Count == 0)
					{
						int n = Gallery.ScanExisting(Screenshots.Root);
						Util.AtomicWrite(Path.Combine(Store.Dir, "gallery", "scanned.json"), J.Str(J.O("at", J.Now(), "found", n)));
					}
				}
				catch (Exception ex) { CloudLog.Warn("Galeria (capturas antigas): " + ex.Message); }
				try { OnSwitched(MimicAccounts.Active); } catch (Exception ex) { CloudLog.Warn("Conta ao abrir: " + ex.Message); }
			});
			Thread t = new Thread(Periodic);
			t.IsBackground = true;
			t.Priority = ThreadPriority.Lowest;
			t.Start();
		}

		private static void OnSwitched(AccountContext ctx)
		{
			lock (queues)
			{
				foreach (KeyValuePair<string, SyncQueue> kv in queues.ToList())
				{
					// a fila de outra conta para na hora; a da mesma conta é recriada para usar a sessão nova (novo login = novo token)
					if (kv.Key != ctx.Dir || kv.Value.Context != ctx) { kv.Value.Stop(); queues.Remove(kv.Key); }
				}
			}
			quotaCache = null;
			if (ctx.IsGuest) return;
			SyncQueue q = QueueFor(ctx);
			q.Start();
			q.RetryNow();   // o que falhou por falta de sessão/permissão tenta de novo já
			SaveSync.ImportLegacyState(ctx);
			if (DateTime.UtcNow - J.T(J.O("t", ctx.Db.Meta("device_announced")), "t") > TimeSpan.FromHours(20)) q.Enqueue("device.announce", "device", new Dictionary<string, object>());
		}

		// A cada 30 min: tempo de jogo (só se mudou) — sem polling de arquivos remotos.
		private static void Periodic()
		{
			string lastSig = "";
			while (true)
			{
				Thread.Sleep(TimeSpan.FromMinutes(30));
				try
				{
					AccountContext ctx = MimicAccounts.Active;
					if (ctx.IsGuest || Playtime.AnyRunning()) continue;
					string sig = J.Str(Util.Dict(Playtime.Snapshot())["stats"]).GetHashCode().ToString();
					if (sig != lastSig) { QueueFor(ctx).Enqueue("stats.playtime", "playtime", new Dictionary<string, object>()); lastSig = sig; }
				}
				catch (Exception ex) { CloudLog.Warn("Tarefa periódica da nuvem: " + ex.Message); }
			}
		}

		// ---------------------------------------------------------------- estado geral

		public static Dictionary<string, object> Status(AccountContext ctx)
		{
			if (ctx.IsGuest) return J.O("state", "guest", "text", "Convidado: tudo fica só neste PC.");
			SyncQueue q = QueueFor(ctx);
			int conflicts = ctx.Db.Count("sync_conflicts");
			int pending = q.PendingCount;
			int failed = q.Pending().Count(o => Util.S(o, "state") == "failed");
			string st, text;
			if (ctx.Session != null && (ctx.Session.AuthRequired || !ctx.Session.HasCredentials)) { st = "auth_required"; text = "Entre de novo para sincronizar."; }
			else if (ctx.Session != null && !StorageGranted(ctx)) { st = "auth_required"; text = "Falta a permissão de acesso ao " + (ctx.Provider == "google" ? "Google Drive" : "OneDrive") + ": conecte de novo e deixe marcada a caixa do " + (ctx.Provider == "google" ? "Drive" : "OneDrive") + "."; }
			else if (ctx.Pref("paused")) { st = "paused"; text = "Sincronização pausada."; }
			else if (conflicts > 0) { st = "conflict"; text = conflicts + " conflito(s) de save esperando sua escolha."; }
			else if (q.Condition == "storage_full") { st = "storage_full"; text = q.ConditionText; }
			else if (q.Condition == "rate_limited") { st = "rate_limited"; text = q.ConditionText; }
			else if (q.Condition == "offline") { st = "offline"; text = "Sem conexão com a nuvem; tudo continua funcionando e sobe depois."; }
			else if (q.Condition == "auth_required") { st = "auth_required"; text = q.ConditionText; }
			else if (q.Condition == "syncing") { st = "syncing"; text = "Sincronizando…"; }
			else if (failed > 0) { st = "sync_failed"; text = failed + " operação(ões) falharam. Toque em Sincronizar agora para tentar de novo."; }
			else if (pending > 0) { st = "pending"; text = pending + " pendente(s)."; }
			else { st = "up_to_date"; text = "Tudo sincronizado."; }
			return J.O("state", st, "text", text, "pending", pending, "failed", failed, "conflicts", conflicts,
				"lastSync", q.LastSuccessUtc == DateTime.MinValue ? "" : q.LastSuccessUtc.ToString("o"), "running", q.RunningKind);
		}

		// O Google deixa o jogador desmarcar o acesso ao Drive na tela de permissões: sem ele, nada sincroniza.
		public static bool StorageGranted(AccountContext ctx)
		{
			if (ctx.Session == null) return true;
			string sc = ctx.Session.Scopes;
			if (sc.Length == 0) return true;
			return ctx.Provider == "google" ? sc.Contains("drive.appdata") : sc.IndexOf("Files.ReadWrite.AppFolder", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		public static CloudStorageInfo Quota(AccountContext ctx, bool refresh)
		{
			if (ctx.IsGuest) return null;
			if (!refresh && quotaCache != null && quotaKey == ctx.Key && DateTime.UtcNow - quotaAt < TimeSpan.FromMinutes(10)) return quotaCache;
			try
			{
				quotaCache = ctx.Cloud.GetStorageInfo();
				quotaAt = DateTime.UtcNow;
				quotaKey = ctx.Key;
			}
			catch (CloudException) { }
			return quotaCache;
		}

		private static object AccountInfo(AccountContext ctx)
		{
			if (ctx.IsGuest) return null;
			Dictionary<string, object> a = ctx.Db.Get("account", "self") ?? new Dictionary<string, object>();
			return J.O("provider", ctx.Provider, "name", Util.S(a, "name"), "email", Util.S(a, "email"), "since", Util.S(a, "created_at"), "key", ctx.Key);
		}

		private static object ProfileOut(AccountContext ctx)
		{
			Dictionary<string, object> p = MimicProfile.Local(ctx);
			if (p == null) return null;
			Dictionary<string, object> o = new Dictionary<string, object>(p);
			o.Remove("provider_subject_hash");
			return o;
		}

		// ---------------------------------------------------------------- rotas (POST com token da ponte)

		public static object Route(string route, Dictionary<string, object> body)
		{
			AccountContext ctx = MimicAccounts.Active;
			switch (route)
			{
				case "/mimic/session":
					return J.O("mode", MimicAccounts.Mode, "provider", ctx.Provider, "account", AccountInfo(ctx), "profile", ProfileOut(ctx),
						"configured", J.O("google", OAuthClient.Load("google").Configured, "onedrive", false),
						"accounts", MimicAccounts.Known(), "status", Status(ctx), "device", J.O("id", Device.Id.Substring(0, 8), "name", Device.Name),
						"legacy", LegacyInfo());
				case "/mimic/auth/start":
				{
					string extra = Util.S(body, "extra") == "drive.file" ? "https://www.googleapis.com/auth/drive.file" : "";
					string hint = "";
					if (extra.Length > 0 && !ctx.IsGuest) hint = Util.S(ctx.Db.Get("account", "self"), "email");
					return IdentityFlow.Start(Util.S(body, "provider"), extra, hint);
				}
				case "/mimic/auth/poll":
					return IdentityFlow.Poll();
				case "/mimic/auth/cancel":
					IdentityFlow.Cancel();
					return J.O("ok", true);
				case "/mimic/guest":
					MimicAccounts.ContinueAsGuest();
					return J.O("ok", true);
				case "/mimic/signout":
					MimicAccounts.SignOut(Util.B(body, "revoke"));
					return J.O("ok", true);
				case "/mimic/switch":
					MimicAccounts.SwitchTo(Util.S(body, "key"));
					return J.O("ok", true);
				case "/mimic/profile/get":
				{
					Dictionary<string, object> totals = LibrarySync.Totals(ctx, Util.B(body, "cloud"));
					Dictionary<string, object> level = LibrarySync.Level(J.L(totals, "seconds"));
					return J.O("profile", ProfileOut(ctx), "account", AccountInfo(ctx), "stats", totals, "level", level, "status", Status(ctx),
						"screenshots", Gallery.List(ctx).Take(8).Select(x => (object)J.O("id", Util.S(x, "id"), "title", Util.S(x, "game_title"), "at", Util.S(x, "captured_at"))).ToList(),
						"syncedGames", ctx.Db.All("save_state").Count(kv => Util.S(kv.Value, "base_version").Length > 0));
				}
				case "/mimic/profile/fetch":
				{
					if (ctx.IsGuest) return J.O("exists", MimicProfile.Local(ctx) != null, "profile", ProfileOut(ctx));
					try
					{
						Dictionary<string, object> p = MimicProfile.FetchRemote(ctx);
						return J.O("exists", p != null, "profile", ProfileOut(ctx), "fromCloud", p != null);
					}
					catch (CloudException ex)
					{
						return J.O("exists", MimicProfile.Local(ctx) != null, "profile", ProfileOut(ctx), "offline", true, "error", ex.Message);
					}
				}
				case "/mimic/profile/save":
					MimicProfile.Save(ctx, body);
					return J.O("ok", true, "profile", ProfileOut(ctx));
				case "/mimic/cloud/status":
				{
					CloudStorageInfo qi = Quota(ctx, Util.B(body, "refreshQuota"));
					Dictionary<string, object> dev = ctx.Db.Get("devices", "list");
					return J.O("session", J.O("mode", MimicAccounts.Mode, "provider", ctx.Provider, "account", AccountInfo(ctx)), "status", Status(ctx), "prefs", ctx.Prefs(),
						"quota", qi == null ? null : (object)J.O("available", qi.Available, "total", qi.Total, "used", qi.Used, "free", qi.Free),
						"games", ctx.Db.All("save_state").Count(kv => Util.S(kv.Value, "base_version").Length > 0),
						"screenshots", ctx.Db.All("screenshot_sync").Count(kv => Util.S(kv.Value, "status") == "synced"),
						"devices", dev == null ? null : dev["items"], "notifications", MimicNotify.List(),
						"librarySyncedAt", ctx.Db.Meta("library_synced_at"), "legacy", LegacyInfo());
				}
				case "/mimic/cloud/sync-now":
				{
					if (ctx.IsGuest) throw new ApiException("Entre com Google para sincronizar.", 400);
					SyncQueue q = QueueFor(ctx);
					q.RetryNow();
					q.Enqueue("device.announce", "device", new Dictionary<string, object>());
					if (ctx.Pref("syncPlaytime")) q.Enqueue("stats.playtime", "playtime", new Dictionary<string, object>());
					return J.O("ok", true, "status", Status(ctx));
				}
				case "/mimic/cloud/pause":
					ctx.Db.Patch("preferences", "cloud", J.O("paused", Util.B(body, "paused")));
					if (!Util.B(body, "paused")) QueueFor(ctx).Kick();
					MimicNotify.Add("paused", Util.B(body, "paused") ? "Sincronização pausada" : "Sincronização retomada", "", "info", "");
					return J.O("ok", true, "status", Status(ctx));
				case "/mimic/cloud/prefs":
					return J.O("ok", true, "prefs", SetPrefs(ctx, body));
				case "/mimic/cloud/history":
					return J.O("items", ctx.Db.All("sync_history").OrderByDescending(kv => kv.Key).Take(150).Select(kv => (object)kv.Value).ToList(),
						"queue", QueueFor(ctx).Pending().Select(o => (object)J.O("kind", Util.S(o, "kind"), "state", Util.S(o, "state"), "attempts", J.I(o, "attempts", 0), "error", Util.S(o, "error"), "next", Util.S(o, "not_before"), "game", Util.S(Util.Dict(o["payload"]), "gameId"))).ToList());
				case "/mimic/cloud/devices":
					if (ctx.IsGuest) return J.O("items", new object[0]);
					return J.O("items", MimicDevices.List(ctx));
				case "/mimic/cloud/storage":
					return Storage(ctx);
				case "/mimic/cloud/export":
					return J.O("ok", true, "path", Export(ctx));
				case "/mimic/cloud/delete-all":
				{
					if (ctx.IsGuest) throw new ApiException("Nenhuma conta conectada.", 400);
					if (Util.S(body, "confirm") != "EXCLUIR") throw new ApiException("Digite EXCLUIR para confirmar.", 400);
					int n = ctx.Cloud.DeleteAllAppData();
					foreach (KeyValuePair<string, Dictionary<string, object>> kv in ctx.Db.All("save_state")) ctx.Db.Patch("save_state", kv.Key, J.O("base_version", "", "status", "remote_missing"));
					ctx.Db.Replace("screenshot_sync", new Dictionary<string, object>());
					ctx.Db.Replace("sync_conflicts", new Dictionary<string, object>());
					ctx.Db.Delete("library_state", "last_seen");
					QueueFor(ctx).History("cloud.delete", "", "ok", n + " arquivo(s) do mimic excluídos da nuvem");
					return J.O("ok", true, "deleted", n);
				}
				case "/mimic/gallery/list":
					return GalleryList(ctx, body);
				case "/mimic/gallery/refresh":
					if (!ctx.IsGuest) Gallery.RefreshRemote(ctx);
					return GalleryList(ctx, body);
				case "/mimic/gallery/fav":
					Gallery.SetFavorite(ctx, Id(body), Util.B(body, "on"));
					return J.O("ok", true);
				case "/mimic/gallery/delete":
				{
					List<object> res = new List<object>();
					foreach (string id in Ids(body)) res.Add(Gallery.Delete(ctx, id, Util.B(body, "local"), Util.B(body, "cloud")));
					return J.O("ok", true, "items", res);
				}
				case "/mimic/gallery/upload":
				{
					if (ctx.IsGuest) throw new ApiException("Entre com uma conta para enviar.", 400);
					int n = 0;
					foreach (string id in Ids(body)) if (Gallery.Local(id) != null) { Gallery.QueueUpload(ctx, id); n++; }
					return J.O("ok", true, "queued", n);
				}
				case "/mimic/gallery/export":
					return J.O("ok", true, "exported", Gallery.ExportTo(ctx, Ids(body), Util.S(body, "folder")));
				case "/mimic/gallery/export-drive":
					if (ctx.IsGuest) throw new ApiException("Entre com Google para exportar.", 400);
					return Gallery.ExportToDrive(ctx, Ids(body));
				case "/mimic/gallery/reveal":
				{
					string f = Gallery.PathOf(Id(body));
					if (!File.Exists(f) || !Gallery.IsInsideShots(f)) throw new ApiException("Esta imagem não está neste PC.", 404);
					ProcessStartInfo p = new ProcessStartInfo("explorer.exe", "/select,\"" + f + "\"");
					p.UseShellExecute = true;
					Process.Start(p);
					return J.O("ok", true);
				}
				case "/mimic/gallery/open":
				{
					string f = Gallery.PathOf(Id(body));
					if (!File.Exists(f) || !Gallery.IsInsideShots(f)) throw new ApiException("Esta imagem não está neste PC.", 404);
					ProcessStartInfo p = new ProcessStartInfo(f);
					p.UseShellExecute = true;
					Process.Start(p);
					return J.O("ok", true);
				}
				case "/mimic/gallery/copy":
				{
					byte[] data = Gallery.Image(ctx, "full", Id(body));
					if (data == null) throw new ApiException("Imagem indisponível.", 404);
					Program.OnUi(delegate
					{
						try { using (MemoryStream ms = new MemoryStream(data)) using (System.Drawing.Image img = System.Drawing.Image.FromStream(ms)) System.Windows.Forms.Clipboard.SetImage(img); }
						catch (Exception ex) { CloudLog.Warn("Copiar imagem: " + ex.Message); }
					});
					return J.O("ok", true);
				}
				case "/mimic/gallery/settings":
					return J.O("ok", true, "settings", Screenshots.ApplySettings(body));
				case "/mimic/archive-shots/list":
					return ArchiveShots.List();
				case "/mimic/archive-shots/start":
					return ArchiveShots.Start(Util.S(body, "url"));
				case "/mimic/archive-shots/status":
					return ArchiveShots.Status(Util.S(body, "url"));
				case "/mimic/archive-shots/reveal":
					ArchiveShots.Reveal(Util.S(body, "url"));
					return J.O("ok", true);
				case "/mimic/library/sync":
					if (ctx.IsGuest) return J.O("guest", true);
					return LibrarySync.Sync(ctx, body);
				case "/mimic/conflicts":
					return J.O("items", ctx.Db.All("sync_conflicts").Select(kv => (object)kv.Value).ToList());
				case "/mimic/notifications/list":
					return J.O("items", MimicNotify.List());
				case "/mimic/notifications/dismiss":
					MimicNotify.Dismiss(Util.S(body, "group"));
					return J.O("ok", true);
				case "/mimic/legacy/add-folder":
				{
					string f = Util.S(body, "folder");
					if (!Directory.Exists(Path.Combine(f, "Arcade Hub", "saves"))) throw new ApiException("Essa pasta não tem a pasta \"Arcade Hub\\saves\" da versão antiga.", 400);
					Dictionary<string, object> l = Util.ReadJsonObject(Path.Combine(Store.Dir, "legacy-folders.json"));
					l[CloudHash.Sha256(System.Text.Encoding.UTF8.GetBytes(f.ToLowerInvariant())).Substring(0, 12)] = Path.GetFullPath(f);
					Util.AtomicWrite(Path.Combine(Store.Dir, "legacy-folders.json"), J.Str(l));
					return J.O("ok", true, "legacy", LegacyInfo());
				}
				case "/mimic/legacy/import-all":
				{
					if (ctx.IsGuest) throw new ApiException("Entre com uma conta para importar para a nuvem.", 400);
					int n = 0;
					foreach (KeyValuePair<string, object> kv in Util.ReadJsonObject(Path.Combine(Store.Dir, "save-context.json")))
					{
						if (!Util.ValidId(kv.Key)) continue;
						string key = SaveSync.CloudKey(kv.Key, Util.S(Util.Dict(kv.Value), "game"));
						ctx.Db.SetMeta("legacy_checked:" + key, "");
						SaveSync.QueueLegacyIfAny(ctx, kv.Key, key);
						n++;
					}
					return J.O("ok", true, "games", n);
				}
			}
			return null;
		}

		private static string Id(Dictionary<string, object> body)
		{
			string id = Util.S(body, "id");
			if (!Gallery.ValidId(id)) throw new ApiException("Imagem inválida.", 400);
			return id;
		}

		private static List<string> Ids(Dictionary<string, object> body)
		{
			List<string> l = Util.List(body.ContainsKey("ids") ? body["ids"] : null).Select(x => (x ?? "").ToString()).Where(Gallery.ValidId).Distinct().Take(500).ToList();
			if (l.Count == 0) throw new ApiException("Nenhuma imagem selecionada.", 400);
			return l;
		}

		private static Dictionary<string, object> GalleryList(AccountContext ctx, Dictionary<string, object> body)
		{
			IEnumerable<Dictionary<string, object>> items = Gallery.List(ctx);
			string game = Util.S(body, "game"), q = Util.S(body, "q").Trim().ToLowerInvariant(), source = Util.S(body, "source");
			List<object> games = items.GroupBy(x => Util.S(x, "game_key")).Select(g => (object)J.O("key", g.Key, "title", Util.S(g.First(), "game_title"), "count", g.Count())).ToList();
			if (game.Length > 0) items = items.Where(x => Util.S(x, "game_key") == game);
			if (q.Length > 0) items = items.Where(x => Util.S(x, "game_title").ToLowerInvariant().Contains(q) || Util.S(x, "captured_at").Contains(q));
			if (Util.B(body, "favorites")) items = items.Where(x => Util.B(x, "favorite"));
			if (source == "local") items = items.Where(x => Util.B(x, "local"));
			else if (source == "cloud") items = items.Where(x => Util.B(x, "remote") && !Util.B(x, "local"));
			items = Util.S(body, "sort") == "old" ? items.OrderBy(x => Util.S(x, "captured_at")) : items.OrderByDescending(x => Util.S(x, "captured_at"));
			List<object> list = items.Select(x =>
			{
				Dictionary<string, object> o = new Dictionary<string, object>(x);
				o.Remove("local_path");   // a interface não precisa do caminho completo
				return (object)o;
			}).ToList();
			return J.O("items", list, "games", games, "settings", Screenshots.Settings(), "guest", ctx.IsGuest, "autoUpload", !ctx.IsGuest && ctx.Pref("autoScreenshots"));
		}

		private static readonly string[] BoolPrefs = new string[] { "autoSaves", "syncBeforeLaunch", "syncAfterExit", "autoScreenshots", "syncLibrary", "syncPlaytime", "syncFavorites", "syncCollections", "syncSettings" };

		public static Dictionary<string, object> SetPrefs(AccountContext ctx, Dictionary<string, object> body)
		{
			Dictionary<string, object> ch = new Dictionary<string, object>();
			foreach (string k in BoolPrefs) if (body.ContainsKey(k)) ch[k] = Util.B(body, k);
			if (body.ContainsKey("retention"))
			{
				int r = J.I(body, "retention", 3);
				if (r < 1 || r > 20) throw new ApiException("Retenção entre 1 e 20 versões.", 400);
				ch["retention"] = r;
			}
			if (body.ContainsKey("conflictMode"))
			{
				string m = Util.S(body, "conflictMode");
				if (m != "ask" && m != "keep_both") throw new ApiException("Modo de conflito inválido.", 400);
				ch["conflictMode"] = m;
			}
			if (ch.Count > 0) ctx.Db.Patch("preferences", "cloud", ch);
			return ctx.Prefs();
		}

		// ---------------------------------------------------------------- armazenamento

		private static Dictionary<string, object> Storage(AccountContext ctx)
		{
			List<object> saves = new List<object>();
			long savesBytes = 0;
			foreach (KeyValuePair<string, Dictionary<string, object>> kv in ctx.Db.All("save_state"))
			{
				if (Util.S(kv.Value, "base_version").Length == 0) continue;
				long size = J.L(kv.Value, "size");
				int versions = J.I(kv.Value, "versions", 1);
				savesBytes += size * versions;
				saves.Add(J.O("key", kv.Key, "gameId", Util.S(kv.Value, "game_id"), "title", Util.S(kv.Value, "title"), "versions", versions, "approxBytes", size * versions, "lastSync", Util.S(kv.Value, "last_sync_at")));
			}
			long shotBytes = 0; int shots = 0;
			foreach (Dictionary<string, object> it in Gallery.List(ctx).Where(x => Util.B(x, "remote"))) { shots++; shotBytes += J.L(it, "size"); }
			CloudStorageInfo q = Quota(ctx, true);
			return J.O("quota", q == null ? null : (object)J.O("available", q.Available, "total", q.Total, "used", q.Used, "free", q.Free),
				"saves", saves.OrderByDescending(x => J.L(Util.Dict(x), "approxBytes")).ToList(), "savesBytes", savesBytes, "screenshots", shots, "screenshotBytes", shotBytes,
				"retention", ctx.Retention);
		}

		// ---------------------------------------------------------------- exportar dados

		public static string Export(AccountContext ctx)
		{
			string dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			string file = Path.Combine(dir, "mimic-exportacao-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
			using (ZipArchive z = ZipFile.Open(file + ".tmp", ZipArchiveMode.Create))
			{
				string db = Path.Combine(ctx.Dir, "db");
				if (Directory.Exists(db)) foreach (string f in Directory.GetFiles(db, "*.json")) z.CreateEntryFromFile(f, "conta/" + Path.GetFileName(f));
				foreach (string f in new string[] { Path.Combine(Store.Dir, "playtime.json"), Path.Combine(Store.Dir, "gallery", "index.json") })
				{
					if (File.Exists(f)) z.CreateEntryFromFile(f, "local/" + Path.GetFileName(f));
				}
				foreach (string k in new string[] { "arcade_favorites", "arcade_collections" })
				{
					string f = Path.Combine(Store.Dir, "store", k + ".json");
					if (File.Exists(f)) z.CreateEntryFromFile(f, "biblioteca/" + k + ".json");
				}
				string saves = Path.Combine(Store.Dir, "save-backups");
				if (Directory.Exists(saves))
				{
					foreach (string f in Directory.GetFiles(saves, "*.zip", SearchOption.AllDirectories))
					{
						z.CreateEntryFromFile(f, "saves/" + f.Substring(saves.Length + 1).Replace('\\', '/'), CompressionLevel.NoCompression);
					}
				}
				ZipArchiveEntry readme = z.CreateEntry("LEIA-ME.txt");
				using (StreamWriter w = new StreamWriter(readme.Open()))
				{
					w.WriteLine("Exportação dos seus dados do mimic (" + DateTime.Now.ToString("g") + ").");
					w.WriteLine("conta/: perfil, preferências, estado de sincronização e histórico (sem senhas nem tokens).");
					w.WriteLine("saves/: todos os backups de save deste PC (pacotes .zip do mimic).");
					w.WriteLine("Screenshots ficam em: " + Screenshots.Root);
				}
			}
			File.Move(file + ".tmp", file);
			return file;
		}

		// ---------------------------------------------------------------- arquitetura antiga

		public static object LegacyInfo()
		{
			string tf = Path.Combine(Store.Dir, "cloud", "token.bin");
			List<string> folders;
			try { folders = SaveSync.LegacyFolders(); } catch { folders = new List<string>(); }
			int count = 0;
			foreach (string f in folders)
			{
				string d = Path.Combine(f, "Arcade Hub", "saves");
				try { if (Directory.Exists(d)) count += Directory.GetFiles(d, "*.zip", SearchOption.AllDirectories).Length; } catch { }
			}
			return J.O("oldConnection", File.Exists(tf), "folders", folders, "folderCopies", count,
				"oldState", File.Exists(Path.Combine(Store.Dir, "cloud", "state.json")));
		}
	}
}
