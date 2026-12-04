using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class PortSettings
	{
		private class Cfg
		{
			public string id;

			public string format;

			public string file;
		}

		private static readonly Dictionary<string, string> builtIn = new Dictionary<string, string> { { "perfectdark", "{\n  \"config\": [ { \"id\": \"main\", \"format\": \"ini\", \"file\": \"{install}/pd.ini\" } ],\n  \"groups\": [ { \"id\": \"Avançado\", \"advanced\": true } ],\n  \"settings\": [\n    { \"id\": \"fullscreen\", \"label\": \"Tela cheia\", \"group\": \"Vídeo\", \"help\": \"Abrir o jogo ocupando a tela toda.\",\n      \"choices\": [ { \"label\": \"Desligada\", \"set\": { \"Video/DefaultFullscreen\": \"0\" } }, { \"label\": \"Ligada\", \"set\": { \"Video/DefaultFullscreen\": \"1\" } } ],\n      \"defaults\": { \"Video/DefaultFullscreen\": \"0\" } },\n    { \"id\": \"window\", \"label\": \"Tamanho da janela\", \"group\": \"Vídeo\", \"help\": \"Usado quando a tela cheia está desligada.\", \"when\": { \"Video/DefaultFullscreen\": \"0\" },\n      \"choices\": [\n        { \"label\": \"640 × 480 (original)\", \"set\": { \"Video/DefaultWidth\": \"640\", \"Video/DefaultHeight\": \"480\" } },\n        { \"label\": \"1280 × 960\", \"set\": { \"Video/DefaultWidth\": \"1280\", \"Video/DefaultHeight\": \"960\" } },\n        { \"label\": \"1280 × 720\", \"set\": { \"Video/DefaultWidth\": \"1280\", \"Video/DefaultHeight\": \"720\" } },\n        { \"label\": \"1600 × 900\", \"set\": { \"Video/DefaultWidth\": \"1600\", \"Video/DefaultHeight\": \"900\" } },\n        { \"label\": \"1920 × 1080\", \"set\": { \"Video/DefaultWidth\": \"1920\", \"Video/DefaultHeight\": \"1080\" } },\n        { \"label\": \"2560 × 1440\", \"set\": { \"Video/DefaultWidth\": \"2560\", \"Video/DefaultHeight\": \"1440\" } } ],\n      \"defaults\": { \"Video/DefaultWidth\": \"640\", \"Video/DefaultHeight\": \"480\" } },\n    { \"id\": \"vsync\", \"label\": \"V-Sync\", \"group\": \"Vídeo\", \"help\": \"Acompanha o monitor e evita cortes na imagem.\",\n      \"choices\": [ { \"label\": \"Ligado\", \"set\": { \"Video/VSync\": \"1\" } }, { \"label\": \"Desligado\", \"set\": { \"Video/VSync\": \"0\" } } ],\n      \"defaults\": { \"Video/VSync\": \"1\" } },\n    { \"id\": \"fpslimit\", \"label\": \"Limite de quadros\", \"group\": \"Vídeo\", \"help\": \"Sem limite, o V-Sync decide.\",\n      \"choices\": [ { \"label\": \"Sem limite\", \"set\": { \"Video/FramerateLimit\": \"0\" } }, { \"label\": \"30 fps\", \"set\": { \"Video/FramerateLimit\": \"30\" } },\n        { \"label\": \"60 fps\", \"set\": { \"Video/FramerateLimit\": \"60\" } }, { \"label\": \"120 fps\", \"set\": { \"Video/FramerateLimit\": \"120\" } },\n        { \"label\": \"144 fps\", \"set\": { \"Video/FramerateLimit\": \"144\" } } ],\n      \"defaults\": { \"Video/FramerateLimit\": \"0\" } },\n    { \"id\": \"msaa\", \"label\": \"Anti-serrilhado (MSAA)\", \"group\": \"Vídeo\", \"help\": \"Suaviza as bordas. Valores altos pesam mais na placa de vídeo.\",\n      \"choices\": [ { \"label\": \"Desligado\", \"set\": { \"Video/MSAA\": \"1\" } }, { \"label\": \"2x\", \"set\": { \"Video/MSAA\": \"2\" } },\n        { \"label\": \"4x\", \"set\": { \"Video/MSAA\": \"4\" } }, { \"label\": \"8x\", \"set\": { \"Video/MSAA\": \"8\" } } ],\n      \"defaults\": { \"Video/MSAA\": \"1\" } },\n    { \"id\": \"texfilter\", \"label\": \"Filtro de textura\", \"group\": \"Vídeo\", \"help\": \"Pixelado, suavizado ou o filtro de 3 pontos do Nintendo 64.\",\n      \"choices\": [ { \"label\": \"Pixelado\", \"set\": { \"Video/TextureFilter\": \"0\" } }, { \"label\": \"Suavizado\", \"set\": { \"Video/TextureFilter\": \"1\" } },\n        { \"label\": \"3 pontos (como no N64)\", \"set\": { \"Video/TextureFilter\": \"2\" } } ],\n      \"defaults\": { \"Video/TextureFilter\": \"1\" } },\n    { \"id\": \"aniso\", \"label\": \"Filtro anisotrópico\", \"group\": \"Vídeo\", \"help\": \"Deixa nítidas as texturas vistas de lado, como o chão.\",\n      \"choices\": [ { \"label\": \"Desligado\", \"set\": { \"Video/AnisotropicFilter\": \"1\" } }, { \"label\": \"2x\", \"set\": { \"Video/AnisotropicFilter\": \"2\" } },\n        { \"label\": \"4x\", \"set\": { \"Video/AnisotropicFilter\": \"4\" } }, { \"label\": \"8x\", \"set\": { \"Video/AnisotropicFilter\": \"8\" } },\n        { \"label\": \"16x\", \"set\": { \"Video/AnisotropicFilter\": \"16\" } } ],\n      \"defaults\": { \"Video/AnisotropicFilter\": \"4\" } },\n    { \"id\": \"showfps\", \"label\": \"Mostrar FPS\", \"group\": \"Vídeo\",\n      \"choices\": [ { \"label\": \"Não\", \"set\": { \"Video/DisplayFPS\": \"0\" } }, { \"label\": \"Sim\", \"set\": { \"Video/DisplayFPS\": \"1\" } } ],\n      \"defaults\": { \"Video/DisplayFPS\": \"0\" } },\n    { \"id\": \"fbeffects\", \"label\": \"Efeitos de tela\", \"group\": \"Avançado\", \"advanced\": true, \"help\": \"Desfoques e brilhos do jogo. Desligar ajuda em PCs fracos.\",\n      \"choices\": [ { \"label\": \"Ligados\", \"set\": { \"Video/FramebufferEffects\": \"1\" } }, { \"label\": \"Desligados\", \"set\": { \"Video/FramebufferEffects\": \"0\" } } ],\n      \"defaults\": { \"Video/FramebufferEffects\": \"1\" } },\n    { \"id\": \"skipintro\", \"label\": \"Pular introdução\", \"group\": \"Jogo\",\n      \"choices\": [ { \"label\": \"Não\", \"set\": { \"Game/SkipIntro\": \"0\" } }, { \"label\": \"Sim\", \"set\": { \"Game/SkipIntro\": \"1\" } } ],\n      \"defaults\": { \"Game/SkipIntro\": \"0\" } },\n    { \"id\": \"centerhud\", \"label\": \"HUD no centro (4:3)\", \"group\": \"Jogo\", \"help\": \"Mantém o HUD na área do quadro original em telas largas.\",\n      \"choices\": [ { \"label\": \"Não\", \"set\": { \"Game/CenterHUD\": \"0\" } }, { \"label\": \"Sim\", \"set\": { \"Game/CenterHUD\": \"1\" } } ],\n      \"defaults\": { \"Game/CenterHUD\": \"0\" } },\n    { \"id\": \"fov\", \"label\": \"Campo de visão\", \"group\": \"Jogo\", \"help\": \"60 é o original.\",\n      \"slider\": { \"key\": \"Game.Player1/FovY\", \"min\": 45, \"max\": 120, \"step\": 5, \"format\": \"%.6f\" },\n      \"defaults\": { \"Game.Player1/FovY\": \"60.000000\" } },\n    { \"id\": \"shake\", \"label\": \"Tremor da tela\", \"group\": \"Jogo\",\n      \"slider\": { \"key\": \"Game/ScreenShakeIntensity\", \"min\": 0, \"max\": 1, \"step\": 0.1, \"format\": \"%.6f\" },\n      \"defaults\": { \"Game/ScreenShakeIntensity\": \"1.000000\" } },\n    { \"id\": \"mousex\", \"label\": \"Sensibilidade do mouse\", \"group\": \"Controles\",\n      \"slider\": { \"key\": \"Input/MouseSpeedX\", \"min\": 0.5, \"max\": 10, \"step\": 0.5, \"format\": \"%.6f\" },\n      \"defaults\": { \"Input/MouseSpeedX\": \"2.500000\" } },\n    { \"id\": \"rumble\", \"label\": \"Vibração do controle\", \"group\": \"Controles\",\n      \"slider\": { \"key\": \"Input.Player1/RumbleScale\", \"min\": 0, \"max\": 1, \"step\": 0.1, \"format\": \"%.6f\" },\n      \"defaults\": { \"Input.Player1/RumbleScale\": \"0.500000\" } },\n    { \"id\": \"swapsticks\", \"label\": \"Trocar analógicos\", \"group\": \"Controles\", \"help\": \"Ligado: andar no analógico esquerdo e mirar no direito.\",\n      \"choices\": [ { \"label\": \"Ligado\", \"set\": { \"Input.Player1/SwapSticks\": \"1\" } }, { \"label\": \"Desligado\", \"set\": { \"Input.Player1/SwapSticks\": \"0\" } } ],\n      \"defaults\": { \"Input.Player1/SwapSticks\": \"1\" } }\n  ]\n}" } };

		private static readonly Regex keyName = new Regex("^([A-Z0-9]|F([1-9]|1[0-2])|Space|Return|Escape|Tab|Backspace|Shift|Ctrl|Alt|Up|Down|Left|Right|Mouse (Left|Right|Middle|4|5)|Wheel (Up|Down))$");

		private static Dictionary<string, object> Profile(string id, string folder, out string source)
		{
			Dictionary<string, object> dictionary = PortManager.Manifest(folder);
			if (dictionary != null && dictionary.ContainsKey("settings"))
			{
				source = "manifest";
				return dictionary;
			}
			string value;
			if (builtIn.TryGetValue(id, out value))
			{
				source = "hub";
				return Util.Dict(Util.ParseJson(value));
			}
			source = "none";
			return new Dictionary<string, object>();
		}

		private static List<Cfg> Configs(Dictionary<string, object> p, string folder)
		{
			List<Cfg> list = new List<Cfg>();
			foreach (object item in Util.List(p.ContainsKey("config") ? p["config"] : null))
			{
				Dictionary<string, object> dictionary = Util.Dict(item);
				Cfg cfg = new Cfg();
				cfg.id = Util.S(dictionary, "id");
				if (cfg.id.Length == 0)
				{
					cfg.id = "main";
				}
				cfg.format = Util.S(dictionary, "format").ToLowerInvariant();
				cfg.file = ResolveFile(dictionary.ContainsKey("file") ? dictionary["file"] : null, folder);
				if (cfg.file.Length > 0 && (cfg.format == "ini" || cfg.format == "toml" || cfg.format == "json"))
				{
					list.Add(cfg);
				}
			}
			return list;
		}

		private static string ResolveFile(object spec, string folder)
		{
			if (spec is string)
			{
				return Safe(Fill((string)spec, folder));
			}
			string text = "";
			foreach (object item in Util.List(spec))
			{
				Dictionary<string, object> d = Util.Dict(item);
				string text2 = Safe(Fill(Util.S(d, "path"), folder));
				string text3 = Util.S(d, "if");
				if (text2.Length == 0)
				{
					continue;
				}
				if (text3.Length == 0)
				{
					if (text.Length == 0)
					{
						text = text2;
					}
					continue;
				}
				string path = Fill(text3, folder);
				if (!File.Exists(path) && !Directory.Exists(path))
				{
					continue;
				}
				return text2;
			}
			return text;
		}

		private static string Fill(string s, string folder)
		{
			string text = (s ?? "").Replace("{install}", folder).Replace("{data}", Path.Combine(folder, "recompdata")).Replace("{documents}", Environment.GetFolderPath(Environment.SpecialFolder.Personal))
				.Replace("{local}", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
				.Replace("{config}", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))
				.Replace("{appdata}", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))
				.Replace("{home}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
			return text.Replace('/', '\\');
		}

		private static string Safe(string path)
		{
			if (Regex.IsMatch(path, "\\{[a-z_:]+\\}"))
			{
				return "";
			}
			try
			{
				string fullPath = Path.GetFullPath(path);
				switch (Path.GetExtension(fullPath).ToLowerInvariant())
				{
				case ".exe":
				case ".dll":
				case ".bat":
				case ".cmd":
				case ".ps1":
					return "";
				default:
					return fullPath;
				}
			}
			catch
			{
				return "";
			}
		}

		private static string SplitKey(string key, out string section)
		{
			int num = key.LastIndexOf('/');
			section = ((num > 0) ? key.Substring(0, num) : "");
			if (num <= 0)
			{
				return key;
			}
			return key.Substring(num + 1);
		}

		private static Dictionary<string, string> ReadIni(string file)
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			if (!File.Exists(file))
			{
				return dictionary;
			}
			string text = "";
			string[] array = File.ReadAllLines(file);
			foreach (string text2 in array)
			{
				string text3 = text2.Trim();
				if (text3.Length == 0 || text3.StartsWith(";") || text3.StartsWith("#"))
				{
					continue;
				}
				Match match = Regex.Match(text3, "^\\[\\s*([^\\]]+?)\\s*\\]$");
				if (match.Success)
				{
					text = match.Groups[1].Value;
					continue;
				}
				int num = text3.IndexOf('=');
				if (num > 0)
				{
					string text4 = text3.Substring(0, num).Trim();
					string value = text3.Substring(num + 1).Trim();
					dictionary[((text.Length > 0) ? (text + "/") : "") + text4] = value;
				}
			}
			return dictionary;
		}

		private static void WriteIni(string file, Dictionary<string, string> changes)
		{
			List<string> list = (File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>());
			foreach (KeyValuePair<string, string> change in changes)
			{
				string section;
				string text = SplitKey(change.Key, out section);
				string text2 = "";
				int num = -1;
				int num2 = -1;
				bool flag = section.Length == 0;
				if (section.Length == 0)
				{
					num = 0;
				}
				for (int i = 0; i < list.Count; i++)
				{
					string text3 = list[i].Trim();
					Match match = Regex.Match(text3, "^\\[\\s*([^\\]]+?)\\s*\\]$");
					if (match.Success)
					{
						if (section.Length == 0 && num == 0)
						{
							num = i;
							break;
						}
						text2 = match.Groups[1].Value;
						flag = text2.Equals(section, StringComparison.OrdinalIgnoreCase);
						if (flag)
						{
							num = i + 1;
						}
					}
					else if (flag)
					{
						if (text3.Length > 0 && !text3.StartsWith(";") && !text3.StartsWith("#"))
						{
							num = i + 1;
						}
						int num3 = text3.IndexOf('=');
						if (num3 > 0 && text3.Substring(0, num3).Trim().Equals(text, StringComparison.OrdinalIgnoreCase))
						{
							num2 = i;
							break;
						}
					}
				}
				bool flag2 = list.Any((string l) => Regex.IsMatch(l, "^\\s*[A-Za-z0-9_.]+\\s+=\\s+"));
				string text4 = text + (flag2 ? " = " : "=") + change.Value;
				if (num2 >= 0)
				{
					string value = Regex.Match(list[num2], "^\\s*").Value;
					string value2 = Regex.Match(list[num2], "\\s+[;#].*$").Value;
					list[num2] = value + text4 + ((change.Value.Contains("#") || change.Value.Contains(";")) ? "" : value2);
					continue;
				}
				if (num >= 0 && (section.Length == 0 || num > 0))
				{
					list.Insert(Math.Min(num, list.Count), text4);
					continue;
				}
				if (list.Count > 0 && list[list.Count - 1].Trim().Length > 0)
				{
					list.Add("");
				}
				list.Add("[" + section + "]");
				list.Add(text4);
			}
			Backup(file);
			Directory.CreateDirectory(Path.GetDirectoryName(file));
			Util.AtomicWrite(file, string.Join(Environment.NewLine, list) + Environment.NewLine);
		}

		private static object JsonGet(Dictionary<string, object> root, string key)
		{
			object value = root;
			string[] array = key.Split('.', '/');
			foreach (string key2 in array)
			{
				Dictionary<string, object> dictionary = value as Dictionary<string, object>;
				if (dictionary == null || !dictionary.TryGetValue(key2, out value))
				{
					return null;
				}
			}
			return value;
		}

		private static string JsonText(object v)
		{
			if (v == null)
			{
				return null;
			}
			if (v is bool)
			{
				if (!(bool)v)
				{
					return "false";
				}
				return "true";
			}
			if (v is string)
			{
				return string.Concat("\"", v, "\"");
			}
			if (v is decimal)
			{
				return ((decimal)v).ToString(CultureInfo.InvariantCulture);
			}
			if (v is double)
			{
				return ((double)v).ToString(CultureInfo.InvariantCulture);
			}
			return Convert.ToString(v, CultureInfo.InvariantCulture);
		}

		private static object JsonValue(string raw)
		{
			string text = (raw ?? "").Trim();
			if (text == "true")
			{
				return true;
			}
			if (text == "false")
			{
				return false;
			}
			if (text.StartsWith("\"") && text.EndsWith("\"") && text.Length >= 2)
			{
				return text.Substring(1, text.Length - 2);
			}
			decimal result;
			if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
			{
				return result;
			}
			return text;
		}

		private static Dictionary<string, object> ReadJson(string file)
		{
			try
			{
				return File.Exists(file) ? Util.Dict(Util.ParseJson(File.ReadAllText(file, Encoding.UTF8))) : new Dictionary<string, object>();
			}
			catch
			{
				return new Dictionary<string, object>();
			}
		}

		private static void WriteJson(string file, Dictionary<string, string> changes)
		{
			Dictionary<string, object> dictionary = ReadJson(file);
			foreach (KeyValuePair<string, string> change in changes)
			{
				string[] array = change.Key.Split('.', '/');
				Dictionary<string, object> dictionary2 = dictionary;
				for (int i = 0; i < array.Length - 1; i++)
				{
					object value;
					if (!dictionary2.TryGetValue(array[i], out value) || !(value is Dictionary<string, object>))
					{
						value = new Dictionary<string, object>();
						dictionary2[array[i]] = value;
					}
					dictionary2 = (Dictionary<string, object>)value;
				}
				dictionary2[array[array.Length - 1]] = JsonValue(change.Value);
			}
			Backup(file);
			Directory.CreateDirectory(Path.GetDirectoryName(file));
			Util.AtomicWrite(file, Store.Json().Serialize(dictionary));
		}

		private static void Backup(string file)
		{
			try
			{
				string text = file + ".arcadehub-original";
				if (File.Exists(file) && !File.Exists(text))
				{
					File.Copy(file, text);
				}
			}
			catch
			{
			}
		}

		private static string Current(Cfg c, string key, Dictionary<string, Dictionary<string, string>> iniCache, Dictionary<string, Dictionary<string, object>> jsonCache)
		{
			if (c.format == "json")
			{
				Dictionary<string, object> value;
				if (!jsonCache.TryGetValue(c.file, out value))
				{
					value = ReadJson(c.file);
					jsonCache[c.file] = value;
				}
				return JsonText(JsonGet(value, key));
			}
			Dictionary<string, string> value2;
			if (!iniCache.TryGetValue(c.file, out value2))
			{
				value2 = ReadIni(c.file);
				iniCache[c.file] = value2;
			}
			string value3;
			if (!value2.TryGetValue(key, out value3))
			{
				return null;
			}
			return value3;
		}

		private static bool Same(string a, string b)
		{
			if (a == null || b == null)
			{
				return false;
			}
			string text = a.Trim().Trim('"');
			string text2 = b.Trim().Trim('"');
			if (text.Equals(text2, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			double result;
			double result2;
			if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && double.TryParse(text2, NumberStyles.Float, CultureInfo.InvariantCulture, out result2))
			{
				return Math.Abs(result - result2) < 1E-06;
			}
			return false;
		}

		private static string Format(double v, string fmt)
		{
			Match match = Regex.Match(fmt ?? "", "%\\.(\\d+)f");
			if (match.Success)
			{
				return v.ToString("F" + match.Groups[1].Value, CultureInfo.InvariantCulture);
			}
			if ((fmt ?? "") == "%d")
			{
				return Math.Round(v).ToString(CultureInfo.InvariantCulture);
			}
			return v.ToString("0.######", CultureInfo.InvariantCulture);
		}

		public static object Describe(string id, string folder, Dictionary<string, object> rec)
		{
			string source;
			Dictionary<string, object> dictionary = Profile(id, folder, out source);
			List<Cfg> cfgs = Configs(dictionary, folder);
			Dictionary<string, Dictionary<string, string>> ini = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			Dictionary<string, Dictionary<string, object>> json = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
			Dictionary<string, object> d = Util.Dict(rec.ContainsKey("argSettings") ? rec["argSettings"] : null);
			HashSet<string> hashSet = new HashSet<string>(from g in Util.List(dictionary.ContainsKey("groups") ? dictionary["groups"] : null)
				select Util.Dict(g) into g
				where Util.B(g, "advanced")
				select Util.S(g, "id"));
			Func<string, string, Dictionary<string, object>, string> value = (string text6, string key, Dictionary<string, object> d4) =>
			{
				Cfg cfg = cfgs.FirstOrDefault((Cfg x) => x.id == ((text6.Length == 0) ? "main" : text6));
				string text5 = ((cfg == null) ? null : Current(cfg, key, ini, json));
				return text5 ?? Util.S(d4, key);
			};
			List<object> list = new List<object>();
			foreach (object item in Util.List(dictionary.ContainsKey("settings") ? dictionary["settings"] : null))
			{
				Dictionary<string, object> dictionary2 = Util.Dict(item);
				string text = Util.S(dictionary2, "id");
				string target = Util.S(dictionary2, "in");
				if (text.Length == 0)
				{
					continue;
				}
				Dictionary<string, object> defs = Util.Dict(dictionary2.ContainsKey("defaults") ? dictionary2["defaults"] : null);
				bool flag = target == "args";
				Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
				dictionary3.Add("id", text);
				dictionary3.Add("label", Util.S(dictionary2, "label"));
				dictionary3.Add("help", Util.S(dictionary2, "help"));
				dictionary3.Add("group", Util.S(dictionary2, "group"));
				dictionary3.Add("advanced", Util.B(dictionary2, "advanced") || hashSet.Contains(Util.S(dictionary2, "group")));
				Dictionary<string, object> dictionary4 = dictionary3;
				bool flag2 = true;
				foreach (KeyValuePair<string, object> item2 in Util.Dict(dictionary2.ContainsKey("when") ? dictionary2["when"] : null))
				{
					if (!Same(value("", item2.Key, defs), (item2.Value ?? "").ToString()))
					{
						flag2 = false;
					}
				}
				dictionary4["enabled"] = flag2;
				if (dictionary2.ContainsKey("slider"))
				{
					Dictionary<string, object> d2 = Util.Dict(dictionary2["slider"]);
					double num = Num(d2, "min", 0.0);
					double num2 = Num(d2, "max", 1.0);
					double num3 = Num(d2, "step", 0.1);
					string text2 = (flag ? Util.S(d, text) : value(target, Util.S(d2, "key"), defs));
					double result;
					if (!double.TryParse(text2 ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out result))
					{
						result = num;
					}
					dictionary4["type"] = "slider";
					dictionary4["min"] = num;
					dictionary4["max"] = num2;
					dictionary4["step"] = num3;
					dictionary4["value"] = result;
					dictionary4["text"] = result.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
				}
				else if (dictionary2.ContainsKey("choices"))
				{
					List<object> list2 = Util.List(dictionary2["choices"]);
					int num4 = -1;
					if (flag)
					{
						int result2;
						num4 = (int.TryParse(Util.S(d, text), out result2) ? result2 : 0);
					}
					else
					{
						for (int num5 = 0; num5 < list2.Count; num5++)
						{
							if (num4 >= 0)
							{
								break;
							}
							Dictionary<string, object> dictionary5 = Util.Dict(Util.Dict(list2[num5]).ContainsKey("set") ? Util.Dict(list2[num5])["set"] : null);
							if (dictionary5.Count > 0 && dictionary5.All((KeyValuePair<string, object> kv) => Same(value(target, kv.Key, defs), (kv.Value ?? "").ToString())))
							{
								num4 = num5;
							}
						}
					}
					dictionary4["type"] = "choices";
					dictionary4["choices"] = ((IEnumerable<object>)list2).Select((Func<object, object>)((object c) => Util.S(Util.Dict(c), "label"))).ToList();
					dictionary4["current"] = num4;
					if (num4 < 0)
					{
						Dictionary<string, object> dictionary6 = ((list2.Count > 0) ? Util.Dict(list2[0]) : new Dictionary<string, object>());
						Dictionary<string, object> dictionary7 = Util.Dict(dictionary6.ContainsKey("set") ? dictionary6["set"] : null);
						dictionary4["text"] = ((dictionary7.Count > 0) ? ("Personalizado: " + value(target, dictionary7.Keys.First(), defs)) : "Personalizado");
					}
				}
				else
				{
					if (!dictionary2.ContainsKey("bindings"))
					{
						continue;
					}
					Dictionary<string, object> dictionary8 = Util.Dict(dictionary2["bindings"]);
					string text3 = Util.S(dictionary8, "separator");
					if (text3.Length == 0)
					{
						text3 = "|";
					}
					int result3;
					if (!int.TryParse(Util.S(dictionary8, "max"), out result3) || result3 < 1)
					{
						result3 = 2;
					}
					List<object> list3 = new List<object>();
					foreach (object item3 in Util.List(dictionary8.ContainsKey("actions") ? dictionary8["actions"] : null))
					{
						Dictionary<string, object> d3 = Util.Dict(item3);
						string text4 = value(target, Util.S(d3, "key"), defs) ?? "";
						list3.Add(new Dictionary<string, object>
						{
							{
								"label",
								Util.S(d3, "label")
							},
							{
								"key",
								Util.S(d3, "key")
							},
							{
								"keys",
								(from k in ((IEnumerable<string>)text4.Split(new string[1] { text3 }, StringSplitOptions.RemoveEmptyEntries)).Select((Func<string, object>)((string k) => k.Trim()))
									where ((string)k).Length > 0
									select k).ToList()
							}
						});
					}
					dictionary4["type"] = "bindings";
					dictionary4["actions"] = list3;
					dictionary4["max"] = result3;
				}
				list.Add(dictionary4);
			}
			string value2 = ((source == "none") ? "Este port guarda as opções no menu dele mesmo. Abra o jogo e procure Opções/Settings." : "");
			if (source != "none" && cfgs.Count > 0 && !cfgs.Any((Cfg c) => File.Exists(c.file)))
			{
				value2 = "O arquivo de configuração ainda não existe: abra o jogo uma vez para ele ser criado. As mudanças daqui serão aplicadas mesmo assim.";
			}
			Dictionary<string, object> dictionary9 = new Dictionary<string, object>();
			dictionary9.Add("source", source);
			dictionary9.Add("settings", list);
			dictionary9.Add("note", value2);
			dictionary9.Add("files", ((IEnumerable<Cfg>)cfgs).Select((Func<Cfg, object>)((Cfg c) => c.file)).ToList());
			dictionary9.Add("extraArgs", Util.S(rec, "extraArgs"));
			return dictionary9;
		}

		private static double Num(Dictionary<string, object> d, string k, double def)
		{
			double result;
			if (!double.TryParse(Util.S(d, k), NumberStyles.Float, CultureInfo.InvariantCulture, out result))
			{
				return def;
			}
			return result;
		}

		public static void Apply(string id, string folder, Dictionary<string, object> rec, string settingId, int choice, string sliderValue, bool reset)
		{
			string source;
			Dictionary<string, object> dictionary = Profile(id, folder, out source);
			List<Cfg> source2 = Configs(dictionary, folder);
			Dictionary<string, object> dictionary2 = Util.Dict(rec.ContainsKey("argSettings") ? rec["argSettings"] : null);
			Dictionary<string, Dictionary<string, string>> writes = new Dictionary<string, Dictionary<string, string>>();
			Action<string, string, string> action = (string target, string key, string val) =>
			{
				string key2 = ((target.Length == 0) ? "main" : target);
				if (!writes.ContainsKey(key2))
				{
					writes[key2] = new Dictionary<string, string>();
				}
				writes[key2][key] = val;
			};
			bool flag = false;
			foreach (object item in Util.List(dictionary.ContainsKey("settings") ? dictionary["settings"] : null))
			{
				Dictionary<string, object> dictionary3 = Util.Dict(item);
				string text = Util.S(dictionary3, "id");
				string text2 = Util.S(dictionary3, "in");
				if (!reset && text != settingId)
				{
					continue;
				}
				flag = true;
				Dictionary<string, object> dictionary4 = Util.Dict(dictionary3.ContainsKey("defaults") ? dictionary3["defaults"] : null);
				if (text2 == "args")
				{
					if (reset)
					{
						dictionary2.Remove(text);
					}
					else if (dictionary3.ContainsKey("slider"))
					{
						dictionary2[text] = sliderValue;
					}
					else
					{
						dictionary2[text] = choice.ToString();
					}
					continue;
				}
				if (reset)
				{
					foreach (KeyValuePair<string, object> item2 in dictionary4)
					{
						action(text2, item2.Key, (item2.Value ?? "").ToString());
					}
					continue;
				}
				if (dictionary3.ContainsKey("slider"))
				{
					Dictionary<string, object> d = Util.Dict(dictionary3["slider"]);
					double result;
					if (!double.TryParse(sliderValue ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out result))
					{
						throw new ApiException("Valor inválido.", 400);
					}
					result = Math.Max(Num(d, "min", result), Math.Min(Num(d, "max", result), result));
					action(text2, Util.S(d, "key"), Format(result, Util.S(d, "format")));
					continue;
				}
				List<object> list = Util.List(dictionary3.ContainsKey("choices") ? dictionary3["choices"] : null);
				if (choice < 0 || choice >= list.Count)
				{
					throw new ApiException("Opção inválida.", 400);
				}
				foreach (KeyValuePair<string, object> item3 in Util.Dict(Util.Dict(list[choice]).ContainsKey("set") ? Util.Dict(list[choice])["set"] : null))
				{
					action(text2, item3.Key, (item3.Value ?? "").ToString());
				}
			}
			if (!flag)
			{
				throw new ApiException("Ajuste não encontrado.", 404);
			}
			foreach (KeyValuePair<string, Dictionary<string, string>> w in writes)
			{
				Func<Cfg, bool> predicate = (Cfg x) =>
				{
					string id2 = x.id;
					KeyValuePair<string, Dictionary<string, string>> keyValuePair3 = w;
					return id2 == keyValuePair3.Key;
				};
				Cfg cfg = source2.FirstOrDefault(predicate);
				if (cfg != null)
				{
					if (cfg.format == "json")
					{
						string file = cfg.file;
						KeyValuePair<string, Dictionary<string, string>> keyValuePair = w;
						WriteJson(file, keyValuePair.Value);
					}
					else
					{
						string file2 = cfg.file;
						KeyValuePair<string, Dictionary<string, string>> keyValuePair2 = w;
						WriteIni(file2, keyValuePair2.Value);
					}
				}
			}
			rec["argSettings"] = dictionary2;
		}

		public static void ApplyBinding(string id, string folder, string settingId, string actionKey, List<string> keys)
		{
			string source;
			Dictionary<string, object> dictionary = Profile(id, folder, out source);
			List<Cfg> source2 = Configs(dictionary, folder);
			foreach (object item in Util.List(dictionary.ContainsKey("settings") ? dictionary["settings"] : null))
			{
				Dictionary<string, object> dictionary2 = Util.Dict(item);
				if (Util.S(dictionary2, "id") != settingId || !dictionary2.ContainsKey("bindings"))
				{
					continue;
				}
				Dictionary<string, object> dictionary3 = Util.Dict(dictionary2["bindings"]);
				if (!Util.List(dictionary3.ContainsKey("actions") ? dictionary3["actions"] : null).Any((object a) => Util.S(Util.Dict(a), "key") == actionKey))
				{
					throw new ApiException("Ação inválida.", 400);
				}
				string text = Util.S(dictionary3, "separator");
				if (text.Length == 0)
				{
					text = "|";
				}
				int result;
				if (!int.TryParse(Util.S(dictionary3, "max"), out result) || result < 1)
				{
					result = 2;
				}
				Dictionary<string, object> d = Util.Dict(dictionary3.ContainsKey("names") ? dictionary3["names"] : null);
				List<string> list = new List<string>();
				foreach (string item2 in keys.Take(result))
				{
					if (!keyName.IsMatch(item2))
					{
						throw new ApiException("Tecla não suportada: " + item2, 400);
					}
					string text2 = Util.S(d, item2);
					list.Add((text2.Length > 0) ? text2 : item2);
				}
				string target = Util.S(dictionary2, "in");
				if (target.Length == 0)
				{
					target = "main";
				}
				Cfg cfg = source2.FirstOrDefault((Cfg x) => x.id == target);
				if (cfg == null)
				{
					throw new ApiException("O arquivo de configuração desta opção não foi encontrado.", 400);
				}
				Dictionary<string, string> dictionary4 = new Dictionary<string, string>();
				dictionary4.Add(actionKey, string.Join(text, list));
				Dictionary<string, string> changes = dictionary4;
				if (cfg.format == "json")
				{
					WriteJson(cfg.file, changes);
				}
				else
				{
					WriteIni(cfg.file, changes);
				}
				return;
			}
			throw new ApiException("Ajuste não encontrado.", 404);
		}

		public static List<string> LaunchArgs(string id, string folder, Dictionary<string, object> rec)
		{
			List<string> list = new List<string>();
			string source;
			Dictionary<string, object> dictionary = Profile(id, folder, out source);
			Dictionary<string, object> d = Util.Dict(rec.ContainsKey("argSettings") ? rec["argSettings"] : null);
			foreach (object item in Util.List(dictionary.ContainsKey("settings") ? dictionary["settings"] : null))
			{
				Dictionary<string, object> dictionary2 = Util.Dict(item);
				if (Util.S(dictionary2, "in") != "args")
				{
					continue;
				}
				string k = Util.S(dictionary2, "id");
				string text = Util.S(d, k);
				if (dictionary2.ContainsKey("slider"))
				{
					if (text.Length == 0)
					{
						continue;
					}
					object o;
					if (Util.Dict(dictionary2["slider"]).ContainsKey("args"))
					{
						o = Util.Dict(dictionary2["slider"])["args"];
					}
					else
					{
						o = (dictionary2.ContainsKey("args") ? dictionary2["args"] : null);
					}
					foreach (object item2 in Util.List(o))
					{
						list.Add((item2 ?? "").ToString().Replace("{value}", text));
					}
					continue;
				}
				int result;
				if (!int.TryParse(text, out result))
				{
					result = 0;
				}
				List<object> list2 = Util.List(dictionary2.ContainsKey("choices") ? dictionary2["choices"] : null);
				if (result < 0 || result >= list2.Count)
				{
					continue;
				}
				foreach (object item3 in Util.List(Util.Dict(list2[result]).ContainsKey("args") ? Util.Dict(list2[result])["args"] : null))
				{
					list.Add((item3 ?? "").ToString());
				}
			}
			return list;
		}
	}
}
