using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ArcadeHub
{
	public static class Diagnostics
	{
		public static string Export(int profileCount)
		{
			string text = DownloadSources.DownloadsDir("diagnostico");   // dentro do mimic, não em Downloads do Windows
			Directory.CreateDirectory(text);
			string text2 = Path.Combine(text, "ArcadeHub-diagnostico-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
			using (ZipArchive zipArchive = ZipFile.Open(text2, ZipArchiveMode.Create))
			{
				string[] array = new string[3] { "log.txt", "log.1.txt", "profiles.json" };
				foreach (string text3 in array)
				{
					string path = Path.Combine(Store.Dir, text3);
					if (!File.Exists(path))
					{
						continue;
					}
					using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
					{
						using (Stream destination = zipArchive.CreateEntry(text3).Open())
						{
							fileStream.CopyTo(destination);
						}
					}
				}
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.AppendLine("mimic " + HubInfo.Version);
				stringBuilder.AppendLine(string.Concat("Windows: ", Environment.OSVersion, Environment.Is64BitOperatingSystem ? " 64 bits" : " 32 bits"));
				stringBuilder.AppendLine(".NET: " + Environment.Version);
				stringBuilder.AppendLine("Sistemas configurados: " + profileCount);
				stringBuilder.AppendLine("Gerado em: " + DateTime.Now.ToString("s"));
				stringBuilder.AppendLine("Obs.: as chaves de API NÃO são incluídas neste arquivo.");
				using (StreamWriter streamWriter = new StreamWriter(zipArchive.CreateEntry("resumo.txt").Open(), new UTF8Encoding(false)))
				{
					streamWriter.Write(stringBuilder.ToString());
				}
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo("explorer.exe", "/select,\"" + text2 + "\"");
			processStartInfo.UseShellExecute = true;
			Process.Start(processStartInfo);
			return text2;
		}
	}
}
