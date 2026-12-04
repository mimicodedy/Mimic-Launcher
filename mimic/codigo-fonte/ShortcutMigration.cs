using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace ArcadeHub
{
	// Depois da troca de nome (ArcadeHub.exe → mimic.exe, pasta ArcadeHubApp → mimic), os atalhos .lnk antigos
	// (área de trabalho e menu Iniciar) apontariam para um arquivo que não existe mais. Ao abrir, o programa
	// confere esses atalhos em segundo plano e faz os antigos abrirem este programa, mantendo os parâmetros (--launch …).
	internal static class ShortcutMigration
	{
		public static void Run()
		{
			Thread t = new Thread(Work);
			t.IsBackground = true;
			t.Priority = ThreadPriority.BelowNormal;
			t.SetApartmentState(ApartmentState.STA);   // o WScript.Shell é COM
			t.Name = "lnk-migration";
			t.Start();
		}

		private static void Work()
		{
			try
			{
				Thread.Sleep(5000);
				string exe = Application.ExecutablePath, dir = Path.GetDirectoryName(exe);
				Type type = Type.GetTypeFromProgID("WScript.Shell");
				if (type == null) return;
				object shell = Activator.CreateInstance(type);
				int fixedCount = 0;
				foreach (string root in Roots())
				{
					if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
					IEnumerable<string> files;
					try { files = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories); } catch { continue; }
					foreach (string lnk in files)
					{
						try
						{
							object sc = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
							Type st = sc.GetType();
							string target = (st.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string) ?? "";
							if (!target.EndsWith("\\ArcadeHub.exe", StringComparison.OrdinalIgnoreCase) || File.Exists(target)) continue;
							st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exe });
							st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { dir });
							string icon = (st.InvokeMember("IconLocation", BindingFlags.GetProperty, null, sc, null) as string) ?? "";
							if (icon.IndexOf("ArcadeHub.exe", StringComparison.OrdinalIgnoreCase) >= 0 || icon.StartsWith(",")) st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { exe + ",0" });
							st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
							fixedCount++;
						}
						catch
						{
						}
					}
				}
				if (fixedCount > 0) Store.Info("Atalhos antigos atualizados para o mimic.exe: " + fixedCount);
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
		}

		private static IEnumerable<string> Roots()
		{
			yield return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
			yield return Environment.GetFolderPath(Environment.SpecialFolder.Programs);
			yield return Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
		}
	}
}
