using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ArcadeHub
{
	// Captura de tela durante o jogo (Mimic Gallery). Sem injeção em processos: copia a área da janela do jogo
	// (ou o monitor, se o jogador escolher esse modo). Jogos com proteção de conteúdo podem sair pretos — o mimic avisa.
	public static class Screenshots
	{
		private struct RECT
		{
			public int Left;
			public int Top;
			public int Right;
			public int Bottom;
		}

		public const int HotkeyId = 42161;

		private const int WM_HOTKEY = 786;

		private const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;

		private static bool registered;

		private static string registeredName = "";

		public static bool HotkeyFailed;

		private static IntPtr handle;

		// Janelas que claramente não são jogo: nunca são capturadas no modo "janela do jogo".
		private static readonly HashSet<string> notGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"mimic", "arcadehub", "explorer", "msedge", "chrome", "firefox", "brave", "opera", "vivaldi", "discord", "teams", "ms-teams",
			"slack", "telegram", "whatsapp", "outlook", "thunderbird", "winword", "excel", "powerpnt", "notepad", "code", "steamwebhelper", "searchhost", "shellexperiencehost"
		};

		public static string Root
		{
			get
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ArcadeHub");
			}
		}

		[DllImport("user32.dll")]
		private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);

		[DllImport("user32.dll")]
		private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

		[DllImport("dwmapi.dll")]
		private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT r, int size);

		// ---------------------------------------------------------------- configurações

		// F12 sozinho é reservado pelo Windows (depurador) e nunca pode ser atalho global; por isso o padrão é Ctrl+F12.
		public static readonly string[] Hotkeys = new string[] { "ctrl+f12", "alt+f12", "f10", "f11", "ctrl+f11", "printscreen" };

		public const string DefaultHotkey = "ctrl+f12";

		private static string failedName = "";

		public static string HotkeyName
		{
			get { string h = HubSettings.Get("shot.hotkey"); return Hotkeys.Contains(h) ? h : DefaultHotkey; }
		}

		public static string Format
		{
			get { return HubSettings.Get("shot.format") == "jpg" ? "jpg" : "png"; }
		}

		public static int Quality
		{
			get { int q; return int.TryParse(HubSettings.Get("shot.quality"), out q) && q >= 50 && q <= 100 ? q : 92; }
		}

		public static string Mode
		{
			get { return HubSettings.Get("shot.mode") == "monitor" ? "monitor" : "window"; }
		}

		public static Dictionary<string, object> Settings()
		{
			return J.O("hotkey", HotkeyName, "hotkeys", Hotkeys, "format", Format, "quality", Quality, "mode", Mode, "hotkeyFailed", HotkeyFailed, "folder", Root);
		}

		public static Dictionary<string, object> ApplySettings(Dictionary<string, object> body)
		{
			if (body.ContainsKey("hotkey"))
			{
				string h = Util.S(body, "hotkey");
				if (!Hotkeys.Contains(h)) throw new ApiException("Atalho inválido.", 400);
				HubSettings.Set("shot.hotkey", h == DefaultHotkey ? "" : h);
				failedName = "";
				ForceReregister();
			}
			if (body.ContainsKey("format"))
			{
				string f = Util.S(body, "format");
				if (f != "png" && f != "jpg") throw new ApiException("Formato inválido.", 400);
				HubSettings.Set("shot.format", f == "png" ? "" : f);
			}
			if (body.ContainsKey("quality"))
			{
				int q = J.I(body, "quality", 92);
				if (q < 50 || q > 100) throw new ApiException("Qualidade entre 50 e 100.", 400);
				HubSettings.Set("shot.quality", q.ToString());
			}
			if (body.ContainsKey("mode"))
			{
				string m = Util.S(body, "mode");
				if (m != "window" && m != "monitor") throw new ApiException("Modo inválido.", 400);
				HubSettings.Set("shot.mode", m == "window" ? "" : m);
			}
			return Settings();
		}

		private static void Keys(string name, out uint mods, out uint vk)
		{
			mods = MOD_NOREPEAT;
			string key = name;
			if (name.StartsWith("ctrl+")) { mods |= MOD_CONTROL; key = name.Substring(5); }
			else if (name.StartsWith("alt+")) { mods |= MOD_ALT; key = name.Substring(4); }
			else if (name.StartsWith("shift+")) { mods |= MOD_SHIFT; key = name.Substring(6); }
			vk = key == "f10" ? 0x79u : key == "f11" ? 0x7Au : key == "printscreen" ? 0x2Cu : 0x7Bu;
		}

		private static void ForceReregister()
		{
			Program.OnUi(delegate
			{
				try { if (registered) UnregisterHotKey(handle, HotkeyId); } catch { }
				registered = false;
				registeredName = "";
				if (handle != IntPtr.Zero) Update(handle);
			});
		}

		// O atalho só existe enquanto um jogo aberto pelo mimic está rodando (não rouba a tecla de outros programas).
		public static void Update(IntPtr hwnd)
		{
			handle = hwnd;
			bool flag = Playtime.RunningTitles().Count > 0;
			try
			{
				string want = HotkeyName;
				if (flag && (!registered || registeredName != want) && failedName != want)
				{
					if (registered) UnregisterHotKey(hwnd, HotkeyId);
					uint mods, vk;
					Keys(want, out mods, out vk);
					registered = RegisterHotKey(hwnd, HotkeyId, mods, vk);
					registeredName = registered ? want : "";
					HotkeyFailed = !registered;
					failedName = registered ? "" : want;   // não tenta (nem avisa) de novo a cada 2 s; volta a tentar na próxima partida
					if (!registered) MimicNotify.Add("shot-hotkey", "Atalho de screenshot ocupado", want.ToUpperInvariant() + " já está em uso por outro programa ou pelo Windows. Escolha outro atalho em Galeria › Captura….", "warning", "gallery");
				}
				else if (!flag)
				{
					failedName = "";
					if (registered)
					{
						UnregisterHotKey(hwnd, HotkeyId);
						registered = false;
						registeredName = "";
					}
				}
			}
			catch
			{
			}
		}

		public static bool Handle(Message m)
		{
			if (m.Msg != WM_HOTKEY || (int)m.WParam != HotkeyId)
			{
				return false;
			}
			try
			{
				Capture();
			}
			catch (Exception ex)
			{
				Store.Log(ex);
				SystemSounds.Hand.Play();
			}
			return true;
		}

		private static string ProcessName(uint pid)
		{
			try { using (Process p = Process.GetProcessById((int)pid)) return p.ProcessName; } catch { return ""; }
		}

		private static void Capture()
		{
			List<string> titles = Playtime.RunningTitles();
			string title = titles.Count > 0 ? titles[titles.Count - 1] : "Jogo";
			string gameId = Playtime.LastRunningId();
			IntPtr fg = GetForegroundWindow();
			uint fgPid;
			GetWindowThreadProcessId(fg, out fgPid);
			int gamePid = GameSession.Pid;
			string fgName = ProcessName(fgPid);
			bool isGame = gamePid > 0 && fgPid == (uint)gamePid;
			if (!isGame && (notGames.Contains(fgName) || fgPid == (uint)Process.GetCurrentProcess().Id))
			{
				// não captura conteúdo fora do jogo
				SystemSounds.Hand.Play();
				MimicNotify.Add("shot-skip", "Screenshot não capturado", "A janela do jogo não está em primeiro plano.", "info", "");
				return;
			}
			Rectangle area;
			if (Mode == "monitor")
			{
				area = Screen.FromHandle(fg).Bounds;
			}
			else
			{
				RECT r;
				if (DwmGetWindowAttribute(fg, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0)
				{
					GetWindowRect(fg, out r);
				}
				area = new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
				if (area.Width < 50 || area.Height < 50) area = Screen.FromHandle(fg).Bounds;   // tela cheia exclusiva
			}
			string dir = Path.Combine(Root, Util.SafeFileName(title, 80));
			Directory.CreateDirectory(dir);
			string ext = Format;
			string file = Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + "." + ext);
			for (int i = 2; File.Exists(file); i++) file = Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + " (" + i + ")." + ext);
			bool black;
			using (Bitmap bitmap = new Bitmap(area.Width, area.Height))
			{
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.CopyFromScreen(area.Left, area.Top, 0, 0, area.Size);
				}
				black = LooksBlack(bitmap);
				if (ext == "jpg") Gallery.SaveJpeg(bitmap, file, Quality);
				else bitmap.Save(file, ImageFormat.Png);
			}
			SystemSounds.Asterisk.Play();
			Store.Info("Captura salva: " + file);
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					Dictionary<string, object> it = Gallery.Add(file, gameId, title);
					MimicNotify.Add("shot", "Screenshot capturado", title + (black ? " — a imagem saiu escura; este jogo pode bloquear capturas." : ""), black ? "warning" : "success", "gallery");
					AccountContext ctx = MimicAccounts.Active;
					if (!ctx.IsGuest && ctx.Pref("autoScreenshots")) Gallery.QueueUpload(ctx, Util.S(it, "id"));
				}
				catch (Exception ex)
				{
					Store.Log(ex);
				}
			});
		}

		private static bool LooksBlack(Bitmap b)
		{
			try
			{
				int bright = 0, n = 0;
				for (int x = b.Width / 10; x < b.Width; x += Math.Max(1, b.Width / 12))
				{
					for (int y = b.Height / 10; y < b.Height; y += Math.Max(1, b.Height / 12))
					{
						Color c = b.GetPixel(x, y);
						if (c.R + c.G + c.B > 30) bright++;
						n++;
					}
				}
				return n > 0 && bright == 0;
			}
			catch { return false; }
		}

		public static object List(string title)
		{
			string text = Path.Combine(Root, Util.SafeFileName(title ?? "", 80));
			List<object> list = new List<object>();
			if (Directory.Exists(text))
			{
				foreach (FileInfo item in (from x in new DirectoryInfo(text).GetFiles()
					where Regex.IsMatch(x.Name, "\\.(png|jpe?g)$", RegexOptions.IgnoreCase)
					orderby x.LastWriteTimeUtc descending
					select x).Take(60))
				{
					list.Add(new Dictionary<string, object>
					{
						{ "file", item.Name },
						{
							"date",
							item.LastWriteTime.ToString("s")
						}
					});
				}
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("items", list);
			dictionary.Add("folder", text);
			return dictionary;
		}

		public static byte[] Read(string title, string file)
		{
			if (!Regex.IsMatch(file ?? "", "^[0-9A-Za-z \\-_.()]{1,80}\\.(png|jpe?g)$"))
			{
				return null;
			}
			string fullPath = Path.GetFullPath(Path.Combine(Root, Util.SafeFileName(title ?? "", 80), file));
			if (!fullPath.StartsWith(Path.GetFullPath(Root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
			{
				return null;
			}
			return File.ReadAllBytes(fullPath);
		}
	}
}
