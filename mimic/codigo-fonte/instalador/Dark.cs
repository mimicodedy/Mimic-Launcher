using System.Drawing;
using System.Windows.Forms;

namespace ArcadeHubSetup
{
	internal class Dark : Form
	{
		protected Label Title(string text, int y, float size)
		{
			Label label = new Label();
			label.Text = text;
			label.AutoSize = false;
			label.Left = 28;
			label.Top = y;
			label.Width = ClientSize.Width - 56;
			label.Height = (int)(size * 2.2f);
			label.ForeColor = Color.White;
			label.Font = new Font("Segoe UI", size, FontStyle.Bold);
			Label label2 = label;
			Controls.Add(label2);
			return label2;
		}

		protected Label Text_(string text, int y, int h)
		{
			Label label = new Label();
			label.Text = text;
			label.AutoSize = false;
			label.Left = 28;
			label.Top = y;
			label.Width = ClientSize.Width - 56;
			label.Height = h;
			label.ForeColor = Color.FromArgb(190, 196, 210);
			label.Font = new Font("Segoe UI", 9.5f);
			Label label2 = label;
			Controls.Add(label2);
			return label2;
		}

		protected Button Btn(string text, int x, int y, int w, bool primary)
		{
			Button button = new Button();
			button.Text = text;
			button.Left = x;
			button.Top = y;
			button.Width = w;
			button.Height = 36;
			button.FlatStyle = FlatStyle.Flat;
			button.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
			button.Cursor = Cursors.Hand;
			Button button2 = button;
			button2.FlatAppearance.BorderSize = 0;
			button2.BackColor = (primary ? Color.White : Color.FromArgb(45, 48, 58));
			button2.ForeColor = (primary ? Color.Black : Color.White);
			Controls.Add(button2);
			return button2;
		}

		protected CheckBox Chk(string text, int y, bool on)
		{
			CheckBox checkBox = new CheckBox();
			checkBox.Text = text;
			checkBox.Checked = on;
			checkBox.Left = 28;
			checkBox.Top = y;
			checkBox.Width = ClientSize.Width - 56;
			checkBox.Height = 24;
			checkBox.ForeColor = Color.White;
			checkBox.Font = new Font("Segoe UI", 9.5f);
			CheckBox checkBox2 = checkBox;
			Controls.Add(checkBox2);
			return checkBox2;
		}

		public Dark(int w, int h)
		{
			Text = "mimic";
			ClientSize = new Size(w, h);
			FormBorderStyle = FormBorderStyle.FixedSingle;
			MaximizeBox = false;
			StartPosition = FormStartPosition.CenterScreen;
			BackColor = Color.FromArgb(21, 23, 29);
			Font = new Font("Segoe UI", 9.5f);
			try
			{
				Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
			}
			catch
			{
			}
		}
	}
}
