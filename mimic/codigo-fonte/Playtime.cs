using System.Text;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace ArcadeHub
{
	public static class Playtime
	{
		private static readonly object gate = new object();

		private static readonly string FilePath = Path.Combine(Store.Dir, "playtime.json");

		private static Dictionary<string, object> data;

		private static readonly Dictionary<string, DateTime> running = new Dictionary<string, DateTime>();

		private static readonly Dictionary<string, string> runningTitles = new Dictionary<string, string>();

		private static readonly HashSet<string> launcherNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"steam", "steamwebhelper", "epicgameslauncher", "epicwebhelper", "galaxyclient", "galaxyclient helper", "arcadehub", "unitycrashhandler64", "unitycrashhandler32", "crashreportclient",
			"explorer", "cmd", "conhost"
		};

		public static bool AnyRunning()
		{
			lock (gate)
			{
				return running.Count > 0;
			}
		}

		public static bool IsRunning(string gameId)
		{
			lock (gate)
			{
				return running.ContainsKey(gameId ?? "");
			}
		}

		public static List<string> RunningTitles()
		{
			lock (gate)
			{
				return running.OrderBy((KeyValuePair<string, DateTime> kv) => kv.Value).Select((KeyValuePair<string, DateTime> kv) =>
				{
					string value;
					return (!runningTitles.TryGetValue(kv.Key, out value) || value.Length <= 0) ? kv.Key : value;
				}).ToList();
			}
		}

		// Jogo aberto mais recentemente (para associar screenshots ao jogo certo).
		public static string LastRunningId()
		{
			lock (gate)
			{
				return running.OrderByDescending((KeyValuePair<string, DateTime> kv) => kv.Value).Select((KeyValuePair<string, DateTime> kv) => kv.Key).FirstOrDefault() ?? "";
			}
		}

		public static double SecondsOf(string gameId)
		{
			lock (gate)
			{
				Dictionary<string, object> dictionary = Data();
				object value;
				if (!dictionary.TryGetValue(gameId, out value))
				{
					return 0.0;
				}
				double result = 0.0;
				double.TryParse(Util.S(Util.Dict(value), "seconds"), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
				return result;
			}
		}

		private static Dictionary<string, object> Data()
		{
			if (data == null)
			{
				data = Util.ReadJsonObject(FilePath);
			}
			return data;
		}

		public static void Track(string gameId, string title, Process process, string exePath, string folder)
		{
			if (!Util.ValidId(gameId))
			{
				return;
			}
			lock (gate)
			{
				if (running.ContainsKey(gameId))
				{
					return;
				}
				running[gameId] = DateTime.UtcNow;
				runningTitles[gameId] = title ?? "";
			}
			GameSession.Begin(gameId, title);
			Process own = null;
			try
			{
				if (process != null)
				{
					own = Process.GetProcessById(process.Id);
				}
			}
			catch
			{
				own = null;
			}
			Thread thread = new Thread(() =>
			{
				Monitor(gameId, title ?? "", own, exePath ?? "", folder ?? "");
			});
			thread.IsBackground = true;
			thread.Start();
		}

		private static void Monitor(string gameId, string title, Process p, string exePath, string folder)
		{
			DateTime utcNow = DateTime.UtcNow;
			HashSet<int> hashSet = new HashSet<int>();
			try
			{
				Process[] processes = Process.GetProcesses();
				foreach (Process process in processes)
				{
					hashSet.Add(process.Id);
					process.Dispose();
				}
			}
			catch
			{
			}
			try
			{
				if (p == null && folder.Length > 0)
				{
					p = FindIn(folder, hashSet, 120);
				}
				if (p == null)
				{
					return;
				}
				GameSession.SetProcess(gameId, p.Id);
				WaitExit(p);
				if ((DateTime.UtcNow - utcNow).TotalSeconds < 20.0)
				{
					string text;
					if (folder.Length > 0)
					{
						text = folder;
					}
					else
					{
						text = ((exePath.Length > 0) ? Path.GetDirectoryName(exePath) : "");
					}
					Process process2 = ((text.Length > 0) ? FindIn(text, hashSet, 15) : null);
					if (process2 != null)
					{
						GameSession.SetProcess(gameId, process2.Id);
						WaitExit(process2);
					}
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
			finally
			{
				double totalSeconds = (DateTime.UtcNow - utcNow).TotalSeconds;
				lock (gate)
				{
					running.Remove(gameId);
					runningTitles.Remove(gameId);
					if (totalSeconds >= 10.0)
					{
						Add(gameId, title, totalSeconds, utcNow);
					}
					double secCopy = totalSeconds;
					string idCopy = gameId;
					ThreadPool.QueueUserWorkItem((object param0) =>
					{
						SaveBackups.AfterSession(idCopy, secCopy);
					});
				}
				GameSession.End(gameId, totalSeconds);
			}
		}

		private static void WaitExit(Process p)
		{
			try
			{
				while (!p.WaitForExit(5000))
				{
				}
			}
			catch
			{
			}
			try
			{
				p.Dispose();
			}
			catch
			{
			}
		}

		[System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
		[System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
		[System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);

		// Caminho do executável de um processo. Funciona também com jogos que rodam como administrador ou com
		// anti-cheat (onde Process.MainModule é recusado): pede só a permissão mínima de consulta.
		private static string ImagePath(int pid)
		{
			IntPtr h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
			if (h == IntPtr.Zero) return "";
			try { StringBuilder sb = new StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : ""; }
			finally { CloseHandle(h); }
		}

		private static Process FindIn(string folder, HashSet<int> before, int timeoutSeconds)
		{
			string value;
			try
			{
				value = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
			}
			catch
			{
				return null;
			}
			DateTime dateTime = DateTime.UtcNow.AddSeconds(timeoutSeconds), firstSeen = DateTime.MinValue;
			while (DateTime.UtcNow < dateTime)
			{
				Process[] array;
				try
				{
					array = Process.GetProcesses();
				}
				catch
				{
					array = new Process[0];
				}
				// entre os processos novos da pasta do jogo, prefere o que tem janela (o jogo em si, não um
				// atualizador ou o "crash handler"); sem janela ainda, espera até 10 s antes de aceitar o que achou
				Process process = null; bool withWindow = false;
				Process[] array2 = array;
				foreach (Process process2 in array2)
				{
					if (!withWindow && !before.Contains(process2.Id) && !launcherNames.Contains(process2.ProcessName))
					{
						try
						{
							string fileName = ImagePath(process2.Id);
							if (fileName.StartsWith(value, StringComparison.OrdinalIgnoreCase))
							{
								bool w = false; try { w = process2.MainWindowHandle != IntPtr.Zero; } catch { }
								if (process == null || w) { if (process != null) process.Dispose(); process = process2; withWindow = w; continue; }
							}
						}
						catch
						{
						}
					}
					process2.Dispose();
				}
				if (process != null)
				{
					if (withWindow) return process;
					if (firstSeen == DateTime.MinValue) firstSeen = DateTime.UtcNow;
					if ((DateTime.UtcNow - firstSeen).TotalSeconds >= 10) return process;
					process.Dispose();
				}
				Thread.Sleep(2000);
			}
			return null;
		}

		private static void Add(string gameId, string title, double seconds, DateTime startUtc)
		{
			Dictionary<string, object> dictionary = Data();
			Dictionary<string, object> dictionary2 = (dictionary.ContainsKey(gameId) ? Util.Dict(dictionary[gameId]) : new Dictionary<string, object>());
			double result = 0.0;
			double.TryParse(Util.S(dictionary2, "seconds"), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
			int result2 = 0;
			int.TryParse(Util.S(dictionary2, "sessions"), out result2);
			dictionary2["seconds"] = Math.Round(result + seconds);
			dictionary2["sessions"] = result2 + 1;
			dictionary2["lastPlayed"] = startUtc.ToString("o");
			dictionary2["lastSession"] = Math.Round(seconds);
			if (title.Length > 0)
			{
				dictionary2["title"] = ((title.Length > 200) ? title.Substring(0, 200) : title);
			}
			dictionary[gameId] = dictionary2;
			try
			{
				Util.AtomicWrite(FilePath, Store.Json().Serialize(dictionary));
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
			// pontos da Loja pelo tempo REAL desta sessão (medido aqui, não lido do arquivo); fora deste lock
			System.Threading.ThreadPool.QueueUserWorkItem(delegate { Wallet.OnSession(gameId, title, seconds); });
		}

		public static object Snapshot()
		{
			lock (gate)
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("stats", Data());
				dictionary.Add("running", running.Keys.ToList());
				return dictionary;
			}
		}

		public static void Reset(string gameId)
		{
			lock (gate)
			{
				if (Data().Remove(gameId))
				{
					Util.AtomicWrite(FilePath, Store.Json().Serialize(Data()));
				}
			}
		}
	}
}
