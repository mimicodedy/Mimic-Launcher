using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ArcadeHubSetup
{
	internal class UninstallForm : Dark
	{
		private CheckBox data;

		private Button go;

		private Button cancel;

		private Label status;

		public UninstallForm()
			: base(520, 270)
		{
			string dir = ((Program.InstalledDir().Length > 0) ? Program.InstalledDir() : Path.GetDirectoryName(Application.ExecutablePath));
			Title("Desinstalar o mimic", 22, 15f);
			Text_("Remove o programa de:\n" + dir, 64, 40);
			data = Chk("Apagar também meus dados (biblioteca, capas, backups de saves e configurações em %AppData%\\ArcadeHub)", 112, false);
			data.Height = 40;
			Text_("Seus jogos, ROMs, emuladores e os saves dentro dos emuladores NÃO são apagados.", 156, 36);
			status = Text_("", 196, 20);
			cancel = Btn("Cancelar", 260, 214, 110, false);
			cancel.Click += (object param0, EventArgs param1) =>
			{
				Close();
			};
			go = Btn("Desinstalar", 380, 214, 112, true);
			go.Click += (object param0, EventArgs param1) =>
			{
				if (data.Checked && MessageBox.Show(this, "Apagar também sua biblioteca, capas, backups de saves e configurações? Isso não pode ser desfeito.", "mimic", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) != DialogResult.Yes)
				{
					return;
				}
				Button button = go;
				bool enabled = (cancel.Enabled = false);
				button.Enabled = enabled;
				try
				{
					status.Text = "Fechando o mimic…";
					Refresh();
					Core.Uninstall(dir, data.Checked);
					MessageBox.Show(this, "O mimic foi desinstalado." + (data.Checked ? "" : "\nSeus dados continuam em %AppData%\\ArcadeHub, caso instale de novo."), "mimic");
					Close();
				}
				catch (Exception ex)
				{
					status.Text = ex.Message;
					status.ForeColor = Color.FromArgb(248, 113, 113);
					Button button2 = go;
					bool enabled2 = (cancel.Enabled = true);
					button2.Enabled = enabled2;
				}
			};
		}
	}
}
