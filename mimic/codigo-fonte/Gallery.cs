// mimic — Mimic Gallery: screenshots capturados no mimic, organizados por jogo e sincronizados com a conta.
// Local:  Imagens\ArcadeHub\<jogo>\*.png|jpg  + índice e miniaturas em <dados>\gallery
// Nuvem:  Screenshots/<jogo>/<id>.<ext>, Screenshots/<jogo>/thumbs/<id>.jpg e um índice por dispositivo
//         (Screenshots/_index/<dispositivo>.json) — cada PC só escreve o próprio índice, então não há conflito.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class Gallery
	{
		private static readonly object gate = new object();
		public static string DirOverride;
		public static string Dir { get { return DirOverride ?? Path.Combine(Store.Dir, "gallery"); } }
		private static string IndexFile { get { return Path.Combine(Dir, "index.json"); } }
		private static string ThumbDir { get { return Path.Combine(Dir, "thumbs"); } }
		public const long MaxImage = 64L * 1024 * 1024;

		public static void Register()
		{
			SyncQueue.Register("shot.upload", HandleUpload);
			SyncQueue.Register("shot.index", HandleIndex);
			SyncQueue.Register("shot.delete", HandleDelete);
		}

		public static bool ValidId(string id) { return Regex.IsMatch(id ?? "", "^\\d{8}-\\d{6}-[A-Za-z0-9_\\-]{6}$"); }

		private static Dictionary<string, object> Index()
		{
			return Util.ReadJsonObject(IndexFile);
		}

		private static void SaveIndex(Dictionary<string, object> idx)
		{
			Util.AtomicWrite(IndexFile, J.Str(idx));
		}

		public static Dictionary<string, object> Local(string id)
		{
			lock (gate)
			{
				Dictionary<string, object> idx = Index();
				return idx.ContainsKey(id) ? new Dictionary<string, object>(Util.Dict(idx[id])) : null;
			}
		}

		// Registra uma captura recém-salva (ou um arquivo já existente na pasta de capturas).
		public static Dictionary<string, object> Add(string file, string gameId, string title)
		{
			FileInfo fi = new FileInfo(file);
			if (!fi.Exists) throw new ApiException("Captura não encontrada.", 404);
			string id = fi.LastWriteTime.ToString("yyyyMMdd-HHmmss") + "-" + CloudHash.Random(5).Substring(0, 6);
			int w = 0, h = 0;
			try
			{
				using (System.Drawing.Image img = System.Drawing.Image.FromFile(file)) { w = img.Width; h = img.Height; }
			}
			catch { }
			string fmt = fi.Extension.TrimStart('.').ToLowerInvariant() == "jpg" ? "jpg" : fi.Extension.TrimStart('.').ToLowerInvariant();
			Dictionary<string, object> it = J.O("id", id, "game_id", gameId ?? "", "game_title", title ?? "", "captured_at", fi.LastWriteTimeUtc.ToString("o"),
				"width", w, "height", h, "format", fmt, "size", fi.Length, "local_path", fi.FullName, "sha256", Util.Sha256File(fi.FullName),
				"favorite", false, "device_id", Device.Id, "device_name", Device.Name, "game_key", string.IsNullOrEmpty(gameId) ? "outros" : SafeKey(gameId));
			try { MakeThumb(fi.FullName, Path.Combine(ThumbDir, id + ".jpg")); } catch (Exception ex) { CloudLog.Warn("Miniatura: " + ex.Message); }
			lock (gate)
			{
				Dictionary<string, object> idx = Index();
				idx[id] = it;
				SaveIndex(idx);
			}
			return it;
		}

		private static string SafeKey(string gameId)
		{
			try { return SaveSync.KeyFor(gameId); } catch { return CloudPaths.Slug(gameId, 80); }
		}

		// Importa capturas antigas da pasta (versões anteriores só salvavam o arquivo) — uma vez, sem mover nada.
		public static int ScanExisting(string root)
		{
			if (!Directory.Exists(root)) return 0;
			HashSet<string> known;
			lock (gate) known = new HashSet<string>(Index().Values.Select(v => Util.S(Util.Dict(v), "local_path")), StringComparer.OrdinalIgnoreCase);
			int n = 0;
			foreach (string dir in Directory.GetDirectories(root))
			{
				foreach (string f in Directory.GetFiles(dir).Where(x => Regex.IsMatch(x, "\\.(png|jpe?g)$", RegexOptions.IgnoreCase)).Take(2000))
				{
					if (known.Contains(Path.GetFullPath(f))) continue;
					try { Add(f, "", Path.GetFileName(dir)); n++; } catch { }
				}
			}
			return n;
		}

		public static void MakeThumb(string src, string dst)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(dst));
			using (System.Drawing.Image img = System.Drawing.Image.FromFile(src))
			{
				int w = Math.Min(480, img.Width);
				int h = Math.Max(1, (int)Math.Round(img.Height * (w / (double)img.Width)));
				using (Bitmap b = new Bitmap(w, h))
				{
					using (Graphics g = Graphics.FromImage(b))
					{
						g.InterpolationMode = InterpolationMode.HighQualityBicubic;
						g.DrawImage(img, 0, 0, w, h);
					}
					SaveJpeg(b, dst, 80);
				}
			}
		}

		public static void SaveJpeg(System.Drawing.Image b, string dst, long quality)
		{
			ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");
			using (EncoderParameters p = new EncoderParameters(1))
			{
				p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, Math.Max(40L, Math.Min(100L, quality)));
				string tmp = dst + ".tmp";
				b.Save(tmp, codec, p);
				if (File.Exists(dst)) File.Delete(dst);
				File.Move(tmp, dst);
			}
		}

		// ---------------------------------------------------------------- lista combinada (este PC + outros PCs da conta)

		public static List<Dictionary<string, object>> List(AccountContext ctx)
		{
			Dictionary<string, Dictionary<string, object>> all = new Dictionary<string, Dictionary<string, object>>();
			Dictionary<string, object> sync = new Dictionary<string, object>();
			if (ctx != null) foreach (KeyValuePair<string, Dictionary<string, object>> kv in ctx.Db.All("screenshot_sync")) sync[kv.Key] = kv.Value;
			lock (gate)
			{
				foreach (KeyValuePair<string, object> kv in Index())
				{
					Dictionary<string, object> it = new Dictionary<string, object>(Util.Dict(kv.Value));
					bool exists = File.Exists(Util.S(it, "local_path"));
					it["local"] = exists;
					Dictionary<string, object> s = Util.Dict(sync.ContainsKey(kv.Key) ? sync[kv.Key] : null);
					it["remote"] = Util.S(s, "status") == "synced";
					it["sync"] = Util.S(s, "status").Length > 0 ? Util.S(s, "status") : "local";
					if (exists || Util.B(it, "remote")) all[kv.Key] = it;
				}
			}
			if (ctx != null && !ctx.IsGuest)
			{
				Dictionary<string, object> cache = Util.ReadJsonObject(Path.Combine(ctx.Dir, "gallery-remote.json"));
				HashSet<string> deleted = new HashSet<string>();
				foreach (KeyValuePair<string, object> dev in cache)
				{
					Dictionary<string, object> d = Util.Dict(Util.Dict(dev.Value)["doc"]);
					foreach (string k in Util.Dict(d.ContainsKey("deleted") ? d["deleted"] : null).Keys) deleted.Add(k);
				}
				foreach (string k in MetaIds(ctx, "gallery_deleted").Keys) deleted.Add(k);
				Dictionary<string, object> favs = MetaIds(ctx, "gallery_remote_favs");
				foreach (KeyValuePair<string, object> dev in cache)
				{
					if (dev.Key == Device.Id) continue;
					Dictionary<string, object> d = Util.Dict(Util.Dict(dev.Value)["doc"]);
					foreach (KeyValuePair<string, object> kv in Util.Dict(d.ContainsKey("items") ? d["items"] : null))
					{
						if (all.ContainsKey(kv.Key) || deleted.Contains(kv.Key) || !ValidId(kv.Key)) continue;
						Dictionary<string, object> it = new Dictionary<string, object>(Util.Dict(kv.Value));
						it["id"] = kv.Key;
						it["local"] = File.Exists(CachePath(ctx, "full", kv.Key, Util.S(it, "format")));
						it["remote"] = true;
						it["sync"] = "synced";
						it["favorite"] = favs.ContainsKey(kv.Key);
						it["other_device"] = true;
						all[kv.Key] = it;
					}
				}
				foreach (string k in deleted) all.Remove(k);
			}
			return all.Values.OrderByDescending(v => Util.S(v, "captured_at")).ToList();
		}

		private static Dictionary<string, object> MetaIds(AccountContext ctx, string name)
		{
			Dictionary<string, object> m = ctx.Db.Get("meta", name);
			return m != null && m.ContainsKey("ids") ? new Dictionary<string, object>(Util.Dict(m["ids"])) : new Dictionary<string, object>();
		}

		// Baixa só os índices (pequenos) dos outros PCs; imagens vêm sob demanda.
		public static int RefreshRemote(AccountContext ctx)
		{
			if (ctx == null || ctx.IsGuest) return 0;
			string cf = Path.Combine(ctx.Dir, "gallery-remote.json");
			Dictionary<string, object> cache = Util.ReadJsonObject(cf);
			int changed = 0;
			HashSet<string> seen = new HashSet<string>();
			foreach (CloudFile f in ctx.Cloud.ListFiles("Screenshots/_index"))
			{
				string dev = Path.GetFileNameWithoutExtension(CloudPaths.Name(f.Path));
				if (!Regex.IsMatch(dev, "^[0-9a-f]{32}$")) continue;
				seen.Add(dev);
				Dictionary<string, object> old = Util.Dict(cache.ContainsKey(dev) ? cache[dev] : null);
				string tag = f.ETag + "|" + f.Size + "|" + f.ModifiedUtc.Ticks;
				if (Util.S(old, "tag") == tag) continue;
				Dictionary<string, object> doc = J.Parse(ctx.Cloud.DownloadFile(f.Path, 8 * 1024 * 1024));
				cache[dev] = J.O("tag", tag, "doc", doc);
				changed++;
			}
			foreach (string k in cache.Keys.ToList()) if (!seen.Contains(k)) { cache.Remove(k); changed++; }
			Util.AtomicWrite(cf, J.Str(cache));
			return changed;
		}

		public static string CachePath(AccountContext ctx, string kind, string id, string format)
		{
			return Path.Combine(ctx.Dir, "gallery-cache", kind, id + (kind == "thumb" ? ".jpg" : "." + (format == "jpg" ? "jpg" : "png")));
		}

		// Imagem para a interface: arquivo local, cache ou download sob demanda.
		public static byte[] Image(AccountContext ctx, string kind, string id)
		{
			if (!ValidId(id)) return null;
			Dictionary<string, object> it = Local(id);
			if (it != null)
			{
				if (kind == "thumb")
				{
					string t = Path.Combine(ThumbDir, id + ".jpg");
					if (!File.Exists(t) && File.Exists(Util.S(it, "local_path"))) try { MakeThumb(Util.S(it, "local_path"), t); } catch { }
					if (File.Exists(t)) return File.ReadAllBytes(t);
				}
				else if (File.Exists(Util.S(it, "local_path")) && new FileInfo(Util.S(it, "local_path")).Length < MaxImage) return File.ReadAllBytes(Util.S(it, "local_path"));
			}
			if (ctx == null || ctx.IsGuest) return null;
			Dictionary<string, object> remote = List(ctx).FirstOrDefault(x => Util.S(x, "id") == id);
			if (remote == null) return null;
			string fmt = Util.S(remote, "format");
			string cache = CachePath(ctx, kind, id, fmt);
			if (File.Exists(cache)) return File.ReadAllBytes(cache);
			string rp = kind == "thumb" ? Util.S(remote, "thumb_path") : Util.S(remote, "remote_path");
			if (rp.Length == 0 && it != null && Util.B(remote, "remote")) rp = kind == "thumb" ? RemoteThumb(it) : RemotePath(it);
			if (rp.Length == 0) return null;
			byte[] data = ctx.Cloud.DownloadFile(rp, MaxImage);
			string sha = Util.S(remote, "sha256");
			if (kind != "thumb" && sha.Length == 64 && CloudHash.Sha256(data) != sha) throw new CloudException(CloudErrorKind.Integrity, "A imagem baixada não confere.");
			Directory.CreateDirectory(Path.GetDirectoryName(cache));
			File.WriteAllBytes(cache, data);
			return data;
		}

		// ---------------------------------------------------------------- envio

		public static void QueueUpload(AccountContext ctx, string id)
		{
			if (ctx == null || ctx.IsGuest || !ValidId(id)) return;
			ctx.Db.Patch("screenshot_sync", id, J.O("status", "pending"));
			MimicCloud.QueueFor(ctx).Enqueue("shot.upload", "shot|" + id, J.O("id", id));
		}

		public static string RemotePath(Dictionary<string, object> it)
		{
			string gk = CloudPaths.Slug(Util.S(it, "game_key"), 100);
			return "Screenshots/" + gk + "/" + Util.S(it, "id") + "." + (Util.S(it, "format") == "jpg" ? "jpg" : "png");
		}

		public static string RemoteThumb(Dictionary<string, object> it)
		{
			return "Screenshots/" + CloudPaths.Slug(Util.S(it, "game_key"), 100) + "/thumbs/" + Util.S(it, "id") + ".jpg";
		}

		private static void HandleUpload(AccountContext ctx, Dictionary<string, object> p)
		{
			string id = Util.S(p, "id");
			Dictionary<string, object> it = Local(id);
			if (it == null || !File.Exists(Util.S(it, "local_path"))) { ctx.Db.Delete("screenshot_sync", id); return; }
			byte[] data = File.ReadAllBytes(Util.S(it, "local_path"));
			if (data.LongLength > MaxImage) { ctx.Db.Patch("screenshot_sync", id, J.O("status", "local_only")); return; }
			string rp = RemotePath(it);
			CloudFile cur = ctx.Cloud.GetFileMetadata(rp);
			if (cur == null) cur = ctx.Cloud.UploadFile(rp, data, Util.S(it, "format") == "jpg" ? "image/jpeg" : "image/png");
			if (!ctx.Cloud.VerifyFile(cur, data))
			{
				try { ctx.Cloud.DeleteFile(rp); } catch { }
				throw new CloudException(CloudErrorKind.Integrity, "A imagem chegou diferente na nuvem; vou tentar de novo.");
			}
			string tp = Path.Combine(ThumbDir, id + ".jpg");
			if (File.Exists(tp))
			{
				string rt = RemoteThumb(it);
				byte[] tb = File.ReadAllBytes(tp);
				try { if (ctx.Cloud.GetFileMetadata(rt) == null) ctx.Cloud.UploadFile(rt, tb, "image/jpeg"); }
				catch (CloudException ex) { if (ex.Kind != CloudErrorKind.Conflict) throw; }
			}
			ctx.Db.Patch("screenshot_sync", id, J.O("status", "synced", "remote_path", rp, "at", J.Now()));
			MimicCloud.QueueFor(ctx).Enqueue("shot.index", "shot-index", new Dictionary<string, object>());
			MimicNotify.Add("shot-up", "Screenshot enviado", Util.S(it, "game_title"), "success", "");
		}

		// Reescreve o índice deste PC na nuvem (só este PC escreve nele).
		private static void HandleIndex(AccountContext ctx, Dictionary<string, object> p)
		{
			WriteOwnIndex(ctx);
		}

		public static void WriteOwnIndex(AccountContext ctx)
		{
			Dictionary<string, object> items = new Dictionary<string, object>();
			Dictionary<string, object> sync = new Dictionary<string, object>();
			foreach (KeyValuePair<string, Dictionary<string, object>> kv in ctx.Db.All("screenshot_sync")) sync[kv.Key] = kv.Value;
			lock (gate)
			{
				foreach (KeyValuePair<string, object> kv in Index())
				{
					Dictionary<string, object> s = Util.Dict(sync.ContainsKey(kv.Key) ? sync[kv.Key] : null);
					if (Util.S(s, "status") != "synced") continue;
					Dictionary<string, object> it = Util.Dict(kv.Value);
					items[kv.Key] = J.O("game_id", Util.S(it, "game_id"), "game_key", Util.S(it, "game_key"), "game_title", Util.S(it, "game_title"),
						"captured_at", Util.S(it, "captured_at"), "width", it.ContainsKey("width") ? it["width"] : 0, "height", it.ContainsKey("height") ? it["height"] : 0,
						"format", Util.S(it, "format"), "size", J.L(it, "size"), "sha256", Util.S(it, "sha256"), "remote_path", RemotePath(it), "thumb_path", RemoteThumb(it),
						"device_id", Device.Id, "device_name", Device.Name);
				}
			}
			Dictionary<string, object> del = MetaIds(ctx, "gallery_deleted");
			Dictionary<string, object> doc = J.O("schema_version", 1, "device_id", Device.Id, "device_name", Device.Name, "updated_at", J.Now(), "items", items, "deleted", del);
			ctx.Cloud.UpdateFile("Screenshots/_index/" + Device.Id + ".json", J.Bytes(doc), "application/json", null);
		}

		// ---------------------------------------------------------------- ações

		public static void SetFavorite(AccountContext ctx, string id, bool on)
		{
			lock (gate)
			{
				Dictionary<string, object> idx = Index();
				if (idx.ContainsKey(id))
				{
					Dictionary<string, object> it = Util.Dict(idx[id]);
					it["favorite"] = on;
					idx[id] = it;
					SaveIndex(idx);
					return;
				}
			}
			if (ctx == null) return;
			Dictionary<string, object> ids = MetaIds(ctx, "gallery_remote_favs");
			if (on) ids[id] = true; else ids.Remove(id);
			ctx.Db.Put("meta", "gallery_remote_favs", J.O("ids", ids));
		}

		// Exclusão autorizada pelo jogador. Local vai para a Lixeira do Windows; na nuvem é definitiva.
		public static Dictionary<string, object> Delete(AccountContext ctx, string id, bool local, bool cloud)
		{
			Dictionary<string, object> it = Local(id);
			Dictionary<string, object> res = J.O("id", id, "local", false, "cloud", false);
			if (local && it != null)
			{
				string f = Util.S(it, "local_path");
				if (File.Exists(f) && IsInsideShots(f))
				{
					Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
					res["local"] = true;
				}
				// apagada só deste PC mas ainda na nuvem: continua no índice como "só na nuvem" (baixa sob demanda)
				bool stillInCloud = !cloud && ctx != null && Util.S(ctx.Db.Get("screenshot_sync", id), "status") == "synced";
				if (!stillInCloud)
				{
					try { File.Delete(Path.Combine(ThumbDir, id + ".jpg")); } catch { }
					lock (gate) { Dictionary<string, object> idx = Index(); idx.Remove(id); SaveIndex(idx); }
				}
			}
			if (cloud && ctx != null && !ctx.IsGuest)
			{
				Dictionary<string, object> ids = MetaIds(ctx, "gallery_deleted");
				ids[id] = J.Now();
				ctx.Db.Put("meta", "gallery_deleted", J.O("ids", ids));
				Dictionary<string, object> remote = it ?? List(ctx).FirstOrDefault(x => Util.S(x, "id") == id);
				if (remote != null)
				{
					MimicCloud.QueueFor(ctx).Enqueue("shot.delete", "shot-del|" + id, J.O("id", id, "remote_path", it != null ? RemotePath(it) : Util.S(remote, "remote_path"), "thumb_path", it != null ? RemoteThumb(it) : Util.S(remote, "thumb_path")));
				}
				ctx.Db.Delete("screenshot_sync", id);   // a cópia local (se houver e não foi apagada) continua
				res["cloud"] = true;
			}
			return res;
		}

		private static void HandleDelete(AccountContext ctx, Dictionary<string, object> p)
		{
			string rp = Util.S(p, "remote_path"), tp = Util.S(p, "thumb_path");
			if (rp.Length > 0) ctx.Cloud.DeleteFile(rp);
			if (tp.Length > 0) ctx.Cloud.DeleteFile(tp);
			WriteOwnIndex(ctx);
		}

		public static bool IsInsideShots(string f)
		{
			try
			{
				string full = Path.GetFullPath(f);
				foreach (string r in new string[] { Screenshots.Root, ArchiveShots.Root })   // capturas e imagens baixadas pelo mimic
				{
					string root = Path.GetFullPath(r).TrimEnd('\\') + "\\";
					if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return true;
				}
				return false;
			}
			catch { return false; }
		}

		// Arquivo local mudou de pasta (ex.: downloads levados para dentro da pasta do mimic): atualiza o índice.
		public static void Relocate(string from, string to)
		{
			lock (gate)
			{
				Dictionary<string, object> idx = Index();
				bool changed = false;
				foreach (KeyValuePair<string, object> kv in idx.ToList())
				{
					Dictionary<string, object> it = Util.Dict(kv.Value);
					if (string.Equals(Util.S(it, "local_path"), from, StringComparison.OrdinalIgnoreCase)) { it["local_path"] = to; idx[kv.Key] = it; changed = true; }
				}
				if (changed) SaveIndex(idx);
			}
		}

		// Copia as imagens escolhidas para uma pasta do jogador.
		public static int ExportTo(AccountContext ctx, IEnumerable<string> ids, string folder)
		{
			if (!Directory.Exists(folder)) throw new ApiException("Pasta não encontrada.", 400);
			int n = 0;
			foreach (string id in ids)
			{
				byte[] data = Image(ctx, "full", id);
				if (data == null) continue;
				Dictionary<string, object> it = Local(id) ?? List(ctx).FirstOrDefault(x => Util.S(x, "id") == id) ?? new Dictionary<string, object>();
				string name = Util.SafeFileName(Util.S(it, "game_title"), 60) + " " + id + "." + (Util.S(it, "format") == "jpg" ? "jpg" : "png");
				string dst = Path.Combine(folder, name);
				if (!File.Exists(dst)) { File.WriteAllBytes(dst, data); n++; }
			}
			return n;
		}

		// Exportação visível no Google Drive (escopo drive.file, autorizado à parte pelo jogador).
		public static Dictionary<string, object> ExportToDrive(AccountContext ctx, IEnumerable<string> ids)
		{
			GoogleDriveProvider g = ctx.Cloud as GoogleDriveProvider;
			if (g == null) throw new ApiException("A exportação visível existe só para o Google Drive.", 400);
			if (ctx.Session == null || ctx.Session.Scopes.IndexOf("drive.file", StringComparison.Ordinal) < 0) return J.O("needScope", true);
			string folder = g.EnsureVisibleFolder("mimic Screenshots", ctx.Db.Meta("drive_export_folder"));
			ctx.Db.SetMeta("drive_export_folder", folder);
			int n = 0;
			foreach (string id in ids)
			{
				byte[] data = Image(ctx, "full", id);
				if (data == null) continue;
				Dictionary<string, object> it = Local(id) ?? List(ctx).FirstOrDefault(x => Util.S(x, "id") == id) ?? new Dictionary<string, object>();
				bool jpg = Util.S(it, "format") == "jpg";
				g.ExportVisible(folder, Util.SafeFileName(Util.S(it, "game_title"), 60) + " " + id + (jpg ? ".jpg" : ".png"), data, jpg ? "image/jpeg" : "image/png");
				n++;
			}
			return J.O("exported", n);
		}

		public static string PathOf(string id)
		{
			Dictionary<string, object> it = Local(id);
			return it == null ? "" : Util.S(it, "local_path");
		}
	}
}
