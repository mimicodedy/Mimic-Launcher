using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ArcadeHub
{
	public class Bridge
	{
		private class CoreLaunch
		{
			public Process Process;

			public DateTime Started;

			public string LogFile;
		}

		private class Pending
		{
			public string File;

			public string Base;

			public string Ext;

			public Dictionary<string, object> Rec;
		}

		private class ImportJob
		{
			public volatile bool Cancel;

			public volatile bool Finished;

			public string Phase = "";

			public int Done;

			public int Total;

			public string Error = "";

			public Dictionary<string, object> Result;
		}

		private class FolderWork
		{
			public string Path;

			public string System;

			public List<string> Roms;

			public List<string> LocalDats;
		}

		public const int Port = 47831;

		public string Token;

		private TcpListener listener;

		private Dictionary<string, Profile> profiles;

		private Form owner;

		private static readonly object coreLaunchLock = new object();

		private static readonly Dictionary<string, CoreLaunch> coreLaunches = new Dictionary<string, CoreLaunch>();

		private static ImportJob job;

		private static readonly object jobLock = new object();

		private static readonly string[] identifyExts = new string[29]
		{
			"smd", "md", "gen", "bin", "sms", "gg", "nes", "sfc", "smc", "fig",
			"swc", "z64", "n64", "v64", "gb", "gbc", "gba", "pce", "a26", "a78",
			"lnx", "32x", "ws", "wsc", "ngp", "ngc", "col", "int", "vec"
		};

		private static readonly SemaphoreSlim coverGate = new SemaphoreSlim(6);

		private static string assetsStamp = "";

		private static DateTime assetsStampAt = DateTime.MinValue;

		private static readonly Dictionary<string, object> portCoverLocks = new Dictionary<string, object>();

		private static int portPrefetchRunning;

		private static string portPrefetchDone = "";

		// a página da interface: mimic.html (o nome antigo ArcadeHub.html ainda funciona, para pacotes de atualização antigos)
		private static string HubPage
		{
			get
			{
				string dir = AppDomain.CurrentDomain.BaseDirectory, page = Path.Combine(dir, "mimic.html");
				return File.Exists(page) ? page : Path.Combine(dir, "ArcadeHub.html");
			}
		}

		public Bridge(Form owner)
		{
			this.owner = owner;
			byte[] array = new byte[32];
			using (RandomNumberGenerator randomNumberGenerator = RandomNumberGenerator.Create())
			{
				randomNumberGenerator.GetBytes(array);
			}
			Token = Convert.ToBase64String(array);
			profiles = Store.LoadProfiles();
		}

		public bool Start()
		{
			try
			{
				listener = new TcpListener(IPAddress.Loopback, 47831);
				listener.Start();
				HubProcess.NoInherit(listener.Server);   // jogos e auxiliares abertos pelo mimic não herdam a porta
			}
			catch (Exception ex)
			{
				Store.Log(ex);
				return false;
			}
			Thread thread = new Thread(AcceptLoop);
			thread.IsBackground = true;
			thread.Start();
			return true;
		}

		private void AcceptLoop()
		{
			while (true)
			{
				TcpClient state;
				try
				{
					state = listener.AcceptTcpClient();
				}
				catch
				{
					break;
				}
				HubProcess.NoInherit(state.Client);
				ThreadPool.QueueUserWorkItem(Handle, state);
			}
		}

		private void Handle(object state)
		{
			TcpClient tcpClient = (TcpClient)state;
			try
			{
				tcpClient.ReceiveTimeout = 20000;
				NetworkStream stream = tcpClient.GetStream();
				Req req = ReadRequest(stream);
				if (req == null)
				{
					return;
				}
				Resp resp;
				try
				{
					resp = Route(req);
				}
				catch (ApiException ex)
				{
					resp = JsonResp(ex.Status, new Dictionary<string, object> { { "error", ex.Message } });
				}
				catch (CloudException exc)
				{
					resp = JsonResp(CloudStatus(exc), new Dictionary<string, object> { { "error", exc.Message }, { "kind", exc.Kind.ToString() } });
				}
				catch (Exception ex2)
				{
					Store.Log(ex2);
					resp = JsonResp(400, new Dictionary<string, object> { { "error", ex2.Message } });
				}
				if (resp.Body.Length > 65536 && req.Header("accept-encoding").IndexOf("gzip", StringComparison.OrdinalIgnoreCase) >= 0 && !resp.Headers.ContainsKey("Content-Encoding") && (resp.Type.StartsWith("application/json") || resp.Type.StartsWith("text/") || resp.Type.StartsWith("application/javascript")))
				{
					using (MemoryStream memoryStream = new MemoryStream())
					{
						using (GZipStream gZipStream = new GZipStream(memoryStream, CompressionLevel.Fastest, true))
						{
							gZipStream.Write(resp.Body, 0, resp.Body.Length);
						}
						resp.Body = memoryStream.ToArray();
					}
					resp.Headers["Content-Encoding"] = "gzip";
					resp.Headers["Vary"] = (resp.Headers.ContainsKey("Vary") ? (resp.Headers["Vary"] + ", Accept-Encoding") : "Accept-Encoding");
				}
				WriteResponse(stream, resp);
			}
			catch (IOException)
			{
			}
			catch (SocketException)
			{
			}
			catch (ObjectDisposedException)
			{
			}
			catch (Exception ex6)
			{
				Store.Log(ex6);
			}
			finally
			{
				try
				{
					tcpClient.Close();
				}
				catch
				{
				}
			}
		}

		private static Req ReadRequest(NetworkStream ns)
		{
			List<byte> list = new List<byte>();
			while (list.Count < 65536)
			{
				int num = ns.ReadByte();
				if (num < 0)
				{
					break;
				}
				list.Add((byte)num);
				int count = list.Count;
				if (count >= 4 && list[count - 4] == 13 && list[count - 3] == 10 && list[count - 2] == 13 && list[count - 1] == 10)
				{
					break;
				}
			}
			if (list.Count == 0)
			{
				return null;
			}
			string text = Encoding.ASCII.GetString(list.ToArray());
			string[] array = text.Split(new string[1] { "\r\n" }, StringSplitOptions.None);
			string[] array2 = array[0].Split(' ');
			Req req = new Req();
			req.Method = array2[0].ToUpperInvariant();
			string text2 = ((array2.Length > 1) ? array2[1] : "/");
			for (int i = 1; i < array.Length; i++)
			{
				int num2 = array[i].IndexOf(':');
				if (num2 > 0)
				{
					req.Headers[array[i].Substring(0, num2).Trim().ToLowerInvariant()] = array[i].Substring(num2 + 1).Trim();
				}
			}
			int num3 = text2.IndexOf('?');
			req.Path = ((num3 >= 0) ? text2.Substring(0, num3) : text2);
			if (num3 >= 0)
			{
				string[] array3 = text2.Substring(num3 + 1).Split('&');
				foreach (string text3 in array3)
				{
					if (text3.Length != 0)
					{
						string[] array4 = text3.Split(new char[1] { '=' }, 2);
						string key = Uri.UnescapeDataString(array4[0].Replace('+', ' '));
						req.Query[key] = ((array4.Length > 1) ? Uri.UnescapeDataString(array4[1].Replace('+', ' ')) : "");
					}
				}
			}
			int result = 0;
			int.TryParse(req.Header("content-length"), out result);
			if (result < 0 || result > 209715200)
			{
				throw new ApiException("Corpo da requisição grande demais.", 400);
			}
			if (result > 0)
			{
				byte[] array5 = new byte[result];
				int k;
				int num4;
				for (k = 0; k < result; k += num4)
				{
					num4 = ns.Read(array5, k, result - k);
					if (num4 <= 0)
					{
						break;
					}
				}
				req.Body = Encoding.UTF8.GetString(array5, 0, k);
			}
			return req;
		}

		private static void WriteResponse(NetworkStream ns, Resp r)
		{
			string text;
			if (r.Status == 200)
			{
				text = "OK";
			}
			else if (r.Status == 204)
			{
				text = "No Content";
			}
			else if (r.Status == 400)
			{
				text = "Bad Request";
			}
			else if (r.Status == 401)
			{
				text = "Unauthorized";
			}
			else if (r.Status == 403)
			{
				text = "Forbidden";
			}
			else
			{
				text = ((r.Status == 404) ? "Not Found" : "Error");
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("HTTP/1.1 " + r.Status + " " + text + "\r\n");
			stringBuilder.Append("Content-Type: " + r.Type + "\r\n");
			stringBuilder.Append("Content-Length: " + r.Body.Length + "\r\n");
			stringBuilder.Append("Connection: close\r\n");
			foreach (KeyValuePair<string, string> header in r.Headers)
			{
				stringBuilder.Append(header.Key + ": " + header.Value + "\r\n");
			}
			stringBuilder.Append("\r\n");
			byte[] bytes = Encoding.ASCII.GetBytes(stringBuilder.ToString());
			ns.Write(bytes, 0, bytes.Length);
			if (r.Body.Length > 0)
			{
				ns.Write(r.Body, 0, r.Body.Length);
			}
			ns.Flush();
		}

		private static Resp JsonResp(int status, object value)
		{
			Resp resp = new Resp();
			resp.Status = status;
			resp.Body = Encoding.UTF8.GetBytes(Store.Json().Serialize(value));
			return resp;
		}

		private static Dictionary<string, object> Obj(params object[] kv)
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			for (int i = 0; i + 1 < kv.Length; i += 2)
			{
				dictionary[(string)kv[i]] = kv[i + 1];
			}
			return dictionary;
		}

		private Resp Route(Req q)
		{
			string text = q.Header("host").ToLowerInvariant();
			string text2 = q.Header("origin").ToLowerInvariant();
			string text3 = "127.0.0.1:" + 47831;
			string text4 = "localhost:" + 47831;
			bool flag = text2 == "" || text2 == "http://" + text3 || text2 == "http://" + text4;
			string text5 = q.Header("sec-fetch-site").ToLowerInvariant();
			bool flag2 = text5 == "" || text5 == "same-origin" || text5 == "none";
			if ((text != text3 && text != text4) || !flag || !flag2)
			{
				return JsonResp(403, Obj("error", "Origem não permitida."));
			}
			Resp resp = new Resp();
			if (text2 != "")
			{
				resp.Headers["Access-Control-Allow-Origin"] = q.Header("origin");
				resp.Headers["Vary"] = "Origin";
				resp.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
				resp.Headers["Access-Control-Allow-Headers"] = "Content-Type, X-Arcade-Token";
			}
			Resp resp2 = RouteInner(q);
			foreach (KeyValuePair<string, string> header in resp.Headers)
			{
				resp2.Headers[header.Key] = header.Value;
			}
			return resp2;
		}

		private Resp RouteInner(Req q)
		{
			if (q.Method == "OPTIONS")
			{
				Resp resp = new Resp();
				resp.Status = 204;
				return resp;
			}
			string text = q.Path.TrimEnd('/');
			if (q.Method == "GET" && (text == "" || text == "/index.html"))
			{
				string path = HubPage;
				if (!File.Exists(path))
				{
					throw new ApiException("mimic.html não encontrado ao lado do programa.", 404);
				}
				Resp resp2 = new Resp();
				resp2.Type = "text/html; charset=utf-8";
				resp2.Headers["Cache-Control"] = "no-store";
				resp2.Body = File.ReadAllBytes(path);
				return resp2;
			}
			if (q.Method == "GET" && text.StartsWith("/assets/"))
			{
				return DoAsset(text.Substring("/assets/".Length));
			}
			if (q.Method == "GET" && text == "/session")
			{
				return JsonResp(200, Obj("token", Token, "port", 47831));
			}
			if (q.Method == "GET" && text == "/cover")
			{
				return DoCover(q);
			}
			if (q.Method == "GET" && text == "/cover/port")
			{
				return DoCoverPort(q);
			}
			if (q.Method == "GET" && text == "/cover/emu")
			{
				string es, en, ek;
				q.Query.TryGetValue("sys", out es);
				q.Query.TryGetValue("n", out en);
				q.Query.TryGetValue("kind", out ek);
				bool missing;
				byte[] img;
				coverGate.Wait();
				try { img = EmuCatalog.Image(es ?? "", en ?? "", string.IsNullOrEmpty(ek) ? "box" : ek, out missing); }
				finally { coverGate.Release(); }
				if (img == null) return JsonResp(404, Obj("error", "Sem imagem."));
				Resp er = ImageResp(img);
				er.Headers["Cache-Control"] = "max-age=604800";
				return er;
			}
			if (q.Method == "GET" && text == "/cover/pc")
			{
				string value;
				q.Query.TryGetValue("store", out value);
				string value2;
				q.Query.TryGetValue("id", out value2);
				string value3;
				q.Query.TryGetValue("title", out value3);
				if (!Regex.IsMatch(value ?? "", "^(steam|epic|gog)$") || !Regex.IsMatch(value2 ?? "", "^[A-Za-z0-9_\\-.]{1,80}$"))
				{
					return JsonResp(400, Obj("error", "Capa inválida."));
				}
				byte[] array = PcGames.Cover(value, value2, value3 ?? "");
				if (array == null)
				{
					return JsonResp(404, Obj("error", "Sem capa."));
				}
				Resp resp3 = ImageResp(array);
				resp3.Headers["Cache-Control"] = "max-age=86400";
				return resp3;
			}
			if (q.Method == "GET" && text == "/screenshots/img")
			{
				string value4;
				q.Query.TryGetValue("title", out value4);
				string value5;
				q.Query.TryGetValue("file", out value5);
				byte[] array2 = Screenshots.Read(value4, value5);
				if (array2 != null)
				{
					return ImageResp(array2);
				}
				return JsonResp(404, Obj("error", "Captura não encontrada."));
			}
			if (q.Method == "GET" && text == "/mimic/img")
			{
				// miniaturas/imagens da galeria (locais, em cache ou baixadas sob demanda da conta ativa)
				string kind, id;
				q.Query.TryGetValue("kind", out kind);
				q.Query.TryGetValue("id", out id);
				byte[] img = Gallery.Image(MimicAccounts.Active, kind == "full" ? "full" : "thumb", id ?? "");
				if (img == null) return JsonResp(404, Obj("error", "Imagem indisponível."));
				Resp ir = ImageResp(img);
				ir.Headers["Cache-Control"] = "private, max-age=86400";
				return ir;
			}
			if (q.Method == "GET" && text == "/mimic/avatar")
			{
				string id;
				q.Query.TryGetValue("id", out id);
				if (!Regex.IsMatch(id ?? "", "^[A-Za-z0-9_\\-]{6,40}$")) return JsonResp(404, Obj("error", "Sem avatar."));
				string f = MimicProfile.AvatarFile(MimicAccounts.Active, id);
				if (!File.Exists(f)) return JsonResp(404, Obj("error", "Sem avatar."));
				Resp ar = ImageResp(File.ReadAllBytes(f));
				ar.Headers["Cache-Control"] = "private, max-age=604800";
				return ar;
			}
			if (q.Header("x-arcade-token") != Token)
			{
				return JsonResp(401, Obj("error", "Token da ponte inválido."));
			}
			if (q.Method == "GET" && text == "/health")
			{
				return JsonResp(200, Obj("ok", true, "configuredSystems", profiles.Keys.ToList()));
			}
			if (q.Method == "GET" && text == "/covers/status")
			{
				return JsonResp(200, Obj("state", "idle", "completed", 0, "total", 0, "downloaded", 0, "missing", 0, "matches", new object[0]));
			}
			if (q.Method == "GET" && text == "/covers/image")
			{
				return JsonResp(404, Obj("error", "Capa ainda não está disponível."));
			}
			if (text == "/store/get" && q.Method == "GET")
			{
				return DoStoreGet(q);
			}
			if (text == "/store/set" && q.Method == "POST")
			{
				return DoStoreSet(q);
			}
			Dictionary<string, object> body = new Dictionary<string, object>();
			if (q.Method == "POST" && q.Body.Trim().Length > 0)
			{
				Dictionary<string, object> dictionary = Store.Json().DeserializeObject(q.Body) as Dictionary<string, object>;
				if (dictionary != null)
				{
					body = dictionary;
				}
			}
			if (q.Method != "POST")
			{
				throw new ApiException("Rota não encontrada.", 404);
			}
			switch (text)
			{
			case "/pick":
				return DoPick(body);
			case "/scan-folder":
			case "/scan-file":
				return DoScanPath(text == "/scan-file", body);
			case "/configure":
				return DoConfigure(body);
			case "/scan":
				return DoScan(body);
			case "/library/inspect":
				return DoLibInspect(body);
			case "/library/find-roots":
				return JsonResp(200, FindRomRoots(S(body, "exe")));
			case "/library/import-start":
				return DoImportStart(body);
			case "/library/import-status":
				return DoImportStatus();
			case "/library/import-cancel":
				return DoImportCancel();
			case "/library/lookup":
				return DoLibLookup(body);
			case "/library/identify":
				return DoLibIdentify(body);
			case "/cover/custom":
				return DoCoverCustom(body);
			case "/library/cores":
				return DoLibCores(body);
			case "/retroarch/cores":
				return DoRetroarchCores(body);
			case "/retroarch/launch-status":
				return DoRetroarchLaunchStatus(body);
			case "/launch":
				return DoLaunch(body);
			case "/launch-file":
				return DoLaunchFile(body);
			case "/launch-shortcut":
				return DoLaunchShortcut(body);
			case "/launch-app":
				return DoLaunchApp(body);
			case "/covers/start":
				throw new ApiException("O download de capas ainda não está disponível nesta versão do programa.", 400);
			default:
			{
				Resp resp4 = RouteExtra(text, body);
				if (resp4 != null)
				{
					return resp4;
				}
				throw new ApiException("Rota não encontrada.", 404);
			}
			}
		}

		private static string S(Dictionary<string, object> d, string k)
		{
			object value;
			if (!d.TryGetValue(k, out value) || value == null)
			{
				return "";
			}
			return value.ToString();
		}

		private static List<string> Exts(Dictionary<string, object> d, string k)
		{
			List<string> list = new List<string>();
			object value;
			if (d.TryGetValue(k, out value) && value is IEnumerable && !(value is string))
			{
				foreach (object item in (IEnumerable)value)
				{
					string text = (item ?? "").ToString().TrimStart('.').ToLowerInvariant();
					if (Regex.IsMatch(text, "^[a-z0-9]{1,8}$") && !list.Contains(text))
					{
						list.Add(text);
					}
				}
			}
			return list;
		}

		private static string ExtOf(string path)
		{
			return Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
		}

		private static void AddArchiveInfo(Dictionary<string, object> rec, string path)
		{
			string text = ExtOf(path);
			if (text != "zip")
			{
				return;
			}
			List<ArchiveEntryInfo> list = ArchiveInspector.Inspect(path, 2048);
			rec["isArchive"] = true;
			rec["archiveEntryCount"] = list.Count;
			if (list.Count == 0)
			{
				rec["archiveInspected"] = false;
				return;
			}
			rec["archiveInspected"] = true;
			string value = ArchiveInspector.InferSystem(list);
			if (!string.IsNullOrEmpty(value))
			{
				rec["detectedSystem"] = value;
			}
			string value2 = ArchiveInspector.GuessTitle(list);
			if (!string.IsNullOrEmpty(value2))
			{
				rec["archiveTitle"] = value2;
			}
			ArchiveEntryInfo archiveEntryInfo = list.FirstOrDefault((ArchiveEntryInfo x) => x.Extension == "m3u") ?? list.FirstOrDefault((ArchiveEntryInfo x) => x.Extension == "cue");
			if (archiveEntryInfo == null)
			{
				archiveEntryInfo = list.FirstOrDefault((ArchiveEntryInfo x) => !string.IsNullOrEmpty(x.Extension) && !RomRules.NonRom.Contains(x.Extension));
			}
			if (archiveEntryInfo != null)
			{
				rec["archiveMainEntry"] = archiveEntryInfo.Name;
			}
		}

		private static string GuessByArchive(List<string> files)
		{
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			int num = 0;
			int num2 = 0;
			foreach (string file in files)
			{
				switch (ExtOf(file))
				{
				case "zip":
					if (num++ >= 128)
					{
						continue;
					}
					break;
				case "7z":
				case "rar":
					if (num2++ >= 8)
					{
						continue;
					}
					break;
				default:
					continue;
				}
				List<ArchiveEntryInfo> entries = ArchiveInspector.Inspect(file, 512);
				string text = ArchiveInspector.InferSystem(entries);
				if (!string.IsNullOrEmpty(text))
				{
					int value;
					dictionary.TryGetValue(text, out value);
					dictionary[text] = value + 1;
				}
			}
			if (dictionary.Count == 0)
			{
				return "";
			}
			KeyValuePair<string, int> keyValuePair = dictionary.OrderByDescending((KeyValuePair<string, int> x) => x.Value).First();
			int num3 = dictionary.Values.Sum();
			if (keyValuePair.Value < 1 || (num3 != 1 && keyValuePair.Value * 10 < num3 * 6))
			{
				return "";
			}
			return keyValuePair.Key;
		}

		private static bool SkipRomLibraryDirectory(string name)
		{
			string text = (name ?? "").ToLowerInvariant();
			if (RomRules.IsJunkDir(text))
			{
				return true;
			}
			if (RomRules.IsSkipDir(text) && text != "dat" && text != "dats")
			{
				return true;
			}
			return false;
		}

		private static void EnumAll(string root, int maxFiles, int maxDirs, List<string> files, List<string> dirs, out bool truncated, bool skipLibraryNoise = false)
		{
			truncated = false;
			Stack<string> stack = new Stack<string>();
			stack.Push(root);
			while (stack.Count > 0 && !truncated)
			{
				string path = stack.Pop();
				try
				{
					foreach (string item in Directory.EnumerateFiles(path))
					{
						if (files.Count >= maxFiles)
						{
							truncated = true;
							break;
						}
						files.Add(item);
					}
				}
				catch
				{
				}
				if (truncated)
				{
					break;
				}
				try
				{
					foreach (string item2 in Directory.EnumerateDirectories(path))
					{
						if (skipLibraryNoise && SkipRomLibraryDirectory(Path.GetFileName(item2)))
						{
							continue;
						}
						if (dirs.Count < maxDirs)
						{
							dirs.Add(item2);
						}
						try
						{
							if ((File.GetAttributes(item2) & FileAttributes.ReparsePoint) != 0)
							{
								continue;
							}
						}
						catch
						{
							continue;
						}
						stack.Push(item2);
					}
				}
				catch
				{
				}
			}
		}

		private static void EnumScanFiles(string root, int maxFiles, int maxDirs, List<string> extensions, List<string> files, List<string> dirs, out bool truncated)
		{
			truncated = false;
			HashSet<string> hashSet = new HashSet<string>(extensions ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
			Stack<string> stack = new Stack<string>();
			stack.Push(root);
			while (stack.Count > 0 && !truncated)
			{
				string path = stack.Pop();
				try
				{
					foreach (string item in Directory.EnumerateFiles(path))
					{
						if (hashSet.Contains(ExtOf(item)))
						{
							if (files.Count >= maxFiles)
							{
								truncated = true;
								break;
							}
							files.Add(item);
							if (files.Count >= maxFiles)
							{
								truncated = true;
								break;
							}
						}
					}
				}
				catch
				{
				}
				if (truncated)
				{
					break;
				}
				try
				{
					foreach (string item2 in Directory.EnumerateDirectories(path))
					{
						if (SkipRomLibraryDirectory(Path.GetFileName(item2)))
						{
							continue;
						}
						if (dirs.Count < maxDirs)
						{
							dirs.Add(item2);
						}
						try
						{
							if ((File.GetAttributes(item2) & FileAttributes.ReparsePoint) != 0)
							{
								continue;
							}
						}
						catch
						{
							continue;
						}
						stack.Push(item2);
					}
				}
				catch
				{
				}
			}
		}

		private static string ShortcutTarget(string lnk)
		{
			try
			{
				Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
				object target = Activator.CreateInstance(typeFromProgID);
				object obj = typeFromProgID.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, target, new object[1] { lnk });
				return (string)obj.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, obj, null);
			}
			catch
			{
				return "";
			}
		}

		private static string Relative(string root, string path)
		{
			string text = Path.GetFullPath(root).TrimEnd('\\') + "\\";
			string fullPath = Path.GetFullPath(path);
			if (!fullPath.StartsWith(text, StringComparison.OrdinalIgnoreCase))
			{
				throw new ApiException("O caminho solicitado está fora da pasta de jogos autorizada.", 400);
			}
			return fullPath.Substring(text.Length).Replace('\\', '/');
		}

		private Profile GetProfile(string system)
		{
			Profile value;
			if (!profiles.TryGetValue(system, out value))
			{
				throw new ApiException("Este sistema ainda não foi configurado.", 400);
			}
			if (!File.Exists(value.exe))
			{
				throw new ApiException("O executável configurado não foi encontrado.", 400);
			}
			if (!Directory.Exists(value.root))
			{
				throw new ApiException("A pasta de jogos configurada não foi encontrada.", 400);
			}
			return value;
		}

		private static string BuildArgs(string template, string exe, string gamePath)
		{
			string text = template ?? "";
			text = text.Replace("\"{game}\"", "{game}").Replace("\"{gameDir}\"", "{gameDir}");
			string text2 = Path.GetDirectoryName(gamePath) ?? "";
			string newValue = Path.GetDirectoryName(exe) ?? "";
			return text.Replace("{game}", "\"" + gamePath + "\"").Replace("{gameDir}", "\"" + text2 + "\"").Replace("{emulatorDir}", newValue);
		}

		public static Process RunExe(string exe, string args)
		{
			if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
			{
				throw new ApiException("Executável não encontrado: " + exe, 400);
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(exe, args ?? "");
			processStartInfo.WorkingDirectory = Path.GetDirectoryName(exe);
			processStartInfo.UseShellExecute = false;
			try
			{
				return Process.Start(processStartInfo);
			}
			catch (Win32Exception ex)
			{
				if (ex.NativeErrorCode == 740)
				{
					processStartInfo.UseShellExecute = true;
					processStartInfo.Verb = "runas";
					return Process.Start(processStartInfo);
				}
				throw;
			}
		}

		private Tuple<string, string> catalogSelection;

		private Resp DoPick(Dictionary<string, object> body)
		{
			string kind = S(body, "kind");
			if (kind != "folder" && kind != "file" && kind != "app" && kind != "image")
			{
				throw new ApiException("Tipo de seletor inválido.", 400);
			}
			List<string> exts = (from e in Exts(body, "extensions")
				where Regex.IsMatch(e, "^[a-z0-9]{1,8}$")
				select e).Take(30).ToList();
			string title = S(body, "title");
			if (title.Length > 120)
			{
				title = title.Substring(0, 120);
			}
			string start = S(body, "start");   // pasta onde o seletor abre (opcional)
			if (start.Length > 0 && (!Path.IsPathRooted(start) || !Directory.Exists(start))) start = "";
			return JsonResp(200, Obj("path", PickOnUi(kind, exts, title, start)));
		}

		private string PickOnUi(string kind, List<string> exts, string title, string start)
		{
			string result = "";
			Exception failure = null;
			owner.Invoke((MethodInvoker)(() =>
			{
				try
				{
					result = PickUi(kind, exts, title, start);
				}
				catch (Exception ex)
				{
					failure = ex;
				}
			}));
			if (failure != null)
			{
				Store.Log(failure);
				throw new ApiException("Falha ao abrir o seletor: " + failure.Message, 400);
			}
			return result;
		}

		private string PickUi(string kind, List<string> exts, string title, string start)
		{
			if (owner.WindowState == FormWindowState.Minimized)
			{
				owner.WindowState = FormWindowState.Normal;
			}
			owner.Activate();
			try { return PickUiCore(kind, exts, title, start); }
			finally
			{
				// ao fechar o seletor (escolhendo ou cancelando), o mimic volta a ficar em primeiro plano e com o foco na tela
				try { owner.Activate(); if (owner.ActiveControl != null) owner.ActiveControl.Focus(); } catch (Exception ex) { Store.Log(ex); }
			}
		}

		private string PickUiCore(string kind, List<string> exts, string title, string start)
		{
			if (kind == "folder")
			{
				// seletor moderno (Explorador); o antigo só se o Windows não oferecer o novo
				string picked = FolderPicker.Pick(owner.Handle, title.Length > 0 ? title : "Escolha a pasta", start);
				if (picked != null) return picked;
				using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog())
				{
					folderBrowserDialog.Description = ((title.Length > 0) ? title : "Escolha a pasta que contém os jogos deste sistema.");
					folderBrowserDialog.ShowNewFolderButton = true;
					return (folderBrowserDialog.ShowDialog(owner) == DialogResult.OK) ? folderBrowserDialog.SelectedPath : "";
				}
			}
			using (OpenFileDialog openFileDialog = new OpenFileDialog())
			{
				openFileDialog.CheckFileExists = true;
				openFileDialog.Multiselect = false;
				if (kind == "catalog")
				{
					openFileDialog.Title = title;
					openFileDialog.Filter = "Catálogos (*.html;*.htm;*.json)|*.html;*.htm;*.json";
					openFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
					openFileDialog.RestoreDirectory = true;
				}
				else if (kind == "image")
				{
					openFileDialog.Title = "Escolha a imagem da capa";
					openFileDialog.Filter = "Imagens|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif|Todos os arquivos (*.*)|*.*";
				}
				else if (kind == "app")
				{
					openFileDialog.Title = ((title.Length > 0) ? title : "Escolha o executável");
					openFileDialog.Filter = "Executável Windows (*.exe)|*.exe|Todos os arquivos (*.*)|*.*";
				}
				else if (exts.Count > 0)
				{
					string text = string.Join(";", exts.Select((string e) => "*." + e));
					openFileDialog.Title = ((title.Length > 0) ? title : "Escolha o arquivo do jogo");
					openFileDialog.Filter = "Arquivo do jogo (" + string.Join(", ", exts.Select((string e) => "." + e)) + ")|" + text + "|Todos os arquivos (*.*)|*.*";
				}
				else
				{
					openFileDialog.Title = "Escolha um arquivo de jogo";
					openFileDialog.Filter = "Arquivos de jogos|*.iso;*.chd;*.cso;*.cue;*.bin;*.pbp;*.elf;*.pkg;*.rom;*.nes;*.unf;*.fds;*.sfc;*.smc;*.fig;*.swc;*.z64;*.n64;*.v64;*.gb;*.gbc;*.gba;*.agb;*.nds;*.3ds;*.cia;*.zip;*.7z;*.rar;*.xex;*.xiso;*.gcm;*.gcz;*.gdi;*.cdi;*.wbfs;*.rvz;*.wia;*.wud;*.wux;*.rpx;*.nsp;*.xci;*.vpk;*.a26;*.a52;*.a78;*.lnx;*.j64;*.md;*.gen;*.smd;*.32x;*.sms;*.gg;*.sg;*.pce;*.sgx;*.ngp;*.ngc;*.ws;*.wsc;*.col;*.int;*.vec;*.m3u;*.img;*.mdf;*.ccd|Todos os arquivos (*.*)|*.*";
				}
				return (openFileDialog.ShowDialog(owner) == DialogResult.OK) ? openFileDialog.FileName : "";
			}
		}

		private Resp DoScanPath(bool singleFile, Dictionary<string, object> body)
		{
			string input = S(body, "system");
			if (!Regex.IsMatch(input, "^[a-z0-9]+$"))
			{
				throw new ApiException("Sistema inválido.", 400);
			}
			string fullPath = Path.GetFullPath(S(body, "path"));
			List<string> list = Exts(body, "extensions");
			if (list.Count == 0)
			{
				throw new ApiException("Não há formatos conhecidos para esse sistema.", 400);
			}
			List<object> list2 = new List<object>();
			bool truncated = false;
			if (singleFile)
			{
				if (!File.Exists(fullPath))
				{
					throw new ApiException("O arquivo selecionado não foi encontrado.", 400);
				}
				if (!list.Contains(ExtOf(fullPath)))
				{
					throw new ApiException("Esse formato não corresponde ao sistema selecionado.", 400);
				}
				Dictionary<string, object> dictionary = Obj("title", Path.GetFileNameWithoutExtension(fullPath), "path", fullPath, "format", ExtOf(fullPath).ToUpperInvariant());
				AddArchiveInfo(dictionary, fullPath);
				list2.Add(dictionary);
			}
			else
			{
				if (!Directory.Exists(fullPath))
				{
					throw new ApiException("A pasta selecionada não foi encontrada.", 400);
				}
				List<string> list3 = new List<string>();
				List<string> dirs = new List<string>();
				EnumScanFiles(fullPath, 250000, 0, list, list3, dirs, out truncated);
				foreach (string item in list3)
				{
					string text = ExtOf(item);
					if (list.Contains(text))
					{
						Dictionary<string, object> dictionary2 = Obj("title", Path.GetFileNameWithoutExtension(item), "name", Path.GetFileName(item), "path", item, "format", text.ToUpperInvariant());
						if (text == "lnk")
						{
							dictionary2["targetFormat"] = ExtOf(ShortcutTarget(item));
							dictionary2["shortcutPath"] = item;
						}
						AddArchiveInfo(dictionary2, item);
						list2.Add(dictionary2);
						if (list2.Count >= 100000)
						{
							truncated = true;
							break;
						}
					}
				}
			}
			return JsonResp(200, Obj("games", list2, "count", list2.Count, "truncated", truncated));
		}

		private Resp DoConfigure(Dictionary<string, object> body)
		{
			string text = S(body, "system");
			string fullPath = Path.GetFullPath(S(body, "exe"));
			string fullPath2 = Path.GetFullPath(S(body, "root"));
			string text2 = S(body, "args");
			List<string> list = Exts(body, "extensions");
			if (!Regex.IsMatch(text, "^[a-z0-9]+$") || !File.Exists(fullPath) || !Directory.Exists(fullPath2))
			{
				throw new ApiException("Informe um executável existente e uma pasta de jogos existente.", 400);
			}
			if (!text2.Contains("{game}"))
			{
				throw new ApiException("O modelo de argumentos precisa conter o marcador {game}.", 400);
			}
			if (list.Count == 0)
			{
				throw new ApiException("Nenhum formato válido foi informado para esta plataforma.", 400);
			}
			Profile profile = new Profile();
			profile.exe = fullPath;
			profile.root = fullPath2;
			profile.args = text2;
			profile.extensions = list;
			lock (profiles)
			{
				profiles[text] = profile;
				Store.SaveProfiles(profiles);
			}
			return JsonResp(200, Obj("ok", true, "system", text, "rootName", Path.GetFileName(fullPath2.TrimEnd('\\'))));
		}

		private Resp DoScan(Dictionary<string, object> body)
		{
			string text = S(body, "system");
			Profile profile = GetProfile(text);
			string fullPath = Path.GetFullPath(profile.root);
			List<string> list = new List<string>();
			List<string> list2 = new List<string>();
			List<string> list3 = new List<string>(profile.extensions);
			if (!list3.Contains("cue"))
			{
				list3.Add("cue");
			}
			if (!list3.Contains("m3u"))
			{
				list3.Add("m3u");
			}
			bool truncated;
			EnumScanFiles(fullPath, 500000, 100000, list3, list, list2, out truncated);
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string item in list)
			{
				string text2 = ExtOf(item);
				if (text2 != "cue" && text2 != "m3u")
				{
					continue;
				}
				try
				{
					if (new FileInfo(item).Length > 262144)
					{
						continue;
					}
					string directoryName = Path.GetDirectoryName(item);
					string[] array = File.ReadAllLines(item);
					foreach (string text3 in array)
					{
						string text4 = text3.Trim();
						string text5 = null;
						if (text2 == "m3u")
						{
							if (text4.Length > 0 && !text4.StartsWith("#"))
							{
								text5 = text4;
							}
						}
						else if (text4.StartsWith("FILE", StringComparison.OrdinalIgnoreCase))
						{
							int num = text4.IndexOf('"');
							int num2 = ((num >= 0) ? text4.IndexOf('"', num + 1) : (-1));
							if (num >= 0 && num2 > num)
							{
								text5 = text4.Substring(num + 1, num2 - num - 1);
							}
						}
						if (text5 != null)
						{
							hashSet.Add(Path.GetFullPath(Path.Combine(directoryName, text5)));
						}
					}
				}
				catch
				{
				}
			}
			List<object> list4 = new List<object>();
			foreach (string item2 in list)
			{
				string text6 = ExtOf(item2);
				if (profile.extensions.Contains(text6) && !hashSet.Contains(Path.GetFullPath(item2)))
				{
					bool flag = (text == "ps3" && text6 == "pkg") || (text == "3ds" && text6 == "cia");
					Dictionary<string, object> dictionary = Obj("title", Path.GetFileNameWithoutExtension(item2), "path", Relative(fullPath, item2), "format", text6.ToUpperInvariant(), "installOnly", flag);
					AddArchiveInfo(dictionary, item2);
					list4.Add(dictionary);
					if (list4.Count >= 100000)
					{
						truncated = true;
						break;
					}
				}
			}
			if ((text == "ps3" || text == "wiiu") && list4.Count < 100000)
			{
				foreach (string item3 in list2)
				{
					string path = ((text == "ps3") ? Path.Combine(item3, "PS3_GAME\\USRDIR\\EBOOT.BIN") : Path.Combine(item3, "code\\main.rpx"));
					if (File.Exists(path))
					{
						list4.Add(Obj("title", Path.GetFileName(item3), "path", Relative(fullPath, item3), "format", (text == "ps3") ? "PASTA PS3" : "PASTA WII U", "installOnly", false));
						if (list4.Count >= 100000)
						{
							truncated = true;
							break;
						}
					}
				}
			}
			return JsonResp(200, Obj("games", list4, "count", list4.Count, "truncated", truncated));
		}

		private static List<string> RomFilesIn(string dir, List<string> dats)
		{
			List<string> list = new List<string>();
			Stack<string> stack = new Stack<string>();
			stack.Push(dir);
			while (stack.Count > 0 && list.Count < 500000)
			{
				string path = stack.Pop();
				try
				{
					foreach (string item in Directory.EnumerateFiles(path))
					{
						string text = ExtOf(item);
						if (text == "dat")
						{
							dats.Add(item);
						}
						else if (text.Length != 0 && !RomRules.NonRom.Contains(text) && !RomRules.InSkippedSubdir(dir, item))
						{
							list.Add(item);
							if (list.Count >= 500000)
							{
								break;
							}
						}
					}
				}
				catch
				{
				}
				try
				{
					foreach (string item2 in Directory.EnumerateDirectories(path))
					{
						if (SkipRomLibraryDirectory(Path.GetFileName(item2)))
						{
							continue;
						}
						try
						{
							if ((File.GetAttributes(item2) & FileAttributes.ReparsePoint) != 0)
							{
								continue;
							}
						}
						catch
						{
							continue;
						}
						stack.Push(item2);
					}
				}
				catch
				{
				}
			}
			return list;
		}

		private static HashSet<string> RelatedSet(List<string> files)
		{
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string file in files)
			{
				string text = ExtOf(file);
				if (text != "cue" && text != "m3u")
				{
					continue;
				}
				try
				{
					if (new FileInfo(file).Length > 262144)
					{
						continue;
					}
					string directoryName = Path.GetDirectoryName(file);
					string[] array = File.ReadAllLines(file);
					foreach (string text2 in array)
					{
						string text3 = text2.Trim();
						string text4 = null;
						if (text == "m3u")
						{
							if (text3.Length > 0 && !text3.StartsWith("#"))
							{
								text4 = text3;
							}
						}
						else if (text3.StartsWith("FILE", StringComparison.OrdinalIgnoreCase))
						{
							int num = text3.IndexOf('"');
							int num2 = ((num >= 0) ? text3.IndexOf('"', num + 1) : (-1));
							if (num >= 0 && num2 > num)
							{
								text4 = text3.Substring(num + 1, num2 - num - 1);
							}
						}
						if (text4 != null)
						{
							hashSet.Add(Path.GetFullPath(Path.Combine(directoryName, text4)));
						}
					}
				}
				catch
				{
				}
			}
			return hashSet;
		}

		private static List<string> GlobalDats(string root, string datDir)
		{
			List<string> list = new List<string>();
			List<string> list2 = new List<string>();
			if (!string.IsNullOrEmpty(datDir))
			{
				list2.Add(datDir);
			}
			if (!string.IsNullOrEmpty(root))
			{
				list2.Add(root);
				list2.Add(Path.Combine(root, "dats"));
				list2.Add(Path.Combine(root, "dat"));
				try
				{
					string directoryName = Path.GetDirectoryName(root.TrimEnd('\\'));
					if (!string.IsNullOrEmpty(directoryName))
					{
						list2.Add(Path.Combine(directoryName, "dats"));
						list2.Add(Path.Combine(directoryName, "system\\dats"));
					}
				}
				catch
				{
				}
			}
			foreach (string item in list2)
			{
				if (!Directory.Exists(item))
				{
					continue;
				}
				try
				{
					SearchOption searchOption = ((!(item == root)) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
					string[] files = Directory.GetFiles(item, "*.dat", searchOption);
					foreach (string text in files)
					{
						if (!list.Contains(text, StringComparer.OrdinalIgnoreCase))
						{
							list.Add(text);
						}
					}
				}
				catch
				{
				}
			}
			return list;
		}

		private static bool ArcadeLike(string system)
		{
			if (!(system == "arcade") && !(system == "mame"))
			{
				return system == "neogeo";
			}
			return true;
		}

		private static string FindExe(string root)
		{
			try
			{
				string text = root.TrimEnd('\\');
				for (int i = 0; i < 4; i++)
				{
					if (string.IsNullOrEmpty(text))
					{
						break;
					}
					string text2 = Path.Combine(text, "retroarch.exe");
					if (File.Exists(text2))
					{
						return text2;
					}
					text = Path.GetDirectoryName(text);
				}
			}
			catch
			{
			}
			return "";
		}

		private static bool IsRomLike(string f)
		{
			string text = ExtOf(f);
			if (text.Length > 0 && text != "dat")
			{
				return !RomRules.NonRom.Contains(text);
			}
			return false;
		}

		/* Procura a pasta dos jogos sem o jogador precisar dizer onde: ao lado do emulador escolhido e nos lugares
		   de costume (Documentos, Área de Trabalho, Downloads e a raiz de cada disco). Uma pasta vale mais quando tem
		   subpastas com nome de sistema (SNES, PS1, NEOGEO…); só lê dois níveis e para cedo para ser rápida. */
		private static object FindRomRoots(string exe)
		{
			List<string> cands = new List<string>();
			string[] names = new string[] { "roms", "rom", "games", "jogos", "isos", "emulacao", "emulação", "emulation", "emuladores", "retro" };
			Action<string> addNear = delegate(string baseDir)
			{
				if (string.IsNullOrEmpty(baseDir)) return;
				foreach (string n in names) cands.Add(Path.Combine(baseDir, n));
				try { foreach (string d in Directory.GetDirectories(baseDir)) cands.Add(d); } catch { }
			};
			if (!string.IsNullOrEmpty(exe))
			{
				try
				{
					string dir = Path.GetDirectoryName(Path.GetFullPath(exe));
					cands.Add(dir);
					addNear(dir);
					addNear(Path.GetDirectoryName(dir));
				}
				catch { }
			}
			string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			addNear(Environment.GetFolderPath(Environment.SpecialFolder.Personal));
			addNear(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
			addNear(Path.Combine(home, "Downloads"));
			addNear(home);
			foreach (DriveInfo dr in DriveInfo.GetDrives())
			{
				try
				{
					if (dr.DriveType != DriveType.Fixed || !dr.IsReady) continue;
					string r = dr.RootDirectory.FullName;
					foreach (string n in names) cands.Add(Path.Combine(r, n));
					cands.Add(Path.Combine(r, "Games\\Roms"));
					cands.Add(Path.Combine(r, "Jogos\\Roms"));
				}
				catch { }
			}
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<KeyValuePair<int, Dictionary<string, object>>> found = new List<KeyValuePair<int, Dictionary<string, object>>>();
			DateTime stop = DateTime.UtcNow.AddSeconds(6);
			foreach (string c in cands)
			{
				if (DateTime.UtcNow > stop) break;
				string full;
				try { full = Path.GetFullPath(c).TrimEnd('\\'); } catch { continue; }
				if (!seen.Add(full) || !Directory.Exists(full)) continue;
				string low = full.ToLowerInvariant();
				if (low.Contains("\\windows") || low.Contains("\\program files") || low.Contains("\\appdata") ) continue;
				string leaf0 = Path.GetFileName(full).ToLowerInvariant();
				if (Array.IndexOf(new string[] { "cores", "system", "bios", "shaders", "saves", "states", "savestates", "config", "screenshots", "thumbnails", "playlists", "logs", "cheats", "overlays", "assets", "autoconfig", "filters", "memcards", "sstates", "snaps" }, leaf0) >= 0) continue;
				int systemsHit = 0, files = 0;
				List<string> sysNames = new List<string>();
				try
				{
					foreach (string sub in Directory.GetDirectories(full))
					{
						string g = RomRules.Guess(Path.GetFileName(sub));
						if (g == "") continue;
						int n = 0;
						try { foreach (string f in Directory.EnumerateFiles(sub, "*", SearchOption.TopDirectoryOnly)) { if (IsRomLike(f)) { n++; if (n >= 400) break; } } } catch { }
						if (n == 0) { try { if (Directory.GetDirectories(sub).Length > 0) n = 1; } catch { } }
						if (n > 0) { systemsHit++; files += n; if (sysNames.Count < 8) sysNames.Add(Path.GetFileName(sub)); }
					}
				}
				catch { }
				string leaf = Path.GetFileName(full).ToLowerInvariant();
				bool namedLikeRoms = Array.IndexOf(names, leaf) >= 0;
				if (systemsHit == 0)
				{
					if (!namedLikeRoms) continue;
					List<string> loose = new List<string>();
					try { foreach (string f in Directory.EnumerateFiles(full)) { if (IsRomLike(f)) { loose.Add(f); if (loose.Count >= 400) break; } } } catch { }
					if (loose.Count == 0 || RomRules.GuessByExt(loose) == "") continue;
					files = loose.Count;
				}
				int score = systemsHit * 1000 + Math.Min(files, 999) + (namedLikeRoms ? 50 : 0);
				found.Add(new KeyValuePair<int, Dictionary<string, object>>(score, Obj("path", full, "systems", systemsHit, "files", files, "names", sysNames)));
			}
			found.Sort(delegate(KeyValuePair<int, Dictionary<string, object>> a, KeyValuePair<int, Dictionary<string, object>> b) { return b.Key.CompareTo(a.Key); });
			List<object> list = new List<object>();
			for (int i = 0; i < found.Count && i < 6; i++) list.Add(found[i].Value);
			return Obj("roots", list);
		}

		/* Nome/descrição do cabeçalho do primeiro .dat da pasta (ex.: "MAME 2003-Plus", "FinalBurn Neo - Arcade Games"):
		   diz qual romset a pasta segue, e com isso qual núcleo abre os jogos. Lê só o começo do arquivo. */
		private static string DatHeaderName(List<string> dats)
		{
			if (dats == null) return "";
			foreach (string d in dats)
			{
				try
				{
					string head;
					using (StreamReader sr = new StreamReader(d))
					{
						char[] buf = new char[6000];
						int n = sr.ReadBlock(buf, 0, buf.Length);
						head = new string(buf, 0, n);
					}
					List<string> parts = new List<string>();
					Match m = Regex.Match(head, "<header>.*?</header>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
					string h = m.Success ? m.Value : head;
					foreach (string tag in new string[] { "name", "description", "version" })
					{
						Match t = Regex.Match(h, "<" + tag + ">([^<]{1,120})</" + tag + ">", RegexOptions.IgnoreCase);
						if (t.Success) parts.Add(t.Groups[1].Value.Trim());
					}
					if (parts.Count == 0)
					{
						Match c = Regex.Match(head, "clrmamepro\\s*\\((.{0,600}?)\\)", RegexOptions.Singleline | RegexOptions.IgnoreCase);
						if (c.Success)
						{
							foreach (string tag in new string[] { "name", "description", "version" })
							{
								Match t = Regex.Match(c.Groups[1].Value, tag + "\\s+\"([^\"]{1,120})\"", RegexOptions.IgnoreCase);
								if (t.Success) parts.Add(t.Groups[1].Value.Trim());
							}
						}
					}
					if (parts.Count == 0)
					{
						Match mm = Regex.Match(head, "<mame build=\"([^\"]{1,60})\"", RegexOptions.IgnoreCase);
						if (mm.Success) parts.Add("MAME " + mm.Groups[1].Value);
					}
					if (parts.Count > 0) return string.Join(" · ", parts.ToArray()) + " (" + Path.GetFileName(d) + ")";
				}
				catch { }
			}
			return "";
		}

		private void CollectFolders(string dir, int depth, string root, List<object> result)
		{
			string[] directories;
			try
			{
				directories = Directory.GetDirectories(dir);
			}
			catch
			{
				return;
			}
			Array.Sort(directories, StringComparer.OrdinalIgnoreCase);
			string[] array = directories;
			foreach (string text in array)
			{
				string fileName = Path.GetFileName(text);
				if (RomRules.IsSkipDir(fileName) || RomRules.IsJunkDir(fileName))
				{
					continue;
				}
				try
				{
					if ((File.GetAttributes(text) & FileAttributes.ReparsePoint) != 0)
					{
						continue;
					}
				}
				catch
				{
					continue;
				}
				string text2 = RomRules.Guess(fileName);
				bool flag = false;
				try
				{
					foreach (string item in Directory.EnumerateFiles(text))
					{
						if (IsRomLike(item))
						{
							flag = true;
							break;
						}
					}
				}
				catch
				{
				}
				if (text2 != "" || flag)
				{
					List<string> list = new List<string>();
					List<string> list2 = RomFilesIn(text, list);
					if (text2 == "")
					{
						text2 = RomRules.GuessByExt(list2);
					}
					if (text2 == "")
					{
						text2 = GuessByArchive(list2);
					}
					int num = (ArcadeLike(text2) ? Enumerable.Count(list2, (string x) => ExtOf(x) == "zip" || ExtOf(x) == "7z") : list2.Count);
					string text3 = text.Substring(Math.Min(text.Length, root.TrimEnd('\\').Length)).TrimStart('\\');
					if (num > 0)
					{
						result.Add(Obj("name", text3, "path", text, "count", num, "datCount", list.Count, "datName", DatHeaderName(list), "guess", text2, "isRoot", false));
					}
				}
				else if (depth < 3)
				{
					CollectFolders(text, depth + 1, root, result);
				}
			}
		}

		private Resp DoLibInspect(Dictionary<string, object> body)
		{
			string fullPath = Path.GetFullPath(S(body, "path"));
			if (!Directory.Exists(fullPath))
			{
				throw new ApiException("A pasta selecionada não foi encontrada.", 400);
			}
			List<object> list = new List<object>();
			CollectFolders(fullPath, 0, fullPath, list);
			List<string> list2 = new List<string>();
			int num = 0;
			try
			{
				foreach (string item in Directory.EnumerateFiles(fullPath))
				{
					if (ExtOf(item) == "dat")
					{
						num++;
					}
					else if (IsRomLike(item))
					{
						list2.Add(item);
					}
				}
			}
			catch
			{
			}
			if (list2.Count > 0)
			{
				string fileName = Path.GetFileName(fullPath.TrimEnd('\\'));
				string text = RomRules.Guess(fileName);
				if (text == "")
				{
					text = RomRules.GuessByExt(list2);
				}
				if (text == "")
				{
					text = GuessByArchive(list2);
				}
				list.Add(Obj("name", fileName + " (arquivos soltos)", "path", fullPath, "count", list2.Count, "datCount", num, "guess", text, "isRoot", true));
			}
			return JsonResp(200, Obj("root", fullPath, "folders", list, "exeGuess", FindExe(fullPath)));
		}

		private Resp DoLibCores(Dictionary<string, object> body)
		{
			string exe = S(body, "exe");
			List<string> list = new List<string>();
			try
			{
				string path = RetroDir(exe, "libretro_directory", "cores");
				if (Directory.Exists(path))
				{
					string[] files = Directory.GetFiles(path, "*_libretro.dll");
					foreach (string path2 in files)
					{
						list.Add(Regex.Replace(Path.GetFileName(path2), "_libretro\\.dll$", "", RegexOptions.IgnoreCase).ToLowerInvariant());
					}
				}
			}
			catch
			{
			}
			return JsonResp(200, Obj("cores", list));
		}

		private static string RetroConfigValue(string cfg, string key)
		{
			try
			{
				if (!File.Exists(cfg))
				{
					return "";
				}
				string[] array = File.ReadAllLines(cfg);
				foreach (string input in array)
				{
					Match match = Regex.Match(input, "^\\s*" + Regex.Escape(key) + "\\s*=\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);
					if (match.Success)
					{
						return match.Groups[1].Value.Replace("\\\\", "\\");
					}
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
			return "";
		}

		private static string RetroDir(string exe, string setting, string fallback)
		{
			string path = Path.GetDirectoryName(exe) ?? "";
			string text = RetroConfigValue(Path.Combine(path, "retroarch.cfg"), setting);
			if (text.Length == 0)
			{
				text = RetroConfigValue(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "retroarch.cfg"), setting);
			}
			if (string.IsNullOrEmpty(text) || text.Equals("default", StringComparison.OrdinalIgnoreCase))
			{
				return Path.Combine(path, fallback);
			}
			try
			{
				text = Environment.ExpandEnvironmentVariables(text);
				return Path.GetFullPath(Path.IsPathRooted(text) ? text : Path.Combine(path, text));
			}
			catch
			{
				return Path.Combine(path, fallback);
			}
		}

		private static void ValidateRetro(Profile p)
		{
			if (!Regex.IsMatch(Path.GetFileName(p.exe) ?? "", "^retroarch(?:_debug|64)?\\.exe$", RegexOptions.IgnoreCase))
			{
				throw new ApiException("Este sistema não está associado a uma instalação do RetroArch. Configure o RetroArch como emulador.", 400);
			}
		}

		private static string CorePath(Profile p, string core)
		{
			ValidateRetro(p);
			if (!Regex.IsMatch(core ?? "", "^[a-zA-Z0-9_\\-]{1,96}$"))
			{
				throw new ApiException("Identificador de núcleo inválido.", 400);
			}
			string path = RetroDir(p.exe, "libretro_directory", "cores");
			string text = Path.Combine(path, core + "_libretro.dll");
			if (!File.Exists(text))
			{
				throw new ApiException("O núcleo selecionado não está instalado: " + core + ". Abra o RetroArch e instale o núcleo, ou escolha outro.", 400);
			}
			return text;
		}

		private Resp DoRetroarchCores(Dictionary<string, object> body)
		{
			string system = S(body, "system");
			Profile profile = GetProfile(system);
			ValidateRetro(profile);
			string text = RetroDir(profile.exe, "libretro_directory", "cores");
			string path = RetroDir(profile.exe, "libretro_info_path", "info");
			string ext = S(body, "extension").TrimStart('.').ToLowerInvariant();
			List<object> list = new List<object>();
			if (Directory.Exists(text))
			{
				foreach (string item in Directory.EnumerateFiles(text, "*_libretro.dll").Take(500))
				{
					string fileName = Path.GetFileName(item);
					fileName = Regex.Replace(fileName, "_libretro\\.dll$", "", RegexOptions.IgnoreCase);
					string text2 = Path.Combine(path, fileName + "_libretro.info");
					if (!File.Exists(text2))
					{
						text2 = Path.Combine(text, fileName + "_libretro.info");
					}
					string text3 = RetroConfigValue(text2, "display_name");
					if (text3.Length == 0)
					{
						text3 = fileName.Replace('_', ' ');
					}
					string text4 = RetroConfigValue(text2, "supported_extensions");
					bool flag = !string.IsNullOrWhiteSpace(text4);
					bool flag2 = !flag || ext.Length == 0 || ext == "zip" || ext == "7z" || ext == "rar" || text4.Split('|').Any((string x) => x.Trim().TrimStart('.').Equals(ext, StringComparison.OrdinalIgnoreCase));
					list.Add(Obj("id", fileName, "name", text3, "hasInfo", flag, "matchesExtension", flag2));
				}
			}
			return JsonResp(200, Obj("cores", list, "count", list.Count, "infoAvailable", list.Any((object x) => (bool)((Dictionary<string, object>)x)["hasInfo"])));
		}

		private static string BuildCoreArgs(Profile p, string game, string corePath, string launchId, bool diagnostic)
		{
			string input = BuildArgs(p.args, p.exe, game);
			input = Regex.Replace(input, "(?:^|\\s)(?:-L|--libretro)\\s+(?:\"[^\"]*\"|\\S+)", " ", RegexOptions.IgnoreCase).Trim();
			if (diagnostic)
			{
				string text = Path.Combine(Store.Dir, "retroarch-logs");
				Directory.CreateDirectory(text);
				input = "--verbose --log-file \"" + Path.Combine(text, launchId + ".log") + "\" " + input;
			}
			return "-L \"" + corePath + "\" " + input;
		}

		private static string StartRetroCore(Profile p, string game, string core, bool diagnostic)
		{
			string corePath = CorePath(p, core);
			string text = Guid.NewGuid().ToString("N");
			string arguments = BuildCoreArgs(p, game, corePath, text, diagnostic);
			ProcessStartInfo processStartInfo = new ProcessStartInfo(p.exe, arguments);
			processStartInfo.WorkingDirectory = Path.GetDirectoryName(p.exe);
			processStartInfo.UseShellExecute = false;
			Process process;
			try
			{
				process = Process.Start(processStartInfo);
			}
			catch (Exception ex)
			{
				throw new ApiException("Não foi possível abrir o RetroArch: " + ex.Message, 400);
			}
			if (process == null)
			{
				throw new ApiException("O Windows não iniciou o RetroArch.", 400);
			}
			lock (coreLaunchLock)
			{
				foreach (string item in (from x in coreLaunches
					where (DateTime.UtcNow - x.Value.Started).TotalMinutes > 30.0
					select x.Key).ToList())
				{
					try
					{
						coreLaunches[item].Process.Dispose();
					}
					catch
					{
					}
					coreLaunches.Remove(item);
				}
				coreLaunches[text] = new CoreLaunch
				{
					Process = process,
					Started = DateTime.UtcNow,
					LogFile = (diagnostic ? Path.Combine(Store.Dir, "retroarch-logs", text + ".log") : "")
				};
				return text;
			}
		}

		private static string RetroLogHint(string path)
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
			{
				return "";
			}
			try
			{
				using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					if (fileStream.Length > 262144)
					{
						fileStream.Seek(-262144L, SeekOrigin.End);
					}
					using (StreamReader streamReader = new StreamReader(fileStream))
					{
						string text = streamReader.ReadToEnd().ToLowerInvariant();
						if (text.Contains("failed to load content") || text.Contains("failed to load game"))
						{
							return "O log indica falha ao carregar o conteúdo. Verifique ROM, formato e núcleo.";
						}
						if (text.Contains("failed to load libretro core") || text.Contains("failed to open libretro"))
						{
							return "O log indica falha ao carregar o núcleo. Verifique se ele está íntegro e atualizado.";
						}
						if (text.Contains("firmware is missing") || text.Contains("missing bios") || text.Contains("missing firmware"))
						{
							return "O log aponta BIOS/firmware ausente. Verifique o diretório System do RetroArch.";
						}
					}
				}
			}
			catch
			{
			}
			return "";
		}

		private Resp DoRetroarchLaunchStatus(Dictionary<string, object> body)
		{
			string key = S(body, "id");
			CoreLaunch value;
			lock (coreLaunchLock)
			{
				if (!coreLaunches.TryGetValue(key, out value))
				{
					throw new ApiException("Esta tentativa não está mais disponível.", 404);
				}
			}
			int num = -1;
			bool flag;
			try
			{
				flag = value.Process.HasExited;
				if (flag)
				{
					num = value.Process.ExitCode;
				}
			}
			catch
			{
				flag = true;
			}
			double totalSeconds = (DateTime.UtcNow - value.Started).TotalSeconds;
			string text = (flag ? RetroLogHint(value.LogFile) : "");
			return JsonResp(200, Obj("running", !flag, "seconds", Math.Round(totalSeconds, 1), "exitCode", num, "hint", text, "rapidExit", flag && totalSeconds < 9.0));
		}

		private static void ApplyDat(Dictionary<string, object> rec, DatGame dg, bool arcade)
		{
			if (dg.IsBios || dg.IsDevice)
			{
				rec["skip"] = true;
			}
			rec["title"] = (arcade ? RomRules.CleanTitle(dg.Description) : dg.Description);
			rec["matched"] = true;
			rec["coverName"] = RomRules.CoverName(dg.Description);
		}

		private Resp DoImportStart(Dictionary<string, object> body)
		{
			lock (jobLock)
			{
				if (job != null && !job.Finished)
				{
					throw new ApiException("Já existe uma importação em andamento.", 400);
				}
				ImportJob j = new ImportJob();
				job = j;
				Thread thread = new Thread(() =>
				{
					try
					{
						j.Result = RunImport(body, j);
					}
					catch (ApiException ex)
					{
						j.Error = ex.Message;
					}
					catch (Exception ex2)
					{
						Store.Log(ex2);
						j.Error = ex2.Message;
					}
					j.Finished = true;
				});
				thread.IsBackground = true;
				thread.Start();
			}
			return JsonResp(200, Obj("ok", true));
		}

		private Resp DoImportStatus()
		{
			ImportJob importJob = job;
			if (importJob == null)
			{
				return JsonResp(200, Obj("state", "none"));
			}
			if (!importJob.Finished)
			{
				return JsonResp(200, Obj("state", "running", "phase", importJob.Phase, "done", importJob.Done, "total", importJob.Total));
			}
			if (importJob.Error != "")
			{
				return JsonResp(200, Obj("state", "error", "error", importJob.Error));
			}
			if (importJob.Cancel || importJob.Result == null)
			{
				return JsonResp(200, Obj("state", "cancelled"));
			}
			return JsonResp(200, Obj("state", "done", "result", importJob.Result));
		}

		private Resp DoImportCancel()
		{
			ImportJob importJob = job;
			if (importJob != null)
			{
				importJob.Cancel = true;
			}
			return JsonResp(200, Obj("ok", true));
		}

		private Dictionary<string, object> RunImport(Dictionary<string, object> body, ImportJob jb)
		{
			string text = S(body, "root");
			string datDir = S(body, "datDir");
			bool flag = S(body, "online").ToLowerInvariant() != "false";
			object value;
			if (!body.TryGetValue("folders", out value) || !(value is IEnumerable))
			{
				throw new ApiException("Nenhuma pasta foi informada.", 400);
			}
			StringComparer ordinalIgnoreCase = StringComparer.OrdinalIgnoreCase;
			jb.Phase = "Lendo as pastas e subpastas…";
			List<string> list = new List<string>();
			if (text != "" && Directory.Exists(text))
			{
				List<string> list2 = new List<string>();
				List<string> dirs = new List<string>();
				bool truncated;
				EnumScanFiles(text, 100000, 0, new List<string> { "dat" }, list2, dirs, out truncated);
				foreach (string item in list2)
				{
					if (!list.Contains(item, ordinalIgnoreCase))
					{
						list.Add(item);
					}
				}
			}
			foreach (string item2 in GlobalDats(text, datDir))
			{
				if (!list.Contains(item2, ordinalIgnoreCase))
				{
					list.Add(item2);
				}
			}
			List<FolderWork> list3 = new List<FolderWork>();
			foreach (object item3 in (IEnumerable)value)
			{
				if (jb.Cancel)
				{
					return null;
				}
				Dictionary<string, object> dictionary = item3 as Dictionary<string, object>;
				if (dictionary == null)
				{
					continue;
				}
				string fullPath = Path.GetFullPath(S(dictionary, "path"));
				string text2 = S(dictionary, "system");
				if (!Regex.IsMatch(text2, "^[a-z0-9]+$") || !Directory.Exists(fullPath))
				{
					continue;
				}
				bool flag2 = text != "" && string.Equals(Path.GetFullPath(text).TrimEnd('\\'), fullPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
				FolderWork folderWork = new FolderWork();
				folderWork.Path = fullPath;
				folderWork.System = text2;
				folderWork.LocalDats = new List<string>();
				if (flag2)
				{
					folderWork.Roms = new List<string>();
					string[] files = Directory.GetFiles(fullPath);
					foreach (string text3 in files)
					{
						if (ExtOf(text3) == "dat")
						{
							folderWork.LocalDats.Add(text3);
						}
						else if (IsRomLike(text3))
						{
							folderWork.Roms.Add(text3);
						}
					}
				}
				else
				{
					folderWork.Roms = RomFilesIn(fullPath, folderWork.LocalDats);
				}
				list3.Add(folderWork);
				jb.Total += folderWork.Roms.Count;
			}
			foreach (string item4 in list)
			{
				if (jb.Cancel)
				{
					return null;
				}
				jb.Phase = "Lendo o .dat: " + Path.GetFileName(item4);
				DatIndex.ForFile(item4);
			}
			List<Dictionary<string, object>> list4 = new List<Dictionary<string, object>>();
			List<object> list5 = new List<object>();
			HashSet<string> hashSet = new HashSet<string>(ordinalIgnoreCase);
			foreach (FolderWork item5 in list3)
			{
				if (jb.Cancel)
				{
					return null;
				}
				string system = item5.System;
				string fileName = Path.GetFileName(item5.Path.TrimEnd('\\'));
				List<string> list6 = new List<string>();
				foreach (string item6 in list)
				{
					if (!item5.LocalDats.Contains(item6, ordinalIgnoreCase))
					{
						list6.Add(item6);
					}
				}
				DatSet datSet = DatSet.Of(item5.LocalDats);
				DatSet datSet2 = DatSet.Of(list6);
				HashSet<string> hashSet2 = RelatedSet(item5.Roms);
				bool flag3 = ArcadeLike(system);
				List<Dictionary<string, object>> list7 = new List<Dictionary<string, object>>();
				List<Pending> list8 = new List<Pending>();
				jb.Phase = "Reconhecendo jogos: " + fileName;
				foreach (string rom in item5.Roms)
				{
					if (jb.Cancel)
					{
						return null;
					}
					jb.Done++;
					if (list4.Count >= 100000)
					{
						jb.Phase = "Limite de segurança de 100.000 registros atingido.";
						break;
					}
					string text4 = ExtOf(rom);
					if (flag3 && text4 != "zip" && text4 != "7z")
					{
						continue;
					}
					string fullPath2 = Path.GetFullPath(rom);
					if (hashSet2.Contains(fullPath2) || !hashSet.Add(fullPath2))
					{
						continue;
					}
					string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(rom);
					string text5 = fileNameWithoutExtension;
					Dictionary<string, object> dictionary2 = Obj("system", system, "path", fullPath2, "format", text4.ToUpperInvariant());
					if (text4 == "zip")
					{
						List<ArchiveEntryInfo> list9 = ArchiveInspector.Inspect(rom, 2048);
						string text6 = ArchiveInspector.GuessTitle(list9);
						string value2 = ArchiveInspector.InferSystem(list9);
						dictionary2["isArchive"] = true;
						dictionary2["archiveEntryCount"] = list9.Count;
						if (list9.Count > 0)
						{
							dictionary2["archiveInspected"] = true;
						}
						if (!string.IsNullOrEmpty(text6))
						{
							dictionary2["archiveTitle"] = text6;
							text5 = text6;
						}
						ArchiveEntryInfo archiveEntryInfo = list9.FirstOrDefault((ArchiveEntryInfo x) => x.Extension == "m3u") ?? list9.FirstOrDefault((ArchiveEntryInfo x) => x.Extension == "cue");
						if (archiveEntryInfo == null)
						{
							archiveEntryInfo = list9.FirstOrDefault((ArchiveEntryInfo x) => !string.IsNullOrEmpty(x.Extension) && !RomRules.NonRom.Contains(x.Extension));
						}
						if (archiveEntryInfo != null)
						{
							dictionary2["archiveMainEntry"] = archiveEntryInfo.Name;
						}
						if (!string.IsNullOrEmpty(value2))
						{
							dictionary2["detectedSystem"] = value2;
						}
					}
					DatGame datGame = datSet.Find(rom, text5, text4);
					if (datGame == null)
					{
						datGame = datSet2.Find(rom, text5, text4);
					}
					if (datGame != null)
					{
						ApplyDat(dictionary2, datGame, flag3);
					}
					else
					{
						string title = (string)(dictionary2["title"] = text5.Replace('_', ' ').Trim());
						dictionary2["matched"] = false;
						dictionary2["coverName"] = RomRules.CoverName(title);
						Pending pending = new Pending();
						pending.File = rom;
						pending.Base = text5;
						pending.Ext = text4;
						pending.Rec = dictionary2;
						list8.Add(pending);
					}
					list4.Add(dictionary2);
					list7.Add(dictionary2);
				}
				List<string> list10 = new List<string>();
				if (flag && list8.Count > 0)
				{
					foreach (string item7 in RomRules.OnlineDatNames(system))
					{
						if (list8.Count == 0 || jb.Cancel)
						{
							break;
						}
						jb.Phase = "Procurando os nomes oficiais dos jogos (" + item7 + ")";
						string text8 = RomRules.DownloadDat(item7);
						if (text8 == null)
						{
							continue;
						}
						jb.Phase = "Comparando com: " + item7;
						DatSet datSet3 = DatSet.Of(new List<string>(new string[1] { text8 }));
						int count = list8.Count;
						for (int num = list8.Count - 1; num >= 0; num--)
						{
							DatGame datGame2 = datSet3.Find(list8[num].File, list8[num].Base, list8[num].Ext);
							if (datGame2 != null)
							{
								ApplyDat(list8[num].Rec, datGame2, flag3);
								list8.RemoveAt(num);
							}
						}
						if (list8.Count < count)
						{
							list10.Add(item7);
						}
					}
				}
				int num2 = 0;
				int num3 = 0;
				int num4 = 0;
				foreach (Dictionary<string, object> item8 in list7)
				{
					if (item8.ContainsKey("skip"))
					{
						num4++;
						continue;
					}
					num2++;
					if ((bool)item8["matched"])
					{
						num3++;
					}
				}
				List<string> list11 = new List<string>();
				foreach (Pending item9 in list8)
				{
					if (list11.Count < 12)
					{
						list11.Add(item9.Base);
						continue;
					}
					break;
				}
				List<string> list12 = new List<string>();
				foreach (string localDat in item5.LocalDats)
				{
					list12.Add(Path.GetFileName(localDat));
				}
				list5.Add(Obj("path", item5.Path, "system", system, "total", num2, "matched", num3, "bios", num4, "dats", list12, "online", list10, "unmatched", list11, "poolDats", list6.Count));
			}
			if (jb.Cancel)
			{
				return null;
			}
			List<object> list13 = new List<object>();
			foreach (Dictionary<string, object> item10 in list4)
			{
				if (!item10.ContainsKey("skip"))
				{
					list13.Add(item10);
				}
			}
			return Obj("games", list13, "report", list5, "count", list13.Count);
		}

		private Resp DoLibIdentify(Dictionary<string, object> body)
		{
			string text = S(body, "system");
			if (!Regex.IsMatch(text, "^[a-z0-9]+$"))
			{
				throw new ApiException("Sistema inválido.", 400);
			}
			List<object> list = Util.List(body.ContainsKey("paths") ? body["paths"] : null);
			if (list.Count > 3000)
			{
				throw new ApiException("Muitos arquivos de uma vez.", 400);
			}
			List<string> list2 = new List<string>();
			foreach (string item in RomRules.OnlineDatNames(text))
			{
				string text2 = RomRules.DownloadDat(item);
				if (text2 != null)
				{
					list2.Add(text2);
				}
			}
			if (list2.Count == 0)
			{
				return JsonResp(200, Obj("results", new List<object>(), "error", "Lista oficial deste sistema indisponível (sem internet?)."));
			}
			DatSet datSet = DatSet.Of(list2);
			List<object> list3 = new List<object>();
			foreach (object item2 in list)
			{
				string text3 = (item2 ?? "").ToString();
				try
				{
					if (!Path.IsPathRooted(text3) || !File.Exists(text3) || new FileInfo(text3).Length > 67108864)
					{
						continue;
					}
					DatGame datGame = null;
					string text4 = "crc";
					List<string> list4 = new List<string>();
					foreach (string item3 in ContentCrcs(text3, list4))
					{
						foreach (DatIndex item4 in datSet.Items)
						{
							List<DatGame> value;
							if (item4.ByCrc.TryGetValue(item3, out value) && value.Count > 0)
							{
								datGame = value[0];
								break;
							}
						}
						if (datGame != null)
						{
							break;
						}
					}
					if (datGame == null)
					{
						foreach (string item5 in list4)
						{
							datGame = MatchHeaderTitle(datSet, item5);
							if (datGame != null)
							{
								text4 = "cabecalho";
								break;
							}
						}
					}
					if (datGame != null)
					{
						list3.Add(Obj("path", text3, "title", datGame.Description, "coverName", RomRules.CoverName(datGame.Description), "how", text4));
					}
				}
				catch (Exception ex)
				{
					Store.Warn("Identificar " + Path.GetFileName(text3) + ": " + ex.Message);
				}
			}
			return JsonResp(200, Obj("results", list3, "checked", list.Count));
		}

		private static List<string> ContentCrcs(string path, List<string> headerTitles)
		{
			List<string> crcs = new List<string>();
			Action<byte[], string> action = (byte[] data, string ext) =>
			{
				crcs.Add(Crc.OfBytes(data));
				byte[] array3 = SmdToRaw(data, ext);
				if (array3 != null)
				{
					crcs.Add(Crc.OfBytes(array3));
				}
				if (headerTitles != null)
				{
					foreach (string item in HeaderTitles(array3 ?? data))
					{
						if (!headerTitles.Contains(item))
						{
							headerTitles.Add(item);
						}
					}
				}
				if (data.Length > 512 && data.Length % 1024 == 512)
				{
					byte[] array4 = new byte[data.Length - 512];
					Buffer.BlockCopy(data, 512, array4, 0, array4.Length);
					crcs.Add(Crc.OfBytes(array4));
				}
			};
			if (ExtOf(path) == "zip" && new FileInfo(path).Length == 0)
			{
				return crcs;
			}
			if (ExtOf(path) == "zip" && !ZipUtil.LooksLikeZip(path))
			{
				byte[] array = File.ReadAllBytes(path);
				string[] array2 = new string[3] { "smd", "md", "bin" };
				foreach (string text in array2)
				{
					if (identifyExts.Contains(text))
					{
						action(array, text);
						break;
					}
				}
				if (crcs.Count == 0)
				{
					crcs.Add(Crc.OfBytes(array));
				}
				return crcs.Distinct().ToList();
			}
			if (ExtOf(path) == "zip")
			{
				crcs.AddRange(ZipUtil.Crcs(path));
				if (crcs.Count == 0)
				{
					try
					{
						crcs.AddRange(ArchiveInspector.Crcs(path));
					}
					catch
					{
					}
				}
				try
				{
					using (ZipArchive zipArchive = ZipFile.OpenRead(path))
					{
						foreach (ZipArchiveEntry entry in zipArchive.Entries)
						{
							string text2 = ExtOf(entry.FullName);
							if (!identifyExts.Contains(text2) || entry.Length <= 0 || entry.Length > 67108864)
							{
								continue;
							}
							try
							{
								using (Stream stream = entry.Open())
								{
									using (MemoryStream memoryStream = new MemoryStream())
									{
										stream.CopyTo(memoryStream);
										action(memoryStream.ToArray(), text2);
									}
								}
							}
							catch (InvalidDataException)
							{
							}
						}
					}
				}
				catch (InvalidDataException)
				{
					if (crcs.Count == 0)
					{
						throw;
					}
				}
				return crcs.Distinct().ToList();
			}
			if (identifyExts.Contains(ExtOf(path)))
			{
				action(File.ReadAllBytes(path), ExtOf(path));
			}
			return crcs;
		}

		private static List<string> HeaderTitles(byte[] d)
		{
			List<string> list = new List<string>();
			Func<int, int, string> func = (int off, int len) =>
			{
				if (off < 0 || off + len > d.Length)
				{
					return "";
				}
				StringBuilder stringBuilder = new StringBuilder();
				for (int i = 0; i < len; i++)
				{
					byte b2 = d[off + i];
					stringBuilder.Append((char)((b2 >= 32 && b2 < 127) ? b2 : 32));
				}
				string text4 = Regex.Replace(stringBuilder.ToString(), "\\s+", " ").Trim();
				return (text4.Count(char.IsLetter) < 3) ? "" : text4;
			};
			if (d.Length > 512 && Encoding.ASCII.GetString(d, 256, 4) == "SEGA")
			{
				string text = func(336, 48);
				string text2 = func(288, 48);
				if (text.Length > 0)
				{
					list.Add(text);
				}
				if (text2.Length > 0 && text2 != text)
				{
					list.Add(text2);
				}
				return list;
			}
			int num = ((d.Length % 1024 == 512) ? 512 : 0);
			int[] array = new int[2] { 32704, 65472 };
			foreach (int num3 in array)
			{
				int num4 = num + num3;
				if (num4 + 32 > d.Length)
				{
					continue;
				}
				byte b = d[num4 + 21];
				if ((b & 0xE0) == 32)
				{
					string text3 = func(num4, 21);
					if (text3.Length > 0)
					{
						list.Add(text3);
					}
				}
			}
			return list;
		}

		private static DatGame MatchHeaderTitle(DatSet set, string header)
		{
			Func<string, string> func = (string s) => Regex.Replace((s ?? "").ToLowerInvariant().Replace("&", "and"), "[^a-z0-9]", "");
			string text = func(header);
			if (text.Length < 4)
			{
				return null;
			}
			DatGame datGame = null;
			double num = 0.0;
			foreach (DatIndex item in set.Items)
			{
				foreach (DatGame item2 in item.Search(header, 40))
				{
					string text2 = item2.Description ?? "";
					if (Regex.IsMatch(text2, "\\((Beta|Proto|Demo|Sample|Pirate|Unl|Hack)", RegexOptions.IgnoreCase))
					{
						continue;
					}
					string text3 = func(Regex.Replace(text2, "\\s*[\\(\\[].*$", "").Replace(", The", "").Replace(", A", ""));
					double num2 = ((text3 == text || text3 == func("The " + header)) ? 3 : (((text3.StartsWith(text) && text.Length >= 6) || (text.StartsWith(text3) && text3.Length >= 6)) ? 2 : 0));
					if (num2 != 0.0)
					{
						if (text2.Contains("(USA") || text2.Contains("World"))
						{
							num2 += 0.3;
						}
						else if (text2.Contains("Europe"))
						{
							num2 += 0.2;
						}
						if (Regex.IsMatch(text2, "\\((Virtual Console|Rev |Alt|.*Collection|Sega Ages)", RegexOptions.IgnoreCase))
						{
							num2 -= 0.15;
						}
						if (num2 > num || (num2 == num && datGame != null && text2.Length < datGame.Description.Length))
						{
							datGame = item2;
							num = num2;
						}
					}
				}
			}
			if (!(num >= 2.0))
			{
				return null;
			}
			return datGame;
		}

		private static byte[] SmdToRaw(byte[] d, string ext)
		{
			bool flag = d.Length > 512 && d[8] == 170 && d[9] == 187;
			if (!(ext == "smd") && !flag)
			{
				return null;
			}
			int num = (((d.Length - 512) % 16384 == 0 && d.Length > 512) ? 512 : ((d.Length % 16384 != 0) ? (-1) : 0));
			if (num < 0)
			{
				return null;
			}
			byte[] array = new byte[d.Length - num];
			for (int i = 0; i < array.Length / 16384; i++)
			{
				int num2 = num + i * 16384;
				int num3 = i * 16384;
				for (int j = 0; j < 8192; j++)
				{
					array[num3 + j * 2 + 1] = d[num2 + j];
					array[num3 + j * 2] = d[num2 + 8192 + j];
				}
			}
			return array;
		}

		private Resp DoLibLookup(Dictionary<string, object> body)
		{
			string text = S(body, "system");
			string text2 = S(body, "query").Trim();
			string text3 = S(body, "root");
			if (!Regex.IsMatch(text, "^[a-z0-9]+$") || text2.Length < 2)
			{
				throw new ApiException("Digite pelo menos 2 letras do nome.", 400);
			}
			StringComparer ordinalIgnoreCase = StringComparer.OrdinalIgnoreCase;
			List<string> list = new List<string>();
			foreach (string item in RomRules.OnlineDatNames(text))
			{
				string text4 = RomRules.DownloadDat(item);
				if (text4 != null && !list.Contains(text4, ordinalIgnoreCase))
				{
					list.Add(text4);
				}
			}
			if (text3 != "" && Directory.Exists(text3))
			{
				List<string> list2 = new List<string>();
				List<string> dirs = new List<string>();
				bool truncated;
				EnumScanFiles(text3, 100000, 0, new List<string> { "dat" }, list2, dirs, out truncated);
				foreach (string item2 in list2)
				{
					if (!list.Contains(item2, ordinalIgnoreCase))
					{
						list.Add(item2);
					}
				}
			}
			DatSet datSet = DatSet.Of(list);
			bool flag = ArcadeLike(text);
			List<object> list3 = new List<object>();
			HashSet<string> hashSet = new HashSet<string>(ordinalIgnoreCase);
			foreach (DatIndex item3 in datSet.Items)
			{
				foreach (DatGame item4 in item3.Search(text2, 15))
				{
					if (hashSet.Add(item4.Description))
					{
						list3.Add(Obj("title", flag ? RomRules.CleanTitle(item4.Description) : item4.Description, "coverName", RomRules.CoverName(item4.Description), "dat", item3.FileName));
						if (list3.Count >= 25)
						{
							break;
						}
					}
				}
				if (list3.Count >= 25)
				{
					break;
				}
			}
			return JsonResp(200, Obj("results", list3, "datsUsed", datSet.Items.Count));
		}

		private Resp DoCoverCustom(Dictionary<string, object> body)
		{
			string text = S(body, "system");
			string text2 = S(body, "name");
			string fullPath = Path.GetFullPath(S(body, "path"));
			string text3 = ExtOf(fullPath);
			if (!Regex.IsMatch(text, "^[a-z0-9]+$") || text2.Length == 0 || text2.Length > 200)
			{
				throw new ApiException("Pedido inválido.", 400);
			}
			if (!File.Exists(fullPath) || (text3 != "png" && text3 != "jpg" && text3 != "jpeg" && text3 != "webp" && text3 != "bmp" && text3 != "gif"))
			{
				throw new ApiException("Escolha uma imagem (png, jpg, webp, bmp ou gif).", 400);
			}
			if (new FileInfo(fullPath).Length > 10485760)
			{
				throw new ApiException("A imagem é grande demais (máximo 10 MB).", 400);
			}
			string text4 = RomRules.CoverName(text2);
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			foreach (char oldChar in invalidFileNameChars)
			{
				text4 = text4.Replace(oldChar, '_');
			}
			string text5 = Path.Combine(Store.Dir, "covers\\" + text);
			Directory.CreateDirectory(text5);
			string text6 = Path.Combine(text5, text4 + ".png");
			File.Copy(fullPath, text6, true);
			File.SetLastWriteTimeUtc(text6, DateTime.UtcNow);
			return JsonResp(200, Obj("ok", true));
		}

		private static string StorePath(string key)
		{
			if (!Regex.IsMatch(key ?? "", "^[a-z0-9_]{1,64}$"))
			{
				throw new ApiException("Chave inválida.", 400);
			}
			return Path.Combine(Store.Dir, "store\\" + key + ".json");
		}

		private Resp DoStoreGet(Req q)
		{
			string value;
			q.Query.TryGetValue("key", out value);
			string path = StorePath(value);
			if (!File.Exists(path))
			{
				Resp resp = new Resp();
				resp.Status = 204;
				return resp;
			}
			Resp resp2 = new Resp();
			resp2.Type = "text/plain; charset=utf-8";
			resp2.Body = File.ReadAllBytes(path);
			return resp2;
		}

		private Resp DoStoreSet(Req q)
		{
			string value;
			q.Query.TryGetValue("key", out value);
			string text = StorePath(value);
			Directory.CreateDirectory(Path.GetDirectoryName(text));
			string text2 = text + "." + Guid.NewGuid().ToString("N") + ".tmp";
			File.WriteAllText(text2, q.Body, new UTF8Encoding(false));
			try
			{
				if (File.Exists(text))
				{
					File.Replace(text2, text, null);
				}
				else
				{
					File.Move(text2, text);
				}
			}
			finally
			{
				try
				{
					if (File.Exists(text2))
					{
						File.Delete(text2);
					}
				}
				catch
				{
				}
			}
			return JsonResp(200, Obj("ok", true));
		}

		private Resp DoCover(Req q)
		{
			string value;
			q.Query.TryGetValue("system", out value);
			string value2;
			q.Query.TryGetValue("name", out value2);
			value = value ?? "";
			value2 = value2 ?? "";
			if (!Regex.IsMatch(value, "^[a-z0-9]+$") || value2.Length == 0 || value2.Length > 220)
			{
				throw new ApiException("Pedido de capa inválido.", 400);
			}
			string text = RomRules.CoverName(value2);
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			foreach (char oldChar in invalidFileNameChars)
			{
				text = text.Replace(oldChar, '_');
			}
			string text2 = Path.Combine(Store.Dir, "covers\\" + value);
			Directory.CreateDirectory(text2);
			string text3 = Path.Combine(text2, text + ".png");
			string path = text3 + ".miss";
			if (File.Exists(text3))
			{
				return ImageResp(CoverService.ReadCompact(text3, 400, 163840));
			}
			if (File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays < 7.0)
			{
				return JsonResp(404, Obj("error", "Sem capa."));
			}
			coverGate.Wait();
			Util.NetFailed = false;
			try
			{
				if (File.Exists(text3))
				{
					return ImageResp(CoverService.ReadCompact(text3, 400, 163840));
				}
				string source = "libretro";
				byte[] array = RomRules.DownloadCover(value, value2);
				if (array == null)
				{
					array = CoverService.FuzzyLibretro(value, value2);
					source = "libretro-aproximado";
				}
				if (array == null)
				{
					array = CoverService.SteamGridDbByName(value2);
					source = "steamgriddb";
				}
				if (array != null)
				{
					File.WriteAllBytes(text3, array);
					CoverService.WriteMeta(text3, source, value2);
					return ImageResp(CoverService.Compact(text3, array, 400));
				}
				if (!Util.NetFailed)
				{
					File.WriteAllText(path, "");
				}
			}
			finally
			{
				coverGate.Release();
			}
			return JsonResp(404, Obj("error", "Sem capa."));
		}

		private static Resp DoAsset(string rel)
		{
			rel = Uri.UnescapeDataString(rel ?? "");
			if (!Regex.IsMatch(rel, "^[A-Za-z0-9_\\-]+(/[A-Za-z0-9_\\-]+)*\\.[A-Za-z0-9]+$"))
			{
				return JsonResp(404, Obj("error", "Arquivo não encontrado."));
			}
			string text = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets");
			string fullPath = Path.GetFullPath(Path.Combine(text, rel.Replace('/', '\\')));
			if (!fullPath.StartsWith(text.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
			{
				return JsonResp(404, Obj("error", "Arquivo não encontrado."));
			}
			string text2 = ExtOf(fullPath);
			Resp resp = new Resp();
			string type;
			switch (text2)
			{
			default:
				type = "application/octet-stream";
				break;
			case "js":
				type = "text/javascript; charset=utf-8";
				break;
			case "css":
				type = "text/css; charset=utf-8";
				break;
			case "gif":
				type = "image/gif";
				break;
			case "svg":
				type = "image/svg+xml";
				break;
			case "jpg":
			case "jpeg":
				type = "image/jpeg";
				break;
			case "webp":
				type = "image/webp";
				break;
			case "png":
				type = "image/png";
				break;
			case "html":
				type = "text/html; charset=utf-8";
				break;
			}
			resp.Type = type;
			resp.Body = File.ReadAllBytes(fullPath);
			Dictionary<string, string> headers = resp.Headers;
			string value;
			switch (text2)
			{
			default:
				value = "public, max-age=86400";
				break;
			case "js":
			case "css":
			case "html":
				value = "no-cache";
				break;
			}
			headers["Cache-Control"] = value;
			return resp;
		}

		private static Resp ImageResp(byte[] data)
		{
			Resp resp = new Resp();
			resp.Type = CoverService.ImageType(data);
			resp.Body = data;
			resp.Headers["Cache-Control"] = "public, max-age=86400";
			return resp;
		}

		private Resp DoLaunch(Dictionary<string, object> body)
		{
			string text = S(body, "system");
			Profile profile = GetProfile(text);
			string fullPath = Path.GetFullPath(profile.root);
			string text2 = S(body, "path");
			if (Path.IsPathRooted(text2) || text2.Replace('\\', '/').Split('/').Contains(".."))
			{
				throw new ApiException("Caminho de jogo inválido.", 400);
			}
			string text3 = Path.GetFullPath(Path.Combine(fullPath, text2.Replace('/', '\\')));
			Relative(fullPath, text3);
			if (text == "ps3" && Directory.Exists(text3) && File.Exists(Path.Combine(text3, "PS3_GAME\\USRDIR\\EBOOT.BIN")))
			{
				text3 = Path.Combine(text3, "PS3_GAME\\USRDIR\\EBOOT.BIN");
			}
			if (text == "wiiu" && Directory.Exists(text3) && File.Exists(Path.Combine(text3, "code\\main.rpx")))
			{
				text3 = Path.Combine(text3, "code\\main.rpx");
			}
			if (!File.Exists(text3) && !Directory.Exists(text3))
			{
				throw new ApiException("O arquivo do jogo não foi encontrado. Refaça a varredura da pasta.", 400);
			}
			string text4 = ExtOf(text3);
			if (File.Exists(text3) && !profile.extensions.Contains(text4) && (!(text == "wiiu") || !(text4 == "rpx")) && (!(text == "ps3") || !(text4 == "bin")))
			{
				throw new ApiException("O formato não está habilitado para esta configuração.", 400);
			}
			if ((text == "ps3" && text4 == "pkg") || (text == "3ds" && text4 == "cia"))
			{
				throw new ApiException("Este pacote precisa ser instalado/importado no emulador.", 400);
			}
			switch (text4)
			{
			case "zip":
			case "7z":
			case "rar":
				if (!ArcadeLike(text) && ArchiveInspector.HasSevenZip())
				{
					List<ArchiveEntryInfo> list = ArchiveInspector.Inspect(text3, 2048);
					if (!list.Any((ArchiveEntryInfo x) => x.Extension == "cue" || x.Extension == "m3u") && !string.IsNullOrEmpty(ArchiveInspector.GuessTitle(list)))
					{
						text3 = ArchiveInspector.ExtractPrimary(text3, Path.Combine(Store.Dir, "extracted"));
					}
				}
				break;
			}
			string text5 = S(body, "core");
			if (!string.IsNullOrEmpty(text5))
			{
				if (Util.ValidId(S(body, "gameId")))
				{
					SaveBackups.Remember(S(body, "gameId"), profile.exe, text3);
				}
				string text6 = StartRetroCore(profile, text3, text5, S(body, "diagnostic").Equals("true", StringComparison.OrdinalIgnoreCase));
				TrackCoreLaunch(body, text6, profile.exe);
				return JsonResp(200, Obj("ok", true, "system", text, "launchId", text6, "core", text5));
			}
			BeforeLaunch(body, profile, text3);
			Playtime.Track(S(body, "gameId"), S(body, "title"), RunExe(profile.exe, BuildArgs(profile.args, profile.exe, text3)), profile.exe, "");
			return JsonResp(200, Obj("ok", true, "system", text));
		}

		private Resp DoLaunchFile(Dictionary<string, object> body)
		{
			string text = S(body, "system");
			Profile profile = GetProfile(text);
			string text2 = Path.GetFullPath(S(body, "path"));
			if (!File.Exists(text2))
			{
				throw new ApiException("O arquivo do jogo não foi encontrado.", 400);
			}
			string text3 = ExtOf(text2);
			if (!profile.extensions.Contains(text3))
			{
				throw new ApiException("Esse formato não está habilitado para o emulador configurado.", 400);
			}
			switch (text3)
			{
			case "zip":
			case "7z":
			case "rar":
				if (!ArcadeLike(text) && ArchiveInspector.HasSevenZip())
				{
					List<ArchiveEntryInfo> list = ArchiveInspector.Inspect(text2, 2048);
					if (!list.Any((ArchiveEntryInfo x) => x.Extension == "cue" || x.Extension == "m3u") && !string.IsNullOrEmpty(ArchiveInspector.GuessTitle(list)))
					{
						text2 = ArchiveInspector.ExtractPrimary(text2, Path.Combine(Store.Dir, "extracted"));
					}
				}
				break;
			}
			string text4 = S(body, "core");
			if (!string.IsNullOrEmpty(text4))
			{
				if (Util.ValidId(S(body, "gameId")))
				{
					SaveBackups.Remember(S(body, "gameId"), profile.exe, text2);
				}
				string text5 = StartRetroCore(profile, text2, text4, S(body, "diagnostic").Equals("true", StringComparison.OrdinalIgnoreCase));
				TrackCoreLaunch(body, text5, profile.exe);
				return JsonResp(200, Obj("ok", true, "system", text, "launchId", text5, "core", text4));
			}
			BeforeLaunch(body, profile, text2);
			Playtime.Track(S(body, "gameId"), S(body, "title"), RunExe(profile.exe, BuildArgs(profile.args, profile.exe, text2)), profile.exe, "");
			return JsonResp(200, Obj("ok", true, "system", text));
		}

		private Resp DoLaunchShortcut(Dictionary<string, object> body)
		{
			string fullPath = Path.GetFullPath(S(body, "root"));
			string fullPath2 = Path.GetFullPath(S(body, "path"));
			if (!Directory.Exists(fullPath) || ExtOf(fullPath2) != "lnk" || !File.Exists(fullPath2))
			{
				throw new ApiException("O atalho selecionado não foi encontrado.", 400);
			}
			if (!fullPath2.StartsWith(fullPath.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
			{
				throw new ApiException("O atalho precisa estar dentro da pasta do emulador selecionada.", 400);
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(fullPath2);
			processStartInfo.UseShellExecute = true;
			Process process = Process.Start(processStartInfo);
			string text = ShortcutTarget(fullPath2);
			Playtime.Track(S(body, "gameId"), S(body, "title"), process, text, string.IsNullOrEmpty(text) ? "" : Path.GetDirectoryName(text));
			return JsonResp(200, Obj("ok", true));
		}

		private Resp DoLaunchApp(Dictionary<string, object> body)
		{
			string fullPath = Path.GetFullPath(S(body, "path"));
			if (ExtOf(fullPath) != "exe" || !File.Exists(fullPath))
			{
				throw new ApiException("O executável selecionado não foi encontrado.", 400);
			}
			if (!LibraryMentionsPath(fullPath))
			{
				throw new ApiException("Este executável não está na sua biblioteca. Adicione-o pelo botão + antes de abrir.", 403);
			}
			Playtime.Track(S(body, "gameId"), S(body, "title"), RunExe(fullPath, ""), fullPath, Path.GetDirectoryName(fullPath));
			return JsonResp(200, Obj("ok", true));
		}

		public static string RetroDirPublic(string exe, string setting, string fallback)
		{
			return RetroDir(exe, setting, fallback);
		}

		private void TrackCoreLaunch(Dictionary<string, object> body, string attempt, string exe)
		{
			Process process = null;
			lock (coreLaunchLock)
			{
				CoreLaunch value;
				if (coreLaunches.TryGetValue(attempt, out value))
				{
					process = value.Process;
				}
			}
			Playtime.Track(S(body, "gameId"), S(body, "title"), process, exe, "");
		}

		private void BeforeLaunch(Dictionary<string, object> body, Profile p, string gamePath)
		{
			string text = S(body, "gameId");
			if (Util.ValidId(text))
			{
				SaveBackups.Remember(text, p.exe, gamePath);
			}
			if (!HubSettings.Flag("autoBackup") || !Util.ValidId(text))
			{
				return;
			}
			try
			{
				List<string> roots;
				List<string> list = SaveBackups.Files(text, p.exe, gamePath, out roots);
				if (list.Count > 0)
				{
					SaveBackups.Backup(text, list, "auto");
				}
			}
			catch (Exception ex)
			{
				Store.Warn("Backup automático falhou: " + ex.Message);
			}
		}

		private static bool LibraryMentionsPath(string app)
		{
			string value = app.Replace("\\", "\\\\").ToLowerInvariant();
			string value2 = app.Replace("\\", "/").ToLowerInvariant();
			string[] array = new string[2] { "arcade_custom_games", "arcade_game_launch_options" };
			foreach (string key in array)
			{
				try
				{
					string path = StorePath(key);
					if (File.Exists(path))
					{
						string text = File.ReadAllText(path, Encoding.UTF8).ToLowerInvariant();
						if (text.Contains(value) || text.Contains(value2))
						{
							return true;
						}
					}
				}
				catch
				{
				}
			}
			return false;
		}

		private string GamePathFor(Dictionary<string, object> body, out Profile profile)
		{
			profile = null;
			string key = S(body, "system");
			string text = S(body, "path");
			if (text.Length == 0)
			{
				return "";
			}
			Profile value;
			if (profiles.TryGetValue(key, out value))
			{
				profile = value;
			}
			if (Path.IsPathRooted(text))
			{
				return Path.GetFullPath(text);
			}
			if (value == null || string.IsNullOrEmpty(value.root))
			{
				return "";
			}
			if (text.Replace('\\', '/').Split('/').Contains(".."))
			{
				throw new ApiException("Caminho inválido.", 400);
			}
			return Path.GetFullPath(Path.Combine(value.root, text.Replace('/', '\\')));
		}

		private static string AssetsStamp()
		{
			if ((DateTime.UtcNow - assetsStampAt).TotalSeconds < 3.0)
			{
				return assetsStamp;
			}
			try
			{
				string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
				long val = File.GetLastWriteTimeUtc(HubPage).Ticks;
				string[] array = new string[2] { "assets\\js", "assets\\css" };
				foreach (string path in array)
				{
					string path2 = Path.Combine(baseDirectory, path);
					if (Directory.Exists(path2))
					{
						string[] files = Directory.GetFiles(path2);
						foreach (string path3 in files)
						{
							val = Math.Max(val, File.GetLastWriteTimeUtc(path3).Ticks);
						}
					}
				}
				assetsStamp = val.ToString();
			}
			catch
			{
			}
			assetsStampAt = DateTime.UtcNow;
			return assetsStamp;
		}

		private void ShowOwner()
		{
			MainForm mainForm = owner as MainForm;
			if (mainForm != null)
			{
				mainForm.ShowFromTray();
				return;
			}
			if (owner.WindowState == FormWindowState.Minimized)
			{
				owner.WindowState = FormWindowState.Normal;
			}
			owner.Activate();
		}

		private static int CloudStatus(CloudException ex)
		{
			switch (ex.Kind)
			{
				case CloudErrorKind.Auth: return 401;
				case CloudErrorKind.Forbidden: return 403;
				case CloudErrorKind.NotFound: return 404;
				case CloudErrorKind.Conflict: return 409;
				case CloudErrorKind.Integrity: return 422;
				case CloudErrorKind.RateLimited: return 429;
				case CloudErrorKind.Offline: return 503;
				case CloudErrorKind.StorageFull: return 507;
				default: return 502;
			}
		}

		// Saves na nuvem por jogo (Mimic Game Saves). Usa a mesma detecção de saves da tela "Saves" do jogo.
		private Dictionary<string, object> MimicSaves(string route, Dictionary<string, object> body)
		{
			string gameId = S(body, "gameId");
			if (!Util.ValidId(gameId)) throw new ApiException("Jogo inválido.", 400);
			Profile profile;
			string gamePath = GamePathFor(body, out profile);
			if (profile != null || gamePath.Length > 0) SaveBackups.RememberContext(gameId, profile == null ? "" : profile.exe, gamePath);
			string retroExe = (profile != null && Regex.IsMatch(Path.GetFileName(profile.exe ?? ""), "^retroarch", RegexOptions.IgnoreCase)) ? profile.exe : "";
			if (gamePath.Length == 0)
			{
				// chamado sem o caminho (ex.: tela de conflitos): usa o que foi lembrado na última vez que o jogo abriu
				Dictionary<string, object> remembered = Util.ReadJsonObject(Path.Combine(Store.Dir, "save-context.json"));
				Dictionary<string, object> rc = Util.Dict(remembered.ContainsKey(gameId) ? remembered[gameId] : null);
				gamePath = Util.S(rc, "game");
				if (retroExe.Length == 0) retroExe = Util.S(rc, "retro");
			}
			List<string> roots;
			List<string> files = SaveBackups.Files(gameId, retroExe, gamePath, out roots);
			string key = SaveSync.CloudKey(gameId, gamePath);
			AccountContext ctx = MimicAccounts.Active;
			string title = S(body, "title");
			switch (route)
			{
				case "/mimic/saves/check":
					return SaveSync.Check(ctx, gameId, key, SaveBackups.CurrentFingerprint(gameId, files), files.Count > 0, title);
				case "/mimic/saves/history":
					return SaveSync.History(ctx, gameId, key);
				case "/mimic/saves/push":
				{
					if (ctx.IsGuest) throw new ApiException("Entre com Google ou Microsoft para enviar saves.", 400);
					if (files.Count == 0) throw new ApiException("Nenhum save encontrado neste PC para enviar.", 400);
					string fp = SaveBackups.CurrentFingerprint(gameId, files);
					Dictionary<string, object> newest = SaveBackups.List(gameId).Select(x => (Dictionary<string, object>)x).FirstOrDefault();
					string zip = newest != null && Util.S(newest, "fp") == fp && fp.Length > 0 ? Util.S(newest, "file") : SaveBackups.Backup(gameId, files, "envio");
					return SaveSync.UploadSnapshot(ctx, gameId, key, SaveBackups.ZipPath(gameId, zip), false, "", "manual", title);
				}
				case "/mimic/saves/restore-cloud":
				{
					if (ctx.IsGuest) throw new ApiException("Nenhuma conta conectada.", 400);
					Dictionary<string, object> r = SaveSync.RestoreFromCloud(ctx, gameId, key, S(body, "version"), files, roots);
					r["ok"] = true;
					r["backups"] = SaveBackups.List(gameId);
					return r;
				}
				case "/mimic/saves/download":
				{
					if (ctx.IsGuest) throw new ApiException("Nenhuma conta conectada.", 400);
					string zip = SaveSync.Download(ctx, gameId, key, S(body, "version"), "nuvem");
					return Obj("ok", true, "file", zip, "backups", SaveBackups.List(gameId));
				}
				case "/mimic/saves/resolve":
					return SaveSync.Resolve(ctx, gameId, key, S(body, "choice"), files, roots, title);
				case "/mimic/saves/preview":
				{
					// o que uma restauração vai substituir (nada é alterado aqui)
					string zipPath = SaveBackups.ZipPath(gameId, S(body, "backup"));
					Dictionary<string, object> man = SaveSet.ReadManifest(zipPath);
					List<object> list = man == null ? new List<object>() : Util.List(man.ContainsKey("files") ? man["files"] : null).Select(x => (object)Obj("file", Util.S(Util.Dict(x), "rel"), "size", Util.S(Util.Dict(x), "size"))).ToList();
					int n = 0;
					string problem = "";
					List<string> skipped = new List<string>();
					try { if (man != null) n = SaveSet.Restore(zipPath, SaveBackups.Context(gameId), roots, out skipped, true); }
					catch (ApiException ex) { problem = ex.Message; }
					return Obj("files", list, "count", n, "skipped", skipped, "problem", problem, "running", Playtime.IsRunning(gameId), "current", files.Select(f => (object)Path.GetFileName(f)).ToList());
				}
				case "/mimic/saves/toggle":
				{
					ctx.Db.Patch("preferences", "game:" + gameId, Obj("cloud", Util.B(body, "enabled") ? "on" : "off"));
					return Obj("ok", true, "enabled", Util.B(body, "enabled"));
				}
			}
			throw new ApiException("Rota não encontrada.", 404);
		}

		private Resp RouteExtra(string route, Dictionary<string, object> body)
		{
			switch (route)
			{
			case "/hub/info":
				return JsonResp(200, Obj("version", HubInfo.Version, "settings", HubSettings.Public()));
			case "/settings/get":
				return JsonResp(200, HubSettings.Public());
			case "/settings/set":
				HubSettings.Apply(body);
				return JsonResp(200, HubSettings.Public());
			case "/playtime/list":
				return JsonResp(200, Playtime.Snapshot());
			case "/playtime/reset":
				if (!Util.ValidId(S(body, "gameId")))
				{
					throw new ApiException("Jogo inválido.", 400);
				}
				Playtime.Reset(S(body, "gameId"));
				return JsonResp(200, Obj("ok", true));
			case "/ui/pending":
				return JsonResp(200, Obj("launch", LaunchRequests.Take(), "notices", Notices.Take(), "assets", AssetsStamp()));
			case "/app/quit":
				owner.BeginInvoke((MethodInvoker)(() =>
				{
					MainForm mainForm = owner as MainForm;
					if (mainForm != null)
					{
						mainForm.ExitApp();
					}
					else
					{
						Application.Exit();
					}
				}));
				return JsonResp(200, Obj("ok", true));
			case "/ui/show":
				owner.BeginInvoke((MethodInvoker)(() =>
				{
					ShowOwner();
				}));
				return JsonResp(200, Obj("ok", true));
			case "/ui/quit":   // "mimic.exe --sair": fecha de vez e tira o ícone da bandeja (matar o processo deixa ícones fantasmas)
				owner.BeginInvoke((MethodInvoker)(() =>
				{
					MainForm main = owner as MainForm;
					if (main != null) main.ExitApp();
					else Application.Exit();
				}));
				return JsonResp(200, Obj("ok", true));
			case "/session/state":
				return JsonResp(200, GameSession.State());
			case "/session/handoff":
				GameSession.HandOff();
				return JsonResp(200, Obj("ok", true));
			case "/session/resume":
				GameSession.Resume(Util.B(body, "curtain"));
				return JsonResp(200, Obj("ok", true));
			case "/session/quit":
				return JsonResp(200, GameSession.Quit(Util.B(body, "force")));
			case "/ui/launch-request":
			{
				string id = S(body, "gameId");
				if (!Util.ValidId(id))
				{
					throw new ApiException("Jogo inválido.", 400);
				}
				LaunchRequests.Enqueue(id);
				owner.BeginInvoke((MethodInvoker)(() =>
				{
					ShowOwner();
				}));
				return JsonResp(200, Obj("ok", true));
			}
			case "/system/autostart":
				if (body.ContainsKey("on"))
				{
					AutoStart.Set(Util.B(body, "on"));
				}
				return JsonResp(200, Obj("on", AutoStart.Enabled));
			case "/pc/scan":
				return JsonResp(200, Obj("games", PcGames.Scan(), "steam", PcGames.SteamPath().Length > 0));
			case "/pc/launch":
			{
				string text14 = S(body, "gameId");
				string folder;
				string text15 = PcGames.Launch(S(body, "store"), S(body, "storeId"), out folder);
				if (Util.ValidId(text14))
				{
					Playtime.Track(text14, S(body, "title"), null, "", folder);
				}
				return JsonResp(200, Obj("ok", true, "via", text15));
			}
			case "/steam/status":
				return JsonResp(200, SteamShortcuts.Status());
			case "/steam/sync":
				return JsonResp(200, SteamShortcuts.Sync());
			case "/steam/remove":
				return JsonResp(200, SteamShortcuts.Remove(S(body, "gameId")));
			case "/steam/add":
			{
				byte[] array = null;
				string text10 = S(body, "image");
				int num = text10.IndexOf(',');
				if (text10.StartsWith("data:image/") && num > 0)
				{
					try
					{
						array = Convert.FromBase64String(text10.Substring(num + 1));
					}
					catch
					{
					}
				}
				if (array != null && CoverService.ImageType(array) == "")
				{
					array = null;
				}
				return JsonResp(200, SteamShortcuts.Add(S(body, "gameId"), S(body, "title"), array));
			}
			case "/radar/status":
				return JsonResp(200, Radar.Status());
			case "/window/zoom":
			{
				double z;
				if (!double.TryParse(Util.S(body, "factor"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out z)) z = 1.0;
				if (Program.Window != null) Program.OnUi(() => Program.Window.SetZoom(z));
				return JsonResp(200, Obj("ok", true));
			}
			case "/emucat/systems":
				return JsonResp(200, Obj("systems", EmuCatalog.SystemsInfo()));
			case "/emucat/list":
			{
				int off, lim;
				int.TryParse(Util.S(body, "offset"), out off);
				int.TryParse(Util.S(body, "limit"), out lim);
				return JsonResp(200, EmuCatalog.List(Util.S(body, "id"), off, lim, Util.S(body, "sort")));
			}
			case "/emucat/game":
				return JsonResp(200, EmuCatalog.Game(Util.S(body, "sys"), Util.S(body, "id")));
			case "/emucat/downloads":
				return JsonResp(200, DownloadSources.Lookup(Util.S(body, "source"), Util.S(body, "sys"), Util.S(body, "title"), body.ContainsKey("refresh") && Object.Equals(body["refresh"], true)));
			case "/emucat/downloads/source/save":
				return JsonResp(200, Obj("titles", DownloadCatalogSnapshot.Save(Util.S(body, "source"))));
			case "/emucat/downloads/source/choose":
			{
				var path = PickOnUi("catalog", new List<string>(), "Escolha o arquivo do catálogo", "");
				if (path.Length == 0) return JsonResp(200, Obj("cancelled", true));
				var selection = Tuple.Create(Guid.NewGuid().ToString("N"), path);
				Interlocked.Exchange(ref catalogSelection, selection);
				return JsonResp(200, Obj("selection", selection.Item1, "name", Path.GetFileName(path)));
			}
			case "/emucat/downloads/source/import":
			{
				var selection = catalogSelection;
				if (selection == null || selection.Item1 != Util.S(body, "selection") ||
					Interlocked.CompareExchange(ref catalogSelection, null, selection) != selection)
					throw new ApiException("Escolha o arquivo do catálogo novamente.", 400);
				return JsonResp(200, Obj("titles", DownloadCatalogSnapshot.ImportFile(selection.Item2), "source", DownloadCatalogSnapshot.FileSource));
			}
			case "/emucat/downloads/source/remove":
				DownloadCatalogSnapshot.Remove();
				return JsonResp(200, Obj("ok", true));
			case "/emucat/downloads/start":
				return JsonResp(200, DownloadSources.Start(Util.S(body, "url"), Util.S(body, "system"), Util.S(body, "edition"), Util.S(body, "title"), Util.S(body, "portId"), Util.S(body, "folder")));
			case "/emucat/downloads/dismiss":
				DownloadSources.Dismiss(Util.S(body, "url"), Util.S(body, "portId"));
				return JsonResp(200, Obj("ok", true));
			case "/emucat/downloads/cancel":
				DownloadSources.Cancel(Util.S(body, "url"), Util.S(body, "portId"));
				return JsonResp(200, Obj("ok", true));
			case "/emucat/downloads/installed":
			case "/emucat/downloads/reveal-installed":
				return JsonResp(200, DownloadSources.Installed(Util.S(body, "system"), Util.S(body, "title"), route == "/emucat/downloads/reveal-installed"));
			case "/emucat/downloads/status":
				return JsonResp(200, DownloadSources.Status(Util.S(body, "url"), Util.S(body, "portId")));
			case "/emucat/downloads/reveal":
				DownloadSources.Reveal(Util.S(body, "url"), Util.S(body, "portId"));
				return JsonResp(200, Obj("ok", true));
			case "/emucat/downloads/port-folder":
				DownloadSources.OpenPortDownloadFolder(Util.S(body, "portId"));
				return JsonResp(200, Obj("ok", true));
			case "/emucat/downloads/open":
				DownloadSources.Open(Util.S(body, "url"), null);   // abre no navegador padrão do computador
				return JsonResp(200, Obj("ok", true));
			case "/emucat/downloads/archive-login":
				BrowserPopup.StartArchiveLogin();
				return JsonResp(200, BrowserPopup.ArchiveLoginStatus());
			case "/emucat/downloads/archive-login/status":
				return JsonResp(200, BrowserPopup.ArchiveLoginStatus());
			case "/emucat/search":
				return JsonResp(200, Obj("hits", EmuCatalog.Search(Util.S(body, "q"), 40)));
			case "/radar/list":
			{
				int result2;
				if (!int.TryParse(S(body, "limit"), out result2))
				{
					result2 = 60;
				}
				return JsonResp(200, Radar.List(S(body, "view"), result2));
			}
			case "/radar/refresh":
				Radar.RefreshNow(!body.ContainsKey("force") || Util.B(body, "force"));
				return JsonResp(200, Obj("ok", true));
			case "/ports/watch":
				if (body.ContainsKey("id"))
				{
					return JsonResp(200, PortWatch.Toggle(S(body, "id"), Util.B(body, "on")));
				}
				try
				{
					PortWatch.Check();
				}
				catch
				{
				}
				return JsonResp(200, Obj("watch", PortWatch.Ids()));
			case "/ra/toast-test":
				AchievementToasts.Show("Conquista de teste", "É assim que o aviso aparece durante o jogo.", "10", "", "mimic");
				return JsonResp(200, Obj("ok", true));
			case "/shortcut/create":
			{
				string text11 = S(body, "gameId");
				string text12 = S(body, "title");
				if (!Util.ValidId(text11) || text11.Contains("|") || text11.Contains(":"))
				{
					throw new ApiException("Este jogo não aceita atalho.", 400);
				}
				string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
				string text13 = Path.Combine(folderPath, Util.SafeFileName(text12, 80) + ".lnk");
				Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
				object target = Activator.CreateInstance(typeFromProgID);
				object obj3 = typeFromProgID.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, target, new object[1] { text13 });
				Type type = obj3.GetType();
				type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, obj3, new object[1] { Application.ExecutablePath });
				type.InvokeMember("Arguments", BindingFlags.SetProperty, null, obj3, new object[1] { "--launch " + text11 });
				type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, obj3, new object[1] { AppDomain.CurrentDomain.BaseDirectory });
				type.InvokeMember("IconLocation", BindingFlags.SetProperty, null, obj3, new object[1] { Application.ExecutablePath + ",0" });
				type.InvokeMember("Description", BindingFlags.SetProperty, null, obj3, new object[1] { "Abrir " + text12 + " pelo mimic" });
				type.InvokeMember("Save", BindingFlags.InvokeMethod, null, obj3, null);
				return JsonResp(200, Obj("ok", true, "path", text13));
			}
			case "/covers/candidates":
				return JsonResp(200, Obj("items", CoverService.Candidates(S(body, "system"), S(body, "title")), "sgdb", HubSettings.Get("sgdbKey").Length > 0));
			case "/covers/apply":
				CoverService.Apply(S(body, "system"), S(body, "name"), S(body, "url"));
				return JsonResp(200, Obj("ok", true));
			case "/saves/info":
			case "/saves/backup":
			case "/saves/restore":
			{
				string text8 = S(body, "gameId");
				if (!Util.ValidId(text8))
				{
					throw new ApiException("Jogo inválido.", 400);
				}
				Profile profile2;
				string gamePath2 = GamePathFor(body, out profile2);
				string text9 = ((profile2 != null && Regex.IsMatch(Path.GetFileName(profile2.exe ?? ""), "^retroarch", RegexOptions.IgnoreCase)) ? profile2.exe : "");
				List<string> roots2;
				List<string> list2 = SaveBackups.Files(text8, text9, gamePath2, out roots2);
				if (route == "/saves/backup")
				{
					if (list2.Count == 0)
					{
						throw new ApiException("Nenhum save encontrado. Para jogos de PC, escolha a pasta de saves.", 400);
					}
					return JsonResp(200, Obj("ok", true, "file", SaveBackups.Backup(text8, list2, "manual"), "backups", SaveBackups.List(text8)));
				}
				if (route == "/saves/restore")
				{
					Dictionary<string, object> dictionary3 = SaveBackups.SafeRestore(text8, S(body, "backup"), list2, roots2);
					return JsonResp(200, Obj("ok", true, "restored", dictionary3["restored"], "undo", dictionary3["undo"], "backups", SaveBackups.List(text8)));
				}
				return JsonResp(200, Obj("files", ((IEnumerable<string>)list2).Select((Func<string, object>)((string f) =>
				{
					FileInfo fileInfo = new FileInfo(f);
					return Obj("name", fileInfo.Name, "size", fileInfo.Exists ? fileInfo.Length : 0, "modified", fileInfo.Exists ? fileInfo.LastWriteTime.ToString("s") : "");
				})).ToList(), "backups", SaveBackups.List(text8), "folder", SaveBackups.CustomFolder(text8), "autoBackup", HubSettings.Flag("autoBackup"), "retroarch", text9.Length > 0, "fp", SaveBackups.CurrentFingerprint(text8, list2), "undo", SaveBackups.UndoOf(text8), "cloud", MimicAccounts.Active.IsGuest ? "" : MimicAccounts.Active.Provider));
			}
			case "/saves/set-folder":
			{
				string text2 = S(body, "gameId");
				string text3 = S(body, "folder");
				if (!Util.ValidId(text2))
				{
					throw new ApiException("Jogo inválido.", 400);
				}
				if (text3.Length > 0 && !Directory.Exists(text3))
				{
					throw new ApiException("Pasta não encontrada.", 400);
				}
				SaveBackups.SetCustomFolder(text2, (text3.Length > 0) ? Path.GetFullPath(text3) : "");
				return JsonResp(200, Obj("ok", true));
			}
			case "/saves/open":
			{
				string text = S(body, "gameId");
				if (!Util.ValidId(text))
				{
					throw new ApiException("Jogo inválido.", 400);
				}
				ProcessStartInfo processStartInfo2 = new ProcessStartInfo("explorer.exe", "\"" + SaveBackups.FolderOf(text) + "\"");
				processStartInfo2.UseShellExecute = true;
				Process.Start(processStartInfo2);
				return JsonResp(200, Obj("ok", true));
			}
			case "/open-url":
			{
				string uriString = S(body, "url");
				Uri result;
				if (!Uri.TryCreate(uriString, UriKind.Absolute, out result) || result.Scheme != Uri.UriSchemeHttps || !new string[14]
				{
					"retroachievements.org", "github.com", "gamebanana.com", "dolphin-emu.org", "microsoft.com", "www.microsoft.com", "login.microsoft.com", "account.live.com", "www.google.com", "google.com",
					"myaccount.google.com", "www.youtube.com", "youtube.com", "translate.google.com"
				}.Contains(result.Host))
				{
					throw new ApiException("Endereço não permitido.", 400);
				}
				ProcessStartInfo processStartInfo = new ProcessStartInfo(result.AbsoluteUri);
				processStartInfo.UseShellExecute = true;
				Process.Start(processStartInfo);
				return JsonResp(200, Obj("ok", true));
			}
			case "/ra/test":
				return JsonResp(200, RetroAch.Test());
			case "/ra/progress":
				return JsonResp(200, RetroAch.Progress(S(body, "system"), S(body, "title")));
			case "/update/check":
				return JsonResp(200, Updater.Check());
			case "/update/install":
				Updater.Install(owner);
				return JsonResp(200, Obj("ok", true));
			case "/diag/export":
				return JsonResp(200, Obj("ok", true, "path", Diagnostics.Export(profiles.Count)));
			default:
				if (route.StartsWith("/mimic/saves/"))
				{
					return JsonResp(200, MimicSaves(route, body));
				}
				if (route.StartsWith("/mimic/"))
				{
					object mr = MimicCloud.Route(route, body);
					if (mr != null) return JsonResp(200, mr);
					throw new ApiException("Rota não encontrada.", 404);
				}
				return RoutePorts(route, body);
			}
		}

		private Resp DoCoverPort(Req q)
		{
			string value;
			q.Query.TryGetValue("id", out value);
			string value2;
			q.Query.TryGetValue("kind", out value2);
			PortDef portDef = PortManager.Get(value ?? "");
			bool flag = CoverService.SgdbConfigured();
			string text = Path.Combine(Store.Dir, "covers", "_ports");
			Directory.CreateDirectory(text);
			if (value2 == "hero" || value2 == "logo")
			{
				string text2 = Path.Combine(text, Util.SafeFileName(portDef.id, 60) + "." + value2);
				string path = text2 + ".miss";
				if (File.Exists(text2))
				{
					return ImageResp(CoverService.ReadCompact(text2, (value2 == "hero") ? 1600 : 900, 460800));
				}
				string text3 = ((value2 == "hero") ? portDef.hero : portDef.logo);
				if ((!flag && text3.Length == 0) || (File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays < 3.0))
				{
					return JsonResp(404, Obj("error", "Sem imagem."));
				}
				coverGate.Wait();
				Util.NetFailed = false;
				try
				{
					byte[] array = (CoverService.AllowedUrl(text3) ? CoverService.Fetch(text3, null) : null);
					if (array == null && flag)
					{
						array = CoverService.SteamGridDbArt(portDef.name, value2);
					}
					if (array == null && !string.IsNullOrEmpty(portDef.game))
					{
						array = CoverService.SteamGridDbArt(portDef.game, value2);
					}
					if (array != null)
					{
						File.WriteAllBytes(text2, array);
						return ImageResp(CoverService.Compact(text2, array, (value2 == "hero") ? 1600 : 900));
					}
					if (!Util.NetFailed)
					{
						File.WriteAllText(path, "");
					}
				}
				finally
				{
					coverGate.Release();
				}
				return JsonResp(404, Obj("error", "Sem imagem."));
			}
			byte[] array2 = PortCoverThumb(portDef);
			if (array2 == null)
			{
				return JsonResp(404, Obj("error", "Sem capa."));
			}
			return ImageResp(array2);
		}

		private static byte[] PortCoverThumb(PortDef d)
		{
			bool flag = CoverService.SgdbConfigured();
			string text = Path.Combine(Store.Dir, "covers", "_ports");
			Directory.CreateDirectory(text);
			string text2 = Path.Combine(text, Util.SafeFileName(d.id, 60) + (flag ? ".grid" : ".box"));
			string path = text2 + ".miss";
			if (File.Exists(text2))
			{
				return CoverService.ReadCompact(text2, 400, 163840);
			}
			if (!File.Exists(path) || !((DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays < 3.0))
			{
				object value;
				lock (portCoverLocks)
				{
					if (!portCoverLocks.TryGetValue(text2, out value))
					{
						value = (portCoverLocks[text2] = new object());
					}
				}
				lock (value)
				{
					if (File.Exists(text2))
					{
						return CoverService.ReadCompact(text2, 400, 163840);
					}
					if (File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays < 3.0)
					{
						return null;
					}
					coverGate.Wait();
					Util.NetFailed = false;
					try
					{
						byte[] array = null;
						string source = "";
						if (CoverService.AllowedUrl(d.cover))
						{
							array = CoverService.Fetch(d.cover, null);
							source = "catalogo";
						}
						if (array == null && flag)
						{
							array = CoverService.SteamGridDbByName(d.name);
							source = "steamgriddb:" + d.name;
							if (array == null && !string.IsNullOrEmpty(d.game))
							{
								array = CoverService.SteamGridDbByName(d.game);
								source = "steamgriddb:" + d.game;
							}
						}
						if (array == null && !string.IsNullOrEmpty(d.game))
						{
							array = CoverService.FuzzyLibretro(d.system, d.game);
							source = "libretro";
						}
						if (array != null)
						{
							File.WriteAllBytes(text2, array);
							CoverService.WriteMeta(text2, source, d.name);
							return CoverService.Compact(text2, array, 400);
						}
						if (!Util.NetFailed)
						{
							File.WriteAllText(path, "");
						}
					}
					finally
					{
						coverGate.Release();
					}
					return null;
				}
			}
			return null;
		}

		private static void PrefetchPortCovers()
		{
			string key = RemoteCatalog.Version + "|" + CoverService.SgdbConfigured();
			if (portPrefetchDone == key || Interlocked.Exchange(ref portPrefetchRunning, 1) == 1)
			{
				return;
			}
			Thread thread = new Thread(() =>
			{
				try
				{
					List<PortDef> list = PortManager.All();
					if (list.Count != 0)
					{
						string dir = Path.Combine(Store.Dir, "covers", "_ports");
						string ext = (CoverService.SgdbConfigured() ? ".grid" : ".box");
						PortManager.CleanOrphanArchives();
						CoverService.CompactFolder(dir);
						string[] array = (Directory.Exists(Path.Combine(Store.Dir, "covers")) ? Directory.GetDirectories(Path.Combine(Store.Dir, "covers")) : new string[0]);
						foreach (string text in array)
						{
							if (!Path.GetFileName(text).StartsWith("_"))
							{
								CoverService.CompactFolder(text);
							}
						}
						List<PortDef> source = (from d in list
							where !File.Exists(Path.Combine(dir, Util.SafeFileName(d.id, 60) + ext))
							orderby (d.remote || d.custom) ? d.downloads : long.MaxValue descending
							select d).Take(300).ToList();
						Parallel.ForEach(source, new ParallelOptions
						{
							MaxDegreeOfParallelism = 3
						}, (PortDef d) =>
						{
							try
							{
								PortCoverThumb(d);
							}
							catch
							{
							}
						});
						portPrefetchDone = key;
					}
				}
				catch (Exception ex)
				{
					Store.Log(ex);
				}
				finally
				{
					Interlocked.Exchange(ref portPrefetchRunning, 0);
				}
			});
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			thread.Start();
		}

		private Resp RoutePorts(string route, Dictionary<string, object> body)
		{
			switch (route)
			{
			case "/ports/catalog":
			{
				object value = PortManager.Catalog(Util.B(body, "light"));
				PrefetchPortCovers();
				return JsonResp(200, value);
			}
			case "/ports/release":
				return JsonResp(200, PortManager.ReleaseInfo(S(body, "id")));
			case "/ports/info":
				return JsonResp(200, PortManager.Info(S(body, "id")));
			case "/ports/install":
				PortManager.StartInstall(S(body, "id"), false);
				return JsonResp(200, Obj("ok", true));
			case "/ports/rollback":
				PortManager.StartInstall(S(body, "id"), true);
				return JsonResp(200, Obj("ok", true));
			case "/ports/install-tag":
				PortManager.StartInstall(S(body, "id"), false, S(body, "tag"));
				return JsonResp(200, Obj("ok", true));
			case "/ports/releases":
				return JsonResp(200, PortManager.Releases(S(body, "id")));
			case "/ports/adopt-scan":
				return JsonResp(200, PortManager.AdoptScan(S(body, "folder")));
			case "/ports/adopt-find":
				return JsonResp(200, PortManager.AdoptFind());
			case "/ports/adopt":
				PortManager.Adopt(S(body, "id"), S(body, "folder"), S(body, "exe"));
				return JsonResp(200, PortManager.Catalog());
			case "/screenshots/list":
				return JsonResp(200, Screenshots.List(S(body, "title")));
			case "/screenshots/open":
			{
				string text4 = Util.Dict(Screenshots.List(S(body, "title")))["folder"].ToString();
				if (!Directory.Exists(text4))
				{
					text4 = Screenshots.Root;
				}
				Directory.CreateDirectory(text4);
				ProcessStartInfo processStartInfo3 = new ProcessStartInfo("explorer.exe", "\"" + text4 + "\"");
				processStartInfo3.UseShellExecute = true;
				Process.Start(processStartInfo3);
				return JsonResp(200, Obj("ok", true));
			}
			case "/ports/look":
				return JsonResp(200, PortManager.SetLook(S(body, "id"), S(body, "look")));
			case "/ports/crash":
				return JsonResp(200, PortManager.Crash(S(body, "id")));
			case "/ports/crash-clear":
				PortManager.ClearCrash(S(body, "id"));
				return JsonResp(200, Obj("ok", true));
			case "/ports/crash-log":
				PortManager.OpenLog(S(body, "id"));
				return JsonResp(200, Obj("ok", true));
			case "/ports/cancel":
				PortManager.Cancel(S(body, "id"));
				return JsonResp(200, Obj("ok", true));
			case "/ports/update-all":
				return JsonResp(200, PortManager.UpdateAll());
			case "/ports/updates":
				return JsonResp(200, PortManager.CheckUpdates());
			case "/ports/auto-status":
				return JsonResp(200, AutoUpdater.Status());
			case "/emus/updates":
				return JsonResp(200, EmuUpdates.Check(Util.B(body, "fresh")));
			case "/emucat/downloads/list":
				return JsonResp(200, DownloadSources.List());
			// Loja: a tela só lê e pede; saldo, preços e compras são decididos em Wallet.cs (livro assinado)
			case "/loja/estado":
				return JsonResp(200, Wallet.State());
			case "/loja/comprar":
				return JsonResp(200, Wallet.Buy(Util.S(body, "id")));
			case "/loja/usar":
				return JsonResp(200, Wallet.Use(Util.S(body, "id")));
			case "/emucat/downloads/destination":
				return JsonResp(200, DownloadSources.Destination(Util.S(body, "system"), Util.S(body, "edition"), Util.S(body, "portId"), Util.S(body, "folder")));
			case "/emus/install-versions":
				return JsonResp(200, EmuInstall.Versions());
			case "/emus/update-cores":
			{
				List<string> only = ((body.ContainsKey("cores") && body["cores"] != null) ? (from x in Util.List(body["cores"])
					select Convert.ToString(x)).ToList() : null);
				EmuUpdates.StartCoreUpdate(only, 0);
				return JsonResp(200, Obj("ok", true));
			}
			case "/emus/update-status":
				return JsonResp(200, new Dictionary<string, object>
				{
					{
						"state",
						EmuUpdates.JobState
					},
					{
						"message",
						EmuUpdates.JobMessage
					},
					{
						"done",
						EmuUpdates.JobDone
					},
					{
						"total",
						EmuUpdates.JobTotal
					}
				});
			case "/ports/uninstall":
				PortManager.Uninstall(S(body, "id"));
				return JsonResp(200, Obj("ok", true));
			case "/ports/setup":
				return JsonResp(200, PortManager.Setup(S(body, "id"), S(body, "path")));
			case "/ports/suggest":
			{
				object value3;
				body.TryGetValue("paths", out value3);
				return JsonResp(200, PortManager.Suggest(S(body, "id"), (from x in Util.List(value3)
					select (x ?? "").ToString()).ToList()));
			}
			case "/ports/settings":
				return JsonResp(200, PortManager.Settings(S(body, "id")));
			case "/ports/settings-set":
			{
				int result2;
				int.TryParse(S(body, "choice"), out result2);
				return JsonResp(200, PortManager.SetSetting(S(body, "id"), S(body, "setting"), result2, S(body, "value"), false));
			}
			case "/ports/settings-bind":
			{
				object value2;
				body.TryGetValue("keys", out value2);
				return JsonResp(200, PortManager.SetBinding(S(body, "id"), S(body, "setting"), S(body, "action"), (from x in Util.List(value2)
					select (x ?? "").ToString()).ToList()));
			}
			case "/ports/settings-reset":
				return JsonResp(200, PortManager.SetSetting(S(body, "id"), "", 0, "", true));
			case "/ports/settings-args":
				return JsonResp(200, PortManager.SetExtraArgs(S(body, "id"), S(body, "args")));
			case "/ports/launch":
				PortManager.Launch(S(body, "id"), S(body, "gameId"), S(body, "title"), Util.B(body, "firstRunOk"));
				return JsonResp(200, Obj("ok", true));
			case "/ports/mark-ready":
				PortManager.MarkReady(S(body, "id"), Util.B(body, "ready"));
				return JsonResp(200, PortManager.Catalog());
			case "/ports/add-repo":
				PortManager.AddCustom(S(body, "repo"), S(body, "name"), S(body, "system"));
				return JsonResp(200, PortManager.Catalog());
			case "/ports/remove-repo":
				PortManager.RemoveCustom(S(body, "id"));
				return JsonResp(200, PortManager.Catalog());
			case "/ports/set-dir":
			{
				string text3 = S(body, "dir");
				if (text3.Length > 0 && !Directory.Exists(text3))
				{
					throw new ApiException("Pasta não encontrada.", 400);
				}
				HubSettings.Set("portsDir", (text3.Length > 0) ? Path.GetFullPath(text3) : "");
				return JsonResp(200, PortManager.Catalog());
			}
			case "/ports/open-folder":
			{
				string text2 = PortManager.FolderOf(S(body, "id"));
				if (text2.Length == 0 || !Directory.Exists(text2))
				{
					text2 = PortManager.PortsDir();
				}
				Directory.CreateDirectory(text2);
				ProcessStartInfo processStartInfo2 = new ProcessStartInfo("explorer.exe", "\"" + text2 + "\"");
				processStartInfo2.UseShellExecute = true;
				Process.Start(processStartInfo2);
				return JsonResp(200, Obj("ok", true));
			}
			default:
				if (route.StartsWith("/window/"))
				{
					MainForm f = owner as MainForm;
					bool full = false;
					if (f == null)
					{
						throw new ApiException("Janela indisponível.", 400);
					}
					f.Invoke((MethodInvoker)(() =>
					{
						if (route == "/window/min")
						{
							f.MinimizeWindow();
						}
						else if (route == "/window/toggle")
						{
							f.ToggleFull();
						}
						else if (route == "/window/close")
						{
							f.Close();
						}
						full = f.Full;
					}));
					return JsonResp(200, Obj("full", full));
				}
				if (route.StartsWith("/memcards/"))
				{
					return JsonResp(200, MemCards.Handle(route, body));
				}
				if (route == "/emus/find")
				{
					return JsonResp(200, EmuFinder.Find(Util.S(body, "system")));
				}
				if (route == "/emus/port-exes")
				{
					return JsonResp(200, EmuFinder.PortExes(Util.S(body, "root")));
				}
				switch (route)
				{
				case "/ports/inputs":
					return JsonResp(200, PortManager.Inputs(Util.S(body, "id")));
				case "/ports/set-input":
					PortManager.SetInput(Util.S(body, "id"), Util.S(body, "input"), Util.S(body, "path"));
					return JsonResp(200, PortManager.Inputs(Util.S(body, "id")));
				case "/ports/prepare-inputs":
					PortManager.PrepareInputs(Util.S(body, "id"));
					return JsonResp(200, Obj("ok", true));
				case "/emus/game-dirs":
					return JsonResp(200, Obj("dirs", EmuFinder.GameDirs()));
				case "/ports/find-copies":
					return JsonResp(200, EmuFinder.FindCopies(PortManager.Get(Util.S(body, "id"))));
				case "/emus/install-list":
					return JsonResp(200, EmuInstall.List());
				case "/emus/install":
					EmuInstall.Start(Util.S(body, "id"));
					return JsonResp(200, Obj("ok", true));
				case "/emus/install-status":
					return JsonResp(200, EmuInstall.Status(Util.S(body, "id")));
				case "/emus/install-cancel":
					EmuInstall.Cancel(Util.S(body, "id"));
					return JsonResp(200, Obj("ok", true));
				case "/emus/install-core":
					return JsonResp(200, EmuInstall.InstallCore(Util.S(body, "exe"), Util.S(body, "system"), Util.S(body, "core")));
				case "/emus/bios":
					return JsonResp(200, EmuInstall.Bios());
				case "/emus/bios-place":
					return JsonResp(200, EmuInstall.PlaceBios(Util.S(body, "system"), Util.S(body, "path")));
				case "/emus/bios-open":
				{
					string text = Util.S(body, "dir");
					if (text.Length == 0 || !Path.IsPathRooted(text))
					{
						throw new ApiException("Pasta inválida.", 400);
					}
					Directory.CreateDirectory(text);
					ProcessStartInfo processStartInfo = new ProcessStartInfo("explorer.exe", "\"" + text + "\"");
					processStartInfo.UseShellExecute = true;
					Process.Start(processStartInfo);
					return JsonResp(200, Obj("ok", true));
				}
				case "/emus/games-folder":   // pasta padrão dos jogos de um console, separada dos emuladores: mimic\jogos\PS2
				{
					string sys = Util.S(body, "system");
					if (!Regex.IsMatch(sys, "^[a-z0-9]{1,20}$")) throw new ApiException("Console inválido.", 400);
					string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "jogos", sys.ToUpperInvariant());
					Directory.CreateDirectory(dir);
					if (Util.B(body, "open"))
					{
						ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "\"" + dir + "\"");
						psi.UseShellExecute = true;
						Process.Start(psi);
					}
					return JsonResp(200, Obj("path", dir));
				}
				case "/system/vcredist":
					CrashDoctor.InstallVcRedist();
					return JsonResp(200, Obj("ok", true));
				case "/ports/doctor":
				{
					Dictionary<string, object> dictionary = PortManager.RecPublic(Util.S(body, "id"));
					if (dictionary == null)
					{
						throw new ApiException("Port não instalado.", 400);
					}
					int result;
					int.TryParse(Util.S(body, "code"), out result);
					return JsonResp(200, CrashDoctor.Diagnose(Util.S(dictionary, "exe"), result));
				}
				case "/convert/info":
					return JsonResp(200, EmuInstall.ConvertInfo());
				case "/convert/start":
					return JsonResp(200, EmuInstall.StartConvert(Util.S(body, "path"), Util.S(body, "outDir")));
				case "/convert/status":
					return JsonResp(200, EmuInstall.ConvertStatus(Util.S(body, "job")));
				default:
					return RouteMods(route, body);
				}
			}
		}

		private Resp RouteMods(string route, Dictionary<string, object> body)
		{
			switch (route)
			{
			case "/mods/info":
				return JsonResp(200, PortMods.Info(S(body, "id")));
			case "/mods/list":
			{
				int result;
				int.TryParse(S(body, "page"), out result);
				return JsonResp(200, PortMods.List(S(body, "id"), S(body, "sort"), S(body, "query"), result));
			}
			case "/mods/detail":
				return JsonResp(200, PortMods.Detail(S(body, "modId")));
			case "/mods/install":
			{
				string text = PortManager.FolderOf(S(body, "id"));
				string text2 = PortManager.ExeOf(S(body, "id"));
				if (text.Length == 0 || text2.Length == 0)
				{
					throw new ApiException("Instale o port antes de colocar mods.", 400);
				}
				return JsonResp(200, PortMods.Install(S(body, "id"), S(body, "modId"), S(body, "fileId"), text, text2));
			}
			case "/mods/remove":
				return JsonResp(200, PortMods.Remove(S(body, "id"), S(body, "modId")));
			default:
				return null;
			}
		}
	}
}
