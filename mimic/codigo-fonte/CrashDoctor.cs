using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ArcadeHub
{
	public static class CrashDoctor
	{
		[DllImport("kernel32.dll")]
		private static extern bool IsProcessorFeaturePresent(int feature);

		public static Dictionary<string, object> Diagnose(string exe, int code)
		{
			List<string> list = new List<string>();
			List<object> list2 = new List<object>();
			uint num = (uint)code;
			if (num == 3221225781u)
			{
				list.Add("O Windows não achou uma DLL que o jogo precisa.");
			}
			if (num == 3221225785u)
			{
				list.Add("Uma DLL que o jogo usa é antiga demais (falta uma função nela). Geralmente é o Visual C++ desatualizado ou uma DLL velha na pasta do jogo.");
			}
			if (num == 3221225595u)
			{
				list.Add("Mistura de 32 e 64 bits: alguma DLL na pasta do jogo é da arquitetura errada.");
			}
			if (num == 3221225501u)
			{
				list.Add("O processador não tem uma instrução que este port usa (geralmente AVX/AVX2).");
			}
			if (num == 3221225477u)
			{
				list.Add("O jogo acessou memória inválida. Costuma ser driver de vídeo antigo, arquivo do jogo errado ou um bug do port.");
			}
			if (num == 3221226505u)
			{
				list.Add("O jogo parou por segurança (estouro de memória). Atualizar o Visual C++ e o driver de vídeo costuma resolver.");
			}
			bool flag = false;
			try
			{
				flag = IsProcessorFeaturePresent(40);
			}
			catch
			{
			}
			List<string> list3 = new List<string>();
			try
			{
				list3 = MissingDlls(exe);
			}
			catch
			{
			}
			foreach (string item in list3)
			{
				string text = item.ToLowerInvariant();
				if (text.StartsWith("vulkan-1"))
				{
					list.Add("Falta " + item + ": o driver de vídeo não instalou o Vulkan. Atualize o driver da placa de vídeo (NVIDIA, AMD ou Intel).");
				}
				else if (Regex.IsMatch(text, "^(msvcp|vcruntime|concrt|vcomp)1\\d\\d"))
				{
					list.Add("Falta " + item + ": instale o Visual C++ 2015–2022 (x64).");
				}
				else if (text.StartsWith("d3dx") || text.StartsWith("xinput1_3") || text.StartsWith("x3daudio"))
				{
					list.Add("Falta " + item + ": é do DirectX antigo (DirectX End-User Runtime).");
				}
				else
				{
					list.Add("Falta " + item + " (não está na pasta do jogo nem no Windows).");
				}
			}
			string text2 = VcRedistVersion();
			if ((text2.Length == 0 || new Version(text2) < new Version(14, 40)) && (list3.Any((string m) => Regex.IsMatch(m, "^(msvcp|vcruntime)", RegexOptions.IgnoreCase)) || num == 3221225785u || num == 3221225781u || num == 3221226505u))
			{
				list2.Add(new Dictionary<string, object>
				{
					{ "id", "vcredist" },
					{
						"label",
						(text2.Length == 0) ? "Instalar o Visual C++ (Microsoft)" : ("Atualizar o Visual C++ (instalado: " + text2 + ")")
					}
				});
			}
			if (num == 3221225501u && !flag)
			{
				list.Add("Seu processador não tem AVX2; procure uma versão do port sem AVX2 (veja as versões do port).");
			}
			if (list.Count == 0)
			{
				list.Add("O jogo fechou com o código " + code + " (0x" + num.ToString("X8") + "). Veja o log abaixo.");
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("causes", list);
			dictionary.Add("fixes", list2);
			dictionary.Add("missing", list3);
			dictionary.Add("vcredist", text2);
			dictionary.Add("avx2", flag);
			dictionary.Add("hex", "0x" + num.ToString("X8"));
			return dictionary;
		}

		public static string VcRedistVersion()
		{
			try
			{
				using (RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey("SOFTWARE\\Microsoft\\VisualStudio\\14.0\\VC\\Runtimes\\x64"))
				{
					if (registryKey == null || Convert.ToInt32(registryKey.GetValue("Installed", 0)) != 1)
					{
						return "";
					}
					return string.Concat(registryKey.GetValue("Major"), ".", registryKey.GetValue("Minor"), ".", registryKey.GetValue("Bld"));
				}
			}
			catch
			{
				return "";
			}
		}

		public static List<string> MissingDlls(string exe)
		{
			List<string> list = new List<string>();
			if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
			{
				return list;
			}
			string directoryName = Path.GetDirectoryName(exe);
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.System);
			string[] source = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';');
			foreach (string dll in Imports(exe))
			{
				string text = dll.ToLowerInvariant();
				if (!text.StartsWith("api-ms-") && !text.StartsWith("ext-ms-") && !File.Exists(Path.Combine(directoryName, dll)) && !File.Exists(Path.Combine(folderPath, dll)) && !source.Any((string p) =>
				{
					try
					{
						return p.Length > 0 && File.Exists(Path.Combine(p, dll));
					}
					catch
					{
						return false;
					}
				}))
				{
					list.Add(dll);
				}
			}
			return list;
		}

		private static List<string> Imports(string exe)
		{
			List<string> list = new List<string>();
			byte[] b = File.ReadAllBytes(exe);
			int num = BitConverter.ToInt32(b, 60);
			if (num <= 0 || num + 24 > b.Length || BitConverter.ToUInt32(b, num) != 17744)
			{
				return list;
			}
			int sections = BitConverter.ToUInt16(b, num + 6);
			int num2 = BitConverter.ToUInt16(b, num + 20);
			int num3 = num + 24;
			bool flag = BitConverter.ToUInt16(b, num3) == 523;
			int num4 = num3 + (flag ? 112 : 96);
			uint arg = BitConverter.ToUInt32(b, num4 + 8);
			int sec = num3 + num2;
			Func<uint, int> func = (uint rva) =>
			{
				for (int i = 0; i < sections; i++)
				{
					int num10 = sec + i * 40;
					uint num11 = BitConverter.ToUInt32(b, num10 + 12);
					uint val = BitConverter.ToUInt32(b, num10 + 8);
					uint num12 = BitConverter.ToUInt32(b, num10 + 20);
					uint val2 = BitConverter.ToUInt32(b, num10 + 16);
					if (rva >= num11 && rva < num11 + Math.Max(val, val2))
					{
						return (int)(rva - num11 + num12);
					}
				}
				return -1;
			};
			int num5 = func(arg);
			if (num5 < 0)
			{
				return list;
			}
			int num6 = 0;
			while (num6 < 512 && num5 + 20 <= b.Length)
			{
				uint num7 = BitConverter.ToUInt32(b, num5 + 12);
				if (num7 == 0)
				{
					break;
				}
				int num8 = func(num7);
				if (num8 >= 0)
				{
					int num9;
					for (num9 = num8; num9 < b.Length && b[num9] != 0; num9++)
					{
					}
					list.Add(Encoding.ASCII.GetString(b, num8, num9 - num8));
				}
				num6++;
				num5 += 20;
			}
			return list;
		}

		public static void InstallVcRedist()
		{
			string text = Path.Combine(Store.Dir, "vc_redist.x64.exe");
			byte[] bytes = Util.Http("https://aka.ms/vs/17/release/vc_redist.x64.exe", 300000, 67108864, null);
			File.WriteAllBytes(text, bytes);
			if (!SignedByMicrosoft(text))
			{
				try
				{
					File.Delete(text);
				}
				catch
				{
				}
				throw new ApiException("O instalador baixado não tem uma assinatura válida da Microsoft; não vou abrir.", 502);
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(text, "/install /passive /norestart");
			processStartInfo.UseShellExecute = true;
			Process.Start(processStartInfo);
		}

		public static bool SignedByMicrosoft(string file)
		{
			try
			{
				if (WinTrust.Verify(file) != 0)
				{
					return false;
				}
				X509Certificate x509Certificate = X509Certificate.CreateFromSignedFile(file);
				return x509Certificate != null && x509Certificate.Subject.IndexOf("O=Microsoft Corporation", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			catch
			{
				return false;
			}
		}
	}
}
