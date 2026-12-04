using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ArcadeHub
{
	public static class AutoStart
	{
		private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

		private const string Name = "mimic";

		private const string OldName = "ArcadeHub";   // nome antigo da entrada (antes do mimic): migrada sozinha ao abrir

		private static string Command
		{
			get
			{
				return "\"" + Application.ExecutablePath + "\" --tray";
			}
		}

		public static bool Enabled
		{
			get
			{
				try
				{
					using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(RunKey))
					{
						return registryKey != null && ((registryKey.GetValue(Name) as string) ?? "").IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
					}
				}
				catch
				{
					return false;
				}
			}
		}

		public static void Set(bool on)
		{
			using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey(RunKey))
			{
				if (on)
				{
					registryKey.SetValue(Name, Command);
				}
				else if (registryKey.GetValue(Name) != null)
				{
					registryKey.DeleteValue(Name, false);
				}
				if (registryKey.GetValue(OldName) != null)
				{
					registryKey.DeleteValue(OldName, false);
				}
			}
		}

		// Quem ligou "Iniciar com o Windows" antes da troca de nome (ArcadeHub.exe → mimic.exe, ou pasta movida)
		// continua com a opção ligada, agora apontando para este programa.
		public static void Migrate()
		{
			try
			{
				using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(RunKey))
				{
					if (registryKey == null) return;
					string old = registryKey.GetValue(OldName) as string;
					string cur = registryKey.GetValue(Name) as string;
					bool stale = cur != null && cur.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) < 0;
					if (old == null && !stale) return;
				}
				Set(true);
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
		}
	}
}
