// mimic — Screenshots do Internet Archive: baixa os links diretos das imagens dentro do próprio mimic
// (sem abrir o navegador), com progresso, e coloca cada imagem na Galeria.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;

namespace ArcadeHub
{
	public static class ArchiveShots
	{
		private const string Item = "kc-mm_35848";
		private const string Title = "Blaze SOLar beta v0.9i";
		private const long MaxBytes = 32L * 1024 * 1024;

		// Links diretos das screenshots (previewImages/ do item). Só estes endereços podem ser baixados.
		private static readonly string[] Names = new string[] { "1WyEitQ.jpg", "mWEVhAD.jpg", "sNmmh3Y.jpg" };

		private static readonly object Sync = new object();
		private static readonly Dictionary<string, Job> Jobs = new Dictionary<string, Job>(StringComparer.Ordinal);

		private sealed class Job
		{
			public string State = "starting";
			public long Bytes;
			public long Total = -1;
			public string Error;
		}

		public static string PageUrl { get { return "https://archive.org/download/" + Item; } }

		private static string UrlOf(string name) { return PageUrl + "/previewImages/" + name; }

		// dentro da pasta do mimic (ao lado de "emuladores" e "jogos"): mimic\downloads\Internet Archive - <item>
		public static string Root { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "downloads"); } }

		private static string Folder { get { return Path.Combine(Root, "Internet Archive - " + Item); } }

		// versões anteriores salvavam em Imagens\ArcadeHub\Internet Archive - <item>
		private static string OldFolder { get { return Path.Combine(Screenshots.Root, "Internet Archive - " + Item); } }

		// Traz para a pasta nova o que já tinha sido baixado no lugar antigo (e corrige o caminho na Galeria).
		public static void MigrateOld()
		{
			try
			{
				if (!Directory.Exists(OldFolder)) return;
				Directory.CreateDirectory(Folder);
				foreach (string name in Names)
				{
					string from = Path.Combine(OldFolder, name), to = Path.Combine(Folder, name);
					if (!File.Exists(from)) continue;
					if (File.Exists(to)) File.Delete(from); else File.Move(from, to);
					Gallery.Relocate(from, to);
				}
				if (!Directory.EnumerateFileSystemEntries(OldFolder).Any()) Directory.Delete(OldFolder);
			}
			catch (Exception ex) { Store.Log(ex); }
		}

		private static string NameOf(string url)
		{
			foreach (string n in Names) if (UrlOf(n) == url) return n;
			throw new ApiException("Este link não está na lista de screenshots.", 400);
		}

		private static object Row(string name)
		{
			string url = UrlOf(name);
			string file = Path.Combine(Folder, name);
			Job job;
			lock (Sync) Jobs.TryGetValue(url, out job);
			bool saved = File.Exists(file);
			string state = job != null && job.State != "done" ? job.State : saved ? "done" : "idle";
			return J.O("name", name, "url", url, "state", state,
				"bytes", job == null ? 0L : job.Bytes, "total", job == null ? -1L : job.Total,
				"error", job == null ? null : job.Error, "path", saved ? file : null);
		}

		public static object List()
		{
			MigrateOld();
			return J.O("item", Item, "title", Title, "page", PageUrl, "folder", Folder, "items", Names.Select(n => Row(n)).ToList());
		}

		public static object Start(string url)
		{
			string name = NameOf(url);
			lock (Sync)
			{
				Job job;
				if (Jobs.TryGetValue(url, out job) && (job.State == "starting" || job.State == "downloading")) return Row(name);
				if (File.Exists(Path.Combine(Folder, name))) return Row(name);
				job = new Job();
				Jobs[url] = job;
				ThreadPool.QueueUserWorkItem(delegate { Download(url, name, job); });
			}
			return Row(name);
		}

		public static object Status(string url)
		{
			return Row(NameOf(url));
		}

		public static void Reveal(string url)
		{
			string file = Path.Combine(Folder, NameOf(url));
			if (!File.Exists(file)) throw new ApiException("A imagem ainda não foi baixada.", 404);
			System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + file + "\"") { UseShellExecute = true });
		}

		private static void Download(string url, string name, Job job)
		{
			string temp = null;
			try
			{
				Directory.CreateDirectory(Folder);
				temp = Path.Combine(Folder, "." + Guid.NewGuid().ToString("N") + ".part");
				var request = (HttpWebRequest)WebRequest.Create(url);
				request.AllowAutoRedirect = true;   // archive.org manda para um servidor iaXXXX.us.archive.org
				request.MaximumAutomaticRedirections = 5;
				request.Timeout = 35000;
				request.ReadWriteTimeout = 30000;
				request.UserAgent = "mimic/" + HubInfo.Version;
				using (var reply = (HttpWebResponse)request.GetResponse())
				{
					if (!DownloadSources.IsInternetArchiveHost(reply.ResponseUri))
						throw new IOException("O link foi redirecionado para fora do Internet Archive.");
					string mime = (reply.ContentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
					if (reply.StatusCode != HttpStatusCode.OK || !mime.StartsWith("image/", StringComparison.Ordinal))
						throw new IOException("O servidor não enviou uma imagem.");
					if (reply.ContentLength > MaxBytes) throw new IOException("Imagem grande demais.");
					lock (Sync) { job.State = "downloading"; job.Total = reply.ContentLength; }
					using (var input = reply.GetResponseStream())
					using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
					{
						var buffer = new byte[65536];
						int count; long written = 0;
						while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
						{
							written += count;
							if (written > MaxBytes) throw new IOException("Imagem grande demais.");
							output.Write(buffer, 0, count);
							lock (Sync) job.Bytes = written;
						}
						if (reply.ContentLength >= 0 && written != reply.ContentLength)
							throw new IOException("O download terminou antes de receber a imagem completa.");
					}
				}
				// confere se é mesmo uma imagem antes de colocar na Galeria
				using (System.Drawing.Image img = System.Drawing.Image.FromFile(temp)) { if (img.Width < 1) throw new IOException("Imagem inválida."); }
				string final = Path.Combine(Folder, name);
				if (File.Exists(final)) File.Delete(temp);
				else File.Move(temp, final);
				temp = null;
				try { Gallery.Add(final, "", Title); }
				catch (Exception error) { Store.Log(error); }
				lock (Sync) job.State = "done";
			}
			catch (Exception error)
			{
				Store.Log(error);
				lock (Sync) { job.State = "error"; job.Error = error is OutOfMemoryException ? "O arquivo recebido não é uma imagem válida." : error.Message; }
			}
			finally
			{
				if (temp != null) try { File.Delete(temp); } catch (Exception error) { Store.Log(error); }
			}
		}
	}
}
