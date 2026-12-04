using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ArcadeHub
{
	public static class Program
	{
		public static MainForm Window;

		public static void OnUi(MethodInvoker a)
		{
			MainForm window = Window;
			if (window == null || window.IsDisposed)
			{
				return;
			}
			try
			{
				if (window.InvokeRequired)
				{
					window.BeginInvoke(a);
				}
				else
				{
					a();
				}
			}
			catch
			{
			}
		}

		public static void Balloon(string title, string text)
		{
			OnUi(() =>
			{
				Window.Balloon(title, text);
			});
		}

		private static void TrimCoverCache()
		{
			try
			{
				string path = Path.Combine(Store.Dir, "webview\\EBWebView\\Default\\IndexedDB");
				string path2 = Path.Combine(path, "http_127.0.0.1_47831.indexeddb.blob");
				if (!Directory.Exists(path2))
				{
					return;
				}
				long num = new DirectoryInfo(path2).EnumerateFiles("*", SearchOption.AllDirectories).Sum((FileInfo f) => f.Length);
				if (num >= 209715200)
				{
					Directory.Delete(path2, true);
					string path3 = Path.Combine(path, "http_127.0.0.1_47831.indexeddb.leveldb");
					if (Directory.Exists(path3))
					{
						Directory.Delete(path3, true);
					}
					Store.Info("Cache de capas da tela limpo (" + num / 1048576 + " MB).");
				}
			}
			catch (Exception ex)
			{
				Store.Warn("Limpar cache de capas: " + ex.Message);
			}
		}

		[STAThread]
		private static void Main(string[] argv)
		{
			if (argv.Length == 1 && argv[0] == "--apply-update")
			{
				Updater.RunApplyWorker();
				return;
			}
			Run(argv);
		}

		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		private static void Run(string[] argv)
		{
			string text = "";
			for (int i = 0; i + 1 < argv.Length; i++)
			{
				if (argv[i] == "--launch")
				{
					text = argv[i + 1];
				}
			}
			if (!Regex.IsMatch(text, "^[A-Za-z0-9_\\-]{1,120}$"))
			{
				text = "";
			}
			bool flag = argv.Contains("--tray") && text == "";
			bool createdNew;
			Mutex obj = new Mutex(true, "ArcadeHub.SingleInstance", out createdNew);
			if (argv.Contains("--sair"))   // pede para o mimic aberto fechar direito (sem deixar ícone fantasma na bandeja)
			{
				if (!createdNew) LaunchRequests.QuitRunning();
				return;
			}
			if (!createdNew)
			{
				if ((!(text != "") || !LaunchRequests.SendToRunning(text)) && (!(text == "") || (!flag && !LaunchRequests.ShowRunning())))
				{
					MessageBox.Show("O mimic já está aberto.", "mimic");
				}
				return;
			}
			if (text != "")
			{
				LaunchRequests.Enqueue(text);
			}
			Store.RotateLog();
			TrimCoverCache();
			Updater.Init();
			AutoStart.Migrate();          // "Iniciar com o Windows" de antes da troca de nome passa a abrir o mimic.exe
			ShortcutMigration.Run();      // atalhos .lnk antigos (ArcadeHub.exe) passam a abrir o mimic.exe
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
			ServicePointManager.DefaultConnectionLimit = 12;
			NetFix.Install();             // redes com IPv6 quebrado: não espera 20 s por endereço antes de usar o IPv4
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.ThreadException += (object s, ThreadExceptionEventArgs e) =>
			{
				Store.Log(e.Exception);
				MessageBox.Show(e.Exception.Message + "\n\nDetalhes em: " + Store.LogPath, "mimic");
			};
			try
			{
				MainForm mainForm = new MainForm();
				mainForm.StartHidden = flag;
				Window = mainForm;
				Bridge bridge = new Bridge(mainForm);
				if (!bridge.Start())
				{
					MessageBox.Show("A porta " + 47831 + " está ocupada por outro programa. Feche o outro mimic (ou reinicie o computador) e abra de novo.", "mimic");
					return;
				}
				AutoUpdater.Start();
				if (!argv.Contains("--skip-startup-update") && mainForm.Handle != IntPtr.Zero)
					Updater.StartupCheck(mainForm, text.Length == 0, flag);
				ThreadPool.QueueUserWorkItem((object param0) =>
				{
					// perfil de navegador temporário que a versão antiga criava para o login (não é dado do jogador)
					try { string old = Path.Combine(Store.Dir, "cloud", "login"); if (Directory.Exists(old)) Directory.Delete(old, true); } catch { }
				});
				MimicCloud.Init();   // Mimic Cloud: conta ativa, fila de sincronização (não depende de internet para abrir)
				SteamShortcuts.StartWatcher();
				Radar.Start();
				AchievementToasts.Start();
				Application.Run(mainForm);
			}
			catch (Exception ex)
			{
				Store.Log(ex);
				MessageBox.Show(ex.ToString(), "mimic - erro fatal");
			}
			GC.KeepAlive(obj);
			// Garante que nada fique rodando escondido depois que a janela fecha (WebView2, timers, threads).
			Environment.Exit(0);
		}
	}
}
