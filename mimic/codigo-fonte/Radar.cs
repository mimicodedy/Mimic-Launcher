using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public static class Radar
	{
		public class Item
		{
			public string src = "";

			public string title = "";

			public string project = "";

			public string repo = "";

			public string url = "";

			public string origin = "";

			public string kind = "";

			public string statusRaw = "";

			public string version = "";

			public string versionDate = "";

			public string updated = "";

			public string needs = "";

			public string desc = "";

			public string descPt = "";

			public string targets = "";

			public long stars = -1L;

			public int level = -1;

			public bool ai;

			public bool archived;

			public bool abandoned;

			public bool takedown;

			public bool browserOnly;
		}

		public class Entry
		{
			public string key = "";

			public string title = "";

			public string project = "";

			public string repo = "";

			public string url = "";

			public string origin = "";

			public string kind = "";

			public string status = "";

			public string version = "";

			public string versionDate = "";

			public string updated = "";

			public string needs = "";

			public string desc = "";

			public string descPt = "";

			public string targets = "";

			public string firstSeen = "";

			public long stars = -1L;

			public long starsWeek;

			public int level = -1;

			public int sourceCount;

			public bool ai;

			public bool archived;

			public bool abandoned;

			public bool takedown;

			public bool trending;

			public bool isNew;

			public bool recentRelease;

			public List<Dictionary<string, object>> sources = new List<Dictionary<string, object>>();
		}

		private class Source
		{
			public string id;

			public string name;

			public string site;

			public double hours;

			public double weight;

			public Func<Ctx, List<Item>> read;
		}

		public class Health
		{
			public string id = "";

			public string name = "";

			public string site = "";

			public string state = "";

			public string error = "";

			public string lastOk = "";

			public string lastTry = "";

			public int items;

			public int pagesNet;

			public int pagesCache;

			public int pagesArchive;

			public int pagesFailed;

			public long ms;
		}

		private class Ctx
		{
			public Source src;

			public Health h;

			public bool force;

			private static readonly Dictionary<string, DateTime> lastHit = new Dictionary<string, DateTime>();

			public string Get(string url)
			{
				return Get(url, src.hours);
			}

			public string Get(string url, double freshHours)
			{
				string text = Hash(url);
				string text2 = Path.Combine(PagesDir, text + ".body");
				string text3 = Path.Combine(PagesDir, text + ".meta");
				Dictionary<string, object> dictionary = (File.Exists(text3) ? Util.ReadJsonObject(text3) : new Dictionary<string, object>());
				DateTime result;
				DateTime.TryParse(Util.S(dictionary, "fetched"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result);
				bool flag = File.Exists(text2);
				if (!force && flag && !Util.B(dictionary, "archive") && (DateTime.UtcNow - result).TotalHours < freshHours)
				{
					h.pagesCache++;
					return Read(text2);
				}
				try
				{
					Polite(url);
					HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
					httpWebRequest.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ArcadeHub/" + HubInfo.Version + " (catalogo de ports)";
					httpWebRequest.Accept = "text/html,application/json;q=0.9,*/*;q=0.8";
					httpWebRequest.Headers["Accept-Language"] = "en,pt-BR;q=0.8";
					httpWebRequest.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
					httpWebRequest.Timeout = 45000;
					httpWebRequest.ReadWriteTimeout = 60000;
					if (flag && !Util.B(dictionary, "archive"))
					{
						if (Util.S(dictionary, "etag").Length > 0)
						{
							httpWebRequest.Headers["If-None-Match"] = Util.S(dictionary, "etag");
						}
						DateTime result2;
						if (DateTime.TryParse(Util.S(dictionary, "lastModified"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result2))
						{
							httpWebRequest.IfModifiedSince = result2;
						}
					}
					using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
					{
						byte[] bytes = ReadLimited(httpWebResponse.GetResponseStream(), 31457280);
						Directory.CreateDirectory(PagesDir);
						string text4 = text2 + ".tmp";
						File.WriteAllBytes(text4, bytes);
						if (File.Exists(text2))
						{
							File.Delete(text2);
						}
						File.Move(text4, text2);
						Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
						dictionary2.Add("url", url);
						dictionary2.Add("fetched", DateTime.UtcNow.ToString("o"));
						dictionary2.Add("etag", httpWebResponse.Headers["ETag"] ?? "");
						dictionary2.Add("lastModified", httpWebResponse.LastModified.ToUniversalTime().ToString("o"));
						dictionary = dictionary2;
						Util.AtomicWrite(text3, Store.Json().Serialize(dictionary));
						h.pagesNet++;
						return Encoding.UTF8.GetString(bytes);
					}
				}
				catch (WebException ex)
				{
					HttpWebResponse httpWebResponse2 = ex.Response as HttpWebResponse;
					if (httpWebResponse2 != null && httpWebResponse2.StatusCode == HttpStatusCode.NotModified && flag)
					{
						dictionary["fetched"] = DateTime.UtcNow.ToString("o");
						Util.AtomicWrite(text3, Store.Json().Serialize(dictionary));
						h.pagesCache++;
						return Read(text2);
					}
					if (httpWebResponse2 != null && httpWebResponse2.StatusCode == HttpStatusCode.NotFound && !flag)
					{
						h.pagesFailed++;
						return null;
					}
					h.error = ((httpWebResponse2 != null) ? ((int)httpWebResponse2.StatusCode + " ") : "") + ex.Message;
				}
				catch (Exception ex2)
				{
					h.error = ex2.Message;
				}
				if (flag)
				{
					h.pagesCache++;
					h.pagesFailed++;
					return Read(text2);
				}
				string text5 = FromArchive(url);
				if (text5 != null)
				{
					Directory.CreateDirectory(PagesDir);
					File.WriteAllText(text2, text5, Encoding.UTF8);
					Util.AtomicWrite(text3, Store.Json().Serialize(new Dictionary<string, object>
					{
						{ "url", url },
						{
							"fetched",
							DateTime.UtcNow.ToString("o")
						},
						{ "archive", true }
					}));
					h.pagesArchive++;
					return text5;
				}
				h.pagesFailed++;
				return null;
			}

			private static string Read(string f)
			{
				return File.ReadAllText(f, Encoding.UTF8);
			}

			private static void Polite(string url)
			{
				string host = new Uri(url).Host;
				TimeSpan timeSpan = TimeSpan.Zero;
				lock (lastHit)
				{
					DateTime value;
					if (lastHit.TryGetValue(host, out value))
					{
						TimeSpan timeSpan2 = DateTime.UtcNow - value;
						if (timeSpan2.TotalMilliseconds < 1100.0)
						{
							timeSpan = TimeSpan.FromMilliseconds(1100.0) - timeSpan2;
						}
					}
					lastHit[host] = DateTime.UtcNow + timeSpan;
				}
				if (timeSpan > TimeSpan.Zero)
				{
					Thread.Sleep(timeSpan);
				}
			}

			private static string FromArchive(string url)
			{
				try
				{
					Dictionary<string, object> dictionary = Util.Dict(Util.ParseJson(Util.HttpText("https://archive.org/wayback/available?url=" + Uri.EscapeDataString(url), 20000, null)));
					Dictionary<string, object> d = Util.Dict(Util.Dict(Util.Dict(dictionary.ContainsKey("archived_snapshots") ? dictionary["archived_snapshots"] : null).ContainsKey("closest") ? Util.Dict(dictionary["archived_snapshots"])["closest"] : null));
					string text = Util.S(d, "timestamp");
					if (!Regex.IsMatch(text, "^\\d{14}$") || !Util.B(d, "available"))
					{
						return null;
					}
					byte[] bytes = Util.Http("https://web.archive.org/web/" + text + "id_/" + url, 60000, 31457280, null);
					Store.Info("Radar: usando a cópia do Internet Archive de " + text.Substring(0, 8) + " para " + url);
					return Encoding.UTF8.GetString(bytes);
				}
				catch
				{
					return null;
				}
			}
		}

		private static readonly string Dir = Path.Combine(Store.Dir, "radar");

		private static readonly string PagesDir = Path.Combine(Dir, "paginas");

		private static readonly object gate = new object();

		private static List<Entry> entries = new List<Entry>();

		private static Dictionary<string, Health> health = new Dictionary<string, Health>();

		public static int Version;

		public static string LastMerge = "";

		private static bool running;

		public static List<KeyValuePair<long, long>> SteamTop = new List<KeyValuePair<long, long>>();

		private static Dictionary<string, long> trendingRepos = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

		private static readonly Source[] Sources = new Source[11]
		{
			new Source
			{
				id = "recompendium",
				name = "Recompendium",
				site = "https://recompendium.com/",
				hours = 20.0,
				weight = 1.0,
				read = ReadRecompendium
			},
			new Source
			{
				id = "awesome",
				name = "Awesome Decomp Games",
				site = "https://submitgame.github.io/awesome-decomp-games/",
				hours = 20.0,
				weight = 0.8,
				read = ReadAwesome
			},
			new Source
			{
				id = "recompedia",
				name = "Recompedia",
				site = "https://recompedia.com/",
				hours = 12.0,
				weight = 1.0,
				read = ReadRecompedia
			},
			new Source
			{
				id = "portedgames",
				name = "PortedGames",
				site = "https://portedgames.com/recompiled-games/",
				hours = 12.0,
				weight = 1.0,
				read = ReadPortedGames
			},
			new Source
			{
				id = "allrecomps",
				name = "AllRecomps",
				site = "https://www.allrecomps.com/pt-br/",
				hours = 24.0,
				weight = 0.7,
				read = ReadAllRecomps
			},
			new Source
			{
				id = "scenegaming",
				name = "Scenegaming",
				site = "https://scenegaming.com/en/ports?view=table",
				hours = 24.0,
				weight = 1.2,
				read = ReadScenegaming
			},
			new Source
			{
				id = "gameport",
				name = "Gameport",
				site = "https://gameport.games/",
				hours = 12.0,
				weight = 0.5,
				read = ReadGameport
			},
			new Source
			{
				id = "decomps",
				name = "decomps.net",
				site = "https://decomps.net/",
				hours = 24.0,
				weight = 0.6,
				read = ReadDecomps
			},
			new Source
			{
				id = "recomplauncher",
				name = "RecompLauncher",
				site = "https://recomplauncher.com/",
				hours = 6.0,
				weight = 1.2,
				read = ReadRecompLauncher
			},
			new Source
			{
				id = "github",
				name = "GitHub Trending",
				site = "https://github.com/trending",
				hours = 24.0,
				weight = 0.0,
				read = ReadGithubTrending
			},
			new Source
			{
				id = "steam",
				name = "Steam (mais jogados)",
				site = "https://store.steampowered.com/charts/",
				hours = 12.0,
				weight = 0.0,
				read = ReadSteam
			}
		};

		private static readonly Dictionary<string, string> originAlias = BuildAliases();

		private static readonly Regex rxOriginHint = new Regex("(?<![a-z0-9])(n64|ps1|psx|ps2|ps3|ps4|ps5|x360|xbox360|xbox 360|xbox|gamecube|gcn|wiiu|wii u|wii|switch|3ds|nds|gba|snes|nes|genesis|megadrive|dreamcast|saturn|psp|vita)(?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

		private static readonly RegexOptions SL = RegexOptions.Compiled | RegexOptions.Singleline;

		private static readonly Regex rxRcCard = new Regex("<a href=\"(/en/[^\"]+)\" data-card([^>]*)>(.*?)</a>", SL);

		private static readonly Regex rxRpRow = new Regex("<tr data-platforms=\"([^\"]*)\" data-statuses=\"([^\"]*)\" data-kinds=\"([^\"]*)\"[^>]*>(.*?)</tr>", SL);

		private static readonly Regex rxArCard = new Regex("<article class=\"project-card[^\"]*\"([^>]*)>(.*?)</article>", SL);

		private static readonly string HistFile = Path.Combine(Dir, "historico.json");

		private static byte[] ReadLimited(Stream s, int max)
		{
			using (MemoryStream memoryStream = new MemoryStream())
			{
				byte[] array = new byte[65536];
				int count;
				while ((count = s.Read(array, 0, array.Length)) > 0)
				{
					memoryStream.Write(array, 0, count);
					if (memoryStream.Length > max)
					{
						throw new IOException("resposta grande demais");
					}
				}
				return memoryStream.ToArray();
			}
		}

		private static string Hash(string s)
		{
			using (SHA1 sHA = SHA1.Create())
			{
				return BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").Substring(0, 20)
					.ToLowerInvariant();
			}
		}

		private static Dictionary<string, string> BuildAliases()
		{
			Dictionary<string, string> d = new Dictionary<string, string>();
			Action<string, string[]> action = (string code, string[] names) =>
			{
				foreach (string s in names)
				{
					d[Alnum(s)] = code;
				}
			};
			action("n64", new string[3] { "n64", "nintendo 64", "nintendo64" });
			action("ps1", new string[6] { "ps1", "psx", "playstation", "playstation 1", "ps one", "psone" });
			action("ps2", new string[2] { "ps2", "playstation 2" });
			action("ps3", new string[2] { "ps3", "playstation 3" });
			action("ps4", new string[2] { "ps4", "playstation 4" });
			action("ps5", new string[2] { "ps5", "playstation 5" });
			action("xbox", new string[4] { "xbox", "original xbox", "xbox original", "xbox classic" });
			action("x360", new string[4] { "x360", "xbox 360", "xbox360", "360" });
			action("xone", new string[2] { "xbox one", "xone" });
			action("xseries", new string[3] { "xbox series", "xbox series x", "xseries" });
			action("gc", new string[4] { "gc", "gcn", "gamecube", "nintendo gamecube" });
			action("wii", new string[1] { "wii" });
			action("wiiu", new string[2] { "wii u", "wiiu" });
			action("switch", new string[3] { "switch", "nintendo switch", "nx" });
			action("switch2", new string[3] { "switch 2", "nintendo switch 2", "switch2" });
			action("3ds", new string[2] { "3ds", "nintendo 3ds" });
			action("ds", new string[3] { "ds", "nds", "nintendo ds" });
			action("gba", new string[2] { "gba", "game boy advance" });
			action("gb", new string[3] { "gb", "game boy", "gameboy" });
			action("gbc", new string[2] { "gbc", "game boy color" });
			action("snes", new string[5] { "snes", "super nintendo", "super nes", "sfc", "super famicom" });
			action("nes", new string[3] { "nes", "famicom", "nintendo entertainment system" });
			action("genesis", new string[6] { "genesis", "mega drive", "megadrive", "md", "sega genesis", "sega mega drive" });
			action("s32x", new string[2] { "32x", "sega 32x" });
			action("saturn", new string[2] { "saturn", "sega saturn" });
			action("dc", new string[3] { "dc", "dreamcast", "sega dreamcast" });
			action("gg", new string[2] { "game gear", "gamegear" });
			action("psp", new string[2] { "psp", "playstation portable" });
			action("vita", new string[4] { "vita", "ps vita", "psvita", "playstation vita" });
			action("pc", new string[7] { "pc", "windows", "dos", "ms-dos", "msdos", "pc dos", "win" });
			action("arcade", new string[4] { "arcade", "mame", "cps", "naomi" });
			action("amiga", new string[1] { "amiga" });
			action("pce", new string[5] { "pce", "pc engine", "turbografx", "turbografx 16", "tg16" });
			action("cdi", new string[3] { "cdi", "cd-i", "philips cd-i" });
			action("mobile", new string[3] { "mobile", "android", "ios" });
			action("vb", new string[2] { "virtual boy", "vb" });
			action("xbox", new string[2] { "og xbox", "ogxbox" });
			action("segacd", new string[4] { "sega cd", "mega cd", "segacd", "sega cd/32x" });
			action("sms", new string[4] { "master system", "sega master system", "sms", "master system/game gear" });
			action("arcade", new string[5] { "neo geo", "neogeo", "cps1", "cps2", "cps3" });
			action("amiga", new string[2] { "ami", "commodore amiga" });
			action("retro", new string[12]
			{
				"zx spectrum", "bbc micro", "bbc micro/acorn", "commodore 64", "commodore 64/8-bit", "c64", "apple ii", "atari 8-bit", "msx", "pc-98/pc-88",
				"atari st", "mac"
			});
			return d;
		}

		private static string InferOrigin(string text)
		{
			Match match = rxOriginHint.Match(Regex.Replace(text ?? "", "[_\\-./]", " "));
			if (!match.Success)
			{
				return "";
			}
			return Origin(match.Groups[1].Value);
		}

		private static IEnumerable<string> GameKeys(string title, string origin)
		{
			string k = GameKey(title);
			yield return k;
			string v = Regex.Replace(k, "^the", "");
			v = v.Replace("brothers", "bros");
			if (origin == "n64" && v.EndsWith("64") && v.Length > 4)
			{
				v = v.Substring(0, v.Length - 2);
			}
			if (v != k)
			{
				yield return v;
			}
		}

		private static string Alnum(string s)
		{
			return Regex.Replace(RemoveAccents((s ?? "").ToLowerInvariant()), "[^a-z0-9]", "");
		}

		private static string RemoveAccents(string s)
		{
			string text = s.Normalize(NormalizationForm.FormD);
			StringBuilder stringBuilder = new StringBuilder(text.Length);
			string text2 = text;
			foreach (char c in text2)
			{
				if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString().Normalize(NormalizationForm.FormC);
		}

		public static string Origin(string raw)
		{
			string text = Alnum(raw);
			if (text.Length == 0)
			{
				return "";
			}
			string value;
			if (originAlias.TryGetValue(text, out value))
			{
				return value;
			}
			foreach (KeyValuePair<string, string> item in originAlias.OrderByDescending((KeyValuePair<string, string> x) => x.Key.Length))
			{
				if (item.Key.Length >= 3 && text.Contains(item.Key))
				{
					return item.Value;
				}
			}
			return "other";
		}

		public static string GameKey(string title)
		{
			// "The Legend of Zelda" e "Legend of Zelda, The" (forma dos catálogos de ROM) viram a mesma chave
			string s = Regex.Replace(title ?? "", "\\s*[\\(\\[][^\\)\\]]*[\\)\\]]", "");
			s = Regex.Replace(s, "^\\s*the\\s+|,\\s*the\\b", " ", RegexOptions.IgnoreCase);
			return Alnum(s);
		}

		private static string RepoKey(string s)
		{
			Match match = Regex.Match(s ?? "", "(?:github\\.com/)?([A-Za-z0-9_.\\-]{1,60})/([A-Za-z0-9_.\\-]{1,100})", RegexOptions.IgnoreCase);
			if (!match.Success)
			{
				return "";
			}
			string value = match.Groups[1].Value;
			string text = Regex.Replace(match.Groups[2].Value, "\\.git$", "");
			if (value.Equals("github.com", StringComparison.OrdinalIgnoreCase) || text.Length == 0)
			{
				return "";
			}
			return value + "/" + text;
		}

		private static string GithubRepo(string url)
		{
			if (!Regex.IsMatch(url ?? "", "github\\.com/", RegexOptions.IgnoreCase))
			{
				return "";
			}
			return RepoKey(Regex.Match(url, "github\\.com/[^\\s\"'<>?#]+", RegexOptions.IgnoreCase).Value);
		}

		private static string Kind(string s)
		{
			string text = (s ?? "").ToLowerInvariant();
			if (text.Contains("decomp"))
			{
				return "decomp";
			}
			if (text.Contains("recomp"))
			{
				return "recomp";
			}
			if (text.Contains("mod"))
			{
				return "mod";
			}
			if (text.Contains("tool") || text.Contains("recompiler") || text.Contains("library"))
			{
				return "tool";
			}
			if (text.Contains("port") || text.Contains("remake") || text.Contains("reimpl") || text.Contains("engine"))
			{
				return "port";
			}
			if (text.Length <= 0)
			{
				return "";
			}
			return "port";
		}

		public static int Level(string s)
		{
			string text = (s ?? "").ToLowerInvariant();
			if (text.Length == 0)
			{
				return -1;
			}
			if (Regex.IsMatch(text, "taken down|takedown|dmca|offline|removed|deleted"))
			{
				return 0;
			}
			if (Regex.IsMatch(text, "fully|complete|stable|finished|100%"))
			{
				return 5;
			}
			if (Regex.IsMatch(text, "playable|working|works"))
			{
				return 4;
			}
			if (Regex.IsMatch(text, "beta|usable|mostly"))
			{
				return 3;
			}
			if (Regex.IsMatch(text, "experimental|early|alpha|wip|in progress|in development|development|partial"))
			{
				return 2;
			}
			if (Regex.IsMatch(text, "announced|soon|planned|upcoming"))
			{
				return 1;
			}
			return -1;
		}

		public static string LevelText(int l)
		{
			switch (l)
			{
			default:
				return "";
			case 0:
				return "Fora do ar";
			case 1:
				return "Anunciado";
			case 2:
				return "Experimental";
			case 3:
				return "Beta";
			case 4:
				return "Jogável";
			case 5:
				return "Totalmente jogável";
			}
		}

		private static long Stars(string s)
		{
			string input = (s ?? "").Trim().ToLowerInvariant().Replace(",", "");
			Match match = Regex.Match(input, "([\\d.]+)\\s*([km]?)");
			if (!match.Success)
			{
				return -1L;
			}
			double result;
			if (!double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
			{
				return -1L;
			}
			return (long)Math.Round(result * (double)((match.Groups[2].Value == "k") ? 1000 : ((!(match.Groups[2].Value == "m")) ? 1 : 1000000)));
		}

		private static string Date(string s)
		{
			string text = (s ?? "").Trim();
			if (text.Length == 0)
			{
				return "";
			}
			DateTime result;
			if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out result))
			{
				return result.ToString("yyyy-MM-dd");
			}
			if (DateTime.TryParseExact(text, new string[3] { "MMM d, yyyy", "d MMM yyyy", "MMMM d, yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out result))
			{
				return result.ToString("yyyy-MM-dd");
			}
			return "";
		}

		private static string Text(string html)
		{
			return WebUtility.HtmlDecode(Regex.Replace(html ?? "", "<[^>]+>", " ")).Replace('\u00a0', ' ').Trim()
				.Replace("  ", " ");
		}

		private static string Attr(string tag, string name)
		{
			Match match = Regex.Match(tag, "\\b" + Regex.Escape(name) + "=\"([^\"]*)\"");
			if (!match.Success)
			{
				return "";
			}
			return WebUtility.HtmlDecode(match.Groups[1].Value);
		}

		private static string Clip(string s, int n)
		{
			s = Regex.Replace(s ?? "", "\\s+", " ").Trim();
			if (s.Length <= n)
			{
				return s;
			}
			return s.Substring(0, n - 1) + "…";
		}

		private static List<Item> ReadRecompendium(Ctx c)
		{
			List<Item> list = new List<Item>();
			string text = c.Get("https://recompendium.com/en/");
			if (text == null)
			{
				return null;
			}
			foreach (Match item3 in rxRcCard.Matches(text))
			{
				string value = item3.Groups[2].Value;
				string value2 = item3.Groups[3].Value;
				Item item = new Item();
				item.src = "recompendium";
				item.url = "https://recompendium.com" + item3.Groups[1].Value;
				Item item2 = item;
				item2.title = Text(Regex.Match(value2, "<h3>(.*?)</h3>", RegexOptions.Singleline).Groups[1].Value);
				item2.repo = RepoKey(Text(Regex.Match(value2, "<p class=\"repo\">(.*?)</p>", RegexOptions.Singleline).Groups[1].Value));
				item2.desc = Clip(Text(Regex.Match(value2, "<p class=\"desc\">(.*?)</p>", RegexOptions.Singleline).Groups[1].Value), 400);
				item2.kind = Kind(Attr(value, "data-type"));
				item2.statusRaw = Attr(value, "data-status");
				item2.level = Level(item2.statusRaw);
				item2.origin = Origin(Attr(value, "data-consoles").Split(' ', ',')[0]);
				long result;
				if (long.TryParse(Attr(value, "data-stars"), out result))
				{
					item2.stars = result;
				}
				item2.updated = Date(Attr(value, "data-updated"));
				item2.abandoned = Attr(value, "data-abandoned") == "true";
				item2.takedown = Attr(value, "data-takedown") == "true";
				string input = Attr(value, "data-search");
				item2.ai = Regex.IsMatch(input, "\\bai-(assisted|generated|made|written)\\b|\\bvibe-?coded\\b");
				if (item2.takedown)
				{
					item2.level = 0;
				}
				if (item2.title.Length > 0)
				{
					list.Add(item2);
				}
			}
			return list;
		}

		private static List<Item> ReadAwesome(Ctx c)
		{
			string text = c.Get("https://submitgame.github.io/awesome-decomp-games/data/games.json");
			if (text == null)
			{
				return null;
			}
			object obj = Util.ParseJson(text);
			List<object> source = ((obj is Dictionary<string, object>) ? Util.List(Util.Dict(obj).ContainsKey("games") ? Util.Dict(obj)["games"] : null) : Util.List(obj));
			List<Item> list = new List<Item>();
			foreach (Dictionary<string, object> item3 in source.Select((object x) => Util.Dict(x)))
			{
				Item item = new Item();
				item.src = "awesome";
				item.title = Util.S(item3, "title");
				item.repo = RepoKey(Util.S(item3, "repo"));
				item.url = Util.S(item3, "url");
				item.origin = Origin(Util.S(item3, "platform"));
				item.kind = Kind(Util.S(item3, "type"));
				Item item2 = item;
				item2.desc = Clip((Util.S(item3, "note").Length > 0) ? Util.S(item3, "note") : Util.S(item3, "description"), 400);
				long result;
				if (long.TryParse(Util.S(item3, "stars"), out result))
				{
					item2.stars = result;
				}
				item2.updated = Date(Util.S(item3, "last_commit"));
				item2.version = Util.S(item3, "release");
				item2.versionDate = Date(Util.S(item3, "release_date"));
				item2.archived = Util.B(item3, "archived");
				item2.abandoned = Util.B(item3, "inactive") || Util.B(item3, "old");
				item2.ai = Util.B(item3, "ai_flag");
				item2.browserOnly = Util.B(item3, "browser_playable") && item2.version.Length == 0;
				item2.statusRaw = Util.S(item3, "play_status");
				item2.level = Level(item2.statusRaw);
				int result2;
				if (item2.level < 0 && int.TryParse(Util.S(Util.Dict(item3.ContainsKey("ratings") ? item3["ratings"] : null), "playability"), out result2) && result2 > 0)
				{
					item2.level = Math.Min(5, Math.Max(2, result2));
				}
				if (item3.ContainsKey("link_ok") && item3["link_ok"] is bool && !(bool)item3["link_ok"])
				{
					item2.takedown = true;
				}
				if (item2.title.Length > 0)
				{
					list.Add(item2);
				}
			}
			return list;
		}

		private static List<Item> ReadRecompedia(Ctx c)
		{
			string text = c.Get("https://recompedia.com/");
			if (text == null)
			{
				return null;
			}
			List<string> list = (from Match m in Regex.Matches(text, "href=\"/platform/([a-z0-9\\-]+)\"")
				select m.Groups[1].Value).Distinct().Take(30).ToList();
			List<Item> list2 = new List<Item>();
			foreach (string item3 in list)
			{
				string text2 = c.Get("https://recompedia.com/platform/" + item3);
				if (text2 == null)
				{
					continue;
				}
				foreach (Match item4 in rxRpRow.Matches(text2))
				{
					string value = item4.Groups[4].Value;
					List<string> list3 = (from Match x in Regex.Matches(value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
						select x.Groups[1].Value).ToList();
					if (list3.Count >= 3)
					{
						Item item = new Item();
						item.src = "recompedia";
						item.origin = Origin((item4.Groups[1].Value.Split(' ')[0] == "gamecube") ? "gc" : item4.Groups[1].Value.Split(' ')[0]);
						Item item2 = item;
						if (item4.Groups[1].Value.StartsWith("xbox360"))
						{
							item2.origin = "x360";
						}
						Match match2 = Regex.Match(list3[0], "<a href=\"(/recomp/[^\"]+)\">(.*?)</a>", RegexOptions.Singleline);
						item2.title = Text(match2.Groups[2].Value);
						item2.url = "https://recompedia.com" + match2.Groups[1].Value;
						Match match3 = Regex.Match(list3[1], "<a href=\"([^\"]+)\"[^>]*>(.*?)</a>", RegexOptions.Singleline);
						item2.project = Text(match3.Groups[2].Value);
						item2.repo = GithubRepo(WebUtility.HtmlDecode(match3.Groups[1].Value));
						string text3 = Text(Regex.Match(list3[1], "<span class=\"kind\">(.*?)</span>", RegexOptions.Singleline).Groups[1].Value);
						item2.kind = Kind(item4.Groups[3].Value);
						item2.browserOnly = text3.ToLowerInvariant().Contains("browser") && !Text((list3.Count > 3) ? list3[3] : "").ToLowerInvariant().Contains("windows");
						Match match4 = Regex.Match(text3, "·\\s*(v?\\d[\\w.\\-+]*)");
						if (match4.Success)
						{
							item2.version = match4.Groups[1].Value;
						}
						item2.statusRaw = item4.Groups[2].Value;
						item2.level = Level(item2.statusRaw);
						if (list3.Count > 3)
						{
							item2.targets = Text(list3[3]);
						}
						if (list3.Count > 4)
						{
							item2.needs = Clip(Text(list3[4]), 300);
						}
						if (list3.Count > 5)
						{
							item2.updated = Date(Text(list3[5]));
						}
						if (item2.title.Length > 0)
						{
							list2.Add(item2);
						}
					}
				}
			}
			return list2;
		}

		private static List<Item> ReadPortedGames(Ctx c)
		{
			string text = c.Get("https://portedgames.com/recompiled-games/");
			if (text == null)
			{
				return null;
			}
			List<Item> list = new List<Item>();
			foreach (Match item3 in Regex.Matches(text, "<tr[^>]*>(.*?)</tr>", RegexOptions.Singleline))
			{
				string value = item3.Groups[1].Value;
				if (!value.Contains("r-stage"))
				{
					continue;
				}
				List<string> list2 = (from Match x in Regex.Matches(value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
					select x.Groups[1].Value).ToList();
				if (list2.Count >= 7)
				{
					Item item = new Item();
					item.src = "portedgames";
					Item item2 = item;
					string text2 = Text(Regex.Replace(list2[0], "<div.*?</div>", "", RegexOptions.Singleline));
					Match match2 = Regex.Match(text2, "^(.*)\\(([^)]+)\\)\\s*$");
					item2.title = (match2.Success ? match2.Groups[1].Value.Trim() : text2);
					item2.origin = Origin(match2.Success ? match2.Groups[2].Value : Text(list2[1]));
					item2.project = Text(list2[2]);
					item2.kind = Kind(Text(list2[3]));
					item2.statusRaw = Text(list2[4]);
					item2.level = Level((item2.statusRaw == "Working") ? "playable" : item2.statusRaw);
					item2.updated = Date(Regex.Match(list2[5], "datetime=\"([^\"]+)\"").Groups[1].Value);
					string text3 = WebUtility.HtmlDecode(Regex.Match(list2[6], "href=\"([^\"]+)\"").Groups[1].Value);
					item2.repo = GithubRepo(text3);
					item2.url = (text3.StartsWith("/") ? ("https://portedgames.com" + text3) : text3);
					if (item2.title.Length > 0)
					{
						list.Add(item2);
					}
				}
			}
			return list;
		}

		private static List<Item> ReadAllRecomps(Ctx c)
		{
			string text = c.Get("https://www.allrecomps.com/pt-br/consoles/");
			if (text == null)
			{
				return null;
			}
			List<string> list = (from Match m in Regex.Matches(text, "href=\"/pt-br/consoles/([a-z0-9\\-]+)/\"")
				select m.Groups[1].Value).Distinct().Take(60).ToList();
			List<Item> list2 = new List<Item>();
			HashSet<string> hashSet = new HashSet<string>();
			foreach (string item3 in list)
			{
				for (int num = 1; num <= 12; num++)
				{
					string text2 = c.Get("https://www.allrecomps.com/pt-br/consoles/" + item3 + "/" + ((num > 1) ? ("page/" + num + "/") : ""));
					if (text2 == null)
					{
						break;
					}
					int num2 = 0;
					foreach (Match item4 in rxArCard.Matches(text2))
					{
						string value = item4.Groups[1].Value;
						string value2 = item4.Groups[2].Value;
						if (Attr(value, "data-role") != "game")
						{
							continue;
						}
						Match match2 = Regex.Match(value2, "<h3><a href=\"([^\"]+)\">(.*?)</a></h3>", RegexOptions.Singleline);
						string value3 = match2.Groups[1].Value;
						if (value3.Length != 0 && hashSet.Add(value3))
						{
							num2++;
							Item item = new Item();
							item.src = "allrecomps";
							item.title = Text(match2.Groups[2].Value);
							item.url = "https://www.allrecomps.com" + value3;
							item.origin = Origin(Attr(value, "data-console").Replace('-', ' '));
							item.kind = Kind(Attr(value, "data-kind"));
							Item item2 = item;
							item2.descPt = Clip(Text(Regex.Match(value2, "<p class=\"card-summary\">(.*?)</p>", RegexOptions.Singleline).Groups[1].Value), 400);
							item2.targets = Attr(value, "data-platforms").Replace(",", ", ");
							Match match3 = Regex.Match(Attr(value, "data-title"), "github com ([a-z0-9_\\-]+)");
							if (match3.Success)
							{
								item2.project = "@" + match3.Groups[1].Value;
							}
							if (item2.title.Length > 0)
							{
								list2.Add(item2);
							}
						}
					}
					if (num2 == 0 || !text2.Contains("/pt-br/consoles/" + item3 + "/page/" + (num + 1) + "/"))
					{
						break;
					}
				}
			}
			return list2;
		}

		private static List<Item> ReadScenegaming(Ctx c)
		{
			string text = c.Get("https://scenegaming.com/en/ports?view=table");
			if (text == null)
			{
				return null;
			}
			List<Item> list = new List<Item>();
			foreach (Match item3 in Regex.Matches(text, "<tr><th scope=\"row\">(.*?)</th>(.*?)</tr>", RegexOptions.Singleline))
			{
				List<string> list2 = (from Match x in Regex.Matches(item3.Groups[2].Value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
					select x.Groups[1].Value).ToList();
				if (list2.Count >= 5)
				{
					Match match2 = Regex.Match(item3.Groups[1].Value, "<a href=\"([^\"]+)\"[^>]*>(.*?)</a>", RegexOptions.Singleline);
					string text2 = WebUtility.HtmlDecode(match2.Groups[1].Value);
					Item item = new Item();
					item.src = "scenegaming";
					item.project = Text(match2.Groups[2].Value);
					item.repo = GithubRepo(text2);
					item.url = (text2.StartsWith("/") ? ("https://scenegaming.com" + text2) : text2);
					Item item2 = item;
					item2.kind = Kind(Text(Regex.Match(item3.Groups[1].Value, "<span class=\"mono\">(.*?)</span>").Groups[1].Value));
					item2.origin = Origin(Text(list2[0]));
					item2.targets = Text(list2[1]);
					item2.statusRaw = Text(list2[2]);
					item2.level = Level(item2.statusRaw);
					item2.version = Text(Regex.Replace(list2[3], "<small>.*?</small>", ""));
					item2.versionDate = Date(Text(Regex.Match(list2[3], "<small>(.*?)</small>").Groups[1].Value));
					item2.updated = item2.versionDate;
					item2.needs = Clip(Text(list2[4]), 300);
					item2.title = item2.project;
					if (item2.title.Length > 0)
					{
						list.Add(item2);
					}
				}
			}
			return list;
		}

		private static List<Item> ReadGameport(Ctx c)
		{
			List<Item> list = new List<Item>();
			bool flag = false;
			for (int i = 1; i <= 5; i++)
			{
				string text = c.Get("https://gameport.games/explore?sort=recent" + ((i > 1) ? ("&page=" + i) : ""));
				if (text == null)
				{
					break;
				}
				flag = true;
				foreach (Match item3 in Regex.Matches(text, "<a [^>]*href=\"/projects/[^\"]+\"[^>]*>(.*?)</a></li>", RegexOptions.Singleline))
				{
					List<string> list2 = (from Match x in Regex.Matches(item3.Groups[1].Value, "<span[^>]*>([^<]*)</span>")
						select WebUtility.HtmlDecode(x.Groups[1].Value).Trim() into x
						where x.Length > 0
						select x).ToList();
					string text2 = list2.FirstOrDefault((string p) => p.StartsWith("github.com/")) ?? "";
					if (text2.Length != 0 && list2.Count >= 2)
					{
						Item item = new Item();
						item.src = "gameport";
						item.repo = RepoKey(text2);
						item.url = "https://" + text2;
						Item item2 = item;
						string input = list2[0];
						Match match2 = Regex.Match(input, "^(.*?)\\s*\\(([^)]*)\\)\\s*$");
						item2.title = (match2.Success ? match2.Groups[1].Value : Regex.Replace(input, "\\s*\\+\\d+$", ""));
						item2.project = (match2.Success ? match2.Groups[2].Value : "");
						int num = list2.IndexOf(text2);
						if (num + 1 < list2.Count)
						{
							item2.desc = Clip(list2[num + 1], 300);
						}
						if (num + 2 < list2.Count)
						{
							item2.kind = Kind(list2[num + 2]);
						}
						string text3 = list2.FirstOrDefault((string p) => Regex.IsMatch(p, "^\\d[\\d.,]*[kK]?$"));
						if (text3 != null)
						{
							item2.stars = Stars(text3);
						}
						if (list2.Any((string p) => p == "Archived"))
						{
							item2.archived = true;
						}
						if (item2.repo.Length > 0)
						{
							list.Add(item2);
						}
					}
				}
			}
			if (!flag)
			{
				return null;
			}
			return list;
		}

		private static List<Item> ReadDecomps(Ctx c)
		{
			string text = c.Get("https://decomps.net/");
			if (text == null)
			{
				return null;
			}
			List<Item> list = new List<Item>();
			foreach (Match item3 in Regex.Matches(text, "<div class=\"row thr\">(.*?)<div class=\"thr-meta\">(.*?)</div>", RegexOptions.Singleline))
			{
				string value = item3.Groups[1].Value;
				string value2 = item3.Groups[2].Value;
				Item item = new Item();
				item.src = "decomps";
				Item item2 = item;
				item2.title = Text(Regex.Match(value, "<a class=\"lnk\" href=\"[^\"]+\">(.*?)</a>", RegexOptions.Singleline).Groups[1].Value);
				List<string> list2 = (from Match x in Regex.Matches(value, "<span class=\"kind ([^\"]+)\">(.*?)</span>")
					select x.Groups[1].Value + "|" + Text(x.Groups[2].Value)).ToList();
				foreach (string item4 in list2)
				{
					string[] array = item4.Split('|');
					if (array[0].StartsWith("k-"))
					{
						item2.kind = Kind(array[1]);
					}
					else
					{
						item2.origin = Origin(array[1]);
					}
				}
				item2.repo = RepoKey(Text(Regex.Match(value, "<a class=\"tl\" href=\"/progress/([^\"]+)\"").Groups[1].Value));
				item2.desc = Clip(Text(Regex.Match(value, "<p class=\"f14 muted lh15\">(.*?)</p>", RegexOptions.Singleline).Groups[1].Value), 300);
				item2.stars = Stars(Text(Regex.Match(value2, "★\\s*([^<]+)<").Groups[1].Value));
				if (Regex.IsMatch(value2, "active\\s+\\d+\\s+years?\\s+ago"))
				{
					item2.abandoned = true;
				}
				item2.url = ((item2.repo.Length > 0) ? ("https://decomps.net/progress/" + item2.repo) : "https://decomps.net/");
				if (item2.title.Length > 0)
				{
					list.Add(item2);
				}
			}
			return list;
		}

		private static List<Item> ReadRecompLauncher(Ctx c)
		{
			List<Item> list = new List<Item>();
			foreach (PortDef item3 in RemoteCatalog.Get())
			{
				Item item = new Item();
				item.src = "recomplauncher";
				item.title = ((item3.game.Length > 0) ? item3.game : item3.name);
				item.project = item3.name;
				item.repo = RepoKey(item3.repo);
				item.url = "https://github.com/" + item3.repo;
				item.origin = Origin(item3.origin);
				item.kind = "port";
				item.stars = item3.stars;
				item.version = item3.version;
				item.versionDate = Date(item3.updated);
				item.updated = Date(item3.updated);
				item.desc = Clip((item3.blurb.Length > 0) ? item3.blurb : item3.description, 400);
				item.ai = item3.ai;
				item.archived = item3.archived;
				item.needs = item3.needs;
				item.targets = "Windows";
				Item item2 = item;
				if (item2.origin == "other" && item3.origin == "pcport")
				{
					item2.origin = "pc";
				}
				item2.level = (item3.soon ? 1 : ((item3.status == "complete") ? 5 : (-1)));
				item2.statusRaw = (item3.soon ? "soon" : item3.status);
				item2.abandoned = item3.status == "ended" || item3.status == "abandoned";
				list.Add(item2);
			}
			c.h.pagesCache += ((list.Count > 0) ? 1 : 0);
			if (list.Count <= 0)
			{
				return null;
			}
			return list;
		}

		private static List<Item> ReadGithubTrending(Ctx c)
		{
			string text = c.Get("https://github.com/trending?since=weekly");
			if (text == null)
			{
				return null;
			}
			Dictionary<string, long> dictionary = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
			foreach (Match item in Regex.Matches(text, "<h2 class=\"h3 lh-condensed\">\\s*<a[^>]*href=\"/([^\"/]+/[^\"/]+)\"(.*?)</article>", RegexOptions.Singleline))
			{
				dictionary[item.Groups[1].Value] = Stars(Regex.Match(item.Groups[2].Value, "([\\d,]+)\\s+stars this week").Groups[1].Value);
			}
			lock (gate)
			{
				trendingRepos = dictionary;
			}
			return new List<Item>();
		}

		private static List<Item> ReadSteam(Ctx c)
		{
			string text = c.Get("https://api.steampowered.com/ISteamChartsService/GetMostPlayedGames/v1/");
			if (text == null)
			{
				return null;
			}
			List<KeyValuePair<long, long>> list = new List<KeyValuePair<long, long>>();
			foreach (Dictionary<string, object> item in from x in Util.List(Util.Dict(Util.Dict(Util.ParseJson(text))["response"])["ranks"])
				select Util.Dict(x))
			{
				long result;
				long.TryParse(Util.S(item, "appid"), out result);
				long result2;
				long.TryParse(Util.S(item, "peak_in_game"), out result2);
				if (result > 0)
				{
					list.Add(new KeyValuePair<long, long>(result, result2));
				}
			}
			lock (gate)
			{
				SteamTop = list;
			}
			return new List<Item>();
		}

		private static List<Entry> Merge(Dictionary<string, List<Item>> bySource)
		{
			Dictionary<string, double> weight = Sources.ToDictionary((Source s) => s.id, (Source s) => s.weight);
			Dictionary<string, string> dictionary = Sources.ToDictionary((Source s) => s.id, (Source s) => s.name);
			Dictionary<string, List<Item>> groups = new Dictionary<string, List<Item>>(StringComparer.OrdinalIgnoreCase);
			List<Item> list = new List<Item>();
			foreach (List<Item> value6 in bySource.Values)
			{
				foreach (Item item2 in value6)
				{
					if (item2.repo.Length > 0)
					{
						List<Item> value;
						if (!groups.TryGetValue(item2.repo, out value))
						{
							value = (groups[item2.repo] = new List<Item>());
						}
						value.Add(item2);
					}
					else
					{
						list.Add(item2);
					}
				}
			}
			foreach (List<Item> value7 in bySource.Values)
			{
				foreach (Item item3 in value7)
				{
					if (item3.origin.Length == 0 || item3.origin == "other")
					{
						string text = InferOrigin(item3.title + " " + item3.project + " " + item3.repo);
						if (text.Length > 0)
						{
							item3.origin = text;
						}
					}
				}
			}
			Dictionary<string, List<string>> dictionary2 = new Dictionary<string, List<string>>();
			Dictionary<string, List<string>> dictionary3 = new Dictionary<string, List<string>>();
			Action<Dictionary<string, List<string>>, string, string> action = (Dictionary<string, List<string>> d, string k, string g) =>
			{
				List<string> value5;
				if (!d.TryGetValue(k, out value5))
				{
					value5 = (d[k] = new List<string>());
				}
				if (!value5.Contains(g))
				{
					value5.Add(g);
				}
			};
			foreach (KeyValuePair<string, List<Item>> item4 in groups)
			{
				foreach (Item item5 in item4.Value)
				{
					foreach (string item6 in GameKeys(item5.title, item5.origin))
					{
						action(dictionary2, item6 + "|" + item5.origin, item4.Key);
					}
					int num = item5.title.IndexOf(':');
					if (num > 3)
					{
						action(dictionary3, GameKey(item5.title.Substring(0, num)) + "|" + item5.origin, item4.Key);
					}
				}
			}
			foreach (Item item7 in list)
			{
				List<string> value2 = null;
				string text2 = null;
				foreach (string item8 in GameKeys(item7.title, item7.origin))
				{
					if (dictionary2.TryGetValue(item8 + "|" + item7.origin, out value2))
					{
						break;
					}
				}
				if (value2 == null)
				{
					int num2 = item7.title.IndexOf(':');
					string key = GameKey((num2 > 3) ? item7.title.Substring(0, num2) : item7.title) + "|" + item7.origin;
					List<string> value3;
					if (dictionary3.TryGetValue(key, out value3) && value3.Count == 1)
					{
						value2 = value3;
					}
				}
				string text3 = GameKey(item7.title) + "|" + item7.origin;
				if (value2 != null)
				{
					string owner = (item7.project.StartsWith("@") ? item7.project.Substring(1) : "");
					text2 = value2.FirstOrDefault((string k) => owner.Length > 0 && k.StartsWith(owner + "/", StringComparison.OrdinalIgnoreCase)) ?? value2.OrderByDescending((string k) => groups[k].Max((Item x) => x.stars)).First();
				}
				if (text2 == null)
				{
					text2 = "t:" + text3;
					if (!groups.ContainsKey(text2))
					{
						groups[text2] = new List<Item>();
					}
				}
				if (item7.project.StartsWith("@"))
				{
					item7.project = "";
				}
				groups[text2].Add(item7);
			}
			Dictionary<string, object> dictionary4 = (File.Exists(HistFile) ? Util.ReadJsonObject(HistFile) : new Dictionary<string, object>());
			string text4 = DateTime.UtcNow.ToString("yyyy-MM-dd");
			string weekAgo = DateTime.UtcNow.AddDays(-7.0).ToString("yyyy-MM-dd");
			string text5 = Util.S(dictionary4, "_inicio");
			if (text5.Length == 0)
			{
				text5 = text4;
				dictionary4["_inicio"] = text4;
			}
			Dictionary<string, long> dictionary5;
			lock (gate)
			{
				dictionary5 = trendingRepos;
			}
			string[] statusOrder = new string[9] { "scenegaming", "recomplauncher", "recompedia", "portedgames", "recompendium", "awesome", "gameport", "allrecomps", "decomps" };
			List<Entry> list3 = new List<Entry>();
			foreach (KeyValuePair<string, List<Item>> item9 in groups)
			{
				List<Item> its = item9.Value.OrderBy((Item i) => (Array.IndexOf(statusOrder, i.src) >= 0) ? Array.IndexOf(statusOrder, i.src) : 99).ToList();
				Entry entry = new Entry();
				entry.key = item9.Key;
				entry.repo = (item9.Key.StartsWith("t:") ? "" : item9.Key);
				Entry entry2 = entry;
				Func<Func<Item, string>, string> func = (Func<Item, string> f) => its.Select(f).FirstOrDefault((string v) => !string.IsNullOrEmpty(v)) ?? "";
				string bestKey = (from i in its
					where i.title.Length > 0
					group i by GameKey(i.title) into x
					orderby x.Count() descending
					select x.Key).FirstOrDefault() ?? "";
				entry2.title = (from i in its
					where GameKey(i.title) == bestKey
					select Regex.Replace(i.title, "\\s*\\((PC|Recomp[^)]*|Port)\\)\\s*$", "", RegexOptions.IgnoreCase)).FirstOrDefault() ?? "";
				entry2.project = func((Item i) => i.project);
				if (entry2.project.Length == 0 && entry2.repo.Length > 0)
				{
					entry2.project = entry2.repo.Split('/')[1];
				}
				entry2.origin = (from i in its
					where i.origin.Length > 0 && i.origin != "other"
					group i by i.origin into x
					orderby x.Sum((Item i) => weight[i.src] + 0.01) descending
					select x.Key).FirstOrDefault() ?? (its.Any((Item i) => i.origin == "other") ? "other" : "");
				entry2.kind = (from i in its
					where i.kind.Length > 0
					group i by i.kind into x
					orderby x.Count() descending
					select x.Key).FirstOrDefault() ?? "";
				entry2.url = ((entry2.repo.Length > 0) ? ("https://github.com/" + entry2.repo) : func((Item i) => i.url));
				entry2.stars = its.Max((Item i) => i.stars);
				entry2.updated = (from i in its
					select i.updated into d
					where d.Length > 0
					select d).DefaultIfEmpty("").Max();
				Item item = (from i in its
					where i.version.Length > 0
					orderby i.versionDate descending
					select i).FirstOrDefault();
				if (item != null)
				{
					entry2.version = item.version;
					entry2.versionDate = item.versionDate;
				}
				List<KeyValuePair<int, double>> list4 = (from i in its
					where i.level >= 0 && weight[i.src] > 0.0
					select new KeyValuePair<int, double>(i.level, weight[i.src])).ToList();
				if (list4.Count > 0)
				{
					double num3 = list4.Sum((KeyValuePair<int, double> v) => v.Value) / 2.0;
					double num4 = 0.0;
					foreach (KeyValuePair<int, double> item10 in list4.OrderBy((KeyValuePair<int, double> v) => v.Key))
					{
						num4 += item10.Value;
						if (num4 >= num3)
						{
							entry2.level = item10.Key;
							break;
						}
					}
				}
				int num5 = Enumerable.Count(its, (Item i) => i.takedown);
				entry2.takedown = num5 >= 2 || (num5 == 1 && Enumerable.Count(its, (Item i) => i.level >= 3 && !i.takedown) == 0);
				if (entry2.takedown)
				{
					entry2.level = 0;
				}
				entry2.status = LevelText(entry2.level);
				entry2.archived = its.Any((Item i) => i.archived);
				DateTime result;
				bool flag = DateTime.TryParse(entry2.updated, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out result) && (DateTime.UtcNow - result).TotalDays > 540.0;
				entry2.abandoned = entry2.archived || Enumerable.Count(its, (Item i) => i.abandoned) >= Math.Max(1, (its.Count + 1) / 2) || flag;
				entry2.ai = its.Any((Item i) => i.ai);
				entry2.targets = string.Join(", ", (from t in its.SelectMany((Item i) => i.targets.Split(new char[2] { ',', '/' }, StringSplitOptions.RemoveEmptyEntries))
					select t.Trim() into t
					where t.Length > 0 && t.Length < 20
					select t).Distinct(StringComparer.OrdinalIgnoreCase).Take(6));
				entry2.needs = func((Item i) => i.needs);
				entry2.desc = func((Item i) => i.desc);
				entry2.descPt = func((Item i) => i.descPt);
				foreach (Item item11 in from x in its
					group x by x.src into x
					select x.First())
				{
					entry2.sources.Add(new Dictionary<string, object>
					{
						{ "id", item11.src },
						{
							"name",
							dictionary[item11.src]
						},
						{ "url", item11.url },
						{ "status", item11.statusRaw }
					});
				}
				entry2.sourceCount = entry2.sources.Count;
				Dictionary<string, object> dictionary7;
				if (!dictionary4.ContainsKey(entry2.key))
				{
					Dictionary<string, object> dictionary6 = new Dictionary<string, object>();
					dictionary6.Add("first", text4);
					dictionary7 = dictionary6;
				}
				else
				{
					dictionary7 = Util.Dict(dictionary4[entry2.key]);
				}
				Dictionary<string, object> dictionary8 = dictionary7;
				entry2.firstSeen = Util.S(dictionary8, "first");
				Dictionary<string, object> dictionary9 = Util.Dict(dictionary8.ContainsKey("stars") ? dictionary8["stars"] : null);
				if (entry2.stars >= 0)
				{
					dictionary9[text4] = entry2.stars;
				}
				foreach (string item12 in dictionary9.Keys.Where((string k) => string.CompareOrdinal(k, DateTime.UtcNow.AddDays(-35.0).ToString("yyyy-MM-dd")) < 0).ToList())
				{
					dictionary9.Remove(item12);
				}
				dictionary8["stars"] = dictionary9;
				dictionary4[entry2.key] = dictionary8;
				string text6 = (from k in dictionary9.Keys
					where string.CompareOrdinal(k, weekAgo) <= 0
					orderby k descending
					select k).FirstOrDefault();
				long result2;
				if (text6 != null && long.TryParse(Util.S(dictionary9, text6), out result2) && entry2.stars >= 0)
				{
					entry2.starsWeek = Math.Max(0L, entry2.stars - result2);
				}
				long value4;
				if (entry2.repo.Length > 0 && dictionary5.TryGetValue(entry2.repo, out value4))
				{
					entry2.trending = true;
					entry2.starsWeek = Math.Max(entry2.starsWeek, value4);
				}
				if (entry2.starsWeek >= 50 || (entry2.stars > 0 && entry2.starsWeek >= Math.Max(10L, entry2.stars / 10)))
				{
					entry2.trending = true;
				}
				entry2.isNew = string.CompareOrdinal(entry2.firstSeen, text5) > 0 && string.CompareOrdinal(entry2.firstSeen, weekAgo) >= 0;
				entry2.recentRelease = entry2.versionDate.Length > 0 && string.CompareOrdinal(entry2.versionDate, DateTime.UtcNow.AddDays(-14.0).ToString("yyyy-MM-dd")) >= 0;
				if (entry2.title.Length > 0)
				{
					list3.Add(entry2);
				}
			}
			try
			{
				Directory.CreateDirectory(Dir);
				Util.AtomicWrite(HistFile, Store.Json().Serialize(dictionary4));
			}
			catch (Exception ex)
			{
				Store.Warn("Radar (histórico): " + ex.Message);
			}
			return (from x in list3
				orderby x.sourceCount descending, x.stars descending
				select x).ToList();
		}

		public static void Start()
		{
			Load();
			Thread thread = new Thread(() =>
			{
				Thread.Sleep(TimeSpan.FromSeconds(120.0));
				while (true)
				{
					try
					{
						if (!Playtime.AnyRunning())
						{
							RunOnce(false);
						}
					}
					catch (Exception ex)
					{
						Store.Warn("Radar: " + ex.Message);
					}
					Thread.Sleep(TimeSpan.FromMinutes(30.0));
				}
			}, 67108864);
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			thread.Name = "Radar";
			Thread thread2 = thread;
			thread2.Start();
		}

		public static void RefreshNow(bool force)
		{
			lock (gate)
			{
				if (running)
				{
					return;
				}
			}
			Thread thread = new Thread(() =>
			{
				try
				{
					RunOnce(force);
				}
				catch (Exception ex)
				{
					Store.Warn("Radar: " + ex.Message);
				}
			}, 67108864);
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			Thread thread2 = thread;
			thread2.Start();
		}

		private static void RunOnce(bool force)
		{
			lock (gate)
			{
				if (running)
				{
					return;
				}
				running = true;
			}
			try
			{
				Dictionary<string, List<Item>> dictionary = new Dictionary<string, List<Item>>();
				Dictionary<string, Health> dictionary2 = new Dictionary<string, Health>();
				string text = Path.Combine(Dir, "agenda.json");
				Dictionary<string, object> dictionary3 = (File.Exists(text) ? Util.ReadJsonObject(text) : new Dictionary<string, object>());
				Stopwatch stopwatch = Stopwatch.StartNew();
				bool flag = force || entries.Count == 0;
				Source[] sources = Sources;
				foreach (Source source in sources)
				{
					Health value;
					lock (gate)
					{
						Radar.health.TryGetValue(source.id, out value);
					}
					DateTime result;
					List<Item> value2;
					if (!force && source.weight > 0.0 && DateTime.TryParse(Util.S(dictionary3, source.id), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result) && DateTime.UtcNow < result && value != null && (value2 = LoadSourceSnapshot(source.id)) != null)
					{
						dictionary[source.id] = value2;
						dictionary2[source.id] = value;
						continue;
					}
					Health health = new Health();
					health.id = source.id;
					health.name = source.name;
					health.site = source.site;
					health.lastTry = DateTime.UtcNow.ToString("o");
					Health health2 = health;
					List<Item> list = null;
					Stopwatch stopwatch2 = Stopwatch.StartNew();
					try
					{
						list = source.read(new Ctx
						{
							src = source,
							h = health2,
							force = force
						});
					}
					catch (Exception ex)
					{
						health2.error = ex.Message;
						Store.Warn("Radar " + source.name + ": " + ex.Message);
					}
					health2.ms = stopwatch2.ElapsedMilliseconds;
					if (source.weight > 0.0 || health2.pagesNet > 0)
					{
						flag = true;
					}
					if (list != null && list.Count == 0 && source.weight > 0.0)
					{
						health2.error = "a página veio sem itens (o site pode ter mudado o formato)";
						Store.Warn("Radar " + source.name + ": " + health2.error);
						list = null;
					}
					if (list == null)
					{
						list = LoadSourceSnapshot(source.id) ?? new List<Item>();
						health2.state = ((list.Count > 0) ? "cópia" : "fora do ar");
						health2.lastOk = ((value != null) ? value.lastOk : "");
					}
					else
					{
						
						string text2;
						if (health2.pagesFailed <= 0 || health2.pagesNet != 0)
						{
							text2 = ((health2.pagesArchive > 0) ? "arquivo" : "ok");
						}
						else
						{
							text2 = ((health2.pagesArchive > 0) ? "arquivo" : "cópia");
						}
						health2.state = text2;
						
						string text3;
						if (health2.pagesNet > 0 || health2.state == "ok")
						{
							text3 = DateTime.UtcNow.ToString("o");
						}
						else
						{
							text3 = ((value != null) ? value.lastOk : "");
						}
						health2.lastOk = text3;
						if (list.Count > 0)
						{
							SaveSourceSnapshot(source.id, list);
						}
					}
					if (health2.state == "ok" && health2.pagesFailed == 0)
					{
						health2.error = "";
					}
					health2.items = list.Count;
					dictionary[source.id] = list;
					dictionary2[source.id] = health2;
					dictionary3[source.id] = DateTime.UtcNow.AddHours((health2.state == "ok") ? source.hours : 1.0).ToString("o");
				}
				try
				{
					Directory.CreateDirectory(Dir);
					Util.AtomicWrite(text, Store.Json().Serialize(dictionary3));
				}
				catch
				{
				}
				if (flag)
				{
					long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
					List<Entry> list2 = Merge(dictionary);
					long num = stopwatch.ElapsedMilliseconds - elapsedMilliseconds;
					Directory.CreateDirectory(Dir);
					Util.AtomicWrite(Path.Combine(Dir, "catalogo.json"), Store.Json().Serialize(new Dictionary<string, object>
					{
						{
							"gerado",
							DateTime.UtcNow.ToString("o")
						},
						{ "entradas", list2 }
					}));
					Util.AtomicWrite(Path.Combine(Dir, "fontes.json"), Store.Json().Serialize(dictionary2.Values.ToList()));
					lock (gate)
					{
						entries = list2;
						Radar.health = dictionary2;
						Version++;
						LastMerge = DateTime.UtcNow.ToString("o");
					}
					Store.Info("Radar: " + list2.Count + " entradas de " + Enumerable.Count(dictionary2.Values, (Health h) => h.items > 0) + " fontes em " + ((double)elapsedMilliseconds / 1000.0).ToString("0.0") + " s de leitura + " + ((double)num / 1000.0).ToString("0.0") + " s de junção" + (dictionary2.Values.Any((Health h) => h.state != "ok") ? (" (" + string.Join(", ", from h in dictionary2.Values
						where h.state != "ok"
						select h.name + ": " + h.state) + ")") : ""));
				}
			}
			finally
			{
				lock (gate)
				{
					running = false;
				}
			}
		}

		private static void SaveSourceSnapshot(string id, List<Item> items)
		{
			try
			{
				Directory.CreateDirectory(Dir);
				Util.AtomicWrite(Path.Combine(Dir, "fonte-" + id + ".json"), Store.Json().Serialize(items));
			}
			catch
			{
			}
		}

		private static List<Item> LoadSourceSnapshot(string id)
		{
			try
			{
				string path = Path.Combine(Dir, "fonte-" + id + ".json");
				return File.Exists(path) ? Store.Json().Deserialize<List<Item>>(File.ReadAllText(path, Encoding.UTF8)) : null;
			}
			catch
			{
				return null;
			}
		}

		private static void Load()
		{
			try
			{
				string path = Path.Combine(Dir, "catalogo.json");
				if (File.Exists(path))
				{
					Dictionary<string, object> dictionary = Util.Dict(Util.ParseJson(File.ReadAllText(path, Encoding.UTF8)));
					List<Entry> list = Store.Json().ConvertToType<List<Entry>>(dictionary.ContainsKey("entradas") ? dictionary["entradas"] : new object[0]);
					lock (gate)
					{
						entries = list;
						LastMerge = Util.S(dictionary, "gerado");
						Version++;
					}
				}
				string path2 = Path.Combine(Dir, "fontes.json");
				if (!File.Exists(path2))
				{
					return;
				}
				List<Health> source = Store.Json().Deserialize<List<Health>>(File.ReadAllText(path2, Encoding.UTF8));
				lock (gate)
				{
					health = source.ToDictionary((Health x) => x.id);
				}
			}
			catch (Exception ex)
			{
				Store.Warn("Radar (abrir base): " + ex.Message);
			}
		}

		public static List<Entry> Entries()
		{
			lock (gate)
			{
				return entries;
			}
		}

		public static object Status()
		{
			lock (gate)
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("entries", entries.Count);
				dictionary.Add("lastMerge", LastMerge);
				dictionary.Add("running", running);
				dictionary.Add("sources", ((IEnumerable<Source>)Sources).Select((Func<Source, object>)((Source s) =>
				{
					Health value;
					health.TryGetValue(s.id, out value);
					return value ?? new Health
					{
						id = s.id,
						name = s.name,
						site = s.site,
						state = "aguardando"
					};
				})).ToList());
				return dictionary;
			}
		}

		public static object List(string view, int limit)
		{
			List<Entry> source = (from e in Entries()
				where e.kind != "tool"
				select e).ToList();
			string weekAgo = DateTime.UtcNow.AddDays(-7.0).ToString("yyyy-MM-dd");
			IEnumerable<Entry> source2;
			switch (view)
			{
			case "new":
				source2 = from e in source
					where e.isNew
					orderby e.firstSeen descending, e.stars descending
					select e;
				break;
			case "trending":
				source2 = from e in source
					where e.trending || e.starsWeek > 0
					orderby e.starsWeek descending, e.stars descending
					select e;
				break;
			case "releases":
				source2 = from e in source
					where e.recentRelease
					orderby e.versionDate descending
					select e;
				break;
			case "promising":
				source2 = from e in source
					where e.level == 2 && !e.abandoned && string.CompareOrdinal(e.updated, weekAgo) >= 0
					orderby e.starsWeek descending, e.stars descending
					select e;
				break;
			case "abandoned":
				source2 = from e in source
					where e.abandoned || e.takedown
					orderby e.stars descending
					select e;
				break;
			default:
				source2 = from e in source
					orderby e.sourceCount descending, e.stars descending
					select e;
				break;
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("items", source2.Take(Math.Max(1, Math.Min(limit, 500))).ToList());
			return dictionary;
		}

		public static Entry ByRepo(string repo)
		{
			if (string.IsNullOrEmpty(repo))
			{
				return null;
			}
			return Entries().FirstOrDefault((Entry e) => e.repo.Equals(repo, StringComparison.OrdinalIgnoreCase));
		}
	}
}
