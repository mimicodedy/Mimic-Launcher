using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class SaveBackups
	{
		private static readonly string Root = Path.Combine(Store.Dir, "save-backups");

		private static readonly string FoldersFile = Path.Combine(Store.Dir, "save-folders.json");

		private static readonly HashSet<string> saveExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			".srm", ".sav", ".mcr", ".mcd", ".eep", ".fla", ".sra", ".mpk", ".dsv", ".rtc",
			".ps2", ".bcr", ".vmp", ".gci", ".raw", ".sta"
		};

		private static readonly Dictionary<string, KeyValuePair<string, string>> sessions = new Dictionary<string, KeyValuePair<string, string>>();

		private static readonly string ContextFile = Path.Combine(Store.Dir, "save-context.json");

		private static readonly string[] knownLabels = new string[10] { "antes-de-restaurar", "antes-de-atualizar", "antes-de-desinstalar", "partida", "manual", "auto", "envio", "nuvem", "conflito", "importado" };

		// Backups que a limpeza automática nunca apaga (lados de um conflito de save).
		private static bool Protected(string name)
		{
			return name.IndexOf("-conflito", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static readonly HashSet<string> cloudLabels = new HashSet<string> { "partida", "manual", "auto" };

		private static readonly string UndoFile = Path.Combine(Store.Dir, "save-undo.json");

		public static string CustomFolder(string gameId)
		{
			return Util.S(Util.ReadJsonObject(FoldersFile), gameId);
		}

		public static void Remember(string gameId, string exe, string gamePath)
		{
			lock (sessions)
			{
				sessions[gameId] = new KeyValuePair<string, string>(exe ?? "", gamePath ?? "");
			}
			try
			{
				RememberContext(gameId, exe, gamePath);
			}
			catch
			{
			}
		}

		public static void RememberContext(string gameId, string exe, string gamePath)
		{
			if (!Util.ValidId(gameId))
			{
				return;
			}
			lock (sessions)
			{
				Dictionary<string, object> dictionary = Util.ReadJsonObject(ContextFile);
				Dictionary<string, object> d = (dictionary.ContainsKey(gameId) ? Util.Dict(dictionary[gameId]) : new Dictionary<string, object>());
				string text = (Regex.IsMatch(Path.GetFileName(exe ?? ""), "^retroarch", RegexOptions.IgnoreCase) ? exe : "");
				if (!(Util.S(d, "retro") == (text ?? "")) || !(Util.S(d, "game") == (gamePath ?? "")))
				{
					dictionary[gameId] = new Dictionary<string, object>
					{
						{
							"retro",
							text ?? ""
						},
						{
							"game",
							gamePath ?? ""
						}
					};
					Util.AtomicWrite(ContextFile, Store.Json().Serialize(dictionary));
				}
			}
		}

		public static SaveSet.Ctx Context(string gameId)
		{
			Dictionary<string, object> dictionary = Util.ReadJsonObject(ContextFile);
			Dictionary<string, object> d = (dictionary.ContainsKey(gameId) ? Util.Dict(dictionary[gameId]) : new Dictionary<string, object>());
			string text = Util.S(d, "game");
			SaveSet.Ctx ctx = new SaveSet.Ctx();
			ctx.gameId = gameId;
			ctx.retroExe = Util.S(d, "retro");
			ctx.gameDir = ((text.Length > 0) ? (Path.GetDirectoryName(text) ?? "") : "");
			return ctx;
		}

		public static void AfterSession(string gameId, double seconds)
		{
			if (seconds < 30.0 || gameId.StartsWith("rport_"))
			{
				return;
			}
			KeyValuePair<string, string> value;
			lock (sessions)
			{
				if (!sessions.TryGetValue(gameId, out value))
				{
					return;
				}
				sessions.Remove(gameId);
			}
			try
			{
				List<string> roots;
				List<string> list = Files(gameId, value.Key, value.Value, out roots);
				if (list.Count == 0)
				{
					return;
				}
				// alguns jogos ainda gravam o save por alguns segundos depois de fechar: espera os arquivos pararem de mudar
				list = WaitStable(gameId, value.Key, value.Value, list, out roots);
				DateTime dateTime = list.Max((string f) =>
				{
					try
					{
						return File.GetLastWriteTimeUtc(f);
					}
					catch
					{
						return DateTime.MinValue;
					}
				});
				string path = GameDir(gameId);
				if (Directory.Exists(path))
				{
					FileInfo fileInfo = (from x in new DirectoryInfo(path).GetFiles("*.zip")
						orderby x.Name descending
						select x).FirstOrDefault();
					if (fileInfo != null && fileInfo.LastWriteTimeUtc >= dateTime)
					{
						return;
					}
				}
				Backup(gameId, list, "partida");
			}
			catch (Exception ex)
			{
				Store.Warn("Backup depois da partida de " + gameId + ": " + ex.Message);
			}
		}

		private static string Signature(List<string> files)
		{
			return string.Join("|", files.OrderBy((string f) => f, StringComparer.OrdinalIgnoreCase).Select((string f) =>
			{
				try
				{
					FileInfo fi = new FileInfo(f);
					return f + ":" + (fi.Exists ? fi.Length + ":" + fi.LastWriteTimeUtc.Ticks : "x");
				}
				catch
				{
					return f + ":?";
				}
			}));
		}

		private static List<string> WaitStable(string gameId, string exe, string gamePath, List<string> files, out List<string> roots)
		{
			roots = null;
			string before = Signature(files);
			for (int i = 0; i < 6; i++)
			{
				System.Threading.Thread.Sleep(2500);
				List<string> now = Files(gameId, exe, gamePath, out roots);
				string sig = Signature(now);
				files = now;
				if (sig == before)
				{
					break;
				}
				before = sig;
			}
			if (roots == null)
			{
				Files(gameId, exe, gamePath, out roots);
			}
			return files;
		}

		public static void SetCustomFolder(string gameId, string folder)
		{
			Dictionary<string, object> dictionary = Util.ReadJsonObject(FoldersFile);
			if (string.IsNullOrEmpty(folder))
			{
				dictionary.Remove(gameId);
			}
			else
			{
				dictionary[gameId] = folder;
			}
			Util.AtomicWrite(FoldersFile, Store.Json().Serialize(dictionary));
		}

		public static List<string> Files(string gameId, string retroExe, string gamePath, out List<string> roots)
		{
			List<string> list = new List<string>();
			roots = new List<string>();
			string text = CustomFolder(gameId);
			if (text.Length > 0 && Directory.Exists(text))
			{
				roots.Add(text);
				foreach (string item in Directory.EnumerateFiles(text, "*", SearchOption.AllDirectories))
				{
					list.Add(item);
					if (list.Count > 5000)
					{
						break;
					}
				}
				return list;
			}
			if (gameId.StartsWith("rport_"))
			{
				return PortManager.SaveFiles(gameId.Substring(6), out roots);
			}
			if (string.IsNullOrEmpty(gamePath))
			{
				return list;
			}
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(gamePath);
			if (fileNameWithoutExtension.Length == 0)
			{
				return list;
			}
			List<string> list2 = new List<string>();
			if (!string.IsNullOrEmpty(retroExe) && File.Exists(retroExe))
			{
				list2.Add(Bridge.RetroDirPublic(retroExe, "savefile_directory", "saves"));
				list2.Add(Bridge.RetroDirPublic(retroExe, "savestate_directory", "states"));
			}
			string directoryName = Path.GetDirectoryName(gamePath);
			foreach (string item2 in list2.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				if (!Directory.Exists(item2))
				{
					continue;
				}
				roots.Add(item2);
				foreach (string item3 in Directory.EnumerateFiles(item2, fileNameWithoutExtension + ".*", SearchOption.AllDirectories))
				{
					list.Add(item3);
				}
			}
			if (!string.IsNullOrEmpty(directoryName) && Directory.Exists(directoryName))
			{
				foreach (string item4 in Directory.EnumerateFiles(directoryName, fileNameWithoutExtension + ".*"))
				{
					if (saveExts.Contains(Path.GetExtension(item4)))
					{
						list.Add(item4);
						if (!roots.Contains(directoryName))
						{
							roots.Add(directoryName);
						}
					}
				}
			}
			return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		private static string GameDir(string gameId)
		{
			return Path.Combine(Root, Util.SafeFileName(gameId, 120));
		}

		public static List<object> List(string gameId)
		{
			List<object> list = new List<object>();
			string path = GameDir(gameId);
			if (!Directory.Exists(path))
			{
				return list;
			}
			foreach (FileInfo item in from x in new DirectoryInfo(path).GetFiles("*.zip")
				orderby x.Name descending
				select x)
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("file", item.Name);
				dictionary.Add("size", item.Length);
				dictionary.Add("date", item.LastWriteTime.ToString("s"));
				Dictionary<string, object> dictionary2 = dictionary;
				string rest = ((item.Name.Length > 16) ? item.Name.Substring(16).TrimStart('-') : "");
				dictionary2["label"] = knownLabels.FirstOrDefault((string l) => rest.StartsWith(l, StringComparison.OrdinalIgnoreCase)) ?? "";
				try
				{
					Dictionary<string, object> dictionary3 = SaveSet.ReadManifest(item.FullName);
					if (dictionary3 != null)
					{
						dictionary2["fp"] = Util.S(dictionary3, "fingerprint");
						dictionary2["device"] = Util.S(dictionary3, "device");
						dictionary2["files"] = Util.List(dictionary3["files"]).Count;
						dictionary2["portable"] = true;
					}
				}
				catch
				{
					dictionary2["broken"] = true;
				}
				list.Add(dictionary2);
			}
			return list;
		}

		public static string Backup(string gameId, List<string> files, string label)
		{
			return Backup(gameId, files, label, null);
		}

		public static string Backup(string gameId, List<string> files, string label, SaveSet.Ctx ctx)
		{
			if (files.Count == 0)
			{
				return "";
			}
			long num = files.Sum((string f) =>
			{
				try
				{
					return new FileInfo(f).Length;
				}
				catch
				{
					return 0L;
				}
			});
			if (num > 536870912)
			{
				throw new ApiException("Os saves deste jogo passam de 512 MB; faça o backup manualmente.", 400);
			}
			if (ctx == null)
			{
				ctx = Context(gameId);
			}
			List<SaveSet.Entry> list = SaveSet.Describe(ctx, files);
			if (list.Count == 0)
			{
				return "";
			}
			string text = SaveSet.Fingerprint(list);
			string text2 = GameDir(gameId);
			Directory.CreateDirectory(text2);
			if (label == "partida" || label == "auto")
			{
				FileInfo fileInfo = (from x in new DirectoryInfo(text2).GetFiles("*.zip")
					orderby x.Name descending
					select x).FirstOrDefault();
				if (fileInfo != null)
				{
					try
					{
						Dictionary<string, object> dictionary = SaveSet.ReadManifest(fileInfo.FullName);
						if (dictionary != null && Util.S(dictionary, "fingerprint") == text)
						{
							if (label == "partida")
							{
								SaveSync.QueueUpload(gameId, fileInfo.FullName);
							}
							return fileInfo.Name;
						}
					}
					catch
					{
					}
				}
			}
			string text3 = Path.Combine(text2, DateTime.Now.ToString("yyyyMMdd-HHmmss") + (string.IsNullOrEmpty(label) ? "" : ("-" + label)) + ".zip");
			int num2 = 2;
			while (File.Exists(text3))
			{
				text3 = Path.Combine(text2, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + (label ?? "copia") + "-" + num2 + ".zip");
				num2++;
			}
			Dictionary<string, object> manifest = new Dictionary<string, object>();
			List<object> list2 = new List<object>();
			string text4 = text3 + ".tmp";
			using (ZipArchive zipArchive = ZipFile.Open(text4, ZipArchiveMode.Create))
			{
				int num3 = 0;
				foreach (SaveSet.Entry item in list)
				{
					string text5 = "f" + num3++ + "_" + Path.GetFileName(item.path);
					try
					{
						byte[] array;
						using (FileStream fileStream = new FileStream(item.path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
						{
							using (MemoryStream memoryStream = new MemoryStream())
							{
								fileStream.CopyTo(memoryStream);
								array = memoryStream.ToArray();
							}
						}
						string text6 = SaveSet.ShaBytes(array);
						using (Stream stream = zipArchive.CreateEntry(text5, CompressionLevel.Optimal).Open())
						{
							stream.Write(array, 0, array.Length);
						}
						manifest[text5] = item.path;
						item.sha = text6;
						item.size = array.Length;
						list2.Add(new Dictionary<string, object>
						{
							{ "entry", text5 },
							{ "token", item.token },
							{ "rel", item.rel },
							{ "size", item.size },
							{ "sha256", text6 }
						});
					}
					catch (Exception ex)
					{
						Store.Warn("Backup de save ignorou " + item.path + ": " + ex.Message);
					}
				}
				text = SaveSet.Fingerprint(list.Where((SaveSet.Entry e) => manifest.ContainsValue(e.path)));
				using (StreamWriter streamWriter = new StreamWriter(zipArchive.CreateEntry("arcadehub-manifest.json").Open(), new UTF8Encoding(false)))
				{
					streamWriter.Write(Store.Json().Serialize(manifest));
				}
				Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
				dictionary2.Add("format", 2);
				dictionary2.Add("app", "Arcade Hub " + HubInfo.Version);
				dictionary2.Add("gameId", gameId);
				dictionary2.Add("label", label ?? "");
				dictionary2.Add("created", DateTime.UtcNow.ToString("o"));
				dictionary2.Add("device", Environment.MachineName);
				dictionary2.Add("fingerprint", text);
				dictionary2.Add("files", list2);
				Dictionary<string, object> obj2 = dictionary2;
				using (StreamWriter streamWriter2 = new StreamWriter(zipArchive.CreateEntry("arcadehub-save.json").Open(), new UTF8Encoding(false)))
				{
					streamWriter2.Write(Store.Json().Serialize(obj2));
				}
			}
			File.Move(text4, text3);
			foreach (FileInfo item2 in (from x in new DirectoryInfo(text2).GetFiles("*.zip")
				where !Protected(x.Name)
				orderby x.Name descending
				select x).Skip(15))
			{
				try
				{
					item2.Delete();
				}
				catch
				{
				}
			}
			if (cloudLabels.Contains(label ?? ""))
			{
				SaveSync.QueueUpload(gameId, text3);
			}
			return Path.GetFileName(text3);
		}

		public static string ZipPath(string gameId, string backupName)
		{
			if (!Regex.IsMatch(backupName ?? "", "^[0-9A-Za-z\\-_.]{1,80}\\.zip$"))
			{
				throw new ApiException("Backup inválido.", 400);
			}
			string text = Path.Combine(GameDir(gameId), backupName);
			if (!File.Exists(text))
			{
				throw new ApiException("Backup não encontrado.", 404);
			}
			return text;
		}

		public static string CurrentFingerprint(string gameId, List<string> files)
		{
			if (files.Count == 0)
			{
				return "";
			}
			return SaveSet.Fingerprint(SaveSet.Describe(Context(gameId), files));
		}

		public static Dictionary<string, object> SafeRestore(string gameId, string backupName, List<string> currentFiles, List<string> roots)
		{
			if (Playtime.IsRunning(gameId))
			{
				throw new ApiException("Feche o jogo antes de restaurar o save.", 409);
			}
			string zip = ZipPath(gameId, backupName);
			if (SaveSet.ReadManifest(zip) != null)
			{
				List<string> skipped;
				SaveSet.Restore(zip, Context(gameId), roots, out skipped, true);
			}
			string value = ((currentFiles.Count > 0) ? Backup(gameId, currentFiles, "antes-de-restaurar") : "");
			int num = Restore(gameId, backupName, roots);
			Dictionary<string, object> dictionary = Util.ReadJsonObject(UndoFile);
			dictionary[gameId] = new Dictionary<string, object>
			{
				{ "undo", value },
				{ "restored", backupName },
				{
					"at",
					DateTime.UtcNow.ToString("o")
				}
			};
			Util.AtomicWrite(UndoFile, Store.Json().Serialize(dictionary));
			// a base da sincronização só muda quando a restauração vem da nuvem (SaveSync.RestoreFromCloud)
			Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
			dictionary3.Add("restored", num);
			dictionary3.Add("undo", value);
			return dictionary3;
		}

		public static string UndoOf(string gameId)
		{
			Dictionary<string, object> dictionary = Util.ReadJsonObject(UndoFile);
			if (!dictionary.ContainsKey(gameId))
			{
				return "";
			}
			return Util.S(Util.Dict(dictionary[gameId]), "undo");
		}

		public static int Restore(string gameId, string backupName, List<string> allowedRoots)
		{
			string text = ZipPath(gameId, backupName);
			if (SaveSet.ReadManifest(text) != null)
			{
				List<string> skipped;
				int result = SaveSet.Restore(text, Context(gameId), allowedRoots, out skipped);
				{
					foreach (string item in skipped)
					{
						Store.Warn("Restaurar " + gameId + ": pulou " + item);
					}
					return result;
				}
			}
			int num = 0;
			using (ZipArchive zipArchive = ZipFile.OpenRead(text))
			{
				ZipArchiveEntry entry = zipArchive.GetEntry("arcadehub-manifest.json");
				if (entry == null)
				{
					throw new ApiException("Backup sem manifesto.", 400);
				}
				Dictionary<string, object> dictionary;
				using (StreamReader streamReader = new StreamReader(entry.Open(), Encoding.UTF8))
				{
					dictionary = Util.Dict(Util.ParseJson(streamReader.ReadToEnd()));
				}
				foreach (KeyValuePair<string, object> item2 in dictionary)
				{
					string target = Path.GetFullPath((item2.Value ?? "").ToString());
					if (!allowedRoots.Any((string root) => target.StartsWith(Path.GetFullPath(root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}
					ZipArchiveEntry entry2 = zipArchive.GetEntry(item2.Key);
					if (entry2 == null)
					{
						continue;
					}
					Directory.CreateDirectory(Path.GetDirectoryName(target));
					string text2 = target + ".arcadehub-tmp";
					using (Stream stream = entry2.Open())
					{
						using (FileStream destination = new FileStream(text2, FileMode.Create, FileAccess.Write))
						{
							stream.CopyTo(destination);
						}
					}
					if (File.Exists(target))
					{
						File.Replace(text2, target, null);
					}
					else
					{
						File.Move(text2, target);
					}
					num++;
				}
				return num;
			}
		}

		public static string FolderOf(string gameId)
		{
			string text = GameDir(gameId);
			Directory.CreateDirectory(text);
			return text;
		}
	}
}
