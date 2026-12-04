using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	internal static class DownloadCatalogSnapshot
	{
		private static readonly object Gate = new object();
		private static string FilePath { get { return Path.Combine(Store.Dir, "catalogo-downloads.json"); } }
		private static string LocalPath { get { return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "Catálogo-API.html")); } }
		private const string LocalSource = "http://127.0.0.1:17654/api/downloads";
		internal const string FileSource = "catalog-file";
		private const int MaxSize = 96 * 1024 * 1024;
		private static string source;
		private static Dictionary<string, Dictionary<string, List<object>>> index;
		private static readonly Regex Marks = new Regex(@"\p{M}", RegexOptions.Compiled);
		private static readonly Regex TitleExtras = new Regex(@"(?:,\s*(the|a|an)\s*$)|(?:^(the|a|an)\s+)|\s*\([^)]*\)|\s*\[[^\]]*\]", RegexOptions.Compiled);
		private static readonly Regex TitleSeparators = new Regex(@"[^\p{L}\p{Nd}]", RegexOptions.Compiled);
		private static readonly string[] AlternateTitleSeparators = { " ~ ", " | ", " / " };
		private static readonly string[] Platforms = {
			"ps4:catalog", "vita:vita-data", "ps5:ps5-data", "switch:switch-data",
			"xbox:xbox-data", "x360:x360-data", "ps2:ps2-redump-data", "ps3:ps3-redump-data",
			"archive-roms:archive-roms-data", "retrostic:retrostic-data", "extra:gd-games-data"
		};
		private static readonly string[] Aliases = {
			"ps1:ps-1", "ps2:ps-2", "ps3:ps-3", "genesis:megadrive", "gameboy:gb",
			"neogeo:neo-geo", "ngp:neo-geo-pocket", "ngpc:neo-geo-pocket", "mastersystem:master-system",
			"gamegear:game-gear", "sega32x:sega-32x", "pcengine:turbografx16",
			"atari2600:atari-2600", "atari5200:atari-5200", "atari7800:atari-7800",
			"jaguar:atari-jaguar", "lynx:atari-lynx", "cdi:cd-i", "x68000:sharp-x68000",
			"atarist:atari-st", "zxspectrum:zx-spectrum", "wonderswancolor:wonderswan-color",
			"virtualboy:virtual-boy", "c64:c64-tapes,c64-preservation", "arcade:cps,cps-1,cps-2,cps-3,mame,neo-geo"
		};

		private static string Key(string title)
		{
			var text = Marks.Replace(title.Normalize(NormalizationForm.FormD).ToLowerInvariant(), "");
			return TitleSeparators.Replace(TitleExtras.Replace(text, ""), "");
		}

		private static object[] ArrayOf(Dictionary<string, object> obj, string key)
		{
			object value;
			return obj.TryGetValue(key, out value) ? value as object[] ?? new object[0] : new object[0];
		}

		private static Dictionary<string, string> ReadLocalSections(FileInfo file)
		{
			var html = File.ReadAllText(file.FullName, Encoding.UTF8);
			var result = new Dictionary<string, string>();
			foreach (var pair in Platforms)
			{
				var parts = pair.Split(':');
				var marker = "<script id=\"" + parts[1] + "\" type=\"application/json\">";
				var start = html.IndexOf(marker, StringComparison.Ordinal);
				if (start < 0 && parts[0] == "archive-roms") continue;
				if (start < 0) throw new IOException("Seção ausente no catálogo: " + parts[1]);
				start += marker.Length;
				var end = html.IndexOf("</script>", start, StringComparison.Ordinal);
				if (end < 0) throw new IOException("Seção incompleta no catálogo.");
				result[parts[0]] = html.Substring(start, end - start);
			}
			return result;
		}

		private static int SavedLocalCount(string fingerprint)
		{
			if (!File.Exists(FilePath)) return 0;
			try
			{
				using (var reader = new StreamReader(FilePath, Encoding.UTF8))
				{
					const string prefix = "{\"localFingerprint\":";
					foreach (var character in prefix) if (reader.Read() != character) return 0;
					var header = new StringBuilder(prefix);
					for (int i = 0; i < 512; i++)
					{
						int character = reader.Read();
						if (character == '\n')
						{
							var metadata = Util.Dict(Store.Json().DeserializeObject(header.ToString().TrimEnd().TrimEnd(',') + "}"));
							int count;
							return Util.S(metadata, "source") == LocalSource && Util.S(metadata, "localFingerprint") == fingerprint &&
								Int32.TryParse(Util.S(metadata, "titles"), out count) ? count : 0;
						}
						if (character < 0) return 0;
						header.Append((char)character);
					}
				}
			}
			catch (IOException error) { Store.Log(error); }
			catch (ArgumentException error) { Store.Log(error); }
			return 0;
		}

		private static Dictionary<string, object> ReadExport(Uri endpoint)
		{
			var addr = new Uri(endpoint, endpoint.AbsolutePath.EndsWith("/api/downloads", StringComparison.Ordinal)
				? endpoint.AbsolutePath.Substring(0, endpoint.AbsolutePath.Length - "/api/downloads".Length) + "/catalogo.json"
				: endpoint.AbsolutePath);
			var request = (HttpWebRequest)WebRequest.Create(addr);
			request.AllowAutoRedirect = false;
			request.Timeout = 12000;
			request.ReadWriteTimeout = 12000;
			request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
			if (addr.IsLoopback) request.Proxy = null;
			using (var reply = (HttpWebResponse)request.GetResponse())
			using (var stream = reply.GetResponseStream())
			using (var buffer = new MemoryStream())
			{
				if (reply.StatusCode != HttpStatusCode.OK) throw new IOException("Exportação indisponível.");
				var bytes = new byte[65536];
				int count;
				while ((count = stream.Read(bytes, 0, bytes.Length)) > 0)
				{
					if (buffer.Length + count > MaxSize) throw new IOException("O catálogo excede o limite de importação.");
					buffer.Write(bytes, 0, count);
				}
				var export = Util.Dict(Store.Json().DeserializeObject(Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('\uFEFF')));
				return Util.Dict(export.ContainsKey("platforms") ? export["platforms"] : null);
			}
		}

		internal static int ImportFile(string path)
		{
			lock (Gate)
			{
				var file = new FileInfo(path);
				if (!file.Exists || file.Length > MaxSize)
					throw new ApiException("O arquivo está indisponível ou excede o limite de 96 MB.", 400);
				var serializer = Store.Json();
				Dictionary<string, string> sections = null;
				Dictionary<string, object> data;
				try
				{
					switch (file.Extension.ToLowerInvariant())
					{
						case ".html":
						case ".htm":
							sections = ReadLocalSections(file);
							data = sections.ToDictionary(pair => pair.Key, pair => serializer.DeserializeObject(pair.Value));
							break;
						case ".json":
							var export = Util.Dict(serializer.DeserializeObject(File.ReadAllText(path, Encoding.UTF8)));
							object platforms;
							export.TryGetValue("platforms", out platforms);
							data = Util.Dict(platforms);
							break;
						default:
							throw new ApiException("Escolha um catálogo HTML ou JSON.", 400);
					}
				}
				catch (IOException error) { throw new ApiException(error.Message, 400); }
				catch (ArgumentException) { throw new ApiException("O catálogo contém dados JSON inválidos.", 400); }
				catch (InvalidOperationException) { throw new ApiException("O catálogo contém dados JSON inválidos.", 400); }
				return SaveSnapshot(FileSource, data, sections, null);
			}
		}

		internal static int Save(string address)
		{
			Uri endpoint;
			if (!Uri.TryCreate(address, UriKind.Absolute, out endpoint) || endpoint.UserInfo.Length != 0 ||
				endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0 ||
				(endpoint.Scheme != "https" && !(endpoint.Scheme == "http" && endpoint.IsLoopback)))
				throw new ApiException("Informe uma URL HTTPS ou HTTP local válida.", 400);
			lock (Gate)
			{
				var local = endpoint.AbsoluteUri == LocalSource ? new FileInfo(LocalPath) : null;
				string fingerprint = null;
				Dictionary<string, string> sections = null;
				Dictionary<string, object> data;
				if (local != null && local.Exists)
				{
					if (local.Length > MaxSize) throw new IOException("Catálogo-API.html indisponível.");
					fingerprint = local.Length + ":" + local.LastWriteTimeUtc.Ticks;
					int savedCount = SavedLocalCount(fingerprint);
					if (savedCount > 0) return savedCount;
					sections = ReadLocalSections(local);
					local.Refresh();
					if (!local.Exists || fingerprint != local.Length + ":" + local.LastWriteTimeUtc.Ticks)
						throw new IOException("O catálogo mudou durante a importação. Salve a fonte novamente.");
					var serializer = Store.Json();
					data = sections.ToDictionary(pair => pair.Key, pair => serializer.DeserializeObject(pair.Value));
				}
				else
				{
					try { data = ReadExport(endpoint); }
					catch (WebException) { if (local == null) throw; throw new IOException("Catálogo-API.html indisponível."); }
				}
				return SaveSnapshot(endpoint.AbsoluteUri, data, sections, fingerprint);
			}
		}

		private static int SaveSnapshot(string address, Dictionary<string, object> data, Dictionary<string, string> sections, string fingerprint)
		{
			var next = Build(data);
			int titles = next.Sum(x => x.Value.Count);
			if (titles == 0) throw new ApiException("O catálogo não contém jogos compatíveis.", 400);
			Directory.CreateDirectory(Store.Dir);
			string pending = FilePath + ".tmp";
			try
			{
				if (sections == null)
					File.WriteAllText(pending, Store.Json().Serialize(new { source = address, platforms = data }), Encoding.UTF8);
				else
				{
					using (var writer = new StreamWriter(pending, false, Encoding.UTF8))
					{
						var metadata = Store.Json().Serialize(new { localFingerprint = fingerprint, source = address, titles });
						writer.WriteLine(metadata.Substring(0, metadata.Length - 1) + ",");
						writer.Write("\"platforms\":{");
						bool first = true;
						foreach (var pair in sections)
						{
							if (!first) writer.Write(',');
							first = false;
							writer.Write("\"" + pair.Key + "\":");
							writer.Write(pair.Value);
						}
						writer.Write("}}");
					}
				}
				if (File.Exists(FilePath)) File.Replace(pending, FilePath, null);
				else File.Move(pending, FilePath);
			}
			finally { if (File.Exists(pending)) File.Delete(pending); }
			source = address;
			index = next;
			return titles;
		}

		internal static void Remove()
		{
			lock (Gate)
			{
				File.Delete(FilePath);
				index = null;
				source = null;
			}
		}

		internal static Dictionary<string, object> Lookup(string address, string system, string title)
		{
			lock (Gate)
			{
				if (index == null && File.Exists(FilePath))
				{
					var saved = Util.Dict(Store.Json().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8)));
					index = Build(Util.Dict(saved["platforms"]));
					source = Util.S(saved, "source");
				}
				if (index == null || source != address) return null;
				Dictionary<string, List<object>> games;
				List<object> options;
				bool supported = index.TryGetValue(system, out games);
				return new Dictionary<string, object> {
					{ "supported", supported },
					{ "options", supported && games.TryGetValue(Key(title), out options) ? options.Take(251).ToArray() : new object[0] }
				};
			}
		}

		private static Dictionary<string, Dictionary<string, List<object>>> Build(Dictionary<string, object> platforms)
		{
			var result = new Dictionary<string, Dictionary<string, List<object>>>();
			var aliases = new Dictionary<string, List<string>>();
			foreach (var mapping in Aliases)
			{
				var pair = mapping.Split(':');
				foreach (var id in pair[1].Split(','))
				{
					List<string> systems;
					if (!aliases.TryGetValue(id, out systems)) aliases[id] = systems = new List<string>();
					systems.Add(pair[0]);
				}
			}
			foreach (var group in platforms)
			{
				foreach (var row in group.Value as object[] ?? new object[0])
				{
					var game = Util.Dict(row);
					var retro = Util.S(game, "system");
					var extra = Util.S(game, "gdPlatform");
					var archive = group.Key == "archive-roms" ? Util.S(game, "archiveSystem") : "";
					if (group.Key == "archive-roms" && archive.Length == 0) continue;
					var system = archive.Length != 0 ? archive : retro.Length != 0 ? retro : extra.Length != 0 ? extra : group.Key;
					if (system == "ps-vita") system = "vita";
					if (system == "nintendo-switch") system = "switch";
					string title = Util.S(game, "title");
					if (title.Length == 0) continue;
					var links = new List<object>();
					Uri page;
					Uri.TryCreate(Util.S(game, "page"), UriKind.Absolute, out page);
					var provider = extra.Length != 0 ? "Acervo Complementar" : page == null ? "" : page.Host == "archive.org" ? "Internet Archive" : page.Host;
					if (retro.Length != 0 && page != null)
					{
						var direct = Util.S(game, "direct");
						links.Add(Option(title, "Retrostic", retro, Util.S(game, "filename"), "Retrostic", direct.Length == 0 ? page.AbsoluteUri : direct, direct.Length == 0 ? "provider" : "file"));
					}
					else
					{
						if (!Util.B(game, "superpsxOnly")) AddLinks(links, game, title, provider);
						foreach (var entry in ArrayOf(game, "superpsx")) AddLinks(links, Util.Dict(entry), title, "SuperPSX");
					}
					if (links.Count == 0) continue;
					List<string> alternatives;
					IEnumerable<string> systems = new[] { system };
					if ((retro.Length != 0 || archive.Length != 0) && aliases.TryGetValue(system, out alternatives)) systems = systems.Concat(alternatives);
					var keys = title.Split(AlternateTitleSeparators, StringSplitOptions.None)
						.Concat(new[] { title }).Distinct().Select(Key).Where(k => k.Length != 0).Distinct().ToArray();
					foreach (var id in systems.Distinct())
					{
						Dictionary<string, List<object>> games;
						if (!result.TryGetValue(id, out games)) result[id] = games = new Dictionary<string, List<object>>();
						foreach (var key in keys)
						{
							List<object> options;
							if (!games.TryGetValue(key, out options)) games[key] = options = new List<object>();
							options.AddRange(links);
						}
					}
				}
			}
			return result;
		}

		private static void AddLinks(List<object> list, Dictionary<string, object> game, string title, string source)
		{
			foreach (var item in ArrayOf(game, "links"))
			{
				var row = item as object[];
				if (row == null || row.Length < 4) continue;
				list.Add(Option(title, source, row[0] as string, row[1] as string, row[2] as string, row[3] as string, "provider"));
			}
		}

		private static Dictionary<string, object> Option(string title, string source, string edition, string description, string provider, string url, string kind)
		{
			return new Dictionary<string, object> {
				{ "title", title }, { "source", source }, { "edition", edition }, { "description", description },
				{ "provider", provider }, { "url", url }, { "kind", kind }
			};
		}
	}
}
