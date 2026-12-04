using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ArcadeHub
{
	public static class Updater
	{
		public const string OfficialManifest = "";

		// Onde o mimic procura versões novas de si mesmo: as Releases deste repositório no GitHub.
		// Cada Release traz mimic-<versão>.zip e atualizacao.json (gerados por Empacotar.ps1 -Publicar).
		public const string OfficialRepo = "mimicodedy/Mimic-Releases";

		public static string Repo
		{
			get
			{
				string r = HubSettings.Get("updateRepo").Trim();
				return Regex.IsMatch(r, "^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$") ? r : OfficialRepo;
			}
		}

		// Token pessoal (Configurações): necessário enquanto o repositório for privado.
		private static Dictionary<string, string> GhHeaders(string accept)
		{
			Dictionary<string, string> h = new Dictionary<string, string>();
			h["Accept"] = accept;
			h["X-GitHub-Api-Version"] = "2022-11-28";
			string tok = HubSettings.Get("githubToken");
			if (tok.Length > 0) h["Authorization"] = "Bearer " + tok;
			return h;
		}

		// Lê a Release mais nova do GitHub e monta o mesmo "manifesto" (versão, endereço, SHA-256) que o resto do atualizador usa.
		private static Dictionary<string, object> GitHubManifest()
		{
			string api = "https://api.github.com/repos/" + Repo + "/releases/latest";
			Dictionary<string, object> rel;
			try { rel = Util.Dict(Util.ParseJson(Util.HttpText(api, 20000, GhHeaders("application/vnd.github+json")))); }
			catch (System.Net.WebException ex)
			{
				System.Net.HttpWebResponse r = ex.Response as System.Net.HttpWebResponse;
				if (r != null && r.StatusCode == System.Net.HttpStatusCode.NotFound)
					throw new ApiException(HubSettings.Get("githubToken").Length > 0
						? "Nenhuma versão publicada ainda em github.com/" + Repo + "."
						: "Ainda não há versão pública em github.com/" + Repo + " (se o repositório for privado, coloque um token do GitHub em Configurações).", 404);
				throw new ApiException("Não consegui falar com o GitHub: " + ex.Message, 502);
			}
			List<object> assets = Util.List(rel.ContainsKey("assets") ? rel["assets"] : null);
			Func<string, Dictionary<string, object>> asset = name => assets.Select(a => Util.Dict(a)).FirstOrDefault(a => string.Equals(Util.S(a, "name"), name, StringComparison.OrdinalIgnoreCase));
			bool privateMode = HubSettings.Get("githubToken").Length > 0;
			Func<Dictionary<string, object>, string> link = a => privateMode ? Util.S(a, "url") : Util.S(a, "browser_download_url");
			Dictionary<string, object> man = asset("atualizacao.json");
			string version = Regex.Replace(Util.S(rel, "tag_name"), "^[vV]", "");
			Dictionary<string, object> result = new Dictionary<string, object>();
			if (man != null)
			{
				Dictionary<string, object> m = Util.Dict(Util.ParseJson(Util.HttpText(link(man), 20000, GhHeaders("application/octet-stream"))));
				version = Util.S(m, "version").Length > 0 ? Util.S(m, "version") : version;
				result["sha256"] = Util.S(m, "sha256");
				result["notes"] = Util.S(m, "notes");
			}
			Dictionary<string, object> zip = asset("mimic-" + version + ".zip");
			if (zip == null) throw new ApiException("A Release " + Util.S(rel, "tag_name") + " não traz o arquivo mimic-" + version + ".zip.", 400);
			if (Util.S(result, "sha256").Length == 0)   // sem manifesto: o GitHub informa o SHA-256 de cada arquivo ("digest")
				result["sha256"] = Regex.Replace(Util.S(zip, "digest"), "^sha256:", "");
			if (Util.S(result, "notes").Length == 0) result["notes"] = Util.S(rel, "body");
			result["version"] = version;
			result["url"] = link(zip);
			result["github"] = true;
			return result;
		}

		private static Dictionary<string, object> lastManifest;

		public static string ReadyVersion = "";

		private static readonly object gate = new object();

		private static DateTime lastAuto = DateTime.MinValue;

		public static string ManifestUrl
		{
			get
			{
				string text = HubSettings.Get("updateUrl");
				if (text.Length <= 0)
				{
					return "";
				}
				return text;
			}
		}

		public static bool AutoEnabled
		{
			get
			{
				return HubSettings.Get("autoUpdateHub") != "off";
			}
		}

		private static string Dir
		{
			get
			{
				return Path.Combine(Store.Dir, "update");
			}
		}

		private static int[] Ver(string v)
		{
			return Regex.Matches(v ?? "", "\\d+").Cast<Match>().Select((Match m) =>
			{
				int result;
				int.TryParse(m.Value, out result);
				return result;
			})
				.ToArray();
		}

		private static bool Newer(string a, string b)
		{
			int[] array = Ver(a);
			int[] array2 = Ver(b);
			for (int i = 0; i < Math.Max(array.Length, array2.Length); i++)
			{
				int num = ((i < array.Length) ? array[i] : 0);
				int num2 = ((i < array2.Length) ? array2[i] : 0);
				if (num != num2)
				{
					return num > num2;
				}
			}
			return false;
		}

		public static object Check()
		{
			string manifestUrl = ManifestUrl;
			Dictionary<string, object> d;
			if (manifestUrl.Length == 0)
			{
				d = lastManifest = GitHubManifest();   // padrão: Releases do GitHub do projeto
			}
			else
			{
				if (!manifestUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
				{
					throw new ApiException("O endereço de atualização precisa usar https.", 400);
				}
				d = lastManifest = Util.Dict(Util.ParseJson(Util.HttpText(manifestUrl, 20000, null)));
			}
			string text = Util.S(d, "version");
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("configured", true);
			dictionary2.Add("current", HubInfo.Version);
			dictionary2.Add("latest", text);
			dictionary2.Add("available", Newer(text, HubInfo.Version));
			dictionary2.Add("notes", Util.S(d, "notes"));
			dictionary2.Add("ready", ReadyVersion);
			dictionary2.Add("source", manifestUrl.Length == 0 ? "github.com/" + Repo : manifestUrl);
			return dictionary2;
		}

		// pacotes de atualização podem trazer o programa com o nome novo (mimic.exe) ou o antigo (ArcadeHub.exe)
		private static string StagedExe(string dir)
		{
			foreach (string n in new[] { "mimic.exe", "ArcadeHub.exe" })
			{
				if (File.Exists(Path.Combine(dir, n))) return n;
			}
			return null;
		}

		private static void VerifyInstalledSignature(string installed)
		{
			if (WinTrust.Verify(installed) != 0)
				throw new ApiException("Esta instalação precisa ser atualizada manualmente para uma versão assinada.", 400);
		}

		private static void VerifyUpdatePublisher(string installed, string candidate)
		{
			VerifyInstalledSignature(installed);
			if (WinTrust.Verify(candidate) != 0)
				throw new ApiException("A atualização não tem uma assinatura Authenticode válida.", 400);

			using (var current = X509Certificate.CreateFromSignedFile(installed))
			using (var next = X509Certificate.CreateFromSignedFile(candidate))
			{
				if (current.GetKeyAlgorithm() != next.GetKeyAlgorithm() ||
					current.GetPublicKeyString() != next.GetPublicKeyString())
					throw new ApiException("A chave de assinatura da atualização é diferente da instalação atual.", 400);
			}
		}

		// instala sempre com os nomes novos: ArcadeHub.exe → mimic.exe e ArcadeHub.html → mimic.html
		private static void NormalizeNames(string dir)
		{
			foreach (string[] pair in new[] { new[] { "ArcadeHub.exe", "mimic.exe" }, new[] { "ArcadeHub.html", "mimic.html" } })
			{
				string from = Path.Combine(dir, pair[0]), to = Path.Combine(dir, pair[1]);
				if (File.Exists(from) && !File.Exists(to)) File.Move(from, to);
				else if (File.Exists(from)) File.Delete(from);
			}
		}

		public static void Init()
		{
			try
			{
				string text = (File.Exists(Path.Combine(Dir, "versao.txt")) ? File.ReadAllText(Path.Combine(Dir, "versao.txt")).Trim() : "");
				if (text.Length > 0 && Newer(text, HubInfo.Version) && StagedExe(Path.Combine(Dir, "staged")) != null)
				{
					ReadyVersion = text;
				}
				else if (Directory.Exists(Dir) && !Newer(text, HubInfo.Version))
				{
					Directory.Delete(Dir, true);
				}
			}
			catch
			{
			}
		}

		public static void Prepare()
		{
			lock (gate)
			{
				Dictionary<string, object> dictionary = lastManifest;
				if (dictionary == null)
				{
					throw new ApiException("Verifique as atualizações primeiro.", 400);
				}
				string text = Util.S(dictionary, "version");
				if (!Regex.IsMatch(text, @"^\d{4}\.\d{1,2}\.\d{1,2}(\.\d+)?$") || !Newer(text, HubInfo.Version))
					throw new ApiException("O pacote deve ser de uma versão mais recente do Mimic.", 400);
				if (ReadyVersion == text && Directory.Exists(Path.Combine(Dir, "staged")))
				{
					return;
				}
				string text2 = Util.S(dictionary, "url");
				string text3 = Util.S(dictionary, "sha256").ToLowerInvariant();
				if (!text2.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
				{
					throw new ApiException("O pacote de atualização precisa usar https.", 400);
				}
				if (!Regex.IsMatch(text3, "^[0-9a-f]{64}$"))
				{
					throw new ApiException("O manifesto não traz um SHA-256 válido; a atualização foi recusada.", 400);
				}
				bool flag = Util.B(dictionary, "github") || text2.Split('?')[0].EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
				if (!flag && !text2.Split('?')[0].EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
				{
					throw new ApiException("O pacote precisa ser .zip ou .exe.", 400);
				}
				VerifyInstalledSignature(Application.ExecutablePath);
				ReadyVersion = "";
				if (Directory.Exists(Dir))
				{
					Directory.Delete(Dir, true);
				}
				Directory.CreateDirectory(Dir);
				string text4 = Path.Combine(Dir, flag ? "pacote.zip" : "mimic.exe");
				// do GitHub com token (repositório privado): o arquivo vem pela API, pedindo o conteúdo binário
				File.WriteAllBytes(text4, Util.Http(text2, 600000, 419430400, Util.B(dictionary, "github") ? GhHeaders("application/octet-stream") : null));
				if (Util.Sha256File(text4) != text3)
				{
					File.Delete(text4);
					throw new ApiException("O arquivo baixado não confere com o SHA-256 do manifesto. Nada foi instalado.", 400);
				}
				string text5 = Path.Combine(Dir, "staged");
				Directory.CreateDirectory(text5);
				if (flag)
				{
					using (ZipArchive zipArchive = ZipFile.OpenRead(text4))
					{
						foreach (ZipArchiveEntry entry in zipArchive.Entries)
						{
							string fullPath = Path.GetFullPath(Path.Combine(text5, entry.FullName));
							if (fullPath.StartsWith(text5 + "\\", StringComparison.OrdinalIgnoreCase))
							{
								if (entry.FullName.EndsWith("/"))
								{
									Directory.CreateDirectory(fullPath);
									continue;
								}
								Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
								entry.ExtractToFile(fullPath, true);
							}
						}
					}
					if (StagedExe(text5) == null)
					{
						string text6 = Directory.GetDirectories(text5).FirstOrDefault((string d) => StagedExe(d) != null);
						if (text6 == null)
						{
							Directory.Delete(Dir, true);
							throw new ApiException("O pacote não traz o mimic.exe.", 400);
						}
						string text7 = Path.Combine(Dir, "flat");
						Directory.Move(text6, text7);
						Directory.Delete(text5, true);
						Directory.Move(text7, text5);
					}
				}
				else
				{
					File.Copy(text4, Path.Combine(text5, "mimic.exe"));
				}
				try
				{
					File.Delete(text4);
				}
				catch
				{
				}
				NormalizeNames(text5);
				VerifyUpdatePublisher(Application.ExecutablePath, Path.Combine(text5, "mimic.exe"));
				File.WriteAllText(Path.Combine(Dir, "versao.txt"), text);
				ReadyVersion = text;
				Store.Info("Atualização " + text + " baixada e conferida (SHA-256); será aplicada ao fechar o mimic.");
			}
		}

		public static bool ApplyOnExit(bool restart, bool startHidden = false)
		{
			if (!Monitor.TryEnter(gate)) return false;
			try
			{
				if (ReadyVersion.Length == 0 || !File.Exists(Path.Combine(Dir, "staged", "mimic.exe"))) return false;
				var worker = Path.Combine(Dir, "aplicar.exe");
				File.Copy(Application.ExecutablePath, worker, true);
				var info = new ProcessStartInfo(worker, "--apply-update")
				{
					UseShellExecute = false,
					CreateNoWindow = true,
					WindowStyle = ProcessWindowStyle.Hidden
				};
				info.EnvironmentVariables["MIMIC_UPDATE_TARGET"] = AppDomain.CurrentDomain.BaseDirectory;
				info.EnvironmentVariables["MIMIC_UPDATE_PID"] = Process.GetCurrentProcess().Id.ToString();
				info.EnvironmentVariables["MIMIC_UPDATE_LOG"] = Store.LogPath;
				info.EnvironmentVariables["MIMIC_UPDATE_RESTART"] = restart ? (startHidden ? "tray" : "yes") : "";
				Process.Start(info);
				ReadyVersion = "";
				return true;
			}
			finally { Monitor.Exit(gate); }
		}

		internal static void RunApplyWorker()
		{
			var target = Environment.GetEnvironmentVariable("MIMIC_UPDATE_TARGET");
			int pid;
			if (String.IsNullOrEmpty(target) || !Int32.TryParse(Environment.GetEnvironmentVariable("MIMIC_UPDATE_PID"), out pid)) return;
			var update = AppDomain.CurrentDomain.BaseDirectory;
			Store.LogPath = Environment.GetEnvironmentVariable("MIMIC_UPDATE_LOG") ?? Store.LogPath;
			bool applied = false;
			try
			{
				try
				{
					using (var parent = Process.GetProcessById(pid))
						if (!parent.WaitForExit(30000)) return;
				}
				catch (ArgumentException) { }

				using (var instance = new Mutex(false, "ArcadeHub.SingleInstance"))
				{
					try { if (!instance.WaitOne(0)) return; }
					catch (AbandonedMutexException) { }
					try
					{
						var staged = Path.Combine(update, "staged");
						VerifyUpdatePublisher(Application.ExecutablePath, Path.Combine(staged, "mimic.exe"));
						ReplaceFiles(staged, target, Path.Combine(update, "rollback"));
					}
					finally { instance.ReleaseMutex(); }
				}
				Store.Info("Atualização do Mimic aplicada.");
				applied = true;
			}
			catch (Exception error)
			{
				Store.Warn("Falha ao aplicar atualização: " + error.Message);
				try { File.Delete(Path.Combine(update, "versao.txt")); } catch (IOException ex) { Store.Log(ex); }
			}
			var restart = Environment.GetEnvironmentVariable("MIMIC_UPDATE_RESTART");
			if (!String.IsNullOrEmpty(restart))
			{
				var exe = StagedExe(target);
				if (exe != null)
					Process.Start(new ProcessStartInfo(Path.Combine(target, exe),
						(restart == "tray" ? "--tray " : "") + (applied ? "" : "--skip-startup-update"))
					{ WorkingDirectory = target, UseShellExecute = false });
			}
		}

		private static readonly HashSet<string> ProtectedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"Dados", "portatil.txt", "jogos", "downloads", "emuladores", "config", "saves",
			"backup-antes-da-atualizacao", "uninstall.exe"
		};

		private static void ReplaceFiles(string staged, string target, string backup)
		{
			if (StagedExe(staged) == null) throw new IOException("Pacote sem executável.");
			var changed = new Stack<Tuple<string, string>>();
			var prefix = staged.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			try
			{
				foreach (var source in Directory.GetFiles(staged, "*", SearchOption.AllDirectories))
				{
					var relative = source.Substring(prefix.Length);
					if (ProtectedPaths.Contains(relative.Split(Path.DirectorySeparatorChar)[0])) continue;
					var destination = Path.Combine(target, relative);
					var saved = File.Exists(destination) ? Path.Combine(backup, relative) : null;
					if (saved != null)
					{
						Directory.CreateDirectory(Path.GetDirectoryName(saved));
						File.Copy(destination, saved, true);
					}
					PlaceFile(source, destination);
					changed.Push(Tuple.Create(destination, saved));
				}
			}
			catch
			{
				while (changed.Count > 0)
				{
					var file = changed.Pop();
					try
					{
						if (file.Item2 != null) PlaceFile(file.Item2, file.Item1);
						else File.Delete(file.Item1);
					}
					catch (Exception error) { Store.Log(error); }
				}
				throw;
			}
		}

		private static void PlaceFile(string source, string destination)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(destination));
			var pending = destination + ".update-" + Guid.NewGuid().ToString("N");
			try
			{
				File.Copy(source, pending);
				if (File.Exists(destination)) File.Replace(pending, destination, null);
				else File.Move(pending, destination);
			}
			finally { if (File.Exists(pending)) File.Delete(pending); }
		}

		internal static void StartupCheck(MainForm owner, bool canRestart, bool startHidden)
		{
			ThreadPool.QueueUserWorkItem(_ =>
			{
				try
				{
					AutoTick();
					if (!AutoEnabled || !canRestart || ReadyVersion.Length == 0) return;
					Program.OnUi(() =>
					{
						if (!Playtime.AnyRunning() && !DownloadSources.HasActiveTransfers() &&
							(startHidden || Form.ActiveForm == owner || Form.ActiveForm == null))
							owner.ExitApp(true);
					});
				}
				catch (Exception error) { Store.Warn("Atualização na abertura: " + error.Message); }
			});
		}

		public static void Install(Form owner)
		{
			Prepare();
			MainForm m = owner as MainForm;
			owner.BeginInvoke((MethodInvoker)(() =>
			{
				if (m != null)
				{
					m.ExitApp(true);
				}
				else
				{
					ApplyOnExit(true);
					Application.Exit();
				}
			}));
		}

		public static void AutoTick()
		{
			if (AutoEnabled && !((DateTime.UtcNow - lastAuto).TotalHours < 6.0))   // sem endereço próprio: procura nas Releases do GitHub
			{
				lastAuto = DateTime.UtcNow;
				Dictionary<string, object> d;
				try { d = Util.Dict(Check()); }
				catch (ApiException ex) { Store.Info("Atualização automática: " + ex.Message); return; }   // ainda sem Release, ou repositório privado sem token
				if (Util.B(d, "available") && !(ReadyVersion == Util.S(d, "latest")))
				{
					Prepare();
					Notices.Add("Atualização do mimic pronta", "A versão " + ReadyVersion + " foi baixada e conferida. Ela entra quando você fechar o mimic (ou em Configurações › Conquistas e atualizações › Instalar agora).", "update");
				}
			}
		}
	}
}
