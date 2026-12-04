using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Media;
using System.Windows.Forms;

namespace ArcadeHub
{
	internal class ToastForm : Form
	{
		private readonly string title;

		private readonly string desc;

		private readonly string points;

		private readonly string game;

		private readonly Image badge;

		private Timer timer;

		private int tick;

		protected override bool ShowWithoutActivation
		{
			get
			{
				return true;
			}
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 134217864;
				return createParams;
			}
		}

		public ToastForm(string title, string desc, string points, string game, Image badge)
		{
			this.title = title ?? "";
			this.desc = desc ?? "";
			this.points = points ?? "";
			this.game = game ?? "";
			this.badge = badge;
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			TopMost = true;
			StartPosition = FormStartPosition.Manual;
			BackColor = Color.FromArgb(22, 24, 32);
			Size = new Size(400, 96);
			Opacity = 0.0;
			DoubleBuffered = true;
			Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
			Location = new Point(workingArea.Right - Width - 24, workingArea.Bottom - Height - 24);
		}

		public void ShowToast()
		{
			Show();
			try
			{
				SystemSounds.Asterisk.Play();
			}
			catch
			{
			}
			timer = new Timer
			{
				Interval = 30
			};
			timer.Tick += (object param0, EventArgs param1) =>
			{
				tick++;
				if (tick <= 10)
				{
					Opacity = (double)tick / 10.0;
				}
				else if (tick > 200 && tick <= 215)
				{
					Opacity = (double)(215 - tick) / 15.0;
				}
				else if (tick > 215)
				{
					timer.Stop();
					Close();
				}
			};
			timer.Start();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			using (Pen pen = new Pen(Color.FromArgb(240, 196, 64), 2f))
			{
				graphics.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
			}
			int num = 14;
			if (badge != null)
			{
				graphics.DrawImage(badge, 14, 14, 68, 68);
				num = 96;
			}
			using (Font font = new Font("Segoe UI", 8.5f, FontStyle.Bold))
			{
				using (Brush brush = new SolidBrush(Color.FromArgb(240, 196, 64)))
				{
					graphics.DrawString("★ CONQUISTA DESBLOQUEADA" + ((points.Length > 0) ? ("  ·  " + points + " pts") : ""), font, brush, num, 12f);
				}
			}
			using (Font font2 = new Font("Segoe UI", 11f, FontStyle.Bold))
			{
				graphics.DrawString(title, font2, Brushes.White, new RectangleF(num, 30f, Width - num - 12, 22f));
			}
			using (Font font3 = new Font("Segoe UI", 8.5f))
			{
				using (Brush brush2 = new SolidBrush(Color.FromArgb(190, 196, 210)))
				{
					graphics.DrawString(desc + ((game.Length > 0) ? ("  —  " + game) : ""), font3, brush2, new RectangleF(num, 54f, Width - num - 12, 34f));
				}
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (timer != null)
				{
					timer.Dispose();
				}
				if (badge != null)
				{
					badge.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}
