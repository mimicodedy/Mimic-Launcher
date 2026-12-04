using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class PortMods
	{
		private class Source
		{
			public long game;

			public string loader;

			public string data;
		}

		private const string Api = "https://gamebanana.com/apiv11";

		private static readonly object gate = new object();

		private static readonly string StateFile = Path.Combine(Store.Dir, "port-mods.json");

		private static readonly Dictionary<string, Source> sources = new Dictionary<string, Source>
		{
			{
				"zelda64recomp",
				new Source
				{
					game = 21763L,
					loader = "nrm",
					data = "Zelda64Recompiled"
				}
			},
			{
				"banjorecomp",
				new Source
				{
					game = 24169L,
					loader = "nrm",
					data = "BanjoRecompiled"
				}
			},
			{
				"shipwright",
				new Source
				{
					game = 16121L,
					loader = "otr"
				}
			},
			{
				"starship",
				new Source
				{
					game = 21612L,
					loader = "otr"
				}
			},
			{
				"spaghettikart",
				new Source
				{
					game = 22970L,
					loader = "otr"
				}
			},
			{
				"ghostship",
				new Source
				{
					game = 24131L,
					loader = "otr"
				}
			}
		};

		private static readonly Dictionary<string, long> pageOnly = new Dictionary<string, long> { { "unleashedrecomp", 21975L } };

		public static object Info(string id)
		{
			Source value;
			if (sources.TryGetValue(id ?? "", out value))
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("supported", true);
				dictionary.Add("game", value.game);
				dictionary.Add("loader", value.loader);
				return dictionary;
			}
			long value2;
			if (pageOnly.TryGetValue(id ?? "", out value2))
			{
				Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
				dictionary2.Add("supported", false);
				dictionary2.Add("page", "https://gamebanana.com/games/" + value2);
				return dictionary2;
			}
			Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
			dictionary3.Add("supported", false);
			return dictionary3;
		}

		private static Source Src(string id)
		{
			Source value;
			if (!sources.TryGetValue(id ?? "", out value))
			{
				throw new ApiException("Este port não tem mods que o mimic saiba instalar.", 400);
			}
			return value;
		}

		private static Dictionary<string, object> GetJson(string url)
		{
			try
			{
				return Util.Dict(Util.ParseJson(Util.HttpText(url, 25000, null)));
			}
			catch (Exception ex)
			{
				throw new ApiException("O GameBanana não respondeu: " + ex.Message, 502);
			}
		}

		private static string Plain(string html)
		{
			string input = Regex.Replace(html ?? "", "<\\s*(br|/p|/li|/h\\d|/div)\\s*/?>", "\n", RegexOptions.IgnoreCase);
			input = Regex.Replace(input, "<[^>]+>", "");
			input = WebUtility.HtmlDecode(input);
			return Regex.Replace(input, "\\n\\s*\\n+", "\n\n").Trim();
		}

		private static string Image(Dictionary<string, object> rec, string size)
		{
			Dictionary<string, object> dictionary = Util.Dict(rec.ContainsKey("_aPreviewMedia") ? rec["_aPreviewMedia"] : null);
			List<object> list = Util.List(dictionary.ContainsKey("_aImages") ? dictionary["_aImages"] : null);
			if (list.Count == 0)
			{
				return "";
			}
			Dictionary<string, object> d = Util.Dict(list[0]);
			string text = Util.S(d, "_sBaseUrl");
			string text2 = Util.S(d, "_sFile" + size);
			if (text2.Length == 0)
			{
				text2 = Util.S(d, "_sFile530");
			}
			if (text2.Length == 0)
			{
				text2 = Util.S(d, "_sFile");
			}
			if (!text.StartsWith("https://") || text2.Length <= 0 || text2.Contains("/"))
			{
				return "";
			}
			return text + "/" + text2;
		}

		public static object List(string id, string sort, string query, int page)
		{
			Source source = Src(id);
			page = Math.Max(1, Math.Min(50, page));
			string url = (string.IsNullOrWhiteSpace(query) ? ("https://gamebanana.com/apiv11/Mod/Index?_nPerpage=24&_aFilters[Generic_Game]=" + source.game + "&_sSort=" + ((sort == "new") ? "Generic_Newest" : ((sort == "liked") ? "Generic_MostLiked" : "Generic_MostDownloaded")) + "&_nPage=" + page) : ("https://gamebanana.com/apiv11/Util/Search/Results?_sModelName=Mod&_sSearchString=" + Uri.EscapeDataString(query.Trim()) + "&_idGameRow=" + source.game + "&_nPage=" + page));
			Dictionary<string, object> json = GetJson(url);
			List<object> list = new List<object>();
			foreach (object item in Util.List(json.ContainsKey("_aRecords") ? json["_aRecords"] : null))
			{
				Dictionary<string, object> dictionary = Util.Dict(item);
				if (!(Util.S(dictionary, "_sModelName") != "Mod") && !Util.B(dictionary, "_bHasContentRatings") && !Util.B(dictionary, "_bIsObsolete"))
				{
					list.Add(new Dictionary<string, object>
					{
						{
							"id",
							Util.S(dictionary, "_idRow")
						},
						{
							"name",
							Util.S(dictionary, "_sName")
						},
						{
							"author",
							Util.S(Util.Dict(dictionary.ContainsKey("_aSubmitter") ? dictionary["_aSubmitter"] : null), "_sName")
						},
						{
							"image",
							Image(dictionary, "530")
						},
						{
							"likes",
							Util.S(dictionary, "_nLikeCount")
						},
						{
							"views",
							Util.S(dictionary, "_nViewCount")
						},
						{
							"category",
							Util.S(Util.Dict(dictionary.ContainsKey("_aRootCategory") ? dictionary["_aRootCategory"] : null), "_sName")
						}
					});
				}
			}
			Dictionary<string, object> d = Util.Dict(json.ContainsKey("_aMetadata") ? json["_aMetadata"] : null);
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("mods", list);
			dictionary2.Add("total", Util.S(d, "_nRecordCount"));
			dictionary2.Add("installed", Installed(id));
			return dictionary2;
		}

		private static bool OkArchive(string name)
		{
			return Regex.IsMatch(name ?? "", "\\.(zip|7z|rar)$", RegexOptions.IgnoreCase);
		}

		public static object Detail(string modId)
		{
			if (!Regex.IsMatch(modId ?? "", "^\\d{1,10}$"))
			{
				throw new ApiException("Mod inválido.", 400);
			}
			Dictionary<string, object> json = GetJson("https://gamebanana.com/apiv11/Mod/" + modId + "/ProfilePage");
			if (Util.B(json, "_bHasContentRatings") || Util.B(json, "_bIsTrashed") || Util.B(json, "_bIsWithheld"))
			{
				throw new ApiException("Este mod não está disponível aqui.", 400);
			}
			List<object> list = new List<object>();
			foreach (object item in Util.List(json.ContainsKey("_aFiles") ? json["_aFiles"] : null))
			{
				Dictionary<string, object> d = Util.Dict(item);
				string text = Util.S(d, "_sFile");
				string text2 = Util.S(d, "_sAvResult");
				string text3;
				if (OkArchive(text))
				{
					text3 = ((text2 != "clean") ? "O antivírus do GameBanana ainda não liberou este arquivo." : "");
				}
				else
				{
					text3 = "Não é .zip, .7z ou .rar.";
				}
				list.Add(new Dictionary<string, object>
				{
					{
						"id",
						Util.S(d, "_idRow")
					},
					{ "name", text },
					{
						"size",
						Util.S(d, "_nFilesize")
					},
					{
						"version",
						Util.S(d, "_sVersion")
					},
					{
						"description",
						Util.S(d, "_sDescription")
					},
					{
						"ok",
						text3.Length == 0
					},
					{ "why", text3 }
				});
			}
			List<object> list2 = new List<object>();
			Dictionary<string, object> dictionary = Util.Dict(json.ContainsKey("_aPreviewMedia") ? json["_aPreviewMedia"] : null);
			foreach (object item2 in Util.List(dictionary.ContainsKey("_aImages") ? dictionary["_aImages"] : null).Take(8))
			{
				Dictionary<string, object> d2 = Util.Dict(item2);
				string text4 = Util.S(d2, "_sBaseUrl");
				string text5 = Util.S(d2, "_sFile800");
				if (text5.Length == 0)
				{
					text5 = Util.S(d2, "_sFile530");
				}
				if (text5.Length == 0)
				{
					text5 = Util.S(d2, "_sFile");
				}
				if (text4.StartsWith("https://") && text5.Length > 0 && !text5.Contains("/"))
				{
					list2.Add(text4 + "/" + text5);
				}
			}
			string text6 = Plain(Util.S(json, "_sText"));
			if (text6.Length > 4000)
			{
				text6 = text6.Substring(0, 4000) + "…";
			}
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("id", modId);
			dictionary2.Add("name", Util.S(json, "_sName"));
			dictionary2.Add("author", Util.S(Util.Dict(json.ContainsKey("_aSubmitter") ? json["_aSubmitter"] : null), "_sName"));
			dictionary2.Add("text", text6);
			dictionary2.Add("images", list2);
			dictionary2.Add("files", list);
			dictionary2.Add("page", Util.S(json, "_sProfileUrl"));
			return dictionary2;
		}

		private static string ModsDir(Source s, string install, string exe)
		{
			if (s.loader == "otr")
			{
				return Path.Combine(Path.GetDirectoryName(exe), "mods");
			}
			if (File.Exists(Path.Combine(install, "portable.txt")))
			{
				return Path.Combine(install, "mods");
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), s.data, "mods");
		}

		private static Dictionary<string, object> State()
		{
			return Util.ReadJsonObject(StateFile);
		}

		public static List<object> Installed(string id)
		{
			Dictionary<string, object> source = Util.Dict(State().ContainsKey(id) ? State()[id] : null);
			return ((IEnumerable<KeyValuePair<string, object>>)source).Select((Func<KeyValuePair<string, object>, object>)((KeyValuePair<string, object> kv) => new Dictionary<string, object>
			{
				{ "modId", kv.Key },
				{
					"name",
					Util.S(Util.Dict(kv.Value), "name")
				},
				{
					"files",
					Util.List(Util.Dict(kv.Value).ContainsKey("files") ? Util.Dict(kv.Value)["files"] : null).Count
				},
				{
					"date",
					Util.S(Util.Dict(kv.Value), "date")
				}
			})).ToList();
		}

		public static object Install(string id, string modId, string fileId, string install, string exe)
		{
			Source source = Src(id);
			Dictionary<string, object> dictionary = Util.Dict(Detail(modId));
			Dictionary<string, object> dictionary2 = (from x in Util.List(dictionary["files"])
				select Util.Dict(x)).FirstOrDefault((Dictionary<string, object> f) => Util.S(f, "id") == fileId);
			if (dictionary2 == null)
			{
				throw new ApiException("Arquivo não encontrado neste mod.", 404);
			}
			if (!Util.B(dictionary2, "ok"))
			{
				throw new ApiException(Util.S(dictionary2, "why"), 400);
			}
			long result;
			long.TryParse(Util.S(dictionary2, "size"), out result);
			if (result > 629145600)
			{
				throw new ApiException("Mod grande demais para instalar pelo mimic (mais de 600 MB).", 400);
			}
			string text = Path.Combine(Store.Dir, "mod-tmp", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(text);
			try
			{
				string path = Util.SafeFileName(Util.S(dictionary2, "name"), 120);
				string text2 = Path.Combine(text, path);
				File.WriteAllBytes(text2, Util.Http("https://gamebanana.com/dl/" + fileId, 300000, 681574400, null));
				string text3 = Path.Combine(text, "x");
				Directory.CreateDirectory(text3);
				if (text2.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
				{
					string value = Path.GetFullPath(text3).TrimEnd('\\') + "\\";
					using (ZipArchive zipArchive = ZipFile.OpenRead(text2))
					{
						foreach (ZipArchiveEntry entry in zipArchive.Entries)
						{
							string fullPath = Path.GetFullPath(Path.Combine(text3, entry.FullName));
							if (fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase) && !entry.FullName.EndsWith("/"))
							{
								Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
								entry.ExtractToFile(fullPath, true);
							}
						}
					}
				}
				else
				{
					string text4 = ArchiveInspector.FindSevenZip();
					if (string.IsNullOrEmpty(text4))
					{
						throw new ApiException("Este mod vem em .7z/.rar: instale o 7-Zip e tente de novo.", 400);
					}
					ProcessStartInfo processStartInfo = new ProcessStartInfo(text4, "x -y -bd \"-o" + text3 + "\" \"" + text2 + "\"");
					processStartInfo.UseShellExecute = false;
					processStartInfo.CreateNoWindow = true;
					processStartInfo.RedirectStandardOutput = true;
					ProcessStartInfo startInfo = processStartInfo;
					using (Process process = Process.Start(startInfo))
					{
						process.StandardOutput.ReadToEnd();
						process.WaitForExit(300000);
						if (process.ExitCode != 0)
						{
							throw new ApiException("O 7-Zip não conseguiu abrir o mod.", 400);
						}
					}
				}
				string[] exts = ((source.loader == "otr") ? new string[2] { ".otr", ".o2r" } : new string[2] { ".nrm", ".rtz" });
				List<string> list = (from f in Directory.GetFiles(text3, "*", SearchOption.AllDirectories)
					where exts.Contains(Path.GetExtension(f).ToLowerInvariant())
					select f).ToList();
				if (list.Count == 0)
				{
					throw new ApiException("Este mod não tem arquivos " + string.Join("/", exts) + ". A página dele no GameBanana explica como instalar.", 400);
				}
				string text5 = ModsDir(source, install, exe);
				Directory.CreateDirectory(text5);
				List<string> list2 = new List<string>();
				foreach (string item in list)
				{
					string text6 = Path.Combine(text5, Path.GetFileName(item));
					if (File.Exists(text6) && !OwnedByUs(id, text6))
					{
						text6 = Path.Combine(text5, Path.GetFileNameWithoutExtension(item) + " (gb" + modId + ")" + Path.GetExtension(item));
					}
					File.Copy(item, text6, true);
					list2.Add(text6);
				}
				lock (gate)
				{
					Dictionary<string, object> dictionary3 = State();
					Dictionary<string, object> dictionary4 = Util.Dict(dictionary3.ContainsKey(id) ? dictionary3[id] : null);
					dictionary4[modId] = new Dictionary<string, object>
					{
						{
							"name",
							Util.S(dictionary, "name")
						},
						{ "fileId", fileId },
						{ "files", list2 },
						{
							"date",
							DateTime.Now.ToString("s")
						}
					};
					dictionary3[id] = dictionary4;
					Util.AtomicWrite(StateFile, Store.Json().Serialize(dictionary3));
				}
				Dictionary<string, object> dictionary5 = new Dictionary<string, object>();
				dictionary5.Add("ok", true);
				dictionary5.Add("files", list2.Count);
				dictionary5.Add("folder", text5);
				dictionary5.Add("installed", Installed(id));
				return dictionary5;
			}
			finally
			{
				try
				{
					Directory.Delete(text, true);
				}
				catch
				{
				}
			}
		}

		private static bool OwnedByUs(string id, string file)
		{
			Dictionary<string, object> dictionary = Util.Dict(State().ContainsKey(id) ? State()[id] : null);
			return dictionary.Values.Any((object v) => Util.List(Util.Dict(v).ContainsKey("files") ? Util.Dict(v)["files"] : null).Any((object f) => string.Equals((f ?? "").ToString(), file, StringComparison.OrdinalIgnoreCase)));
		}

		public static object Remove(string id, string modId)
		{
			lock (gate)
			{
				Dictionary<string, object> dictionary = State();
				Dictionary<string, object> dictionary2 = Util.Dict(dictionary.ContainsKey(id) ? dictionary[id] : null);
				object value;
				if (!dictionary2.TryGetValue(modId ?? "", out value))
				{
					throw new ApiException("Mod não instalado.", 404);
				}
				foreach (object item in Util.List(Util.Dict(value).ContainsKey("files") ? Util.Dict(value)["files"] : null))
				{
					string text = (item ?? "").ToString();
					try
					{
						if (File.Exists(text) && Regex.IsMatch(text, "\\\\mods\\\\[^\\\\]+$", RegexOptions.IgnoreCase))
						{
							File.Delete(text);
						}
					}
					catch
					{
					}
				}
				dictionary2.Remove(modId);
				dictionary[id] = dictionary2;
				Util.AtomicWrite(StateFile, Store.Json().Serialize(dictionary));
			}
			Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
			dictionary3.Add("ok", true);
			dictionary3.Add("installed", Installed(id));
			return dictionary3;
		}
	}
}
