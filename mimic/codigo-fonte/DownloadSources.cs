using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;

namespace ArcadeHub
{
	public static class DownloadSources
	{
		private static readonly object Sync = new object();
		private static readonly Dictionary<string, DateTime> Issued = new Dictionary<string, DateTime>(StringComparer.Ordinal);

		private static readonly HashSet<string> Files = new HashSet<string>(StringComparer.Ordinal);
		private static readonly Dictionary<string, Transfer> Transfers = new Dictionary<string, Transfer>(StringComparer.Ordinal);

		private sealed class Transfer
		{
			public string State = "starting";
			public long Bytes;
			public long Total;
			public string Filename;
			public string Folder;
			public string Error;
			public string GameKey;
			public string Address;   // para a lista da aba Downloads (mostrar na pasta usa o mesmo endereço + port)
			public string PortId;
			public string Title;
			public string SystemId;   // console (capa e etiqueta na aba Downloads)
			public DateTime Started;
			public DateTime Finished;
			public volatile bool Cancel;   // "Cancelar" na aba Downloads: o laço do download para no próximo pedaço
		}

		// Pasta escolhida pelo jogador em "Local de instalação" (vazio = a pasta padrão do console).
		private static string ChosenFolder(string folder)
		{
			if (String.IsNullOrWhiteSpace(folder)) return null;
			if (!Path.IsPathRooted(folder) || folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
				throw new ApiException("Local de instalação inválido.", 400);
			string full = Path.GetFullPath(folder);
			string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
			if ((full.TrimEnd('\\') + "\\").StartsWith(windows, StringComparison.OrdinalIgnoreCase))
				throw new ApiException("Escolha uma pasta fora da pasta do Windows.", 400);
			return full;
		}

		// Janela "Baixar" (antes de começar): para onde vai o arquivo e quanto espaço livre tem o disco.
		public static object Destination(string system, string edition, string portId, string chosen = "")
		{
			string folder = ChosenFolder(chosen) ?? (!String.IsNullOrEmpty(portId) ? PortDownloadFolder(portId)
				: RomDestination(Store.LoadProfiles(), system, edition, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
			long free = -1; string drive = "";
			try { var d = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))); free = d.AvailableFreeSpace; drive = d.Name.TrimEnd('\\') + (String.IsNullOrEmpty(d.VolumeLabel) ? "" : " (" + d.VolumeLabel + ")"); }
			catch (Exception error) { Store.Log(error); }
			return new { folder, display = ShortPath(folder), free, drive };
		}

		// Aba Downloads: todos os downloads de jogos desta sessão, do mais novo para o mais antigo.
		internal static bool HasActiveTransfers()
		{
			lock (Sync) return Transfers.Values.Any(job => job.State == "starting" || job.State == "downloading");
		}

		public static object List()
		{
			lock (Sync)
			{
				return Transfers.Values.OrderByDescending(job => job.Started).Select(job => (object)new
				{
					url = job.Address, portId = job.PortId ?? "", title = job.Title ?? "", system = job.SystemId ?? "", state = job.State, bytes = job.Bytes, total = job.Total,
					filename = job.Filename, folder = job.Folder, error = job.Error,
					started = job.Started.ToString("o"), finished = job.Finished == DateTime.MinValue ? "" : job.Finished.ToString("o")
				}).ToList();
			}
		}

		// "Remover da lista" / "Limpar concluídos": tira da aba Downloads (o arquivo baixado fica onde está).
		public static void Dismiss(string address, string portId = "")
		{
			lock (Sync)
			{
				string key = TransferKey(address, portId);
				Transfer job;
				if (Transfers.TryGetValue(key, out job) && job.State != "starting" && job.State != "downloading") Transfers.Remove(key);
			}
		}

		private static string FolderKey(string name)
		{
			return Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]", "");
		}

		private static bool IsRomRoot(string folder)
		{
			string name = FolderKey(Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
			return name == "roms" || name == "rom" || name == "games" || name == "jogos" || name == "romlibrary";
		}

		private static string RomDestination(Dictionary<string, Profile> profiles, string system, string edition, string home)
		{
			var catalogSystem = EmuCatalog.Get(system);
			if (catalogSystem == null) throw new ApiException("Console inválido para o download.", 400);
			string profileKey = String.IsNullOrEmpty(catalogSystem.hub) ? catalogSystem.id : catalogSystem.hub;
			string target = profileKey;
			if (system == "arcade")
			{
				var variant = Regex.Match(edition ?? "", @"^Capcom Play System ([123])$", RegexOptions.IgnoreCase);
				if (variant.Success) target = "cps" + variant.Groups[1].Value;
				else if (edition != null && edition.StartsWith("M.A.M.E.", StringComparison.OrdinalIgnoreCase))
					target = "mame";
				else if (String.Equals(edition, "Neo Geo", StringComparison.OrdinalIgnoreCase)) target = "neogeo";
			}
			Profile profile;
			if (!profiles.TryGetValue(target, out profile) || String.IsNullOrWhiteSpace(profile.root))
				profiles.TryGetValue(profileKey, out profile);
			// pasta de jogos não configurada, ou apontando para dentro de um emulador: usa mimic\jogos\<CONSOLE>
			if (profile == null || String.IsNullOrWhiteSpace(profile.root) || !Path.IsPathRooted(profile.root) || InsideEmulators(profile.root))
				return GamesDir(target);   // sem pasta de jogos configurada: dentro do mimic (mimic\jogos\SNES), nunca em Downloads do Windows

			string root = Path.GetFullPath(profile.root);
			string leaf = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			bool shared = IsRomRoot(root) || profiles.Any(pair => pair.Key != profileKey && pair.Key != target &&
				pair.Value != null && String.Equals(pair.Value.root == null ? null : pair.Value.root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase));
			if (target != profileKey && target != RomRules.Guess(leaf))
			{
				var parent = Directory.GetParent(root);
				if (parent != null && IsRomRoot(parent.FullName) && !shared) { root = parent.FullName; shared = true; }
			}
			if (!shared) return root;
			if (Directory.Exists(root))
			{
				var matches = Directory.EnumerateDirectories(root).Select(path => new { path, name = Path.GetFileName(path) })
					.Where(folder => target.StartsWith("cps", StringComparison.Ordinal)
						? Regex.IsMatch(FolderKey(folder.name), "^" + target + "(?:roms?)?$")
						: RomRules.Guess(folder.name) == target || FolderKey(folder.name) == FolderKey(target))
					.OrderBy(folder => FolderKey(folder.name) == FolderKey(target) ? 0 : 1)
					.ThenBy(folder => folder.name, StringComparer.OrdinalIgnoreCase);
				foreach (var folder in matches)
					if ((File.GetAttributes(folder.path) & FileAttributes.ReparsePoint) == 0) return folder.path;
			}
			return Path.Combine(root, target.ToUpperInvariant());
		}

		// Pastas dentro do mimic (ao lado do mimic.exe): jogos por console e downloads em geral.
		internal static string GamesDir(string system) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "jogos", system.ToUpperInvariant()); }
		internal static string DownloadsDir(string sub) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "downloads", sub); }

		private static bool InsideEmulators(string folder)
		{
			try
			{
				string emus = Path.GetFullPath(EmuInstall.Root()).TrimEnd('\\') + "\\";
				return (Path.GetFullPath(folder).TrimEnd('\\') + "\\").StartsWith(emus, StringComparison.OrdinalIgnoreCase);
			}
			catch { return false; }
		}

		// Caminho curto para a tela: "mimic\jogos\PS2" em vez de C:\Users\...\mimic\jogos\PS2.
		private static string ShortPath(string folder)
		{
			string app = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
			return folder.StartsWith(app + "\\", StringComparison.OrdinalIgnoreCase) ? "mimic" + folder.Substring(app.Length) : folder;
		}

		private static bool IsArchive(Uri uri)
		{
			return uri.Scheme == "https" && uri.Host == "downloads.retrostic.com" && uri.IsDefaultPort &&
				uri.UserInfo.Length == 0 && uri.AbsolutePath.StartsWith("/roms/", StringComparison.Ordinal) &&
				uri.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
		}

		internal static bool IsInternetArchiveHost(Uri uri)
		{
			return uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
				(uri.Host == "archive.org" || uri.Host.EndsWith(".archive.org", StringComparison.OrdinalIgnoreCase));
		}

		private static readonly HashSet<string> ArchiveFileExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
			".zip", ".7z", ".rar", ".iso", ".chd", ".cso", ".pbp", ".pkg", ".vpk",
			".rvz", ".wbfs", ".wia", ".nsp", ".nsz", ".xci", ".xcz",
			".nes", ".sfc", ".smc", ".gb", ".gbc", ".gba", ".nds", ".z64", ".n64", ".v64",
			".a26", ".a52", ".a78", ".j64", ".lnx", ".ws", ".wsc", ".vb", ".pce",
			".md", ".gen", ".smd", ".sms", ".gg", ".32x", ".bin", ".rom", ".gdi", ".cdi",
			".st", ".stx", ".msa", ".ipf", ".dsk", ".adf", ".xdf", ".hdm", ".dim", ".hdf",
			".tap", ".tzx", ".z80", ".sna", ".ssd", ".dsd", ".uef", ".trd", ".scl", ".szx",
			".d64", ".d71", ".d81", ".crt", ".t64"
		};

		private static bool IsInternetArchiveFile(Uri uri)
		{
			return IsInternetArchiveHost(uri) && uri.AbsolutePath.StartsWith("/download/", StringComparison.Ordinal) &&
				uri.AbsolutePath.Split('/').Length >= 4 &&
				ArchiveFileExtensions.Contains(Path.GetExtension(Uri.UnescapeDataString(uri.AbsolutePath)));
		}

		private static object Snapshot(Transfer job)
		{
			return new { state = job.State, bytes = job.Bytes, total = job.Total, filename = job.Filename, folder = job.Folder, error = job.Error };
		}

		private static string GameKey(string system, string title)
		{
			return system + ":" + FolderKey(Regex.Replace(title ?? "", @"\s*(?:\([^)]*\)|\[[^\]]*\])", "").Normalize(NormalizationForm.FormD));
		}

		private static string DownloadIndexPath { get { return Path.Combine(Store.Dir, "downloaded-roms.json"); } }

		private static Dictionary<string, string> ReadDownloadIndex()
		{
			try
			{
				if (File.Exists(DownloadIndexPath))
					return Store.Json().Deserialize<Dictionary<string, string>>(File.ReadAllText(DownloadIndexPath)) ?? new Dictionary<string, string>();
			}
			catch (Exception error) { Store.Log(error); }
			return new Dictionary<string, string>();
		}

		private static void RememberDownload(string key, string path)
		{
			var index = ReadDownloadIndex();
			index[key] = path;
			Directory.CreateDirectory(Store.Dir);
			string temp = DownloadIndexPath + ".tmp";
			File.WriteAllText(temp, Store.Json().Serialize(index));
			if (File.Exists(DownloadIndexPath)) File.Replace(temp, DownloadIndexPath, null);
			else File.Move(temp, DownloadIndexPath);
		}

		public static object Installed(string system, string title, bool reveal)
		{
			var catalogSystem = EmuCatalog.Get(system);
			if (catalogSystem == null || String.IsNullOrWhiteSpace(title)) return new { found = false };
			string key = GameKey(system, title);
			if (key == system + ":") return new { found = false };
			var profiles = Store.LoadProfiles();
			string file;
			lock (Sync) ReadDownloadIndex().TryGetValue(key, out file);
			if (!File.Exists(file))
			{
				string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				var editions = system == "arcade" ? new[] { "", "Capcom Play System 1", "Capcom Play System 2", "Capcom Play System 3", "M.A.M.E.", "Neo Geo" } : new[] { "" };
				var folders = editions.SelectMany(edition => new[] {
					RomDestination(profiles, system, edition, home),
					RomDestination(new Dictionary<string, Profile>(), system, edition, home)
				}).Concat(editions.Select(edition => {   // versões antigas salvavam em Downloads\ROMs\<CONSOLE>
					string legacy = RomDestination(new Dictionary<string, Profile>(), system, edition, home);
					return Path.Combine(home, "Downloads", "ROMs", Path.GetFileName(legacy));
				})).Distinct(StringComparer.OrdinalIgnoreCase);
				foreach (string folder in folders)
				{
					if (!Directory.Exists(folder)) continue;
					file = Directory.EnumerateFiles(folder, "*.zip")
						.Where(path => GameKey(system, Path.GetFileNameWithoutExtension(path)) == key)
						.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
					if (file != null) break;
				}
			}
			if (!File.Exists(file))
			{
				if (reveal) throw new ApiException("O arquivo foi movido ou excluído.", 404);
				return new { found = false };
			}
			if (reveal) RevealFile(file);
			return new { found = true, path = file, filename = Path.GetFileName(file), folder = Path.GetDirectoryName(file) };
		}

		private static string PortDownloadFolder(string id)
		{
			var port = PortManager.Get(id);
			if (port == null) throw new ApiException("Port não encontrado.", 404);
			return DownloadsDir(Path.Combine("ports", Util.SafeFileName(port.id, 60)));   // mimic\downloads\ports\<port>
		}

		internal static void OpenPortDownloadFolder(string id)
		{
			var folder = PortDownloadFolder(id);
			Directory.CreateDirectory(folder);
			Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
		}

		private static string TransferKey(string address, string portId)
		{
			return String.IsNullOrEmpty(portId) ? address : portId + "|" + address;
		}

		public static void Cancel(string address, string portId = "")
		{
			lock (Sync)
			{
				Transfer job;
				if (!Transfers.TryGetValue(TransferKey(address, portId), out job)) throw new ApiException("Download não encontrado.", 404);
				if (job.State == "starting" || job.State == "downloading") job.Cancel = true;
			}
		}

		public static object Start(string address, string system, string edition, string title, string portId = "", string folder = "")
		{
			string chosen = ChosenFolder(folder);
			lock (Sync)
			{
				DateTime expires;
				if (!Files.Contains(address) || !Issued.TryGetValue(address, out expires) || expires <= DateTime.UtcNow)
					throw new ApiException("Atualize as opções de download antes de baixar.", 400);
				var key = TransferKey(address, portId);
				Transfer job;
				if (Transfers.TryGetValue(key, out job) && (job.State == "starting" || job.State == "downloading"))
					return Snapshot(job);
				job = new Transfer { Folder = chosen ?? (!String.IsNullOrEmpty(portId) ? PortDownloadFolder(portId) : RomDestination(Store.LoadProfiles(), system, edition, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))),
					GameKey = !String.IsNullOrEmpty(portId) || String.IsNullOrWhiteSpace(title) ? null : GameKey(system, title),
					Address = address, PortId = portId ?? "", Title = title ?? "", SystemId = system ?? "", Started = DateTime.UtcNow };
				Uri uri = new Uri(address);
				Transfers[key] = job;
				ThreadPool.QueueUserWorkItem(_ => Download(uri, job));
				return Snapshot(job);
			}
		}

		public static object Status(string address, string portId = "")
		{
			lock (Sync)
			{
				Transfer job;
				if (!Transfers.TryGetValue(TransferKey(address, portId), out job)) throw new ApiException("Download não encontrado.", 404);
				return Snapshot(job);
			}
		}

		public static void Reveal(string address, string portId = "")
		{
			string file;
			lock (Sync)
			{
				Transfer job;
				if (!Transfers.TryGetValue(TransferKey(address, portId), out job) || job.State != "done")
					throw new ApiException("O download ainda não foi concluído.", 400);
				file = Path.Combine(job.Folder, job.Filename);
			}
			if (!File.Exists(file)) throw new ApiException("O arquivo foi movido ou excluído.", 404);
			RevealFile(file);
		}

		private static void RevealFile(string file)
		{
			Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + file + "\"") { UseShellExecute = true });
		}

		private static HttpWebResponse Request(Uri uri)
		{
			var request = (HttpWebRequest)WebRequest.Create(uri);
			request.AllowAutoRedirect = false;
			request.Timeout = 35000;
			request.ReadWriteTimeout = 30000;
			request.UserAgent = "ArcadeHub/" + HubInfo.Version;
			if (IsLoopback(uri)) request.Proxy = null;
			return (HttpWebResponse)request.GetResponse();
		}

		private static Uri ResolveFile(Uri uri)
		{
			if (IsArchive(uri) || IsInternetArchiveFile(uri)) return uri;
			if (!IsLoopback(uri) || uri.AbsolutePath != "/retrostic/download")
				throw new IOException("A opção não aponta para um arquivo Retrostic.");
			using (var reply = Request(uri))
			{
				Uri target;
				if (reply.StatusCode != HttpStatusCode.SeeOther ||
					!Uri.TryCreate(reply.Headers["Location"], UriKind.Absolute, out target) || !IsArchive(target))
					throw new IOException("A fonte não retornou um ZIP válido do Retrostic.");
				return target;
			}
		}

		private static HttpWebResponse RequestArchiveFile(Uri uri)
		{
			for (int i = 0; i < 6; i++)
			{
				HttpWebResponse reply;
				try { reply = Request(uri); }
				catch (WebException error)
				{
					using (var failure = error.Response as HttpWebResponse)
						if (failure != null && (failure.StatusCode == HttpStatusCode.Unauthorized || failure.StatusCode == HttpStatusCode.Forbidden))
							throw new IOException("O Internet Archive restringiu o acesso a este arquivo.", error);
					throw;
				}
				var code = (int)reply.StatusCode;
				if (code != 301 && code != 302 && code != 303 && code != 307 && code != 308) return reply;
				using (reply)
				{
					Uri next;
					if (!Uri.TryCreate(uri, reply.Headers["Location"], out next) || !IsInternetArchiveHost(next))
						throw new IOException("O Internet Archive redirecionou o download para um endereço inesperado.");
					uri = next;
				}
			}
			throw new IOException("O Internet Archive retornou redirecionamentos demais.");
		}

		private static void Download(Uri address, Transfer job)
		{
			string temporary = null;
			try
			{
				Uri url = ResolveFile(address);
				bool fromInternetArchive = IsInternetArchiveFile(url);
				var name = Path.GetFileName(Uri.UnescapeDataString(url.AbsolutePath));
				var extension = Path.GetExtension(name);
				bool zipFile = String.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase);
				if (String.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
					!(fromInternetArchive ? ArchiveFileExtensions.Contains(extension) : zipFile))
					throw new IOException("O arquivo não tem um nome ou formato válido.");
				var folder = job.Folder;
				Directory.CreateDirectory(folder);
				temporary = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".part");
				using (var reply = fromInternetArchive ? RequestArchiveFile(url) : Request(url))
				{
					var mime = (reply.ContentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
					bool zipMime = mime == "application/zip" || mime == "application/x-zip-compressed" || mime == "application/octet-stream";
					bool binaryMime = zipMime || mime == "binary/octet-stream" || mime.StartsWith("application/x-", StringComparison.Ordinal) ||
						mime.StartsWith("application/vnd.", StringComparison.Ordinal) || mime == "application/rar";
					if (reply.StatusCode != HttpStatusCode.OK || !(fromInternetArchive ? binaryMime : zipMime))
						throw new IOException("O servidor não enviou um arquivo para download.");
					lock (Sync) { job.State = "downloading"; job.Total = reply.ContentLength; job.Filename = name; }
					using (var input = reply.GetResponseStream())
					using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
					{
						var bytes = new byte[65536];
						int count; long written = 0;
						while ((count = input.Read(bytes, 0, bytes.Length)) > 0)
						{
							if (job.Cancel) throw new OperationCanceledException();
							output.Write(bytes, 0, count);
							written += count;
							lock (Sync) job.Bytes = written;
						}
						if (written < (zipFile ? 22 : 1) || (reply.ContentLength >= 0 && written != reply.ContentLength))
							throw new IOException("O download terminou antes de receber o arquivo completo.");
					}
				}
				if (zipFile)
					using (var zip = ZipFile.OpenRead(temporary)) if (zip.Entries.Count == 0) throw new IOException("O ZIP recebido está vazio.");
				var stem = Path.GetFileNameWithoutExtension(name);
				for (int i = 1; ; i++)
				{
					var final = Path.Combine(folder, i == 1 ? name : stem + " (" + i + ")" + extension);
					try { File.Move(temporary, final); }
					catch (IOException) { if (File.Exists(final)) continue; throw; }
					temporary = null;
					lock (Sync)
					{
						try { if (job.GameKey != null) RememberDownload(job.GameKey, final); }
						catch (Exception error) { Store.Log(error); }
						job.State = "done";
						job.Finished = DateTime.UtcNow;
						job.Filename = Path.GetFileName(final);
					}
					break;
				}
			}
			catch (Exception error)
			{
				if (job.Cancel) { lock (Sync) { job.State = "cancelled"; job.Error = null; job.Finished = DateTime.UtcNow; } }   // o arquivo parcial é apagado logo abaixo
				else
				{
					Store.Log(error);
					lock (Sync) { job.State = "error"; job.Error = error.Message; job.Finished = DateTime.UtcNow; }
				}
			}
			finally
			{
				if (temporary != null) try { File.Delete(temporary); } catch (Exception error) { Store.Log(error); }
			}
		}

		private static bool IsLoopback(Uri uri)
		{
			return uri.Host == "localhost" || uri.Host == "127.0.0.1" || uri.Host == "[::1]";
		}

		private static readonly object CatalogStartup = new object();
		private static DateTime lastCatalogStart;

		private static bool TryStartLocalCatalog(Uri endpoint)
		{
			if (endpoint.AbsoluteUri != "http://127.0.0.1:17654/api/downloads") return false;
			lock (CatalogStartup)
			{
				if ((DateTime.UtcNow - lastCatalogStart).TotalSeconds < 8) return true;
				var html = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "Catálogo-API.html"));
				if (!File.Exists(html)) return false;
				var match = Regex.Match(File.ReadAllText(html), "<script id=\"retrostic-launcher\"[^>]*>([A-Za-z0-9+/=]+)</script>");
				if (!match.Success) return false;
				string dir = Path.Combine(Path.GetTempPath(), "ArcadeHub-Catalogo");
				Directory.CreateDirectory(dir);
				string launcher = Path.Combine(dir, "Catalogo recuperado.cmd");
				File.WriteAllBytes(launcher, Convert.FromBase64String(match.Groups[1].Value));
				var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
					"/d /v:off /c \"\"%ARCADE_CATALOG_LAUNCHER%\"\"")
				{
					UseShellExecute = false,
					CreateNoWindow = true,
					WorkingDirectory = dir
				};
				info.EnvironmentVariables["ARCADE_CATALOG_LAUNCHER"] = launcher;
				info.EnvironmentVariables["CATALOGO_SEM_ABRIR"] = "1";
				using (Process helper = Process.Start(info)) { HubProcess.TieToHub(helper); }   // fecha junto com o mimic
				lastCatalogStart = DateTime.UtcNow;
				return true;
			}
		}

		private static HttpWebResponse RequestCatalog(Uri endpoint, Uri query)
		{
			for (int attempt = 0; ; attempt++)
			{
				var request = (HttpWebRequest)WebRequest.Create(query);
				request.AllowAutoRedirect = false;
				request.Timeout = 6000;
				request.ReadWriteTimeout = 6000;
				request.Accept = "application/json";
				request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
				if (IsLoopback(endpoint)) request.Proxy = null;
				try { return (HttpWebResponse)request.GetResponse(); }
				catch (WebException error)
				{
					if (error.Status != WebExceptionStatus.ConnectFailure || attempt >= 20 ||
						(attempt == 0 && !TryStartLocalCatalog(endpoint))) throw;
					Thread.Sleep(300);
				}
			}
		}

		public static object Lookup(string source, string system, string title, bool refresh)
		{
			Uri endpoint = null;
			bool fileSource = source == DownloadCatalogSnapshot.FileSource;
			if (!fileSource && (!Uri.TryCreate(source, UriKind.Absolute, out endpoint) || endpoint.UserInfo.Length != 0 ||
				endpoint.Fragment.Length != 0 || endpoint.Query.Length != 0 ||
				(endpoint.Scheme != "https" && !(endpoint.Scheme == "http" && IsLoopback(endpoint)))))
				throw new ApiException("Informe uma URL HTTPS da fonte ou um endereço HTTP local.", 400);
			if (EmuCatalog.Get(system) == null || String.IsNullOrWhiteSpace(title) || title.Length > 300)
				throw new ApiException("Jogo ou console inválido.", 400);

			var installed = DownloadCatalogSnapshot.Lookup(fileSource ? source : endpoint.AbsoluteUri, system, title);
			if (fileSource && installed == null)
				throw new ApiException("Importe um arquivo de catálogo nas configurações.", 400);

			string cachePath = null;
			Dictionary<string, object> saved = null;
			if (installed == null)
			{
				using (var sha = SHA256.Create())
				{
					var key = Store.Json().Serialize(new[] { endpoint.AbsoluteUri, system, title });
					cachePath = Path.Combine(Store.Dir, "download-sources",
						BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "") + ".json");
				}
				try
				{
					if (File.Exists(cachePath))
						saved = Store.Json().DeserializeObject(File.ReadAllText(cachePath, Encoding.UTF8)) as Dictionary<string, object>;
					if (saved != null && (!saved.ContainsKey("options") || !(saved["options"] is object[]))) saved = null;
				}
				catch (Exception error) { Store.Log(error); }
			}

			var data = installed ?? saved;
			bool cached = installed != null || (saved != null && !refresh);
			bool refreshFailed = false;
			try
			{
				if (!cached)
				{
				var query = new UriBuilder(endpoint);
				query.Query = "system=" + Uri.EscapeDataString(system) + "&title=" + Uri.EscapeDataString(title);
				using (var response = RequestCatalog(endpoint, query.Uri))
				using (var stream = response.GetResponseStream())
				using (var buffer = new MemoryStream())
				{
					if (response.StatusCode != HttpStatusCode.OK) throw new IOException("Resposta inválida.");
					var bytes = new byte[8192];
					int count;
					while ((count = stream.Read(bytes, 0, bytes.Length)) > 0)
					{
						if (buffer.Length + count > 1048576) throw new IOException("Resposta grande demais.");
						buffer.Write(bytes, 0, count);
					}
					data = Store.Json().DeserializeObject(Encoding.UTF8.GetString(buffer.ToArray())) as Dictionary<string, object>;
				}
				if (data == null || !data.ContainsKey("options") || !(data["options"] is object[]))
					throw new IOException("Formato inválido da fonte de downloads.");
				}
			}
			catch (Exception error)
			{
				Store.Log(error);
				if (saved == null)
					throw new ApiException("Não foi possível consultar a fonte. Este jogo ainda não tem uma lista salva.", 502);
				data = saved;
				cached = true;
				refreshFailed = true;
			}

			var rows = data == null || !data.ContainsKey("options") ? null : data["options"] as object[];
			if (rows == null) throw new ApiException("A resposta não segue o formato da fonte Arcade Hub.", 502);
			var options = new List<object>();
			lock (Sync)
			{
				var now = DateTime.UtcNow;
				var expired = new List<string>();
				foreach (var pair in Issued) if (pair.Value <= now) expired.Add(pair.Key);
				foreach (var key in expired) { Issued.Remove(key); Files.Remove(key); }
				if (Issued.Count >= 5000) { Issued.Clear(); Files.Clear(); }
				foreach (var row in rows)
				{
					if (options.Count >= 250) break;
					var option = row as Dictionary<string, object>;
					Uri url;
					if (option == null || !Uri.TryCreate(Util.S(option, "url"), UriKind.Absolute, out url) ||
						(url.Scheme != "https" && url.Scheme != "http") || url.UserInfo.Length != 0)
						continue;
					if (url.IsLoopback && (endpoint == null || url.GetLeftPart(UriPartial.Authority) != endpoint.GetLeftPart(UriPartial.Authority) ||
						url.AbsolutePath != "/retrostic/download")) continue;
					var file = IsInternetArchiveFile(url) || (Util.S(option, "kind") == "file" &&
						(IsArchive(url) || (IsLoopback(url) && url.AbsolutePath == "/retrostic/download")));
					if (file) Files.Add(url.AbsoluteUri);
					option["kind"] = file ? "file" : "provider";
					option["url"] = url.AbsoluteUri;
					Issued[url.AbsoluteUri] = now.AddMinutes(30);
					options.Add(option);
				}
			}
			bool supported = !data.ContainsKey("supported") || !Object.Equals(data["supported"], false);
			bool truncated = rows.Length > 250 || (data.ContainsKey("truncated") && Object.Equals(data["truncated"], true));
			if (!cached && (options.Count > 0 || saved != null))
			{
				try
				{
					lock (Sync)
					{
						Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
						var pending = cachePath + ".tmp";
						File.WriteAllText(pending, Store.Json().Serialize(new { supported, options, truncated }), Encoding.UTF8);
						if (File.Exists(cachePath)) File.Replace(pending, cachePath, null);
						else File.Move(pending, cachePath);
					}
				}
				catch (Exception error) { Store.Log(error); }
			}
			return new { supported, options, truncated, cached, refreshFailed };
		}

		public static void Open(string address, Action<string> transfer)
		{
			lock (Sync)
			{
				DateTime expires;
				if (!Issued.TryGetValue(address, out expires) || expires <= DateTime.UtcNow)
					throw new ApiException("Atualize as opções da fonte antes de abrir este endereço.", 400);
			}
			if (transfer != null) transfer(address);
			else Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
		}
	}
}

