using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public static class EmuInstall
	{
		public class Src
		{
			public string id;

			public string name;

			public string repo;

			public string tag;

			public string asset;

			public string exe;

			public string kind;

			public string[] systems;
		}

		private class Job
		{
			public string state = "running";

			public string message = "";

			public string exe = "";

			public string error = "";

			public int percent;

			public bool cancel;
		}

		private class BiosReq
		{
			public string sys;

			public string label;

			public string emu;

			public string[] names;

			public long min;

			public long max;

			public bool optional;

			public bool any;
		}

		private class ConvJob
		{
			public string state = "running";

			public string message = "";

			public string output = "";

			public string error = "";

			public int percent;
		}

		public static readonly Src[] Sources = new Src[14]
		{
			new Src
			{
				id = "duckstation",
				name = "DuckStation",
				repo = "stenzek/duckstation",
				tag = "latest",
				asset = "^duckstation-windows-x64-release\\.zip$",
				exe = "^duckstation-qt.*\\.exe$",
				kind = "github",
				systems = new string[1] { "ps1" }
			},
			new Src
			{
				id = "pcsx2",
				name = "PCSX2",
				repo = "PCSX2/pcsx2",
				asset = "-windows-x64-Qt\\.7z$",
				exe = "^pcsx2-qt.*\\.exe$",
				kind = "github",
				systems = new string[1] { "ps2" }
			},
			new Src
			{
				id = "rpcs3",
				name = "RPCS3",
				repo = "RPCS3/rpcs3-binaries-win",
				asset = "_win64.*\\.7z$",
				exe = "^rpcs3\\.exe$",
				kind = "github",
				systems = new string[1] { "ps3" }
			},
			new Src
			{
				id = "ppsspp",
				name = "PPSSPP",
				repo = "hrydgard/ppsspp",
				asset = "-Windows-x64\\.zip$",
				exe = "^PPSSPPWindows64\\.exe$",
				kind = "github",
				systems = new string[1] { "psp" }
			},
			new Src
			{
				id = "dolphin",
				name = "Dolphin",
				repo = "dolphin-emu/dolphin",
				exe = "^Dolphin\\.exe$",
				kind = "dolphin",
				systems = new string[2] { "gamecube", "wii" }
			},
			new Src
			{
				id = "cemu",
				name = "Cemu",
				repo = "cemu-project/Cemu",
				asset = "-windows-x64\\.zip$",
				exe = "^Cemu\\.exe$",
				kind = "github",
				systems = new string[1] { "wiiu" }
			},
			new Src
			{
				id = "melonds",
				name = "melonDS",
				repo = "melonDS-emu/melonDS",
				asset = "-windows-x86_64\\.zip$",
				exe = "^melonDS\\.exe$",
				kind = "github",
				systems = new string[1] { "nds" }
			},
			new Src
			{
				id = "azahar",
				name = "Azahar",
				repo = "azahar-emu/azahar",
				asset = "^azahar-windows-msvc-[\\d.]+\\.zip$",
				exe = "^azahar\\.exe$",
				kind = "github",
				systems = new string[1] { "3ds" }
			},
			new Src
			{
				id = "xemu",
				name = "xemu",
				repo = "xemu-project/xemu",
				asset = "^xemu-[\\d.]+-windows-x86_64\\.zip$",
				exe = "^xemu\\.exe$",
				kind = "github",
				systems = new string[1] { "xbox" }
			},
			new Src
			{
				id = "xenia",
				name = "Xenia Canary",
				repo = "xenia-canary/xenia-canary-releases",
				asset = "windows.*\\.zip$",
				exe = "^xenia_canary\\.exe$",
				kind = "github",
				systems = new string[1] { "x360" }
			},
			new Src
			{
				id = "flycast",
				name = "Flycast",
				repo = "flyinghead/flycast",
				asset = "^flycast-win64.*\\.zip$",
				exe = "^flycast\\.exe$",
				kind = "github",
				systems = new string[1] { "dreamcast" }
			},
			new Src
			{
				id = "mgba",
				name = "mGBA",
				repo = "mgba-emu/mgba",
				asset = "-win64\\.7z$",
				exe = "^mGBA\\.exe$",
				kind = "github",
				systems = new string[3] { "gameboy", "gbc", "gba" }
			},
			new Src
			{
				id = "vita3k",
				name = "Vita3K",
				repo = "Vita3K/Vita3K",
				tag = "continuous",
				asset = "^windows-latest\\.zip$",
				exe = "^Vita3K\\.exe$",
				kind = "github",
				systems = new string[1] { "vita" }
			},
			new Src
			{
				id = "retroarch",
				name = "RetroArch",
				exe = "^retroarch\\.exe$",
				kind = "retroarch",
				systems = new string[17]
				{
					"nes", "snes", "n64", "gameboy", "gbc", "gba", "genesis", "mastersystem", "gamegear", "ps1",
					"arcade", "neogeo", "atari2600", "atari7800", "segacd", "saturn", "pce"
				}
			}
		};

		private static readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>();

		private static readonly object gate = new object();

		private static readonly Dictionary<string, string[]> CoreFor = new Dictionary<string, string[]>
		{
			{
				"nes",
				new string[3] { "mesen", "nestopia", "fceumm" }
			},
			{
				"snes",
				new string[2] { "snes9x", "bsnes" }
			},
			{
				"n64",
				new string[2] { "mupen64plus_next", "parallel_n64" }
			},
			{
				"gameboy",
				new string[3] { "gambatte", "sameboy", "mgba" }
			},
			{
				"gbc",
				new string[3] { "gambatte", "sameboy", "mgba" }
			},
			{
				"gba",
				new string[2] { "mgba", "vba_next" }
			},
			{
				"genesis",
				new string[2] { "genesis_plus_gx", "picodrive" }
			},
			{
				"mastersystem",
				new string[2] { "genesis_plus_gx", "picodrive" }
			},
			{
				"gamegear",
				new string[1] { "genesis_plus_gx" }
			},
			{
				"segacd",
				new string[1] { "genesis_plus_gx" }
			},
			{
				"ps1",
				new string[3] { "swanstation", "mednafen_psx_hw", "pcsx_rearmed" }
			},
			{
				"arcade",
				new string[2] { "fbneo", "mame2003_plus" }
			},
			{
				"mame",
				new string[2] { "mame2003_plus", "mame" }
			},
			{
				"neogeo",
				new string[1] { "fbneo" }
			},
			{
				"atari2600",
				new string[1] { "stella" }
			},
			{
				"atari7800",
				new string[1] { "prosystem" }
			},
			{
				"saturn",
				new string[2] { "mednafen_saturn", "yabasanshiro" }
			},
			{
				"pce",
				new string[1] { "mednafen_pce_fast" }
			},
			{
				"nds",
				new string[2] { "melonds", "desmume" }
			}
		};

		private static readonly Dictionary<string, string> Ps1Md5 = new Dictionary<string, string>
		{
			{ "924e392ed05558ffdb115408c263dccf", "scph1001.bin" },
			{ "490f666e1afb15b7362b406ed1cea246", "scph5501.bin" },
			{ "8dd7d5296a650fac7319bce665a6a53c", "scph5500.bin" },
			{ "32736f17079d0b2b7024407c39bd3050", "scph5502.bin" },
			{ "1e68c231d0896b7eadcad1d7d8e76129", "scph7001.bin" }
		};

		private static readonly BiosReq[] Reqs = new BiosReq[7]
		{
			new BiosReq
			{
				sys = "ps1",
				label = "BIOS do PlayStation (ex.: scph5501.bin)",
				names = new string[8] { "scph5501.bin", "scph1001.bin", "scph7001.bin", "scph5500.bin", "scph5502.bin", "scph101.bin", "scph7003.bin", "ps1_rom.bin" },
				min = 524288L,
				max = 4194304L,
				any = true
			},
			new BiosReq
			{
				sys = "ps2",
				label = "BIOS do PlayStation 2 (arquivo .bin de 4 MB)",
				names = new string[0],
				min = 4194304L,
				max = 8388608L,
				any = true
			},
			new BiosReq
			{
				sys = "saturn",
				label = "BIOS do Saturn (sega_101.bin ou mpr-17933.bin)",
				names = new string[3] { "sega_101.bin", "mpr-17933.bin", "saturn_bios.bin" },
				min = 524288L,
				max = 524288L,
				any = true
			},
			new BiosReq
			{
				sys = "segacd",
				label = "BIOS do Sega CD (bios_CD_U.bin, bios_CD_E.bin, bios_CD_J.bin)",
				names = new string[3] { "bios_CD_U.bin", "bios_CD_E.bin", "bios_CD_J.bin" },
				min = 131072L,
				max = 524288L,
				any = true
			},
			new BiosReq
			{
				sys = "dreamcast",
				label = "BIOS do Dreamcast (dc_boot.bin)",
				names = new string[1] { "dc_boot.bin" },
				min = 2097152L,
				max = 2097152L
			},
			new BiosReq
			{
				sys = "nds",
				label = "BIOS do DS (bios7.bin, bios9.bin; opcional no melonDS)",
				names = new string[2] { "bios7.bin", "bios9.bin" },
				min = 4096L,
				max = 16384L,
				optional = true
			},
			new BiosReq
			{
				sys = "gba",
				label = "BIOS do GBA (gba_bios.bin; opcional)",
				names = new string[1] { "gba_bios.bin" },
				min = 16384L,
				max = 16384L,
				optional = true
			}
		};

		private static readonly Dictionary<string, ConvJob> conv = new Dictionary<string, ConvJob>();

		public static string Root()
		{
			// dentro da pasta do mimic (ao lado do mimic.exe), não solto na pasta do usuário
			return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "emuladores");
		}

		private static Src Get(string id)
		{
			Src src = Sources.FirstOrDefault((Src x) => x.id == id);
			if (src == null)
			{
				throw new ApiException("Emulador desconhecido.", 400);
			}
			return src;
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

		public static object List()
		{
			List<object> list = new List<object>();
			Src[] sources = Sources;
			foreach (Src src in sources)
			{
				string dir = Path.Combine(Root(), src.id);
				string text = FindExe(dir, src.exe);
				string text2 = ((text.Length == 0) ? FindExisting(src) : "");
				Job value;
				lock (gate)
				{
					jobs.TryGetValue(src.id, out value);
				}
				list.Add(new Dictionary<string, object>
				{
					{ "id", src.id },
					{ "name", src.name },
					{ "systems", src.systems },
					{
						"installed",
						text.Length > 0 || text2.Length > 0
					},
					{
						"exe",
						(text.Length > 0) ? text : text2
					},
					{
						"external",
						text2.Length > 0
					},
					{
						"job",
						(value == null) ? null : new Dictionary<string, object>
						{
							{ "state", value.state },
							{ "percent", value.percent },
							{ "message", value.message },
							{ "error", value.error }
						}
					}
				});
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("emulators", list);
			dictionary.Add("root", Root());
			dictionary.Add("sevenZip", ArchiveInspector.HasSevenZip());
			return dictionary;
		}

		// Para a lista "Instalar emuladores": dos instalados, quais já estão na versão mais nova (só mostra "Atualizar" quando há versão nova).
		public static object Versions()
		{
			Dictionary<string, object> result = new Dictionary<string, object>();
			foreach (Src src in Sources)
			{
				string exe = FindExe(Path.Combine(Root(), src.id), src.exe);
				if (exe.Length == 0) continue;
				try
				{
					Dictionary<string, object> st = EmuUpdates.ExeStatus(exe);
					if (st != null) result[src.id] = st;
				}
				catch (Exception ex) { Store.Log(ex); }
			}
			return result;
		}

		public static string FindExisting(Src s)
		{
			Regex rx = new Regex(s.exe, RegexOptions.IgnoreCase);
			List<string> list = new List<string>();
			try
			{
				foreach (Profile value in Store.LoadProfiles().Values)
				{
					if (value != null && !string.IsNullOrEmpty(value.exe))
					{
						list.Add(value.exe);
					}
				}
			}
			catch
			{
			}
			try
			{
				string path = Path.Combine(Store.Dir, "store\\arcade_emulator_profiles.json");
				if (File.Exists(path))
				{
					foreach (Match item in Regex.Matches(File.ReadAllText(path), "\"exePath\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
					{
						list.Add(Regex.Unescape(item.Groups[1].Value));
					}
				}
			}
			catch
			{
			}
			foreach (string item2 in list)
			{
				try
				{
					if (rx.IsMatch(Path.GetFileName(item2)) && File.Exists(item2) && !item2.StartsWith(Root(), StringComparison.OrdinalIgnoreCase))
					{
						return item2;
					}
				}
				catch
				{
				}
			}
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
			string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
			string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			string folderPath4 = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			List<string> list2 = new List<string>();
			string[] array = new string[4]
			{
				s.name,
				s.id,
				s.name.Replace(" ", ""),
				(s.id == "retroarch") ? "RetroArch-Win64" : s.name
			};
			foreach (string path2 in array)
			{
				string[] array2 = new string[7]
				{
					folderPath,
					folderPath2,
					Path.Combine(folderPath3, "Programs"),
					Path.GetPathRoot(folderPath),
					Path.Combine(folderPath4, "Desktop"),
					Path.Combine(folderPath4, "Downloads"),
					Path.Combine(folderPath4, "Documents")
				};
				foreach (string text in array2)
				{
					if (!string.IsNullOrEmpty(text))
					{
						list2.Add(Path.Combine(text, path2));
					}
				}
			}
			foreach (string item3 in list2.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				try
				{
					if (Directory.Exists(item3))
					{
						string text2 = Directory.GetFiles(item3, "*.exe").FirstOrDefault((string x) => rx.IsMatch(Path.GetFileName(x)));
						if (text2 != null)
						{
							return text2;
						}
					}
				}
				catch
				{
				}
			}
			return "";
		}

		private static string FindExe(string dir, string pattern)
		{
			if (!Directory.Exists(dir))
			{
				return "";
			}
			Regex rx = new Regex(pattern, RegexOptions.IgnoreCase);
			try
			{
				return (from f in Directory.GetFiles(dir, "*.exe", SearchOption.AllDirectories)
					where rx.IsMatch(Path.GetFileName(f))
					orderby f.Length
					select f).FirstOrDefault() ?? "";
			}
			catch
			{
				return "";
			}
		}

		public static void Start(string id)
		{
			Src s = Get(id);
			if (FindExe(Path.Combine(Root(), s.id), s.exe).Length == 0)
			{
				string text = FindExisting(s);
				if (text.Length > 0)
				{
					throw new ApiException("Você já tem o " + s.name + " em " + Path.GetDirectoryName(text) + ". Não vou baixar outra cópia; as versões novas aparecem em \"Emuladores e núcleos\".", 409);
				}
			}
			lock (gate)
			{
				Job value;
				if (jobs.TryGetValue(id, out value) && value.state == "running")
				{
					throw new ApiException("Já estou instalando o " + s.name + ".", 409);
				}
				jobs[id] = new Job
				{
					message = "Procurando a versão mais nova…"
				};
			}
			Thread thread = new Thread(() =>
			{
				Run(s);
			});
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			Thread thread2 = thread;
			thread2.Start();
		}

		public static object Status(string id)
		{
			Job value;
			lock (gate)
			{
				jobs.TryGetValue(id, out value);
			}
			if (value != null)
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("state", value.state);
				dictionary.Add("percent", value.percent);
				dictionary.Add("message", value.message);
				dictionary.Add("exe", value.exe);
				dictionary.Add("error", value.error);
				return dictionary;
			}
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("state", "");
			return dictionary2;
		}

		public static void Cancel(string id)
		{
			Job value;
			lock (gate)
			{
				jobs.TryGetValue(id, out value);
			}
			if (value != null)
			{
				value.cancel = true;
			}
		}

		private static void Say(Src s, int pct, string msg)
		{
			Job value;
			lock (gate)
			{
				jobs.TryGetValue(s.id, out value);
			}
			if (value != null)
			{
				if (value.cancel)
				{
					throw new OperationCanceledException();
				}
				value.percent = pct;
				value.message = msg;
			}
		}

		private static void Run(Src s)
		{
			Job job;
			lock (gate)
			{
				job = jobs[s.id];
			}
			string text = DownloadSources.DownloadsDir("_emuladores");   // arquivos baixados dos emuladores, dentro do mimic
			Directory.CreateDirectory(text);
			try
			{
				string text2 = "";
				long result = 0L;
				string url2;
				string text4;
				if (s.kind == "github")
				{
					string url = "https://api.github.com/repos/" + s.repo + "/releases/" + (string.IsNullOrEmpty(s.tag) ? "latest" : ("tags/" + s.tag));
					string text3;
					try
					{
						text3 = GhReleaseText(url, s);
					}
					catch
					{
						Say(s, 0, "GitHub demorou; tentando de novo…");
						Thread.Sleep(1500);
						text3 = Util.HttpText(url, 40000, GhHeaders());
					}
					Dictionary<string, object> dictionary = Util.Dict(Util.ParseJson(text3));
					Regex rx = new Regex(s.asset, RegexOptions.IgnoreCase);
					Dictionary<string, object> dictionary2 = (from x in Util.List(dictionary.ContainsKey("assets") ? dictionary["assets"] : null)
						select Util.Dict(x)).FirstOrDefault((Dictionary<string, object> x) => rx.IsMatch(Util.S(x, "name")));
					if (dictionary2 == null)
					{
						throw new Exception("o release não tem a versão portátil para Windows");
					}
					url2 = Util.S(dictionary2, "browser_download_url");
					text4 = Util.S(dictionary2, "name");
					long.TryParse(Util.S(dictionary2, "size"), out result);
					string text5 = Util.S(dictionary2, "digest");
					if (text5.StartsWith("sha256:"))
					{
						text2 = text5.Substring(7).ToLowerInvariant();
					}
				}
				else if (s.kind == "dolphin")
				{
					List<string> list = (from x in Util.List(Util.ParseJson(Util.HttpText("https://api.github.com/repos/dolphin-emu/dolphin/tags?per_page=40", 20000, GhHeaders())))
						select Util.S(Util.Dict(x), "name") into n
						where Regex.IsMatch(n, "^\\d{4}[a-z]?$")
						select n).OrderByDescending((string n) => n, StringComparer.Ordinal).ToList();
					if (list.Count == 0)
					{
						throw new Exception("não encontrei a versão estável do Dolphin");
					}
					text4 = "dolphin-" + list[0] + "-x64.7z";
					url2 = "https://dl.dolphin-emu.org/releases/" + list[0] + "/" + text4;
				}
				else
				{
					string input = Util.HttpText("https://buildbot.libretro.com/stable/", 20000, null);
					string text6 = (from Match m in Regex.Matches(input, "/stable/(\\d+\\.\\d+\\.\\d+)/")
						select m.Groups[1].Value into v
						orderby new Version(v) descending
						select v).FirstOrDefault();
					if (text6 == null)
					{
						throw new Exception("não encontrei a versão estável do RetroArch");
					}
					text4 = "RetroArch.7z";
					url2 = "https://buildbot.libretro.com/stable/" + text6 + "/windows/x86_64/RetroArch.7z";
				}
				if (text4.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) && !ArchiveInspector.HasSevenZip())
				{
					Say(s, 0, "Preparando o descompactador (7-Zip)…");
					try { ArchiveInspector.EnsureSevenZip(); }
					catch (Exception ex7) { throw new Exception("o " + s.name + " vem em .7z e " + ex7.Message + ". Tente de novo ou instale o 7-Zip (7-zip.org)"); }
				}
				string text7 = Path.Combine(text, Util.SafeFileName(text4, 120));
				Download(s, url2, text7, result);
				if (text2.Length > 0)
				{
					Say(s, 82, "Conferindo o SHA-256…");
					if (!Util.Sha256File(text7).Equals(text2, StringComparison.OrdinalIgnoreCase))
					{
						File.Delete(text7);
						throw new Exception("o arquivo baixado não confere com o SHA-256 do GitHub");
					}
				}
				Say(s, 86, "Extraindo…");
				string text8 = Path.Combine(Root(), s.id);
				string text9 = text8 + ".novo";
				if (Directory.Exists(text9))
				{
					Directory.Delete(text9, true);
				}
				Unpack(text7, text9);
				string[] directories = Directory.GetDirectories(text9);
				string[] files = Directory.GetFiles(text9);
				string text10 = ((directories.Length == 1 && files.Length == 0) ? directories[0] : text9);
				if (Directory.Exists(text8))
				{
					string[] files2 = Directory.GetFiles(text10, "*", SearchOption.AllDirectories);
					foreach (string text11 in files2)
					{
						string path = text11.Substring(text10.Length + 1);
						string text12 = Path.Combine(text8, path);
						Directory.CreateDirectory(Path.GetDirectoryName(text12));
						File.Copy(text11, text12, true);
					}
					Directory.Delete(text9, true);
				}
				else
				{
					Directory.CreateDirectory(Path.GetDirectoryName(text8));
					Directory.Move(text10, text8);
					if (Directory.Exists(text9))
					{
						Directory.Delete(text9, true);
					}
				}
				Portable(s, text8);
				try
				{
					File.Delete(text7);
				}
				catch
				{
				}
				string text13 = FindExe(text8, s.exe);
				if (text13.Length == 0)
				{
					throw new Exception("instalado, mas não achei o " + s.name + ".exe na pasta");
				}
				Store.Info("Emulador instalado: " + s.name + " em " + text8);
				lock (gate)
				{
					job.state = "done";
					job.percent = 100;
					job.exe = text13;
					job.message = s.name + " instalado.";
				}
			}
			catch (OperationCanceledException)
			{
				lock (gate)
				{
					job.state = "cancelled";
					job.message = "Instalação cancelada.";
				}
			}
			catch (Exception ex2)
			{
				lock (gate)
				{
					job.state = "error";
					job.error = "Não foi possível instalar o " + s.name + ": " + ex2.Message;
					job.message = job.error;
				}
				Store.Warn(job.error);
			}
		}

		private static void Portable(Src s, string dir)
		{
			try
			{
				if (s.id == "duckstation" || s.id == "dolphin")
				{
					File.WriteAllText(Path.Combine(dir, "portable.txt"), "");
				}
				if (s.id == "pcsx2")
				{
					File.WriteAllText(Path.Combine(dir, "portable.ini"), "");
				}
				if (s.id == "cemu")
				{
					Directory.CreateDirectory(Path.Combine(dir, "portable"));
				}
				if (s.id == "duckstation" || s.id == "pcsx2")
				{
					Directory.CreateDirectory(Path.Combine(dir, "bios"));
				}
				if (s.id == "retroarch")
				{
					Directory.CreateDirectory(Path.Combine(dir, "system"));
				}
			}
			catch
			{
			}
		}

		private static void Download(Src s, string url, string file, long expected)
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
						byte[] array = new byte[65536];
						DateTime dateTime = DateTime.MinValue;
						if (num > 3221225472u)
						{
							throw new Exception("arquivo grande demais");
						}
						int num3;
						while ((num3 = stream.Read(array, 0, array.Length)) > 0)
						{
							fileStream.Write(array, 0, num3);
							num2 += num3;
							if ((DateTime.UtcNow - dateTime).TotalMilliseconds > 300.0)
							{
								dateTime = DateTime.UtcNow;
								Say(s, (num > 0) ? ((int)(5.0 + 75.0 * (double)num2 / (double)num)) : 40, "Baixando " + s.name + ": " + (num2 >> 20) + " MB" + ((num > 0) ? (" de " + (num >> 20) + " MB") : ""));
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

		public static void Unpack(string archive, string dest)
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
				throw new Exception("instale o 7-Zip para abrir arquivos .7z");
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(text, "x -y -bd \"-o" + dest + "\" \"" + archive + "\"");
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			ProcessStartInfo startInfo = processStartInfo;
			using (Process process = Process.Start(startInfo))
			{
				process.StandardOutput.ReadToEnd();
				if (!process.WaitForExit(900000))
				{
					try
					{
						process.Kill();
					}
					catch
					{
					}
					throw new Exception("a extração demorou demais");
				}
				if (process.ExitCode > 1)
				{
					throw new Exception("o 7-Zip não conseguiu extrair (código " + process.ExitCode + ")");
				}
			}
		}

		public static object InstallCore(string raExe, string system)
		{
			return InstallCore(raExe, system, "");
		}

		/* Versão do GitHub pela API; no limite da API (403/429), pela página pública de versões (mesmos arquivos, com SHA-256) */
		private static string GhReleaseText(string url, Src s)
		{
			try
			{
				return Util.HttpText(url, 20000, GhHeaders());
			}
			catch (WebException ex)
			{
				HttpWebResponse r = ex.Response as HttpWebResponse;
				if (r == null || (r.StatusCode != HttpStatusCode.Forbidden && r.StatusCode != (HttpStatusCode)429)) throw;
				Say(s, 0, "GitHub limitou a API; lendo a página de versões…");
				return Store.Json().Serialize(PortManager.ReleaseFromWeb(s.repo, s.tag));
			}
		}

		/* core: núcleo escolhido pelo jogador/pela escolha inteligente (ex.: "mame2003_plus"); vazio = o padrão do sistema */
		public static object InstallCore(string raExe, string system, string core)
		{
			if (!File.Exists(raExe))
			{
				throw new ApiException("RetroArch não encontrado.", 400);
			}
			string[] value;
			if (!string.IsNullOrEmpty(core))
			{
				if (!Regex.IsMatch(core, "^[a-z0-9_]{2,40}$"))
				{
					throw new ApiException("Nome de núcleo inválido.", 400);
				}
				value = new string[] { core };
			}
			else if (!CoreFor.TryGetValue(system, out value))
			{
				throw new ApiException("Não conheço um núcleo para esse sistema.", 400);
			}
			string text = Bridge.RetroDirPublic(raExe, "libretro_directory", "cores");
			Directory.CreateDirectory(text);
			string[] array = value;
			foreach (string text2 in array)
			{
				if (File.Exists(Path.Combine(text, text2 + "_libretro.dll")))
				{
					Dictionary<string, object> dictionary = new Dictionary<string, object>();
					dictionary.Add("core", text2);
					dictionary.Add("already", true);
					return dictionary;
				}
			}
			string text3 = value[0];
			string name = text3 + "_libretro.dll";
			byte[] buffer = Util.Http("https://buildbot.libretro.com/nightly/windows/x86_64/latest/" + name + ".zip", 600000, 943718400, null);
			byte[] array2;
			using (ZipArchive zipArchive = new ZipArchive(new MemoryStream(buffer)))
			{
				ZipArchiveEntry zipArchiveEntry = zipArchive.Entries.FirstOrDefault((ZipArchiveEntry x) => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
				if (zipArchiveEntry == null)
				{
					throw new ApiException("O pacote do núcleo não traz " + name + ".", 502);
				}
				using (Stream stream = zipArchiveEntry.Open())
				{
					using (MemoryStream memoryStream = new MemoryStream())
					{
						stream.CopyTo(memoryStream);
						array2 = memoryStream.ToArray();
					}
				}
			}
			string text4 = EmuUpdates.CoreCrc(name);
			if (text4.Length > 0 && Crc.OfBytes(array2) != text4)
			{
				text4 = EmuUpdates.CoreCrcFresh(name);   /* índice guardado pode estar velho: confere com o de agora */
			}
			if (text4.Length > 0 && Crc.OfBytes(array2) != text4)
			{
				/* O próprio buildbot às vezes publica o núcleo novo antes de atualizar o índice (visto com o fbneo).
				   O arquivo veio por HTTPS do servidor oficial e o .zip abriu inteiro; instala e deixa registrado. */
				if (array2.Length < 65536 || array2[0] != 0x4D || array2[1] != 0x5A)
				{
					throw new ApiException("O núcleo baixado não parece um programa válido. Nada foi instalado; tente de novo mais tarde.", 502);
				}
				Store.Warn("Núcleo " + name + ": CRC " + Crc.OfBytes(array2) + " difere do índice oficial (" + text4 + "); índice do buildbot desatualizado. Instalado do download HTTPS oficial.");
			}
			if (text4.Length == 0)
			{
				Store.Warn("Núcleo " + name + ": índice oficial indisponível, instalado sem conferir o CRC.");
			}
			string text5 = Path.Combine(text, name);
			string text6 = text5 + ".novo";
			File.WriteAllBytes(text6, array2);
			if (File.Exists(text5))
			{
				File.Replace(text6, text5, null);
			}
			else
			{
				File.Move(text6, text5);
			}
			Store.Info("Núcleo do RetroArch instalado: " + text3);
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("core", text3);
			dictionary2.Add("already", false);
			return dictionary2;
		}

		private static string ExeOf(string sys)
		{
			Dictionary<string, Profile> dictionary = Store.LoadProfiles();
			Profile value;
			if (!dictionary.TryGetValue(sys, out value) || value == null || string.IsNullOrEmpty(value.exe) || !File.Exists(value.exe))
			{
				return "";
			}
			return value.exe;
		}

		public static string BiosDir(string sys, string exe)
		{
			if (exe.Length == 0)
			{
				return "";
			}
			string text = Path.GetFileName(exe).ToLowerInvariant();
			string directoryName = Path.GetDirectoryName(exe);
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
			if (text.StartsWith("retroarch"))
			{
				string text2 = Bridge.RetroDirPublic(exe, "system_directory", "system");
				if (!(sys == "dreamcast"))
				{
					return text2;
				}
				return Path.Combine(text2, "dc");
			}
			if (text.StartsWith("duckstation"))
			{
				if (!File.Exists(Path.Combine(directoryName, "portable.txt")))
				{
					return Path.Combine(folderPath, "DuckStation", "bios");
				}
				return Path.Combine(directoryName, "bios");
			}
			if (text.StartsWith("pcsx2"))
			{
				if (!File.Exists(Path.Combine(directoryName, "portable.ini")) && !File.Exists(Path.Combine(directoryName, "portable.txt")))
				{
					return Path.Combine(folderPath, "PCSX2", "bios");
				}
				return Path.Combine(directoryName, "bios");
			}
			if (text.StartsWith("flycast"))
			{
				return Path.Combine(directoryName, "data");
			}
			if (text.StartsWith("melonds"))
			{
				return directoryName;
			}
			if (text.StartsWith("mgba"))
			{
				return directoryName;
			}
			return Path.Combine(directoryName, "bios");
		}

		private static string Md5(string f)
		{
			using (MD5 mD = MD5.Create())
			{
				using (FileStream inputStream = File.OpenRead(f))
				{
					return BitConverter.ToString(mD.ComputeHash(inputStream)).Replace("-", "").ToLowerInvariant();
				}
			}
		}

		public static object Bios()
		{
			List<object> list = new List<object>();
			BiosReq[] reqs = Reqs;
			foreach (BiosReq biosReq in reqs)
			{
				string text = ExeOf(biosReq.sys);
				if (text.Length == 0)
				{
					continue;
				}
				string text2 = BiosDir(biosReq.sys, text);
				List<string> list2 = new List<string>();
				string text3 = "";
				bool flag = Path.GetFileName(text).ToLowerInvariant().StartsWith("retroarch");
				if (Directory.Exists(text2))
				{
					string[] files = Directory.GetFiles(text2);
					foreach (string text4 in files)
					{
						long length;
						try
						{
							length = new FileInfo(text4).Length;
						}
						catch
						{
							continue;
						}
						string fn = Path.GetFileName(text4);
						bool flag2 = length >= biosReq.min && length <= biosReq.max;
						bool flag3 = flag2 && biosReq.names.Any((string x) => x.Equals(fn, StringComparison.OrdinalIgnoreCase));
						bool flag4 = !flag && biosReq.any && flag2 && Regex.IsMatch(fn, "\\.(bin|rom\\d?)$", RegexOptions.IgnoreCase);
						if (flag3 || flag4)
						{
							list2.Add(fn);
							string value;
							if (biosReq.sys == "ps1" && text3.Length == 0 && length == 524288 && Ps1Md5.TryGetValue(Md5(text4), out value))
							{
								text3 = value;
							}
						}
					}
				}
				if (biosReq.sys == "nds" && list2.Count < 2)
				{
					list2.Clear();
				}
				list.Add(new Dictionary<string, object>
				{
					{ "system", biosReq.sys },
					{ "label", biosReq.label },
					{ "dir", text2 },
					{
						"emulator",
						Path.GetFileNameWithoutExtension(text)
					},
					{
						"ok",
						list2.Count > 0
					},
					{ "optional", biosReq.optional },
					{ "files", list2 },
					{ "model", text3 }
				});
			}
			string text5 = ExeOf("ps3");
			if (text5.Length > 0)
			{
				string path = Path.Combine(Path.GetDirectoryName(text5), "dev_flash", "sys", "external");
				list.Add(new Dictionary<string, object>
				{
					{ "system", "ps3" },
					{ "label", "Firmware do PS3 (PS3UPDAT.PUP, do site da PlayStation; instale pelo RPCS3: Arquivo > Instalar firmware)" },
					{
						"dir",
						Path.GetDirectoryName(text5)
					},
					{ "emulator", "rpcs3" },
					{
						"ok",
						Directory.Exists(path) && Directory.GetFiles(path).Length > 0
					},
					{ "optional", false },
					{
						"files",
						new List<string>()
					},
					{ "model", "" },
					{ "firmware", true }
				});
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("bios", list);
			return dictionary;
		}

		public static object PlaceBios(string sys, string path)
		{
			BiosReq biosReq = Reqs.FirstOrDefault((BiosReq x) => x.sys == sys);
			if (biosReq == null)
			{
				throw new ApiException("Esse sistema não usa BIOS separada aqui.", 400);
			}
			string text = ExeOf(sys);
			if (text.Length == 0)
			{
				throw new ApiException("Configure o emulador desse sistema primeiro.", 400);
			}
			if (!File.Exists(path))
			{
				throw new ApiException("Arquivo não encontrado.", 404);
			}
			long length = new FileInfo(path).Length;
			if (length < biosReq.min || length > biosReq.max)
			{
				throw new ApiException("Esse arquivo não tem o tamanho de uma BIOS de " + sys.ToUpperInvariant() + " (" + length / 1024 + " KB).", 400);
			}
			string text2 = BiosDir(sys, text);
			Directory.CreateDirectory(text2);
			string name = Path.GetFileName(path);
			if (sys == "ps1")
			{
				string value;
				if (length == 524288 && Ps1Md5.TryGetValue(Md5(path), out value))
				{
					name = value;
				}
			}
			else if (biosReq.names.Length > 0 && !biosReq.names.Any((string x) => x.Equals(name, StringComparison.OrdinalIgnoreCase)) && biosReq.names.Length == 1)
			{
				name = biosReq.names[0];
			}
			File.Copy(path, Path.Combine(text2, name), true);
			Store.Info("BIOS colocada: " + sys + " -> " + Path.Combine(text2, name));
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("ok", true);
			dictionary.Add("file", name);
			dictionary.Add("dir", text2);
			return dictionary;
		}

		public static object ConvertInfo()
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("dolphinTool", FindTool("DolphinTool.exe"));
			dictionary.Add("chdman", FindTool("chdman.exe"));
			dictionary.Add("native", new string[3] { "cso", "zso", "xiso" });
			return dictionary;
		}

		private static string FindTool(string exe)
		{
			List<string> list = new List<string>();
			list.Add(Root());
			List<string> list2 = list;
			foreach (Profile value in Store.LoadProfiles().Values)
			{
				if (value != null && !string.IsNullOrEmpty(value.exe))
				{
					try
					{
						list2.Add(Path.GetDirectoryName(value.exe));
					}
					catch
					{
					}
				}
			}
			list2.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
			foreach (string item in list2.Where((string x) => !string.IsNullOrEmpty(x) && Directory.Exists(x)).Distinct(StringComparer.OrdinalIgnoreCase))
			{
				try
				{
					string text = Directory.GetFiles(item, exe, SearchOption.AllDirectories).FirstOrDefault();
					if (text != null)
					{
						return text;
					}
				}
				catch
				{
				}
			}
			return "";
		}

		public static object StartConvert(string input, string outDir)
		{
			if (!File.Exists(input))
			{
				throw new ApiException("Arquivo não encontrado.", 404);
			}
			string ext = Path.GetExtension(input).TrimStart('.').ToLowerInvariant();
			if (string.IsNullOrEmpty(outDir))
			{
				outDir = Path.GetDirectoryName(input);
			}
			Directory.CreateDirectory(outDir);
			string text = Guid.NewGuid().ToString("N").Substring(0, 10);
			ConvJob j = new ConvJob
			{
				message = "Preparando…"
			};
			lock (gate)
			{
				conv[text] = j;
			}
			Thread thread = new Thread(() =>
			{
				try
				{
					string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(input);
					if (ext == "cso" || ext == "zso")
					{
						string output = Path.Combine(outDir, fileNameWithoutExtension + ".iso");
						CisoToIso(input, output, j);
						j.output = output;
					}
					else if (ext == "iso" || ext == "xiso")
					{
						string text2 = Path.Combine(outDir, fileNameWithoutExtension);
						Xiso.Extract(input, text2, (int p, string m) =>
						{
							j.percent = p;
							j.message = m;
						});
						j.output = text2;
					}
					else if (ext == "rvz" || ext == "wia" || ext == "wbfs" || ext == "gcz" || ext == "ciso" || ext == "tgc" || ext == "nfs")
					{
						string text3 = FindTool("DolphinTool.exe");
						if (text3.Length == 0)
						{
							throw new Exception("para converter " + ext.ToUpperInvariant() + " é preciso o Dolphin (instale pela lista de emuladores)");
						}
						string text4 = Path.Combine(outDir, fileNameWithoutExtension + ".iso");
						j.message = "Convertendo com o DolphinTool…";
						RunTool(text3, "convert -i \"" + input + "\" -o \"" + text4 + "\" -f iso", 3600000);
						if (!File.Exists(text4))
						{
							throw new Exception("o DolphinTool não gerou o .iso");
						}
						j.output = text4;
					}
					else
					{
						if (!(ext == "chd"))
						{
							throw new Exception("não sei converter ." + ext);
						}
						string text5 = FindTool("chdman.exe");
						if (text5.Length == 0)
						{
							throw new Exception("para abrir CHD é preciso o chdman (vem com o MAME)");
						}
						j.message = "Convertendo com o chdman…";
						string text6 = Path.Combine(outDir, fileNameWithoutExtension + ".iso");
						if (RunTool(text5, "extractdvd -i \"" + input + "\" -o \"" + text6 + "\" -f", 3600000) != 0 || !File.Exists(text6))
						{
							string text7 = Path.Combine(outDir, fileNameWithoutExtension + ".cue");
							RunTool(text5, "extractcd -i \"" + input + "\" -o \"" + text7 + "\" -f", 3600000);
							if (!File.Exists(text7))
							{
								throw new Exception("o chdman não conseguiu extrair a imagem");
							}
							j.output = text7;
						}
						else
						{
							j.output = text6;
						}
					}
					j.percent = 100;
					j.state = "done";
					j.message = "Pronto: " + Path.GetFileName(j.output);
				}
				catch (Exception ex)
				{
					j.state = "error";
					j.error = ex.Message;
					j.message = "Não foi possível converter: " + ex.Message;
				}
			});
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			Thread thread2 = thread;
			thread2.Start();
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("job", text);
			return dictionary;
		}

		public static object ConvertStatus(string id)
		{
			ConvJob value;
			lock (gate)
			{
				conv.TryGetValue(id, out value);
			}
			if (value == null)
			{
				throw new ApiException("Conversão não encontrada.", 404);
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("state", value.state);
			dictionary.Add("percent", value.percent);
			dictionary.Add("message", value.message);
			dictionary.Add("output", value.output);
			dictionary.Add("error", value.error);
			return dictionary;
		}

		private static int RunTool(string exe, string args, int ms)
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(exe, args);
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			processStartInfo.WorkingDirectory = Path.GetDirectoryName(exe);
			ProcessStartInfo startInfo = processStartInfo;
			using (Process process = Process.Start(startInfo))
			{
				process.StandardOutput.ReadToEnd();
				if (!process.WaitForExit(ms))
				{
					try
					{
						process.Kill();
					}
					catch
					{
					}
					throw new Exception("demorou demais");
				}
				return process.ExitCode;
			}
		}

		private static void CisoToIso(string input, string output, ConvJob j)
		{
			using (FileStream fileStream = File.OpenRead(input))
			{
				using (BinaryReader binaryReader = new BinaryReader(fileStream))
				{
					string text = Encoding.ASCII.GetString(binaryReader.ReadBytes(4));
					bool flag = text == "ZISO";
					if (text != "CISO" && !flag)
					{
						throw new Exception("não é um arquivo CSO/ZSO");
					}
					uint num = binaryReader.ReadUInt32();
					ulong num2 = binaryReader.ReadUInt64();
					uint num3 = binaryReader.ReadUInt32();
					binaryReader.ReadByte();
					byte b = binaryReader.ReadByte();
					binaryReader.ReadBytes(2);
					if (num3 == 0 || num3 > 16777216)
					{
						throw new Exception("cabeçalho inválido");
					}
					long num4 = (long)((num2 + num3 - 1) / num3);
					fileStream.Position = ((num < 24) ? 24 : num);
					uint[] array = new uint[num4 + 1];
					for (long num5 = 0L; num5 <= num4; num5++)
					{
						array[num5] = binaryReader.ReadUInt32();
					}
					using (FileStream fileStream2 = new FileStream(output + ".part", FileMode.Create, FileAccess.Write))
					{
						byte[] array2 = new byte[num3];
						for (long num6 = 0L; num6 < num4; num6++)
						{
							bool flag2 = (array[num6] & 0x80000000u) != 0;
							long num7 = (long)((ulong)(array[num6] & 0x7FFFFFFF) << (int)b);
							long num8 = (long)((ulong)(array[num6 + 1] & 0x7FFFFFFF) << (int)b);
							int num9 = (int)Math.Min(num3, (long)num2 - num6 * num3);
							fileStream.Position = num7;
							byte[] array3 = binaryReader.ReadBytes((int)Math.Max(0L, num8 - num7));
							if (flag2)
							{
								fileStream2.Write(array3, 0, Math.Min(array3.Length, num9));
							}
							else if (flag)
							{
								int count = Lz4Block(array3, array2, num9);
								fileStream2.Write(array2, 0, count);
							}
							else
							{
								using (DeflateStream deflateStream = new DeflateStream(new MemoryStream(array3), CompressionMode.Decompress))
								{
									int i;
									int num10;
									for (i = 0; i < num9; i += num10)
									{
										if ((num10 = deflateStream.Read(array2, i, num9 - i)) <= 0)
										{
											break;
										}
									}
									fileStream2.Write(array2, 0, i);
								}
							}
							if ((num6 & 0xFF) == 0)
							{
								j.percent = (int)(100 * num6 / num4);
								j.message = "Descompactando " + (flag ? "ZSO" : "CSO") + "… " + j.percent + "%";
							}
						}
					}
				}
			}
			if (File.Exists(output))
			{
				File.Delete(output);
			}
			File.Move(output + ".part", output);
		}

		private static int Lz4Block(byte[] src, byte[] dst, int max)
		{
			int num = 0;
			int num2 = 0;
			while (num < src.Length)
			{
				int num3 = src[num++];
				int num4 = num3 >> 4;
				if (num4 == 15)
				{
					int num5;
					do
					{
						num5 = src[num++];
						num4 += num5;
					}
					while (num5 == 255);
				}
				if (num2 + num4 > dst.Length)
				{
					num4 = dst.Length - num2;
				}
				Buffer.BlockCopy(src, num, dst, num2, num4);
				num += num4;
				num2 += num4;
				if (num >= src.Length || num2 >= max)
				{
					break;
				}
				int num6 = src[num] | (src[num + 1] << 8);
				num += 2;
				int num7 = num3 & 0xF;
				if (num7 == 15)
				{
					int num8;
					do
					{
						num8 = src[num++];
						num7 += num8;
					}
					while (num8 == 255);
				}
				num7 += 4;
				int num9 = num2 - num6;
				if (num9 < 0)
				{
					throw new Exception("bloco LZ4 inválido");
				}
				for (int i = 0; i < num7; i++)
				{
					if (num2 >= dst.Length)
					{
						break;
					}
					dst[num2++] = dst[num9 + i];
				}
			}
			return Math.Min(num2, max);
		}
	}
}
