using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ArcadeHub
{
	public static class SteamShortcuts
	{
		private class Node
		{
			public List<KeyValuePair<string, object>> Items = new List<KeyValuePair<string, object>>();
		}

		private static readonly string ListFile = Path.Combine(Store.Dir, "steam-shortcuts.json");

		private static readonly string ArtDir = Path.Combine(Store.Dir, "steam-art");

		private static readonly object gate = new object();

		public static bool Pending;

		public static string LastMessage = "";

		private static Node Read(BinaryReader r)
		{
			Node node = new Node();
			while (true)
			{
				byte b = r.ReadByte();
				if (b == 8)
				{
					break;
				}
				string key = CStr(r);
				switch (b)
				{
				case 0:
					node.Items.Add(new KeyValuePair<string, object>(key, Read(r)));
					break;
				case 1:
					node.Items.Add(new KeyValuePair<string, object>(key, CStr(r)));
					break;
				case 2:
					node.Items.Add(new KeyValuePair<string, object>(key, r.ReadInt32()));
					break;
				case 3:
					node.Items.Add(new KeyValuePair<string, object>(key, r.ReadSingle()));
					break;
				case 7:
					node.Items.Add(new KeyValuePair<string, object>(key, r.ReadUInt64()));
					break;
				default:
					throw new InvalidDataException("tipo desconhecido no shortcuts.vdf: " + b);
				}
			}
			return node;
		}

		private static string CStr(BinaryReader r)
		{
			List<byte> list = new List<byte>();
			byte item;
			while ((item = r.ReadByte()) != 0)
			{
				list.Add(item);
			}
			return Encoding.UTF8.GetString(list.ToArray());
		}

		private static void WStr(BinaryWriter w, string s)
		{
			w.Write(Encoding.UTF8.GetBytes(s ?? ""));
			w.Write((byte)0);
		}

		private static void Write(BinaryWriter w, Node n)
		{
			foreach (KeyValuePair<string, object> item in n.Items)
			{
				if (item.Value is Node)
				{
					w.Write((byte)0);
					WStr(w, item.Key);
					Write(w, (Node)item.Value);
				}
				else if (item.Value is string)
				{
					w.Write((byte)1);
					WStr(w, item.Key);
					WStr(w, (string)item.Value);
				}
				else if (item.Value is int)
				{
					w.Write((byte)2);
					WStr(w, item.Key);
					w.Write((int)item.Value);
				}
				else if (item.Value is float)
				{
					w.Write((byte)3);
					WStr(w, item.Key);
					w.Write((float)item.Value);
				}
				else if (item.Value is ulong)
				{
					w.Write((byte)7);
					WStr(w, item.Key);
					w.Write((ulong)item.Value);
				}
			}
			w.Write((byte)8);
		}

		private static object Get(Node n, string key)
		{
			foreach (KeyValuePair<string, object> item in n.Items)
			{
				if (item.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
				{
					return item.Value;
				}
			}
			return null;
		}

		public static bool SteamRunning()
		{
			return Process.GetProcessesByName("steam").Length > 0;
		}

		public static string UserConfig()
		{
			string text = PcGames.SteamPath();
			if (text.Length == 0)
			{
				return "";
			}
			string text2 = Path.Combine(text, "userdata");
			if (!Directory.Exists(text2))
			{
				return "";
			}
			try
			{
				string path = Path.Combine(text, "config\\loginusers.vdf");
				if (File.Exists(path))
				{
					string input = File.ReadAllText(path);
					foreach (Match item in Regex.Matches(input, "\"(\\d{17})\"\\s*\\{([^}]*)\\}"))
					{
						if (Regex.IsMatch(item.Groups[2].Value, "\"MostRecent\"\\s+\"1\"", RegexOptions.IgnoreCase))
						{
							string path2 = (ulong.Parse(item.Groups[1].Value) - 76561197960265728L).ToString();
							string result = Path.Combine(text2, path2, "config");
							if (Directory.Exists(Path.Combine(text2, path2)))
							{
								return result;
							}
						}
					}
				}
			}
			catch
			{
			}
			DirectoryInfo directoryInfo = (from d in new DirectoryInfo(text2).GetDirectories()
				where Regex.IsMatch(d.Name, "^\\d+$") && d.Name != "0"
				orderby d.LastWriteTimeUtc descending
				select d).FirstOrDefault();
			if (directoryInfo != null)
			{
				return Path.Combine(directoryInfo.FullName, "config");
			}
			return "";
		}

		private static uint AppId(string exe, string name)
		{
			return Crc32(Encoding.UTF8.GetBytes(exe + name)) | 0x80000000u;
		}

		private static uint Crc32(byte[] d)
		{
			uint num = uint.MaxValue;
			foreach (byte b in d)
			{
				num ^= b;
				for (int j = 0; j < 8; j++)
				{
					num = (((num & 1) != 0) ? (0xEDB88320u ^ (num >> 1)) : (num >> 1));
				}
			}
			return ~num;
		}

		private static Dictionary<string, object> List()
		{
			return Util.ReadJsonObject(ListFile);
		}

		public static object Status()
		{
			string text = UserConfig();
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("steam", PcGames.SteamPath().Length > 0);
			dictionary.Add("account", text.Length > 0);
			dictionary.Add("running", SteamRunning());
			dictionary.Add("pending", Pending);
			dictionary.Add("items", List().Keys.ToList());
			dictionary.Add("message", LastMessage);
			return dictionary;
		}

		public static object Add(string gameId, string title, byte[] art)
		{
			if (!Util.ValidId(gameId) || !Regex.IsMatch(gameId, "^[A-Za-z0-9_\\-]{1,120}$"))
			{
				throw new ApiException("Este jogo não pode ser aberto por atalho.", 400);
			}
			if (PcGames.SteamPath().Length == 0)
			{
				throw new ApiException("A Steam não está instalada neste PC.", 400);
			}
			lock (gate)
			{
				Dictionary<string, object> dictionary = List();
				string text = "";
				if (art != null && art.Length > 0 && art.Length < 12582912)
				{
					Directory.CreateDirectory(ArtDir);
					text = Path.Combine(ArtDir, gameId + ((art.Length > 3 && art[0] == 137 && art[1] == 80) ? ".png" : ".jpg"));
					File.WriteAllBytes(text, art);
				}
				dictionary[gameId] = new Dictionary<string, object>
				{
					{
						"title",
						((title ?? "").Trim().Length > 0) ? title.Trim() : gameId
					},
					{ "art", text }
				};
				Util.AtomicWrite(ListFile, Store.Json().Serialize(dictionary));
			}
			return Sync();
		}

		public static object Remove(string gameId)
		{
			lock (gate)
			{
				Dictionary<string, object> dictionary = List();
				dictionary.Remove(gameId ?? "");
				Util.AtomicWrite(ListFile, Store.Json().Serialize(dictionary));
			}
			return Sync();
		}

		public static object Sync()
		{
			lock (gate)
			{
				string text = UserConfig();
				if (text.Length == 0)
				{
					LastMessage = "Não achei a conta da Steam neste PC (abra a Steam e entre na conta uma vez).";
					return Status();
				}
				if (SteamRunning())
				{
					Pending = true;
					LastMessage = "Feche a Steam para eu atualizar os atalhos; faço isso sozinho assim que ela fechar.";
					return Status();
				}
				Dictionary<string, object> dictionary = List();
				string text2 = Path.Combine(text, "shortcuts.vdf");
				if (File.Exists(text2))
				{
					string text3 = Path.Combine(Store.Dir, "steam-backup");
					Directory.CreateDirectory(text3);
					File.Copy(text2, Path.Combine(text3, "shortcuts-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".vdf"), true);
					foreach (FileInfo item in (from x in new DirectoryInfo(text3).GetFiles("shortcuts-*.vdf")
						orderby x.Name descending
						select x).Skip(5))
					{
						try
						{
							item.Delete();
						}
						catch
						{
						}
					}
				}
				SyncTo(text, dictionary, Application.ExecutablePath);
				Pending = false;
				LastMessage = ((dictionary.Count == 0) ? "Nenhum jogo do mimic na Steam." : (dictionary.Count + " jogo(s) do mimic na Steam. Abra a Steam para ver na biblioteca."));
				Store.Info("Steam: atalhos sincronizados (" + dictionary.Count + ").");
				return Status();
			}
		}

		public static void SyncTo(string cfg, Dictionary<string, object> mine, string exe)
		{
			string text = Path.Combine(cfg, "shortcuts.vdf");
			new Node();
			Node node = new Node();
			if (File.Exists(text) && new FileInfo(text).Length > 0)
			{
				using (BinaryReader binaryReader = new BinaryReader(File.OpenRead(text)))
				{
					if (binaryReader.ReadByte() != 0 || CStr(binaryReader).ToLowerInvariant() != "shortcuts")
					{
						throw new ApiException("O shortcuts.vdf da Steam tem um formato que não reconheço; não vou mexer.", 400);
					}
					node = Read(binaryReader);
				}
			}
			string quoted = "\"" + exe + "\"";
			// atalhos do mimic: os que abrem este programa, e também os antigos (ArcadeHub.exe na pasta ArcadeHubApp, de antes do nome mimic),
			// para que a troca de nome substitua os atalhos em vez de duplicar
			Func<Node, bool> ours = (Node n) =>
			{
				string e = ((Get(n, "Exe") ?? Get(n, "exe")) as string) ?? "";
				return e.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0
					|| e.TrimEnd('"').EndsWith("\\ArcadeHub.exe", StringComparison.OrdinalIgnoreCase)
					|| e.TrimEnd('"').EndsWith("\\mimic.exe", StringComparison.OrdinalIgnoreCase);
			};
			List<Node> list = (from kv in node.Items
				select kv.Value as Node into n
				where n != null && !ours(n)
				select n).ToList();
			HashSet<uint> source = new HashSet<uint>(from kv in node.Items
				select kv.Value as Node into n
				where n != null && ours(n) && Get(n, "appid") is int
				select (uint)(int)Get(n, "appid"));
			string text2 = Path.Combine(cfg, "grid");
			Directory.CreateDirectory(text2);
			foreach (KeyValuePair<string, object> item in mine)
			{
				Dictionary<string, object> d = Util.Dict(item.Value);
				string text3 = Util.S(d, "title");
				string text4 = Util.S(d, "art");
				uint num = AppId(quoted, text3);
				Node node2 = new Node();
				node2.Items.Add(new KeyValuePair<string, object>("appid", (int)num));
				node2.Items.Add(new KeyValuePair<string, object>("AppName", text3));
				node2.Items.Add(new KeyValuePair<string, object>("Exe", quoted));
				node2.Items.Add(new KeyValuePair<string, object>("StartDir", "\"" + Path.GetDirectoryName(exe) + "\\\""));
				node2.Items.Add(new KeyValuePair<string, object>("icon", File.Exists(text4) ? text4 : exe));
				node2.Items.Add(new KeyValuePair<string, object>("ShortcutPath", ""));
				node2.Items.Add(new KeyValuePair<string, object>("LaunchOptions", "--launch " + item.Key));
				node2.Items.Add(new KeyValuePair<string, object>("IsHidden", 0));
				node2.Items.Add(new KeyValuePair<string, object>("AllowDesktopConfig", 1));
				node2.Items.Add(new KeyValuePair<string, object>("AllowOverlay", 1));
				node2.Items.Add(new KeyValuePair<string, object>("OpenVR", 0));
				node2.Items.Add(new KeyValuePair<string, object>("Devkit", 0));
				node2.Items.Add(new KeyValuePair<string, object>("DevkitGameID", ""));
				node2.Items.Add(new KeyValuePair<string, object>("DevkitOverrideAppID", 0));
				node2.Items.Add(new KeyValuePair<string, object>("LastPlayTime", 0));
				node2.Items.Add(new KeyValuePair<string, object>("FlatpakAppID", ""));
				Node node3 = new Node();
				node3.Items.Add(new KeyValuePair<string, object>("0", "Arcade Hub"));
				node2.Items.Add(new KeyValuePair<string, object>("tags", node3));
				list.Add(node2);
				if (!File.Exists(text4))
				{
					continue;
				}
				string extension = Path.GetExtension(text4);
				string[] array = new string[3] { "p", "", "_hero" };
				foreach (string text5 in array)
				{
					string text6 = Path.Combine(text2, num + text5 + extension);
					if (!File.Exists(text6) || File.GetLastWriteTimeUtc(text6) < File.GetLastWriteTimeUtc(text4))
					{
						File.Copy(text4, text6, true);
					}
				}
			}
			HashSet<uint> newIds = new HashSet<uint>(mine.Select((KeyValuePair<string, object> kv) => AppId(quoted, Util.S(Util.Dict(kv.Value), "title"))));
			foreach (uint item2 in source.Where((uint x) => !newIds.Contains(x)))
			{
				string[] array2 = new string[4] { "p", "", "_hero", "_logo" };
				foreach (string text7 in array2)
				{
					string[] array3 = new string[2] { ".png", ".jpg" };
					foreach (string text8 in array3)
					{
						try
						{
							string path = Path.Combine(text2, item2 + text7 + text8);
							if (File.Exists(path))
							{
								File.Delete(path);
							}
						}
						catch
						{
						}
					}
				}
			}
			Node node4 = new Node();
			for (int num5 = 0; num5 < list.Count; num5++)
			{
				node4.Items.Add(new KeyValuePair<string, object>(num5.ToString(), list[num5]));
			}
			string text9 = text + ".arcadehub-tmp";
			using (BinaryWriter binaryWriter = new BinaryWriter(File.Create(text9)))
			{
				binaryWriter.Write((byte)0);
				WStr(binaryWriter, "shortcuts");
				Write(binaryWriter, node4);
				binaryWriter.Write((byte)8);
			}
			if (File.Exists(text))
			{
				File.Replace(text9, text, null);
			}
			else
			{
				File.Move(text9, text);
			}
		}

		public static List<string[]> ReadEntries(string file)
		{
			List<string[]> list = new List<string[]>();
			using (BinaryReader binaryReader = new BinaryReader(File.OpenRead(file)))
			{
				if (binaryReader.ReadByte() != 0 || CStr(binaryReader).ToLowerInvariant() != "shortcuts")
				{
					throw new InvalidDataException("formato desconhecido");
				}
				foreach (KeyValuePair<string, object> item in Read(binaryReader).Items)
				{
					Node node = item.Value as Node;
					if (node != null)
					{
						object obj = Get(node, "appid");
						list.Add(new string[4]
						{
							(Get(node, "AppName") ?? Get(node, "appname") ?? "").ToString(),
							(Get(node, "Exe") ?? Get(node, "exe") ?? "").ToString(),
							(Get(node, "LaunchOptions") ?? "").ToString(),
							(obj == null) ? "" : ((uint)(int)obj).ToString()
						});
					}
				}
				return list;
			}
		}

		public static void StartWatcher()
		{
			Thread thread = new Thread(() =>
			{
				Thread.Sleep(20000);
				try
				{
					if (List().Count > 0 && !SteamRunning())
					{
						Sync();
					}
				}
				catch (Exception ex)
				{
					Store.Warn("Steam: " + ex.Message);
				}
				while (true)
				{
					Thread.Sleep(60000);
					try
					{
						if (Pending && !SteamRunning())
						{
							Sync();
							if (!Pending)
							{
								Notices.Add("Steam atualizada", LastMessage, "steam");
							}
						}
					}
					catch (Exception ex2)
					{
						Store.Warn("Steam: " + ex2.Message);
					}
				}
			});
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			Thread thread2 = thread;
			thread2.Start();
		}
	}
}
