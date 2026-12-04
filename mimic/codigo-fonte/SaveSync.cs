// mimic — Mimic Game Saves na nuvem: versões imutáveis + manifesto, comparação de três vias e conflitos sem perda.
//
// Na nuvem (por jogo):  Saves/<chave>/manifest.json            -> aponta a versão atual e lista as versões
//                       Saves/<chave>/versions/<versão>.zip    -> pacotes do mimic (nunca sobrescritos)
// Ordem segura de gravação: envia a versão nova -> confere o hash -> confere se o manifesto não mudou ->
// grava o manifesto -> só então limpa versões antigas. Um envio interrompido nunca substitui a única cópia válida.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class SaveSync
	{
		public const long MaxZip = 99614720L;   // 95 MB; acima disso o save fica só neste PC

		public static void Register()
		{
			SyncQueue.Register("save.upload", HandleUpload);
			SyncQueue.Register("save.legacy", HandleLegacy);
		}

		// ---------------------------------------------------------------- chaves e caminhos

		// Chave antiga (versões anteriores do mimic) — usada para importar o que já estava na nuvem.
		public static string LegacyKey(string gameId)
		{
			if (Regex.IsMatch(gameId ?? "", "^[A-Za-z0-9_\\-.]{1,80}$")) return gameId;
			string s = CloudPaths.Slug(gameId, 60);
			return s + "-" + SaveSet.ShaBytes(Encoding.UTF8.GetBytes(gameId ?? "")).Substring(0, 10);
		}

		// Chave portável: o mesmo jogo em pastas diferentes de dois PCs tem a mesma chave.
		// Jogos de emulador usam sistema + nome exato do arquivo (que já distingue região/revisão/edição);
		// ports e jogos de loja já têm ids portáveis.
		public static string CloudKey(string gameId, string gamePath)
		{
			// lib_ (pasta escaneada) e local_ (arquivo avulso) têm o hash do caminho no id: trocamos por sistema + nome do arquivo
			Match m = Regex.Match(gameId ?? "", "^(?:lib|local)_([a-z0-9]{1,24})_");
			string file = string.IsNullOrEmpty(gamePath) ? "" : Path.GetFileName(gamePath);
			if (m.Success && file.Length > 0)
			{
				string sys = m.Groups[1].Value;
				string h = CloudHash.Sha256(Encoding.UTF8.GetBytes(sys + "|" + file.ToLowerInvariant())).Substring(0, 10);
				return "rom-" + sys + "-" + CloudPaths.Slug(Path.GetFileNameWithoutExtension(file), 60) + "-" + h;
			}
			string k = LegacyKey(gameId);
			return Regex.IsMatch(k, "^[A-Za-z0-9_\\-.]{1,120}$") && k != "." && k != ".." ? k : CloudPaths.Slug(k, 100);
		}

		public static string KeyFor(string gameId)
		{
			string path = "";
			Dictionary<string, object> raw = Util.ReadJsonObject(Path.Combine(Store.Dir, "save-context.json"));
			if (raw.ContainsKey(gameId)) path = Util.S(Util.Dict(raw[gameId]), "game");
			return CloudKey(gameId, path);
		}

		private static string Folder(string key) { return "Saves/" + key; }
		public static string ManifestPath(string key) { return Folder(key) + "/manifest.json"; }
		public static string VersionPath(string key, string version) { return Folder(key) + "/versions/" + version + ".zip"; }

		public static string NewVersionId(string fp)
		{
			string f = (fp ?? "").Length >= 10 ? fp.Substring(0, 10) : CloudHash.Random(6).ToLowerInvariant();
			return "v" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" + Regex.Replace(f, "[^a-z0-9]", "x") + "-" + Device.Id.Substring(0, 6);
		}

		// ---------------------------------------------------------------- manifesto

		public class Remote
		{
			public Dictionary<string, object> Data;   // null = não existe na nuvem
			public CloudFile File;
			public List<Dictionary<string, object>> Versions { get { return Data == null ? new List<Dictionary<string, object>>() : Util.List(Data.ContainsKey("versions") ? Data["versions"] : null).Select(Util.Dict).ToList(); } }
			public string Current { get { return Data == null ? "" : Util.S(Data, "current_version"); } }
			public Dictionary<string, object> CurrentEntry { get { string c = Current; return Versions.FirstOrDefault(v => Util.S(v, "id") == c); } }
			public string CurrentFp { get { Dictionary<string, object> e = CurrentEntry; return e == null ? "" : Util.S(e, "fingerprint"); } }
		}

		public static Remote ReadRemote(AccountContext ctx, string key)
		{
			Remote r = new Remote();
			r.File = ctx.Cloud.GetFileMetadata(ManifestPath(key));
			if (r.File == null)
			{
				// manifesto apagado (ex.: pelo site do OneDrive) mas versões ainda lá: reconstrói em vez de dar o save por perdido
				r.Data = Rebuild(ctx, key);
				return r;
			}
			Dictionary<string, object> d;
			try
			{
				d = J.Parse(ctx.Cloud.DownloadFile(ManifestPath(key), 4 * 1024 * 1024));
			}
			catch (CloudException ex)
			{
				if (ex.Kind == CloudErrorKind.NotFound) { r.File = null; return r; }
				if (ex.Kind != CloudErrorKind.Integrity) throw;
				d = null;
			}
			if (d == null || J.I(d, "schema_version", 0) < 1 || Util.S(d, "current_version").Length == 0)
			{
				// manifesto apagado/alterado à mão: reconstrói a partir das versões que ainda existem
				d = Rebuild(ctx, key);
			}
			r.Data = d;
			return r;
		}

		private static Dictionary<string, object> Rebuild(AccountContext ctx, string key)
		{
			List<object> versions = new List<object>();
			foreach (CloudFile f in ctx.Cloud.ListFiles(Folder(key) + "/versions").OrderBy(x => x.Path))
			{
				string id = Path.GetFileNameWithoutExtension(CloudPaths.Name(f.Path));
				if (!Regex.IsMatch(id, "^v\\d{17}-[a-z0-9]{6,10}-[0-9a-f]{6}$")) continue;
				versions.Add(J.O("id", id, "size_bytes", f.Size, "sha256", "", "fingerprint", id.Split('-')[1], "created_at", f.ModifiedUtc.ToString("o"), "device_id", id.Split('-')[2], "device_name", "", "label", "recuperado"));
			}
			if (versions.Count == 0) return null;
			CloudLog.Warn("Manifesto de " + key + " estava ilegível; reconstruído com " + versions.Count + " versão(ões).");
			return J.O("schema_version", 1, "game_key", key, "current_version", Util.S(Util.Dict(versions.Last()), "id"), "versions", versions, "rebuilt", true, "updated_at", J.Now());
		}

		// ---------------------------------------------------------------- estado local por conta

		public static Dictionary<string, object> State(AccountContext ctx, string key)
		{
			return ctx.Db.Get("save_state", key) ?? new Dictionary<string, object>();
		}

		// Base da comparação: a última versão sincronizada (ou, logo após a migração, a da versão antiga do mimic).
		public static string BaseFp(Dictionary<string, object> st)
		{
			string b = Util.S(st, "base_fp");
			return b.Length > 0 ? b : Util.S(st, "legacy_fp");
		}

		private static void SetState(AccountContext ctx, string key, params object[] kv)
		{
			ctx.Db.Patch("save_state", key, J.O(kv));
		}

		public static void MarkSynced(AccountContext ctx, string key, string fp, string version)
		{
			if (ctx == null || ctx.IsGuest || string.IsNullOrEmpty(fp)) return;
			SetState(ctx, key, "base_fp", fp, "base_version", version ?? "", "last_sync_at", J.Now(), "status", "synced", "error", "");
		}

		// ---------------------------------------------------------------- envio

		// Chamado pelos backups automáticos (depois da partida / manual).
		public static void QueueUpload(string gameId, string zipPath)
		{
			AccountContext ctx = MimicAccounts.Active;
			if (ctx.IsGuest || !ctx.Pref("autoSaves") || !ctx.Pref("syncAfterExit")) return;
			if (Disabled(ctx, gameId)) return;
			string key = KeyFor(gameId);
			SetState(ctx, key, "status", "pending", "game_id", gameId);
			MimicCloud.QueueFor(ctx).Enqueue("save.upload", "save|" + key, J.O("gameId", gameId, "key", key, "zip", Path.GetFileName(zipPath)));
		}

		public static bool Disabled(AccountContext ctx, string gameId)
		{
			Dictionary<string, object> p = ctx.Db.Get("preferences", "game:" + gameId);
			return p != null && Util.S(p, "cloud") == "off";
		}

		private static void HandleUpload(AccountContext ctx, Dictionary<string, object> p)
		{
			string gameId = Util.S(p, "gameId"), key = Util.S(p, "key"), zip = Util.S(p, "zip");
			string path;
			try { path = SaveBackups.ZipPath(gameId, zip); }
			catch (ApiException)
			{
				// o backup foi girado; usa o mais novo que exista
				Dictionary<string, object> newest = SaveBackups.List(gameId).Select(Util.Dict).FirstOrDefault(b => Util.B(b, "portable"));
				if (newest == null) return;
				path = SaveBackups.ZipPath(gameId, Util.S(newest, "file"));
			}
			Dictionary<string, object> r = UploadSnapshot(ctx, gameId, key, path, false, "", "partida", Util.S(p, "title"));
			string res = Util.S(r, "result");
			if (res == "uploaded") MimicNotify.Add("save-ok", "Cloud save sincronizado", Util.S(r, "title").Length > 0 ? Util.S(r, "title") : gameId, "success", "");
		}

		// force: usado ao resolver conflito com "manter o deste PC". protect: versão da nuvem a proteger da limpeza.
		public static Dictionary<string, object> UploadSnapshot(AccountContext ctx, string gameId, string key, string zipPath, bool force, string protect, string label, string title)
		{
			Dictionary<string, object> zman = SaveSet.ReadManifest(zipPath);
			if (zman == null) return J.O("result", "skipped", "reason", "pacote antigo, sem índice");
			foreach (Dictionary<string, object> f in Util.List(zman.ContainsKey("files") ? zman["files"] : null).Select(Util.Dict))
			{
				SaveSet.Entry e = new SaveSet.Entry();
				e.rel = Util.S(f, "rel");
				e.size = J.L(f, "size");
				if (!SaveSet.IsCloudSafe(e)) return J.O("result", "skipped", "reason", "o pacote tem arquivos que não são saves (" + e.rel + ")");
			}
			byte[] bytes = File.ReadAllBytes(zipPath);
			if (bytes.LongLength > MaxZip)
			{
				SetState(ctx, key, "status", "local_only", "error", "save maior que 95 MB");
				return J.O("result", "skipped", "reason", "maior que 95 MB: fica só neste PC");
			}
			string fp = Util.S(zman, "fingerprint");
			string sha = CloudHash.Sha256(bytes);
			Dictionary<string, object> st = State(ctx, key);
			if (!force && ctx.Db.Get("sync_conflicts", key) != null)
			{
				return J.O("result", "conflict");
			}
			for (int round = 0; round < 3; round++)
			{
				Remote rm = ReadRemote(ctx, key);
				string baseFp = BaseFp(st);
				if (rm.Data != null)
				{
					if (rm.CurrentFp == fp)
					{
						MarkSynced(ctx, key, fp, rm.Current);
						return J.O("result", "already", "version", rm.Current);
					}
					if (!force && rm.CurrentFp != baseFp)
					{
						RecordConflict(ctx, gameId, key, zipPath, fp, rm, title);
						return J.O("result", "conflict");
					}
				}
				// 1) versão imutável
				string vid = NewVersionId(fp);
				string vpath = VersionPath(key, vid);
				CloudFile up = ctx.Cloud.UploadFile(vpath, bytes, "application/zip");
				// 2) integridade
				if (!ctx.Cloud.VerifyFile(up, bytes))
				{
					try { ctx.Cloud.DeleteFile(vpath); } catch { }
					throw new CloudException(CloudErrorKind.Integrity, "O envio chegou diferente na nuvem; vou tentar de novo.");
				}
				// 3) manifesto novo (a versão anterior continua listada e guardada)
				List<Dictionary<string, object>> versions = rm.Versions;
				if (!string.IsNullOrEmpty(protect)) foreach (Dictionary<string, object> v in versions) if (Util.S(v, "id") == protect) v["protected"] = true;
				versions.Add(J.O("id", vid, "sha256", sha, "size_bytes", bytes.LongLength, "fingerprint", fp, "device_id", Device.Id, "device_name", Device.Name,
					"created_at", J.Now(), "parent", rm.Current, "label", label ?? "", "playtime_seconds", Math.Round(Playtime.SecondsOf(gameId)), "protected", false));
				List<string> drop;
				List<Dictionary<string, object>> kept = Retain(versions, vid, ctx.Retention, out drop);
				Dictionary<string, object> man = J.O("schema_version", 1, "game_id", gameId, "game_key", key, "title", title ?? (rm.Data == null ? "" : Util.S(rm.Data, "title")),
					"current_version", vid, "previous_version", rm.Current, "device_id", Device.Id, "updated_at", J.Now(), "sha256", sha, "size_bytes", bytes.LongLength,
					"versions", kept.Cast<object>().ToList());
				try
				{
					// 4) só grava se ninguém mudou o manifesto enquanto enviávamos
					if (rm.File == null)
					{
						ctx.Cloud.UploadFile(ManifestPath(key), J.Bytes(man), "application/json");
					}
					else if (ctx.Cloud.SupportsConditionalWrite)
					{
						ctx.Cloud.UpdateFile(ManifestPath(key), J.Bytes(man), "application/json", rm.File.ETag);
					}
					else
					{
						CloudFile now = ctx.Cloud.GetFileMetadata(ManifestPath(key));
						if (now == null || now.ETag != rm.File.ETag) throw new CloudException(CloudErrorKind.Conflict, "manifesto mudou", 412);
						ctx.Cloud.UpdateFile(ManifestPath(key), J.Bytes(man), "application/json", now.ETag);
					}
				}
				catch (CloudException ex)
				{
					if (ex.Kind != CloudErrorKind.Conflict) throw;   // a versão enviada fica na nuvem e é reaproveitada/limpa depois
					st = State(ctx, key);
					continue;   // outro PC gravou no meio: relê e decide de novo
				}
				MarkSynced(ctx, key, fp, vid);
				SetState(ctx, key, "game_id", gameId, "versions", kept.Count, "size", bytes.LongLength, "title", title ?? "");
				// 5) limpeza (melhor esforço) — nunca toca a versão atual
				foreach (string d in drop) { try { ctx.Cloud.DeleteFile(VersionPath(key, d)); } catch (Exception ex) { CloudLog.Warn("Limpeza de versão antiga: " + ex.Message); } }
				CleanOrphans(ctx, key, kept);
				MimicCloud.QueueFor(ctx).History("save.upload", gameId, "ok", "versão " + vid);
				return J.O("result", "uploaded", "version", vid, "title", title ?? "");
			}
			throw new CloudException(CloudErrorKind.Server, "O manifesto está mudando em outro PC agora; tento de novo em seguida.");
		}

		// Versões enviadas cujo manifesto nunca foi gravado (queda no meio). Só apaga as com mais de um dia,
		// para nunca atrapalhar outro PC que esteja no meio de um envio.
		private static void CleanOrphans(AccountContext ctx, string key, List<Dictionary<string, object>> kept)
		{
			try
			{
				HashSet<string> ids = new HashSet<string>(kept.Select(v => Util.S(v, "id")));
				foreach (CloudFile f in ctx.Cloud.ListFiles(Folder(key) + "/versions"))
				{
					string id = Path.GetFileNameWithoutExtension(CloudPaths.Name(f.Path));
					if (!ids.Contains(id) && f.ModifiedUtc < DateTime.UtcNow.AddDays(-1)) ctx.Cloud.DeleteFile(f.Path);
				}
			}
			catch (Exception ex) { CloudLog.Warn("Limpeza de envios incompletos: " + ex.Message); }
		}

		// Mantém: a atual, as N anteriores mais novas e todas as protegidas.
		public static List<Dictionary<string, object>> Retain(List<Dictionary<string, object>> versions, string current, int keepPrevious, out List<string> dropped)
		{
			dropped = new List<string>();
			List<Dictionary<string, object>> ordered = versions.OrderByDescending(v => Util.S(v, "created_at")).ThenByDescending(v => Util.S(v, "id")).ToList();
			List<Dictionary<string, object>> keep = new List<Dictionary<string, object>>();
			int previous = 0;
			foreach (Dictionary<string, object> v in ordered)
			{
				string id = Util.S(v, "id");
				if (id == current || Util.B(v, "protected")) { keep.Add(v); continue; }
				if (previous < keepPrevious) { keep.Add(v); previous++; continue; }
				dropped.Add(id);
			}
			keep.Reverse();
			return keep;
		}

		// ---------------------------------------------------------------- antes de jogar

		public static Dictionary<string, object> Check(AccountContext ctx, string gameId, string key, string localFp, bool hasLocal, string title)
		{
			Dictionary<string, object> res = J.O("action", "play", "status", "disabled", "key", key);
			if (ctx.IsGuest) return res;
			if (!ctx.Pref("autoSaves") || !ctx.Pref("syncBeforeLaunch") || Disabled(ctx, gameId)) return res;
			Dictionary<string, object> conflict = ctx.Db.Get("sync_conflicts", key);
			Remote rm;
			try
			{
				rm = ReadRemote(ctx, key);
			}
			catch (CloudException ex)
			{
				res["status"] = ex.Kind == CloudErrorKind.Auth ? "auth_required" : "offline";
				res["note"] = "Sem acesso à nuvem agora: jogando com o save deste PC. (" + ex.Message + ")";
				return res;
			}
			Dictionary<string, object> st = State(ctx, key);
			if (rm.Data == null)
			{
				QueueLegacyIfAny(ctx, gameId, key);
				if (Util.S(st, "base_fp").Length > 0)
				{
					res["status"] = "remote_missing";
					res["note"] = "A cópia deste jogo sumiu da nuvem (apagada pelo site do provedor?). O save deste PC sobe de novo depois da partida.";
					SetState(ctx, key, "status", "remote_missing", "base_fp", "", "base_version", "");
				}
				else res["status"] = "no_cloud";
				return res;
			}
			Dictionary<string, object> cur = rm.CurrentEntry ?? new Dictionary<string, object>();
			res["cloud"] = J.O("version", rm.Current, "made", Util.S(cur, "created_at"), "device", Util.S(cur, "device_name"), "size", J.L(cur, "size_bytes"),
				"thisPc", Util.S(cur, "device_id") == Device.Id, "playtime", J.L(cur, "playtime_seconds"), "versions", rm.Versions.Count);
			if (conflict != null)
			{
				res["action"] = "ask";
				res["status"] = "conflict";
				res["conflict"] = conflict;
				return res;
			}
			string curFp = rm.CurrentFp, baseFp = BaseFp(st);
			if (hasLocal && localFp == curFp)
			{
				MarkSynced(ctx, key, localFp, rm.Current);
				res["status"] = "up_to_date";
				return res;
			}
			if (!hasLocal) { res["action"] = "download"; res["status"] = "cloud_newer"; return res; }
			bool localChanged = baseFp.Length == 0 || localFp != baseFp;
			bool remoteChanged = baseFp.Length == 0 || curFp != baseFp;
			if (remoteChanged && !localChanged) { res["action"] = "download"; res["status"] = "cloud_newer"; return res; }
			if (localChanged && !remoteChanged) { res["status"] = "pending"; return res; }
			// os dois lados mudaram desde a última sincronização
			Dictionary<string, object> c = RecordConflict(ctx, gameId, key, "", localFp, rm, title);
			if (Util.S(ctx.Prefs(), "conflictMode") == "keep_both")
			{
				res["autoKeepBoth"] = true;
			}
			res["action"] = "ask";
			res["status"] = "conflict";
			res["conflict"] = c;
			return res;
		}

		private static Dictionary<string, object> RecordConflict(AccountContext ctx, string gameId, string key, string zipPath, string localFp, Remote rm, string title)
		{
			Dictionary<string, object> cur = rm.CurrentEntry ?? new Dictionary<string, object>();
			Dictionary<string, object> old = ctx.Db.Get("sync_conflicts", key);
			Dictionary<string, object> c = J.O("key", key, "gameId", gameId, "title", title ?? Util.S(old, "title"),
				"local_fp", localFp, "local_zip", string.IsNullOrEmpty(zipPath) ? Util.S(old, "local_zip") : Path.GetFileName(zipPath),
				"local_at", string.IsNullOrEmpty(zipPath) ? J.Now() : File.GetLastWriteTimeUtc(zipPath).ToString("o"),
				"local_size", string.IsNullOrEmpty(zipPath) ? 0 : new FileInfo(zipPath).Length,
				"local_playtime", Math.Round(Playtime.SecondsOf(gameId)),
				"remote_version", rm.Current, "remote_fp", rm.CurrentFp, "remote_at", Util.S(cur, "created_at"),
				"remote_device", Util.S(cur, "device_name"), "remote_size", J.L(cur, "size_bytes"), "remote_playtime", J.L(cur, "playtime_seconds"),
				"created_at", old == null ? J.Now() : Util.S(old, "created_at"));
			ctx.Db.Put("sync_conflicts", key, c);
			SetState(ctx, key, "status", "conflict", "game_id", gameId);
			if (old == null)
			{
				MimicNotify.Add("conflict-" + key, "Conflito de save detectado", (title ?? gameId) + ": este PC e a nuvem mudaram. Nenhum dos dois foi apagado — escolha qual usar.", "critical", "conflicts");
				MimicCloud.QueueFor(ctx).History("save.conflict", gameId, "conflito", "local e nuvem mudaram");
			}
			return c;
		}

		// ---------------------------------------------------------------- baixar / restaurar

		// Baixa uma versão para os backups locais e confere o SHA-256 do manifesto. Retorna o nome do zip.
		public static string Download(AccountContext ctx, string gameId, string key, string version, string label)
		{
			Remote rm = ReadRemote(ctx, key);
			if (rm.Data == null) throw new ApiException("Este jogo não tem save na nuvem.", 404);
			string vid = string.IsNullOrEmpty(version) ? rm.Current : version;
			Dictionary<string, object> v = rm.Versions.FirstOrDefault(x => Util.S(x, "id") == vid);
			if (v == null || !Regex.IsMatch(vid, "^v\\d{17}-[a-z0-9]{6,10}-[0-9a-f]{6}$")) throw new ApiException("Essa versão não está mais na nuvem.", 404);
			long size = J.L(v, "size_bytes");
			byte[] data = ctx.Cloud.DownloadFile(VersionPath(key, vid), Math.Min(MaxZip, size > 0 ? size + 1 : MaxZip) + 1);
			string sha = Util.S(v, "sha256");
			if (sha.Length == 64 && CloudHash.Sha256(data) != sha)
			{
				throw new CloudException(CloudErrorKind.Integrity, "A cópia da nuvem está corrompida (o hash não confere). Nada foi alterado; tente uma versão anterior.");
			}
			string dir = SaveBackups.FolderOf(gameId);
			string name = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + (string.IsNullOrEmpty(label) ? "nuvem" : label) + "-" + CloudPaths.Slug(Util.S(v, "device_name"), 20) + ".zip";
			string target = Path.Combine(dir, name);
			for (int i = 2; File.Exists(target); i++) target = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + "-" + i + ".zip");
			string tmp = target + ".tmp";
			File.WriteAllBytes(tmp, data);
			try
			{
				if (!ZipUtil.LooksLikeZip(tmp) || SaveSet.ReadManifest(tmp) == null) throw new CloudException(CloudErrorKind.Integrity, "A cópia da nuvem não é um pacote de save do mimic.");
				File.Move(tmp, target);
			}
			catch (InvalidDataException)
			{
				throw new CloudException(CloudErrorKind.Integrity, "A cópia da nuvem está danificada.");
			}
			finally
			{
				try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
			}
			return Path.GetFileName(target);
		}

		public static Dictionary<string, object> RestoreFromCloud(AccountContext ctx, string gameId, string key, string version, List<string> currentFiles, List<string> roots)
		{
			if (Playtime.IsRunning(gameId)) throw new ApiException("Feche o jogo antes de restaurar o save.", 409);
			string zip = Download(ctx, gameId, key, version, "nuvem");
			Dictionary<string, object> r = SaveBackups.SafeRestore(gameId, zip, currentFiles, roots);
			Dictionary<string, object> zm = SaveSet.ReadManifest(SaveBackups.ZipPath(gameId, zip));
			Remote rm = ReadRemote(ctx, key);
			string vid = string.IsNullOrEmpty(version) ? rm.Current : version;
			// só vira "base" se for a versão atual; restaurar uma antiga deixa o save local "mais novo" que a nuvem
			if (vid == rm.Current) MarkSynced(ctx, key, Util.S(zm, "fingerprint"), vid);
			MimicCloud.QueueFor(ctx).History("save.restore", gameId, "ok", "versão " + vid);
			r["file"] = zip;
			return r;
		}

		// ---------------------------------------------------------------- conflitos

		public static Dictionary<string, object> Resolve(AccountContext ctx, string gameId, string key, string choice, List<string> files, List<string> roots, string title)
		{
			Dictionary<string, object> c = ctx.Db.Get("sync_conflicts", key);
			if (choice == "later") return J.O("ok", true, "result", "later");
			Remote rm = ReadRemote(ctx, key);
			string remoteVersion = c != null ? Util.S(c, "remote_version") : rm.Current;
			if (Playtime.IsRunning(gameId)) throw new ApiException("Feche o jogo antes de resolver o conflito.", 409);
			Dictionary<string, object> result = J.O("ok", true, "result", choice);
			if (choice == "keep_cloud")
			{
				// guarda o save deste PC como backup protegido, depois coloca o da nuvem no lugar
				if (files.Count > 0) SaveBackups.Backup(gameId, files, "conflito");
				Dictionary<string, object> r = RestoreFromCloud(ctx, gameId, key, remoteVersion, files, roots);
				result["restored"] = r["restored"];
			}
			else if (choice == "keep_local" || choice == "keep_both")
			{
				if (choice == "keep_both" && rm.Data != null)
				{
					// a versão da nuvem também fica num backup local protegido (não é aplicada)
					Download(ctx, gameId, key, remoteVersion, "conflito");
				}
				if (files.Count == 0) throw new ApiException("Não há save neste PC para manter.", 400);
				string zip = SaveBackups.Backup(gameId, files, "conflito");
				if (zip.Length == 0) throw new ApiException("Não consegui empacotar o save deste PC.", 400);
				ctx.Db.Delete("sync_conflicts", key);
				Dictionary<string, object> up = UploadSnapshot(ctx, gameId, key, SaveBackups.ZipPath(gameId, zip), true, remoteVersion, "conflito-local", title);
				result["upload"] = up;
			}
			else throw new ApiException("Escolha inválida.", 400);
			ctx.Db.Delete("sync_conflicts", key);
			MimicNotify.Dismiss("conflict-" + key);
			MimicCloud.QueueFor(ctx).History("save.resolve", gameId, choice, "conflito resolvido");
			return result;
		}

		// ---------------------------------------------------------------- histórico para a interface

		public static Dictionary<string, object> History(AccountContext ctx, string gameId, string key)
		{
			Dictionary<string, object> st = State(ctx, key);
			Dictionary<string, object> res = J.O("key", key, "state", st, "conflict", ctx.Db.Get("sync_conflicts", key), "enabled", !Disabled(ctx, gameId));
			if (ctx.IsGuest) { res["cloud"] = null; return res; }
			try
			{
				Remote rm = ReadRemote(ctx, key);
				res["cloud"] = rm.Data == null ? null : (object)J.O("current", rm.Current, "versions", rm.Versions.OrderByDescending(v => Util.S(v, "created_at")).Cast<object>().ToList());
			}
			catch (CloudException ex)
			{
				res["cloudError"] = ex.Message;
			}
			return res;
		}

		// ---------------------------------------------------------------- importação da arquitetura antiga

		// Lista o que ficou nos formatos antigos (API antiga e "modo pasta") sem mexer em nada lá.
		public static void QueueLegacyIfAny(AccountContext ctx, string gameId, string key)
		{
			if (ctx.Db.Meta("legacy_checked:" + key) == "1") return;
			MimicCloud.QueueFor(ctx).Enqueue("save.legacy", "legacy|" + key, J.O("gameId", gameId, "key", key));
		}

		private static void HandleLegacy(AccountContext ctx, Dictionary<string, object> p)
		{
			ImportLegacy(ctx, Util.S(p, "gameId"), Util.S(p, "key"));
		}

		// Fontes antigas: (1) arquivos da API antiga na mesma conta; (2) pasta do "modo pasta" (Google Drive/OneDrive para PC).
		public static int ImportLegacy(AccountContext ctx, string gameId, string key)
		{
			string lk = LegacyKey(gameId);
			List<KeyValuePair<string, Func<byte[]>>> items = new List<KeyValuePair<string, Func<byte[]>>>();
			GoogleDriveProvider g = ctx.Cloud as GoogleDriveProvider;
			OneDriveProvider o = ctx.Cloud as OneDriveProvider;
			if (g != null)
			{
				foreach (KeyValuePair<CloudFile, string> it in g.LegacySaves().Where(x => x.Value == lk))
				{
					string id = it.Key.RemoteId;
					items.Add(new KeyValuePair<string, Func<byte[]>>(it.Key.Path, () => g.DownloadById(id, MaxZip + 1)));
				}
			}
			else if (o != null)
			{
				foreach (KeyValuePair<CloudFile, string> it in o.LegacySaves().Where(x => x.Value == lk))
				{
					string path = it.Key.Path;
					items.Add(new KeyValuePair<string, Func<byte[]>>(CloudPaths.Name(path), () => o.DownloadFile(path, MaxZip + 1)));
				}
			}
			foreach (string folder in LegacyFolders())
			{
				string dir = Path.Combine(folder, "Arcade Hub", "saves", lk);
				if (!Directory.Exists(dir)) continue;
				foreach (string f in Directory.GetFiles(dir, "*.zip"))
				{
					string file = f;
					items.Add(new KeyValuePair<string, Func<byte[]>>(Path.GetFileName(f), () => File.ReadAllBytes(file)));
				}
			}
			int imported = 0;
			foreach (KeyValuePair<string, Func<byte[]>> it in items.Where(x => Regex.IsMatch(x.Key, "^\\d{14}__[0-9a-f]{16}__")).OrderBy(x => x.Key))
			{
				try
				{
					byte[] data = it.Value();
					if (data.LongLength > MaxZip) continue;
					string dir = SaveBackups.FolderOf(gameId);
					string target = Path.Combine(dir, it.Key.Substring(0, 8) + "-" + it.Key.Substring(8, 6) + "-importado.zip");
					if (!File.Exists(target))
					{
						File.WriteAllBytes(target + ".tmp", data);
						if (!ZipUtil.LooksLikeZip(target + ".tmp") || SaveSet.ReadManifest(target + ".tmp") == null) { File.Delete(target + ".tmp"); continue; }
						File.Move(target + ".tmp", target);
					}
					Dictionary<string, object> r = UploadSnapshot(ctx, gameId, key, target, true, "", "importado", "");
					if (Util.S(r, "result") == "uploaded" || Util.S(r, "result") == "already") imported++;
				}
				catch (CloudException) { throw; }
				catch (Exception ex) { CloudLog.Warn("Importar save antigo " + it.Key + ": " + ex.Message); }
			}
			ctx.Db.SetMeta("legacy_checked:" + key, "1");
			if (imported > 0) MimicCloud.QueueFor(ctx).History("save.legacy", gameId, "ok", imported + " cópia(s) antiga(s) importada(s)");
			return imported;
		}

		// Pastas do antigo "modo pasta": só a que o próprio mimic tinha guardado (o arquivo antigo da nuvem),
		// mais as que o jogador indicar. Nada é apagado nelas.
		public static Func<List<string>> LegacyFolders = delegate
		{
			List<string> l = new List<string>();
			try
			{
				string tf = Path.Combine(Store.Dir, "cloud", "token.bin");
				if (File.Exists(tf))
				{
					byte[] raw = System.Security.Cryptography.ProtectedData.Unprotect(File.ReadAllBytes(tf), Encoding.UTF8.GetBytes("ArcadeHub.Cloud"), System.Security.Cryptography.DataProtectionScope.CurrentUser);
					Dictionary<string, object> d = J.Parse(raw);
					if (Util.S(d, "mode") == "folder" && Directory.Exists(Util.S(d, "path"))) l.Add(Util.S(d, "path"));
				}
			}
			catch { }
			foreach (KeyValuePair<string, object> kv in Util.ReadJsonObject(Path.Combine(Store.Dir, "legacy-folders.json")))
			{
				string p = (kv.Value ?? "").ToString();
				if (Directory.Exists(p) && !l.Contains(p, StringComparer.OrdinalIgnoreCase)) l.Add(p);
			}
			return l;
		};

		// Estado antigo ("já sincronizado" por jogo) vira a base da comparação de três vias.
		public static int ImportLegacyState(AccountContext ctx)
		{
			if (ctx.IsGuest || ctx.Db.Meta("legacy_state_imported") == "1") return 0;
			int n = 0;
			Dictionary<string, object> old = Util.ReadJsonObject(Path.Combine(Store.Dir, "cloud", "state.json"));
			Dictionary<string, object> ctxFile = Util.ReadJsonObject(Path.Combine(Store.Dir, "save-context.json"));
			foreach (KeyValuePair<string, object> kv in old)
			{
				if (!Util.ValidId(kv.Key)) continue;
				string path = ctxFile.ContainsKey(kv.Key) ? Util.S(Util.Dict(ctxFile[kv.Key]), "game") : "";
				string key = CloudKey(kv.Key, path);
				if (State(ctx, key).ContainsKey("base_fp")) continue;
				string fp = Util.S(Util.Dict(kv.Value), "fp");
				if (fp.Length == 64) { SetState(ctx, key, "legacy_fp", fp, "game_id", kv.Key); n++; }
			}
			ctx.Db.SetMeta("legacy_state_imported", "1");
			return n;
		}
	}
}
