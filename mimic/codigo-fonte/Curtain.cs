using System;
using System.Drawing;
using System.Windows.Forms;

namespace ArcadeHub
{
	public class Curtain : Form
	{
		private readonly Timer timer = new Timer();

		private DateTime start;

		private int hold;

		private int dur;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 134742184;
				return createParams;
			}
		}

		protected override bool ShowWithoutActivation
		{
			get
			{
				return true;
			}
		}

		private Curtain(Rectangle bounds)
		{
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			TopMost = true;
			StartPosition = FormStartPosition.Manual;
			BackColor = Color.Black;
			Bounds = bounds;
			Opacity = 1.0;
			this.timer.Interval = 15;
			Timer timer = this.timer;
			EventHandler value = (object param0, EventArgs param1) =>
			{
				double num = (DateTime.UtcNow - start).TotalMilliseconds - (double)hold;
				if (!(num < 0.0))
				{
					double num2 = Math.Min(1.0, num / (double)dur);
					double num3 = 1.0 - (1.0 - num2) * (1.0 - num2) * (1.0 - num2);
					if (num2 >= 1.0)
					{
						this.timer.Stop();
						Close();
						Dispose();
					}
					else
					{
						Opacity = 1.0 - num3;
					}
				}
			};
			timer.Tick += value;
		}

		public static Curtain Cover(Rectangle bounds)
		{
			Curtain curtain = new Curtain(bounds);
			curtain.Show();
			curtain.Refresh();
			return curtain;
		}

		public void Reveal(int holdMs, int ms)
		{
			hold = holdMs;
			dur = Math.Max(1, ms);
			start = DateTime.UtcNow;
			timer.Start();
		}
	}
}
