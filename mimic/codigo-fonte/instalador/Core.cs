using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ArcadeHubSetup
{
	internal static class Core
	{
		public static void Install(string target, bool desktop, bool startMenu, Action<string> say)
		{
			if (say == null)
			{
				say = (string param0) =>
				{
				};
			}
			say("Fechando o mimic aberto…");
			Program.CloseRunningHub();
			target = Path.GetFullPath(target);
			Directory.CreateDirectory(target);
			say("Copiando os arquivos…");
			long num = 0L;
			using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
			{
				using (ZipArchive zipArchive = new ZipArchive(stream))
				{
					foreach (ZipArchiveEntry entry in zipArchive.Entries)
					{
						string fullPath = Path.GetFullPath(Path.Combine(target, entry.FullName));
						if (!fullPath.StartsWith(target.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
						{
							continue;
						}
						if (entry.FullName.EndsWith("/"))
						{
							Directory.CreateDirectory(fullPath);
							continue;
						}
						Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
						string pending = fullPath + ".novo-" + Guid.NewGuid().ToString("N");
						try
						{
							entry.ExtractToFile(pending);
							if (File.Exists(fullPath)) File.Replace(pending, fullPath, null);
							else File.Move(pending, fullPath);
						}
						finally
						{
							try { File.Delete(pending); }
							catch (IOException) { }
							catch (UnauthorizedAccessException) { }
						}
						num += entry.Length;
					}
				}
			}
			File.Copy(Application.ExecutablePath, Path.Combine(target, "Desinstalar.exe"), true);
			string text2 = Path.Combine(target, "mimic.exe");
			// atualização de uma instalação antiga (antes do nome mimic): tira o programa, a página e os atalhos com o nome velho
			foreach (string old in new[] { "ArcadeHub.exe", "ArcadeHub.html" })
			{
				try { if (File.Exists(Path.Combine(target, old))) File.Delete(Path.Combine(target, old)); } catch { }
			}
			foreach (string oldLnk in new[] { Program.OldDesktopLnk, Program.OldStartLnk })
			{
				try { if (File.Exists(oldLnk)) File.Delete(oldLnk); } catch { }
			}
			if (desktop || startMenu)
			{
				say("Criando atalhos…");
			}
			if (desktop)
			{
				Program.Shortcut(Program.DesktopLnk, text2, target, "mimic");
			}
			if (startMenu)
			{
				Program.Shortcut(Program.StartLnk, text2, target, "mimic");
			}
			using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ArcadeHub"))
			{
				registryKey.SetValue("DisplayName", "mimic");
				registryKey.SetValue("DisplayVersion", Program.PayloadVersion());
				registryKey.SetValue("Publisher", "mimic");
				registryKey.SetValue("InstallLocation", target);
				registryKey.SetValue("DisplayIcon", text2);
				registryKey.SetValue("UninstallString", "\"" + Path.Combine(target, "Desinstalar.exe") + "\" /uninstall");
				registryKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
				registryKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
				registryKey.SetValue("EstimatedSize", (int)(num / 1024), RegistryValueKind.DWord);
			}
		}

		public static string SafeDir(string dir)
		{
			string full = Path.GetFullPath(dir).TrimEnd('\\');
			string[] source = new string[6]
			{
				Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
				Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
				Environment.GetFolderPath(Environment.SpecialFolder.Personal),
				Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
				Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
				Environment.GetFolderPath(Environment.SpecialFolder.Windows)
			};
			if (!(File.Exists(Path.Combine(full, "mimic.exe")) || File.Exists(Path.Combine(full, "ArcadeHub.exe"))) || File.Exists(Path.Combine(full, "ArcadeHub.cs")) || full.Length <= 3 || Path.GetPathRoot(full).TrimEnd('\\') == full || source.Any((string f) => !string.IsNullOrEmpty(f) && f.TrimEnd('\\').Equals(full, StringComparison.OrdinalIgnoreCase)))
			{
				throw new Exception("Esta pasta não parece uma instalação do mimic; não vou apagar nada.");
			}
			return full;
		}

		public static void StartUninstall(string dir, bool data, bool silent)
		{
			dir = SafeDir(dir);
			if (!Path.GetDirectoryName(Application.ExecutablePath).TrimEnd('\\').Equals(dir, StringComparison.OrdinalIgnoreCase))
			{
				Uninstall(dir, data);
				if (!silent) MessageBox.Show("O mimic foi desinstalado.", "mimic");
				return;
			}

			string worker = Path.Combine(Path.GetTempPath(), "mimic-desinstalar-" + Guid.NewGuid().ToString("N") + ".exe");
			File.Copy(Application.ExecutablePath, worker);
			Process.Start(new ProcessStartInfo(worker, "/uninstall /wait=" + Process.GetCurrentProcess().Id +
				" \"/dir=" + dir + "\"" + (data ? " /data" : "") + (silent ? " /silent" : ""))
			{
				UseShellExecute = false,
				WorkingDirectory = Path.GetTempPath()
			}).Dispose();
		}

		private static void RemoveProgramFiles(string dir)
		{
			var directories = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
			using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
			using (ZipArchive archive = new ZipArchive(stream))
			{
				foreach (ZipArchiveEntry entry in archive.Entries)
				{
					string file = Path.GetFullPath(Path.Combine(dir, entry.FullName));
					if (!file.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase) || entry.Name.Length == 0 ||
						file.Equals(Path.Combine(dir, "mimic.exe"), StringComparison.OrdinalIgnoreCase))
						continue;
					bool linked = false;
					for (string parent = Path.GetDirectoryName(file); !parent.Equals(dir, StringComparison.OrdinalIgnoreCase); parent = Path.GetDirectoryName(parent))
					{
						if (Directory.Exists(parent) && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0)
						{
							linked = true;
							break;
						}
						directories.Add(parent);
					}
					if (!linked && File.Exists(file)) File.Delete(file);
				}
			}
			foreach (string folder in directories.OrderByDescending(path => path.Length))
				if (Directory.Exists(folder) && (File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0 &&
					!Directory.EnumerateFileSystemEntries(folder).Any())
					Directory.Delete(folder);
			foreach (string name in new[] { "ArcadeHub.html", "Desinstalar.exe", "ArcadeHub.exe", "mimic.exe" })
				File.Delete(Path.Combine(dir, name));
			if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
		}

		public static void Uninstall(string dir, bool data)
		{
			dir = SafeDir(dir);
			if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
				throw new IOException("Abra o desinstalador na pasta real do mimic.");
			Program.CloseRunningHub();
			if (data && Directory.Exists(Program.DataDir)) Directory.Delete(Program.DataDir, true);
			RemoveProgramFiles(dir);
			string[] array = new string[2]
			{
				Program.DesktopLnk,
				Program.StartLnk
			};
			foreach (string path in array)
			{
				try
				{
					if ((File.Exists(path) && File.ReadAllText(path, Encoding.Default).IndexOf(dir, StringComparison.OrdinalIgnoreCase) >= 0) || (File.Exists(path) && Encoding.Unicode.GetString(File.ReadAllBytes(path)).IndexOf(dir, StringComparison.OrdinalIgnoreCase) >= 0))
					{
						File.Delete(path);
					}
				}
				catch
				{
				}
			}
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", true))
				{
					foreach (string runName in new[] { "mimic", "ArcadeHub" })
					{
						if (registryKey != null && ((registryKey.GetValue(runName) as string) ?? "").IndexOf(dir, StringComparison.OrdinalIgnoreCase) >= 0)
						{
							registryKey.DeleteValue(runName);
						}
					}
				}
			}
			catch
			{
			}
			try
			{
				using (RegistryKey registryKey2 = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ArcadeHub"))
				{
					if (registryKey2 != null && ((registryKey2.GetValue("InstallLocation") as string) ?? "").TrimEnd('\\').Equals(dir, StringComparison.OrdinalIgnoreCase))
					{
						registryKey2.Close();
						Registry.CurrentUser.DeleteSubKeyTree("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ArcadeHub");
					}
				}
			}
			catch
			{
			}
		}
	}
}
