using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ArcadeHubSetup
{
	internal static class Program
	{
		public const string UninstallKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ArcadeHub";

		public static string DefaultDir
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "mimic");
			}
		}

		public static string DataDir
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArcadeHub");
			}
		}

		public static string DesktopLnk
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "mimic.lnk");
			}
		}

		public static string StartLnk
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "mimic.lnk");
			}
		}

		// atalhos com o nome antigo (antes do mimic): apagados ao atualizar
		public static string OldDesktopLnk
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Arcade Hub.lnk");
			}
		}

		public static string OldStartLnk
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Arcade Hub.lnk");
			}
		}

		[STAThread]
		private static void Main(string[] args)
		{
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
			bool fromUninstaller = Path.GetFileName(Application.ExecutablePath).Equals("Desinstalar.exe", StringComparison.OrdinalIgnoreCase);
			bool flag = fromUninstaller || args.Any((string a) => a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase));
			bool flag2 = args.Any((string a) => a.Equals("/silent", StringComparison.OrdinalIgnoreCase));
			string text = (from a in args
				where a.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase)
				select a.Substring(5).Trim('"')).FirstOrDefault();
			string uninstallDir = text ?? (fromUninstaller ? Path.GetDirectoryName(Application.ExecutablePath) : InstalledDir());
			string wait = args.FirstOrDefault(a => a.StartsWith("/wait=", StringComparison.OrdinalIgnoreCase));
			if (flag && wait != null)
			{
				try
				{
					int parentId = int.Parse(wait.Substring(6));
					Process parent = null;
					try { parent = Process.GetProcessById(parentId); } catch (ArgumentException) { }
					using (parent)
						if (parent != null && !parent.WaitForExit(30000))
							throw new IOException("O desinstalador anterior ainda está aberto.");
					Core.Uninstall(uninstallDir, args.Contains("/data", StringComparer.OrdinalIgnoreCase));
					if (!flag2) MessageBox.Show("O mimic foi desinstalado.", "mimic");
				}
				catch (Exception ex)
				{
					if (!flag2) MessageBox.Show(ex.Message, "mimic", MessageBoxButtons.OK, MessageBoxIcon.Error);
					Environment.ExitCode = 1;
				}
				return;
			}
			if (flag2)
			{
				try
				{
					if (flag)
					{
						Core.StartUninstall(uninstallDir, args.Contains("/data", StringComparer.OrdinalIgnoreCase), true);
					}
					else
					{
						Core.Install(text ?? ((InstalledDir().Length > 0) ? InstalledDir() : DefaultDir), !args.Any((string a) => a.Equals("/noshortcuts", StringComparison.OrdinalIgnoreCase)), !args.Any((string a) => a.Equals("/noshortcuts", StringComparison.OrdinalIgnoreCase)), null);
					}
					Environment.Exit(0);
				}
				catch (Exception ex)
				{
					Console.Error.WriteLine(ex.Message);
					Environment.Exit(1);
				}
			}
			if (flag)
			{
				Application.Run(new UninstallForm(uninstallDir));
			}
			else
			{
				Application.Run(new SetupForm());
			}
		}

		public static string InstalledDir()
		{
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ArcadeHub"))
				{
					return (registryKey == null) ? "" : ((registryKey.GetValue("InstallLocation") as string) ?? "");
				}
			}
			catch
			{
				return "";
			}
		}

		public static string PayloadVersion()
		{
			using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
			{
				using (ZipArchive zipArchive = new ZipArchive(stream))
				{
					ZipArchiveEntry entry = zipArchive.GetEntry("versao.txt");
					if (entry == null)
					{
						return "";
					}
					using (StreamReader streamReader = new StreamReader(entry.Open()))
					{
						return streamReader.ReadToEnd().Trim();
					}
				}
			}
		}

		public static void CloseRunningHub()
		{
			if (Process.GetProcessesByName("mimic").Length + Process.GetProcessesByName("ArcadeHub").Length == 0)
			{
				return;
			}
			try
			{
				using (WebClient webClient = new WebClient())
				{
					string input = webClient.DownloadString("http://127.0.0.1:47831/session");
					Match match = Regex.Match(input, "\"token\"\\s*:\\s*\"([^\"]+)\"");
					if (match.Success)
					{
						webClient.Headers["X-Arcade-Token"] = Regex.Unescape(match.Groups[1].Value);
						webClient.Headers[HttpRequestHeader.ContentType] = "application/json";
						webClient.UploadString("http://127.0.0.1:47831/app/quit", "{}");
					}
				}
			}
			catch
			{
			}
			for (int i = 0; i < 40; i++)
			{
				if (Process.GetProcessesByName("mimic").Length + Process.GetProcessesByName("ArcadeHub").Length <= 0)
				{
					break;
				}
				Thread.Sleep(250);
			}
			if (Process.GetProcessesByName("mimic").Length + Process.GetProcessesByName("ArcadeHub").Length <= 0)
			{
				return;
			}
			throw new Exception("Feche o mimic (botão direito no ícone perto do relógio › Sair) e tente de novo.");
		}

		public static bool WebView2Present()
		{
			RegistryKey[] array = new RegistryKey[2]
			{
				Registry.LocalMachine,
				Registry.CurrentUser
			};
			foreach (RegistryKey registryKey in array)
			{
				string[] array2 = new string[2] { "SOFTWARE\\WOW6432Node\\Microsoft\\EdgeUpdate\\Clients\\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}", "SOFTWARE\\Microsoft\\EdgeUpdate\\Clients\\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}" };
				foreach (string name in array2)
				{
					try
					{
						using (RegistryKey registryKey2 = registryKey.OpenSubKey(name))
						{
							string text = ((registryKey2 == null) ? "" : ((registryKey2.GetValue("pv") as string) ?? ""));
							if (text.Length > 0 && text != "0.0.0.0")
							{
								return true;
							}
						}
					}
					catch
					{
					}
				}
			}
			return false;
		}

		public static void Shortcut(string lnk, string target, string workDir, string desc)
		{
			Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
			object target2 = Activator.CreateInstance(typeFromProgID);
			object obj = typeFromProgID.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, target2, new object[1] { lnk });
			Type type = obj.GetType();
			type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, obj, new object[1] { target });
			type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, obj, new object[1] { workDir });
			type.InvokeMember("IconLocation", BindingFlags.SetProperty, null, obj, new object[1] { target + ",0" });
			type.InvokeMember("Description", BindingFlags.SetProperty, null, obj, new object[1] { desc });
			type.InvokeMember("Save", BindingFlags.InvokeMethod, null, obj, null);
		}
	}
}
