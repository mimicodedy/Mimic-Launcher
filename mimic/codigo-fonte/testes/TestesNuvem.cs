// Testes do Mimic Cloud. Tudo roda numa pasta temporária; a rede é trocada por simuladores das APIs.
// IMPORTANTE: são testes SIMULADOS. Eles não substituem o teste real contra Google/Microsoft (ver docs/CLOUD_SETUP.md).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using ArcadeHub;

// Provedor com falhas programáveis (rede caindo, sem espaço, limite, manifesto falhando…).
class FaultyProvider : ICloudProvider
{
	public ICloudProvider Inner;
	public Func<string, string, CloudException> Fault = delegate { return null; };
	public FaultyProvider(ICloudProvider inner) { Inner = inner; }
	void F(string op, string path) { CloudException e = Fault(op, path ?? ""); if (e != null) throw e; }
	public string Id { get { return Inner.Id; } }
	public string DisplayName { get { return Inner.DisplayName; } }
	public bool SupportsConditionalWrite { get { return Inner.SupportsConditionalWrite; } }
	public CloudAccountInfo GetAccountInfo() { F("account", ""); return Inner.GetAccountInfo(); }
	public CloudStorageInfo GetStorageInfo() { F("quota", ""); return Inner.GetStorageInfo(); }
	public void InitializeStorage() { F("init", ""); Inner.InitializeStorage(); }
	public List<CloudFile> ListFiles(string folder) { F("list", folder); return Inner.ListFiles(folder); }
	public CloudFile GetFileMetadata(string path) { F("meta", path); return Inner.GetFileMetadata(path); }
	public void CreateFolder(string path) { F("mkdir", path); Inner.CreateFolder(path); }
	public CloudFile UploadFile(string path, byte[] data, string type) { F("upload", path); return Inner.UploadFile(path, data, type); }
	public CloudFile UpdateFile(string path, byte[] data, string type, string ifMatch) { F("update", path); return Inner.UpdateFile(path, data, type, ifMatch); }
	public byte[] DownloadFile(string path, long max) { F("download", path); return Inner.DownloadFile(path, max); }
	public void DeleteFile(string path) { F("delete", path); Inner.DeleteFile(path); }
	public bool VerifyFile(CloudFile remote, byte[] data) { return Inner.VerifyFile(remote, data); }
	public bool CheckConnection() { return Fault("ping", "") == null && Inner.CheckConnection(); }
	public int DeleteAllAppData() { F("wipe", ""); return Inner.DeleteAllAppData(); }
}

class FakeTokens : IAccessTokenSource
{
	public int Invalidated;
	public string Current = "tok-1";
	public string AccessToken() { return Current; }
	public void Invalidate() { Invalidated++; Current = "tok-" + (Invalidated + 1); }
}

// ---------------------------------------------------------------- simulador do Google Drive v3 (appDataFolder)
class FakeDrive
{
	class GFile { public string Id, Name; public byte[] Data; public Dictionary<string, object> Props; public long Version; public DateTime Modified; }
	class Session { public Dictionary<string, object> Meta; public long Total; public MemoryStream Got = new MemoryStream(); }
	readonly Dictionary<string, GFile> files = new Dictionary<string, GFile>();
	readonly Dictionary<string, Session> sessions = new Dictionary<string, Session>();
	int nextId = 1;
	public int DropOnceAtChunk = -1;   // derruba a conexão uma vez neste pedaço do envio retomável
	int chunkCount;
	public string ExpiredToken = "";    // token que recebe 401
	public int RateLimitNext;           // responde 429 nas próximas N chamadas
	public int RetryAfter = 1;
	public bool StorageFull;
	public int Calls;

	static CloudResponse R(int status, object body)
	{
		CloudResponse r = new CloudResponse();
		r.Status = status;
		r.Headers = new WebHeaderCollection();
		r.Body = body == null ? new byte[0] : (body is byte[] ? (byte[])body : Encoding.UTF8.GetBytes(J.Str(body)));
		return r;
	}

	Dictionary<string, object> Meta(GFile f)
	{
		return J.O("id", f.Id, "name", f.Name, "size", f.Data.Length.ToString(), "md5Checksum", CloudHash.Md5(f.Data), "modifiedTime", f.Modified.ToString("o"), "version", f.Version.ToString(), "appProperties", f.Props);
	}

	static Dictionary<string, string> Query(Uri u)
	{
		Dictionary<string, string> q = new Dictionary<string, string>();
		foreach (string kv in u.Query.TrimStart('?').Split('&'))
		{
			int e = kv.IndexOf('=');
			if (e > 0) q[Uri.UnescapeDataString(kv.Substring(0, e))] = Uri.UnescapeDataString(kv.Substring(e + 1));
		}
		return q;
	}

	static int IndexOf(byte[] hay, byte[] needle, int from)
	{
		for (int i = from; i <= hay.Length - needle.Length; i++)
		{
			int j = 0;
			while (j < needle.Length && hay[i + j] == needle[j]) j++;
			if (j == needle.Length) return i;
		}
		return -1;
	}

	GFile Create(Dictionary<string, object> meta, byte[] data)
	{
		GFile f = new GFile();
		f.Id = "f" + (nextId++);
		f.Name = Util.S(meta, "name");
		f.Props = Util.Dict(meta.ContainsKey("appProperties") ? meta["appProperties"] : null);
		f.Data = data;
		f.Version = 1;
		f.Modified = DateTime.UtcNow;
		files[f.Id] = f;
		return f;
	}

	public CloudResponse Handle(string method, Uri u, Dictionary<string, string> h, byte[] body, string type)
	{
		lock (this)
		{
			Calls++;
			string auth;
			h.TryGetValue("Authorization", out auth);
			bool uploadSession = u.Query.Contains("upload_id=");
			if (!uploadSession && auth != "Bearer " + "tok-valid" && auth != null && auth == "Bearer " + ExpiredToken) return R(401, J.O("error", J.O("code", 401)));
			if (!uploadSession && auth == null) return R(401, J.O("error", J.O("code", 401)));
			if (RateLimitNext > 0) { RateLimitNext--; CloudResponse rl = R(429, J.O("error", J.O("errors", new object[] { J.O("reason", "rateLimitExceeded") }))); rl.Headers["Retry-After"] = RetryAfter.ToString(); return rl; }
			string p = u.AbsolutePath;
			Dictionary<string, string> q = Query(u);
			if (p == "/drive/v3/about")
			{
				return R(200, J.O("storageQuota", J.O("limit", "16106127360", "usage", "1331439862"), "user", J.O("displayName", "Teste", "emailAddress", "teste@example.com")));
			}
			if (p == "/drive/v3/files" && method == "GET")
			{
				string qq = q.ContainsKey("q") ? q["q"] : "";
				Match m = Regex.Match(qq, "key='([a-z]+)' and value='([^']*)'");
				List<GFile> l = files.Values.Where(f => !m.Success || Util.S(f.Props, m.Groups[1].Value) == m.Groups[2].Value).OrderBy(f => f.Id).ToList();
				int start = q.ContainsKey("pageToken") ? int.Parse(q["pageToken"]) : 0;
				int size = 3;   // páginas pequenas de propósito: testa a paginação
				List<object> page = l.Skip(start).Take(size).Select(f => (object)Meta(f)).ToList();
				Dictionary<string, object> res = J.O("files", page);
				if (start + size < l.Count) res["nextPageToken"] = (start + size).ToString();
				return R(200, res);
			}
			if (p == "/drive/v3/files" && method == "POST")
			{
				GFile f = Create(J.Parse(body), new byte[0]);
				return R(200, J.O("id", f.Id));
			}
			if (p == "/upload/drive/v3/files" && method == "POST" && q["uploadType"] == "multipart")
			{
				if (StorageFull) return R(403, J.O("error", J.O("errors", new object[] { J.O("reason", "storageQuotaExceeded") })));
				string boundary = Regex.Match(type, "boundary=(.+)$").Groups[1].Value;
				byte[] sep = Encoding.ASCII.GetBytes("--" + boundary);
				byte[] crlf2 = Encoding.ASCII.GetBytes("\r\n\r\n");
				int h1 = IndexOf(body, crlf2, 0) + 4;
				int s2 = IndexOf(body, Encoding.ASCII.GetBytes("\r\n--" + boundary), h1);
				Dictionary<string, object> meta = J.Parse(Encoding.UTF8.GetString(body, h1, s2 - h1));
				int h2 = IndexOf(body, crlf2, s2 + 2) + 4;
				int end = IndexOf(body, Encoding.ASCII.GetBytes("\r\n--" + boundary + "--"), h2);
				byte[] data = new byte[end - h2];
				Buffer.BlockCopy(body, h2, data, 0, data.Length);
				return R(200, Meta(Create(meta, data)));
			}
			if (p == "/upload/drive/v3/files" && method == "POST" && q["uploadType"] == "resumable")
			{
				if (StorageFull) return R(403, J.O("error", J.O("errors", new object[] { J.O("reason", "storageQuotaExceeded") })));
				string id = "s" + (nextId++);
				Session s = new Session();
				s.Meta = J.Parse(body);
				s.Total = long.Parse(h["X-Upload-Content-Length"]);
				sessions[id] = s;
				CloudResponse r = R(200, null);
				r.Headers["Location"] = "https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable&upload_id=" + id;
				return r;
			}
			if (p == "/upload/drive/v3/files" && method == "PUT" && q.ContainsKey("upload_id"))
			{
				Session s = sessions[q["upload_id"]];
				string cr = h["Content-Range"];
				Match all = Regex.Match(cr, "^bytes \\*/(\\d+)$");
				if (!all.Success)
				{
					chunkCount++;
					if (chunkCount == DropOnceAtChunk) { DropOnceAtChunk = -1; throw new IOException("conexão caiu (simulado)"); }
					Match m = Regex.Match(cr, "^bytes (\\d+)-(\\d+)/(\\d+)$");
					long start = long.Parse(m.Groups[1].Value);
					if (start > s.Got.Length) return R(400, J.O("error", "faltou parte"));
					s.Got.SetLength(start);
					s.Got.Position = start;
					s.Got.Write(body, 0, body.Length);
				}
				if (s.Got.Length >= s.Total)
				{
					sessions.Remove(q["upload_id"]);
					return R(200, Meta(Create(s.Meta, s.Got.ToArray())));
				}
				CloudResponse r = R(308, null);
				if (s.Got.Length > 0) r.Headers["Range"] = "bytes=0-" + (s.Got.Length - 1);
				return r;
			}
			Match fm = Regex.Match(p, "^/(upload/)?drive/v3/files/([^/]+)$");
			if (fm.Success)
			{
				string id = fm.Groups[2].Value;
				GFile f;
				if (!files.TryGetValue(id, out f)) return R(404, J.O("error", J.O("code", 404)));
				if (method == "DELETE") { files.Remove(id); return R(204, null); }
				if (method == "PATCH") { f.Data = body; f.Version++; f.Modified = DateTime.UtcNow; return R(200, Meta(f)); }
				if (method == "GET" && q.ContainsKey("alt")) return R(200, f.Data);
				if (method == "GET") return R(200, J.O("id", f.Id, "trashed", false));
			}
			return R(400, J.O("error", "rota simulada desconhecida: " + method + " " + p));
		}
	}

	public int Count { get { lock (this) return files.Count; } }
	public void Corrupt(string nameContains) { lock (this) foreach (GFile f in files.Values) if (f.Name.Contains(nameContains)) f.Data = Encoding.ASCII.GetBytes("estragado"); }
}

// ---------------------------------------------------------------- simulador do OneDrive (Graph, pasta do app)
class FakeOneDrive
{
	class OFile { public string Id; public byte[] Data; public string ETag; public DateTime Modified; }
	readonly Dictionary<string, OFile> files = new Dictionary<string, OFile>(StringComparer.OrdinalIgnoreCase);
	class Up { public string Path; public string Behavior; public MemoryStream Got = new MemoryStream(); }
	readonly Dictionary<string, Up> ups = new Dictionary<string, Up>();
	int n = 1;
	public bool TokenLeaked;   // o token foi enviado para o host de download/envio (não pode)
	public bool QuotaForbidden = true;

	static CloudResponse R(int status, object body)
	{
		CloudResponse r = new CloudResponse();
		r.Status = status;
		r.Headers = new WebHeaderCollection();
		r.Body = body == null ? new byte[0] : (body is byte[] ? (byte[])body : Encoding.UTF8.GetBytes(J.Str(body)));
		return r;
	}

	Dictionary<string, object> Meta(string path, OFile f)
	{
		return J.O("id", f.Id, "name", path.Substring(path.LastIndexOf('/') + 1), "size", f.Data.Length, "eTag", f.ETag, "lastModifiedDateTime", f.Modified.ToString("o"),
			"file", J.O("hashes", J.O("quickXorHash", CloudHash.QuickXor(f.Data))));
	}

	OFile Put(string path, byte[] data)
	{
		OFile f;
		if (!files.TryGetValue(path, out f)) { f = new OFile(); f.Id = "i" + (n++); files[path] = f; }
		f.Data = data;
		f.ETag = "\"{" + f.Id + "}," + (n++) + "\"";
		f.Modified = DateTime.UtcNow;
		return f;
	}

	public CloudResponse Handle(string method, Uri u, Dictionary<string, string> h, byte[] body, string type)
	{
		lock (this)
		{
			string host = u.Host;
			if (host.EndsWith(".1drv.com"))
			{
				if (h.ContainsKey("Authorization")) TokenLeaked = true;
				Match dm = Regex.Match(u.AbsolutePath, "^/dl/(.+)$");
				if (dm.Success) { string dl = Uri.UnescapeDataString(dm.Groups[1].Value); return files.ContainsKey(dl) ? R(200, files[dl].Data) : R(404, null); }
				Match um = Regex.Match(u.AbsolutePath, "^/up/(.+)$");
				Up up = ups[um.Groups[1].Value];
				if (method == "GET") return R(200, J.O("nextExpectedRanges", new object[] { up.Got.Length + "-" }));
				Match m = Regex.Match(h["Content-Range"], "^bytes (\\d+)-(\\d+)/(\\d+)$");
				long start = long.Parse(m.Groups[1].Value), total = long.Parse(m.Groups[3].Value);
				up.Got.SetLength(start); up.Got.Position = start; up.Got.Write(body, 0, body.Length);
				if (up.Got.Length < total) return R(202, J.O("nextExpectedRanges", new object[] { up.Got.Length + "-" }));
				ups.Remove(um.Groups[1].Value);
				if (up.Behavior == "fail" && files.ContainsKey(up.Path)) return R(409, J.O("error", J.O("code", "nameAlreadyExists")));
				return R(201, Meta(up.Path, Put(up.Path, up.Got.ToArray())));
			}
			if (!h.ContainsKey("Authorization")) return R(401, null);
			string p = Uri.UnescapeDataString(u.AbsolutePath);
			string query = Uri.UnescapeDataString(u.Query);
			if (p == "/v1.0/me/drive") return QuotaForbidden ? R(403, J.O("error", J.O("code", "accessDenied"))) : R(200, J.O("quota", J.O("total", 5368709120L, "used", 1000L)));
			const string root = "/v1.0/me/drive/special/approot";
			if (p == root) return R(200, J.O("id", "approot", "name", "mimic"));
			Match items = Regex.Match(p, "^/v1.0/me/drive/items/(.+)$");
			if (items.Success && method == "DELETE")
			{
				string id = items.Groups[1].Value;
				string folder = id.StartsWith("d-") ? id.Substring(2) + "/" : null;
				foreach (string k in files.Where(kv => kv.Value.Id == id || (folder != null && kv.Key.StartsWith(folder, StringComparison.OrdinalIgnoreCase))).Select(kv => kv.Key).ToList()) files.Remove(k);
				return R(204, null);
			}
			string rest = p == root + "/children" ? ":/:/children" : (p.StartsWith(root + ":/") ? p.Substring(root.Length) : null);
			if (rest == null) return R(400, J.O("error", "rota simulada: " + p));
			Match c = Regex.Match(rest, "^:/(.*?):/(content|children|createUploadSession)$");
			string path = c.Success ? c.Groups[1].Value.Trim('/') : rest.Substring(2).Trim('/');
			string act = c.Success ? c.Groups[2].Value : "";
			string ifMatch;
			h.TryGetValue("If-Match", out ifMatch);
			if (act == "children")
			{
				string prefix = path.Length == 0 ? "" : path + "/";
				HashSet<string> folders = new HashSet<string>();
				List<object> list = new List<object>();
				foreach (KeyValuePair<string, OFile> kv in files.OrderBy(x => x.Key))
				{
					if (!kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
					string tail = kv.Key.Substring(prefix.Length);
					int slash = tail.IndexOf('/');
					if (slash < 0) list.Add(Meta(kv.Key, kv.Value));
					else if (folders.Add(tail.Substring(0, slash))) list.Add(J.O("id", "d-" + prefix + tail.Substring(0, slash), "name", tail.Substring(0, slash), "folder", J.O("childCount", 1)));
				}
				if (list.Count == 0 && path.Length > 0) return R(404, J.O("error", J.O("code", "itemNotFound")));
				int skip = Regex.IsMatch(query, "skiptoken=(\\d+)") ? int.Parse(Regex.Match(query, "skiptoken=(\\d+)").Groups[1].Value) : 0;
				Dictionary<string, object> res = J.O("value", list.Skip(skip).Take(2).ToList());
				if (skip + 2 < list.Count) res["@odata.nextLink"] = "https://graph.microsoft.com" + root + (path.Length == 0 ? "/children" : ":/" + path + ":/children") + "?$skiptoken=" + (skip + 2);
				return R(200, res);
			}
			if (act == "content" && method == "GET")
			{
				if (!files.ContainsKey(path)) return R(404, null);
				CloudResponse r = R(302, null);
				r.Headers["Location"] = "https://dl.fake.1drv.com/dl/" + Uri.EscapeDataString(path);
				return r;
			}
			if (act == "content" && method == "PUT")
			{
				string behavior = Regex.Match(query, "conflictBehavior=(\\w+)").Groups[1].Value;
				OFile cur;
				files.TryGetValue(path, out cur);
				if (behavior == "fail" && cur != null) return R(409, J.O("error", J.O("code", "nameAlreadyExists")));
				if (!string.IsNullOrEmpty(ifMatch) && (cur == null || cur.ETag != ifMatch)) return R(412, J.O("error", J.O("code", "preconditionFailed")));
				return R(cur == null ? 201 : 200, Meta(path, Put(path, body)));
			}
			if (act == "createUploadSession")
			{
				OFile cur;
				files.TryGetValue(path, out cur);
				if (!string.IsNullOrEmpty(ifMatch) && (cur == null || cur.ETag != ifMatch)) return R(412, null);
				Up up = new Up();
				up.Path = path;
				up.Behavior = Util.S(Util.Dict(J.Parse(body)["item"]), "@microsoft.graph.conflictBehavior");
				string id = "u" + (n++);
				ups[id] = up;
				return R(200, J.O("uploadUrl", "https://up.fake.1drv.com/up/" + id));
			}
			if (act == "" && method == "GET")
			{
				OFile f;
				if (files.TryGetValue(path, out f)) return R(200, Meta(path, f));
				if (files.Keys.Any(k => k.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase))) return R(200, J.O("id", "d", "name", path, "folder", J.O()));
				return R(404, J.O("error", J.O("code", "itemNotFound")));
			}
			if (act == "" && method == "DELETE")
			{
				foreach (string k in files.Keys.Where(k => k.Equals(path, StringComparison.OrdinalIgnoreCase) || k.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase)).ToList()) files.Remove(k);
				return R(204, null);
			}
			return R(400, J.O("error", "rota simulada: " + method + " " + p));
		}
	}

	public int Count { get { lock (this) return files.Count; } }
}

static class TestesNuvem
{
	static Action<string, bool> T;
	static string Tmp;
	static int seq;

	static string NewDir(string name)
	{
		string d = Path.Combine(Tmp, name + "-" + (seq++));
		Directory.CreateDirectory(d);
		return d;
	}

	// Um "PC": dispositivo + pasta de saves própria + conta local sobre o armazenamento compartilhado.
	class Pc
	{
		public string DeviceId, SaveDir, GalleryDir;
		public AccountContext Ctx;
	}

	static Pc NewPc(string name, ICloudProvider cloud)
	{
		Pc pc = new Pc();
		pc.DeviceId = CloudHash.Sha256(Encoding.UTF8.GetBytes(name + seq)).Substring(0, 32);
		pc.SaveDir = NewDir("saves-" + name);
		pc.GalleryDir = NewDir("galeria-" + name);
		Device.ResetForTests(pc.DeviceId);
		pc.Ctx = MimicAccounts.OpenLocal("t-" + name, NewDir("conta-" + name), NewDir("ignorado"));
		pc.Ctx.Cloud = cloud;
		pc.Ctx.Db.Patch("preferences", "cloud", J.O("autoSaves", true));
		return pc;
	}

	static void Use(Pc pc, string gameId)
	{
		Device.ResetForTests(pc.DeviceId);
		SaveBackups.SetCustomFolder(gameId, pc.SaveDir);
		Gallery.DirOverride = pc.GalleryDir;
		MimicAccounts.UseForTests(pc.Ctx);
	}

	static List<string> Files(string gameId)
	{
		List<string> roots;
		return SaveBackups.Files(gameId, "", "", out roots);
	}

	static List<string> Roots(string gameId)
	{
		List<string> roots;
		SaveBackups.Files(gameId, "", "", out roots);
		return roots;
	}

	static string Snap(string gameId)
	{
		return SaveBackups.Backup(gameId, Files(gameId), "envio");
	}

	static Dictionary<string, object> Up(Pc pc, string gameId)
	{
		string zip = Snap(gameId);
		return SaveSync.UploadSnapshot(pc.Ctx, gameId, SaveSync.CloudKey(gameId, ""), SaveBackups.ZipPath(gameId, zip), false, "", "partida", "Jogo Teste");
	}

	static string Fp(string gameId) { return SaveBackups.CurrentFingerprint(gameId, Files(gameId)); }

	public static void Run(Action<string, bool> t)
	{
		T = t;
		Tmp = Path.Combine(Path.GetTempPath(), "mimic-testes-nuvem-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(Tmp);
		CloudLog.Sink = delegate (string m) { };
		CloudHttp.Pause = delegate (TimeSpan x) { };
		MimicAccounts.RootOverride = Path.Combine(Tmp, "accounts");
		MimicNotify.FileOverride = Path.Combine(Tmp, "notifications.json");
		Gallery.DirOverride = Path.Combine(Tmp, "gallery");
		Device.FileOverride = Path.Combine(Tmp, "device.json");
		SaveSync.LegacyFolders = delegate { return new List<string>(); };
		MimicCloud.RegisterHandlers();
		try
		{
			Section("Segurança e utilidades", Basics);
			Section("Mimic Identity (simulado)", Identity);
			Section("Game Saves (pasta local como nuvem)", Saves);
			Section("Falhas e fila", Failures);
			Section("Migração", Migration);
			Section("Galeria", GalleryTests);
			Section("Biblioteca e perfil", Library);
			Section("Google Drive (simulador da API)", GoogleSim);
			Section("OneDrive (simulador da API)", OneDriveSim);
		}
		finally
		{
			CloudHttp.Transport = null;
			try { Directory.Delete(Tmp, true); } catch { }
		}
	}

	static void Section(string name, Action a)
	{
		Console.WriteLine();
		Console.WriteLine("[" + name + "]");
		try { a(); }
		catch (Exception ex) { T(name + ": exceção inesperada " + ex.GetType().Name + ": " + ex.Message + " @ " + (ex.StackTrace ?? "").Split('\n').FirstOrDefault(), false); }
	}

	static bool Throws<E>(Action a) where E : Exception
	{
		try { a(); return false; } catch (E) { return true; } catch { return false; }
	}

	static bool ThrowsKind(CloudErrorKind k, Action a)
	{
		try { a(); return false; } catch (CloudException ex) { return ex.Kind == k; } catch { return false; }
	}

	// ---------------------------------------------------------------- básicos
	static void Basics()
	{
		T("caminho lógico recusa ..", ThrowsKind(CloudErrorKind.Invalid, () => CloudPaths.Check("Saves/../x")));
		T("caminho lógico recusa barra invertida", ThrowsKind(CloudErrorKind.Invalid, () => CloudPaths.Check("Saves\\x")));
		T("caminho lógico aceita o normal", CloudPaths.Check("/Saves/rom-snes-x-1a2b/manifest.json/") == "Saves/rom-snes-x-1a2b/manifest.json");
		T("só HTTPS para hosts conhecidos", CloudHttp.HostAllowed(new Uri("https://www.googleapis.com/x")) && !CloudHttp.HostAllowed(new Uri("http://www.googleapis.com/x")) && !CloudHttp.HostAllowed(new Uri("https://evil.example.com/")) && !CloudHttp.HostAllowed(new Uri("https://googleapis.com.evil.com/")));
		T("log esconde tokens", !CloudLog.Redact("refresh_token=1//abcdefghijklmnop e Bearer ya29.abcdefghijkl").Contains("abcdefghijkl"));
		T("PKCE S256 (vetor da RFC 7636)", Pkce.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk") == "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM");
		T("PKCE verificador com 43..128 caracteres", Pkce.Verifier().Length >= 43 && Pkce.Verifier().Length <= 128);
		T("QuickXorHash de vazio", CloudHash.QuickXor(new byte[0]) == Convert.ToBase64String(new byte[20]));
		T("QuickXorHash muda com o conteúdo", CloudHash.QuickXor(Encoding.ASCII.GetBytes("abc")) != CloudHash.QuickXor(Encoding.ASCII.GetBytes("abd")));
		string vf = Path.Combine(NewDir("cofre"), "c.bin");
		TokenVault.Save(vf, J.O("refresh", "segredo-123"));
		T("credencial cifrada no disco (DPAPI)", !Encoding.UTF8.GetString(File.ReadAllBytes(vf)).Contains("segredo-123") && Util.S(TokenVault.Load(vf), "refresh") == "segredo-123");
		TokenVault.Erase(vf);
		T("credencial apagada", !File.Exists(vf));
		using (LoopbackReceiver lr = new LoopbackReceiver())
		{
			T("listener de login só no loopback e porta dinâmica", lr.Port > 0 && lr.Port != 47831);
		}
		CloudResponse r429 = new CloudResponse(); r429.Status = 429; r429.Headers = new WebHeaderCollection(); r429.Headers["Retry-After"] = "120";
		CloudException e429 = CloudHttp.ErrorOf(r429, "x");
		T("429 vira limite com Retry-After respeitado", e429.Kind == CloudErrorKind.RateLimited && e429.RetryAtUtc > DateTime.UtcNow.AddSeconds(100));
		CloudResponse rf = new CloudResponse(); rf.Status = 403; rf.Body = Encoding.UTF8.GetBytes("{\"error\":{\"errors\":[{\"reason\":\"storageQuotaExceeded\"}]}}");
		T("cota de armazenamento cheia reconhecida", CloudHttp.ErrorOf(rf, "x").Kind == CloudErrorKind.StorageFull);
		T("chave portável: mesma ROM em pastas diferentes", SaveSync.CloudKey("lib_snes_111", "D:\\Jogos\\Super Mario World (USA).sfc") == SaveSync.CloudKey("lib_snes_999", "C:\\Outra\\Super Mario World (USA).sfc"));
		T("chave portável: região diferente é outro save", SaveSync.CloudKey("lib_snes_1", "x\\Super Mario World (USA).sfc") != SaveSync.CloudKey("lib_snes_1", "x\\Super Mario World (Europe).sfc"));
		T("chave portável: mesmo nome em outro sistema é outro save", SaveSync.CloudKey("lib_snes_1", "x\\Game.bin") != SaveSync.CloudKey("lib_genesis_1", "x\\Game.bin"));
		T("chave portável: arquivo avulso (local_) em pastas diferentes", SaveSync.CloudKey("local_snes_9hbuwk", "D:\\ROMs\\Game (Japan).sfc") == SaveSync.CloudKey("local_snes_abc123", "E:\\Outra\\Game (Japan).sfc") && SaveSync.CloudKey("local_snes_9hbuwk", "D:\\ROMs\\Game (Japan).sfc") == SaveSync.CloudKey("lib_snes_zzz", "C:\\x\\Game (Japan).sfc"));
		T("atalho padrão de captura não é o F12 reservado pelo Windows", Screenshots.DefaultHotkey == "ctrl+f12" && !Screenshots.Hotkeys.Contains("f12"));
		T("chave de jogo de loja é o próprio id",SaveSync.CloudKey("pc_steam_620", "") == "pc_steam_620");
		List<string> drop;
		List<Dictionary<string, object>> vs = new List<Dictionary<string, object>>();
		for (int i = 0; i < 6; i++) vs.Add(J.O("id", "v" + i, "created_at", "2026-01-0" + (i + 1) + "T00:00:00Z", "protected", i == 0));
		List<Dictionary<string, object>> kept = SaveSync.Retain(vs, "v5", 2, out drop);
		T("retenção: atual + 2 anteriores + protegidas", kept.Count == 4 && kept.Any(v => Util.S(v, "id") == "v0") && drop.Contains("v1") && drop.Contains("v2") && !drop.Contains("v5"));
		T("retenção nunca apaga a atual, mesmo sendo antiga", !Enumerable.Contains(drop, "v0") && SaveSync.Retain(vs, "v1", 0, out drop).Any(v => Util.S(v, "id") == "v1"));
		Dictionary<string, object> a = J.O("x", J.O("v", 1, "t", "2026-01-02", "dev", "a")), b = J.O("x", J.O("v", 2, "t", "2026-01-01", "dev", "b"), "y", J.O("v", 3, "t", "2026-01-01", "dev", "b"));
		Dictionary<string, object> m = LibrarySync.Merge(a, b);
		T("mesclagem por item (o mais novo vence, nada some)", J.I(Util.Dict(m["x"]), "v", 0) == 1 && m.ContainsKey("y"));
		T("mesclagem é determinística (ordem não importa)", J.Str(LibrarySync.Merge(a, b)) == J.Str(LibrarySync.Merge(b, a)) || J.Str(LibrarySync.Live(LibrarySync.Merge(a, b))) == J.Str(LibrarySync.Live(LibrarySync.Merge(b, a))));
		// banco local: migração preserva dados antigos
		string dbDir = NewDir("db");
		Util.AtomicWrite(Path.Combine(dbDir, "meta.json"), "{\"schema_version\":{\"v\":\"1\"}}");
		Util.AtomicWrite(Path.Combine(dbDir, "sync_queue.json"), "{\"op1\":{\"id\":\"op1\",\"kind\":\"save.upload\",\"state\":\"pending\"}}");
		LocalDb db = new LocalDb(dbDir);
		T("migração do banco preserva a fila e completa campos novos", db.Get("sync_queue", "op1") != null && Util.S(db.Get("sync_queue", "op1"), "attempts") == "0" && db.Meta("schema_version") == LocalDb.SchemaVersion.ToString());
		T("tipo antigo de nuvem removido (sem dependência de app de sincronização)", typeof(SaveSync).Assembly.GetType("ArcadeHub.Cloud") == null);
	}

	// ---------------------------------------------------------------- identidade
	static RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048);

	static string MakeJwt(Dictionary<string, object> claims, string kid)
	{
		string h = CloudHash.B64Url(Encoding.UTF8.GetBytes(J.Str(J.O("alg", "RS256", "kid", kid, "typ", "JWT"))));
		string p = CloudHash.B64Url(Encoding.UTF8.GetBytes(J.Str(claims)));
		byte[] sig = rsa.SignData(Encoding.ASCII.GetBytes(h + "." + p), CryptoConfig.MapNameToOID("SHA256"));
		return h + "." + p + "." + CloudHash.B64Url(sig);
	}

	static long Unix(DateTime t) { return (long)(t - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; }

	static void Identity()
	{
		RSAParameters pub = rsa.ExportParameters(false);
		byte[] jwks = Encoding.UTF8.GetBytes(J.Str(J.O("keys", new object[] { J.O("kid", "k1", "kty", "RSA", "n", CloudHash.B64Url(pub.Modulus), "e", CloudHash.B64Url(pub.Exponent)) })));
		ArcadeHub.Jwt.FetchJwks = delegate (string url) { return jwks; };
		ArcadeHub.Jwt.ClearCache();
		OAuthClient g = new OAuthClient(); g.Provider = "google"; g.ClientId = "123-abc.apps.googleusercontent.com"; g.ClientSecret = "x";
		OAuthClient ms = new OAuthClient(); ms.Provider = "onedrive"; ms.ClientId = "00000000-0000-0000-0000-000000000001"; ms.Tenant = "consumers";
		DateTime now = DateTime.UtcNow;
		Func<string, string, string, string, long, Dictionary<string, object>> claims = (iss, aud, nonce, sub, exp) => J.O("iss", iss, "aud", aud, "nonce", nonce, "sub", sub, "exp", exp, "iat", Unix(now), "email", "j@example.com", "name", "Jogador");
		T("id_token Google válido", Util.S(ArcadeHub.Jwt.Validate(MakeJwt(claims("https://accounts.google.com", g.ClientId, "n1", "111", Unix(now.AddHours(1))), "k1"), g, "n1", now), "sub") == "111");
		T("id_token recusado: audiência errada", ThrowsKind(CloudErrorKind.Auth, () => ArcadeHub.Jwt.Validate(MakeJwt(claims("https://accounts.google.com", "outro", "n1", "111", Unix(now.AddHours(1))), "k1"), g, "n1", now)));
		T("id_token recusado: nonce errado", ThrowsKind(CloudErrorKind.Auth, () => ArcadeHub.Jwt.Validate(MakeJwt(claims("https://accounts.google.com", g.ClientId, "n2", "111", Unix(now.AddHours(1))), "k1"), g, "n1", now)));
		T("id_token recusado: expirado", ThrowsKind(CloudErrorKind.Auth, () => ArcadeHub.Jwt.Validate(MakeJwt(claims("https://accounts.google.com", g.ClientId, "n1", "111", Unix(now.AddHours(-2))), "k1"), g, "n1", now)));
		T("id_token recusado: emissor errado", ThrowsKind(CloudErrorKind.Auth, () => ArcadeHub.Jwt.Validate(MakeJwt(claims("https://evil.example.com", g.ClientId, "n1", "111", Unix(now.AddHours(1))), "k1"), g, "n1", now)));
		string good = MakeJwt(claims("https://accounts.google.com", g.ClientId, "n1", "111", Unix(now.AddHours(1))), "k1");
		string[] parts = good.Split('.');
		string tampered = parts[0] + "." + CloudHash.B64Url(Encoding.UTF8.GetBytes(J.Str(claims("https://accounts.google.com", g.ClientId, "n1", "999", Unix(now.AddHours(1)))))) + "." + parts[2];
		T("id_token recusado: conteúdo alterado (assinatura)", ThrowsKind(CloudErrorKind.Auth, () => ArcadeHub.Jwt.Validate(tampered, g, "n1", now)));
		Dictionary<string, object> mc = claims("https://login.microsoftonline.com/" + OAuthClient.MsaTenant + "/v2.0", ms.ClientId, "n1", "abc", Unix(now.AddHours(1)));
		mc["tid"] = OAuthClient.MsaTenant;
		T("id_token Microsoft (conta pessoal) válido", Util.S(ArcadeHub.Jwt.Validate(MakeJwt(mc, "k1"), ms, "n1", now), "sub") == "abc");
		mc["tid"] = "11111111-2222-3333-4444-555555555555"; mc["iss"] = "https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/v2.0";
		T("id_token Microsoft recusado: conta de outro tenant com app só para pessoais", ThrowsKind(CloudErrorKind.Auth, () => ArcadeHub.Jwt.Validate(MakeJwt(mc, "k1"), ms, "n1", now)));
		LoginResult la = new LoginResult(); la.Provider = "google"; la.Issuer = "https://accounts.google.com"; la.Subject = "111"; la.Email = "x@example.com";
		LoginResult lb = new LoginResult(); lb.Provider = "onedrive"; lb.Issuer = "https://login.microsoftonline.com/t/v2.0"; lb.Subject = "111"; lb.Email = "x@example.com";
		T("mesmo e-mail em provedores diferentes = contas diferentes", la.AccountKey != lb.AccountKey && la.AccountKey.StartsWith("g-") && lb.AccountKey.StartsWith("m-"));

		// fluxo completo pelo navegador simulado (loopback real, troca de código, validação, conta criada)
		string cfg = Path.Combine(NewDir("oauth"), "oauth-clients.json");
		File.WriteAllText(cfg, J.Str(J.O("google", J.O("client_id", g.ClientId, "client_secret", "x"), "microsoft", J.O("client_id", ms.ClientId))));
		OAuthClient.ConfigPath = cfg;
		string seenChallenge = "", seenNonce = "", answer = "code", gsub = "g-sub-1";
		IdentityFlow.Completed = MimicAccounts.OnLogin;
		IdentityFlow.OpenBrowser = delegate (string url)
		{
			Dictionary<string, string> q = new Dictionary<string, string>();
			foreach (string kv in new Uri(url).Query.TrimStart('?').Split('&')) { int e = kv.IndexOf('='); q[Uri.UnescapeDataString(kv.Substring(0, e))] = Uri.UnescapeDataString(kv.Substring(e + 1)); }
			seenChallenge = q["code_challenge"]; seenNonce = q["nonce"];
			string back = q["redirect_uri"] + "/?" + (answer == "code" ? "code=abc123" : "error=" + answer) + "&state=" + Uri.EscapeDataString(q["state"]);
			ThreadPool.QueueUserWorkItem(delegate
			{
				try { HttpWebRequest r = (HttpWebRequest)WebRequest.Create(back); r.Proxy = null; r.Timeout = 8000; using (r.GetResponse()) { } } catch { }
			});
		};
		bool verifierOk = false;
		ProviderSession.PostForm = delegate (string url, Dictionary<string, string> f)
		{
			CloudResponse r = new CloudResponse(); r.Headers = new WebHeaderCollection(); r.Status = 200;
			if (f["grant_type"] == "authorization_code")
			{
				verifierOk = Pkce.Challenge(f["code_verifier"]) == seenChallenge && f["code"] == "abc123";
				bool google = url.Contains("googleapis");
				Dictionary<string, object> c = google ? claims("https://accounts.google.com", g.ClientId, seenNonce, gsub, Unix(DateTime.UtcNow.AddHours(1)))
					: claims("https://login.microsoftonline.com/" + OAuthClient.MsaTenant + "/v2.0", ms.ClientId, seenNonce, "m-sub-1", Unix(DateTime.UtcNow.AddHours(1)));
				if (!google) c["tid"] = OAuthClient.MsaTenant;
				r.Body = Encoding.UTF8.GetBytes(J.Str(J.O("access_token", "at-1", "refresh_token", "rt-1", "expires_in", 3600, "id_token", MakeJwt(c, "k1"),
					"scope", google ? "openid email profile https://www.googleapis.com/auth/drive.appdata" : "openid profile email offline_access Files.ReadWrite.AppFolder")));
			}
			return r;
		};
		Func<string, string> waitFlow = delegate (string provider)
		{
			IdentityFlow.Start(provider, "", "");
			DateTime until = DateTime.UtcNow.AddSeconds(15);
			string st = "";
			while (DateTime.UtcNow < until) { st = Util.S(IdentityFlow.Poll(), "state"); if (st != "pending" && st != "exchanging") break; Thread.Sleep(100); }
			return st;
		};
		T("primeiro login Google (navegador → loopback → token validado)", waitFlow("google") == "ok" && verifierOk);
		T("conta Google ativa e isolada em pasta própria", MimicAccounts.Active.Provider == "google" && MimicAccounts.Active.Dir.Contains("g-") && File.Exists(Path.Combine(MimicAccounts.Active.Dir, "credentials.bin")));
		T("credencial não fica em JSON comum", !Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(MimicAccounts.Active.Dir, "credentials.bin"))).Contains("rt-1"));
		string googleKey = MimicAccounts.Active.Key;
		T("login Microsoft desativado nesta versão", Throws<ApiException>(() => IdentityFlow.Start("onedrive", "", "")));
		gsub = "g-sub-2";
		T("segunda conta Google entra em pasta separada", waitFlow("google") == "ok" && verifierOk && MimicAccounts.Active.Key != googleKey);
		T("alternar entre contas", Throws<ApiException>(() => MimicAccounts.SwitchTo("../x")) == true && Do(() => MimicAccounts.SwitchTo(googleKey)) && MimicAccounts.Active.Key == googleKey);
		T("contas conhecidas listadas sem tokens", MimicAccounts.Known().Count == 2 && !J.Str(MimicAccounts.Known()).Contains("rt-1"));
		answer = "access_denied";
		T("permissão recusada no navegador", waitFlow("google") == "denied");
		answer = "code";
		IdentityFlow.OpenBrowser = delegate (string url) { };
		IdentityFlow.Start("google", "", "");
		IdentityFlow.Cancel();
		T("login cancelado", Util.S(IdentityFlow.Poll(), "state") == "cancelled");
		// renovação e revogação
		ProviderSession s = new ProviderSession(Path.Combine(NewDir("sess"), "c.bin"), g);
		s.SaveTokens(J.O("access_token", "velho", "refresh_token", "rt", "expires_in", 1), "x");
		s.Invalidate();
		ProviderSession.PostForm = delegate (string url, Dictionary<string, string> f)
		{
			CloudResponse r = new CloudResponse(); r.Status = 200; r.Headers = new WebHeaderCollection();
			r.Body = Encoding.UTF8.GetBytes(J.Str(J.O("access_token", "novo", "expires_in", 3600)));
			return r;
		};
		T("sessão renovada sozinha com o refresh token", s.AccessToken() == "novo" && s.HasCredentials);
		s.Invalidate();
		ProviderSession.PostForm = delegate (string url, Dictionary<string, string> f)
		{
			CloudResponse r = new CloudResponse(); r.Status = 400; r.Headers = new WebHeaderCollection();
			r.Body = Encoding.UTF8.GetBytes("{\"error\":\"invalid_grant\"}");
			return r;
		};
		T("acesso revogado no provedor pede novo login", ThrowsKind(CloudErrorKind.Auth, () => s.AccessToken()) && s.AuthRequired);
		MimicAccounts.ContinueAsGuest();
		T("modo convidado", MimicAccounts.Mode == "guest" && MimicAccounts.Active.IsGuest);
		Dictionary<string, object> chk = SaveSync.Check(MimicAccounts.Active, "pc_x_1", "pc_x_1", "", false, "");
		T("convidado joga sem nuvem", Util.S(chk, "action") == "play");
	}

	static bool Do(Action a) { a(); return true; }

	// ---------------------------------------------------------------- saves
	static void Saves()
	{
		LocalStorageProvider shared = new LocalStorageProvider(NewDir("nuvem"));
		const string game = "pc_teste_1";
		string key = SaveSync.CloudKey(game, "");
		Pc a = NewPc("A", shared), b = NewPc("B", shared);
		Use(a, game);
		File.WriteAllText(Path.Combine(a.SaveDir, "slot1.sav"), "progresso 1");
		File.WriteAllText(Path.Combine(a.SaveDir, "slot2.sav"), "progresso extra");
		string zip = Snap(game);
		T("captura de save (pacote com SHA-256 por arquivo)", zip.Length > 0 && SaveSet.ReadManifest(SaveBackups.ZipPath(game, zip)) != null);
		Dictionary<string, object> r1 = SaveSync.UploadSnapshot(a.Ctx, game, key, SaveBackups.ZipPath(game, zip), false, "", "partida", "Jogo Teste");
		SaveSync.Remote rm = SaveSync.ReadRemote(a.Ctx, key);
		T("envio inicial cria versão + manifesto", Util.S(r1, "result") == "uploaded" && rm.Data != null && rm.Versions.Count == 1 && shared.GetFileMetadata(SaveSync.VersionPath(key, rm.Current)) != null);
		T("manifesto tem hash, tamanho, dispositivo e versão anterior", Util.S(rm.CurrentEntry, "sha256").Length == 64 && J.L(rm.CurrentEntry, "size_bytes") > 0 && Util.S(rm.CurrentEntry, "device_id") == a.DeviceId && rm.Data.ContainsKey("previous_version"));
		T("reenviar o mesmo save não duplica", Util.S(Up(a, game), "result") == "already");
		string v1 = rm.Current;
		File.WriteAllText(Path.Combine(a.SaveDir, "slot1.sav"), "progresso 2");
		Dictionary<string, object> r2 = Up(a, game);
		rm = SaveSync.ReadRemote(a.Ctx, key);
		T("atualização preserva a versão anterior", Util.S(r2, "result") == "uploaded" && rm.Versions.Count == 2 && Util.S(rm.Data, "previous_version") == v1 && rm.Versions.Any(v => Util.S(v, "id") == v1));
		// PC B: primeira vez, sem save local -> baixa
		Use(b, game);
		Dictionary<string, object> c = SaveSync.Check(b.Ctx, game, key, Fp(game), Files(game).Count > 0, "Jogo Teste");
		T("PC novo sem save: a nuvem manda baixar", Util.S(c, "action") == "download");
		SaveSync.RestoreFromCloud(b.Ctx, game, key, "", Files(game), Roots(game));
		T("restauração pela API recria os arquivos", File.Exists(Path.Combine(b.SaveDir, "slot1.sav")) && File.ReadAllText(Path.Combine(b.SaveDir, "slot1.sav")) == "progresso 2" && File.ReadAllText(Path.Combine(b.SaveDir, "slot2.sav")) == "progresso extra");
		T("depois de restaurar está em dia", Util.S(SaveSync.Check(b.Ctx, game, key, Fp(game), true, ""), "status") == "up_to_date");
		SaveSync.RestoreFromCloud(b.Ctx, game, key, v1, Files(game), Roots(game));
		T("backup anterior recuperado (versão 1)", File.ReadAllText(Path.Combine(b.SaveDir, "slot1.sav")) == "progresso 1");
		T("restaurar versão antiga não finge estar em dia", Util.S(SaveSync.Check(b.Ctx, game, key, Fp(game), true, ""), "status") != "up_to_date");
		SaveSync.RestoreFromCloud(b.Ctx, game, key, "", Files(game), Roots(game));
		// A muda (nuvem fica mais nova); B não mudou -> B baixa sem perguntar
		Use(a, game);
		File.WriteAllText(Path.Combine(a.SaveDir, "slot1.sav"), "progresso 3 (A)");
		Up(a, game);
		Use(b, game);
		T("só a nuvem mudou: baixa sozinho", Util.S(SaveSync.Check(b.Ctx, game, key, Fp(game), true, ""), "action") == "download");
		SaveSync.RestoreFromCloud(b.Ctx, game, key, "", Files(game), Roots(game));
		// conflito: os dois mudam offline
		Use(a, game);
		File.WriteAllText(Path.Combine(a.SaveDir, "slot1.sav"), "A jogou offline");
		Use(b, game);
		File.WriteAllText(Path.Combine(b.SaveDir, "slot1.sav"), "B jogou offline");
		Use(a, game);
		T("PC A envia primeiro", Util.S(Up(a, game), "result") == "uploaded");
		Use(b, game);
		Dictionary<string, object> rb = Up(b, game);
		T("PC B detecta conflito em vez de sobrescrever", Util.S(rb, "result") == "conflict" && b.Ctx.Db.Get("sync_conflicts", key) != null);
		T("a nuvem continua com o save de A", File.Exists(Path.Combine(a.SaveDir, "slot1.sav")) && Encoding.UTF8.GetString(ExtractSlot(b, game, key, "")) == "A jogou offline");
		Dictionary<string, object> cb = SaveSync.Check(b.Ctx, game, key, Fp(game), true, "Jogo Teste");
		T("antes de jogar, B é perguntado (com dados dos dois lados)", Util.S(cb, "action") == "ask" && Util.Dict(cb["conflict"]).ContainsKey("remote_device") && Util.Dict(cb["conflict"]).ContainsKey("local_at"));
		T("'decidir depois' não muda nada", Util.S(SaveSync.Resolve(b.Ctx, game, key, "later", Files(game), Roots(game), ""), "result") == "later" && b.Ctx.Db.Get("sync_conflicts", key) != null && File.ReadAllText(Path.Combine(b.SaveDir, "slot1.sav")) == "B jogou offline");
		string cloudBefore = SaveSync.ReadRemote(b.Ctx, key).Current;
		SaveSync.Resolve(b.Ctx, game, key, "keep_both", Files(game), Roots(game), "Jogo Teste");
		SaveSync.Remote after = SaveSync.ReadRemote(b.Ctx, key);
		bool cloudVersionProtected = after.Versions.Any(v => Util.S(v, "id") == cloudBefore && Util.B(v, "protected"));
		bool localCopyOfCloud = SaveBackups.List(game).Select(x => Util.Dict(x)).Any(x => Util.S(x, "file").Contains("-conflito"));
		T("manter os dois: nenhum save descartado", cloudVersionProtected && localCopyOfCloud && Encoding.UTF8.GetString(ExtractSlot(b, game, key, "")) == "B jogou offline" && b.Ctx.Db.Get("sync_conflicts", key) == null);
		// manter o da nuvem
		Use(a, game);
		SaveSync.RestoreFromCloud(a.Ctx, game, key, "", Files(game), Roots(game));
		File.WriteAllText(Path.Combine(a.SaveDir, "slot1.sav"), "A de novo");
		Use(b, game);
		File.WriteAllText(Path.Combine(b.SaveDir, "slot1.sav"), "B de novo");
		Up(b, game);
		Use(a, game);
		SaveSync.Check(a.Ctx, game, key, Fp(game), true, "");
		SaveSync.Resolve(a.Ctx, game, key, "keep_cloud", Files(game), Roots(game), "");
		T("manter o da nuvem: aplica e guarda o local antes", File.ReadAllText(Path.Combine(a.SaveDir, "slot1.sav")) == "B de novo" && SaveBackups.List(game).Select(x => Util.Dict(x)).Count(x => Util.S(x, "file").Contains("-conflito")) >= 2);
		// retenção configurável
		a.Ctx.Db.Patch("preferences", "cloud", J.O("retention", 1));
		for (int i = 0; i < 3; i++) { File.WriteAllText(Path.Combine(a.SaveDir, "slot2.sav"), "ret " + i); Up(a, game); }
		SaveSync.Remote rr = SaveSync.ReadRemote(a.Ctx, key);
		int unprotected = rr.Versions.Count(v => !Util.B(v, "protected"));
		T("retenção configurável (1 anterior) e protegidas ficam", unprotected == 2 && rr.Versions.Count(v => Util.B(v, "protected")) >= 1);
		T("arquivos das versões descartadas foram limpos", shared.ListFiles("Saves/" + key + "/versions").Count == rr.Versions.Count);
		// save corrompido
		File.WriteAllText(Path.Combine(shared.Root, "Saves", key, "versions", rr.Current + ".zip"), "corrompido");
		Use(b, game);
		string beforeLocal = File.ReadAllText(Path.Combine(b.SaveDir, "slot1.sav"));
		T("save corrompido na nuvem é recusado", ThrowsKind(CloudErrorKind.Integrity, () => SaveSync.RestoreFromCloud(b.Ctx, game, key, "", Files(game), Roots(game))));
		T("…e o save local fica intacto", File.ReadAllText(Path.Combine(b.SaveDir, "slot1.sav")) == beforeLocal);
		// pacote malicioso (zip slip / caminho absoluto)
		string evilDir = SaveBackups.FolderOf(game);
		string evil = Path.Combine(evilDir, "20990101-000000-nuvem-x.zip");
		using (ZipArchive z = ZipFile.Open(evil, ZipArchiveMode.Create))
		{
			byte[] payload = Encoding.ASCII.GetBytes("malicioso");
			using (Stream s = z.CreateEntry("f0").Open()) s.Write(payload, 0, payload.Length);
			using (StreamWriter w = new StreamWriter(z.CreateEntry("arcadehub-save.json").Open()))
				w.Write(J.Str(J.O("format", 2, "fingerprint", "x", "files", new object[] { J.O("entry", "f0", "token", "{custom}", "rel", "..\\..\\fora.txt", "size", payload.Length, "sha256", CloudHash.Sha256(payload)) })));
		}
		T("pacote malicioso (zip slip) recusado sem escrever nada", Throws<ApiException>(() => SaveBackups.Restore(game, Path.GetFileName(evil), Roots(game))) && !File.Exists(Path.Combine(Path.GetDirectoryName(b.SaveDir), "fora.txt")));
		File.Delete(evil);
		using (ZipArchive z = ZipFile.Open(evil, ZipArchiveMode.Create))
		{
			byte[] payload = Encoding.ASCII.GetBytes("exe");
			using (Stream s = z.CreateEntry("f0").Open()) s.Write(payload, 0, payload.Length);
			using (StreamWriter w = new StreamWriter(z.CreateEntry("arcadehub-save.json").Open()))
				w.Write(J.Str(J.O("format", 2, "fingerprint", "x", "files", new object[] { J.O("entry", "f0", "token", "{custom}", "rel", "virus.exe", "size", payload.Length, "sha256", CloudHash.Sha256(payload)) })));
		}
		T("pacote com executável não é restaurado", Throws<ApiException>(() => SaveBackups.Restore(game, Path.GetFileName(evil), Roots(game))) && !File.Exists(Path.Combine(b.SaveDir, "virus.exe")));
		File.Delete(evil);
		// arquivo remoto apagado pelo usuário no site do provedor
		Use(a, game);
		SaveSync.MarkSynced(a.Ctx, key, Fp(game), "x");
		shared.DeleteFile(SaveSync.ManifestPath(key));
		foreach (CloudFile f in shared.ListFiles("Saves/" + key + "/versions")) shared.DeleteFile(f.Path);
		Dictionary<string, object> gone = SaveSync.Check(a.Ctx, game, key, Fp(game), true, "");
		T("nuvem apagada por fora: joga com o local e avisa", Util.S(gone, "action") == "play" && Util.S(gone, "status") == "remote_missing");
		T("…e o próximo envio recria a nuvem", Util.S(Up(a, game), "result") == "uploaded" && SaveSync.ReadRemote(a.Ctx, key).Data != null);
		// manifesto apagado mas versões ainda lá: reconstrói sem perder
		shared.DeleteFile(SaveSync.ManifestPath(key));
		File.WriteAllText(Path.Combine(shared.Root, "Saves", key, "manifest.json"), "{ lixo");
		T("manifesto danificado é reconstruído a partir das versões", SaveSync.ReadRemote(a.Ctx, key).Versions.Count >= 1);
		T("restauração bloqueada com o jogo aberto (verificação existe)", typeof(Playtime).GetMethod("IsRunning") != null);
	}

	static byte[] ExtractSlot(Pc pc, string game, string key, string version)
	{
		SaveSync.Remote rm = SaveSync.ReadRemote(pc.Ctx, key);
		byte[] zip = pc.Ctx.Cloud.DownloadFile(SaveSync.VersionPath(key, string.IsNullOrEmpty(version) ? rm.Current : version), 1 << 26);
		using (ZipArchive z = new ZipArchive(new MemoryStream(zip)))
		{
			Dictionary<string, object> man;
			using (StreamReader r = new StreamReader(z.GetEntry("arcadehub-save.json").Open())) man = J.Parse(r.ReadToEnd());
			string entry = Util.List(man["files"]).Select(Util.Dict).First(f => Util.S(f, "rel") == "slot1.sav")["entry"].ToString();
			using (Stream s = z.GetEntry(entry).Open()) using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
		}
	}

	// ---------------------------------------------------------------- falhas
	static void Failures()
	{
		LocalStorageProvider shared = new LocalStorageProvider(NewDir("nuvem-f"));
		FaultyProvider fp = new FaultyProvider(shared);
		const string game = "pc_teste_2";
		string key = SaveSync.CloudKey(game, "");
		Pc a = NewPc("F", fp);
		Use(a, game);
		File.WriteAllText(Path.Combine(a.SaveDir, "s.sav"), "um");
		SyncQueue q = MimicCloud.QueueFor(a.Ctx);
		string zip = Snap(game);
		q.Enqueue("save.upload", "save|" + key, J.O("gameId", game, "key", key, "zip", zip));
		q.Enqueue("save.upload", "save|" + key, J.O("gameId", game, "key", key, "zip", zip));
		T("fila não duplica operações do mesmo jogo", q.PendingCount == 1);
		fp.Fault = (op, path) => new CloudException(CloudErrorKind.Offline, "sem rede (simulado)");
		q.RunDue();
		T("sem internet: operação fica pendente, sem perda", q.PendingCount == 1 && q.Condition == "offline" && File.Exists(Path.Combine(a.SaveDir, "s.sav")));
		T("…com espera antes de tentar de novo", J.T(q.Pending()[0], "not_before") > DateTime.UtcNow);
		Dictionary<string, object> chk = SaveSync.Check(a.Ctx, game, key, Fp(game), true, "");
		T("sem internet o jogo abre mesmo assim", Util.S(chk, "action") == "play" && Util.S(chk, "status") == "offline");
		// aplicativo fechado no meio: a operação "rodando" volta para a fila
		string opId = Util.S(q.Pending()[0], "id");
		a.Ctx.Db.Patch("sync_queue", opId, J.O("state", "running"));
		SyncQueue reopened = new SyncQueue(a.Ctx);
		T("app fechado durante a sincronização: retoma ao abrir", Util.S(a.Ctx.Db.Get("sync_queue", opId), "state") == "pending");
		// volta a internet
		fp.Fault = delegate { return null; };
		q.RetryNow();
		int ok = q.RunDue();
		T("reconexão: pendências sobem sozinhas", ok == 1 && q.PendingCount == 0 && SaveSync.ReadRemote(a.Ctx, key).Data != null);
		// envio interrompido no meio do arquivo
		File.WriteAllText(Path.Combine(a.SaveDir, "s.sav"), "dois");
		string cur = SaveSync.ReadRemote(a.Ctx, key).Current;
		fp.Fault = (op, path) => op == "upload" && path.Contains("/versions/") ? new CloudException(CloudErrorKind.Offline, "caiu no meio") : null;
		T("envio interrompido não troca a versão atual", ThrowsKind(CloudErrorKind.Offline, () => Up(a, game)) && SaveSync.ReadRemote(a.Ctx, key).Current == cur);
		// falha ao gravar o manifesto (a versão nova já subiu)
		fp.Fault = (op, path) => (op == "update" || op == "upload") && path.EndsWith("manifest.json") ? new CloudException(CloudErrorKind.Server, "erro 503 (simulado)") : null;
		T("falha no manifesto: a versão atual continua a antiga", ThrowsKind(CloudErrorKind.Server, () => Up(a, game)) && SaveSync.ReadRemote(a.Ctx, key).Current == cur);
		fp.Fault = delegate { return null; };
		T("…e na próxima tentativa conclui", Util.S(Up(a, game), "result") == "uploaded" && SaveSync.ReadRemote(a.Ctx, key).Current != cur);
		// download interrompido
		fp.Fault = (op, path) => op == "download" && path.Contains("/versions/") ? new CloudException(CloudErrorKind.Offline, "caiu") : null;
		string before = File.ReadAllText(Path.Combine(a.SaveDir, "s.sav"));
		T("download interrompido não mexe no save local", ThrowsKind(CloudErrorKind.Offline, () => SaveSync.RestoreFromCloud(a.Ctx, game, key, "", Files(game), Roots(game))) && File.ReadAllText(Path.Combine(a.SaveDir, "s.sav")) == before);
		// armazenamento cheio
		File.WriteAllText(Path.Combine(a.SaveDir, "s.sav"), "três");
		fp.Fault = (op, path) => op == "upload" ? new CloudException(CloudErrorKind.StorageFull, "cheio (simulado)") : null;
		q.Enqueue("save.upload", "save|" + key, J.O("gameId", game, "key", key, "zip", Snap(game)));
		q.RunDue();
		T("armazenamento cheio: pausa, avisa e guarda tudo local", q.Condition == "storage_full" && q.PendingCount == 1 && MimicNotify.List().Any(n => Util.S(Util.Dict(n), "group") == "storage"));
		// limite de uso
		fp.Fault = (op, path) => { CloudException e = new CloudException(CloudErrorKind.RateLimited, "limite (simulado)"); e.RetryAtUtc = DateTime.UtcNow.AddMinutes(7); return e; };
		q.RetryNow();
		q.RunDue();
		T("limite da API: respeita a hora de tentar de novo", q.Condition == "rate_limited" && J.T(q.Pending()[0], "not_before") >= DateTime.UtcNow.AddMinutes(6));
		// sessão perdida
		fp.Fault = (op, path) => new CloudException(CloudErrorKind.Auth, "sessão expirou (simulado)");
		q.RetryNow();
		q.RunDue();
		T("autorização revogada: estado 'entre de novo', fila preservada", q.Condition == "auth_required" && q.PendingCount == 1);
		fp.Fault = delegate { return null; };
		q.RetryNow();
		q.RunDue();
		T("tudo volta ao normal depois", q.PendingCount == 0);
		a.Ctx.Db.Patch("preferences", "cloud", J.O("paused", true));
		q.Enqueue("stats.playtime", "playtime", new Dictionary<string, object>());
		T("pausar sincronização segura a fila", q.RunDue() == 0 && q.PendingCount == 1);
		a.Ctx.Db.Patch("preferences", "cloud", J.O("paused", false));
		q.RunDue();
	}

	// ---------------------------------------------------------------- migração
	static void Migration()
	{
		const string game = "pc_legado_1";
		string legacyKey = SaveSync.LegacyKey(game);
		LocalStorageProvider shared = new LocalStorageProvider(NewDir("nuvem-m"));
		Pc a = NewPc("M", shared);
		Use(a, game);
		File.WriteAllText(Path.Combine(a.SaveDir, "old.sav"), "save da versão antiga");
		string zip = Snap(game);
		string fp = Util.S(SaveSet.ReadManifest(SaveBackups.ZipPath(game, zip)), "fingerprint");
		// "modo pasta" antigo: <pasta do Drive>\Arcade Hub\saves\<chave>\<data>__<fp>__<pc>.zip
		string driveRoot = NewDir("meu-drive");
		string legacyDir = Path.Combine(driveRoot, "Arcade Hub", "saves", legacyKey);
		Directory.CreateDirectory(legacyDir);
		string legacyFile = Path.Combine(legacyDir, "20260101120000__" + fp.Substring(0, 16) + "__pc-antigo.zip");
		File.Copy(SaveBackups.ZipPath(game, zip), legacyFile);
		SaveSync.LegacyFolders = delegate { return new List<string> { driveRoot }; };
		int n = SaveSync.ImportLegacy(a.Ctx, game, SaveSync.CloudKey(game, ""));
		SaveSync.LegacyFolders = delegate { return new List<string>(); };
		T("backups da arquitetura antiga importados para a nova", n == 1 && SaveSync.ReadRemote(a.Ctx, SaveSync.CloudKey(game, "")).Data != null);
		T("arquivos antigos preservados (nada apagado)", File.Exists(legacyFile));
		T("cópia local da importação guardada", SaveBackups.List(game).Select(x => Util.Dict(x)).Any(x => Util.S(x, "file").Contains("importado")));
		// estado antigo ("já sincronizado")
		Directory.CreateDirectory(Path.Combine(Store.Dir, "cloud"));
		File.WriteAllText(Path.Combine(Store.Dir, "cloud", "state.json"), J.Str(J.O("pc_legado_2", J.O("fp", new string('a', 64), "at", "2026-01-01T00:00:00Z"))));
		T("estado da versão antiga vira base da comparação", SaveSync.ImportLegacyState(a.Ctx) == 1 && SaveSync.BaseFp(SaveSync.State(a.Ctx, "pc_legado_2")) == new string('a', 64));
		T("importação do estado roda uma vez só", SaveSync.ImportLegacyState(a.Ctx) == 0);
	}

	// ---------------------------------------------------------------- galeria
	static void GalleryTests()
	{
		LocalStorageProvider shared = new LocalStorageProvider(NewDir("nuvem-g"));
		Pc a = NewPc("GA", shared), b = NewPc("GB", shared);
		Use(a, "pc_g_1");
		string shotDir = NewDir("capturas");   // nada é criado na pasta Imagens real
		string png = Path.Combine(shotDir, "2026-11-30 10-00-00.png");
		try
		{
			using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(640, 360))
			{
				using (System.Drawing.Graphics gr = System.Drawing.Graphics.FromImage(bmp)) gr.Clear(System.Drawing.Color.FromArgb(200, 30, 40));
				bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
			}
			Dictionary<string, object> it = Gallery.Add(png, "pc_g_1", "Jogo de Teste");
			string id = Util.S(it, "id");
			T("captura registrada com metadados (simulada: arquivo gerado no teste)", Gallery.ValidId(id) && J.I(it, "width", 0) == 640 && Util.S(it, "sha256").Length == 64 && Util.S(it, "format") == "png");
			T("miniatura gerada", Gallery.Image(a.Ctx, "thumb", id) != null);
			Gallery.QueueUpload(a.Ctx, id);
			MimicCloud.QueueFor(a.Ctx).RunDue();
			MimicCloud.QueueFor(a.Ctx).RunDue();
			T("upload de screenshot + índice do dispositivo", shared.ListFiles("Screenshots/_index").Count == 1 && Util.S(a.Ctx.Db.Get("screenshot_sync", id), "status") == "synced");
			// outro PC
			Use(b, "pc_g_1");
			Gallery.RefreshRemote(b.Ctx);
			Dictionary<string, object> seen = Gallery.List(b.Ctx).FirstOrDefault(x => Util.S(x, "id") == id);
			T("galeria recuperada em outro PC (sem baixar imagens)", seen != null && Util.B(seen, "other_device") && !Util.B(seen, "local"));
			byte[] full = Gallery.Image(b.Ctx, "full", id);
			T("imagem baixada sob demanda e conferida", full != null && CloudHash.Sha256(full) == Util.S(it, "sha256"));
			Gallery.SetFavorite(b.Ctx, id, true);
			T("favoritar imagem de outro PC", Util.B(Gallery.List(b.Ctx).First(x => Util.S(x, "id") == id), "favorite"));
			// exclusão autorizada (da nuvem)
			Use(a, "pc_g_1");
			Gallery.Delete(a.Ctx, id, false, true);
			MimicCloud.QueueFor(a.Ctx).RunDue();
			Use(b, "pc_g_1");
			Gallery.RefreshRemote(b.Ctx);
			T("exclusão autorizada some da nuvem e dos outros PCs", shared.GetFileMetadata(Gallery.RemotePath(it)) == null && !Gallery.List(b.Ctx).Any(x => Util.S(x, "id") == id));
			T("…mas a cópia local de quem pediu fica", File.Exists(png));
			Use(a, "pc_g_1");
			string outDir = NewDir("export");
			T("exportar para uma pasta", Gallery.ExportTo(a.Ctx, new string[] { id }, outDir) == 1 && Directory.GetFiles(outDir).Length == 1);
		}
		finally
		{
			try { Directory.Delete(shotDir, true); } catch { }
		}
	}

	// ---------------------------------------------------------------- biblioteca e perfil
	static void Library()
	{
		LocalStorageProvider shared = new LocalStorageProvider(NewDir("nuvem-l"));
		Pc a = NewPc("LA", shared), b = NewPc("LB", shared);
		Use(a, "x");
		object gamesA = new object[]
		{
			J.O("id", "lib_snes_123", "title", "Super Mario World", "system", "snes", "folderPath", "D:\\Jogos\\SNES\\Super Mario World (USA).sfc", "fileName", "Super Mario World (USA).sfc"),
			J.O("id", "pc_steam_620", "title", "Portal 2", "system", "pc", "pcStore", "steam", "storeId", "620")
		};
		Dictionary<string, object> ra = LibrarySync.Sync(a.Ctx, J.O("favorites", new object[] { "lib_snes_123", "pc_steam_620" }, "collections", J.O("RPG", new object[] { "lib_snes_123" }), "games", gamesA));
		byte[] doc = shared.DownloadFile(LibrarySync.DocPath, 1 << 20);
		T("biblioteca sobe sem caminhos absolutos", !Encoding.UTF8.GetString(doc).Contains("D:\\\\Jogos") && !Encoding.UTF8.GetString(doc).Contains("D:\\Jogos") && Encoding.UTF8.GetString(doc).Contains("Super Mario World"));
		Use(b, "x");
		Dictionary<string, object> rb = LibrarySync.Sync(b.Ctx, J.O("favorites", new object[0], "collections", J.O(), "games", new object[0]));
		T("PC novo recebe favoritos e coleções", Util.List(rb["favorites"]).Count == 2 && Util.Dict(rb["collections"]).ContainsKey("RPG"));
		T("jogos da conta que não estão instalados neste PC aparecem", Util.List(rb["notInstalled"]).Count == 2);
		// edições offline nos dois PCs são somadas
		Use(a, "x");
		LibrarySync.Sync(a.Ctx, J.O("favorites", new object[] { "lib_snes_123", "pc_steam_620", "pc_gog_1" }, "collections", J.O("RPG", new object[] { "lib_snes_123" }), "games", gamesA));
		Use(b, "x");
		Dictionary<string, object> rb2 = LibrarySync.Sync(b.Ctx, J.O("favorites", new object[] { "pc_steam_620" }, "collections", J.O("RPG", new object[] { "lib_snes_123" }), "games", new object[0]));
		List<string> favs = Util.List(rb2["favorites"]).Select(x => x.ToString()).OrderBy(x => x).ToList();
		T("alterações dos dois PCs mescladas (adicionou lá, removeu aqui)", favs.SequenceEqual(new string[] { "pc_gog_1", "pc_steam_620" }));
		// perfil
		Use(a, "x");
		MimicProfile.Save(a.Ctx, J.O("username", "ShadowPlayer", "bio", "<script>x</script>oi", "banner", "night"));
		MimicCloud.QueueFor(a.Ctx).RunDue();
		Dictionary<string, object> prof = MimicProfile.Local(a.Ctx);
		T("perfil criado (nickname, sem tags, sem tokens)", Util.S(prof, "username") == "ShadowPlayer" && !Util.S(prof, "bio").Contains("<") && !J.Str(prof).Contains("refresh"));
		T("nickname curto recusado", Throws<ApiException>(() => MimicProfile.Save(a.Ctx, J.O("username", "x"))));
		Use(b, "x");
		Dictionary<string, object> rec = MimicProfile.FetchRemote(b.Ctx);
		T("perfil existente recuperado em outro PC", rec != null && Util.S(rec, "username") == "ShadowPlayer" && Util.S(rec, "profile_id") == Util.S(prof, "profile_id"));
		Dictionary<string, object> lvl = LibrarySync.Level(3600 * 10);
		T("nível/XP vêm do tempo de jogo real", J.L(lvl, "xp") == 600 && J.I(lvl, "level", 0) == 3);
		MimicDevices.Announce(b.Ctx);
		Use(a, "x");
		MimicDevices.Announce(a.Ctx);
		T("dispositivos registrados na conta", MimicDevices.List(a.Ctx).Count == 2);
		// isolamento entre contas
		Pc other = NewPc("LX", new LocalStorageProvider(NewDir("nuvem-outra")));
		T("contas isoladas: a outra conta não vê nada", other.Ctx.Cloud.GetFileMetadata(LibrarySync.DocPath) == null && other.Ctx.Db.Get("profile", "self") == null);
		// excluir dados da nuvem (pedido explícito)
		int wiped = a.Ctx.Cloud.DeleteAllAppData();
		T("excluir dados do mimic na nuvem (só a área do app)", wiped > 0 && shared.GetFileMetadata(LibrarySync.DocPath) == null && MimicProfile.Local(a.Ctx) != null);
	}

	// ---------------------------------------------------------------- simuladores das APIs
	static void GoogleSim()
	{
		FakeDrive fake = new FakeDrive();
		CloudHttp.Transport = fake.Handle;
		FakeTokens tok = new FakeTokens();
		tok.Current = "tok-valid";
		GoogleDriveProvider g = new GoogleDriveProvider(tok);
		const string game = "pc_gsim_1";
		string key = SaveSync.CloudKey(game, "");
		Pc a = NewPc("GS", g);
		Use(a, game);
		File.WriteAllText(Path.Combine(a.SaveDir, "a.sav"), "drive 1");
		T("Drive: envio multipart + manifesto (appDataFolder, appProperties)", Util.S(Up(a, game), "result") == "uploaded" && fake.Count == 2);
		for (int i = 0; i < 4; i++) g.UploadFile("Saves/" + key + "/extra" + i + ".json", Encoding.ASCII.GetBytes("{}"), "application/json");
		T("Drive: listagem com paginação", g.ListFiles("Saves/" + key).Count == 5);
		T("Drive: nome repetido não é identificador (busca por caminho exato)", g.GetFileMetadata("Saves/" + key + "/extra1.json") != null && g.GetFileMetadata("Saves/" + key + "/extra9.json") == null);
		T("Drive: criar o que já existe é conflito", ThrowsKind(CloudErrorKind.Conflict, () => g.UploadFile("Saves/" + key + "/extra1.json", new byte[1], null)));
		File.WriteAllText(Path.Combine(a.SaveDir, "a.sav"), "drive 2");
		T("Drive: atualização (files.update) mantém versão anterior", Util.S(Up(a, game), "result") == "uploaded" && SaveSync.ReadRemote(a.Ctx, key).Versions.Count == 2);
		// arquivo grande: envio retomável com queda no meio
		byte[] big = new byte[6 * 1024 * 1024 + 123];
		new Random(1).NextBytes(big);
		fake.DropOnceAtChunk = 2;
		CloudFile bf = g.UploadFile("Saves/" + key + "/big.bin", big, "application/octet-stream");
		T("Drive: envio retomável sobrevive a queda de conexão", bf.Size == big.Length && g.VerifyFile(bf, big) && CloudHash.Sha256(g.DownloadFile("Saves/" + key + "/big.bin", big.Length + 1)) == CloudHash.Sha256(big));
		T("Drive: arquivo baixado acima do limite é recusado", ThrowsKind(CloudErrorKind.Integrity, () => g.DownloadFile("Saves/" + key + "/big.bin", 1000)));
		// sessão expirada no meio
		fake.ExpiredToken = "tok-valid";
		tok.Current = "tok-valid";
		FakeTokens t2 = tok;
		fake.ExpiredToken = "tok-old";
		t2.Current = "tok-old";
		bool renewed = g.GetFileMetadata(SaveSync.ManifestPath(key)) != null && t2.Invalidated == 1;
		T("Drive: 401 renova o token e repete", renewed);
		fake.ExpiredToken = "";
		// limite: Retry-After curto é esperado; longo vira erro com hora marcada
		fake.RateLimitNext = 1; fake.RetryAfter = 2;
		T("Drive: 429 com Retry-After curto é repetido sozinho", g.GetFileMetadata(SaveSync.ManifestPath(key)) != null);
		fake.RateLimitNext = 10; fake.RetryAfter = 300;
		T("Drive: 429 com espera longa vira 'limite atingido'", ThrowsKind(CloudErrorKind.RateLimited, () => g.GetFileMetadata(SaveSync.ManifestPath(key))));
		fake.RateLimitNext = 0;
		CloudHttp.ResetCircuit("google");
		fake.StorageFull = true;
		T("Drive: conta sem espaço reconhecida", ThrowsKind(CloudErrorKind.StorageFull, () => g.UploadFile("Saves/" + key + "/x.bin", new byte[10], null)));
		fake.StorageFull = false;
		CloudStorageInfo si = g.GetStorageInfo();
		T("Drive: espaço usado/total", si.Available && si.Total == 16106127360L && si.Used == 1331439862L);
		// restauração em outro PC pelo Drive
		Pc b = NewPc("GS2", g);
		Use(b, game);
		SaveSync.RestoreFromCloud(b.Ctx, game, key, "", Files(game), Roots(game));
		T("Drive: restaurar save em outro PC (files.get alt=media)", File.ReadAllText(Path.Combine(b.SaveDir, "a.sav")) == "drive 2");
		fake.Corrupt("/versions/");
		T("Drive: versão corrompida detectada pelo hash", ThrowsKind(CloudErrorKind.Integrity, () => SaveSync.RestoreFromCloud(b.Ctx, game, key, "", Files(game), Roots(game))));
		T("Drive: excluir dados do app", g.DeleteAllAppData() > 0 && fake.Count == 0);
		CloudHttp.Transport = null;
	}

	static void OneDriveSim()
	{
		FakeOneDrive fake = new FakeOneDrive();
		CloudHttp.Transport = fake.Handle;
		OneDriveProvider o = new OneDriveProvider(new FakeTokens());
		const string game = "pc_osim_1";
		string key = SaveSync.CloudKey(game, "");
		Pc a = NewPc("OS", o);
		Use(a, game);
		File.WriteAllText(Path.Combine(a.SaveDir, "a.sav"), "onedrive 1");
		T("OneDrive: envio + manifesto na pasta do app", Util.S(Up(a, game), "result") == "uploaded" && o.GetFileMetadata(SaveSync.ManifestPath(key)) != null);
		File.WriteAllText(Path.Combine(a.SaveDir, "a.sav"), "onedrive 2");
		T("OneDrive: atualização condicional (If-Match)", Util.S(Up(a, game), "result") == "uploaded" && SaveSync.ReadRemote(a.Ctx, key).Versions.Count == 2);
		CloudFile m = o.GetFileMetadata(SaveSync.ManifestPath(key));
		T("OneDrive: If-Match velho é recusado (412)", ThrowsKind(CloudErrorKind.Conflict, () => o.UpdateFile(SaveSync.ManifestPath(key), new byte[1], "application/json", "\"velho\"")));
		T("OneDrive: criar o que já existe é conflito (409)", ThrowsKind(CloudErrorKind.Conflict, () => o.UploadFile(SaveSync.ManifestPath(key), new byte[1], null)));
		byte[] big = new byte[5 * 1024 * 1024 + 77];
		new Random(2).NextBytes(big);
		CloudFile bf = o.UploadFile("Saves/" + key + "/big.bin", big, null);
		T("OneDrive: sessão de envio em partes", bf.Size == big.Length && o.VerifyFile(bf, big));
		byte[] back = o.DownloadFile("Saves/" + key + "/big.bin", big.Length + 1);
		T("OneDrive: download segue o redirecionamento", CloudHash.Sha256(back) == CloudHash.Sha256(big));
		T("OneDrive: token nunca vai para o host de download/envio", !fake.TokenLeaked);
		for (int i = 0; i < 3; i++) o.UploadFile("Saves/" + key + "/x" + i + ".json", new byte[2], null);
		T("OneDrive: listagem com paginação (@odata.nextLink)", o.ListFiles("Saves/" + key).Count == 5);
		T("OneDrive: cota indisponível com AppFolder é tratada (sem inventar número)", !o.GetStorageInfo().Available);
		Pc b = NewPc("OS2", o);
		Use(b, game);
		SaveSync.RestoreFromCloud(b.Ctx, game, key, "", Files(game), Roots(game));
		T("OneDrive: restaurar save em outro PC", File.ReadAllText(Path.Combine(b.SaveDir, "a.sav")) == "onedrive 2");
		o.DeleteFile(SaveSync.ManifestPath(key));
		T("OneDrive: manifesto apagado pelo jogador no site é reconstruído", SaveSync.ReadRemote(b.Ctx, key).Versions.Count == 2);
		T("OneDrive: excluir dados do app", o.DeleteAllAppData() > 0 && fake.Count == 0);
		CloudHttp.Transport = null;
	}
}
