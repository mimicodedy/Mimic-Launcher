using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public static class AchievementToasts
	{
		private static readonly HashSet<string> seen = new HashSet<string>();

		public static bool Enabled
		{
			get
			{
				return HubSettings.Get("raToasts") != "off";
			}
		}

		public static void Start()
		{
			Thread thread = new Thread(Loop);
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			Thread thread2 = thread;
			thread2.Start();
		}

		private static void Loop()
		{
			bool flag = false;
			DateTime dateTime = DateTime.UtcNow;
			while (true)
			{
				Thread.Sleep(15000);
				try
				{
					if (!Enabled || !RetroAch.Configured || !Playtime.AnyRunning())
					{
						flag = false;
						continue;
					}
					if (!flag)
					{
						dateTime = DateTime.UtcNow.AddMinutes(-1.0);
					}
					foreach (Dictionary<string, object> item2 in RetroAch.RecentUnlocks(30))
					{
						string item = Util.S(item2, "AchievementID") + "|" + Util.S(item2, "Date");
						DateTime result;
						if (seen.Add(item) && DateTime.TryParse(Util.S(item2, "Date"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out result) && flag && !(result < dateTime))
						{
							Show(Util.S(item2, "Title"), Util.S(item2, "Description"), Util.S(item2, "Points"), Util.S(item2, "BadgeURL"), Util.S(item2, "GameTitle"));
						}
					}
					flag = true;
				}
				catch (Exception ex)
				{
					if (!(ex is ApiException))
					{
						Store.Warn("Aviso de conquista: " + ex.Message);
					}
				}
			}
		}

		public static void Show(string title, string desc, string points, string badgeUrl, string game)
		{
			Image badge = null;
			try
			{
				string text = badgeUrl ?? "";
				if (Regex.IsMatch(text, "^/Badge/\\d+(_lock)?\\.png$"))
				{
					text = "https://media.retroachievements.org" + text;
				}
				if (text.StartsWith("https://media.retroachievements.org/") || text.StartsWith("https://retroachievements.org/"))
				{
					badge = Image.FromStream(new MemoryStream(Util.Http(text, 8000, 2097152, null)));
				}
			}
			catch
			{
			}
			Program.OnUi(() =>
			{
				new ToastForm(title, desc, points, game, badge).ShowToast();
			});
		}
	}
}
