using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ArcadeHub
{
	public static class Updater
	{
		public const string OfficialManifest = "";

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
			if (manifestUrl.Length == 0)
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("configured", false);
				dictionary.Add("current", HubInfo.Version);
				dictionary.Add("ready", ReadyVersion);
				return dictionary;
			}
			if (!manifestUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
			{
				throw new ApiException("O endereço de atualização precisa usar https.", 400);
			}
			Dictionary<string, object> d = (lastManifest = Util.Dict(Util.ParseJson(Util.HttpText(manifestUrl, 20000, null))));
			string text = Util.S(d, "version");
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("configured", true);
			dictionary2.Add("current", HubInfo.Version);
			dictionary2.Add("latest", text);
			dictionary2.Add("available", Newer(text, HubInfo.Version));
			dictionary2.Add("notes", Util.S(d, "notes"));
			dictionary2.Add("ready", ReadyVersion);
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
				bool flag = text2.Split('?')[0].EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
				if (!flag && !text2.Split('?')[0].EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
				{
					throw new ApiException("O pacote precisa ser .zip ou .exe.", 400);
				}
				if (Directory.Exists(Dir))
				{
					Directory.Delete(Dir, true);
				}
				Directory.CreateDirectory(Dir);
				string text4 = Path.Combine(Dir, flag ? "pacote.zip" : "mimic.exe");
				File.WriteAllBytes(text4, Util.Http(text2, 600000, 419430400, null));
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
				File.WriteAllText(Path.Combine(Dir, "versao.txt"), text);
				ReadyVersion = text;
				Store.Info("Atualização " + text + " baixada e conferida (SHA-256); será aplicada ao fechar o mimic.");
			}
		}

		public static bool ApplyOnExit(bool restart)
		{
			string text = Path.Combine(Dir, "staged");
			if (ReadyVersion.Length == 0 || !File.Exists(Path.Combine(text, "mimic.exe")))
			{
				return false;
			}
			string text2 = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
			string text3 = Path.Combine(text2, "backup-antes-da-atualizacao");
			string text4 = Path.Combine(Dir, "aplicar.cmd");
			int id = Process.GetCurrentProcess().Id;
			File.WriteAllText(text4, "@echo off\r\nchcp 65001 >nul\r\n:wait\r\ntasklist /FI \"PID eq " + id + "\" | find \"" + id + "\" >nul && (timeout /t 1 >nul & goto wait)\r\nmkdir \"" + text3 + "\" 2>nul\r\ncopy /Y \"" + text2 + "\\" + Path.GetFileName(Application.ExecutablePath) + "\" \"" + text3 + "\\\" >nul\r\ncopy /Y \"" + text2 + "\\mimic.html\" \"" + text3 + "\\\" >nul 2>nul\r\nxcopy /E /Y /I \"" + text + "\\*\" \"" + text2 + "\\\" >nul\r\nrmdir /S /Q \"" + text + "\"\r\n" + (restart ? ("start \"\" \"" + text2 + "\\mimic.exe\"\r\n") : ""), new UTF8Encoding(false));
			ProcessStartInfo processStartInfo = new ProcessStartInfo("cmd.exe", "/c \"" + text4 + "\"");
			processStartInfo.CreateNoWindow = true;
			processStartInfo.UseShellExecute = false;
			processStartInfo.WindowStyle = ProcessWindowStyle.Hidden;
			Process.Start(processStartInfo);
			ReadyVersion = "";
			return true;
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
			if (AutoEnabled && ManifestUrl.Length != 0 && !((DateTime.UtcNow - lastAuto).TotalHours < 6.0))
			{
				lastAuto = DateTime.UtcNow;
				Dictionary<string, object> d = Util.Dict(Check());
				if (Util.B(d, "available") && !(ReadyVersion == Util.S(d, "latest")))
				{
					Prepare();
					Notices.Add("Atualização do mimic pronta", "A versão " + ReadyVersion + " foi baixada e conferida. Ela entra quando você fechar o mimic (ou em Configurações › Conquistas e atualizações › Instalar agora).", "update");
				}
			}
		}
	}
}
