using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ArcadeHub
{
	public class MainForm : Form
	{
		private string url = "http://127.0.0.1:" + 47831 + "/";

		private WebView2 wv;
		private Timer shotTimer;

		private Rectangle windowedBounds = Rectangle.Empty;

		private bool switching;

		private bool htmlFull;

		private NotifyIcon tray;

		public bool StartHidden;

		private bool exiting;

		private bool trayHintShown;

		private bool firstShow = true;

		private bool restartAfterExit;

		public bool Full { get; private set; }

		public static bool CloseToTray
		{
			get
			{
				return HubSettings.Get("closeToTray") == "on";   // agora é opcional: o X fecha o mimic, a não ser que "Fechar para a bandeja" esteja ligado
			}
		}

		protected override void WndProc(ref Message m)
		{
			if (!Screenshots.Handle(m) && !GameSession.Handle(m))
			{
				base.WndProc(ref m);
			}
		}

		public void SetFull(bool on)
		{
			if (on == Full && (on ? (FormBorderStyle == FormBorderStyle.None) : (FormBorderStyle == FormBorderStyle.Sizable)))
			{
				return;
			}
			if (on)
			{
				if (WindowState == FormWindowState.Normal)
				{
					windowedBounds = Bounds;
				}
				else if (WindowState == FormWindowState.Maximized && RestoreBounds.Width > 0)
				{
					windowedBounds = RestoreBounds;
				}
				WindowState = FormWindowState.Normal;
				FormBorderStyle = FormBorderStyle.None;
				Bounds = Screen.FromControl(this).Bounds;
			}
			else
			{
				FormBorderStyle = FormBorderStyle.Sizable;
				WindowState = FormWindowState.Normal;
				Rectangle workingArea = Screen.FromControl(this).WorkingArea;
				Bounds = ((windowedBounds.Width > 0) ? windowedBounds : new Rectangle(workingArea.X + (workingArea.Width - 1366) / 2, workingArea.Y + (workingArea.Height - 800) / 2, Math.Min(1366, workingArea.Width), Math.Min(800, workingArea.Height)));
			}
			Full = on;
			try
			{
				HubSettings.Set("windowMode", on ? "" : "window");
			}
			catch
			{
			}
		}

		public void ToggleFull()
		{
			SetFull(!Full);
		}

		public void MinimizeWindow()
		{
			WindowState = FormWindowState.Minimized;
		}

		// Durante o jogo a interface do mimic pede ao WebView2 para usar pouca memória (libera cache e partes da tela);
		// ao voltar, o modo normal. Feito por reflexão: em WebView2 antigos a opção simplesmente não existe.
		public void SetBackground(bool on)
		{
			try
			{
				if (wv == null || wv.CoreWebView2 == null) return;
				System.Reflection.PropertyInfo p = wv.CoreWebView2.GetType().GetProperty("MemoryUsageTargetLevel");
				if (p != null) p.SetValue(wv.CoreWebView2, Enum.ToObject(p.PropertyType, on ? 1 : 0), null);
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
		}

		// Texto grande (Configurações): zoom da página inteira, como o Ctrl + do navegador — a tela se reorganiza, nada fica cortado.
		public void SetZoom(double factor)
		{
			try
			{
				if (wv != null) wv.ZoomFactor = Math.Max(1.0, Math.Min(1.5, factor));
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
		}

		public void RunScript(string js)
		{
			try
			{
				if (wv != null && wv.CoreWebView2 != null)
				{
					wv.CoreWebView2.ExecuteScriptAsync(js);
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			if (!switching && !Full && WindowState == FormWindowState.Maximized && FormBorderStyle == FormBorderStyle.Sizable)
			{
				switching = true;
				try
				{
					BeginInvoke((MethodInvoker)(() =>
					{
						try
						{
							SetFull(true);
						}
						finally
						{
							switching = false;
						}
					}));
					return;
				}
				catch
				{
					switching = false;
					return;
				}
			}
			if (Full && !switching && !htmlFull && WindowState == FormWindowState.Maximized && FormBorderStyle == FormBorderStyle.None)
			{
				switching = true;
				try
				{
					BeginInvoke((MethodInvoker)(() =>
					{
						try
						{
							WindowState = FormWindowState.Normal;
							Bounds = Screen.FromControl(this).Bounds;
						}
						finally
						{
							switching = false;
						}
					}));
					return;
				}
				catch
				{
					switching = false;
					return;
				}
			}
			if (Full && WindowState == FormWindowState.Normal && FormBorderStyle == FormBorderStyle.None)
			{
				Rectangle workingArea = Screen.FromControl(this).Bounds;
				if (Bounds != workingArea)
				{
					Bounds = workingArea;
				}
			}
		}

		protected override void SetVisibleCore(bool value)
		{
			if (firstShow && StartHidden)
			{
				firstShow = false;
				if (!IsHandleCreated)
				{
					CreateHandle();
				}
				value = false;
			}
			firstShow = false;
			base.SetVisibleCore(value);
		}

		private void SetupTray()
		{
			tray = new NotifyIcon();
			try
			{
				tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
			}
			catch
			{
				tray.Icon = SystemIcons.Application;
			}
			tray.Text = "mimic";
			ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
			contextMenuStrip.Items.Add("Abrir o mimic", null, (object param0, EventArgs param1) =>
			{
				ShowFromTray();
			});
			contextMenuStrip.Items.Add(new ToolStripSeparator());
			contextMenuStrip.Items.Add("Sair", null, (object param0, EventArgs param1) =>
			{
				ExitApp();
			});
			tray.ContextMenuStrip = contextMenuStrip;
			tray.DoubleClick += (object param0, EventArgs param1) =>
			{
				ShowFromTray();
			};
			tray.BalloonTipClicked += (object param0, EventArgs param1) =>
			{
				ShowFromTray();
			};
			tray.Visible = true;
		}

		public void ShowFromTray()
		{
			SetBackground(false);
			if (!Visible)
			{
				Show();
			}
			if (WindowState == FormWindowState.Minimized)
			{
				WindowState = FormWindowState.Normal;
			}
			if (Full)
			{
				Rectangle workingArea = Screen.FromControl(this).Bounds;
				if (Bounds != workingArea)
				{
					Bounds = workingArea;
				}
			}
			Activate();
			BringToFront();
		}

		public void ExitApp()
		{
			ExitApp(false);
		}

		public void ExitApp(bool restart)
		{
			exiting = true;
			restartAfterExit = restart;
			if (tray != null)
			{
				tray.Visible = false;
			}
			Application.Exit();
		}

		public void Balloon(string title, string text)
		{
			if (tray == null || string.IsNullOrEmpty(title))
			{
				return;
			}
			try
			{
				tray.ShowBalloonTip(6000, title, text ?? "", ToolTipIcon.Info);
			}
			catch
			{
			}
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if (!exiting && (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.None) && CloseToTray && tray != null)
			{
				e.Cancel = true;
				Hide();
				if (!trayHintShown && HubSettings.Get("trayHintShown") != "1")
				{
					trayHintShown = true;
					try
					{
						HubSettings.Set("trayHintShown", "1");
					}
					catch
					{
					}
					Balloon("O mimic continua aberto aqui", "Ele segue cuidando dos saves e das atualizações. Clique no ícone para voltar, ou em Sair para fechar de vez.");
				}
				return;
			}
			if (tray != null)
			{
				tray.Visible = false;
			}
			try
			{
				GameSession.Unpause();
			}
			catch
			{
			}
			base.OnFormClosing(e);
			if (e.Cancel || e.CloseReason == CloseReason.WindowsShutDown)
			{
				return;
			}
			try
			{
				if (Updater.ApplyOnExit(restartAfterExit, StartHidden))
				{
					Store.Info("Aplicando atualização ao fechar.");
				}
			}
			catch (Exception ex)
			{
				Store.Warn("Atualização ao fechar: " + ex.Message);
			}
		}

		public MainForm()
		{
			try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }   // ícone mimic na janela e na barra de tarefas
			SetupTray();
			EventHandler value = (object param0, EventArgs param1) =>
			{
				if (HubSettings.Get("windowMode") != "window")
				{
					SetFull(true);
				}
			};
			Shown += value;
			shotTimer = new Timer();
			shotTimer.Interval = 2000;
			shotTimer.Tick += (object param0, EventArgs param1) =>
			{
				Screenshots.Update(Handle);
				GameSession.UpdateHotkey(Handle);
			};
			HandleCreated += (object param0, EventArgs param1) =>
			{
				shotTimer.Start();
			};
			Text = "mimic";
			ClientSize = new Size(1366, 800);
			MinimumSize = new Size(900, 560);
			StartPosition = FormStartPosition.CenterScreen;
			BackColor = Color.FromArgb(12, 10, 20);
			ForeColor = Color.White;
			Font = new Font("Segoe UI", 10f);
			wv = new WebView2();
			wv.Dock = DockStyle.Fill;
			wv.DefaultBackgroundColor = Color.FromArgb(12, 10, 20);
			Controls.Add(wv);
			Shown += (object param0, EventArgs param1) =>
			{
				InitWebView();
			};
		}

		private void OpenInBrowser()
		{
			string[] array = new string[4]
			{
				Environment.ExpandEnvironmentVariables("%ProgramFiles(x86)%\\Microsoft\\Edge\\Application\\msedge.exe"),
				Environment.ExpandEnvironmentVariables("%ProgramFiles%\\Microsoft\\Edge\\Application\\msedge.exe"),
				Environment.ExpandEnvironmentVariables("%ProgramFiles%\\Google\\Chrome\\Application\\chrome.exe"),
				Environment.ExpandEnvironmentVariables("%ProgramFiles(x86)%\\Google\\Chrome\\Application\\chrome.exe")
			};
			string[] array2 = array;
			foreach (string text in array2)
			{
				if (File.Exists(text))
				{
					try
					{
						Process.Start(text, "--app=" + url);
						return;
					}
					catch
					{
					}
				}
			}
			try
			{
				Process.Start(url);
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
		}

		private async void InitWebView()
		{
			try
			{
				CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(options: new CoreWebView2EnvironmentOptions("--disk-cache-size=262144000"), browserExecutableFolder: null, userDataFolder: Path.Combine(Store.Dir, "webview"));
				await wv.EnsureCoreWebView2Async(env);
				wv.CoreWebView2.ContainsFullScreenElementChanged += (object param0, object param1) =>
				{
					if (wv.CoreWebView2.ContainsFullScreenElement)
					{
						htmlFull = true;
						FormBorderStyle = FormBorderStyle.None;
						WindowState = FormWindowState.Maximized;
					}
					else
					{
						htmlFull = false;
						WindowState = FormWindowState.Normal;
						bool full = Full;
						Full = !full;
						SetFull(full);
					}
				};
				wv.CoreWebView2.Navigate(url);
			}
			catch (Exception ex)
			{
				Store.Log(ex);
				MessageBox.Show(this, "Não consegui iniciar o componente de navegação (WebView2). Vou abrir a interface no navegador.\n\n" + ex.Message, "mimic");
				OpenInBrowser();
			}
		}
	}
}
