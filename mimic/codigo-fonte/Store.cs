using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ArcadeHub
{
	public static class Store
	{
		public static readonly bool Portable = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portatil.txt"));

		public static string Dir = (Portable ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Dados") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArcadeHub"));

		public static string ProfilesPath = Path.Combine(Dir, "profiles.json");

		public static string LogPath = Path.Combine(Dir, "log.txt");

		private static readonly object logLock = new object();

		public static JavaScriptSerializer Json()
		{
			JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
			javaScriptSerializer.MaxJsonLength = int.MaxValue;
			return javaScriptSerializer;
		}

		public static Dictionary<string, Profile> LoadProfiles()
		{
			try
			{
				if (File.Exists(ProfilesPath))
				{
					Dictionary<string, Profile> dictionary = Json().Deserialize<Dictionary<string, Profile>>(File.ReadAllText(ProfilesPath, Encoding.UTF8));
					if (dictionary != null)
					{
						return dictionary;
					}
				}
			}
			catch (Exception ex)
			{
				Log(ex);
			}
			return new Dictionary<string, Profile>();
		}

		public static void SaveProfiles(Dictionary<string, Profile> profiles)
		{
			Directory.CreateDirectory(Dir);
			File.WriteAllText(ProfilesPath, Json().Serialize(profiles), Encoding.UTF8);
		}

		public static void Log(Exception ex)
		{
			Write("ERRO", ex.ToString());
		}

		public static void Info(string message)
		{
			Write("INFO", message);
		}

		public static void Warn(string message)
		{
			Write("AVISO", message);
		}

		private static void Write(string level, string message)
		{
			try
			{
				lock (logLock)
				{
					Directory.CreateDirectory(Dir);
					File.AppendAllText(LogPath, DateTime.Now.ToString("s") + "  [" + level + "] " + message + Environment.NewLine + Environment.NewLine);
				}
			}
			catch
			{
			}
		}

		public static void RotateLog()
		{
			try
			{
				if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 5242880)
				{
					string text = Path.Combine(Dir, "log.1.txt");
					if (File.Exists(text))
					{
						File.Delete(text);
					}
					File.Move(LogPath, text);
				}
			}
			catch
			{
			}
		}
	}
}
