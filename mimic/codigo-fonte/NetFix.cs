// mimic — conexões rápidas em redes com IPv6 quebrado.
// Muitos roteadores/provedores entregam endereço IPv6, mas o IPv6 não sai para a internet. O .NET tenta cada endereço IPv6
// primeiro e espera ~20 s por endereço antes de usar o IPv4 (ex.: 4 endereços = 84 s só para começar a baixar um catálogo).
// Aqui o mimic testa o IPv6 uma vez ao abrir; se não funcionar, as tentativas IPv6 falham na hora e o IPv4 é usado direto.
using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ArcadeHub
{
	internal static class NetFix
	{
		private static volatile bool ipv6Works;

		private sealed class Creator : IWebRequestCreate
		{
			public WebRequest Create(Uri uri)
			{
				WebRequest r = WebRequest.CreateDefault(uri);
				HttpWebRequest h = r as HttpWebRequest;
				if (h != null) h.ServicePoint.BindIPEndPointDelegate = Bind;
				return r;
			}
		}

		private static IPEndPoint Bind(ServicePoint sp, IPEndPoint remote, int retry)
		{
			// ::1 não alcança a internet: a tentativa IPv6 falha na hora e o .NET passa para o próximo endereço (IPv4)
			if (remote.AddressFamily == AddressFamily.InterNetworkV6 && !ipv6Works && !IPAddress.IsLoopback(remote.Address))
				return new IPEndPoint(IPAddress.IPv6Loopback, 0);
			return null;
		}

		public static void Install()
		{
			try
			{
				// "https:"/"http:" já vêm registrados (o registro é recusado); o prefixo mais longo tem prioridade
				WebRequest.RegisterPrefix("https://", new Creator());
				WebRequest.RegisterPrefix("http://", new Creator());
			}
			catch (Exception ex) { Store.Log(ex); }
			Thread t = new Thread(Probe);
			t.IsBackground = true;
			t.Name = "ipv6-probe";
			t.Start();
		}

		// Se o IPv6 funcionar de verdade, volta a ser usado normalmente.
		private static void Probe()
		{
			try
			{
				foreach (IPAddress ip in Dns.GetHostAddresses("raw.githubusercontent.com"))
				{
					if (ip.AddressFamily != AddressFamily.InterNetworkV6) continue;
					using (TcpClient c = new TcpClient(AddressFamily.InterNetworkV6))
					{
						IAsyncResult ar = c.BeginConnect(ip, 443, null, null);
						if (ar.AsyncWaitHandle.WaitOne(3000) && c.Connected)
						{
							ipv6Works = true;
							return;
						}
					}
				}
				Store.Info("Rede: IPv6 sem saída para a internet; usando IPv4 direto.");
			}
			catch (Exception ex) { Store.Warn("Teste de IPv6: " + ex.Message); }
		}
	}
}
