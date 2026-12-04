using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace ArcadeHub
{
	public static class AutoUpdater
	{
		private static int started;

		public static DateTime LastCheck = DateTime.MinValue;

		public static List<string> LastInstalled = new List<string>();

		public static string LastError = "";

		public static DateTime LastEmuCheck = DateTime.MinValue;

		public static int CoreUpdates;

		public static int EmuUpdatesCount;

		public static List<string> EmuNames = new List<string>();

		public static bool Enabled
		{
			get
			{
				return HubSettings.Get("autoUpdatePorts") != "off";
			}
		}

		public static void Start()
		{
			if (Interlocked.Exchange(ref started, 1) != 1)
			{
				Thread thread = new Thread(Loop);
				thread.IsBackground = true;
				thread.Priority = ThreadPriority.BelowNormal;
				thread.Name = "AutoUpdater";
				Thread thread2 = thread;
				thread2.Start();
			}
		}

		private static void Loop()
		{
			Thread.Sleep(TimeSpan.FromSeconds(90.0));
			while (true)
			{
				try
				{
					RunOnce();
				}
				catch (Exception ex)
				{
					LastError = ex.Message;
					Store.Warn("Atualização automática: " + ex.Message);
				}
				Thread.Sleep(TimeSpan.FromMinutes(20.0));
			}
		}

		private static void EmuOnce()
		{
			if ((DateTime.UtcNow - LastEmuCheck).TotalHours < 24.0 || Playtime.AnyRunning())
			{
				return;
			}
			Util.NetFailed = false;
			List<Dictionary<string, object>> source;
			try
			{
				source = EmuUpdates.Cores(false);
			}
			catch (Exception ex)
			{
				source = new List<Dictionary<string, object>>();
				Store.Warn("Núcleos: " + ex.Message);
			}
			List<Dictionary<string, object>> source2 = EmuUpdates.Emulators();
			LastEmuCheck = DateTime.UtcNow;
			CoreUpdates = Enumerable.Count(source, (Dictionary<string, object> c) => Util.B(c, "update"));
			EmuNames = (from e in source2
				where Util.S(e, "status") == "update"
				select Util.S(e, "name") + " " + Util.S(e, "latest")).ToList();
			EmuUpdatesCount = EmuNames.Count;
			if (CoreUpdates <= 0 || !(HubSettings.Get("autoUpdateCores") != "off") || EmuUpdates.RetroArchRunning())
			{
				return;
			}
			try
			{
				EmuUpdates.StartCoreUpdate(null, 7);
			}
			catch
			{
			}
		}

		private static void RunOnce()
		{
			RemoteCatalog.Get();
			try
			{
				PortWatch.Check();
			}
			catch (Exception ex)
			{
				Store.Warn("Avise-me: " + ex.Message);
			}
			try
			{
				Updater.AutoTick();
			}
			catch (Exception ex2)
			{
				Store.Warn("Atualização do mimic: " + ex2.Message);
			}
			try
			{
				EmuOnce();
			}
			catch (Exception ex3)
			{
				Store.Warn("Atualização de emuladores: " + ex3.Message);
			}
			if ((DateTime.UtcNow - LastCheck).TotalHours < 2.0 || Playtime.AnyRunning())
			{
				return;
			}
			Util.NetFailed = false;
			List<string> list = new List<string>();
			foreach (Dictionary<string, object> item in from x in Util.List(Util.Dict(PortManager.CheckUpdates())["updates"])
				select Util.Dict(x))
			{
				if (Util.B(item, "update"))
				{
					list.Add(Util.S(item, "id"));
				}
			}
			LastCheck = DateTime.UtcNow;
			LastError = "";
			if (!Enabled || list.Count == 0)
			{
				return;
			}
			List<string> list2 = new List<string>();
			foreach (string item2 in list)
			{
				if (!Playtime.AnyRunning())
				{
					try
					{
						PortManager.StartInstall(item2, false, null);
						list2.Add(item2);
					}
					catch (Exception ex4)
					{
						Store.Warn("Atualização automática de " + item2 + ": " + ex4.Message);
					}
					continue;
				}
				break;
			}
			if (list2.Count > 0)
			{
				LastInstalled = list2;
				Store.Warn("Atualização automática iniciada: " + string.Join(", ", list2));
			}
		}

		public static object Status()
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("enabled", Enabled);
			dictionary.Add("lastCheck", (LastCheck == DateTime.MinValue) ? "" : LastCheck.ToString("o"));
			dictionary.Add("installed", LastInstalled);
			dictionary.Add("error", LastError);
			dictionary.Add("catalogVersion", RemoteCatalog.Version);
			dictionary.Add("catalogError", RemoteCatalog.Error ?? "");
			dictionary.Add("coreUpdates", CoreUpdates);
			dictionary.Add("emuUpdates", EmuNames);
			dictionary.Add("coreJob", EmuUpdates.JobState);
			dictionary.Add("coreJobMessage", EmuUpdates.JobMessage);
			return dictionary;
		}
	}
}
