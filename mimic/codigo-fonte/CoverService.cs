using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class CoverService
	{
		private class SgdbPaused : Exception
		{
		}

		private static readonly object indexGate = new object();

		private static readonly Dictionary<string, List<string>> libretroIndex = new Dictionary<string, List<string>>();

		private static readonly string[] allowedHosts = new string[6] { "thumbnails.libretro.com", "raw.githubusercontent.com", "cdn2.steamgriddb.com", "cdn.steamgriddb.com", "recompstore.com", "recomplauncher.com" };

		private static DateTime githubPausedUntil = DateTime.MinValue;

		private static int sgdbFails;

		private static DateTime sgdbPausedUntil = DateTime.MinValue;

		private static readonly object sgdbGate = new object();

		public static string ImageType(byte[] d)
		{
			if (d == null || d.Length < 12)
			{
				return "application/octet-stream";
			}
			if (d[0] == 137 && d[1] == 80)
			{
				return "image/png";
			}
			if (d[0] == byte.MaxValue && d[1] == 216)
			{
				return "image/jpeg";
			}
			if (d[0] == 71 && d[1] == 73 && d[2] == 70)
			{
				return "image/gif";
			}
			if (d[0] == 82 && d[1] == 73 && d[2] == 70 && d[3] == 70 && d[8] == 87 && d[9] == 69)
			{
				return "image/webp";
			}
			return "application/octet-stream";
		}

		private static bool IsImage(byte[] d)
		{
			return ImageType(d).StartsWith("image/");
		}

		public static bool AllowedUrl(string url)
		{
			Uri result;
			if (!Uri.TryCreate(url, UriKind.Absolute, out result) || result.Scheme != Uri.UriSchemeHttps)
			{
				return false;
			}
			return allowedHosts.Contains(result.Host.ToLowerInvariant());
		}

		public static byte[] Fetch(string url, Dictionary<string, string> headers)
		{
			try
			{
				byte[] array = Util.Http(url, 15000, 15728640, headers);
				return IsImage(array) ? array : null;
			}
			catch
			{
				return null;
			}
		}

		public static byte[] Thumb(string srcFile, byte[] data, int maxW)
		{
			if (data == null)
			{
				return null;
			}
			string text = srcFile + ".t" + maxW + ".jpg";
			string text2 = srcFile + ".t" + maxW + ".png";
			try
			{
				DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(srcFile);
				string[] array = new string[2] { text, text2 };
				foreach (string path in array)
				{
					if (File.Exists(path) && File.GetLastWriteTimeUtc(path) >= lastWriteTimeUtc)
					{
						return File.ReadAllBytes(path);
					}
				}
				bool alpha;
				byte[] array2 = Shrink(data, maxW, out alpha);
				if (array2 == data)
				{
					return data;
				}
				string text3 = (alpha ? text2 : text);
				string text4 = text3 + "." + Guid.NewGuid().ToString("N") + ".tmp";
				try
				{
					File.WriteAllBytes(text4, array2);
					if (File.Exists(text3))
					{
						File.Delete(text3);
					}
					File.Move(text4, text3);
				}
				catch
				{
					try
					{
						File.Delete(text4);
					}
					catch
					{
					}
				}
				return array2;
			}
			catch
			{
				return data;
			}
		}

		public static byte[] Shrink(byte[] data, int maxW, out bool alpha)
		{
			alpha = false;
			if (data == null)
			{
				return null;
			}
			try
			{
				using (MemoryStream stream = new MemoryStream(data))
				{
					using (Image image = Image.FromStream(stream, false, false))
					{
						alpha = Image.IsAlphaPixelFormat(image.PixelFormat);
						if (image.Width <= maxW && data.Length < 122880)
						{
							return data;
						}
						int num = Math.Min(maxW, image.Width);
						int height = Math.Max(1, (int)Math.Round((double)image.Height * (double)num / (double)image.Width));
						using (Bitmap bitmap = new Bitmap(num, height, alpha ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb))
						{
							using (Graphics graphics = Graphics.FromImage(bitmap))
							{
								using (ImageAttributes imageAttributes = new ImageAttributes())
								{
									graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
									graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
									graphics.CompositingQuality = CompositingQuality.HighQuality;
									imageAttributes.SetWrapMode(WrapMode.TileFlipXY);
									graphics.DrawImage(image, new Rectangle(0, 0, num, height), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, imageAttributes);
								}
							}
							using (MemoryStream memoryStream = new MemoryStream())
							{
								if (alpha)
								{
									bitmap.Save(memoryStream, ImageFormat.Png);
								}
								else
								{
									ImageCodecInfo encoder = ImageCodecInfo.GetImageEncoders().First((ImageCodecInfo c) => c.FormatID == ImageFormat.Jpeg.Guid);
									using (EncoderParameters encoderParameters = new EncoderParameters(1))
									{
										encoderParameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 84L);
										bitmap.Save(memoryStream, encoder, encoderParameters);
									}
								}
								byte[] array = memoryStream.ToArray();
								return (array.Length >= data.Length) ? data : array;
							}
						}
					}
				}
			}
			catch
			{
				return data;
			}
		}

		public static byte[] Compact(string file, byte[] data, int maxW)
		{
			if (data == null)
			{
				return null;
			}
			bool alpha;
			byte[] array = Shrink(data, maxW, out alpha);
			try
			{
				if (array != data)
				{
					string text = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
					File.WriteAllBytes(text, array);
					File.Copy(text, file, true);
					File.Delete(text);
				}
				string[] files = Directory.GetFiles(Path.GetDirectoryName(file), Path.GetFileName(file) + ".t*.*");
				foreach (string path in files)
				{
					try
					{
						File.Delete(path);
					}
					catch
					{
					}
				}
			}
			catch
			{
			}
			return array;
		}

		public static byte[] ReadCompact(string file, int maxW, int okBytes)
		{
			byte[] array = File.ReadAllBytes(file);
			if (array.Length > okBytes)
			{
				return Compact(file, array, maxW);
			}
			return array;
		}

		public static void CompactFolder(string dir)
		{
			try
			{
				if (!Directory.Exists(dir))
				{
					return;
				}
				string[] files = Directory.GetFiles(dir);
				foreach (string text in files)
				{
					try
					{
						if (!Regex.IsMatch(Path.GetFileName(text), "\\.t\\d+\\.(jpg|png)$", RegexOptions.IgnoreCase) && File.Exists(text))
						{
							int num;
							switch (Path.GetExtension(text).ToLowerInvariant())
							{
							default:
								num = 0;
								break;
							case ".logo":
								num = 900;
								break;
							case ".hero":
								num = 1600;
								break;
							case ".grid":
							case ".box":
							case ".png":
								num = 400;
								break;
							}
							int num2 = num;
							if (num2 != 0 && (Directory.GetFiles(dir, Path.GetFileName(text) + ".t*.*").Length > 0 || new FileInfo(text).Length >= 122880))
							{
								Compact(text, File.ReadAllBytes(text), num2);
							}
						}
					}
					catch (Exception ex)
					{
						Store.Warn("Reduzir capa " + Path.GetFileName(text) + ": " + ex.Message);
					}
				}
				string[] files2 = Directory.GetFiles(dir);
				foreach (string text2 in files2)
				{
					if (Regex.IsMatch(Path.GetFileName(text2), "\\.t\\d+\\.(jpg|png)$", RegexOptions.IgnoreCase) && !File.Exists(Regex.Replace(text2, "\\.t\\d+\\.(jpg|png)$", "", RegexOptions.IgnoreCase)))
					{
						try
						{
							File.Delete(text2);
						}
						catch
						{
						}
					}
				}
			}
			catch (Exception ex2)
			{
				Store.Log(ex2);
			}
		}

		public static void WriteMeta(string imageFile, string source, string name)
		{
			try
			{
				File.WriteAllText(imageFile + ".json", Store.Json().Serialize(new Dictionary<string, object>
				{
					{ "source", source },
					{ "name", name },
					{
						"date",
						DateTime.UtcNow.ToString("o")
					}
				}), Encoding.UTF8);
			}
			catch
			{
			}
		}

		private static List<string> LibretroIndex(string folder)
		{
			lock (indexGate)
			{
				List<string> value;
				if (libretroIndex.TryGetValue(folder, out value))
				{
					return value;
				}
				string path = Path.Combine(Store.Dir, "covers", "_index", Util.SafeFileName(folder, 120) + ".txt");
				List<string> list = new List<string>();
				try
				{
					if (File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays < 14.0)
					{
						list = (from x in File.ReadAllLines(path, Encoding.UTF8)
							where x.Length > 0
							select x).ToList();
					}
					else
					{
						list = GitHubIndex(folder);
						if (list.Count == 0 && File.Exists(path))
						{
							list = (from x in File.ReadAllLines(path, Encoding.UTF8)
								where x.Length > 0
								select x).ToList();
						}
						list = list.Distinct().ToList();
						if (list.Count > 0)
						{
							Directory.CreateDirectory(Path.GetDirectoryName(path));
							File.WriteAllLines(path, list, Encoding.UTF8);
						}
					}
				}
				catch (Exception ex)
				{
					Store.Warn("Índice de capas " + folder + ": " + ex.Message);
				}
				if (list.Count > 0)
				{
					libretroIndex[folder] = list;
				}
				return list;
			}
		}

		private static List<KeyValuePair<string, double>> Ranked(List<string> names, string title, int max, double min)
		{
			return (from n in names
				select new KeyValuePair<string, double>(n, Util.TitleScore(n, title) + (double)Util.RegionBonus(n) * 0.002 - (Regex.IsMatch(n, "\\((Debug|Beta|Demo|Proto|Sample|Kiosk)", RegexOptions.IgnoreCase) ? 0.01 : 0.0)) into x
				where x.Value >= min
				orderby x.Value descending
				select x).Take(max).ToList();
		}

		private static string GitRepo(string folder)
		{
			return folder.Replace(' ', '_');
		}

		private static List<string> GitHubIndex(string folder)
		{
			List<string> list = new List<string>();
			if (DateTime.UtcNow < githubPausedUntil)
			{
				return list;
			}
			try
			{
				Dictionary<string, string> dictionary = new Dictionary<string, string>();
				dictionary.Add("Accept", "application/vnd.github+json");
				Dictionary<string, string> headers = dictionary;
				string text = "https://api.github.com/repos/libretro-thumbnails/" + Uri.EscapeDataString(GitRepo(folder)) + "/git/trees/";
				Dictionary<string, object> dictionary2 = Util.Dict(Util.ParseJson(Util.HttpText(text + "master", 30000, headers)));
				string text2 = "";
				foreach (object item in Util.List(dictionary2.ContainsKey("tree") ? dictionary2["tree"] : null))
				{
					if (Util.S(Util.Dict(item), "path") == "Named_Boxarts")
					{
						text2 = Util.S(Util.Dict(item), "sha");
					}
				}
				if (text2.Length == 0)
				{
					return list;
				}
				Dictionary<string, object> dictionary3 = Util.Dict(Util.ParseJson(Util.HttpText(text + text2, 30000, headers)));
				foreach (object item2 in Util.List(dictionary3.ContainsKey("tree") ? dictionary3["tree"] : null))
				{
					string text3 = Util.S(Util.Dict(item2), "path");
					if (text3.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
					{
						list.Add(text3.Substring(0, text3.Length - 4));
					}
				}
			}
			catch (Exception ex)
			{
				WebException ex2 = (ex as WebException) ?? (ex.InnerException as WebException);
				HttpWebResponse httpWebResponse = ((ex2 == null) ? null : (ex2.Response as HttpWebResponse));
				if (httpWebResponse != null && (httpWebResponse.StatusCode == HttpStatusCode.Forbidden || httpWebResponse.StatusCode == (HttpStatusCode)429))
				{
					if (DateTime.UtcNow >= githubPausedUntil)
					{
						Store.Warn("Índice de capas: limite de consultas do GitHub atingido; tenta de novo em 1 hora.");
					}
					githubPausedUntil = DateTime.UtcNow.AddHours(1.0);
				}
				else
				{
					Store.Warn("Índice de capas (GitHub) " + folder + ": " + ex.Message);
				}
			}
			return list;
		}

		private static string LibretroUrl(string folder, string name)
		{
			return "https://raw.githubusercontent.com/libretro-thumbnails/" + Uri.EscapeDataString(GitRepo(folder)) + "/master/Named_Boxarts/" + Uri.EscapeDataString(RomRules.CoverName(name)) + ".png";
		}

		private static string LibretroUrlOld(string folder, string name)
		{
			return "https://thumbnails.libretro.com/" + Uri.EscapeDataString(folder) + "/Named_Boxarts/" + Uri.EscapeDataString(RomRules.CoverName(name)) + ".png";
		}

		public static byte[] FetchLibretro(string url)
		{
			try
			{
				byte[] array = Util.Http(url, 15000, 15728640, null);
				if (IsImage(array))
				{
					return array;
				}
				string text = Encoding.UTF8.GetString(array).Trim();
				if (array.Length < 300 && text.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !text.Contains("..") && !text.Contains("/"))
				{
					string url2 = url.Substring(0, url.LastIndexOf('/') + 1) + Uri.EscapeDataString(text);
					byte[] array2 = Util.Http(url2, 15000, 15728640, null);
					if (IsImage(array2))
					{
						return array2;
					}
				}
			}
			catch
			{
			}
			return null;
		}

		public static byte[] FuzzyLibretro(string system, string title)
		{
			foreach (string item in RomRules.CoverFolders(system))
			{
				foreach (KeyValuePair<string, double> item2 in Ranked(LibretroIndex(item), title, 5, 0.86))
				{
					byte[] array = FetchLibretro(LibretroUrl(item, item2.Key));
					if (array != null)
					{
						return array;
					}
				}
			}
			return null;
		}

		private static string SgdbGet(string url, Dictionary<string, string> h)
		{
			lock (sgdbGate)
			{
				if (DateTime.UtcNow < sgdbPausedUntil)
				{
					throw new SgdbPaused();
				}
			}
			try
			{
				string result = Util.HttpText(url, 8000, h);
				lock (sgdbGate)
				{
					sgdbFails = 0;
				}
				return result;
			}
			catch (Exception ex)
			{
				if (Util.IsNetworkFailure(ex))
				{
					lock (sgdbGate)
					{
						if (++sgdbFails >= 3)
						{
							sgdbFails = 0;
							sgdbPausedUntil = DateTime.UtcNow.AddMinutes(10.0);
							Store.Warn("SteamGridDB não está respondendo (" + ex.Message + "); pausado por 10 minutos.");
							throw new SgdbPaused();
						}
					}
				}
				throw;
			}
		}

		private static Dictionary<string, string> SgdbHeaders()
		{
			string text = HubSettings.Get("sgdbKey");
			if (text.Length == 0)
			{
				return null;
			}
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			dictionary.Add("Authorization", "Bearer " + text);
			return dictionary;
		}

		private static List<Dictionary<string, object>> SgdbGrids(string path, Dictionary<string, string> h)
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			try
			{
				Dictionary<string, object> dictionary = Util.Dict(Util.ParseJson(SgdbGet("https://www.steamgriddb.com/api/v2/grids/" + path + "?dimensions=600x900&types=static&nsfw=false&humor=false", h)));
				foreach (object item in Util.List(dictionary.ContainsKey("data") ? dictionary["data"] : null))
				{
					list.Add(Util.Dict(item));
				}
			}
			catch (SgdbPaused)
			{
			}
			catch (Exception ex)
			{
				Store.Warn("SteamGridDB: " + ex.Message);
			}
			return list;
		}

		// Capa vertical (600x900) do SteamGridDB pelo nome do jogo: usada quando o libretro não tem a caixa.
		public static byte[] SteamGridDbGrid(string title)
		{
			Dictionary<string, string> h = SgdbHeaders();
			if (h == null) return null;
			string id = SgdbGameId(title, h);
			if (id.Length == 0) return null;
			foreach (Dictionary<string, object> g in SgdbGrids("game/" + id, h))
			{
				string url = Util.S(g, "url");
				if (!AllowedUrl(url)) continue;
				byte[] data = Fetch(url, null);
				if (data != null) return data;
			}
			return null;
		}

		private static string SgdbGameId(string title, Dictionary<string, string> h)
		{
			try
			{
				string text = Regex.Replace(title, "\\s*[\\(\\[][^\\)\\]]*[\\)\\]]", "").Trim();
				if (text.Length < 2)
				{
					return "";
				}
				Dictionary<string, object> dictionary = Util.Dict(Util.ParseJson(SgdbGet("https://www.steamgriddb.com/api/v2/search/autocomplete/" + Uri.EscapeDataString(text), h)));
				List<object> list = Util.List(dictionary.ContainsKey("data") ? dictionary["data"] : null);
				foreach (object item in list)
				{
					Dictionary<string, object> d = Util.Dict(item);
					if (Util.TitleScore(Util.S(d, "name"), text) >= 0.8)
					{
						return Util.S(d, "id");
					}
				}
			}
			catch (SgdbPaused)
			{
			}
			catch (Exception ex)
			{
				Store.Warn("SteamGridDB: " + ex.Message);
			}
			return "";
		}

		public static bool SgdbConfigured()
		{
			return HubSettings.Get("sgdbKey").Length > 0;
		}

		public static byte[] SteamGridDbArt(string title, string kind)
		{
			Dictionary<string, string> dictionary = SgdbHeaders();
			if (dictionary == null)
			{
				return null;
			}
			string text = SgdbGameId(title, dictionary);
			if (text.Length == 0)
			{
				return null;
			}
			string text2 = ((kind == "logo") ? ("logos/game/" + text + "?types=static&nsfw=false&humor=false") : ("heroes/game/" + text + "?types=static&nsfw=false&humor=false"));
			try
			{
				Dictionary<string, object> dictionary2 = Util.Dict(Util.ParseJson(SgdbGet("https://www.steamgriddb.com/api/v2/" + text2, dictionary)));
				foreach (object item in Util.List(dictionary2.ContainsKey("data") ? dictionary2["data"] : null))
				{
					string url = Util.S(Util.Dict(item), "url");
					if (AllowedUrl(url))
					{
						byte[] array = Fetch(url, null);
						if (array != null)
						{
							return array;
						}
					}
				}
			}
			catch (SgdbPaused)
			{
			}
			catch (Exception ex)
			{
				Store.Warn("SteamGridDB (" + kind + "): " + ex.Message);
			}
			return null;
		}

		public static byte[] SteamGridDbByName(string title)
		{
			Dictionary<string, string> dictionary = SgdbHeaders();
			if (dictionary == null)
			{
				return null;
			}
			string text = SgdbGameId(title, dictionary);
			if (text.Length == 0)
			{
				return null;
			}
			foreach (Dictionary<string, object> item in SgdbGrids("game/" + text, dictionary))
			{
				string url = Util.S(item, "url");
				if (AllowedUrl(url))
				{
					byte[] array = Fetch(url, null);
					if (array != null)
					{
						return array;
					}
				}
			}
			return null;
		}

		public static List<object> Candidates(string system, string title)
		{
			List<object> list = new List<object>();
			foreach (string item in RomRules.CoverFolders(system))
			{
				foreach (KeyValuePair<string, double> item2 in Ranked(LibretroIndex(item), title, 8, 0.45))
				{
					list.Add(new Dictionary<string, object>
					{
						{
							"url",
							LibretroUrl(item, item2.Key)
						},
						{ "source", "Libretro" },
						{ "label", item2.Key }
					});
				}
			}
			Dictionary<string, string> dictionary = SgdbHeaders();
			if (dictionary != null)
			{
				string text = SgdbGameId(title, dictionary);
				List<Dictionary<string, object>> source = ((text.Length > 0) ? SgdbGrids("game/" + text, dictionary) : new List<Dictionary<string, object>>());
				foreach (Dictionary<string, object> item3 in source.Take(12))
				{
					string text2 = Util.S(item3, "url");
					string text3 = Util.S(item3, "thumb");
					if (AllowedUrl(text2))
					{
						list.Add(new Dictionary<string, object>
						{
							{ "url", text2 },
							{
								"thumb",
								AllowedUrl(text3) ? text3 : text2
							},
							{ "source", "SteamGridDB" },
							{ "label", title }
						});
					}
				}
			}
			return list.Take(24).ToList();
		}

		public static string CoverFile(string system, string name)
		{
			string text = RomRules.CoverName(name);
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			foreach (char oldChar in invalidFileNameChars)
			{
				text = text.Replace(oldChar, '_');
			}
			return Path.Combine(Store.Dir, "covers", system, text + ".png");
		}

		public static void Apply(string system, string name, string url)
		{
			if (!Regex.IsMatch(system ?? "", "^[a-z0-9]+$") || string.IsNullOrEmpty(name) || name.Length > 200)
			{
				throw new ApiException("Pedido inválido.", 400);
			}
			if (!AllowedUrl(url))
			{
				throw new ApiException("Endereço de imagem não permitido.", 400);
			}
			byte[] array = (url.StartsWith("https://raw.githubusercontent.com/libretro-thumbnails/") ? FetchLibretro(url) : Fetch(url, null));
			if (array == null)
			{
				throw new ApiException("Não consegui baixar esta imagem.", 400);
			}
			string text = CoverFile(system, name);
			Directory.CreateDirectory(Path.GetDirectoryName(text));
			File.WriteAllBytes(text, array);
			try
			{
				if (File.Exists(text + ".miss"))
				{
					File.Delete(text + ".miss");
				}
			}
			catch
			{
			}
			WriteMeta(text, new Uri(url).Host, name);
		}
	}
}
