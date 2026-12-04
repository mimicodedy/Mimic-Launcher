using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ArcadeHub
{
	internal static class ArchiveLogin
	{
		private const string Url = "https://archive.org/login";

		[DllImport("Shlwapi.dll", CharSet = CharSet.Unicode)]
		private static extern uint AssocQueryString(uint flags, uint str, string association, string extra, StringBuilder result, ref uint length);

		internal static void Open()
		{
			const uint protocol = 0x1000;
			const uint executable = 2;
			uint length = 1024;
			var path = new StringBuilder((int)length);
			if (AssocQueryString(protocol, executable, "https", "open", path, ref length) == 0)
			{
				string browser = path.ToString();
				string name = Path.GetFileName(browser).ToLowerInvariant();
				string arguments = null;
				switch (name)
				{
					case "chrome.exe":
					case "msedge.exe":
					case "brave.exe":
					case "vivaldi.exe":
						arguments = "--new-window --window-size=640,760 " + Url;
						break;
					case "firefox.exe":
						arguments = "-new-window " + Url;
						break;
				}
				if (arguments != null)
				{
					try
					{
						Process.Start(new ProcessStartInfo(browser, arguments) { UseShellExecute = false });
						return;
					}
					catch (System.ComponentModel.Win32Exception error) { Store.Log(error); }
				}
			}
			Process.Start(new ProcessStartInfo(Url) { UseShellExecute = true });
		}
	}
}
