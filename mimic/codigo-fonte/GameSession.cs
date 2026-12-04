using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ArcadeHub
{
	public static class GameSession
	{
		private delegate bool EnumProc(IntPtr h, IntPtr l);

		private struct RECT
		{
			public int Left;

			public int Top;

			public int Right;

			public int Bottom;
		}

		private struct XState
		{
			public uint packet;

			public ushort buttons;

			public byte lt;

			public byte rt;

			public short lx;

			public short ly;

			public short rx;

			public short ry;
		}

		public const int HotkeyId = 42162;

		private const int WM_HOTKEY = 786;

		private const uint MOD_SHIFT = 4u;

		private const uint MOD_NOREPEAT = 16384u;

		private const uint VK_ESCAPE = 27u;

		private static readonly object gate = new object();

		private static string gameId = "";

		private static string title = "";

		private static int pid;

		private static DateTime started;

		private static bool registered;

		private static int pausedPid;


		private static int padThread;

		public static bool Enabled
		{
			get
			{
				return HubSettings.Get("consoleMode") != "off";
			}
		}

		public static bool Active
		{
			get
			{
				lock (gate)
				{
					return gameId.Length > 0;
				}
			}
		}

		// Processo do jogo em andamento (0 se desconhecido). Usado para só capturar a janela do jogo.
		public static int Pid
		{
			get
			{
				lock (gate)
				{
					return pid;
				}
			}
		}

		public static bool PauseEnabled
		{
			get
			{
				return HubSettings.Get("pauseOnMenu") != "off";
			}
		}

		public static bool Paused
		{
			get
			{
				return pausedPid != 0;
			}
		}

		[DllImport("user32.dll")]
		private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);

		[DllImport("user32.dll")]
		private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr hWnd);

		[DllImport("user32.dll")]
		private static extern bool ShowWindow(IntPtr hWnd, int cmd);

		[DllImport("user32.dll")]
		private static extern bool IsIconic(IntPtr hWnd);

		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr hWnd);

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

		[DllImport("user32.dll")]
		private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

		[DllImport("user32.dll")]
		private static extern bool EnumWindows(EnumProc cb, IntPtr l);

		public static void Begin(string id, string t)
		{
			lock (gate)
			{
				gameId = id ?? "";
				title = t ?? "";
				pid = 0;
				started = DateTime.UtcNow;
			}
			StartPad();
		}

		public static void SetProcess(string id, int processId)
		{
			lock (gate)
			{
				if (id == gameId)
				{
					pid = processId;
				}
			}
		}

		public static void End(string id, double seconds)
		{
			bool flag;
			string value;
			lock (gate)
			{
				flag = id == gameId;
				value = title;
				if (flag)
				{
					gameId = "";
					pid = 0;
					pausedPid = 0;
				}
			}
			if (flag)
			{
				Program.OnUi(() =>
				{
					GameOverlay.CloseIfOpen();
				});
			}
			if (!flag || !Enabled)
			{
				return;
			}
			string js = "window.HubSession&&HubSession.ended(" + Store.Json().Serialize(new Dictionary<string, object>
			{
				{ "gameId", id },
				{ "title", value },
				{
					"seconds",
					Math.Round(seconds)
				}
			}) + ")";
			Program.OnUi(() =>
			{
				MainForm window = Program.Window;
				if (window != null)
				{
					window.ShowFromTray();
					ForceFront(window.Handle);
					window.RunScript(js);
				}
			});
		}

		public static object State()
		{
			lock (gate)
			{
				IntPtr intPtr = GameWindow();
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("active", gameId.Length > 0);
				dictionary.Add("gameId", gameId);
				dictionary.Add("title", title);
				dictionary.Add("seconds", (gameId.Length > 0) ? Math.Round((DateTime.UtcNow - started).TotalSeconds) : 0.0);
				dictionary.Add("hasWindow", intPtr != IntPtr.Zero);
				dictionary.Add("pid", pid);
				dictionary.Add("enabled", Enabled);
				return dictionary;
			}
		}

		private static IntPtr GameWindow()
		{
			int p = pid;
			if (p == 0)
			{
				return IntPtr.Zero;
			}
			try
			{
				using (Process process = Process.GetProcessById(p))
				{
					if (process.HasExited)
					{
						return IntPtr.Zero;
					}
					IntPtr mainWindowHandle = process.MainWindowHandle;
					if (mainWindowHandle != IntPtr.Zero && IsWindowVisible(mainWindowHandle))
					{
						return mainWindowHandle;
					}
				}
			}
			catch
			{
				return IntPtr.Zero;
			}
			IntPtr found = IntPtr.Zero;
			EnumWindows((IntPtr h, IntPtr l) =>
			{
				uint num;
				GetWindowThreadProcessId(h, out num);
				if (num == p && IsWindowVisible(h))
				{
					found = h;
					return false;
				}
				return true;
			}, IntPtr.Zero);
			return found;
		}

		public static void HandOff()
		{
			Program.OnUi(() =>
			{
				MainForm window = Program.Window;
				if (window != null)
				{
					IntPtr intPtr = GameWindow();
					// jogo em tela cheia: o mimic fica atrás dele (voltar é instantâneo); jogo em janela: o mimic
					// minimiza para não aparecer em volta. Nos dois casos a interface do mimic passa a gastar menos memória.
					if (intPtr != IntPtr.Zero)
					{
						ForceFront(intPtr);
						if (!CoversScreen(intPtr)) window.MinimizeWindow();
					}
					else
					{
						window.MinimizeWindow();
					}
					window.SetBackground(true);
				}
			});
		}

		[DllImport("ntdll.dll")]
		private static extern int NtSuspendProcess(IntPtr h);

		[DllImport("ntdll.dll")]
		private static extern int NtResumeProcess(IntPtr h);

		[DllImport("kernel32.dll")]
		private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

		[DllImport("kernel32.dll")]
		private static extern bool CloseHandle(IntPtr h);

		private static void Pause()
		{
			int num;
			lock (gate)
			{
				num = pid;
			}
			if (num == 0 || pausedPid != 0 || !PauseEnabled)
			{
				return;
			}
			IntPtr intPtr = OpenProcess(2048u, false, num);
			if (intPtr == IntPtr.Zero)
			{
				return;
			}
			try
			{
				if (NtSuspendProcess(intPtr) == 0)
				{
					pausedPid = num;
				}
			}
			finally
			{
				CloseHandle(intPtr);
			}
		}

		public static void Unpause()
		{
			int num = pausedPid;
			if (num == 0)
			{
				return;
			}
			pausedPid = 0;
			IntPtr intPtr = OpenProcess(2048u, false, num);
			if (intPtr == IntPtr.Zero)
			{
				return;
			}
			try
			{
				NtResumeProcess(intPtr);
			}
			finally
			{
				CloseHandle(intPtr);
			}
		}

		public static void Resume()
		{
			Resume(false);
		}

		public static void Resume(bool curtain)
		{
			Program.OnUi(() =>
			{
				MainForm window = Program.Window;
				if (window == null)
				{
					Unpause();
				}
				else
				{
					IntPtr intPtr = GameWindow();
					if (intPtr == IntPtr.Zero)
					{
						Unpause();
						window.MinimizeWindow();
					}
					else
					{
						Curtain curtain2 = (curtain ? Curtain.Cover(Screen.FromHandle(intPtr).Bounds) : null);
						if (IsIconic(intPtr))
						{
							ShowWindow(intPtr, 9);
						}
						ForceFront(intPtr);
						if (!CoversScreen(intPtr)) window.MinimizeWindow();
						window.SetBackground(true);
						if (curtain2 == null)
						{
							Unpause();
						}
						else
						{
							Unpause();
							curtain2.Reveal(120, 520);
						}
					}
				}
			});
		}

		public static object Quit(bool force)
		{
			int num;
			lock (gate)
			{
				num = pid;
			}
			if (num == 0)
			{
				throw new ApiException("Não encontrei o processo do jogo. Feche pelo próprio jogo.", 409);
			}
			if (!force)
			{
				Unpause();
			}
			try
			{
				using (Process process = Process.GetProcessById(num))
				{
					if (force)
					{
						process.Kill();
						pausedPid = 0;
						Dictionary<string, object> dictionary = new Dictionary<string, object>();
						dictionary.Add("ok", true);
						dictionary.Add("forced", true);
						return dictionary;
					}
					bool flag = process.CloseMainWindow();
					Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
					dictionary2.Add("ok", true);
					dictionary2.Add("asked", flag);
					return dictionary2;
				}
			}
			catch (ArgumentException)
			{
				Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
				dictionary3.Add("ok", true);
				dictionary3.Add("gone", true);
				return dictionary3;
			}
		}

		public static void OpenOverlay()
		{
			if (!Active || !Enabled)
			{
				return;
			}
			Program.OnUi(() =>
			{
				MainForm window = Program.Window;
				if (window != null)
				{
					if (GameOverlay.Current != null)
					{
						GameOverlay.Current.Resume();
					}
					else if (GetForegroundWindow() == window.Handle && !IsIconic(window.Handle))
					{
						window.RunScript("window.HubSession?HubSession.backToGame():0");
					}
					else
					{
						IntPtr intPtr = GameWindow();
						Rectangle bounds = ((intPtr != IntPtr.Zero) ? Screen.FromHandle(intPtr).Bounds : Screen.PrimaryScreen.Bounds);
						string t;
						DateTime st;
						lock (gate)
						{
							t = title;
							st = started;
						}
						GameOverlay.Open(t, () => (DateTime.UtcNow - st).TotalSeconds, bounds, () =>
						{
							Resume();
						}, () =>
						{
							Pause();
							MainForm window2 = Program.Window;
							if (window2 != null)
							{
								window2.ShowFromTray();
								ForceFront(window2.Handle);
								window2.RunScript("window.HubSession&&HubSession.pill(" + Store.Json().Serialize(t) + "," + (Paused ? "true" : "false") + ")");
							}
						}, (bool force) =>
						{
							try
							{
								object o2 = Quit(force);
								string result = (Util.Dict(o2).ContainsKey("gone") ? GameOverlay.L("O jogo já tinha fechado.", "The game had already closed.", "El juego ya se había cerrado.") : (force ? GameOverlay.L("Encerrando o jogo…", "Ending the game…", "Cerrando el juego…") : GameOverlay.L("Fechando o jogo…", "Closing the game…", "Cerrando el juego…")));
								return result;
							}
							catch (Exception ex)
							{
								return ex.Message;
							}
						});
						if (GameOverlay.Current != null)
						{
							GameOverlay o = GameOverlay.Current;
							ForceFront(o.Handle);
							o.OnOpened = () =>
							{
								System.Windows.Forms.Timer wait = new System.Windows.Forms.Timer();
								wait.Interval = 250;
								wait.Tick += (object param0, EventArgs param1) =>
								{
									wait.Stop();
									wait.Dispose();
									if (GameOverlay.Current == o)
									{
										Pause();
										o.SetPaused(Paused);
									}
								};
								wait.Start();
							};
						}
					}
				}
			});
		}

		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);


		private static void ForceFront(IntPtr h)
		{
			try
			{
				keybd_event(18, 0, 0u, UIntPtr.Zero);
				keybd_event(18, 0, 2u, UIntPtr.Zero);
				SetForegroundWindow(h);
			}
			catch
			{
			}
		}

		private static string registeredKey = "";

		// Atalho do menu do jogo (Configurações > Janela e Windows): Shift+Esc (padrão), Shift+Tab ou Shift+F1.
		public static string HotkeyName
		{
			get { string k = HubSettings.Get("sessionHotkey"); return k == "shift+tab" || k == "shift+f1" ? k : "shift+esc"; }
		}

		public static void UpdateHotkey(IntPtr hwnd)
		{
			bool flag = Active && Enabled;
			string want = flag ? HotkeyName : "";
			try
			{
				if (registered && registeredKey != want)
				{
					UnregisterHotKey(hwnd, 42162);
					registered = false; registeredKey = "";
				}
				if (flag && !registered)
				{
					uint vk = want == "shift+tab" ? 0x09u : want == "shift+f1" ? 0x70u : 0x1Bu;
					registered = RegisterHotKey(hwnd, 42162, MOD_SHIFT | MOD_NOREPEAT, vk);
					if (registered) registeredKey = want;
				}
			}
			catch
			{
			}
		}

		// A janela do jogo cobre a tela inteira? (tela cheia ou sem borda)
		private static bool CoversScreen(IntPtr g)
		{
			RECT r; if (!GetWindowRect(g, out r)) return false;
			Rectangle s = Screen.FromHandle(g).Bounds;
			return r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom;
		}

		public static bool Handle(Message m)
		{
			if (m.Msg != 786 || (int)m.WParam != 42162)
			{
				return false;
			}
			OpenOverlay();
			return true;
		}

		[DllImport("xinput1_4.dll", EntryPoint = "#100")]
		private static extern int XInputGetStateEx14(int user, out XState s);

		[DllImport("xinput1_3.dll", EntryPoint = "#100")]
		private static extern int XInputGetStateEx13(int user, out XState s);

		// usado pelos controles de PlayStation (PsPads): mexe no menu do jogo se ele estiver aberto
		public static void OverlayPad(string b)
		{
			Program.OnUi(() => { if (GameOverlay.Current != null) GameOverlay.Current.Pad(b); });
		}

		private static void StartPad()
		{
			PsPads.Start();
			if (Interlocked.CompareExchange(ref padThread, 1, 0) == 0)
			{
				Thread thread = new Thread(PadLoop);
				thread.IsBackground = true;
				thread.Name = "session-pad";
				thread.Start();
			}
		}

		private static bool ReadPad(int i, out XState s)
		{
			s = default(XState);
			try
			{
				return XInputGetStateEx14(i, out s) == 0;
			}
			catch (DllNotFoundException)
			{
			}
			catch (EntryPointNotFoundException)
			{
			}
			try
			{
				return XInputGetStateEx13(i, out s) == 0;
			}
			catch
			{
				return false;
			}
		}

		private static void PadLoop()
		{
			int[] array = new int[4];
			bool[] array2 = new bool[4];
			DateTime[] array3 = new DateTime[4];
			bool[] array4 = new bool[4];
			try
			{
				while (Active)
				{
					for (int i = 0; i < 4; i++)
					{
						XState s;
						if (!ReadPad(i, out s))
						{
							array2[i] = false;
							continue;
						}
						bool flag = (s.buttons & 0x400) != 0;
						bool flag2 = (s.buttons & 0x30) == 48;
						if (flag && !array2[i])
						{
							OpenOverlay();
						}
						array2[i] = flag;
						ushort buttons = s.buttons;
						bool flag3 = (buttons & 1) != 0 || s.ly > 16000;
						bool flag4 = (buttons & 2) != 0 || s.ly < -16000;
						int num = (flag3 ? 1 : 0) | (flag4 ? 2 : 0) | (((buttons & 0x1000) != 0) ? 4 : 0) | (((buttons & 0x2000) != 0) ? 8 : 0);
						int num2 = num & ~array[i];
						array[i] = num;
						if (num2 != 0 && GameOverlay.Current != null)
						{
							string b;
							if ((num2 & 1) != 0)
							{
								b = "up";
							}
							else if ((num2 & 2) != 0)
							{
								b = "down";
							}
							else
							{
								b = (((num2 & 4) != 0) ? "a" : "b");
							}
							Program.OnUi(() =>
							{
								if (GameOverlay.Current != null)
								{
									GameOverlay.Current.Pad(b);
								}
							});
						}
						if (flag2)
						{
							if (array3[i] == DateTime.MinValue)
							{
								array3[i] = DateTime.UtcNow;
							}
							else if (!array4[i] && (DateTime.UtcNow - array3[i]).TotalMilliseconds > 1000.0)
							{
								array4[i] = true;
								OpenOverlay();
							}
						}
						else
						{
							array3[i] = DateTime.MinValue;
							array4[i] = false;
						}
					}
					Thread.Sleep(60);
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
			finally
			{
				Interlocked.Exchange(ref padThread, 0);
				if (Active)
				{
					StartPad();
				}
			}
		}
	}
}