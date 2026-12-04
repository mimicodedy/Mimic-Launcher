using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace ArcadeHub
{
	public class DatIndex
	{
		public Dictionary<string, DatGame> ByName = new Dictionary<string, DatGame>(StringComparer.OrdinalIgnoreCase);

		public Dictionary<string, List<DatGame>> ByCrc = new Dictionary<string, List<DatGame>>();

		public Dictionary<string, List<DatGame>> ByNormKey = new Dictionary<string, List<DatGame>>();

		public string FileName = "";

		private static Dictionary<string, DatIndex> cache = new Dictionary<string, DatIndex>(StringComparer.OrdinalIgnoreCase);

		public static DatIndex ForFile(string path)
		{
			lock (cache)
			{
				DatIndex value;
				if (cache.TryGetValue(path, out value))
				{
					return value;
				}
			}
			DatIndex datIndex = new DatIndex();
			try
			{
				datIndex.Load(path);
				datIndex.FileName = Path.GetFileName(path);
			}
			catch (Exception ex)
			{
				Store.Log(ex);
				return null;
			}
			lock (cache)
			{
				cache[path] = datIndex;
				return datIndex;
			}
		}

		private void Load(string path)
		{
			bool flag;
			using (StreamReader streamReader = new StreamReader(path, Encoding.UTF8, true))
			{
				char[] array = new char[512];
				int length = streamReader.Read(array, 0, array.Length);
				flag = new string(array, 0, length).TrimStart('\ufeff', ' ', '\t', '\r', '\n').StartsWith("<");
			}
			if (flag)
			{
				LoadXml(path);
			}
			else
			{
				LoadText(path);
			}
		}

		private static void AddList(Dictionary<string, List<DatGame>> map, string key, DatGame g)
		{
			if (key.Length != 0)
			{
				List<DatGame> value;
				if (!map.TryGetValue(key, out value))
				{
					value = (map[key] = new List<DatGame>());
				}
				if (!value.Contains(g))
				{
					value.Add(g);
				}
			}
		}

		public static string NormKey(string s)
		{
			s = Regex.Replace(s, "^(.*?), (The|A|An)\\b(.*)$", "$2 $1$3");
			s = Regex.Replace(s, "\\([^)]*\\)|\\[[^\\]]*\\]", " ");
			StringBuilder stringBuilder = new StringBuilder();
			string text = s.ToLowerInvariant();
			foreach (char c in text)
			{
				if (char.IsLetterOrDigit(c))
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}

		private void Add(DatGame g)
		{
			if (g == null || g.Name.Length == 0)
			{
				return;
			}
			if (string.IsNullOrEmpty(g.Description))
			{
				g.Description = g.Name;
			}
			if (!ByName.ContainsKey(g.Name))
			{
				ByName[g.Name] = g;
			}
			foreach (string crc in g.Crcs)
			{
				AddList(ByCrc, crc, g);
			}
			AddList(ByNormKey, NormKey(g.Name), g);
			if (g.Description != g.Name)
			{
				AddList(ByNormKey, NormKey(g.Description), g);
			}
		}

		private static bool IsGameTag(string n)
		{
			if (!(n == "game") && !(n == "machine"))
			{
				return n == "software";
			}
			return true;
		}

		private void LoadXml(string path)
		{
			XmlReaderSettings xmlReaderSettings = new XmlReaderSettings();
			xmlReaderSettings.DtdProcessing = DtdProcessing.Ignore;
			xmlReaderSettings.XmlResolver = null;
			xmlReaderSettings.IgnoreComments = true;
			xmlReaderSettings.CheckCharacters = false;
			using (XmlReader xmlReader = XmlReader.Create(path, xmlReaderSettings))
			{
				DatGame datGame = null;
				bool flag = true;
				while (!flag || xmlReader.Read())
				{
					flag = true;
					if (xmlReader.NodeType == XmlNodeType.Element)
					{
						string name = xmlReader.Name;
						if (IsGameTag(name))
						{
							datGame = new DatGame();
							datGame.Name = xmlReader.GetAttribute("name") ?? "";
							datGame.IsBios = xmlReader.GetAttribute("isbios") == "yes";
							datGame.IsDevice = xmlReader.GetAttribute("isdevice") == "yes";
							if (xmlReader.IsEmptyElement)
							{
								Add(datGame);
								datGame = null;
							}
						}
						else if (datGame != null && name == "description")
						{
							datGame.Description = xmlReader.ReadElementContentAsString();
							flag = false;
						}
						else if (datGame != null && name == "rom")
						{
							string attribute = xmlReader.GetAttribute("crc");
							if (!string.IsNullOrEmpty(attribute))
							{
								datGame.Crcs.Add(attribute.ToLowerInvariant().PadLeft(8, '0'));
							}
						}
					}
					else if (xmlReader.NodeType == XmlNodeType.EndElement && IsGameTag(xmlReader.Name))
					{
						if (datGame != null)
						{
							Add(datGame);
						}
						datGame = null;
					}
				}
			}
		}

		private static string Unquote(string t)
		{
			return t.Trim().Trim('"');
		}

		private void LoadText(string path)
		{
			DatGame datGame = null;
			foreach (string item in File.ReadLines(path))
			{
				string text = item.Trim();
				if (text.StartsWith("game (") || text.StartsWith("machine (") || text.StartsWith("resource ("))
				{
					datGame = new DatGame();
				}
				else
				{
					if (datGame == null)
					{
						continue;
					}
					if (text == ")")
					{
						Add(datGame);
						datGame = null;
					}
					else if (text.StartsWith("rom ("))
					{
						Match match = Regex.Match(text, "\\bcrc\\s+([0-9A-Fa-f]{1,8})");
						if (match.Success)
						{
							datGame.Crcs.Add(match.Groups[1].Value.ToLowerInvariant().PadLeft(8, '0'));
						}
					}
					else if (text.StartsWith("name "))
					{
						datGame.Name = Unquote(text.Substring(5));
					}
					else if (text.StartsWith("description "))
					{
						datGame.Description = Unquote(text.Substring(12));
					}
				}
			}
		}

		public static List<string> CrcsOf(string file, string ext)
		{
			List<string> list = new List<string>();
			switch (ext)
			{
			case "zip":
				list = ArchiveInspector.Crcs(file);
				if (list.Count == 0)
				{
					list = ZipUtil.Crcs(file);
				}
				return list;
			case "7z":
			case "rar":
			case "chd":
			case "iso":
			case "cue":
			case "bin":
				return list;
			default:
				try
				{
					long length = new FileInfo(file).Length;
					if (length > 0 && length <= 67108864)
					{
						list.Add(Crc.OfFile(file));
					}
				}
				catch
				{
				}
				return list;
			}
		}

		public DatGame Vote(List<string> crcs)
		{
			Dictionary<DatGame, int> dictionary = new Dictionary<DatGame, int>();
			DatGame datGame = null;
			int num = 0;
			foreach (string crc in crcs)
			{
				List<DatGame> value;
				if (!ByCrc.TryGetValue(crc, out value))
				{
					continue;
				}
				foreach (DatGame item in value)
				{
					int value2;
					dictionary.TryGetValue(item, out value2);
					value2 = (dictionary[item] = value2 + 1);
					if (value2 > num || (value2 == num && datGame != null && item.Crcs.Count < datGame.Crcs.Count))
					{
						datGame = item;
						num = value2;
					}
				}
			}
			if (datGame != null && num * 2 >= crcs.Count)
			{
				return datGame;
			}
			return null;
		}

		private static int RegionScore(string name)
		{
			string text = name.ToLowerInvariant();
			int num = 0;
			if (text.Contains("(usa") || text.Contains("world"))
			{
				num += 4;
			}
			else if (text.Contains("europe"))
			{
				num += 3;
			}
			else if (text.Contains("japan"))
			{
				num += 2;
			}
			if (text.Contains("(proto") || text.Contains("(beta") || text.Contains("(demo") || text.Contains("(unl") || text.Contains("(sample"))
			{
				num -= 5;
			}
			return num;
		}

		public List<DatGame> Search(string q, int max)
		{
			string[] array = (from x in Regex.Split(q.ToLowerInvariant(), "[^a-z0-9]+")
				where x.Length > 0
				select x).ToArray();
			List<DatGame> list = new List<DatGame>();
			if (array.Length == 0)
			{
				return list;
			}
			foreach (DatGame value2 in ByName.Values)
			{
				if (value2.IsBios || value2.IsDevice)
				{
					continue;
				}
				string text = (value2.Description + " " + value2.Name).ToLowerInvariant();
				bool flag = true;
				string[] array2 = array;
				foreach (string value in array2)
				{
					if (!text.Contains(value))
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					list.Add(value2);
				}
			}
			list.Sort((DatGame a, DatGame b) => a.Description.Length.CompareTo(b.Description.Length));
			if (list.Count > max)
			{
				list.RemoveRange(max, list.Count - max);
			}
			return list;
		}

		public DatGame ByNorm(string baseName)
		{
			List<DatGame> value;
			if (!ByNormKey.TryGetValue(NormKey(baseName), out value) || value.Count == 0)
			{
				return null;
			}
			DatGame datGame = value[0];
			foreach (DatGame item in value)
			{
				if (RegionScore(item.Name) > RegionScore(datGame.Name))
				{
					datGame = item;
				}
			}
			return datGame;
		}
	}
}
