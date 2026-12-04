using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public static class RemoteCatalog
	{
		private const string Url = "https://recomplauncher.com/pc-catalog.json";

		private static readonly object gate = new object();

		private static readonly string CacheFile = Path.Combine(Store.Dir, "ports-cache", "pc-catalog.json");

		private static List<PortDef> items = new List<PortDef>();

		private static DateTime loadedUtc = DateTime.MinValue;

		private static DateTime fileStamp = DateTime.MinValue;

		public static int Version;

		public static string Error = "";

		private static readonly Dictionary<string, string> originMap = new Dictionary<string, string>
		{
			{ "gc", "gamecube" },
			{ "ds", "nds" },
			{ "dc", "dreamcast" },
			{ "s32x", "sega32x" },
			{ "gb", "gameboy" },
			{ "pc", "pcport" }
		};

		private static bool refreshing;

		private static DateTime lastAttempt = DateTime.MinValue;

		public static bool Loading
		{
			get
			{
				return refreshing;
			}
		}

		public static List<PortDef> Get()
		{
			lock (gate)
			{
				bool stale = !File.Exists(CacheFile) || (DateTime.UtcNow - File.GetLastWriteTimeUtc(CacheFile)).TotalHours >= 6.0;
				bool flag = File.Exists(CacheFile) && File.GetLastWriteTimeUtc(CacheFile) != fileStamp;
				if ((stale || flag) && !refreshing)
				{
					refreshing = true;
					Thread thread = new Thread(() =>
					{
						try
						{
							if (!stale)
							{
								lock (gate)
								{
									Load();
									return;
								}
							}
							Refresh();
						}
						catch (Exception ex)
						{
							Store.Warn("Catálogo completo: " + ex.Message);
						}
						finally
						{
							lock (gate)
							{
								refreshing = false;
							}
						}
					}, 67108864);
					thread.IsBackground = true;
					thread.Start();
				}
				return items;
			}
		}

		private static List<PortDef> Load()
		{
			if (!File.Exists(CacheFile))
			{
				return items;
			}
			DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(CacheFile);
			if (lastWriteTimeUtc == fileStamp && items.Count > 0)
			{
				return items;
			}
			try
			{
				items = Parse(File.ReadAllText(CacheFile, Encoding.UTF8));
				fileStamp = lastWriteTimeUtc;
				loadedUtc = DateTime.UtcNow;
				Version++;
			}
			catch (Exception ex)
			{
				Store.Warn("Catálogo completo inválido: " + ex.Message);
			}
			return items;
		}

		private static void Refresh()
		{
			if ((DateTime.UtcNow - lastAttempt).TotalMinutes < 2.0)
			{
				return;
			}
			lastAttempt = DateTime.UtcNow;
			try
			{
				byte[] bytes = Util.Http("https://recomplauncher.com/pc-catalog.json", 60000, 41943040, new Dictionary<string, string> { { "User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ArcadeHub/" + HubInfo.Version } });
				Directory.CreateDirectory(Path.GetDirectoryName(CacheFile));
				string text = CacheFile + ".tmp";
				File.WriteAllBytes(text, bytes);
				if (File.Exists(CacheFile))
				{
					File.Delete(CacheFile);
				}
				File.Move(text, CacheFile);
				Error = "";
			}
			catch (Exception ex)
			{
				Error = "Não consegui atualizar o catálogo completo agora (" + ex.Message + "). Usando a cópia salva.";
				Store.Warn("Catálogo completo: " + ex.Message);
				if (File.Exists(CacheFile))
				{
					File.SetLastWriteTimeUtc(CacheFile, DateTime.UtcNow.AddHours(-5.0));
				}
			}
			lock (gate)
			{
				Load();
			}
		}

		private static string Str(object o)
		{
			if (o == null)
			{
				return "";
			}
			if (o is string)
			{
				return (string)o;
			}
			List<object> list = Util.List(o);
			if (list.Count > 0)
			{
				return string.Join("\n", list.Select((object x) => (!(x is Dictionary<string, object>)) ? (x ?? "").ToString() : string.Join(" ", ((Dictionary<string, object>)x).Values.Select((object v) => (v ?? "").ToString()))));
			}
			return o.ToString();
		}

		private static List<PortDef> Parse(string json)
		{
			Dictionary<string, object> dictionary = Util.Dict(Util.ParseJson(json));
			Dictionary<string, string> dictionary2 = new Dictionary<string, string>();
			foreach (object item in Util.List(dictionary.ContainsKey("origins") ? dictionary["origins"] : null))
			{
				dictionary2[Util.S(Util.Dict(item), "id")] = Util.S(Util.Dict(item), "name");
			}
			HashSet<string> hashSet = new HashSet<string>(from d in Util.List(dictionary.ContainsKey("developers") ? dictionary["developers"] : null)
				select Util.Dict(d) into d
				where Util.B(d, "verified")
				select Util.S(d, "slug"), StringComparer.OrdinalIgnoreCase);
			List<PortDef> list = new List<PortDef>();
			foreach (object item2 in Util.List(dictionary.ContainsKey("apps") ? dictionary["apps"] : null))
			{
				Dictionary<string, object> dictionary3 = Util.Dict(item2);
				List<object> source = Util.List(dictionary3.ContainsKey("systems") ? dictionary3["systems"] : null);
				if (!source.Any((object s) => (s ?? "").ToString() == "windows"))
				{
					continue;
				}
				string text = Util.S(dictionary3, "id");
				string text2 = Util.S(dictionary3, "repo");
				if (!Regex.IsMatch(text, "^[a-z0-9][a-z0-9\\-]{0,79}$") || !Regex.IsMatch(text2, "^[A-Za-z0-9_.\\-]{1,60}/[A-Za-z0-9_.\\-]{1,100}$"))
				{
					continue;
				}
				string text3 = Util.S(dictionary3, "origin");
				string value;
				if (!originMap.TryGetValue(text3, out value))
				{
					value = text3;
				}
				PortDef portDef = new PortDef();
				portDef.id = text;
				portDef.repo = text2;
				portDef.name = Util.S(dictionary3, "name");
				portDef.game = Util.S(dictionary3, "game");
				portDef.system = value;
				portDef.origin = text3;
				portDef.originName = (dictionary2.ContainsKey(text3) ? dictionary2[text3] : text3);
				portDef.needs = ((Util.S(dictionary3, "needs").Length > 0) ? Util.S(dictionary3, "needs") : "A sua própria cópia do jogo original.");
				portDef.setup = "self";
				portDef.remote = true;
				portDef.assetPattern = Util.S(Util.Dict(dictionary3.ContainsKey("assets") ? dictionary3["assets"] : null), "windows");
				portDef.cover = Util.S(dictionary3, "cover");
				portDef.hero = Util.S(dictionary3, "hero");
				portDef.logo = Util.S(dictionary3, "logo");
				portDef.icon = Util.S(dictionary3, "icon");
				portDef.blurb = Util.S(dictionary3, "blurb");
				portDef.description = Util.S(dictionary3, "description");
				portDef.about = Str(dictionary3.ContainsKey("about") ? dictionary3["about"] : null);
				portDef.version = Util.S(dictionary3, "version");
				portDef.size = Util.S(dictionary3, "size");
				portDef.genre = Str(dictionary3.ContainsKey("genre") ? dictionary3["genre"] : null);
				portDef.players = Util.S(dictionary3, "players");
				portDef.released = Util.S(dictionary3, "released");
				portDef.updated = Util.S(dictionary3, "released_at");
				portDef.added = Util.S(dictionary3, "added");
				portDef.first = Util.S(dictionary3, "first");
				long result;
				long.TryParse(Util.S(dictionary3, "stars"), out result);
				portDef.stars = result;
				long.TryParse(Util.S(dictionary3, "downloads"), out result);
				portDef.downloads = result;
				portDef.tags = (from t in Util.List(dictionary3.ContainsKey("tags") ? dictionary3["tags"] : null)
					select (t ?? "").ToString() into t
					where t.Length > 0
					select t).Take(12).ToArray();
				Dictionary<string, object> dictionary4 = Util.Dict(dictionary3.ContainsKey("ai") ? dictionary3["ai"] : null);
				portDef.ai = dictionary4.Count > 0;
				portDef.aiNote = (portDef.ai ? ("Feito com ajuda de IA (" + string.Join(", ", Util.List(dictionary4.ContainsKey("uses") ? dictionary4["uses"] : null).Select((object u) =>
				{
					string result3 = ((!((u ?? "").ToString() == "code")) ? ((!((u ?? "").ToString() == "art")) ? "texto" : "arte") : "código");
					return result3;
				})) + ")") : "");
				portDef.devVerified = Util.S(dictionary3, "dev").Length > 0 && hashSet.Contains(Util.S(dictionary3, "dev"));
				portDef.soon = Util.B(dictionary3, "soon");
				portDef.archived = Util.B(dictionary3, "archived");
				portDef.status = Util.S(dictionary3, "status");
				portDef.installer = Util.B(dictionary3, "installer");
				portDef.gitlab = Util.S(dictionary3, "host").Length > 0;
				portDef.setupRequired = Util.B(dictionary3, "setup_required");
				portDef.setupSteps = Str(dictionary3.ContainsKey("setup_steps") ? dictionary3["setup_steps"] : null);
				if (dictionary3.ContainsKey("boot") && dictionary3["boot"] is Dictionary<string, object>)
				{
					Dictionary<string, object> dictionary5 = Util.Dict(dictionary3["boot"]);
					Dictionary<string, object> dictionary6 = Util.Dict(dictionary5.ContainsKey("files") ? dictionary5["files"] : null);
					portDef.bootHow = Util.S(dictionary6, "how");
					portDef.bootFolder = Util.S(dictionary6, "folder");
					portDef.bootFlag = Util.S(dictionary6, "flag");
					portDef.bootEnv = Util.S(dictionary6, "env");
					portDef.bootWhat = Util.S(dictionary6, "what");
					portDef.bootAccepts = Util.S(dictionary6, "accepts");
					portDef.bootRegion = Util.S(dictionary6, "region");
					portDef.bootN64Id = Util.S(dictionary6, "n64_id");
					portDef.bootExtract = Util.S(dictionary6, "extract");
					int result2;
					if (int.TryParse(Util.S(dictionary6, "n64_rev"), out result2))
					{
						portDef.bootN64Rev = result2;
					}
					portDef.bootContains = (from x in Util.List(dictionary6.ContainsKey("contains") ? dictionary6["contains"] : null)
						select (x ?? "").ToString() into x
						where x.Length > 0 && x.Length < 200
						select x).ToArray();
					portDef.bootStart = Util.S(dictionary5, "start");
					portDef.bootStartIs = Util.S(dictionary5, "start_is");
					portDef.bootArgs = (from x in Util.List(dictionary5.ContainsKey("args") ? dictionary5["args"] : null)
						select (x ?? "").ToString() into x
						where x.Length > 0
						select x).ToArray();
				}
				if (dictionary3.ContainsKey("launcher") && dictionary3["launcher"] is Dictionary<string, object>)
				{
					Dictionary<string, object> dictionary7 = Util.Dict(dictionary3["launcher"]);
					if (!dictionary7.ContainsKey("format"))
					{
						dictionary7["format"] = 1;
					}
					portDef.launcherJson = Store.Json().Serialize(dictionary7);
				}
				list.Add(portDef);
			}
			return list;
		}

		public static object Status()
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("count", items.Count);
			dictionary.Add("loaded", (loadedUtc == DateTime.MinValue) ? "" : loadedUtc.ToString("o"));
			dictionary.Add("error", Error);
			dictionary.Add("loading", refreshing);
			dictionary.Add("version", Version);
			return dictionary;
		}
	}
}
