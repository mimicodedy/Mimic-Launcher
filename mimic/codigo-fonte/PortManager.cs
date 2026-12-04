using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public static class PortManager
	{
		private class QueueItem
		{
			public PortDef def;

			public bool rollback;

			public string tag;
		}

		private static readonly object gate = new object();

		private static readonly string StateFile = Path.Combine(Store.Dir, "ports.json");

		private static readonly string CustomFile = Path.Combine(Store.Dir, "ports-custom.json");

		private static readonly Dictionary<string, PortJob> jobs = new Dictionary<string, PortJob>();

		private static readonly Dictionary<string, string> lastExit = new Dictionary<string, string>();

		private static readonly PortDef[] builtIn = new PortDef[14]
		{
			Def("zelda64recomp", "Zelda64Recomp/Zelda64Recomp", "Zelda 64: Recompiled", "n64", "The Legend of Zelda: Majora's Mask", "ROM americana do Majora's Mask (.z64). O port pede a ROM na primeira vez que abre.", "self"),
			Def("banjorecomp", "BanjoRecomp/BanjoRecomp", "Banjo: Recompiled", "n64", "Banjo-Kazooie", "ROM americana do Banjo-Kazooie (.z64). O port pede a ROM na primeira vez que abre.", "self"),
			Def("shipwright", "HarbourMasters/Shipwright", "Ship of Harkinian", "n64", "The Legend of Zelda: Ocarina of Time", "ROM do Ocarina of Time (.z64). Na primeira vez o port pede a ROM e gera os arquivos dele.", "self"),
			Def("2ship2harkinian", "2ship2harkinian/2ship2harkinian", "2 Ship 2 Harkinian", "n64", "The Legend of Zelda: Majora's Mask", "ROM americana do Majora's Mask (.z64). Na primeira vez o port pede a ROM e gera os arquivos dele.", "self"),
			Def("spaghettikart", "HarbourMasters/SpaghettiKart", "SpaghettiKart", "n64", "Mario Kart 64", "ROM americana do Mario Kart 64 (.z64). Na primeira vez o port pede a ROM e gera os arquivos dele.", "self"),
			Def("starship", "HarbourMasters/Starship", "Starship", "n64", "Star Fox 64", "ROM americana do Star Fox 64 (.z64). Na primeira vez o port pede a ROM e gera os arquivos dele.", "self"),
			DefCopy("perfectdark", "perfect-dark-pc-port/perfect_dark", "Perfect Dark (port nativo)", "n64", "Perfect Dark", "ROM americana do Perfect Dark (.z64, .n64 ou .v64). O mimic copia para a pasta do port.", "data\\pd.ntsc-final.z64", "PD"),
			Def("ghostship", "HarbourMasters/Ghostship", "Ghostship", "n64", "Super Mario 64", "ROM americana do Super Mario 64 (.z64). Na primeira vez o port pede a ROM e gera os arquivos dele.", "self"),
			Def("sm64coopdx", "coop-deluxe/sm64coopdx", "sm64coopdx (multijogador)", "n64", "Super Mario 64", "ROM americana do Super Mario 64 (.z64). O port pede a ROM na primeira vez que abre.", "self"),
			Def("goemon64recomp", "klorfmorf/Goemon64Recomp", "Goemon 64: Recompiled", "n64", "Mystical Ninja Starring Goemon", "ROM americana do Mystical Ninja Starring Goemon (.z64). O port pede a ROM na primeira vez que abre.", "self"),
			DefCopy("soniccd", "RSDKModding/RSDKv3-Decompilation", "Sonic CD (RSDKv3)", "segacd", "Sonic CD", "O arquivo Data.rsdk da sua cópia do Sonic CD remasterizado (2011, Steam ou celular). O mimic copia para a pasta do port.", "Data.rsdk", null),
			DefCopy("sonic12", "RSDKModding/RSDKv4-Decompilation", "Sonic 1 e 2 (RSDKv4)", "genesis", "Sonic the Hedgehog 2", "O arquivo Data.rsdk da sua cópia do Sonic 1 ou Sonic 2 remasterizado (2013, celular ou Sonic Origins). O mimic copia para a pasta do port.", "Data.rsdk", null),
			Def("unleashedrecomp", "hedge-dev/UnleashedRecomp", "Unleashed Recompiled", "x360", "Sonic Unleashed", "Arquivos do Sonic Unleashed de Xbox 360 (e a atualização). O instalador do port pede na primeira vez.", "self"),
			DefArg("dusklight", "TwilitRealm/dusklight", "Dusklight", "gamecube", "The Legend of Zelda: Twilight Princess", "Imagem de disco do Twilight Princess de GameCube ou Wii (.iso ou .rvz).", new string[2] { "--dvd", "{game}" }, new string[2] { "iso", "rvz" }, "GZ2E|GZ2P|GZ2J|RZDE|RZDP|RZDJ")
		};

		private static List<PortDef> combined = new List<PortDef>();

		private static int combinedVersion = -1;

		private static DateTime customStamp = DateTime.MinValue;

		private static int combinedRadar = -1;

		private static readonly Dictionary<string, string> radarSystem = new Dictionary<string, string>
		{
			{ "gc", "gamecube" },
			{ "ds", "nds" },
			{ "dc", "dreamcast" },
			{ "s32x", "sega32x" },
			{ "gb", "gameboy" },
			{ "pc", "pcport" },
			{ "sms", "mastersystem" },
			{ "gg", "gamegear" }
		};

		private static readonly Dictionary<string, string> radarOriginName = new Dictionary<string, string>
		{
			{ "n64", "Nintendo 64" },
			{ "ps1", "PlayStation" },
			{ "ps2", "PlayStation 2" },
			{ "ps3", "PlayStation 3" },
			{ "ps4", "PlayStation 4" },
			{ "ps5", "PlayStation 5" },
			{ "xbox", "Xbox" },
			{ "x360", "Xbox 360" },
			{ "xone", "Xbox One" },
			{ "gc", "GameCube" },
			{ "wii", "Wii" },
			{ "wiiu", "Wii U" },
			{ "switch", "Nintendo Switch" },
			{ "switch2", "Nintendo Switch 2" },
			{ "3ds", "Nintendo 3DS" },
			{ "ds", "Nintendo DS" },
			{ "gba", "Game Boy Advance" },
			{ "gb", "Game Boy" },
			{ "gbc", "Game Boy Color" },
			{ "snes", "Super Nintendo" },
			{ "nes", "NES" },
			{ "genesis", "Genesis" },
			{ "s32x", "32X" },
			{ "saturn", "Saturn" },
			{ "dc", "Dreamcast" },
			{ "psp", "PSP" },
			{ "vita", "PS Vita" },
			{ "pc", "PC" },
			{ "arcade", "Arcade" },
			{ "amiga", "Amiga" },
			{ "pce", "TurboGrafx-16" },
			{ "gg", "Game Gear" },
			{ "other", "Outro" }
		};

		public static DateTime GhBlockedUntil = DateTime.MinValue;

		private static readonly List<QueueItem> queue = new List<QueueItem>();

		private static readonly HashSet<string> cancelled = new HashSet<string>();

		private static bool workerBusy;

		private static readonly Dictionary<string, string> exeHints = new Dictionary<string, string>
		{
			{ "zelda64recomp", "zelda64recomp" },
			{ "banjorecomp", "banjorecomp" },
			{ "shipwright", "^soh$|shipofharkinian" },
			{ "2ship2harkinian", "^2ship" },
			{ "spaghettikart", "spaghett" },
			{ "starship", "^starship" },
			{ "perfectdark", "^pd\\." },
			{ "unleashedrecomp", "unleashedrecomp" },
			{ "dusklight", "dusklight" },
			{ "ghostship", "ghostship" },
			{ "sm64coopdx", "sm64coopdx" },
			{ "goemon64recomp", "goemon64recomp" },
			{ "soniccd", "rsdkv3" },
			{ "sonic12", "rsdkv4" }
		};

		private static readonly HashSet<string> blockedEnv = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PATH", "PATHEXT", "COMSPEC", "SYSTEMROOT", "WINDIR", "TEMP", "TMP", "USERPROFILE", "APPDATA", "LOCALAPPDATA" };

		private static readonly Dictionary<string, object> lastCrash = new Dictionary<string, object>();

		private static PortDef Def(string id, string repo, string name, string system, string game, string needs, string setup)
		{
			PortDef portDef = new PortDef();
			portDef.id = id;
			portDef.repo = repo;
			portDef.name = name;
			portDef.system = system;
			portDef.game = game;
			portDef.needs = needs;
			portDef.setup = setup;
			return portDef;
		}

		private static PortDef DefCopy(string id, string repo, string name, string system, string game, string needs, string target, string check)
		{
			PortDef portDef = Def(id, repo, name, system, game, needs, "copy");
			portDef.target = target;
			portDef.idCheck = check;
			portDef.kinds = (target.EndsWith(".rsdk", StringComparison.OrdinalIgnoreCase) ? new string[1] { "rsdk" } : new string[3] { "z64", "n64", "v64" });
			return portDef;
		}

		private static PortDef DefArg(string id, string repo, string name, string system, string game, string needs, string[] args, string[] kinds, string check)
		{
			PortDef portDef = Def(id, repo, name, system, game, needs, "arg");
			portDef.args = args;
			portDef.kinds = kinds;
			portDef.idCheck = check;
			return portDef;
		}

		public static string PortsDir()
		{
			string text = HubSettings.Get("portsDir");
			if (string.IsNullOrEmpty(text))
			{
				text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ArcadeHub Ports");
			}
			return text;
		}

		private static Dictionary<string, object> State()
		{
			return Util.ReadJsonObject(StateFile);
		}

		private static void SaveState(Dictionary<string, object> s)
		{
			Util.AtomicWrite(StateFile, Store.Json().Serialize(s));
		}

		private static Dictionary<string, object> Rec(string id)
		{
			Dictionary<string, object> dictionary = State();
			if (!dictionary.ContainsKey(id))
			{
				return null;
			}
			return Util.Dict(dictionary[id]);
		}

		public static Dictionary<string, object> RecPublic(string id)
		{
			return Rec(id ?? "");
		}

		public static string FolderOf(string id)
		{
			Dictionary<string, object> dictionary = Rec(id ?? "");
			if (dictionary != null)
			{
				return Util.S(dictionary, "folder");
			}
			return "";
		}

		public static string ExeOf(string id)
		{
			Dictionary<string, object> dictionary = Rec(id ?? "");
			if (dictionary != null)
			{
				return Util.S(dictionary, "exe");
			}
			return "";
		}

		private static void SetRec(string id, Dictionary<string, object> rec)
		{
			lock (gate)
			{
				Dictionary<string, object> dictionary = State();
				if (rec == null)
				{
					dictionary.Remove(id);
				}
				else
				{
					dictionary[id] = rec;
				}
				SaveState(dictionary);
			}
		}

		private static List<PortDef> Customs()
		{
			List<PortDef> list = new List<PortDef>();
			foreach (KeyValuePair<string, object> item in Util.ReadJsonObject(CustomFile))
			{
				Dictionary<string, object> d = Util.Dict(item.Value);
				PortDef portDef = Def(item.Key, Util.S(d, "repo"), Util.S(d, "name"), Util.S(d, "system"), Util.S(d, "game"), "Veja na página do projeto qual arquivo do jogo ele precisa.", "self");
				portDef.custom = true;
				list.Add(portDef);
			}
			return list;
		}

		private static void ApplyRadar(List<PortDef> list, HashSet<string> taken)
		{
			Dictionary<string, Radar.Entry> dictionary = new Dictionary<string, Radar.Entry>(StringComparer.OrdinalIgnoreCase);
			foreach (Radar.Entry item in Radar.Entries())
			{
				if (item.repo.Length > 0 && !dictionary.ContainsKey(item.repo))
				{
					dictionary[item.repo] = item;
				}
			}
			Action<PortDef, Radar.Entry> action = (PortDef d, Radar.Entry e) =>
			{
				d.radarSources = e.sourceCount;
				d.radarNames = string.Join(", ", e.sources.Select((Dictionary<string, object> s) => Util.S(s, "name")));
				d.radarStatus = e.status;
				d.trending = e.trending;
				d.isNew = e.isNew;
				d.starsWeek = e.starsWeek;
				d.descPt = e.descPt;
				d.lastRelease = e.versionDate;
				if (e.stars > d.stars)
				{
					d.stars = e.stars;
				}
				if (d.updated.Length == 0 || string.CompareOrdinal(e.updated, d.updated) > 0)
				{
					d.updated = e.updated;
				}
			};
			foreach (PortDef item2 in list)
			{
				Radar.Entry value;
				if (item2.repo.Length > 0 && dictionary.TryGetValue(item2.repo, out value))
				{
					action(item2, value);
				}
			}
			foreach (Radar.Entry value3 in dictionary.Values)
			{
				if (taken.Contains(value3.repo) || value3.takedown || value3.level == 0 || value3.version.Length == 0 || (value3.kind != "recomp" && value3.kind != "port" && value3.kind != "decomp"))
				{
					continue;
				}
				string text = value3.targets.ToLowerInvariant();
				if (text.Length > 0 && !text.Contains("windows") && !text.Contains("pc") && !text.Contains("win"))
				{
					continue;
				}
				string text2 = "radar-" + Regex.Replace(value3.repo.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
				if (text2.Length > 80)
				{
					text2 = text2.Substring(0, 80).TrimEnd('-');
				}
				if (!taken.Contains(text2) && Regex.IsMatch(text2, "^[a-z0-9][a-z0-9\\-]{0,79}$"))
				{
					string text3 = ((value3.origin.Length > 0) ? value3.origin : "other");
					string value2;
					if (!radarSystem.TryGetValue(text3, out value2))
					{
						value2 = text3;
					}
					PortDef portDef = new PortDef();
					portDef.id = text2;
					portDef.repo = value3.repo;
					portDef.name = ((value3.project.Length > 0) ? value3.project : value3.title);
					portDef.game = value3.title;
					portDef.system = value2;
					portDef.origin = text3;
					portDef.originName = (radarOriginName.ContainsKey(text3) ? radarOriginName[text3] : text3);
					portDef.needs = ((value3.needs.Length > 0) ? value3.needs : "A sua própria cópia do jogo original.");
					portDef.setup = "self";
					portDef.remote = true;
					portDef.assetPattern = "";
					portDef.blurb = ((value3.descPt.Length > 0) ? value3.descPt : value3.desc);
					portDef.description = value3.desc;
					portDef.version = value3.version;
					portDef.released = value3.versionDate;
					portDef.ai = value3.ai;
					portDef.archived = value3.archived;
					portDef.status = (value3.abandoned ? "abandoned" : "");
					portDef.soon = value3.level == 1;
					portDef.radar = true;
					portDef.stars = Math.Max(0L, value3.stars);
					PortDef portDef2 = portDef;
					action(portDef2, value3);
					list.Add(portDef2);
					taken.Add(text2);
					taken.Add(value3.repo);
				}
			}
		}

		public static List<PortDef> All()
		{
			List<PortDef> list = RemoteCatalog.Get();
			DateTime dateTime = (File.Exists(CustomFile) ? File.GetLastWriteTimeUtc(CustomFile) : DateTime.MinValue);
			lock (gate)
			{
				if (combinedVersion == RemoteCatalog.Version && combinedRadar == Radar.Version && dateTime == customStamp && combined.Count > 0)
				{
					return combined;
				}
			}
			List<PortDef> list2 = new List<PortDef>();
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			PortDef[] array = builtIn;
			foreach (PortDef b in array)
			{
				Func<PortDef, bool> predicate = (PortDef x) => x.repo.Equals(b.repo, StringComparison.OrdinalIgnoreCase) || x.id == b.id;
				PortDef portDef = list.FirstOrDefault(predicate);
				if (portDef != null)
				{
					b.cover = portDef.cover;
					b.hero = portDef.hero;
					b.logo = portDef.logo;
					b.icon = portDef.icon;
					b.blurb = portDef.blurb;
					b.description = portDef.description;
					b.about = portDef.about;
					b.tags = portDef.tags;
					b.stars = portDef.stars;
					b.downloads = portDef.downloads;
					b.genre = portDef.genre;
					b.players = portDef.players;
					b.released = portDef.released;
					b.updated = portDef.updated;
					b.added = portDef.added;
					b.first = portDef.first;
					b.ai = portDef.ai;
					b.aiNote = portDef.aiNote;
					b.devVerified = portDef.devVerified;
					b.archived = portDef.archived;
					b.status = portDef.status;
					b.size = portDef.size;
					b.version = portDef.version;
					b.origin = portDef.origin;
					b.originName = portDef.originName;
					b.launcherJson = portDef.launcherJson;
					b.bootHow = portDef.bootHow;
					b.bootFolder = portDef.bootFolder;
					b.bootFlag = portDef.bootFlag;
					b.bootEnv = portDef.bootEnv;
					b.bootWhat = portDef.bootWhat;
					b.bootAccepts = portDef.bootAccepts;
					b.bootRegion = portDef.bootRegion;
					b.bootN64Id = portDef.bootN64Id;
					b.bootN64Rev = portDef.bootN64Rev;
					b.bootContains = portDef.bootContains;
					b.bootStart = portDef.bootStart;
					b.bootStartIs = portDef.bootStartIs;
					b.bootExtract = portDef.bootExtract;
					b.bootArgs = portDef.bootArgs;
					hashSet.Add(portDef.id);
					hashSet.Add(portDef.repo);
				}
				hashSet.Add(b.id);
				hashSet.Add(b.repo);
				list2.Add(b);
			}
			foreach (PortDef item in list)
			{
				if (!hashSet.Contains(item.id) && !hashSet.Contains(item.repo))
				{
					list2.Add(item);
					hashSet.Add(item.id);
					hashSet.Add(item.repo);
				}
			}
			foreach (PortDef item2 in Customs())
			{
				if (!hashSet.Contains(item2.id) && !hashSet.Contains(item2.repo))
				{
					list2.Add(item2);
					hashSet.Add(item2.id);
					hashSet.Add(item2.repo);
				}
			}
			try
			{
				ApplyRadar(list2, hashSet);
			}
			catch (Exception ex)
			{
				Store.Warn("Radar no catálogo: " + ex.Message);
			}
			lock (gate)
			{
				combined = list2;
				combinedVersion = RemoteCatalog.Version;
				combinedRadar = Radar.Version;
				customStamp = dateTime;
				return list2;
			}
		}

		public static PortDef Get(string id)
		{
			PortDef portDef = All().FirstOrDefault((PortDef x) => x.id == id);
			if (portDef == null)
			{
				throw new ApiException("Port não encontrado.", 404);
			}
			return portDef;
		}

		public static object Catalog()
		{
			return Catalog(false);
		}

		public static object Catalog(bool light)
		{
			Dictionary<string, object> dictionary = State();
			List<object> list = new List<object>();
			foreach (PortDef item in All())
			{
				Dictionary<string, object> dictionary2 = (dictionary.ContainsKey(item.id) ? Util.Dict(dictionary[item.id]) : null);
				if (light)
				{
					bool flag;
					lock (gate)
					{
						flag = jobs.ContainsKey(item.id);
					}
					if (dictionary2 == null && !flag)
					{
						continue;
					}
				}
				Dictionary<string, object> dictionary3 = ((dictionary2 == null) ? null : Manifest(Util.S(dictionary2, "folder")));
				string text = item.needs;
				if (dictionary3 != null && dictionary3.ContainsKey("game"))
				{
					string text2 = Util.S(Util.Dict(dictionary3["game"]), "label");
					if (text2.Length > 0)
					{
						text = text2;
					}
				}
				PortJob value;
				lock (gate)
				{
					jobs.TryGetValue(item.id, out value);
				}
				string value2;
				lock (gate)
				{
					lastExit.TryGetValue(item.id, out value2);
				}
				list.Add(new Dictionary<string, object>
				{
					{ "id", item.id },
					{ "repo", item.repo },
					{ "name", item.name },
					{ "system", item.system },
					{ "game", item.game },
					{ "needs", text },
					{
						"setup",
						SetupMode(item, dictionary3)
					},
					{ "custom", item.custom },
					{
						"kinds",
						Kinds(item, dictionary3)
					},
					{
						"installed",
						dictionary2 != null && File.Exists(Util.S(dictionary2, "exe"))
					},
					{
						"tag",
						(dictionary2 == null) ? "" : Util.S(dictionary2, "tag")
					},
					{
						"previous",
						(dictionary2 == null) ? "" : Util.S(dictionary2, "previousTag")
					},
					{
						"verified",
						dictionary2 != null && Util.B(dictionary2, "verified")
					},
					{
						"manifest",
						dictionary3 != null
					},
					{
						"gameCopy",
						(dictionary2 == null) ? "" : Util.S(dictionary2, "gameCopy")
					},
					{
						"ready",
						dictionary2 != null && Ready(item, dictionary2, dictionary3)
					},
					{
						"folder",
						(dictionary2 == null) ? "" : Util.S(dictionary2, "folder")
					},
					{
						"setupState",
						SetupState(item, dictionary2, dictionary3)
					},
					{
						"setupMode",
						SetupMode(item, dictionary3)
					},
					{
						"setupWhat",
						(item.bootWhat.Length > 0) ? item.bootWhat : text
					},
					{
						"setupTarget",
						(item.bootContains.Length > 0) ? string.Join(", ", item.bootContains) : ""
					},
					{ "setupDir", item.bootFolder },
					{
						"adopted",
						dictionary2 != null && Util.B(dictionary2, "adopted")
					},
					{
						"pinned",
						dictionary2 != null && Util.B(dictionary2, "pinned")
					},
					{
						"copyVerified",
						(dictionary2 == null) ? "" : Util.S(dictionary2, "copyVerified")
					},
					{
						"look",
						(dictionary2 == null || Util.S(dictionary2, "look").Length == 0) ? "none" : Util.S(dictionary2, "look")
					},
					{
						"mods",
						Util.Dict(PortMods.Info(item.id)).Count > 1 || Util.B(Util.Dict(PortMods.Info(item.id)), "supported")
					},
					{ "job", value },
					{
						"lastExit",
						value2 ?? ""
					},
					{
						"origin",
						(item.origin.Length > 0) ? item.origin : item.system
					},
					{ "originName", item.originName },
					{ "remote", item.remote },
					{ "blurb", item.blurb },
					{ "stars", item.stars },
					{ "downloads", item.downloads },
					{ "ai", item.ai },
					{ "aiNote", item.aiNote },
					{ "devVerified", item.devVerified },
					{ "soon", item.soon },
					{
						"archived",
						item.archived || item.status == "ended" || item.status == "abandoned"
					},
					{
						"complete",
						item.status == "complete"
					},
					{ "gitlab", item.gitlab },
					{ "setupRequired", item.setupRequired },
					{
						"tags",
						item.tags.Take(4).ToArray()
					},
					{
						"builtIn",
						!item.remote && !item.custom
					},
					{ "released", item.released },
					{
						"updated",
						(item.updated.Length > 0) ? item.updated : item.released
					},
					{ "added", item.added },
					{ "first", item.first },
					{ "radar", item.radar },
					{ "sources", item.radarSources },
					{ "sourceNames", item.radarNames },
					{ "consensus", item.radarStatus },
					{ "trending", item.trending },
					{ "starsWeek", item.starsWeek },
					{ "isNew", item.isNew },
					{ "descPt", item.descPt },
					{ "lastRelease", item.lastRelease }
				});
			}
			Dictionary<string, object> dictionary4 = new Dictionary<string, object>();
			dictionary4.Add("ports", list);
			dictionary4.Add("dir", PortsDir());
			dictionary4.Add("sevenZip", ArchiveInspector.HasSevenZip());
			dictionary4.Add("catalog", RemoteCatalog.Status());
			dictionary4.Add("light", light);
			return dictionary4;
		}

		private static string[] Kinds(PortDef d, Dictionary<string, object> m)
		{
			if (m != null && m.ContainsKey("game"))
			{
				string text = Util.S(Util.Dict(m["game"]), "kind");
				if (text == "folder")
				{
					return new string[0];
				}
				return new string[14]
				{
					"iso", "chd", "cue", "bin", "gdi", "m3u", "rvz", "gcm", "gcz", "wbfs",
					"xiso", "z64", "n64", "v64"
				};
			}
			return d.kinds;
		}

		private static string SetupMode(PortDef d, Dictionary<string, object> m)
		{
			if (m != null && m.ContainsKey("game"))
			{
				return "manifest";
			}
			if (m != null && m.ContainsKey("inputs"))
			{
				return "inputs";
			}
			if (d.bootHow.Length > 0 && (d.remote || d.setup == "self"))
			{
				switch (d.bootHow)
				{
				case "folder":
					return "bootfolder";
				case "flag":
					return "bootflag";
				case "env":
					return "bootenv";
				case "self":
					return "bootself";
				case "setup":
					return "bootsetup";
				case "none":
					return "none";
				}
			}
			return d.setup;
		}

		private static bool PlayedOk(PortDef d, Dictionary<string, object> rec)
		{
			if (Util.B(rec, "setupDone"))
			{
				return true;
			}
			try
			{
				return Playtime.SecondsOf("rport_" + d.id) >= 60.0;
			}
			catch
			{
				return false;
			}
		}

		private static string BootDir(PortDef d, string folder)
		{
			string text = (d.bootFolder ?? "").Trim().Replace('/', '\\').Trim('\\');
			if (text.Length == 0 || text == ".")
			{
				return folder;
			}
			string fullPath = Path.GetFullPath(Path.Combine(folder, text));
			if (!fullPath.StartsWith(Path.GetFullPath(folder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
			{
				return folder;
			}
			return fullPath;
		}

		public static string SetupState(PortDef d, Dictionary<string, object> rec, Dictionary<string, object> m)
		{
			if (rec == null)
			{
				return "";
			}
			if (Ready(d, rec, m))
			{
				return "ready";
			}
			string text = SetupMode(d, m);
			if (!(text == "bootself") && !(text == "bootsetup"))
			{
				return "needsFile";
			}
			return "firstRun";
		}

		private static bool Ready(PortDef d, Dictionary<string, object> rec, Dictionary<string, object> m)
		{
			string text = SetupMode(d, m);
			if (text == "self" || text == "none")
			{
				return true;
			}
			string pfolder = Util.S(rec, "folder");
			switch (text)
			{
			case "bootfolder":
			{
				if (d.bootContains.Length > 0)
				{
					string dir = BootDir(d, pfolder);
					return d.bootContains.All((string c) => File.Exists(Path.Combine(dir, c)) || Directory.Exists(Path.Combine(dir, c)));
				}
				string text3 = Util.S(rec, "gameCopy");
				if (text3.Length <= 0 || (!File.Exists(text3) && !Directory.Exists(text3)))
				{
					return PlayedOk(d, rec);
				}
				return true;
			}
			case "bootflag":
			case "bootenv":
			{
				string text2 = Util.S(rec, "gameCopy");
				if (text2.Length > 0)
				{
					if (!File.Exists(text2))
					{
						return Directory.Exists(text2);
					}
					return true;
				}
				return false;
			}
			case "bootself":
			case "bootsetup":
				return PlayedOk(d, rec);
			case "inputs":
			{
				if (PlayedOk(d, rec))
				{
					return true;
				}
				Dictionary<string, object> dictionary2 = Util.Dict(m.ContainsKey("prepare") ? m["prepare"] : null);
				List<string> list2 = (from x in Util.List(dictionary2.ContainsKey("done") ? dictionary2["done"] : null)
					select Fill((x ?? "").ToString(), pfolder, "") into x
					where x.Length > 0
					select x).ToList();
				if (list2.Count > 0)
				{
					return list2.All((string f) => File.Exists(f) || Directory.Exists(f));
				}
				return false;
			}
			case "copy":
				return File.Exists(Path.Combine(Util.S(rec, "folder"), d.target));
			default:
			{
				string copy = Util.S(rec, "gameCopy");
				bool result = copy.Length > 0 && (File.Exists(copy) || Directory.Exists(copy));
				if (text == "manifest" && m.ContainsKey("prepare"))
				{
					List<string> list = (from x in Util.List(Util.Dict(m["prepare"]).ContainsKey("done") ? Util.Dict(m["prepare"])["done"] : null)
						select Fill((x ?? "").ToString(), Util.S(rec, "folder"), copy)).ToList();
					if (list.Count > 0)
					{
						bool flag = list.All((string f) => File.Exists(f) || Directory.Exists(f));
						Dictionary<string, object> dictionary = (m.ContainsKey("start") ? Util.Dict(m["start"]) : new Dictionary<string, object>());
						bool flag2 = Util.List(dictionary.ContainsKey("args") ? dictionary["args"] : null).Any((object a) => (a ?? "").ToString().Contains("{game}"));
						if (flag)
						{
							if (flag2)
							{
								return result;
							}
							return true;
						}
						return false;
					}
				}
				return result;
			}
			}
		}

		public static void AddCustom(string repo, string name, string system)
		{
			repo = (repo ?? "").Trim().Trim('/');
			Match match = Regex.Match(repo, "github\\.com/([^/\\s]+/[^/\\s#?]+)");
			if (match.Success)
			{
				repo = match.Groups[1].Value;
			}
			if (repo.EndsWith(".git"))
			{
				repo = repo.Substring(0, repo.Length - 4);
			}
			if (!Regex.IsMatch(repo, "^[A-Za-z0-9_.\\-]{1,60}/[A-Za-z0-9_.\\-]{1,100}$"))
			{
				throw new ApiException("Informe o repositório como dono/projeto (ex.: HarbourMasters/Shipwright).", 400);
			}
			if (!Regex.IsMatch(system ?? "", "^[a-z0-9]{1,24}$"))
			{
				throw new ApiException("Escolha o sistema do jogo original.", 400);
			}
			Dictionary<string, object> dictionary = Release(repo, true);
			if (Asset(Util.List(dictionary.ContainsKey("assets") ? dictionary["assets"] : null)) == null)
			{
				throw new ApiException("A última versão deste projeto não tem arquivo .zip/.7z para Windows.", 400);
			}
			string text = "gh-" + Regex.Replace(repo.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
			if (text.Length > 60)
			{
				text = text.Substring(0, 60);
			}
			lock (gate)
			{
				Dictionary<string, object> dictionary2 = Util.ReadJsonObject(CustomFile);
				dictionary2[text] = new Dictionary<string, object>
				{
					{ "repo", repo },
					{
						"name",
						string.IsNullOrEmpty(name) ? repo.Split('/')[1] : name.Trim()
					},
					{ "system", system },
					{ "game", "" }
				};
				Util.AtomicWrite(CustomFile, Store.Json().Serialize(dictionary2));
			}
		}

		public static void RemoveCustom(string id)
		{
			if (Rec(id) != null)
			{
				throw new ApiException("Desinstale o port antes de tirar da lista.", 400);
			}
			lock (gate)
			{
				Dictionary<string, object> dictionary = Util.ReadJsonObject(CustomFile);
				if (dictionary.Remove(id))
				{
					Util.AtomicWrite(CustomFile, Store.Json().Serialize(dictionary));
				}
			}
		}

		private static Dictionary<string, string> GhHeaders()
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			dictionary.Add("Accept", "application/vnd.github+json");
			dictionary.Add("X-GitHub-Api-Version", "2022-11-28");
			// token pessoal opcional do jogador (Configurações): sobe o limite do GitHub de 60 para 5.000 consultas por hora
			string tok = HubSettings.Get("githubToken");
			if (tok.Length > 0) dictionary.Add("Authorization", "Bearer " + tok);
			return dictionary;
		}

		public static Dictionary<string, object> Release(string repo, bool fresh)
		{
			string path = Path.Combine(Store.Dir, "ports-cache", Util.SafeFileName(repo.Replace('/', '_'), 120) + ".json");
			if (!fresh && File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalMinutes < 60.0)
			{
				return Util.Dict(Util.ParseJson(File.ReadAllText(path, Encoding.UTF8)));
			}
			string text;
			try
			{
				if (DateTime.UtcNow < GhBlockedUntil) return ReleaseWithoutApi(repo, path);   /* API bloqueada: nem tenta */
				text = Util.HttpText("https://api.github.com/repos/" + repo + "/releases/latest", 20000, GhHeaders());
			}
			catch (WebException ex)
			{
				HttpWebResponse httpWebResponse = ex.Response as HttpWebResponse;
				if (httpWebResponse != null && httpWebResponse.StatusCode == HttpStatusCode.NotFound)
				{
					throw new ApiException("Esse projeto não existe ou ainda não publicou uma versão no GitHub.", 404);
				}
				if (httpWebResponse != null && (httpWebResponse.StatusCode == HttpStatusCode.Forbidden || httpWebResponse.StatusCode == (HttpStatusCode)429))
				{
					GhBlockedUntil = DateTime.UtcNow.AddMinutes(15.0);
					return ReleaseWithoutApi(repo, path);
				}
				throw new ApiException("Não consegui falar com o GitHub: " + ex.Message, 502);
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, text, Encoding.UTF8);
			return Util.Dict(Util.ParseJson(text));
		}

		/* Limite da API: página pública do GitHub; se nem ela responder, a última versão guardada (de qualquer idade) */
		private static Dictionary<string, object> ReleaseWithoutApi(string repo, string cachePath)
		{
			try
			{
				Dictionary<string, object> d = ReleaseFromWeb(repo, null);
				Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
				File.WriteAllText(cachePath, Store.Json().Serialize(d), Encoding.UTF8);
				return d;
			}
			catch (ApiException) { throw; }
			catch (Exception ex)
			{
				if (File.Exists(cachePath)) return Util.Dict(Util.ParseJson(File.ReadAllText(cachePath, Encoding.UTF8)));
				throw new ApiException("O GitHub limitou as consultas por agora e a página de versões não respondeu (" + ex.Message + "). Tente de novo em alguns minutos.", 429);
			}
		}

		private static Dictionary<string, object> Asset(List<object> assets)
		{
			return Asset(assets, "");
		}

		private static Dictionary<string, object> Asset(List<object> assets, string pattern)
		{
			if (!string.IsNullOrEmpty(pattern) && Regex.IsMatch(pattern, "\\.(zip|7z)$", RegexOptions.IgnoreCase))
			{
				Regex regex = new Regex("^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase);
				foreach (object asset in assets)
				{
					Dictionary<string, object> dictionary = Util.Dict(asset);
					if (regex.IsMatch(Util.S(dictionary, "name")))
					{
						return dictionary;
					}
				}
			}
			Dictionary<string, object> result = null;
			int num = int.MinValue;
			foreach (object asset2 in assets)
			{
				Dictionary<string, object> dictionary2 = Util.Dict(asset2);
				string text = Util.S(dictionary2, "name").ToLowerInvariant();
				if (!Regex.IsMatch(text, "\\.(zip|7z)$") || Regex.IsMatch(text, "debug|symbol|pdb|source|\\.sha256|\\.sig|\\.asc"))
				{
					continue;
				}
				bool flag = Regex.IsMatch(text, "win|windows");
				if (!Regex.IsMatch(text, "linux|mac|osx|darwin|android|switch|appimage|flatpak") || flag)
				{
					int num2 = (flag ? 100 : 0);
					if (Regex.IsMatch(text, "x64|x86_64|amd64|win64|64"))
					{
						num2 += 20;
					}
					if (Regex.IsMatch(text, "arm64|aarch64"))
					{
						num2 -= 200;
					}
					if (Regex.IsMatch(text, "i686|x86(?!_64)|win32"))
					{
						num2 -= 10;
					}
					if (text.EndsWith(".zip"))
					{
						num2 += 5;
					}
					if (num2 > num)
					{
						num = num2;
						result = dictionary2;
					}
				}
			}
			if (num < 0)
			{
				return null;
			}
			return result;
		}

		public static object ReleaseInfo(string id)
		{
			PortDef portDef = Get(id);
			Dictionary<string, object> dictionary = Release(portDef.repo, false);
			Dictionary<string, object> dictionary2 = Asset(Util.List(dictionary.ContainsKey("assets") ? dictionary["assets"] : null), portDef.remote ? portDef.assetPattern : "");
			string text = Util.S(dictionary, "body");
			if (text.Length > 1500)
			{
				text = text.Substring(0, 1500) + "…";
			}
			Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
			dictionary3.Add("tag", Util.S(dictionary, "tag_name"));
			dictionary3.Add("name", Util.S(dictionary, "name"));
			dictionary3.Add("date", Util.S(dictionary, "published_at"));
			dictionary3.Add("notes", text);
			dictionary3.Add("asset", (dictionary2 == null) ? "" : Util.S(dictionary2, "name"));
			dictionary3.Add("size", (dictionary2 == null) ? "0" : Util.S(dictionary2, "size"));
			dictionary3.Add("hasDigest", dictionary2 != null && Util.S(dictionary2, "digest").StartsWith("sha256:"));
			dictionary3.Add("url", "https://github.com/" + portDef.repo);
			return dictionary3;
		}

		public static object Info(string id)
		{
			PortDef portDef = Get(id);
			Dictionary<string, object> dictionary;
			try
			{
				dictionary = new Dictionary<string, object>(Util.Dict(GitInfo(portDef)));
			}
			catch (ApiException ex)
			{
				Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
				dictionary2.Add("error", ex.Message);
				dictionary = dictionary2;
			}
			dictionary["blurb"] = portDef.blurb;
			dictionary["catalogDescription"] = portDef.description;
			dictionary["about"] = portDef.about;
			dictionary["setupSteps"] = portDef.setupSteps;
			dictionary["genre"] = portDef.genre;
			dictionary["players"] = portDef.players;
			dictionary["size"] = portDef.size;
			dictionary["released"] = portDef.released;
			dictionary["downloads"] = portDef.downloads;
			dictionary["aiNote"] = portDef.aiNote;
			dictionary["devVerified"] = portDef.devVerified;
			dictionary["catalogTags"] = portDef.tags;
			if (!dictionary.ContainsKey("stars") || Util.S(dictionary, "stars").Length == 0)
			{
				dictionary["stars"] = portDef.stars;
			}
			return dictionary;
		}

		private static object GitInfo(PortDef d)
		{
			string path = Path.Combine(Store.Dir, "ports-cache", Util.SafeFileName(d.repo.Replace('/', '_'), 120) + ".info2.json");
			if (File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalHours < 6.0)
			{
				return Util.ParseJson(File.ReadAllText(path, Encoding.UTF8));
			}
			bool flag = true;
			Dictionary<string, object> dictionary;
			try
			{
				if (DateTime.UtcNow < GhBlockedUntil)
				{
					throw new InvalidOperationException("limite");
				}
				dictionary = Util.Dict(Util.ParseJson(Util.HttpText("https://api.github.com/repos/" + d.repo, 8000, GhHeaders())));
			}
			catch (Exception ex)
			{
				WebException ex2 = ex as WebException;
				HttpWebResponse httpWebResponse = ((ex2 != null) ? (ex2.Response as HttpWebResponse) : null);
				if (httpWebResponse != null && (httpWebResponse.StatusCode == HttpStatusCode.Forbidden || httpWebResponse.StatusCode == (HttpStatusCode)429))
				{
					GhBlockedUntil = DateTime.UtcNow.AddMinutes(15.0);
				}
				if (File.Exists(path))
				{
					return Util.ParseJson(File.ReadAllText(path, Encoding.UTF8));
				}
				string path2 = Path.Combine(Store.Dir, "ports-cache", Util.SafeFileName(d.repo.Replace('/', '_'), 120) + ".info.json");
				if (File.Exists(path2))
				{
					return Util.ParseJson(File.ReadAllText(path2, Encoding.UTF8));
				}
				dictionary = new Dictionary<string, object>();
				flag = false;
			}
			string text = Util.S(dictionary, "full_name");
			if (text.Length == 0)
			{
				text = d.repo;
			}
			string text2 = Util.S(dictionary, "default_branch");
			if (text2.Length == 0)
			{
				text2 = (flag ? "main" : "HEAD");
			}
			string text3 = "";
			string[] array = new string[2] { "README.md", "readme.md" };
			foreach (string text4 in array)
			{
				try
				{
					text3 = Util.HttpText("https://raw.githubusercontent.com/" + text + "/" + text2 + "/" + text4, 15000, new Dictionary<string, string> { { "X-Conn-Group", "info" } });
				}
				catch (WebException ex3)
				{
					if (!(ex3.Response is HttpWebResponse))
					{
						break;
					}
					continue;
				}
				catch (Exception)
				{
					continue;
				}
				break;
			}
			if (text3.Length == 0 && flag)
			{
				try
				{
					text3 = Util.HttpText("https://api.github.com/repos/" + text + "/readme", 8000, new Dictionary<string, string> { { "Accept", "application/vnd.github.raw+json" } });
				}
				catch
				{
				}
			}
			if (text3.Length > 60000)
			{
				text3 = text3.Substring(0, 60000);
			}
			List<object> list = new List<object>();
			foreach (Match item in Regex.Matches(text3, "!\\[[^\\]]*\\]\\(\\s*<?([^)\\s>]+)>?(?:\\s+\"[^\"]*\")?\\s*\\)|<img[^>]+src=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase))
			{
				string text5 = ((item.Groups[1].Success && item.Groups[1].Value.Length > 0) ? item.Groups[1].Value : item.Groups[2].Value);
				if (text5.StartsWith("./"))
				{
					text5 = text5.Substring(2);
				}
				if (!text5.StartsWith("http"))
				{
					text5 = "https://raw.githubusercontent.com/" + text + "/" + text2 + "/" + text5.TrimStart('/');
				}
				if (text5.Contains("github.com/") && text5.Contains("/blob/"))
				{
					text5 = text5.Replace("github.com/", "raw.githubusercontent.com/").Replace("/blob/", "/");
				}
				if (text5.StartsWith("https://") && !Regex.IsMatch(text5, "shields\\.io|badge|img\\.shields|discord|ko-fi|patreon|\\.svg(\\?|#|$)|gh-light-mode-only|lightmode|light-mode", RegexOptions.IgnoreCase))
				{
					text5 = text5.Split('#')[0];
					if (!list.Contains(text5))
					{
						list.Add(text5);
					}
					if (list.Count >= 12)
					{
						break;
					}
				}
			}
			List<object> list2 = new List<object>();
			foreach (Match item2 in Regex.Matches(text3, "https://[^\\s\"'<>()\\]]+?\\.(?:mp4|webm)(?:\\?[^\\s\"'<>()\\]]*)?|https://github\\.com/user-attachments/assets/[0-9a-f-]{36}|(?:youtube\\.com/watch\\?v=|youtu\\.be/|youtube\\.com/embed/)([A-Za-z0-9_-]{11})", RegexOptions.IgnoreCase))
			{
				string text6 = ((item2.Groups[1].Success && item2.Groups[1].Value.Length > 0) ? ("yt:" + item2.Groups[1].Value) : item2.Value);
				if (!text6.StartsWith("https://github.com/user-attachments/") || !list.Contains(text6))
				{
					if (!list2.Contains(text6))
					{
						list2.Add(text6);
					}
					if (list2.Count >= 6)
					{
						break;
					}
				}
			}
			Dictionary<string, object> d2 = Util.Dict(dictionary.ContainsKey("license") ? dictionary["license"] : null);
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("repo", text);
			dictionary2.Add("description", Util.S(dictionary, "description"));
			dictionary2.Add("stars", Util.S(dictionary, "stargazers_count"));
			dictionary2.Add("license", Util.S(d2, "spdx_id"));
			dictionary2.Add("updated", Util.S(dictionary, "pushed_at"));
			dictionary2.Add("archived", Util.B(dictionary, "archived"));
			dictionary2.Add("topics", Util.List(dictionary.ContainsKey("topics") ? dictionary["topics"] : null));
			dictionary2.Add("homepage", Util.S(dictionary, "homepage"));
			dictionary2.Add("readme", text3);
			dictionary2.Add("images", list);
			dictionary2.Add("videos", list2);
			dictionary2.Add("branch", text2);
			Dictionary<string, object> dictionary3 = dictionary2;
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, Store.Json().Serialize(dictionary3), Encoding.UTF8);
			// sem dados da API ou sem README (rede falhou): tenta de novo em ~1 h em vez de 6 h
			if (!flag || text3.Length == 0)
			{
				File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-5.0));
			}
			return dictionary3;
		}

		public static object CheckUpdates()
		{
			Dictionary<string, object> dictionary = State();
			List<object> list = new List<object>();
			foreach (PortDef item in All())
			{
				if (dictionary.ContainsKey(item.id))
				{
					try
					{
						Dictionary<string, object> d = Util.Dict(dictionary[item.id]);
						string text = Util.S(Release(item.repo, false), "tag_name");
						string text2 = Util.S(d, "tag");
						bool flag = Util.B(d, "pinned");
						list.Add(new Dictionary<string, object>
						{
							{ "id", item.id },
							{ "current", text2 },
							{ "latest", text },
							{ "pinned", flag },
							{
								"update",
								!flag && text.Length > 0 && text != text2
							}
						});
					}
					catch (Exception ex)
					{
						list.Add(new Dictionary<string, object>
						{
							{ "id", item.id },
							{ "error", ex.Message }
						});
					}
				}
			}
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("updates", list);
			return dictionary2;
		}

		public static void StartInstall(string id, bool rollback)
		{
			StartInstall(id, rollback, null);
		}

		public static void StartInstall(string id, bool rollback, string tag)
		{
			PortDef portDef = Get(id);
			if (tag != null && !Regex.IsMatch(tag, "^[A-Za-z0-9_.\\-/+]{1,100}$"))
			{
				throw new ApiException("Versão inválida.", 400);
			}
			if (portDef.soon)
			{
				throw new ApiException("Este port ainda não foi lançado (em breve).", 400);
			}
			if (portDef.gitlab)
			{
				throw new ApiException("Este projeto fica no GitLab: instale pela página do projeto.", 400);
			}
			lock (gate)
			{
				PortJob value;
				if (jobs.TryGetValue(id, out value) && (value.state == "running" || value.state == "queued"))
				{
					throw new ApiException("Este port já está na fila.", 400);
				}
				jobs[id] = new PortJob
				{
					id = id,
					state = "queued",
					message = "Na fila…"
				};
				cancelled.Remove(id);
				queue.Add(new QueueItem
				{
					def = portDef,
					rollback = rollback,
					tag = tag
				});
				if (workerBusy)
				{
					return;
				}
				workerBusy = true;
			}
			Thread thread = new Thread(Worker);
			thread.IsBackground = true;
			thread.Start();
		}

		private static void Worker()
		{
			while (true)
			{
				QueueItem queueItem;
				lock (gate)
				{
					if (queue.Count == 0)
					{
						workerBusy = false;
						break;
					}
					queueItem = queue[0];
					queue.RemoveAt(0);
					PortJob value;
					if (jobs.TryGetValue(queueItem.def.id, out value))
					{
						value.state = "running";
						value.message = "Preparando…";
					}
				}
				RunInstall(queueItem.def, queueItem.rollback, queueItem.tag);
			}
		}

		public static void Cancel(string id)
		{
			lock (gate)
			{
				int num = queue.RemoveAll((QueueItem q) => q.def.id == id);
				PortJob value;
				if (num > 0 && jobs.TryGetValue(id, out value))
				{
					value.state = "failed";
					value.message = "Cancelado.";
					return;
				}
				if (jobs.TryGetValue(id, out value) && value.state == "running")
				{
					cancelled.Add(id);
					value.message = "Cancelando…";
					return;
				}
			}
			throw new ApiException("Nada para cancelar.", 400);
		}

		private static void CheckCancel(string id)
		{
			lock (gate)
			{
				if (cancelled.Contains(id))
				{
					cancelled.Remove(id);
					throw new Exception("Cancelado. Nada foi alterado na instalação.");
				}
			}
		}

		public static object UpdateAll()
		{
			List<string> list = new List<string>();
			foreach (Dictionary<string, object> item in from x in Util.List(Util.Dict(CheckUpdates())["updates"])
				select Util.Dict(x))
			{
				if (Util.B(item, "update"))
				{
					try
					{
						StartInstall(Util.S(item, "id"), false, null);
						list.Add(Util.S(item, "id"));
					}
					catch
					{
					}
				}
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("started", list);
			return dictionary;
		}

		private static Dictionary<string, object> ReleaseByTag(string repo, string tag)
		{
			try
			{
				if (DateTime.UtcNow < GhBlockedUntil) return ReleaseFromWeb(repo, tag);
				return Util.Dict(Util.ParseJson(Util.HttpText("https://api.github.com/repos/" + repo + "/releases/tags/" + Uri.EscapeDataString(tag), 20000, GhHeaders())));
			}
			catch (Exception ex)
			{
				if (IsRateLimit(ex))
				{
					GhBlockedUntil = DateTime.UtcNow.AddMinutes(15.0);
					try { return ReleaseFromWeb(repo, tag); } catch { }
				}
				throw new Exception("Não encontrei a versão " + tag + " no GitHub: " + ex.Message);
			}
		}

		private static bool IsRateLimit(Exception ex)
		{
			WebException we = ex as WebException;
			HttpWebResponse r = (we != null) ? (we.Response as HttpWebResponse) : null;
			return r != null && (r.StatusCode == HttpStatusCode.Forbidden || r.StatusCode == (HttpStatusCode)429);
		}

		/* Sem a API (limite de 60 consultas/hora sem token): lê a página pública de versões do GitHub.
		   /releases/latest redireciona para a tag; /releases/expanded_assets/<tag> lista os arquivos com o SHA-256
		   de cada um. Devolve no mesmo formato da API (tag_name, assets[name, browser_download_url, size, digest]). */
		public static Dictionary<string, object> ReleaseFromWeb(string repo, string tag)
		{
			if (!Regex.IsMatch(repo ?? "", "^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")) throw new Exception("repositório inválido");
			if (string.IsNullOrEmpty(tag))
			{
				HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://github.com/" + repo + "/releases/latest");
				req.AllowAutoRedirect = false;
				req.UserAgent = "mimic-launcher";
				req.Timeout = 20000;
				string loc;
				using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
				{
					loc = resp.Headers["Location"] ?? "";
				}
				Match m = Regex.Match(loc, "/releases/tag/([^/?#]+)");
				if (!m.Success) throw new ApiException("Esse projeto ainda não publicou uma versão no GitHub.", 404);
				tag = Uri.UnescapeDataString(m.Groups[1].Value);
			}
			string html = Util.HttpText("https://github.com/" + repo + "/releases/expanded_assets/" + Uri.EscapeDataString(tag), 20000, new Dictionary<string, string> { { "User-Agent", "mimic-launcher" } });
			List<object> assets = new List<object>();
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string block in Regex.Split(html, "<li\\b", RegexOptions.IgnoreCase))
			{
				Match a = Regex.Match(block, "href=\"(/" + Regex.Escape(repo) + "/releases/download/[^\"]+)\"", RegexOptions.IgnoreCase);
				if (!a.Success) continue;
				string href = WebUtility.HtmlDecode(a.Groups[1].Value);
				if (!seen.Add(href)) continue;
				string name = Uri.UnescapeDataString(href.Substring(href.LastIndexOf('/') + 1));
				Match sha = Regex.Match(block, "sha256:([0-9a-f]{64})", RegexOptions.IgnoreCase);
				assets.Add(new Dictionary<string, object>
				{
					{ "name", name },
					{ "browser_download_url", "https://github.com" + href },
					{ "size", 0 },
					{ "digest", sha.Success ? ("sha256:" + sha.Groups[1].Value.ToLowerInvariant()) : "" }
				});
			}
			if (assets.Count == 0) throw new Exception("a página de versões do GitHub não trouxe arquivos");
			Store.Info("GitHub sem API (limite atingido): versão " + tag + " de " + repo + " lida pela página pública.");
			return new Dictionary<string, object>
			{
				{ "tag_name", tag },
				{ "name", tag },
				{ "body", "" },
				{ "published_at", "" },
				{ "prerelease", false },
				{ "html_url", "https://github.com/" + repo + "/releases/tag/" + Uri.EscapeDataString(tag) },
				{ "assets", assets }
			};
		}

		public static object Releases(string id)
		{
			PortDef portDef = Get(id);
			List<object> list = new List<object>();
			try
			{
				foreach (object item in Util.List(Util.ParseJson(Util.HttpText("https://api.github.com/repos/" + portDef.repo + "/releases?per_page=15", 20000, GhHeaders()))))
				{
					Dictionary<string, object> dictionary = Util.Dict(item);
					if (!Util.B(dictionary, "draft"))
					{
						Dictionary<string, object> dictionary2 = Asset(Util.List(dictionary.ContainsKey("assets") ? dictionary["assets"] : null), portDef.remote ? portDef.assetPattern : "");
						list.Add(new Dictionary<string, object>
						{
							{
								"tag",
								Util.S(dictionary, "tag_name")
							},
							{
								"name",
								Util.S(dictionary, "name")
							},
							{
								"beta",
								Util.B(dictionary, "prerelease")
							},
							{
								"date",
								Util.S(dictionary, "published_at")
							},
							{
								"windows",
								dictionary2 != null
							}
						});
					}
				}
			}
			catch (Exception ex)
			{
				throw new ApiException("Não consegui listar as versões: " + ex.Message, 502);
			}
			Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
			dictionary3.Add("releases", list);
			return dictionary3;
		}

		private static void Report(string id, int pct, string msg)
		{
			lock (gate)
			{
				PortJob value;
				if (jobs.TryGetValue(id, out value))
				{
					value.percent = pct;
					value.message = msg;
				}
			}
		}

		private static void Finish(string id, string state, string msg)
		{
			lock (gate)
			{
				PortJob value;
				if (jobs.TryGetValue(id, out value))
				{
					value.state = state;
					value.message = msg;
					value.percent = ((state == "done") ? 100 : value.percent);
				}
			}
		}

		private static void RunInstall(PortDef d, bool rollback, string wantTag)
		{
			string text = null;
			try
			{
				Dictionary<string, object> dictionary = Rec(d.id);
				string text2 = ((dictionary != null && Util.B(dictionary, "adopted") && Directory.Exists(Util.S(dictionary, "folder"))) ? Util.S(dictionary, "folder") : Path.Combine(PortsDir(), Util.SafeFileName(d.id, 60)));
				string text3 = Path.Combine(PortsDir(), "_versoes", Util.SafeFileName(d.id, 60));
				string text4 = "";
				bool flag = false;
				string text5;
				string text6;
				if (rollback)
				{
					if (dictionary == null || Util.S(dictionary, "previousTag").Length == 0)
					{
						throw new Exception("Não há versão anterior guardada.");
					}
					text5 = Util.S(dictionary, "previousTag");
					text6 = Util.S(dictionary, "previousArchive");
					if (!File.Exists(text6))
					{
						throw new Exception("O arquivo da versão anterior não está mais guardado.");
					}
					flag = Util.B(dictionary, "previousVerified");
				}
				else
				{
					Report(d.id, 2, (wantTag == null) ? "Consultando a versão mais recente no GitHub…" : ("Consultando a versão " + wantTag + " no GitHub…"));
					Dictionary<string, object> dictionary2 = ((wantTag == null) ? Release(d.repo, true) : ReleaseByTag(d.repo, wantTag));
					text5 = Util.S(dictionary2, "tag_name");
					Dictionary<string, object> dictionary3 = Asset(Util.List(dictionary2.ContainsKey("assets") ? dictionary2["assets"] : null), d.remote ? d.assetPattern : "");
					if (dictionary3 == null)
					{
						throw new Exception("A versão " + text5 + " não tem arquivo .zip/.7z para Windows.");
					}
					string text7 = Util.S(dictionary3, "browser_download_url");
					Match match = Regex.Match(Util.S(dictionary2, "html_url"), "^https://github\\.com/([^/]+/[^/]+)/releases/");
					string text8 = (match.Success ? match.Groups[1].Value : d.repo);
					if (!text7.StartsWith("https://github.com/" + text8 + "/releases/download/", StringComparison.OrdinalIgnoreCase))
					{
						throw new Exception("O endereço do arquivo não é da release oficial do projeto.");
					}
					string text9 = Util.S(dictionary3, "digest");
					Directory.CreateDirectory(text3);
					text6 = Path.Combine(text3, Util.SafeFileName(text5, 60) + "__" + Util.SafeFileName(Util.S(dictionary3, "name"), 120));
					Download(d.id, text7, text6, long.Parse((Util.S(dictionary3, "size") == "") ? "0" : Util.S(dictionary3, "size")));
					Report(d.id, 82, "Conferindo o arquivo (SHA-256)…");
					text4 = Util.Sha256File(text6);
					if (text9.StartsWith("sha256:"))
					{
						if (!string.Equals(text9.Substring(7), text4, StringComparison.OrdinalIgnoreCase))
						{
							File.Delete(text6);
							throw new Exception("O arquivo baixado não confere com o SHA-256 informado pelo GitHub. Nada foi instalado.");
						}
						flag = true;
					}
				}
				CheckCancel(d.id);
				if (dictionary != null)
				{
					Report(d.id, 85, "Guardando seus saves antes de atualizar…");
					try
					{
						List<string> roots;
						List<string> list = SaveFiles(d.id, out roots);
						if (list.Count > 0)
						{
							SaveBackups.Backup("rport_" + d.id, list, "antes-de-atualizar");
						}
					}
					catch (Exception ex)
					{
						Store.Warn("Backup antes de atualizar o port " + d.id + ": " + ex.Message);
					}
				}
				Report(d.id, 88, "Descompactando…");
				text = Path.Combine(PortsDir(), "_tmp_" + Util.SafeFileName(d.id, 40) + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
				Extract(text6, text);
				string src = Unwrap(text);
				Report(d.id, 94, "Instalando em " + text2 + "…");
				CopyOver(src, text2);
				string path = Path.Combine(text2, "recomplauncher.json");
				if (!File.Exists(path) && d.launcherJson.Length > 0)
				{
					File.WriteAllText(path, d.launcherJson, new UTF8Encoding(false));
				}
				string text10 = FindExe(d, text2);
				if (text10.Length == 0)
				{
					throw new Exception("Instalado, mas não encontrei o programa do port na pasta.");
				}
				Dictionary<string, object> dictionary4 = dictionary ?? new Dictionary<string, object>();
				if (dictionary != null && !rollback && Util.S(dictionary, "tag") != text5)
				{
					dictionary4["previousTag"] = Util.S(dictionary, "tag");
					dictionary4["previousArchive"] = Util.S(dictionary, "archive");
					dictionary4["previousVerified"] = Util.B(dictionary, "verified");
				}
				if (rollback)
				{
					dictionary4["previousTag"] = Util.S(dictionary, "tag");
					dictionary4["previousArchive"] = Util.S(dictionary, "archive");
					dictionary4["previousVerified"] = Util.B(dictionary, "verified");
				}
				dictionary4["repo"] = d.repo;
				dictionary4["tag"] = text5;
				dictionary4["folder"] = text2;
				dictionary4["exe"] = text10;
				dictionary4["archive"] = text6;
				dictionary4["verified"] = flag;
				dictionary4["installed"] = DateTime.UtcNow.ToString("o");
				if (!rollback)
				{
					dictionary4["pinned"] = wantTag != null;
				}
				if (text4.Length > 0)
				{
					dictionary4["sha256"] = text4;
				}
				SetRec(d.id, dictionary4);
				CleanArchives(text3, text6, Util.S(dictionary4, "previousArchive"));
				Store.Info("Port " + d.id + " instalado: " + text5 + (flag ? " (SHA-256 conferido)" : " (sem SHA-256 do GitHub)"));
				Finish(d.id, "done", (rollback ? "Voltou para " : "Instalado: ") + text5 + (flag ? " · SHA-256 conferido" : " · o GitHub não informou SHA-256 deste arquivo"));
			}
			catch (Exception ex2)
			{
				Store.Warn("Port " + d.id + ": " + ex2.Message);
				Finish(d.id, "failed", ex2.Message);
			}
			finally
			{
				try
				{
					if (text != null && Directory.Exists(text))
					{
						Directory.Delete(text, true);
					}
				}
				catch
				{
				}
			}
		}

		private static void Download(string id, string url, string file, long expected)
		{
			string text = file + ".part";
			HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
			httpWebRequest.UserAgent = "ArcadeHub/" + HubInfo.Version;
			httpWebRequest.Timeout = 30000;
			httpWebRequest.ReadWriteTimeout = 60000;
			using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
			{
				using (Stream stream = httpWebResponse.GetResponseStream())
				{
					using (FileStream fileStream = new FileStream(text, FileMode.Create, FileAccess.Write))
					{
						long num = ((expected > 0) ? expected : httpWebResponse.ContentLength);
						long num2 = 0L;
						if (num > 4294967296L)
						{
							throw new Exception("Arquivo grande demais.");
						}
						byte[] array = new byte[65536];
						DateTime dateTime = DateTime.MinValue;
						int num3;
						while ((num3 = stream.Read(array, 0, array.Length)) > 0)
						{
							bool flag;
							lock (gate)
							{
								flag = cancelled.Contains(id);
							}
							if (flag)
							{
								fileStream.Close();
								try
								{
									File.Delete(text);
								}
								catch
								{
								}
								CheckCancel(id);
							}
							fileStream.Write(array, 0, num3);
							num2 += num3;
							if ((DateTime.UtcNow - dateTime).TotalMilliseconds > 300.0)
							{
								dateTime = DateTime.UtcNow;
								int val = ((num > 0) ? ((int)(5.0 + 75.0 * (double)num2 / (double)num)) : 40);
								Report(id, Math.Min(80, val), "Baixando do GitHub: " + num2 / 1048576 + " MB" + ((num > 0) ? (" de " + num / 1048576 + " MB") : ""));
							}
						}
					}
				}
			}
			if (File.Exists(file))
			{
				File.Delete(file);
			}
			File.Move(text, file);
		}

		private static void Extract(string archive, string dest)
		{
			Directory.CreateDirectory(dest);
			string value = Path.GetFullPath(dest).TrimEnd('\\') + "\\";
			if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				using (ZipArchive zipArchive = ZipFile.OpenRead(archive))
				{
					foreach (ZipArchiveEntry entry in zipArchive.Entries)
					{
						string fullPath = Path.GetFullPath(Path.Combine(dest, entry.FullName));
						if (fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase))
						{
							if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
							{
								Directory.CreateDirectory(fullPath);
							}
							else
							{
								Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
								entry.ExtractToFile(fullPath, true);
							}
						}
					}
					return;
				}
			}
			string text = ArchiveInspector.FindSevenZip();
			if (string.IsNullOrEmpty(text))
			{
				throw new Exception("Este port vem em .7z: instale o 7-Zip e tente de novo.");
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(text, "x -y -bd \"-o" + dest + "\" \"" + archive + "\"");
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			using (Process process = Process.Start(processStartInfo))
			{
				process.StandardOutput.ReadToEnd();
				if (!process.WaitForExit(600000))
				{
					try
					{
						process.Kill();
					}
					catch
					{
					}
					throw new Exception("A extração demorou demais.");
				}
				if (process.ExitCode != 0)
				{
					throw new Exception("O 7-Zip não conseguiu abrir o arquivo (código " + process.ExitCode + ").");
				}
			}
		}

		private static string Unwrap(string dir)
		{
			string text = dir;
			for (int i = 0; i < 2; i++)
			{
				string[] files = Directory.GetFiles(text);
				string[] directories = Directory.GetDirectories(text);
				if (files.Length != 0 || directories.Length != 1)
				{
					break;
				}
				text = directories[0];
			}
			return text;
		}

		private static void CopyOver(string src, string dest)
		{
			Directory.CreateDirectory(dest);
			string[] directories = Directory.GetDirectories(src, "*", SearchOption.AllDirectories);
			foreach (string text in directories)
			{
				Directory.CreateDirectory(Path.Combine(dest, text.Substring(src.Length).TrimStart('\\')));
			}
			string[] files = Directory.GetFiles(src, "*", SearchOption.AllDirectories);
			foreach (string text2 in files)
			{
				string text3 = Path.Combine(dest, text2.Substring(src.Length).TrimStart('\\'));
				try
				{
					File.Copy(text2, text3, true);
				}
				catch (IOException)
				{
					throw new Exception("Não consegui substituir " + Path.GetFileName(text3) + ". Feche o port e tente de novo.");
				}
			}
		}

		private static void CleanArchives(string keepDir, string current, string previous)
		{
			try
			{
				string[] files = Directory.GetFiles(keepDir);
				foreach (string text in files)
				{
					if (!string.Equals(text, current, StringComparison.OrdinalIgnoreCase) && !string.Equals(text, previous, StringComparison.OrdinalIgnoreCase))
					{
						File.Delete(text);
					}
				}
			}
			catch
			{
			}
		}

		public static void CleanOrphanArchives()
		{
			try
			{
				string path = Path.Combine(PortsDir(), "_versoes");
				if (!Directory.Exists(path))
				{
					return;
				}
				HashSet<string> hashSet = new HashSet<string>(from d in All()
					where Rec(d.id) != null
					select Util.SafeFileName(d.id, 60), StringComparer.OrdinalIgnoreCase);
				string[] directories = Directory.GetDirectories(path);
				foreach (string path2 in directories)
				{
					if (hashSet.Contains(Path.GetFileName(path2)))
					{
						continue;
					}
					DateTime dateTime = Directory.GetFiles(path2).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(Directory.GetLastWriteTimeUtc(path2))
						.Max();
					if (!((DateTime.UtcNow - dateTime).TotalHours < 1.0))
					{
						try
						{
							Directory.Delete(path2, true);
							Store.Info("Download antigo apagado de _versoes: " + Path.GetFileName(path2));
						}
						catch
						{
						}
					}
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
		}

		private static string FindExe(PortDef d, string root)
		{
			Dictionary<string, object> dictionary = Manifest(root);
			if (dictionary != null && dictionary.ContainsKey("start"))
			{
				foreach (object item in Util.List(Util.Dict(dictionary["start"]).ContainsKey("program") ? Util.Dict(dictionary["start"])["program"] : null))
				{
					string text = (item ?? "").ToString();
					if (text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
					{
						string fullPath = Path.GetFullPath(Path.Combine(root, text.Replace('/', '\\')));
						if (fullPath.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
						{
							return fullPath;
						}
					}
				}
			}
			string bad = "unins|setup|install|crash|update|redist|vc_redist|dxsetup|7z|helper|launcher_updater";
			string[] tokens = (from x in Regex.Split(d.repo.Split('/')[1].ToLowerInvariant(), "[^a-z0-9]+")
				where x.Length > 2
				select x).ToArray();
			return (from f in Directory.GetFiles(root, "*.exe", SearchOption.AllDirectories)
				where f.Substring(root.Length).Count((char c) => c == '\\') <= 3 && !Regex.IsMatch(Path.GetFileName(f).ToLowerInvariant(), bad)
				orderby tokens.Count((string t) => Path.GetFileName(f).ToLowerInvariant().Contains(t)) descending, f.Substring(root.Length).Count((char c) => c == '\\'), new FileInfo(f).Length descending
				select f).FirstOrDefault() ?? "";
		}

		public static object AdoptScan(string folder)
		{
			folder = Path.GetFullPath(folder ?? "");
			if (!Directory.Exists(folder))
			{
				throw new ApiException("Pasta não encontrada.", 400);
			}
			List<string> list = (from f in Directory.GetFiles(folder, "*.exe", SearchOption.AllDirectories)
				where f.Substring(folder.Length).Count((char c) => c == '\\') <= 3 && !Regex.IsMatch(Path.GetFileName(f).ToLowerInvariant(), "unins|setup|crash|update|redist|vc_redist|dxsetup")
				select f).Take(40).ToList();
			if (list.Count == 0)
			{
				throw new ApiException("Não encontrei nenhum programa (.exe) nessa pasta.", 400);
			}
			Dictionary<string, object> dictionary = Manifest(folder);
			string text = ((dictionary == null) ? "" : Util.S(dictionary, "repo"));
			List<object> list2 = new List<object>();
			foreach (PortDef item in All())
			{
				int num = 0;
				if (text.Length > 0 && text.Equals(item.repo, StringComparison.OrdinalIgnoreCase))
				{
					num += 100;
				}
				string value;
				exeHints.TryGetValue(item.id, out value);
				foreach (string item2 in list)
				{
					string text2 = Path.GetFileNameWithoutExtension(item2).ToLowerInvariant().Replace(" ", "");
					if (value != null && Regex.IsMatch(text2, value))
					{
						num += 50;
					}
					if (text2.Replace("-", "").Replace("_", "").Contains(item.repo.Split('/')[1].ToLowerInvariant().Replace("-", "").Replace("_", "")))
					{
						num += 30;
					}
				}
				if (num > 0)
				{
					list2.Add(new Dictionary<string, object>
					{
						{ "id", item.id },
						{ "name", item.name },
						{ "score", num },
						{
							"installed",
							Rec(item.id) != null
						}
					});
				}
			}
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("folder", folder);
			dictionary2.Add("exes", list);
			dictionary2.Add("manifestRepo", text);
			dictionary2.Add("suggestions", list2.OrderByDescending((object x) => Util.Dict(x)["score"]).ToList());
			return dictionary2;
		}

		public static object AdoptFind()
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			List<string> list = new List<string>();
			list.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
			list.Add(Path.Combine(folderPath, "Downloads"));
			list.Add(Environment.GetFolderPath(Environment.SpecialFolder.Personal));
			list.Add(Path.Combine(folderPath, "Games"));
			list.Add(Path.Combine(folderPath, "Jogos"));
			List<string> list2 = list;
			DriveInfo[] drives = DriveInfo.GetDrives();
			foreach (DriveInfo driveInfo in drives)
			{
				try
				{
					if (driveInfo.DriveType == DriveType.Fixed && driveInfo.IsReady)
					{
						string[] array = new string[5] { "Games", "Jogos", "Recomps", "Ports", "Emuladores" };
						foreach (string path in array)
						{
							list2.Add(Path.Combine(driveInfo.RootDirectory.FullName, path));
						}
					}
				}
				catch
				{
				}
			}
			string portsRoot = "";
			try
			{
				portsRoot = Path.GetFullPath(PortsDir()).TrimEnd('\\') + "\\";
			}
			catch
			{
			}
			HashSet<string> managed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (PortDef item in All())
			{
				Dictionary<string, object> dictionary = Rec(item.id);
				if (dictionary != null)
				{
					managed.Add(Path.GetFullPath(Util.S(dictionary, "folder")).TrimEnd('\\'));
				}
			}
			List<object> found = new List<object>();
			HashSet<string> seenFolder = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			DateTime until = DateTime.UtcNow.AddSeconds(8.0);
			Regex bad = new Regex("unins|setup|install|crash|update|redist|vc_redist|dxsetup|7z|helper", RegexOptions.IgnoreCase);
			Action<string, int> walk = null;
			walk = (string dir, int depth) =>
			{
				if (!(DateTime.UtcNow > until) && found.Count < 30)
				{
					string text;
					try
					{
						text = Path.GetFullPath(dir).TrimEnd('\\');
					}
					catch
					{
						return;
					}
					if (portsRoot.Length <= 0 || !(text + "\\").StartsWith(portsRoot, StringComparison.OrdinalIgnoreCase))
					{
						List<string> list3;
						try
						{
							list3 = (from f in Directory.GetFiles(text, "*.exe")
								where !bad.IsMatch(Path.GetFileName(f))
								select f).ToList();
						}
						catch
						{
							return;
						}
						if (list3.Count > 0 && !managed.Contains(text) && seenFolder.Add(text))
						{
							List<Dictionary<string, object>> list4 = SuggestFor(text, list3);
							if (list4.Count > 0)
							{
								Dictionary<string, object> dictionary3 = list4[0];
								PortDef portDef = Get(Util.S(dictionary3, "id"));
								string text2 = FindExe(portDef, text);
								if (text2.Length == 0)
								{
									text2 = list3.OrderByDescending((string f) => new FileInfo(f).Length).First();
								}
								string text3 = "";
								Dictionary<string, object> dictionary4 = Manifest(text);
								if (dictionary4 != null)
								{
									text3 = Util.S(dictionary4, "version");
								}
								if (text3.Length == 0)
								{
									try
									{
										FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(text2);
										text3 = (versionInfo.ProductVersion ?? versionInfo.FileVersion ?? "").Trim();
									}
									catch
									{
									}
								}
								found.Add(new Dictionary<string, object>
								{
									{ "folder", text },
									{ "exe", text2 },
									{
										"exes",
										list3.Take(12).ToList()
									},
									{ "version", text3 },
									{ "id", portDef.id },
									{ "name", portDef.name },
									{ "repo", portDef.repo },
									{
										"score",
										dictionary3["score"]
									},
									{
										"manifest",
										dictionary4 != null
									},
									{
										"installed",
										Rec(portDef.id) != null
									},
									{
										"others",
										list4.Skip(1).Take(5).ToList()
									}
								});
								return;
							}
						}
						if (depth < 2)
						{
							try
							{
								string[] directories = Directory.GetDirectories(text);
								foreach (string text4 in directories)
								{
									string text5 = Path.GetFileName(text4).ToLowerInvariant();
									if (!text5.StartsWith(".") && !(text5 == "node_modules") && !(text5 == "$recycle.bin"))
									{
										walk(text4, depth + 1);
									}
								}
							}
							catch
							{
							}
						}
					}
				}
			};
			foreach (string item2 in list2.Where((string x) => !string.IsNullOrEmpty(x) && Directory.Exists(x)).Distinct(StringComparer.OrdinalIgnoreCase))
			{
				walk(item2, 0);
			}
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("found", found);
			return dictionary2;
		}

		private static List<Dictionary<string, object>> SuggestFor(string folder, List<string> exes)
		{
			Dictionary<string, object> dictionary = Manifest(folder);
			string text = ((dictionary == null) ? "" : Util.S(dictionary, "repo"));
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			foreach (PortDef item in All())
			{
				int num = 0;
				if (text.Length > 0 && text.Equals(item.repo, StringComparison.OrdinalIgnoreCase))
				{
					num += 100;
				}
				string value;
				exeHints.TryGetValue(item.id, out value);
				string text2 = item.repo.Split('/')[1].ToLowerInvariant().Replace("-", "").Replace("_", "");
				foreach (string ex in exes)
				{
					string text3 = Path.GetFileNameWithoutExtension(ex).ToLowerInvariant().Replace(" ", "");
					if (value != null && Regex.IsMatch(text3, value))
					{
						num += 50;
					}
					string text4 = text3.Replace("-", "").Replace("_", "");
					if (text2.Length > 3 && (text4.Contains(text2) || (text4.Length > 5 && text2.Contains(text4))))
					{
						num += 30;
					}
				}
				if (num > 0)
				{
					list.Add(new Dictionary<string, object>
					{
						{ "id", item.id },
						{ "name", item.name },
						{ "score", num },
						{
							"installed",
							Rec(item.id) != null
						}
					});
				}
			}
			return list.OrderByDescending((Dictionary<string, object> x) => (int)x["score"]).ToList();
		}

		public static void Adopt(string id, string folder, string exe)
		{
			PortDef portDef = Get(id);
			if (Rec(id) != null)
			{
				throw new ApiException("Este port já está na sua lista. Desinstale ou tire da lista antes.", 400);
			}
			folder = Path.GetFullPath(folder ?? "");
			exe = Path.GetFullPath(exe ?? "");
			if (!Directory.Exists(folder) || !File.Exists(exe) || !exe.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				throw new ApiException("Escolha um programa que esteja dentro da pasta do port.", 400);
			}
			SetRec(id, new Dictionary<string, object>
			{
				{ "repo", portDef.repo },
				{ "tag", "local" },
				{ "folder", folder },
				{ "exe", exe },
				{ "verified", false },
				{ "adopted", true },
				{
					"installed",
					DateTime.UtcNow.ToString("o")
				}
			});
		}

		public static void Uninstall(string id)
		{
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				throw new ApiException("Este port não está instalado.", 400);
			}
			if (Util.B(dictionary, "adopted"))
			{
				SetRec(id, null);
				return;
			}
			string fullPath = Path.GetFullPath(Util.S(dictionary, "folder"));
			string value = Path.GetFullPath(PortsDir()).TrimEnd('\\') + "\\";
			if (!fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase))
			{
				throw new ApiException("A pasta do port está fora da pasta de ports; apague manualmente.", 400);
			}
			try
			{
				List<string> roots;
				List<string> list = SaveFiles(id, out roots);
				if (list.Count > 0)
				{
					SaveBackups.Backup("rport_" + id, list, "antes-de-desinstalar");
				}
			}
			catch (Exception ex)
			{
				Store.Warn("Backup antes de desinstalar " + id + ": " + ex.Message);
			}
			if (Directory.Exists(fullPath))
			{
				Directory.Delete(fullPath, true);
			}
			string path = Path.Combine(PortsDir(), "_versoes", Util.SafeFileName(id, 60));
			try
			{
				if (Directory.Exists(path))
				{
					Directory.Delete(path, true);
				}
			}
			catch
			{
			}
			SetRec(id, null);
		}

		public static Dictionary<string, object> Manifest(string folder)
		{
			if (string.IsNullOrEmpty(folder))
			{
				return null;
			}
			string text = Path.Combine(folder, "recomplauncher.json");
			try
			{
				if (!File.Exists(text) || new FileInfo(text).Length > 1048576)
				{
					return null;
				}
				Dictionary<string, object> dictionary = Util.Dict(Util.ParseJson(File.ReadAllText(text, Encoding.UTF8)));
				return (Util.S(dictionary, "format") == "1") ? dictionary : null;
			}
			catch (Exception ex)
			{
				Store.Warn("recomplauncher.json inválido em " + folder + ": " + ex.Message);
				return null;
			}
		}

		private static string Fill(string s, string install, string game)
		{
			string newValue = Path.Combine(install, "recompdata");
			string text = s.Replace("{install}", install).Replace("{data}", newValue).Replace("{documents}", Environment.GetFolderPath(Environment.SpecialFolder.Personal))
				.Replace("{local}", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
				.Replace("{config}", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))
				.Replace("{appdata}", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))
				.Replace("{home}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
				.Replace("{pad}", "xbox");
			if (game != null)
			{
				text = text.Replace("{game}", game);
			}
			return text;
		}

		private static byte[] ReadHead(string file, int n)
		{
			using (FileStream fileStream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
			{
				byte[] array = new byte[Math.Min(n, (int)Math.Min(2147483647L, fileStream.Length))];
				int num;
				for (int i = 0; i < array.Length; i += num)
				{
					num = fileStream.Read(array, i, array.Length - i);
					if (num <= 0)
					{
						break;
					}
				}
				return array;
			}
		}

		private static byte[] N64ToZ64(byte[] data)
		{
			if (data.Length < 64)
			{
				throw new ApiException("Isso não parece uma ROM de Nintendo 64.", 400);
			}
			uint num = (uint)((data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3]);
			byte[] array = (byte[])data.Clone();
			switch (num)
			{
			case 2151092800u:
				return array;
			case 931151890u:
			{
				for (int j = 0; j + 1 < array.Length; j += 2)
				{
					byte b = array[j];
					array[j] = array[j + 1];
					array[j + 1] = b;
				}
				return array;
			}
			case 1074935680u:
			{
				for (int i = 0; i + 3 < array.Length; i += 4)
				{
					Array.Reverse(array, i, 4);
				}
				return array;
			}
			default:
				throw new ApiException("Isso não parece uma ROM de Nintendo 64.", 400);
			}
		}

		public static object Setup(string id, string path)
		{
			PortDef portDef = Get(id);
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				throw new ApiException("Instale o port primeiro.", 400);
			}
			string text = Util.S(dictionary, "folder");
			Dictionary<string, object> dictionary2 = Manifest(text);
			string text2 = SetupMode(portDef, dictionary2);
			path = Path.GetFullPath(path ?? "");
			bool flag = Directory.Exists(path);
			if (!flag && !File.Exists(path))
			{
				throw new ApiException("Arquivo não encontrado.", 400);
			}
			string text3 = (flag ? "" : Path.GetExtension(path).TrimStart('.').ToLowerInvariant());
			string text4 = "";
			switch (text2)
			{
			case "bootfolder":
			case "bootflag":
			case "bootenv":
			{
				int num;
				if (!flag)
				{
					switch (text3)
					{
					default:
						num = ((portDef.bootN64Id.Length > 0 && text3 == "rom") ? 1 : 0);
						break;
					case "z64":
					case "n64":
					case "v64":
						num = 1;
						break;
					}
				}
				else
				{
					num = 0;
				}
				bool flag2 = (byte)num != 0;
				byte[] array = null;
				if (flag2)
				{
					if (new FileInfo(path).Length > 268435456)
					{
						throw new ApiException("Arquivo grande demais para uma ROM de N64.", 400);
					}
					array = N64ToZ64(File.ReadAllBytes(path));
					string text5 = Encoding.ASCII.GetString(array, 60, 2);
					char c = (char)array[62];
					string text6 = c.ToString();
					if (portDef.bootN64Id.Length > 0 && text5 != portDef.bootN64Id)
					{
						throw new ApiException("Essa ROM é de outro jogo (código " + text5 + "). O port precisa de: " + portDef.bootWhat, 400);
					}
					if (portDef.bootRegion.Length > 0 && !portDef.bootRegion.Contains(text6))
					{
						throw new ApiException("Essa ROM é de outra região (" + text6 + "). O port precisa de: " + portDef.bootWhat, 400);
					}
					if (portDef.bootN64Rev >= 0 && array[63] != portDef.bootN64Rev)
					{
						text4 = "A versão da ROM (1." + array[63] + ") é diferente da que o port pede (1." + portDef.bootN64Rev + "); pode não funcionar.";
					}
				}
				if (text2 == "bootfolder")
				{
					string text7 = BootDir(portDef, text);
					Directory.CreateDirectory(text7);
					if (flag)
					{
						if (portDef.bootContains.Length > 0 && !portDef.bootContains.All((string path4) => File.Exists(Path.Combine(path, path4)) || Directory.Exists(Path.Combine(path, path4))))
						{
							throw new ApiException("Essa pasta não tem " + string.Join(", ", portDef.bootContains) + ". Escolha a pasta certa do jogo.", 400);
						}
						if (!Path.GetFullPath(path).TrimEnd('\\').Equals(text7.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
						{
							long num2 = Directory.GetFiles(path, "*", SearchOption.AllDirectories).Sum((string f) => new FileInfo(f).Length);
							if (num2 > 12884901888L)
							{
								throw new ApiException("A pasta é grande demais para copiar (" + (num2 >> 30) + " GB). Mova-a para " + text7 + ".", 400);
							}
							string[] files = Directory.GetFiles(path, "*", SearchOption.AllDirectories);
							foreach (string text8 in files)
							{
								string text9 = Path.Combine(text7, text8.Substring(Path.GetFullPath(path).TrimEnd('\\').Length + 1));
								Directory.CreateDirectory(Path.GetDirectoryName(text9));
								File.Copy(text8, text9, true);
							}
						}
					}
					else
					{
						if (portDef.bootExtract.Length > 0 && (text3 == "iso" || text3 == "xiso"))
						{
							throw new ApiException("Este port precisa dos arquivos extraídos do disco (" + portDef.bootExtract + "). Extraia a imagem e escolha a pasta.", 400);
						}
						string path2 = ((portDef.bootContains.Length == 1) ? portDef.bootContains[0] : Path.GetFileName(path));
						string text10 = Path.Combine(text7, path2);
						if (!Path.GetFullPath(text10).StartsWith(Path.GetFullPath(text).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
						{
							throw new ApiException("Destino inválido.", 400);
						}
						Directory.CreateDirectory(Path.GetDirectoryName(text10));
						if (array != null)
						{
							File.WriteAllBytes(text10, array);
						}
						else
						{
							if (new FileInfo(path).Length > 8589934592L)
							{
								throw new ApiException("Arquivo grande demais.", 400);
							}
							File.Copy(path, text10, true);
						}
					}
					dictionary["gameCopy"] = path;
					if (array != null)
					{
						dictionary["copyVerified"] = VerifyCopy(portDef.system, Crc.OfBytes(array));
					}
					SetRec(id, dictionary);
					Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
					dictionary3.Add("ok", true);
					dictionary3.Add("note", ((text4.Length > 0) ? (text4 + " ") : "") + "Arquivo pronto na pasta do port. Pode jogar.");
					return dictionary3;
				}
				dictionary["gameCopy"] = path;
				if (array != null)
				{
					dictionary["copyVerified"] = VerifyCopy(portDef.system, Crc.OfBytes(array));
				}
				SetRec(id, dictionary);
				Dictionary<string, object> dictionary4 = new Dictionary<string, object>();
				dictionary4.Add("ok", true);
				dictionary4.Add("note", ((text4.Length > 0) ? (text4 + " ") : "") + "Pronto: o mimic passa o arquivo ao port quando você jogar.");
				return dictionary4;
			}
			case "manifest":
			{
				Dictionary<string, object> dictionary6 = Util.Dict(dictionary2["game"]);
				string text13 = Util.S(dictionary6, "kind");
				if (text13 == "iso" && flag)
				{
					throw new ApiException("Este port pede um arquivo de imagem, não uma pasta.", 400);
				}
				if (text13 == "folder" && !flag)
				{
					throw new ApiException("Este port pede a pasta do jogo, não um arquivo.", 400);
				}
				Dictionary<string, object> dictionary7 = Util.Dict(dictionary6.ContainsKey("check") ? dictionary6["check"] : null);
				string text14 = Util.S(dictionary7, "file");
				if (text14.Length > 0 && flag && !File.Exists(Path.Combine(path, text14)))
				{
					throw new ApiException("A pasta escolhida não tem " + text14 + ". Confira se é o jogo certo.", 400);
				}
				List<object> list = Util.List(dictionary7.ContainsKey("ids") ? dictionary7["ids"] : null);
				if (list.Count > 0 && !flag)
				{
					text4 = CheckDiscId(path, text3, list.Select((object x) => (x ?? "").ToString()).ToArray());
				}
				dictionary["gameCopy"] = path;
				dictionary["copyVerified"] = "";
				if (!flag && new FileInfo(path).Length <= 2147483648u)
				{
					string text15 = Crc.OfFile(path);
					foreach (object item in Util.List(dictionary6.ContainsKey("dumps") ? dictionary6["dumps"] : null))
					{
						if (Util.S(Util.Dict(item), "crc32").Equals(text15, StringComparison.OrdinalIgnoreCase))
						{
							dictionary["copyVerified"] = Util.S(Util.Dict(item), "name");
						}
					}
					if (Util.S(dictionary, "copyVerified").Length == 0)
					{
						dictionary["copyVerified"] = VerifyCopy(portDef.system, text15);
					}
				}
				if (dictionary2.ContainsKey("prepare"))
				{
					SetRec(id, dictionary);
					StartPrepare(portDef, text, path, Util.Dict(dictionary2["prepare"]));
					Dictionary<string, object> dictionary8 = new Dictionary<string, object>();
					dictionary8.Add("ok", true);
					dictionary8.Add("note", "Preparando o jogo… acompanhe a barra de progresso.");
					return dictionary8;
				}
				break;
			}
			case "copy":
			{
				if (flag || !portDef.kinds.Contains(text3))
				{
					throw new ApiException("Escolha o arquivo (" + string.Join(", ", portDef.kinds.Select((string k) => "." + k)) + ").", 400);
				}
				if (!portDef.kinds.Contains("z64"))
				{
					byte[] array2 = ReadHead(path, 4);
					if (text3 == "rsdk" && (array2.Length != 4 || array2[0] != 82 || array2[1] != 83 || array2[2] != 68 || array2[3] != 75))
					{
						throw new ApiException("Esse arquivo não parece um Data.rsdk.", 400);
					}
					if (new FileInfo(path).Length > 2147483648u)
					{
						throw new ApiException("Arquivo grande demais.", 400);
					}
					string text11 = Path.Combine(text, portDef.target);
					Directory.CreateDirectory(Path.GetDirectoryName(text11));
					File.Copy(path, text11, true);
					dictionary["gameCopy"] = path;
					SetRec(id, dictionary);
					Dictionary<string, object> dictionary5 = new Dictionary<string, object>();
					dictionary5.Add("ok", true);
					dictionary5.Add("note", "Arquivo copiado para a pasta do port.");
					return dictionary5;
				}
				if (new FileInfo(path).Length > 268435456)
				{
					throw new ApiException("Arquivo grande demais para uma ROM de N64.", 400);
				}
				byte[] array3 = N64ToZ64(File.ReadAllBytes(path));
				string text12 = Encoding.ASCII.GetString(array3, 60, 2);
				if (!string.IsNullOrEmpty(portDef.idCheck) && text12 != portDef.idCheck)
				{
					throw new ApiException("Essa ROM é de outro jogo (código " + text12 + "). O port precisa do " + portDef.game + ".", 400);
				}
				if (array3[62] != 69)
				{
					text4 = "A ROM não é a versão americana; o port pode não funcionar com ela.";
				}
				string path3 = Path.Combine(text, portDef.target);
				Directory.CreateDirectory(Path.GetDirectoryName(path3));
				File.WriteAllBytes(path3, array3);
				dictionary["gameCopy"] = path;
				dictionary["copyVerified"] = VerifyCopy(portDef.system, Crc.OfBytes(array3));
				break;
			}
			case "arg":
				if (flag || !portDef.kinds.Contains(text3))
				{
					throw new ApiException("Escolha a imagem do jogo (" + string.Join(", ", portDef.kinds.Select((string k) => "." + k)) + ").", 400);
				}
				if (!string.IsNullOrEmpty(portDef.idCheck))
				{
					text4 = CheckDiscId(path, text3, portDef.idCheck.Split('|'));
				}
				dictionary["gameCopy"] = path;
				dictionary["copyVerified"] = ((new FileInfo(path).Length <= 2147483648u && text3 == "iso") ? VerifyCopy(portDef.system, Crc.OfFile(path)) : "");
				break;
			default:
				dictionary["gameCopy"] = path;
				text4 = "Este port pede o arquivo do jogo dentro dele mesmo; o caminho fica anotado só como lembrete.";
				break;
			}
			SetRec(id, dictionary);
			Dictionary<string, object> dictionary9 = new Dictionary<string, object>();
			dictionary9.Add("ok", true);
			dictionary9.Add("note", text4);
			return dictionary9;
		}

		public static object Inputs(string id)
		{
			PortDef d = Get(id);
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				throw new ApiException("Instale o port primeiro.", 400);
			}
			Dictionary<string, object> dictionary2 = Manifest(Util.S(dictionary, "folder"));
			if (dictionary2 == null || !dictionary2.ContainsKey("inputs"))
			{
				throw new ApiException("Este port não usa arquivos nomeados.", 400);
			}
			Dictionary<string, object> d2 = Util.Dict(dictionary.ContainsKey("inputs") ? dictionary["inputs"] : null);
			Dictionary<string, string> dictionary3 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				foreach (string item in Directory.GetFiles(Util.S(dictionary, "folder"), "*.ini").Take(10))
				{
					string[] array = File.ReadAllLines(item);
					foreach (string input in array)
					{
						Match match = Regex.Match(input, "^\\s*([A-Za-z0-9_.\\-]+)\\s*=\\s*(.+?)\\s*$");
						if (match.Success && (File.Exists(match.Groups[2].Value) || Directory.Exists(match.Groups[2].Value)))
						{
							dictionary3[match.Groups[1].Value] = match.Groups[2].Value;
						}
					}
				}
			}
			catch
			{
			}
			List<object> list = new List<object>();
			foreach (object item2 in Util.List(dictionary2["inputs"]))
			{
				Dictionary<string, object> dictionary4 = Util.Dict(item2);
				string iid = Util.S(dictionary4, "id");
				string text = Util.S(dictionary4, "shared");
				string text2 = Util.S(d2, iid);
				if (text2.Length == 0 && text.Length > 0)
				{
					text2 = HubSettings.Get("shared." + text);
				}
				if (text2.Length == 0)
				{
					string text3 = dictionary3.Keys.FirstOrDefault((string x) => x.Equals(iid, StringComparison.OrdinalIgnoreCase) || x.StartsWith(iid + "_", StringComparison.OrdinalIgnoreCase));
					if (text3 != null)
					{
						text2 = dictionary3[text3];
					}
				}
				if (text2.Length > 0 && text.Length > 0 && HubSettings.Get("shared." + text).Length == 0 && File.Exists(text2))
				{
					HubSettings.Set("shared." + text, text2);
				}
				List<string> list2 = new List<string>();
				bool flag = false;
				foreach (object item3 in Util.List(dictionary4.ContainsKey("formats") ? dictionary4["formats"] : null))
				{
					Dictionary<string, object> dictionary5 = Util.Dict(item3);
					if (Util.S(dictionary5, "type") == "folder")
					{
						flag = true;
					}
					list2.AddRange(from x in Util.List(dictionary5.ContainsKey("extensions") ? dictionary5["extensions"] : null)
						select (x ?? "").ToString().ToLowerInvariant());
				}
				if (text.EndsWith("keys", StringComparison.OrdinalIgnoreCase) && list2.Count == 0)
				{
					list2.Add("keys");
				}
				list.Add(new Dictionary<string, object>
				{
					{ "id", iid },
					{
						"label",
						Util.S(dictionary4, "label")
					},
					{
						"role",
						Util.S(dictionary4, "role")
					},
					{
						"optional",
						Util.B(dictionary4, "optional")
					},
					{ "shared", text },
					{ "extensions", list2 },
					{ "folder", flag },
					{ "value", text2 },
					{
						"ok",
						text2.Length > 0 && (File.Exists(text2) || Directory.Exists(text2))
					}
				});
			}
			Dictionary<string, object> dictionary6 = (dictionary2.ContainsKey("prepare") ? Util.Dict(dictionary2["prepare"]) : null);
			Dictionary<string, object> dictionary7 = new Dictionary<string, object>();
			dictionary7.Add("inputs", list);
			dictionary7.Add("prepare", dictionary6 != null);
			dictionary7.Add("prepareLabel", (dictionary6 == null) ? "" : Util.S(dictionary6, "label"));
			dictionary7.Add("ready", Ready(d, dictionary, dictionary2));
			return dictionary7;
		}

		public static void SetInput(string id, string input, string path)
		{
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				throw new ApiException("Instale o port primeiro.", 400);
			}
			Dictionary<string, object> dictionary2 = Util.Dict(Inputs(id));
			Dictionary<string, object> dictionary3 = (from x in Util.List(dictionary2["inputs"])
				select Util.Dict(x)).FirstOrDefault((Dictionary<string, object> x) => Util.S(x, "id") == input);
			if (dictionary3 == null)
			{
				throw new ApiException("Arquivo desconhecido para este port.", 400);
			}
			if (path.Length > 0)
			{
				path = Path.GetFullPath(path);
				bool flag = Directory.Exists(path);
				if (!flag && !File.Exists(path))
				{
					throw new ApiException("Arquivo não encontrado.", 404);
				}
				if (flag && !Util.B(dictionary3, "folder"))
				{
					throw new ApiException("Aqui vai um arquivo, não uma pasta.", 400);
				}
				List<string> list = (from x in Util.List(dictionary3["extensions"])
					select (x ?? "").ToString()).ToList();
				string item = (flag ? "" : Path.GetExtension(path).TrimStart('.').ToLowerInvariant());
				if (!flag && list.Count > 0 && !list.Contains(item))
				{
					throw new ApiException("Esse arquivo não é do tipo pedido (" + string.Join(", ", list.Select((string e) => "." + e)) + ").", 400);
				}
			}
			Dictionary<string, object> dictionary4 = Util.Dict(dictionary.ContainsKey("inputs") ? dictionary["inputs"] : null);
			if (path.Length > 0)
			{
				dictionary4[input] = path;
			}
			else
			{
				dictionary4.Remove(input);
			}
			dictionary["inputs"] = dictionary4;
			dictionary.Remove("setupDone");
			SetRec(id, dictionary);
			string text = Util.S(dictionary3, "shared");
			if (text.Length > 0 && path.Length > 0)
			{
				HubSettings.Set("shared." + text, path);
			}
		}

		public static void PrepareInputs(string id)
		{
			PortDef d = Get(id);
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				throw new ApiException("Instale o port primeiro.", 400);
			}
			string folder = Util.S(dictionary, "folder");
			Dictionary<string, object> dictionary2 = Manifest(folder);
			if (dictionary2 == null || !dictionary2.ContainsKey("prepare"))
			{
				throw new ApiException("Este port não tem etapa de preparação.", 400);
			}
			Dictionary<string, object> dictionary3 = Util.Dict(Inputs(id));
			Dictionary<string, string> vals = new Dictionary<string, string>();
			foreach (Dictionary<string, object> item in from x in Util.List(dictionary3["inputs"])
				select Util.Dict(x))
			{
				string text = Util.S(item, "value");
				if (!Util.B(item, "ok") && !Util.B(item, "optional"))
				{
					throw new ApiException("Falta escolher: " + Util.S(item, "label"), 400);
				}
				vals[Util.S(item, "id")] = (Util.B(item, "ok") ? text : "");
			}
			Dictionary<string, object> dictionary4 = new Dictionary<string, object>(Util.Dict(dictionary2["prepare"]));
			dictionary4["args"] = (from x in Util.List(dictionary4.ContainsKey("args") ? dictionary4["args"] : null)
				select (x ?? "").ToString() into a
				select Regex.Replace(a, "\\{input:([a-z0-9_\\-]+)\\}", (Match mm) =>
				{
					string value;
					return (!vals.TryGetValue(mm.Groups[1].Value, out value) || value.Length <= 0) ? "{vazio}" : value;
				}) into a
				where !a.Contains("{vazio}")
				select a).Cast<object>().ToList();
			StartPrepare(d, folder, Util.S(dictionary, "gameCopy"), dictionary4);
		}

		private static void StartPrepare(PortDef d, string folder, string game, Dictionary<string, object> prep)
		{
			string exe = "";
			foreach (object item in Util.List(prep.ContainsKey("program") ? prep["program"] : null))
			{
				string fullPath = Path.GetFullPath(Path.Combine(folder, (item ?? "").ToString().Replace('/', '\\')));
				if (fullPath.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) && fullPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
				{
					exe = fullPath;
					break;
				}
			}
			if (exe.Length == 0)
			{
				throw new ApiException("A etapa de preparação deste port não tem programa para Windows.", 400);
			}
			List<string> args = (from x in Util.List(prep.ContainsKey("args") ? prep["args"] : null)
				select Fill((x ?? "").ToString(), folder, game) into a
				where !Regex.IsMatch(a, "\\{[a-z_:]+\\}")
				select a).ToList();
			int timeout;
			if (!int.TryParse(Util.S(prep, "timeout"), out timeout) || timeout <= 0)
			{
				timeout = 1800;
			}
			lock (gate)
			{
				jobs[d.id] = new PortJob
				{
					id = d.id,
					state = "running",
					message = "Preparando: " + ((Util.S(prep, "label").Length > 0) ? Util.S(prep, "label") : "etapa do desenvolvedor")
				};
			}
			Thread thread = new Thread(() =>
			{
				string text = Path.Combine(folder, ".recomplauncher-tmp");
				try
				{
					if (Directory.Exists(text))
					{
						Directory.Delete(text, true);
					}
					Directory.CreateDirectory(text);
					string text2 = Path.Combine(folder, "recompdata");
					Directory.CreateDirectory(text2);
					ProcessStartInfo processStartInfo = new ProcessStartInfo(exe, string.Join(" ", args.Select(Quote)));
					processStartInfo.WorkingDirectory = Path.GetDirectoryName(exe);
					processStartInfo.UseShellExecute = false;
					processStartInfo.CreateNoWindow = true;
					processStartInfo.RedirectStandardOutput = true;
					processStartInfo.RedirectStandardError = true;
					processStartInfo.EnvironmentVariables["RECOMPLAUNCHER"] = "1";
					processStartInfo.EnvironmentVariables["RECOMPLAUNCHER_DATA"] = text2;
					processStartInfo.EnvironmentVariables["TEMP"] = text;
					processStartInfo.EnvironmentVariables["TMP"] = text;
					processStartInfo.EnvironmentVariables["TMPDIR"] = text;
					foreach (KeyValuePair<string, object> item2 in Util.Dict(prep.ContainsKey("env") ? prep["env"] : null))
					{
						if (Regex.IsMatch(item2.Key, "^[A-Za-z_][A-Za-z0-9_]{0,60}$") && !blockedEnv.Contains(item2.Key))
						{
							processStartInfo.EnvironmentVariables[item2.Key] = Fill((item2.Value ?? "").ToString(), folder, game);
						}
					}
					using (Process process = Process.Start(processStartInfo))
					{
						process.ErrorDataReceived += (object s, DataReceivedEventArgs e) =>
						{
						};
						process.BeginErrorReadLine();
						DateTime dateTime = DateTime.UtcNow.AddSeconds(timeout);
						string input;
						while ((input = process.StandardOutput.ReadLine()) != null)
						{
							Match match = Regex.Match(input, "^\\s*progress\\s+([0-9.]+)\\s*(.*)$", RegexOptions.IgnoreCase);
							double result;
							if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
							{
								Report(d.id, (int)Math.Max(0.0, Math.Min(99.0, result * 100.0)), "Preparando: " + match.Groups[2].Value);
							}
							if (DateTime.UtcNow > dateTime)
							{
								try
								{
									process.Kill();
								}
								catch
								{
								}
								throw new Exception("A preparação passou do tempo limite.");
							}
						}
						process.WaitForExit();
						if (process.ExitCode != 0)
						{
							throw new Exception("A etapa de preparação parou com código " + process.ExitCode + ".");
						}
					}
					try
					{
						Dictionary<string, object> dictionary = Rec(d.id);
						if (dictionary != null)
						{
							dictionary["setupDone"] = true;
							SetRec(d.id, dictionary);
						}
					}
					catch
					{
					}
					Finish(d.id, "done", "Preparação concluída.");
				}
				catch (Exception ex)
				{
					Store.Warn("Preparação de " + d.id + ": " + ex.Message);
					Finish(d.id, "failed", ex.Message);
				}
				finally
				{
					try
					{
						if (Directory.Exists(text))
						{
							Directory.Delete(text, true);
						}
					}
					catch
					{
					}
				}
			});
			thread.IsBackground = true;
			thread.Start();
		}

		private static string VerifyCopy(string system, string crc)
		{
			try
			{
				foreach (string item in RomRules.OnlineDatNames(system))
				{
					string text = RomRules.DownloadDat(item);
					if (string.IsNullOrEmpty(text))
					{
						continue;
					}
					DatIndex datIndex = DatIndex.ForFile(text);
					if (datIndex != null)
					{
						DatGame datGame = datIndex.Vote(new List<string> { crc.ToLowerInvariant() });
						if (datGame != null)
						{
							return (datGame.Description.Length > 0) ? datGame.Description : datGame.Name;
						}
					}
				}
			}
			catch (Exception ex)
			{
				Store.Warn("Verificar cópia: " + ex.Message);
			}
			return "";
		}

		private static string CheckDiscId(string path, string ext, string[] ids)
		{
			if (ext != "iso" && ext != "gcm")
			{
				return "Formato " + ext.ToUpperInvariant() + ": o mimic não confere o disco; o port confere ao abrir.";
			}
			string got = Encoding.ASCII.GetString(ReadHead(path, 4));
			if (ids.Any((string x) => got.StartsWith(x, StringComparison.OrdinalIgnoreCase)))
			{
				return "Disco conferido: " + got + ".";
			}
			throw new ApiException("Essa imagem é de outro jogo (ID " + got + ").", 400);
		}

		public static object Suggest(string id, List<string> candidates)
		{
			PortDef portDef = Get(id);
			List<object> list = new List<object>();
			foreach (string item in candidates.Take(200))
			{
				try
				{
					string fullPath = Path.GetFullPath(item);
					if (!File.Exists(fullPath))
					{
						continue;
					}
					string value = Path.GetExtension(fullPath).TrimStart('.').ToLowerInvariant();
					if (portDef.kinds.Length <= 0 || portDef.kinds.Contains(value))
					{
						list.Add(new Dictionary<string, object>
						{
							{ "path", fullPath },
							{
								"name",
								Path.GetFileName(fullPath)
							}
						});
						if (list.Count >= 8)
						{
							break;
						}
					}
				}
				catch
				{
				}
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("items", list);
			return dictionary;
		}

		public static void Launch(string id, string gameId, string title)
		{
			Launch(id, gameId, title, false);
		}

		public static void MarkReady(string id, bool ready)
		{
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				throw new ApiException("Este port não está instalado.", 400);
			}
			if (ready)
			{
				dictionary["setupDone"] = true;
			}
			else
			{
				dictionary.Remove("setupDone");
			}
			SetRec(id, dictionary);
		}

		public static void Launch(string id, string gameId, string title, bool firstRunOk)
		{
			PortDef portDef = Get(id);
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				throw new ApiException("Este port ainda não está instalado.", 400);
			}
			string folder = Util.S(dictionary, "folder");
			string exe = Util.S(dictionary, "exe");
			if (!File.Exists(exe))
			{
				throw new ApiException("O programa do port sumiu da pasta. Reinstale pela Central de Ports.", 400);
			}
			Dictionary<string, object> dictionary2 = Manifest(folder);
			string text = SetupState(portDef, dictionary, dictionary2);
			if (text == "needsFile")
			{
				throw new ApiException("SETUP: falta o arquivo do jogo. " + ((portDef.bootWhat.Length > 0) ? portDef.bootWhat : portDef.needs), 409);
			}
			if (text == "firstRun" && !firstRunOk)
			{
				throw new ApiException("FIRSTRUN: na primeira vez o próprio jogo pede: " + ((portDef.bootWhat.Length > 0) ? portDef.bootWhat : portDef.needs), 428);
			}
			string text2 = Util.S(dictionary, "gameCopy");
			List<string> list = new List<string>();
			Dictionary<string, string> dictionary3 = new Dictionary<string, string>();
			Dictionary<string, object> dictionary4 = ((dictionary2 != null && dictionary2.ContainsKey("start")) ? Util.Dict(dictionary2["start"]) : null);
			IEnumerable<string> enumerable;
			if (dictionary4 != null && dictionary4.ContainsKey("args"))
			{
				enumerable = from x in Util.List(dictionary4["args"])
					select (x ?? "").ToString();
			}
			else
			{
				enumerable = ((portDef.setup == "arg") ? portDef.args : new string[0]);
			}
			foreach (string item in enumerable)
			{
				if (!item.Contains("{game}") || text2.Length != 0)
				{
					string text3 = Fill(item, folder, text2);
					if (!Regex.IsMatch(text3, "\\{[a-z_:]+\\}"))
					{
						list.Add(text3);
					}
				}
			}
			if (dictionary4 != null && dictionary4.ContainsKey("env"))
			{
				foreach (KeyValuePair<string, object> item2 in Util.Dict(dictionary4["env"]))
				{
					if (Regex.IsMatch(item2.Key, "^[A-Za-z_][A-Za-z0-9_]{0,60}$") && !blockedEnv.Contains(item2.Key))
					{
						dictionary3[item2.Key] = Fill((item2.Value ?? "").ToString(), folder, text2);
					}
				}
			}
			if (dictionary4 == null)
			{
				string[] bootArgs = portDef.bootArgs;
				foreach (string s in bootArgs)
				{
					string text4 = Fill(s, folder, text2);
					if (!Regex.IsMatch(text4, "\\{[a-z_:]+\\}"))
					{
						list.Add(text4);
					}
				}
				string text5 = SetupMode(portDef, dictionary2);
				if (text5 == "bootflag" && text2.Length > 0 && portDef.bootFlag.Length > 0 && !list.Contains(portDef.bootFlag))
				{
					list.Add(portDef.bootFlag);
					list.Add(text2);
				}
				if (text5 == "bootenv" && text2.Length > 0 && Regex.IsMatch(portDef.bootEnv, "^[A-Za-z_][A-Za-z0-9_]{0,60}$") && !blockedEnv.Contains(portDef.bootEnv))
				{
					dictionary3[portDef.bootEnv] = text2;
				}
			}
			list.AddRange(PortSettings.LaunchArgs(id, folder, dictionary));
			string text6 = Path.Combine(folder, "recompdata");
			string text7 = string.Join(" ", list.Select(Quote));
			string text8 = Util.S(dictionary, "extraArgs");
			if (text8.Length > 0)
			{
				text7 = (text7 + " " + text8).Trim();
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(exe, text7);
			processStartInfo.WorkingDirectory = Path.GetDirectoryName(exe);
			processStartInfo.UseShellExecute = false;
			processStartInfo.EnvironmentVariables["RECOMPLAUNCHER"] = "1";
			processStartInfo.EnvironmentVariables["RECOMPLAUNCHER_MODE"] = "bigpicture";
			processStartInfo.EnvironmentVariables["RECOMPLAUNCHER_PAD"] = "xbox";
			processStartInfo.EnvironmentVariables["ARCADEHUB"] = "1";
			if (dictionary2 != null)
			{
				Directory.CreateDirectory(text6);
				processStartInfo.EnvironmentVariables["RECOMPLAUNCHER_DATA"] = text6;
			}
			foreach (KeyValuePair<string, string> item3 in dictionary3)
			{
				processStartInfo.EnvironmentVariables[item3.Key] = item3.Value;
			}
			Looks.Run look = new Looks.Run();
			try
			{
				look = Looks.Prepare(id, exe, Util.S(dictionary, "look"));
				foreach (KeyValuePair<string, string> item4 in look.env)
				{
					processStartInfo.EnvironmentVariables[item4.Key] = item4.Value;
				}
			}
			catch (Exception ex)
			{
				Store.Warn("Visual de " + id + " não aplicado: " + ex.Message);
			}
			Process p;
			try
			{
				p = Process.Start(processStartInfo);
			}
			catch (Win32Exception ex2)
			{
				Looks.Cleanup(exe);
				throw new ApiException("Não foi possível abrir o port: " + ex2.Message, 400);
			}
			lock (gate)
			{
				lastExit.Remove(id);
			}
			Playtime.Track(gameId, title, p, exe, folder);
			Dictionary<string, object> codes = ((dictionary2 != null && dictionary2.ContainsKey("exit_codes")) ? Util.Dict(dictionary2["exit_codes"]) : new Dictionary<string, object>());
			DateTime started = DateTime.UtcNow;
			Thread thread = new Thread(() =>
			{
				try
				{
					p.WaitForExit();
					int exitCode = p.ExitCode;
					double totalSeconds = (DateTime.UtcNow - started).TotalSeconds;
					if (look.placed.Length > 0)
					{
						Thread.Sleep(1500);
						Looks.Cleanup(exe);
					}
					if (totalSeconds >= 30.0)
					{
						try
						{
							List<string> roots;
							List<string> list2 = SaveFiles(id, out roots);
							if (list2.Count > 0)
							{
								SaveBackups.Backup("rport_" + id, list2, "partida");
							}
						}
						catch (Exception ex3)
						{
							Store.Warn("Backup depois da partida de " + id + ": " + ex3.Message);
						}
					}
					string text9 = Util.S(codes, exitCode.ToString());
					if (!(text9 == "ok"))
					{
						if (text9.Length == 0 && exitCode != 0 && totalSeconds < 15.0)
						{
							text9 = "O port fechou logo depois de abrir (código " + exitCode + "). Confira o arquivo do jogo e o log do port.";
						}
						if (text9.Length == 0 && exitCode != 0 && exitCode != 1 && totalSeconds >= 15.0)
						{
							text9 = "O port fechou com erro (código " + exitCode + ").";
						}
						if (text9.Length > 0)
						{
							string file;
							string value = NewestLog(folder, started, out file);
							lock (gate)
							{
								lastExit[id] = text9;
								lastCrash[id] = new Dictionary<string, object>
								{
									{ "message", text9 },
									{ "code", exitCode },
									{ "log", value },
									{ "logFile", file },
									{
										"at",
										DateTime.Now.ToString("s")
									},
									{
										"doctor",
										CrashDoctor.Diagnose(exe, exitCode)
									}
								};
							}
							Store.Warn("Port " + id + " fechou com código " + exitCode + ((file.Length > 0) ? (" (log: " + file + ")") : ""));
						}
					}
				}
				catch
				{
				}
			});
			thread.IsBackground = true;
			thread.Start();
		}

		private static string NewestLog(string folder, DateTime startedUtc, out string file)
		{
			file = "";
			try
			{
				FileInfo fileInfo = null;
				string[] array = new string[3]
				{
					Path.Combine(folder, "logs"),
					Path.Combine(folder, "recompdata", "logs"),
					folder
				};
				foreach (string path in array)
				{
					if (!Directory.Exists(path))
					{
						continue;
					}
					foreach (FileInfo item in new DirectoryInfo(path).GetFiles("*.log").Concat(from x in new DirectoryInfo(path).GetFiles("*.txt")
						where x.Name.ToLowerInvariant().Contains("log")
						select x))
					{
						if (item.LastWriteTimeUtc >= startedUtc.AddSeconds(-5.0) && (fileInfo == null || item.LastWriteTimeUtc > fileInfo.LastWriteTimeUtc))
						{
							fileInfo = item;
						}
					}
				}
				if (fileInfo == null)
				{
					return "";
				}
				file = fileInfo.FullName;
				using (FileStream fileStream = new FileStream(fileInfo.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					if (fileStream.Length > 65536)
					{
						fileStream.Seek(-65536L, SeekOrigin.End);
					}
					using (StreamReader streamReader = new StreamReader(fileStream))
					{
						string[] array2 = streamReader.ReadToEnd().Split('\n');
						return string.Join("\n", array2.Skip(Math.Max(0, array2.Length - 80)));
					}
				}
			}
			catch
			{
				return "";
			}
		}

		public static object Crash(string id)
		{
			lock (gate)
			{
				object value;
				return lastCrash.TryGetValue(id ?? "", out value) ? value : new Dictionary<string, object>();
			}
		}

		public static void ClearCrash(string id)
		{
			lock (gate)
			{
				lastCrash.Remove(id ?? "");
				lastExit.Remove(id ?? "");
			}
		}

		public static void OpenLog(string id)
		{
			string text;
			lock (gate)
			{
				object value;
				text = (lastCrash.TryGetValue(id ?? "", out value) ? Util.S(Util.Dict(value), "logFile") : "");
			}
			if (text.Length == 0 || !File.Exists(text))
			{
				throw new ApiException("Não há log desta partida.", 404);
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo("explorer.exe", "/select,\"" + text + "\"");
			processStartInfo.UseShellExecute = true;
			Process.Start(processStartInfo);
		}

		private static Dictionary<string, object> Installed(string id)
		{
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				throw new ApiException("Instale o port primeiro.", 400);
			}
			return dictionary;
		}

		public static object Settings(string id)
		{
			Get(id);
			Dictionary<string, object> dictionary = Installed(id);
			return PortSettings.Describe(id, Util.S(dictionary, "folder"), dictionary);
		}

		public static object SetSetting(string id, string setting, int choice, string value, bool reset)
		{
			Get(id);
			Dictionary<string, object> dictionary = Installed(id);
			PortSettings.Apply(id, Util.S(dictionary, "folder"), dictionary, setting, choice, value, reset);
			SetRec(id, dictionary);
			return PortSettings.Describe(id, Util.S(dictionary, "folder"), dictionary);
		}

		public static object SetLook(string id, string look)
		{
			Get(id);
			Dictionary<string, object> dictionary = Installed(id);
			if (!Looks.Ids.Contains(look ?? ""))
			{
				throw new ApiException("Visual inválido.", 400);
			}
			if (look != "none")
			{
				Looks.Ensure();
			}
			dictionary["look"] = look;
			SetRec(id, dictionary);
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("ok", true);
			dictionary2.Add("look", look);
			return dictionary2;
		}

		public static object SetBinding(string id, string setting, string action, List<string> keys)
		{
			Get(id);
			Dictionary<string, object> dictionary = Installed(id);
			PortSettings.ApplyBinding(id, Util.S(dictionary, "folder"), setting, action, keys);
			return PortSettings.Describe(id, Util.S(dictionary, "folder"), dictionary);
		}

		public static object SetExtraArgs(string id, string args)
		{
			Dictionary<string, object> dictionary = Installed(id);
			args = (args ?? "").Trim();
			if (args.Length > 300 || args.IndexOfAny(new char[8] { '\r', '\n', '\0', '|', '&', '<', '>', '^' }) >= 0)
			{
				throw new ApiException("Argumentos inválidos (até 300 caracteres, sem | & < > ^).", 400);
			}
			dictionary["extraArgs"] = args;
			SetRec(id, dictionary);
			return PortSettings.Describe(id, Util.S(dictionary, "folder"), dictionary);
		}

		private static string Quote(string a)
		{
			if (a.Length > 0 && !Regex.IsMatch(a, "[\\s\"]"))
			{
				return a;
			}
			return "\"" + a.Replace("\"", "\\\"") + "\"";
		}

		public static List<string> SaveFiles(string id, out List<string> roots)
		{
			roots = new List<string>();
			List<string> list = new List<string>();
			Dictionary<string, object> dictionary = Rec(id);
			if (dictionary == null)
			{
				return list;
			}
			string text = Util.S(dictionary, "folder");
			Dictionary<string, object> dictionary2 = Manifest(text);
			List<string> list2 = ((dictionary2 != null && dictionary2.ContainsKey("saves")) ? (from x in Util.List(dictionary2["saves"])
				select (x ?? "").ToString()).ToList() : new List<string>());
			if (list2.Count == 0)
			{
				string[] array = new string[5] { "saves", "Save", "save", "recompdata\\saves", "data\\saves" };
				foreach (string text2 in array)
				{
					if (Directory.Exists(Path.Combine(text, text2)))
					{
						list2.Add("{install}\\" + text2);
					}
				}
			}
			foreach (string item in list2)
			{
				string text3 = Fill(item, text, null).Replace('/', '\\');
				if (Regex.IsMatch(text3, "\\{[a-z_:]+\\}"))
				{
					continue;
				}
				try
				{
					if (Directory.Exists(text3))
					{
						roots.Add(text3);
						foreach (string item2 in Directory.EnumerateFiles(text3, "*", SearchOption.AllDirectories))
						{
							if (!item2.Substring(text3.Length).Split('\\').Any((string x) => x.Equals("cache", StringComparison.OrdinalIgnoreCase)))
							{
								list.Add(item2);
							}
						}
					}
					else if (text3.Contains("*"))
					{
						string directoryName = Path.GetDirectoryName(text3);
						if (Directory.Exists(directoryName))
						{
							roots.Add(directoryName);
							list.AddRange(Directory.GetFiles(directoryName, Path.GetFileName(text3)));
						}
					}
					else if (File.Exists(text3))
					{
						roots.Add(Path.GetDirectoryName(text3));
						list.Add(text3);
					}
				}
				catch
				{
				}
			}
			return list.Distinct(StringComparer.OrdinalIgnoreCase).Where((string f) =>
			{
				try
				{
					return new FileInfo(f).Length <= 67108864;
				}
				catch
				{
					return false;
				}
			}).ToList();
		}
	}
}
