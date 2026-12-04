using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ArcadeHubSetup
{
	internal class SetupForm : Dark
	{
		private TextBox dir;

		private CheckBox desk;

		private CheckBox start;

		private CheckBox run;

		private Button go;

		private Button change;

		private ProgressBar bar;

		private Label status;

		public SetupForm()
			: base(560, 400)
		{
			string text = "";
			try
			{
				text = Program.PayloadVersion();
			}
			catch
			{
			}
			string text2 = Program.InstalledDir();
			Title("mimic", 22, 18f);
			Text_(((text2.Length > 0) ? "Atualizar o mimic para a versão " : "Instalar o mimic, versão ") + text + ".\nSua biblioteca, seus saves e suas configurações são mantidos.", 70, 50);
			Text_("Pasta de instalação", 124, 20).ForeColor = Color.White;
			dir = new TextBox
			{
				Left = 28,
				Top = 148,
				Width = 390,
				Text = ((text2.Length > 0) ? text2 : Program.DefaultDir),
				BackColor = Color.FromArgb(15, 17, 22),
				ForeColor = Color.White,
				BorderStyle = BorderStyle.FixedSingle,
				Font = new Font("Segoe UI", 10f)
			};
			Controls.Add(dir);
			change = Btn("Alterar…", 428, 144, 104, false);
			change.Click += (object param0, EventArgs param1) =>
			{
				using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
				{
					Description = "Onde instalar o mimic",
					SelectedPath = dir.Text
				})
				{
					if (folderBrowserDialog.ShowDialog(this) == DialogResult.OK)
					{
						dir.Text = Path.Combine(folderBrowserDialog.SelectedPath, "mimic");
					}
				}
			};
			desk = Chk("Criar atalho na área de trabalho", 192, !File.Exists(Program.DesktopLnk) || text2.Length == 0 || true);
			start = Chk("Criar atalho no menu Iniciar", 218, true);
			run = Chk("Abrir o mimic ao terminar", 244, true);
			if (!Program.WebView2Present())
			{
				Label label = Text_("Atenção: falta o componente WebView2 da Microsoft (o Windows 11 já vem com ele). Sem ele, o Hub abre a tela no navegador.", 272, 36);
				label.ForeColor = Color.FromArgb(240, 196, 64);
				LinkLabel linkLabel = new LinkLabel
				{
					Text = "Baixar o WebView2 no site da Microsoft",
					Left = 28,
					Top = 308,
					Width = 300,
					LinkColor = Color.FromArgb(95, 211, 196)
				};
				linkLabel.Click += (object param0, EventArgs param1) =>
				{
					Process.Start(new ProcessStartInfo("https://developer.microsoft.com/microsoft-edge/webview2/")
					{
						UseShellExecute = true
					});
				};
				Controls.Add(linkLabel);
			}
			bar = new ProgressBar
			{
				Left = 28,
				Top = 334,
				Width = 370,
				Height = 8,
				Visible = false
			};
			Controls.Add(bar);
			status = Text_("", 346, 40);
			status.Width = 370;
			go = Btn((text2.Length > 0) ? "Atualizar" : "Instalar", 412, 340, 120, true);
			go.Click += (object param0, EventArgs param1) =>
			{
				Install();
			};
			AcceptButton = go;
		}

		private void Install()
		{
			Button button = go;
			Button button2 = change;
			bool flag = (dir.Enabled = false);
			bool enabled = (button2.Enabled = flag);
			button.Enabled = enabled;
			bar.Visible = true;
			bar.Style = ProgressBarStyle.Marquee;
			string target = dir.Text.Trim();
			bool d = desk.Checked;
			bool s = start.Checked;
			bool r = run.Checked;
			Thread thread = new Thread(() =>
			{
				try
				{
					Core.Install(target, d, s, Say);
					string text = Path.Combine(Path.GetFullPath(target), "mimic.exe");
					Done(true, "Pronto! O mimic está instalado.", r ? text : null);
				}
				catch (Exception ex)
				{
					Done(false, "Não foi possível instalar: " + ex.Message, null);
				}
			});
			thread.IsBackground = true;
			Thread thread2 = thread;
			thread2.Start();
		}

		private void Say(string t)
		{
			BeginInvoke((MethodInvoker)(() =>
			{
				status.Text = t;
			}));
		}

		private void Done(bool ok, string msg, string open)
		{
			BeginInvoke((MethodInvoker)(() =>
			{
				bar.Visible = false;
				status.Text = msg;
				status.ForeColor = (ok ? Color.FromArgb(126, 226, 184) : Color.FromArgb(248, 113, 113));
				if (!ok)
				{
					Button button = go;
					Button button2 = change;
					bool flag = (dir.Enabled = true);
					bool enabled = (button2.Enabled = flag);
					button.Enabled = enabled;
				}
				else
				{
					go.Text = "Fechar";
					go.Enabled = true;
					go.Click += (object param0, EventArgs param1) =>
					{
						Close();
					};
					if (open != null)
					{
						try
						{
							Process.Start(new ProcessStartInfo(open)
							{
								WorkingDirectory = Path.GetDirectoryName(open),
								UseShellExecute = true
							});
						}
						catch
						{
						}
						Close();
					}
				}
			}));
		}
	}
}
