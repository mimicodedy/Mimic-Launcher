// mimic — Mimic Cloud Providers: Google Drive (appDataFolder), OneDrive (pasta do aplicativo) e pasta local.
// Nenhum deles precisa de app de sincronização instalado: tudo passa pelas APIs REST oficiais.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	// ---------------------------------------------------------------------------------------------
	// Google Drive API v3 — área privada do aplicativo (appDataFolder, escopo drive.appdata).
	// A área é plana: cada arquivo guarda o caminho lógico em appProperties (hash do caminho e da pasta),
	// então nomes repetidos nunca são confundidos e a busca é exata.
	// ---------------------------------------------------------------------------------------------
	public class GoogleDriveProvider : ICloudProvider
	{
		private const string Api = "https://www.googleapis.com/drive/v3";
		private const string Upload = "https://www.googleapis.com/upload/drive/v3";
		private const string Fields = "id,name,size,md5Checksum,modifiedTime,version,appProperties";
		private const int SimpleLimit = 5 * 1024 * 1024;
		private const int Chunk = 8 * 256 * 1024;   // múltiplo de 256 KiB, como a API exige

		private readonly IAccessTokenSource tokens;
		private readonly Dictionary<string, string> idCache = new Dictionary<string, string>();

		public GoogleDriveProvider(IAccessTokenSource tokens) { this.tokens = tokens; }

		public string Id { get { return "google"; } }
		public string DisplayName { get { return "Google Drive"; } }
		// O Drive v3 não aceita If-Match em files.update; o mimic compara o campo "version" antes de gravar.
		public bool SupportsConditionalWrite { get { return false; } }

		public static string PathKey(string path)
		{
			using (SHA256 h = SHA256.Create()) return CloudHash.B64Url(h.ComputeHash(Encoding.UTF8.GetBytes(path))).Substring(0, 32);
		}

		private Dictionary<string, string> Auth()
		{
			Dictionary<string, string> h = new Dictionary<string, string>();
			h["Authorization"] = "Bearer " + tokens.AccessToken();
			return h;
		}

		private CloudResponse Call(string method, string url, byte[] body, string type, Dictionary<string, string> extra, int timeout)
		{
			Dictionary<string, string> h = Auth();
			if (extra != null) foreach (KeyValuePair<string, string> kv in extra) h[kv.Key] = kv.Value;
			CloudResponse r = CloudHttp.Send("google", method, url, h, body, type, timeout);
			if (r.Status == 401)
			{
				tokens.Invalidate();
				h["Authorization"] = "Bearer " + tokens.AccessToken();
				r = CloudHttp.Send("google", method, url, h, body, type, timeout);
			}
			return r;
		}

		private static CloudFile FromJson(Dictionary<string, object> d)
		{
			CloudFile f = new CloudFile();
			f.RemoteId = Util.S(d, "id");
			f.Path = Util.S(d, "name");
			f.Size = J.L(d, "size");
			f.Md5 = Util.S(d, "md5Checksum");
			f.ETag = Util.S(d, "version");
			f.ModifiedUtc = J.T(d, "modifiedTime");
			return f;
		}

		public CloudAccountInfo GetAccountInfo()
		{
			CloudResponse r = Call("GET", Api + "/about?fields=user(displayName,emailAddress)", null, null, null, 15000);
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Conta Google");
			Dictionary<string, object> u = Util.Dict(J.Parse(r.Body)["user"]);
			CloudAccountInfo a = new CloudAccountInfo();
			a.Name = Util.S(u, "displayName");
			a.Email = Util.S(u, "emailAddress");
			return a;
		}

		public CloudStorageInfo GetStorageInfo()
		{
			CloudStorageInfo s = new CloudStorageInfo();
			CloudResponse r = Call("GET", Api + "/about?fields=storageQuota", null, null, null, 15000);
			if (r.Status != 200) return s;
			Dictionary<string, object> q = Util.Dict(J.Parse(r.Body)["storageQuota"]);
			s.Total = J.L(q, "limit");      // contas sem limite não informam "limit"
			s.Used = J.L(q, "usage");
			s.Available = s.Total > 0;
			return s;
		}

		public void InitializeStorage()
		{
			CloudResponse r = Call("GET", Api + "/files?spaces=appDataFolder&pageSize=1&fields=files(id)", null, null, null, 15000);
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Área do mimic no Google Drive");
		}

		private List<CloudFile> Query(string q)
		{
			List<CloudFile> list = new List<CloudFile>();
			string page = "";
			for (int guard = 0; guard < 200; guard++)
			{
				string url = Api + "/files?spaces=appDataFolder&pageSize=1000&fields=nextPageToken,files(" + Fields + ")&q=" + Uri.EscapeDataString(q)
					+ (page.Length > 0 ? "&pageToken=" + Uri.EscapeDataString(page) : "");
				CloudResponse r = Call("GET", url, null, null, null, 20000);
				if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Lista da nuvem");
				Dictionary<string, object> d = J.Parse(r.Body);
				foreach (object o in Util.List(d.ContainsKey("files") ? d["files"] : null)) list.Add(FromJson(Util.Dict(o)));
				page = Util.S(d, "nextPageToken");
				if (page.Length == 0) break;
			}
			return list;
		}

		public List<CloudFile> ListFiles(string folder)
		{
			string f = (folder ?? "").Trim('/');
			if (f.Length > 0) f = CloudPaths.Check(f);
			return Query("appProperties has { key='md' and value='" + PathKey("dir:" + f) + "' } and trashed=false");
		}

		public CloudFile GetFileMetadata(string path)
		{
			string p = CloudPaths.Check(path);
			List<CloudFile> l = Query("appProperties has { key='mp' and value='" + PathKey(p) + "' } and trashed=false");
			if (l.Count == 0)
			{
				lock (idCache) idCache.Remove(p);
				return null;
			}
			if (l.Count > 1) CloudLog.Warn("Google Drive: " + l.Count + " cópias de " + p + "; usando a mais recente.");
			CloudFile best = l.OrderByDescending(x => x.ModifiedUtc).First();
			lock (idCache) idCache[p] = best.RemoteId;
			return best;
		}

		public void CreateFolder(string path)
		{
			// As pastas são lógicas (appProperties); nada a criar.
			CloudPaths.Check(path);
		}

		private string Meta(string path)
		{
			return J.Str(J.O("name", path, "parents", new string[] { "appDataFolder" },
				"appProperties", J.O("mp", PathKey(path), "md", PathKey("dir:" + CloudPaths.Parent(path)), "mimic", "1")));
		}

		public CloudFile UploadFile(string path, byte[] data, string contentType)
		{
			string p = CloudPaths.Check(path);
			if (GetFileMetadata(p) != null) throw new CloudException(CloudErrorKind.Conflict, "Já existe na nuvem: " + p, 409);
			string type = contentType ?? "application/octet-stream";
			CloudFile f;
			if (data.Length <= SimpleLimit)
			{
				string boundary = "mimic" + CloudHash.Random(12);
				using (MemoryStream ms = new MemoryStream())
				{
					byte[] head = Encoding.UTF8.GetBytes("--" + boundary + "\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n" + Meta(p) + "\r\n--" + boundary + "\r\nContent-Type: " + type + "\r\n\r\n");
					byte[] tail = Encoding.UTF8.GetBytes("\r\n--" + boundary + "--");
					ms.Write(head, 0, head.Length);
					ms.Write(data, 0, data.Length);
					ms.Write(tail, 0, tail.Length);
					CloudResponse r = Call("POST", Upload + "/files?uploadType=multipart&fields=" + Fields, ms.ToArray(), "multipart/related; boundary=" + boundary, null, 120000);
					if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Envio ao Google Drive");
					f = FromJson(J.Parse(r.Body));
				}
			}
			else
			{
				Dictionary<string, string> h = new Dictionary<string, string>();
				h["X-Upload-Content-Type"] = type;
				h["X-Upload-Content-Length"] = data.Length.ToString();
				CloudResponse r = Call("POST", Upload + "/files?uploadType=resumable&fields=" + Fields, Encoding.UTF8.GetBytes(Meta(p)), "application/json; charset=UTF-8", h, 30000);
				if (r.Status != 200 || r.Header("Location").Length == 0) throw CloudHttp.ErrorOf(r, "Envio ao Google Drive");
				f = Resumable(r.Header("Location"), data, type);
			}
			f.Path = p;
			lock (idCache) idCache[p] = f.RemoteId;
			return f;
		}

		// Envio em partes; se uma parte falhar, pergunta ao Drive quanto já chegou e continua dali.
		private CloudFile Resumable(string session, byte[] data, string type)
		{
			Uri u = new Uri(session);
			if (!CloudHttp.HostAllowed(u)) throw new CloudException(CloudErrorKind.Invalid, "Endereço de envio inesperado.");
			long pos = 0;
			int stalls = 0;
			while (true)
			{
				int n = (int)Math.Min(Chunk, data.Length - pos);
				byte[] part = new byte[n];
				Buffer.BlockCopy(data, (int)pos, part, 0, n);
				Dictionary<string, string> h = new Dictionary<string, string>();
				h["Content-Range"] = "bytes " + pos + "-" + (pos + n - 1) + "/" + data.Length;
				CloudResponse r;
				try
				{
					r = CloudHttp.Send("google", "PUT", session, h, part, type, 180000);
				}
				catch (CloudException ex)
				{
					if (ex.Kind != CloudErrorKind.Offline || ++stalls > 3) throw;
					pos = Committed(session, data.Length);
					continue;
				}
				if (r.Status == 200 || r.Status == 201) return FromJson(J.Parse(r.Body));
				if (r.Status == 308)
				{
					pos = RangeEnd(r.Header("Range"));
					continue;
				}
				if (r.Status >= 500 && ++stalls <= 3)
				{
					pos = Committed(session, data.Length);
					continue;
				}
				throw CloudHttp.ErrorOf(r, "Envio ao Google Drive");
			}
		}

		private long Committed(string session, long total)
		{
			Dictionary<string, string> h = new Dictionary<string, string>();
			h["Content-Range"] = "bytes */" + total;
			CloudResponse r = CloudHttp.Send("google", "PUT", session, h, null, null, 30000);
			if (r.Status == 308) return RangeEnd(r.Header("Range"));
			if (r.Status == 200 || r.Status == 201) return total;
			throw CloudHttp.ErrorOf(r, "Retomar envio");
		}

		private static long RangeEnd(string range)
		{
			Match m = Regex.Match(range ?? "", "bytes=0-(\\d+)");
			return m.Success ? long.Parse(m.Groups[1].Value) + 1 : 0;
		}

		private string IdOf(string path)
		{
			string id;
			lock (idCache) if (idCache.TryGetValue(path, out id)) return id;
			CloudFile f = GetFileMetadata(path);
			if (f == null) throw new CloudException(CloudErrorKind.NotFound, "Não está na nuvem: " + path, 404);
			return f.RemoteId;
		}

		public CloudFile UpdateFile(string path, byte[] data, string contentType, string ifMatch)
		{
			string p = CloudPaths.Check(path);
			CloudFile cur = GetFileMetadata(p);
			if (cur == null)
			{
				if (!string.IsNullOrEmpty(ifMatch)) throw new CloudException(CloudErrorKind.Conflict, "O arquivo sumiu da nuvem: " + p, 412);
				return UploadFile(p, data, contentType);
			}
			if (!string.IsNullOrEmpty(ifMatch) && cur.ETag != ifMatch)
			{
				throw new CloudException(CloudErrorKind.Conflict, "O arquivo mudou na nuvem: " + p, 412);
			}
			CloudResponse r = Call("PATCH", Upload + "/files/" + Uri.EscapeDataString(cur.RemoteId) + "?uploadType=media&fields=" + Fields, data, contentType ?? "application/octet-stream", null, 120000);
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Atualizar na nuvem");
			CloudFile f = FromJson(J.Parse(r.Body));
			f.Path = p;
			return f;
		}

		public byte[] DownloadFile(string path, long maxBytes)
		{
			string p = CloudPaths.Check(path);
			string id = IdOf(p);
			CloudResponse r = Call("GET", Api + "/files/" + Uri.EscapeDataString(id) + "?alt=media", null, null, null, 180000);
			if (r.Status == 404)
			{
				lock (idCache) idCache.Remove(p);
				id = IdOf(p);
				r = Call("GET", Api + "/files/" + Uri.EscapeDataString(id) + "?alt=media", null, null, null, 180000);
			}
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Baixar da nuvem");
			if (r.Body.LongLength > maxBytes) throw new CloudException(CloudErrorKind.Integrity, "Arquivo da nuvem maior que o esperado.");
			return r.Body;
		}

		public void DeleteFile(string path)
		{
			string p = CloudPaths.Check(path);
			// appDataFolder não tem lixeira: a exclusão é definitiva — por isso só acontece por retenção ou pedido explícito.
			foreach (CloudFile f in Query("appProperties has { key='mp' and value='" + PathKey(p) + "' } and trashed=false"))
			{
				CloudResponse r = Call("DELETE", Api + "/files/" + Uri.EscapeDataString(f.RemoteId), null, null, null, 30000);
				if (r.Status != 204 && r.Status != 200 && r.Status != 404) throw CloudHttp.ErrorOf(r, "Excluir da nuvem");
			}
			lock (idCache) idCache.Remove(p);
		}

		public bool VerifyFile(CloudFile remote, byte[] data)
		{
			if (remote == null || remote.Size != data.LongLength) return false;
			return remote.Md5.Length == 0 || remote.Md5.Equals(CloudHash.Md5(data), StringComparison.OrdinalIgnoreCase);
		}

		public bool CheckConnection()
		{
			try { InitializeStorage(); return true; } catch { return false; }
		}

		public int DeleteAllAppData()
		{
			int n = 0;
			foreach (CloudFile f in Query("trashed=false"))
			{
				CloudResponse r = Call("DELETE", Api + "/files/" + Uri.EscapeDataString(f.RemoteId), null, null, null, 30000);
				if (r.Status == 204 || r.Status == 200) n++;
				else if (r.Status != 404) throw CloudHttp.ErrorOf(r, "Excluir da nuvem");
			}
			lock (idCache) idCache.Clear();
			return n;
		}

		// ---- Exportação opcional para uma pasta VISÍVEL no Drive (escopo drive.file, pedido à parte) ----
		public string EnsureVisibleFolder(string name, string knownId)
		{
			if (!string.IsNullOrEmpty(knownId))
			{
				CloudResponse c = Call("GET", Api + "/files/" + Uri.EscapeDataString(knownId) + "?fields=id,trashed", null, null, null, 15000);
				if (c.Status == 200 && !Util.B(J.Parse(c.Body), "trashed")) return knownId;
			}
			CloudResponse r = Call("POST", Api + "/files?fields=id", J.Bytes(J.O("name", name, "mimeType", "application/vnd.google-apps.folder")), "application/json; charset=UTF-8", null, 20000);
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Criar pasta no Google Drive");
			return Util.S(J.Parse(r.Body), "id");
		}

		public string ExportVisible(string folderId, string fileName, byte[] data, string type)
		{
			string boundary = "mimic" + CloudHash.Random(12);
			using (MemoryStream ms = new MemoryStream())
			{
				byte[] head = Encoding.UTF8.GetBytes("--" + boundary + "\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n" + J.Str(J.O("name", fileName, "parents", new string[] { folderId })) + "\r\n--" + boundary + "\r\nContent-Type: " + type + "\r\n\r\n");
				byte[] tail = Encoding.UTF8.GetBytes("\r\n--" + boundary + "--");
				ms.Write(head, 0, head.Length);
				ms.Write(data, 0, data.Length);
				ms.Write(tail, 0, tail.Length);
				CloudResponse r = Call("POST", Upload + "/files?uploadType=multipart&fields=id", ms.ToArray(), "multipart/related; boundary=" + boundary, null, 120000);
				if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Exportar para o Google Drive");
				return Util.S(J.Parse(r.Body), "id");
			}
		}

		// Arquivos antigos (antes desta versão): ficavam soltos na appDataFolder com appProperties.game.
		public List<KeyValuePair<CloudFile, string>> LegacySaves()
		{
			List<KeyValuePair<CloudFile, string>> list = new List<KeyValuePair<CloudFile, string>>();
			string page = "";
			for (int guard = 0; guard < 100; guard++)
			{
				string url = Api + "/files?spaces=appDataFolder&pageSize=1000&fields=nextPageToken,files(" + Fields + ")&q=" + Uri.EscapeDataString("trashed=false")
					+ (page.Length > 0 ? "&pageToken=" + Uri.EscapeDataString(page) : "");
				CloudResponse r = Call("GET", url, null, null, null, 20000);
				if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Saves antigos");
				Dictionary<string, object> d = J.Parse(r.Body);
				foreach (object o in Util.List(d.ContainsKey("files") ? d["files"] : null))
				{
					Dictionary<string, object> fd = Util.Dict(o);
					Dictionary<string, object> ap = Util.Dict(fd.ContainsKey("appProperties") ? fd["appProperties"] : null);
					if (Util.S(ap, "game").Length > 0 && Util.S(ap, "mimic").Length == 0)
					{
						list.Add(new KeyValuePair<CloudFile, string>(FromJson(fd), Util.S(ap, "game")));
					}
				}
				page = Util.S(d, "nextPageToken");
				if (page.Length == 0) break;
			}
			return list;
		}

		public byte[] DownloadById(string id, long maxBytes)
		{
			CloudResponse r = Call("GET", Api + "/files/" + Uri.EscapeDataString(id) + "?alt=media", null, null, null, 180000);
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Baixar save antigo");
			if (r.Body.LongLength > maxBytes) throw new CloudException(CloudErrorKind.Integrity, "Arquivo antigo grande demais.");
			return r.Body;
		}
	}

	// ---------------------------------------------------------------------------------------------
	// Microsoft Graph v1.0 — pasta do aplicativo no OneDrive (/me/drive/special/approot, escopo Files.ReadWrite.AppFolder).
	// O jogador consegue ver (e apagar) estes arquivos em OneDrive > Aplicativos > mimic; o mimic tolera isso.
	// ---------------------------------------------------------------------------------------------
	public class OneDriveProvider : ICloudProvider
	{
		private const string Api = "https://graph.microsoft.com/v1.0/me/drive/special/approot";
		private const int SimpleLimit = 4 * 1024 * 1024;
		private const int Chunk = 10 * 320 * 1024;   // múltiplo de 320 KiB

		private readonly IAccessTokenSource tokens;

		public OneDriveProvider(IAccessTokenSource tokens) { this.tokens = tokens; }

		public string Id { get { return "onedrive"; } }
		public string DisplayName { get { return "OneDrive"; } }
		public bool SupportsConditionalWrite { get { return true; } }

		private static string Enc(string path)
		{
			return string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
		}

		private CloudResponse Call(string method, string url, byte[] body, string type, Dictionary<string, string> extra, int timeout)
		{
			Dictionary<string, string> h = new Dictionary<string, string>();
			h["Authorization"] = "Bearer " + tokens.AccessToken();
			if (extra != null) foreach (KeyValuePair<string, string> kv in extra) h[kv.Key] = kv.Value;
			CloudResponse r = CloudHttp.Send("onedrive", method, url, h, body, type, timeout);
			if (r.Status == 401)
			{
				tokens.Invalidate();
				h["Authorization"] = "Bearer " + tokens.AccessToken();
				r = CloudHttp.Send("onedrive", method, url, h, body, type, timeout);
			}
			return r;
		}

		private static CloudFile FromJson(Dictionary<string, object> d, string path)
		{
			CloudFile f = new CloudFile();
			f.RemoteId = Util.S(d, "id");
			f.Path = path;
			f.Size = J.L(d, "size");
			f.ETag = Util.S(d, "eTag");
			f.ModifiedUtc = J.T(d, "lastModifiedDateTime");
			Dictionary<string, object> file = Util.Dict(d.ContainsKey("file") ? d["file"] : null);
			Dictionary<string, object> hashes = Util.Dict(file.ContainsKey("hashes") ? file["hashes"] : null);
			f.QuickXor = Util.S(hashes, "quickXorHash");
			f.Sha256 = Util.S(hashes, "sha256Hash").ToLowerInvariant();
			return f;
		}

		public CloudAccountInfo GetAccountInfo()
		{
			// Com Files.ReadWrite.AppFolder o nome vem do id_token (Mimic Identity); aqui só confirmamos o acesso.
			CloudResponse r = Call("GET", Api + "?$select=id,name", null, null, null, 15000);
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Conta Microsoft");
			return new CloudAccountInfo();
		}

		public CloudStorageInfo GetStorageInfo()
		{
			CloudStorageInfo s = new CloudStorageInfo();
			try
			{
				CloudResponse r = Call("GET", "https://graph.microsoft.com/v1.0/me/drive?$select=quota", null, null, null, 15000);
				if (r.Status != 200) return s;   // a permissão AppFolder pode não incluir a cota: mostramos "indisponível"
				Dictionary<string, object> q = Util.Dict(J.Parse(r.Body)["quota"]);
				s.Total = J.L(q, "total");
				s.Used = J.L(q, "used");
				s.Available = s.Total > 0;
			}
			catch (CloudException) { }
			return s;
		}

		public void InitializeStorage()
		{
			CloudResponse r = Call("GET", Api + "?$select=id", null, null, null, 15000);
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Pasta do mimic no OneDrive");
		}

		public List<CloudFile> ListFiles(string folder)
		{
			string f = (folder ?? "").Trim('/');
			if (f.Length > 0) f = CloudPaths.Check(f);
			string url = (f.Length == 0 ? Api + "/children" : Api + ":/" + Enc(f) + ":/children") + "?$top=200&$select=id,name,size,eTag,lastModifiedDateTime,file";
			List<CloudFile> list = new List<CloudFile>();
			for (int guard = 0; guard < 500 && url.Length > 0; guard++)
			{
				CloudResponse r = Call("GET", url, null, null, null, 20000);
				if (r.Status == 404) return list;
				if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Lista da nuvem");
				Dictionary<string, object> d = J.Parse(r.Body);
				foreach (object o in Util.List(d.ContainsKey("value") ? d["value"] : null))
				{
					Dictionary<string, object> it = Util.Dict(o);
					if (!it.ContainsKey("file")) continue;
					string name = Util.S(it, "name");
					list.Add(FromJson(it, f.Length == 0 ? name : f + "/" + name));
				}
				url = Util.S(d, "@odata.nextLink");
				if (url.Length > 0 && !CloudHttp.HostAllowed(new Uri(url))) break;
			}
			return list;
		}

		public CloudFile GetFileMetadata(string path)
		{
			string p = CloudPaths.Check(path);
			CloudResponse r = Call("GET", Api + ":/" + Enc(p) + "?$select=id,name,size,eTag,lastModifiedDateTime,file", null, null, null, 15000);
			if (r.Status == 404) return null;
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Consultar a nuvem");
			Dictionary<string, object> d = J.Parse(r.Body);
			return d.ContainsKey("file") ? FromJson(d, p) : null;
		}

		public void CreateFolder(string path)
		{
			string p = CloudPaths.Check(path);
			string parent = CloudPaths.Parent(p);
			string url = parent.Length == 0 ? Api + "/children" : Api + ":/" + Enc(parent) + ":/children";
			CloudResponse r = Call("POST", url, J.Bytes(J.O("name", CloudPaths.Name(p), "folder", new Dictionary<string, object>(), "@microsoft.graph.conflictBehavior", "fail")), "application/json", null, 20000);
			if (r.Status != 201 && r.Status != 200 && r.Status != 409) throw CloudHttp.ErrorOf(r, "Criar pasta na nuvem");
		}

		private CloudFile Put(string p, byte[] data, string type, string behavior, string ifMatch)
		{
			Dictionary<string, string> h = null;
			if (!string.IsNullOrEmpty(ifMatch)) { h = new Dictionary<string, string>(); h["If-Match"] = ifMatch; }
			if (data.Length <= SimpleLimit)
			{
				CloudResponse r = Call("PUT", Api + ":/" + Enc(p) + ":/content?@microsoft.graph.conflictBehavior=" + behavior, data, type ?? "application/octet-stream", h, 120000);
				if (r.Status != 200 && r.Status != 201) throw CloudHttp.ErrorOf(r, "Envio ao OneDrive");
				return FromJson(J.Parse(r.Body), p);
			}
			CloudResponse s = Call("POST", Api + ":/" + Enc(p) + ":/createUploadSession", J.Bytes(J.O("item", J.O("@microsoft.graph.conflictBehavior", behavior))), "application/json", h, 30000);
			string session = Util.S(J.Parse(s.Body), "uploadUrl");
			if ((s.Status != 200 && s.Status != 201) || session.Length == 0) throw CloudHttp.ErrorOf(s, "Envio ao OneDrive");
			if (!CloudHttp.HostAllowed(new Uri(session))) throw new CloudException(CloudErrorKind.Invalid, "Endereço de envio inesperado.");
			long pos = 0;
			int stalls = 0;
			while (true)
			{
				int n = (int)Math.Min(Chunk, data.Length - pos);
				byte[] part = new byte[n];
				Buffer.BlockCopy(data, (int)pos, part, 0, n);
				Dictionary<string, string> ch = new Dictionary<string, string>();
				ch["Content-Range"] = "bytes " + pos + "-" + (pos + n - 1) + "/" + data.Length;
				CloudResponse r;
				try
				{
					r = CloudHttp.Send("onedrive", "PUT", session, ch, part, "application/octet-stream", 180000);   // sem token: a URL já autoriza
				}
				catch (CloudException ex)
				{
					if (ex.Kind != CloudErrorKind.Offline || ++stalls > 3) throw;
					pos = NextExpected(session);
					continue;
				}
				if (r.Status == 200 || r.Status == 201) return FromJson(J.Parse(r.Body), p);
				if (r.Status == 202)
				{
					pos = FirstRange(J.Parse(r.Body));
					continue;
				}
				if (r.Status >= 500 && ++stalls <= 3)
				{
					pos = NextExpected(session);
					continue;
				}
				throw CloudHttp.ErrorOf(r, "Envio ao OneDrive");
			}
		}

		private long NextExpected(string session)
		{
			CloudResponse r = CloudHttp.Send("onedrive", "GET", session, null, null, null, 30000);
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Retomar envio");
			return FirstRange(J.Parse(r.Body));
		}

		private static long FirstRange(Dictionary<string, object> d)
		{
			List<object> rs = Util.List(d.ContainsKey("nextExpectedRanges") ? d["nextExpectedRanges"] : null);
			if (rs.Count == 0) return 0;
			Match m = Regex.Match(rs[0].ToString(), "^(\\d+)-");
			return m.Success ? long.Parse(m.Groups[1].Value) : 0;
		}

		public CloudFile UploadFile(string path, byte[] data, string contentType)
		{
			return Put(CloudPaths.Check(path), data, contentType, "fail", null);
		}

		public CloudFile UpdateFile(string path, byte[] data, string contentType, string ifMatch)
		{
			return Put(CloudPaths.Check(path), data, contentType, "replace", ifMatch);
		}

		public byte[] DownloadFile(string path, long maxBytes)
		{
			string p = CloudPaths.Check(path);
			CloudResponse r = Call("GET", Api + ":/" + Enc(p) + ":/content", null, null, null, 180000);
			if (r.Status == 302 || r.Status == 301 || r.Status == 307)
			{
				string loc = r.Header("Location");
				Uri u;
				if (!Uri.TryCreate(loc, UriKind.Absolute, out u) || !CloudHttp.HostAllowed(u)) throw new CloudException(CloudErrorKind.Invalid, "Download redirecionado para um endereço inesperado.");
				r = CloudHttp.Send("onedrive", "GET", loc, null, null, null, 180000);   // o link já é pré-autorizado; o token não vai junto
			}
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Baixar da nuvem");
			if (r.Body.LongLength > maxBytes) throw new CloudException(CloudErrorKind.Integrity, "Arquivo da nuvem maior que o esperado.");
			return r.Body;
		}

		public void DeleteFile(string path)
		{
			string p = CloudPaths.Check(path);
			CloudResponse r = Call("DELETE", Api + ":/" + Enc(p), null, null, null, 30000);
			if (r.Status != 204 && r.Status != 200 && r.Status != 404) throw CloudHttp.ErrorOf(r, "Excluir da nuvem");
		}

		public bool VerifyFile(CloudFile remote, byte[] data)
		{
			if (remote == null || remote.Size != data.LongLength) return false;
			if (remote.Sha256.Length == 64) return remote.Sha256 == CloudHash.Sha256(data);
			if (remote.QuickXor.Length > 0 && remote.QuickXor == CloudHash.QuickXor(data)) return true;
			// sem hash conferível: baixa de volta e compara (custa banda, mas nunca aceita um envio errado)
			try { return CloudHash.Sha256(DownloadFile(remote.Path, data.LongLength + 1)) == CloudHash.Sha256(data); }
			catch { return false; }
		}

		public bool CheckConnection()
		{
			try { InitializeStorage(); return true; } catch { return false; }
		}

		public int DeleteAllAppData()
		{
			int n = 0;
			string url = Api + "/children?$top=200&$select=id";
			List<string> ids = new List<string>();
			for (int guard = 0; guard < 100 && url.Length > 0; guard++)
			{
				CloudResponse r = Call("GET", url, null, null, null, 20000);
				if (r.Status == 404) break;
				if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Lista da nuvem");
				Dictionary<string, object> d = J.Parse(r.Body);
				foreach (object o in Util.List(d.ContainsKey("value") ? d["value"] : null)) ids.Add(Util.S(Util.Dict(o), "id"));
				url = Util.S(d, "@odata.nextLink");
				if (url.Length > 0 && !CloudHttp.HostAllowed(new Uri(url))) break;
			}
			foreach (string id in ids.Where(x => Regex.IsMatch(x, "^[A-Za-z0-9!_\\-.]{1,200}$")))
			{
				// itens da pasta do app vão para a lixeira do OneDrive (recuperáveis por lá por um tempo)
				CloudResponse r = Call("DELETE", "https://graph.microsoft.com/v1.0/me/drive/items/" + Uri.EscapeDataString(id), null, null, null, 30000);
				if (r.Status == 204 || r.Status == 200) n++;
				else if (r.Status != 404) throw CloudHttp.ErrorOf(r, "Excluir da nuvem");
			}
			return n;
		}

		// Saves antigos: approot:/saves/<chave>/<data>__<fp>__<pc>.zip
		public List<KeyValuePair<CloudFile, string>> LegacySaves()
		{
			List<KeyValuePair<CloudFile, string>> list = new List<KeyValuePair<CloudFile, string>>();
			CloudResponse r = Call("GET", Api + ":/saves:/children?$top=200&$select=name,folder", null, null, null, 20000);
			if (r.Status == 404) return list;
			if (r.Status != 200) throw CloudHttp.ErrorOf(r, "Saves antigos");
			foreach (object o in Util.List(J.Parse(r.Body)["value"]))
			{
				Dictionary<string, object> it = Util.Dict(o);
				string name = Util.S(it, "name");
				if (!it.ContainsKey("folder") || !Regex.IsMatch(name, "^[A-Za-z0-9_\\-.]{1,120}$")) continue;
				foreach (CloudFile f in ListFiles("saves/" + name)) list.Add(new KeyValuePair<CloudFile, string>(f, name));
			}
			return list;
		}
	}

	// ---------------------------------------------------------------------------------------------
	// Pasta local: provedor completo sobre o disco. Usado nos testes automatizados e para cópias
	// de segurança numa pasta/HD externo escolhido pelo jogador. Gravação atômica e controle por ETag (SHA-256).
	// ---------------------------------------------------------------------------------------------
	public class LocalStorageProvider : ICloudProvider
	{
		private readonly string root;
		private readonly object gate = new object();

		public LocalStorageProvider(string root)
		{
			this.root = Path.GetFullPath(root).TrimEnd('\\');
		}

		public string Root { get { return root; } }
		public string Id { get { return "local"; } }
		public string DisplayName { get { return "Pasta local"; } }
		public bool SupportsConditionalWrite { get { return true; } }

		private string Full(string path)
		{
			string p = CloudPaths.Check(path);
			string full = Path.GetFullPath(Path.Combine(root, p.Replace('/', '\\')));
			if (!full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) throw new CloudException(CloudErrorKind.Invalid, "Caminho fora da pasta.");
			return full;
		}

		private CloudFile Info(string full, string path)
		{
			FileInfo fi = new FileInfo(full);
			if (!fi.Exists) return null;
			CloudFile f = new CloudFile();
			f.Path = path;
			f.RemoteId = path;
			f.Size = fi.Length;
			f.ModifiedUtc = fi.LastWriteTimeUtc;
			f.Sha256 = Util.Sha256File(full);
			f.ETag = f.Sha256;
			return f;
		}

		public CloudAccountInfo GetAccountInfo() { CloudAccountInfo a = new CloudAccountInfo(); a.Name = root; return a; }

		public CloudStorageInfo GetStorageInfo()
		{
			CloudStorageInfo s = new CloudStorageInfo();
			try
			{
				DriveInfo d = new DriveInfo(Path.GetPathRoot(root));
				s.Total = d.TotalSize;
				s.Used = d.TotalSize - d.AvailableFreeSpace;
				s.Available = true;
			}
			catch { }
			return s;
		}

		public void InitializeStorage()
		{
			Directory.CreateDirectory(root);
		}

		public List<CloudFile> ListFiles(string folder)
		{
			string f = (folder ?? "").Trim('/');
			string dir = f.Length == 0 ? root : Full(f);
			List<CloudFile> list = new List<CloudFile>();
			if (!Directory.Exists(dir)) return list;
			foreach (string file in Directory.GetFiles(dir))
			{
				string name = Path.GetFileName(file);
				if (name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
				CloudFile cf = Info(file, f.Length == 0 ? name : f + "/" + name);
				if (cf != null) list.Add(cf);
			}
			return list;
		}

		public CloudFile GetFileMetadata(string path)
		{
			return Info(Full(path), CloudPaths.Check(path));
		}

		public void CreateFolder(string path)
		{
			Directory.CreateDirectory(Full(path));
		}

		private CloudFile Write(string path, byte[] data, bool mustNotExist, string ifMatch)
		{
			string full = Full(path);
			lock (gate)
			{
				CloudFile cur = Info(full, CloudPaths.Check(path));
				if (mustNotExist && cur != null) throw new CloudException(CloudErrorKind.Conflict, "Já existe: " + path, 409);
				if (!string.IsNullOrEmpty(ifMatch) && (cur == null || cur.ETag != ifMatch)) throw new CloudException(CloudErrorKind.Conflict, "O arquivo mudou: " + path, 412);
				Directory.CreateDirectory(Path.GetDirectoryName(full));
				string tmp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
				File.WriteAllBytes(tmp, data);
				if (File.Exists(full)) File.Replace(tmp, full, null); else File.Move(tmp, full);
				return Info(full, CloudPaths.Check(path));
			}
		}

		public CloudFile UploadFile(string path, byte[] data, string contentType) { return Write(path, data, true, null); }

		public CloudFile UpdateFile(string path, byte[] data, string contentType, string ifMatch) { return Write(path, data, false, ifMatch); }

		public byte[] DownloadFile(string path, long maxBytes)
		{
			string full = Full(path);
			if (!File.Exists(full)) throw new CloudException(CloudErrorKind.NotFound, "Não encontrado: " + path, 404);
			if (new FileInfo(full).Length > maxBytes) throw new CloudException(CloudErrorKind.Integrity, "Arquivo maior que o esperado.");
			return File.ReadAllBytes(full);
		}

		public void DeleteFile(string path)
		{
			string full = Full(path);
			lock (gate) if (File.Exists(full)) File.Delete(full);
		}

		public bool VerifyFile(CloudFile remote, byte[] data)
		{
			return remote != null && remote.Size == data.LongLength && remote.Sha256 == CloudHash.Sha256(data);
		}

		public bool CheckConnection() { return Directory.Exists(root); }

		public int DeleteAllAppData()
		{
			int n = 0;
			if (!Directory.Exists(root)) return 0;
			foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) { File.Delete(f); n++; }
			foreach (string d in Directory.GetDirectories(root)) Directory.Delete(d, true);
			return n;
		}
	}
}
