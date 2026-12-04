using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Windows.Automation;

namespace ArcadeHub
{
	// Abre uma página numa janelinha do navegador do computador (modo app do Chromium: sem abas nem barra de endereço).
	// É o navegador de verdade do jogador (Brave, Chrome ou Edge), então logins como o do Google funcionam.
	internal static class BrowserPopup
	{
		private delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
		private static int archiveLoginPending;
		private static string archiveLoginError;
		private const string ArchiveAccountPage = "https://archive.org/account/s3.php";

		[DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
		[DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
		[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
		[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
		[DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
		[DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
		[DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
		[DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint message, IntPtr wParam, IntPtr lParam);

		[DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

		// Família Chromium (Brave, Chrome, Edge, Vivaldi, Opera…): janelinha de app, sem abas nem barra de endereço.
		private static readonly string[] Chromium = { "brave.exe", "chrome.exe", "msedge.exe", "vivaldi.exe", "opera.exe", "launcher.exe", "chromium.exe", "browser.exe", "thorium.exe", "arc.exe" };
		// Família Firefox (Firefox, LibreWolf, Waterfox, Floorp, Zen): não tem modo app, então abre uma janela nova e o mimic deixa ela pequena.
		private static readonly string[] Gecko = { "firefox.exe", "librewolf.exe", "waterfox.exe", "floorp.exe", "zen.exe" };

		private const string ChromiumClass = "Chrome_WidgetWin_1";
		private const string GeckoClass = "MozillaWindowClass";

		internal static object ArchiveLoginStatus()
		{
			return new {
				waiting = Volatile.Read(ref archiveLoginPending) != 0,
				confirmed = HubSettings.Get("archiveBrowserConfirmed") == "on",
				error = archiveLoginError
			};
		}

		internal static void StartArchiveLogin()
		{
			if (Interlocked.CompareExchange(ref archiveLoginPending, 1, 0) != 0) return;
			archiveLoginError = null;
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					// 1º: abre a página da conta. Se o jogador já está logado, as chaves aparecem e a janela fecha sozinha.
					IntPtr window = Open(ArchiveAccountPage, 520, 760);
					if (window != IntPtr.Zero && WaitAlreadyLoggedIn(window))
					{
						HubSettings.Set("archiveBrowserConfirmed", "on");
						PostMessage(window, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
						return;
					}
					// 2º: não está logado. Se a página da conta não mandou para o login sozinha, troca pela página de login.
					if (window == IntPtr.Zero || StillOnAccountPage(window))
					{
						if (window != IntPtr.Zero) { PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero); Thread.Sleep(600); }
						var url = "https://archive.org/account/login?referer=" + Uri.EscapeDataString(ArchiveAccountPage);
						window = Open(url, 520, 760);
					}
					if (window == IntPtr.Zero) throw new InvalidOperationException("Conclua o login no navegador. O mimic não conseguiu acompanhar a janela.");
					uint browserProcess;
					GetWindowThreadProcessId(window, out browserProcess);
					var deadline = DateTime.UtcNow.AddMinutes(5);
					while (DateTime.UtcNow < deadline && IsWindow(window))
					{
						uint currentProcess;
						GetWindowThreadProcessId(window, out currentProcess);
						if (browserProcess == 0 || currentProcess != browserProcess) break;
						if (ArchiveAccountIsVisible(window))
						{
							HubSettings.Set("archiveBrowserConfirmed", "on");
							PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);
							return;
						}
						Thread.Sleep(700);
					}
					archiveLoginError = "O mimic não confirmou o login. Você pode tentar novamente.";
				}
				catch (Exception error)
				{
					Store.Log(error);
					archiveLoginError = "O mimic não conseguiu acompanhar a janela de login.";
				}
				finally { Interlocked.Exchange(ref archiveLoginPending, 0); }
			});
		}

		// Já logado: a página da conta mostra as chaves em poucos segundos (espera até 8 s pela página carregar).
		private static bool WaitAlreadyLoggedIn(IntPtr window)
		{
			DateTime until = DateTime.UtcNow.AddSeconds(8);
			while (DateTime.UtcNow < until && IsWindow(window))
			{
				if (ArchiveAccountIsVisible(window)) return true;
				Thread.Sleep(500);
			}
			return false;
		}

		private static bool StillOnAccountPage(IntPtr window)
		{
			if (!IsWindow(window)) return false;
			var title = new StringBuilder(256);
			GetWindowText(window, title, title.Capacity);
			return title.ToString().IndexOf("S3-Like API Keys", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static bool ArchiveAccountIsVisible(IntPtr window)
		{
			var title = new StringBuilder(256);
			GetWindowText(window, title, title.Capacity);
			if (title.ToString().IndexOf("S3-Like API Keys", StringComparison.OrdinalIgnoreCase) < 0) return false;
			try
			{
				// O formulário autenticado inclui ações de cópia. Consulte somente os rótulos dos botões.
				var root = AutomationElement.FromHandle(window);
				var buttons = root.FindAll(TreeScope.Descendants,
					new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
				int copyButtons = 0;
				foreach (AutomationElement button in buttons)
				{
					string name = (button.Current.Name ?? "").Trim();
					if (name.StartsWith("Copy", StringComparison.OrdinalIgnoreCase) && ++copyButtons == 2) return true;
				}
			}
			catch (ElementNotAvailableException) { }
			return false;
		}

		// Abre a janelinha no navegador padrão e devolve a alça dela (IntPtr.Zero se não deu: aí abre do jeito normal).
		public static IntPtr Open(string url, int width, int height)
		{
			bool gecko;
			string exe = FindBrowser(out gecko);
			if (exe == null)
			{
				Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
				return IntPtr.Zero;
			}
			string cls = gecko ? GeckoClass : ChromiumClass;
			HashSet<IntPtr> before = new HashSet<IntPtr>(BrowserWindows(cls));
			Rectangle area = Screen.PrimaryScreen.WorkingArea;
			width = Math.Min(width, area.Width); height = Math.Min(height, area.Height);
			int x = area.Left + (area.Width - width) / 2, y = area.Top + (area.Height - height) / 2;
			string args = gecko
				? "-new-window \"" + url + "\""
				: "--app=\"" + url + "\" --window-size=" + width + "," + height + " --window-position=" + x + "," + y;
			Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false });
			// o navegador já aberto cria a janela (o processo novo só repassa o pedido): espera ela aparecer
			DateTime until = DateTime.UtcNow.AddSeconds(gecko ? 15 : 10);
			while (DateTime.UtcNow < until)
			{
				Thread.Sleep(250);
				foreach (IntPtr h in BrowserWindows(cls))
				{
					if (before.Contains(h)) continue;
					var title = new StringBuilder(256);
					GetWindowText(h, title, title.Capacity);
					if (title.ToString().IndexOf("Archive", StringComparison.OrdinalIgnoreCase) < 0) continue;
					if (gecko) SetWindowPos(h, IntPtr.Zero, x, y, width, height, 0x0004 /* SWP_NOZORDER */);
					try { SetForegroundWindow(h); } catch { }
					return h;
				}
			}
			return IntPtr.Zero;
		}

		private static List<IntPtr> BrowserWindows(string cls)
		{
			List<IntPtr> list = new List<IntPtr>();
			EnumWindows(delegate (IntPtr h, IntPtr l)
			{
				if (!IsWindowVisible(h)) return true;
				StringBuilder c = new StringBuilder(64);
				GetClassName(h, c, 64);
				if (c.ToString() != cls) return true;
				StringBuilder t = new StringBuilder(8);
				if (GetWindowText(h, t, 8) > 0) list.Add(h);
				return true;
			}, IntPtr.Zero);
			return list;
		}

		// Usa o navegador padrão para compartilhar a sessão com os downloads.
		private static string FindBrowser(out bool gecko)
		{
			gecko = false;
			try
			{
				string progId = null;
				using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"))
					if (k != null) progId = k.GetValue("ProgId") as string;
				if (!string.IsNullOrEmpty(progId))
				{
					using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(progId + @"\shell\open\command"))
					{
						string exe = Known(ExeFromCommand(k == null ? null : k.GetValue("") as string), out gecko);
						if (exe != null) return exe;
					}
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
			gecko = false;
			return null;
		}

		private static string Known(string exe, out bool gecko)
		{
			gecko = false;
			if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return null;
			string name = Path.GetFileName(exe).ToLowerInvariant();
			if (Array.IndexOf(Gecko, name) >= 0) { gecko = true; return exe; }
			if (Array.IndexOf(Chromium, name) >= 0) return exe;
			return null;
		}

		private static string ExeFromCommand(string cmd)
		{
			if (string.IsNullOrEmpty(cmd)) return null;
			cmd = cmd.Trim();
			if (cmd.StartsWith("\""))
			{
				int end = cmd.IndexOf('"', 1);
				return end > 1 ? cmd.Substring(1, end - 1) : null;
			}
			int exeAt = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
			return exeAt > 0 ? cmd.Substring(0, exeAt + 4) : null;
		}
	}
}
